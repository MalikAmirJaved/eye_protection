using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DebPacker;

/// <summary>
/// Builds a Debian .deb archive (ar + control.tar.gz + data.tar.gz) without
/// requiring dpkg-deb. This allows Linux packages to be produced on Windows.
/// </summary>
internal static class Program
{
    private static readonly DateTimeOffset FallbackTimestamp =
        DateTimeOffset.FromUnixTimeSeconds(1704067200); // 2024-01-01T00:00:00Z

    private static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("Usage: debpacker <package-root> <output.deb> <version>");
            return 2;
        }

        var root = Path.GetFullPath(args[0]);
        var output = Path.GetFullPath(args[1]);
        var version = args[2];

        try
        {
            if (!Directory.Exists(Path.Combine(root, "DEBIAN")))
            {
                throw new InvalidOperationException("The package root must contain a DEBIAN directory.");
            }

            var timestamp = GetTimestamp();

            WriteMd5Sums(root);
            EnsureControlFilesEndWithNewline(root);

            var debianBinary = Encoding.ASCII.GetBytes("2.0\n");
            var controlTarGz = BuildControlTarGz(root, timestamp);
            var dataTarGz = BuildDataTarGz(root, timestamp);

            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");

            using var file = File.Create(output);
            file.Write("!<arch>\n"u8);

            WriteArEntry(file, "debian-binary/", debianBinary, timestamp);
            WriteArEntry(file, "control.tar.gz/", controlTarGz, timestamp);
            WriteArEntry(file, "data.tar.gz/", dataTarGz, timestamp);

            Console.WriteLine($"Created {output} ({new FileInfo(output).Length / 1024.0:0.0} KiB)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("debpacker: " + ex.Message);
            return 1;
        }
    }

    private static DateTimeOffset GetTimestamp()
    {
        var sourceDateEpoch = Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH");
        if (long.TryParse(sourceDateEpoch, out var epoch) && epoch > 0)
        {
            return DateTimeOffset.FromUnixTimeSeconds(epoch);
        }

        return FallbackTimestamp;
    }

    private static void WriteMd5Sums(string root)
    {
        var dataRoot = Path.Combine(root, "DEBIAN");
        var builder = new StringBuilder();

        foreach (var file in EnumerateDataFiles(root))
        {
            var relative = ToUnixRelativePath(root, file);
            var hash = Convert.ToHexString(MD5.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
            builder.Append(hash).Append("  ").Append(relative).Append('\n');
        }

        File.WriteAllText(
            Path.Combine(dataRoot, "md5sums"),
            builder.ToString(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void EnsureControlFilesEndWithNewline(string root)
    {
        // dpkg rejects a package whose control file (or maintainer script) does
        // not end with a newline: "end of file during value of field".
        var controlRoot = Path.Combine(root, "DEBIAN");
        foreach (var file in Directory.EnumerateFiles(controlRoot, "*", SearchOption.AllDirectories))
        {
            var data = File.ReadAllBytes(file);
            if (data.Length > 0 && data[^1] != (byte)'\n')
            {
                File.AppendAllText(file, "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }
    }

    private static byte[] BuildControlTarGz(string root, DateTimeOffset timestamp)
    {
        var controlRoot = Path.Combine(root, "DEBIAN");
        var files = Directory.EnumerateFiles(controlRoot, "*", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar, leaveOpen: true))
        {
            foreach (var file in files)
            {
                var name = "./" + ToUnixRelativePath(controlRoot, file);
                var isScript = IsMaintainerScript(Path.GetFileName(file));
                AddFileEntry(tar, file, name, isScript ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                                         UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                                                         UnixFileMode.OtherRead | UnixFileMode.OtherExecute
                    : UnixFileMode.UserRead | UnixFileMode.UserWrite |
                      UnixFileMode.GroupRead | UnixFileMode.OtherRead,
                    timestamp);
            }
        }

        return compressed.ToArray();
    }

    private static byte[] BuildDataTarGz(string root, DateTimeOffset timestamp)
    {
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar, leaveOpen: true))
        {
            AddDirectoryEntry(tar, "./", timestamp);

            var directories = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                .Where(d => !IsUnderDebian(root, d))
                .OrderBy(p => p, StringComparer.Ordinal);

            foreach (var directory in directories)
            {
                AddDirectoryEntry(tar, "./" + ToUnixRelativePath(root, directory) + "/", timestamp);
            }

            foreach (var file in EnumerateDataFiles(root))
            {
                var relative = ToUnixRelativePath(root, file);
                var mode = IsExecutable(relative)
                    ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                      UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                      UnixFileMode.OtherRead | UnixFileMode.OtherExecute
                    : UnixFileMode.UserRead | UnixFileMode.UserWrite |
                      UnixFileMode.GroupRead | UnixFileMode.OtherRead;

                AddFileEntry(tar, file, "./" + relative, mode, timestamp);
            }
        }

        return compressed.ToArray();
    }

    private static IEnumerable<string> EnumerateDataFiles(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => !IsUnderDebian(root, f))
            .OrderBy(p => p, StringComparer.Ordinal);
    }

    private static bool IsUnderDebian(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
        return relative.Equals("DEBIAN", StringComparison.Ordinal) ||
               relative.StartsWith("DEBIAN/", StringComparison.Ordinal);
    }

    private static string ToUnixRelativePath(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');

    private static bool IsMaintainerScript(string fileName) =>
        fileName is "preinst" or "postinst" or "prerm" or "postrm" or "config" or "templates";

    private static bool IsExecutable(string relativePath)
    {
        if (relativePath.StartsWith("usr/bin/", StringComparison.Ordinal))
        {
            return true;
        }

        if (relativePath.StartsWith("usr/lib/eye-protection/", StringComparison.Ordinal))
        {
            return !Path.GetFileName(relativePath).Contains('.');
        }

        return relativePath.EndsWith(".sh", StringComparison.Ordinal);
    }

    private static void AddFileEntry(TarWriter tar, string file, string entryName, UnixFileMode mode, DateTimeOffset timestamp)
    {
        var entry = new UstarTarEntry(TarEntryType.RegularFile, entryName)
        {
            DataStream = File.OpenRead(file),
            Mode = mode,
            Uid = 0,
            Gid = 0,
            UserName = "root",
            GroupName = "root",
            ModificationTime = timestamp
        };

        tar.WriteEntry(entry);
        entry.DataStream.Dispose();
    }

    private static void AddDirectoryEntry(TarWriter tar, string entryName, DateTimeOffset timestamp)
    {
        var entry = new UstarTarEntry(TarEntryType.Directory, entryName)
        {
            Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                   UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                   UnixFileMode.OtherRead | UnixFileMode.OtherExecute,
            Uid = 0,
            Gid = 0,
            UserName = "root",
            GroupName = "root",
            ModificationTime = timestamp
        };

        tar.WriteEntry(entry);
    }

    private static void WriteArEntry(Stream stream, string name, byte[] data, DateTimeOffset timestamp)
    {
        var header = new byte[60];
        WriteField(header, 0, 16, name);
        WriteField(header, 16, 12, timestamp.ToUnixTimeSeconds().ToString());
        WriteField(header, 28, 6, "0");
        WriteField(header, 34, 6, "0");
        WriteField(header, 40, 8, "100644");
        WriteField(header, 48, 10, data.Length.ToString());
        header[58] = (byte)'`';
        header[59] = (byte)'\n';

        stream.Write(header);
        stream.Write(data);

        if ((data.Length & 1) == 1)
        {
            stream.WriteByte((byte)'\n');
        }
    }

    private static void WriteField(byte[] header, int offset, int length, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        if (bytes.Length > length)
        {
            throw new InvalidOperationException($"The ar field '{value}' is too long.");
        }

        Array.Copy(bytes, 0, header, offset, bytes.Length);
        for (var i = bytes.Length; i < length; i++)
        {
            header[offset + i] = (byte)' ';
        }
    }
}
