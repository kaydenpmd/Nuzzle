using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Tuner.Platform;
using Windows.Graphics;
using WinRT.Interop;

namespace Tuner.Presentation;

/// <summary>
/// What the window gets: Mica, a size in view pixels with a minimum, centred
/// on its screen, and shrunk to fit a screen too small for it.
///
/// This is Issun's Presentation/WindowFit.cs without the icon (Tuner has none
/// yet). That file records why each step is there: the sizes are the window's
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
        var appWindow = window.AppWindow;
        var scale = Native.GetDpiForWindow(hwnd) / 96.0;

        // The title bar follows the app's theme.
        appWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;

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
}
