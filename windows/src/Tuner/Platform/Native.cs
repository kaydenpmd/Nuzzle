using System.Runtime.InteropServices;

namespace Tuner.Platform;

/// <summary>The Win32 calls WinUI has no word for.</summary>
internal static class Native
{
    public const uint ES_CONTINUOUS = 0x80000000;
    public const uint ES_SYSTEM_REQUIRED = 0x00000001;
    public const uint ES_DISPLAY_REQUIRED = 0x00000002;

    public const uint MB_ICONERROR = 0x00000010;

    // For a second launch (Startup/SingleInstance.cs).
    public const int ASFW_ANY = -1;

    // For --screenshot's window, which never reaches the screen (Startup/Screenshot.cs).
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000;
    public const int DWMWA_CLOAK = 13;

    // For the window's icons (Presentation/WindowFit.cs).
    public const int SM_CXICON = 11, SM_CXSMICON = 49;
    public const uint WM_SETICON = 0x80;
    public const nint ICON_SMALL = 0, ICON_BIG = 1;
    public const int GCLP_HICON = -14, GCLP_HICONSM = -34;

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint hwnd);

    /// <summary>Windows' own message box, with OK. The one way to say something before there is a window to say it in.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int MessageBoxW(nint hwnd, string text, string caption, uint type);

    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("kernel32.dll")]
    public static extern uint SetThreadExecutionState(uint esFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern nint GetWindowLongPtr(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
    public static extern bool WTSQuerySessionInformationW(nint server, int session, int infoClass, out nint buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    public static extern void WTSFreeMemory(nint memory);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    public static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")]
    public static extern nint SetClassLongPtr(nint hwnd, int index, nint value);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandleW(string? name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint LoadImageW(nint module, nint name, uint type, int width, int height, uint flags);

    /// <summary>The .exe's own icon at a size, or 0. The SDK embeds ApplicationIcon as resource 32512.</summary>
    public static nint LoadAppIcon(int size) =>
        LoadImageW(GetModuleHandleW(null), 32512, 1 /* IMAGE_ICON */, size, size, 0);
}

/// <summary>
/// Keeps the PC and its screen awake while the toy is running. A sleeping PC
/// drops the Bluetooth connection, and the toy is expected to carry on at its
/// last level with nothing left to stop it but its own button; a locked
/// screen puts Stop out of reach.
///
/// The iPhone app keeps the screen on only while a pattern runs, because there
/// a steady level survives the phone locking. Here nothing does.
///
/// Windows ties the request to the thread that made it, so this is only ever
/// called from the window's thread.
/// </summary>
internal static class Power
{
    private static bool _awake;

    public static void KeepAwake(bool awake)
    {
        if (awake == _awake)
            return;
        _awake = awake;
        Native.SetThreadExecutionState(awake
            ? Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED
            : Native.ES_CONTINUOUS);
    }
}
