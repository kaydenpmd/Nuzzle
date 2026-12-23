using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Tuner.Platform;
using Windows.Foundation;
using Windows.Graphics;
using WinRT.Interop;

namespace Tuner.Presentation;

/// <summary>
/// What the window gets: Mica, a title bar in its content's theme, a size in
/// view pixels with a minimum, centered on its screen, and shrunk to fit a
/// screen too small for it. Called once the window has its content.
///
/// This is Issun's Presentation/WindowFit.cs, the window's two icons included.
/// That file records why each step is there: the sizes are the window's
/// inside, Windows adds its own frame at whatever size it has at that scale,
/// and the scale is read from the window, never assumed.
/// </summary>
public static class WindowFit
{
    public static void Prepare(Window window, string title, double width, double height, double minWidth, double minHeight)
    {
        window.Title = title;
        // No background in the view, so Mica shows through, and the cards are
        // drawn as layers over it, as in Windows 11 Settings.
        window.SystemBackdrop = new MicaBackdrop();
        var hwnd = WindowNative.GetWindowHandle(window);
        var dpi = Native.GetDpiForWindow(hwnd);
        SetIcons(hwnd, dpi);
        var appWindow = window.AppWindow;
        var scale = dpi / 96.0;

        // The caption buttons take the theme the window's content resolved,
        // which --theme can set apart from Windows' own mode, as Microsoft's
        // Title bar page asks ("Keep caption buttons consistent with the app
        // theme", updated Dec 14, 2026). UseDefaultAppMode follows Windows'
        // default app mode alone (HISTORY.md, Dec 22, 2026). WinUI may raise
        // ActualThemeChanged on content whose window has closed, so the
        // handler goes with the window, as MicaBackdrop's does.
        var root = (FrameworkElement)window.Content;
        void MatchTitleBar()
        {
            var theme = root.ActualTheme == ElementTheme.Dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
            appWindow.TitleBar.PreferredTheme = theme;
            App.Log.Write($"[window] title bar {theme}, the theme of its content");
        }
        MatchTitleBar();
        TypedEventHandler<FrameworkElement, object> follow = (_, _) => MatchTitleBar();
        root.ActualThemeChanged += follow;
        window.Closed += (_, _) => root.ActualThemeChanged -= follow;

        // Windows' title bar and borders, in pixels: the window's outside less
        // its inside.
        int frameWidth = appWindow.Size.Width - appWindow.ClientSize.Width, frameHeight = appWindow.Size.Height - appWindow.ClientSize.Height;
        var area = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        // The most inside the work area leaves room for.
        double roomWidth = (area.Width - frameWidth) / scale, roomHeight = (area.Height - frameHeight) / scale;
        height = Math.Min(height, roomHeight);
        width = Math.Min(width, roomWidth);
        minHeight = Math.Min(minHeight, height);
        minWidth = Math.Min(minWidth, width);

        // The presenter's minimum is for the whole window, frame included.
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)Math.Round(minWidth * scale) + frameWidth;
            presenter.PreferredMinimumHeight = (int)Math.Round(minHeight * scale) + frameHeight;
        }
        int w = (int)Math.Round(width * scale) + frameWidth, h = (int)Math.Round(height * scale) + frameHeight;
        appWindow.MoveAndResize(new RectInt32(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
    }

    /// <summary>Brings a window forward, restoring it if minimized.</summary>
    public static void Bring(Window window)
    {
        if (window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        window.AppWindow.Show();
        window.Activate();
    }

    /// <summary>
    /// Both icons at the window's DPI, as Issun sets them: the big one is the
    /// taskbar's and Alt+Tab's, the small one the title bar's. At 150% they
    /// are 48 and 24 px, and the taskbar draws the big one at 36.
    ///
    /// Unlike Issun's, they go on the window's class too. The taskbar gets a
    /// new window's icon by sending it WM_GETICON, and reads the class's when
    /// the window's thread is too busy starting to answer. WinUI's class has
    /// none, so after a slow start the button kept Windows' default picture
    /// (HISTORY.md, Dec 22, 2026).
    /// </summary>
    private static void SetIcons(nint hwnd, uint dpi)
    {
        int bigSize = Native.GetSystemMetricsForDpi(Native.SM_CXICON, dpi), smallSize = Native.GetSystemMetricsForDpi(Native.SM_CXSMICON, dpi);
        nint big = Native.LoadAppIcon(bigSize), small = Native.LoadAppIcon(smallSize);
        if (big != 0 && small != 0)
        {
            Native.SendMessageW(hwnd, Native.WM_SETICON, Native.ICON_BIG, big);
            Native.SendMessageW(hwnd, Native.WM_SETICON, Native.ICON_SMALL, small);
            Native.SetClassLongPtr(hwnd, Native.GCLP_HICON, big);
            Native.SetClassLongPtr(hwnd, Native.GCLP_HICONSM, small);
            App.Log.Write($"[window] icons {bigSize} and {smallSize} px at {dpi} dpi");
        }
        else
            App.Log.Write("[window] the icon is missing from the build");
    }
}
