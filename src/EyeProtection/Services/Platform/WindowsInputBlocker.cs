using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace EyeProtection.Services.Platform;

/// <summary>
/// Blocks keyboard and mouse input with Win32 low-level hooks.
/// The hooks are installed on the UI thread, which owns the required message loop.
/// </summary>
public sealed class WindowsInputBlocker : IInputBlocker
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    private const int SwHide = 0;
    private const int SwShowNoActivate = 8;

    private readonly HookProc _keyboardProc;
    private readonly HookProc _mouseProc;
    private readonly List<IntPtr> _taskbarWindows = new();

    private IntPtr _keyboardHook;
    private IntPtr _mouseHook;
    private bool _active;

    public WindowsInputBlocker()
    {
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;
    }

    public bool IsSupported => OperatingSystem.IsWindows();
    public bool IsActive => _active;
    public string? Warning => null;

    public void Activate(IntPtr grabWindow)
    {
        _ = grabWindow;

        if (!IsSupported || _active)
        {
            return;
        }

        var module = GetModuleHandle(null);

        _keyboardHook = SetWindowsHookEx(WhKeyboardLl, _keyboardProc, module, 0);
        if (_keyboardHook == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not install the keyboard hook.");
        }

        _mouseHook = SetWindowsHookEx(WhMouseLl, _mouseProc, module, 0);
        if (_mouseHook == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
            throw new Win32Exception(error, "Could not install the mouse hook.");
        }

        _active = true;
        HideTaskbars();
        Log.Info("Windows input hooks activated.");
    }

    public void Deactivate()
    {
        if (!_active)
        {
            return;
        }

        _active = false;
        RestoreTaskbars();

        if (_keyboardHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }

        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }

        Log.Info("Windows input hooks deactivated.");
    }

    private void HideTaskbars()
    {
        _taskbarWindows.Clear();

        EnumWindows((hWnd, _) =>
        {
            var className = new StringBuilder(64);
            if (GetClassName(hWnd, className, className.Capacity) <= 0)
            {
                return true;
            }

            var name = className.ToString();
            if ((name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd") && IsWindowVisible(hWnd))
            {
                ShowWindow(hWnd, SwHide);
                _taskbarWindows.Add(hWnd);
            }

            return true;
        }, IntPtr.Zero);
    }

    private void RestoreTaskbars()
    {
        foreach (var handle in _taskbarWindows)
        {
            if (IsWindow(handle))
            {
                ShowWindow(handle, SwShowNoActivate);
            }
        }

        _taskbarWindows.Clear();
    }

    private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _active)
        {
            return new IntPtr(1);
        }

        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _active)
        {
            return new IntPtr(1);
        }

        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    public void Dispose() => Deactivate();
}
