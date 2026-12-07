using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Avalonia;
using Avalonia.Threading;
using EyeProtection.Services;

namespace EyeProtection;

internal static class Program
{
    private const string MutexName = "EyeProtection.SingleInstance.8E1C0B6A";
    private const string PipeNamePrefix = "EyeProtection.Control.v2.";

    private static Mutex? _singleInstanceMutex;

    public static bool StartMinimized { get; private set; }

    private static string PipeName { get; } = BuildPipeName();

    [STAThread]
    public static void Main(string[] args)
    {
        StartMinimized = args.Any(a =>
            string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "-m", StringComparison.OrdinalIgnoreCase));

        var command = args
            .Select(a => InstanceCommand.TryParseArgument(a, out var parsed) ? parsed : null)
            .FirstOrDefault(c => c is not null) ?? InstanceCommand.Show;

        var isFirstInstance = true;
        try
        {
            _singleInstanceMutex = new Mutex(initiallyOwned: true, MutexName, out isFirstInstance);
        }
        catch
        {
            // If named primitives are unavailable, continue as a normal single process.
            isFirstInstance = true;
        }

        if (!isFirstInstance)
        {
            SignalExistingInstance(command);
            return;
        }

        // A cold start with an explicit control command still launches the app,
        // then applies the command once the UI is ready.
        PendingStartupCommand = string.Equals(command, InstanceCommand.Show, StringComparison.Ordinal)
            ? null
            : command;

        AppDomain.CurrentDomain.ProcessExit += (_, _) => App.Controller?.InputBlocker.Deactivate();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => App.Controller?.InputBlocker.Deactivate();

        try
        {
            StartCommandListener();
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            try
            {
                _singleInstanceMutex?.ReleaseMutex();
            }
            catch
            {
                // ignored
            }

            _singleInstanceMutex?.Dispose();
        }
    }

    public static string? PendingStartupCommand { get; private set; }

    public static void ClearPendingStartupCommand() => PendingStartupCommand = null;

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static void SignalExistingInstance(string command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.None);
            client.Connect(1000);
            var payload = Encoding.UTF8.GetBytes(command + "\n");
            client.Write(payload, 0, payload.Length);
            client.Flush();
        }
        catch
        {
            // The other instance may be starting up or shutting down.
        }
    }

    private static void StartCommandListener()
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        maxNumberOfServerInstances: 1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.None);

                    server.WaitForConnection();
                    using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                    var line = reader.ReadLine();
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        // Backward compatible with the old single-byte wake-up.
                        line = InstanceCommand.Show;
                    }

                    var command = line.Trim();
                    Dispatcher.UIThread.Post(() => App.HandleCommand(command));
                }
                catch
                {
                    return;
                }
            }
        })
        {
            IsBackground = true,
            Name = "EyeProtection single-instance listener"
        };

        thread.Start();
    }

    private static string BuildPipeName()
    {
        var identity = new StringBuilder(Environment.UserName);

        if (OperatingSystem.IsWindows())
        {
            identity.Append('|').Append(Process.GetCurrentProcess().SessionId);
        }
        else
        {
            identity.Append('|')
                .Append(Environment.GetEnvironmentVariable("DISPLAY"))
                .Append('|')
                .Append(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.ToString())));
        return PipeNamePrefix + hash[..16];
    }
}
