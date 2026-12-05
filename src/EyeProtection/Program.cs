using System;
using System.Diagnostics;
using System.IO.Pipes;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Avalonia;
using Avalonia.Threading;

namespace EyeProtection;

internal static class Program
{
    private const string MutexName = "EyeProtection.SingleInstance.8E1C0B6A";
    private const string PipeNamePrefix = "EyeProtection.ShowSettings.v1.";

    private static Mutex? _singleInstanceMutex;

    public static bool StartMinimized { get; private set; }

    private static string PipeName { get; } = BuildPipeName();

    [STAThread]
    public static void Main(string[] args)
    {
        StartMinimized = args.Any(a =>
            string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "-m", StringComparison.OrdinalIgnoreCase));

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
            SignalExistingInstance();
            return;
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) => App.Controller?.InputBlocker.Deactivate();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => App.Controller?.InputBlocker.Deactivate();

        try
        {
            StartShowSettingsListener();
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

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static void SignalExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.None);
            client.Connect(750);
            client.WriteByte(1);
            client.Flush();
        }
        catch
        {
            // The other instance may be starting up or shutting down.
        }
    }

    private static void StartShowSettingsListener()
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
                    _ = server.ReadByte();
                    Dispatcher.UIThread.Post(App.ShowSettings);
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
