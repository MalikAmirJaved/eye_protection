using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using EyeProtection.Services;
using EyeProtection.ViewModels;
using EyeProtection.Views;

namespace EyeProtection;

public partial class App : Application
{
    public static AppController? Controller { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            Controller = new AppController();
            ThemeService.Apply(Controller.Settings.Theme);
            var viewModel = new SettingsViewModel(Controller);
            var window = new SettingsWindow
            {
                DataContext = viewModel
            };

            Controller.Attach(window, viewModel);
            desktop.MainWindow = window;

            Controller.Start();

            if (Program.StartMinimized)
            {
                // Show once at zero opacity so the platform screen list is initialized,
                // then hide. This avoids a visible flash during login autostart.
                window.ShowInTaskbar = false;
                window.Opacity = 0;
                window.Show();
                window.Hide();
                window.Opacity = 1;
                window.ShowInTaskbar = true;
            }
            else
            {
                window.Show();
            }

            if (Program.PendingStartupCommand is { } pending)
            {
                Program.ClearPendingStartupCommand();
                Dispatcher.UIThread.Post(() => HandleCommand(pending));
            }

            desktop.Exit += (_, _) => Controller?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static void ShowSettings()
    {
        Controller?.ShowSettings();
    }

    public static void HandleCommand(string command)
    {
        Controller?.HandleCommand(command);
    }
}
