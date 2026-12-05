using System;
using Avalonia.Controls;
using Avalonia.Threading;

namespace EyeProtection.Views;

public partial class LockWindow : Window
{
    private bool _allowClose;

    public LockWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        Deactivated += OnDeactivated;
    }

    /// <summary>
    /// Only the primary lock window pulls focus back. Doing this on every
    /// monitor would make the lock windows fight each other.
    /// </summary>
    public bool ReassertFocus { get; set; }

    public void AllowClose()
    {
        _allowClose = true;
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
        }
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_allowClose || !ReassertFocus)
        {
            return;
        }

        // If a window manager moves focus away, pull it straight back.
        Dispatcher.UIThread.Post(() =>
        {
            if (!_allowClose && IsVisible)
            {
                Activate();
            }
        }, DispatcherPriority.Background);
    }
}
