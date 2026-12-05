using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using EyeProtection.ViewModels;

namespace EyeProtection.Views;

public partial class SettingsWindow : Window
{
    private bool _allowClose;

    public SettingsWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
    }

    public void AllowClose()
    {
        _allowClose = true;
    }

    public void ShowSettings()
    {
        ShowInTaskbar = true;

        if (!IsVisible)
        {
            Show();
        }

        WindowState = WindowState.Normal;
        Activate();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        Hide();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (DataContext is SettingsViewModel viewModel)
            {
                viewModel.SaveCommand.Execute(null);
            }

            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    private void ColorSwatch_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex } && DataContext is SettingsViewModel viewModel)
        {
            viewModel.SelectColor(hex);
        }
    }
}
