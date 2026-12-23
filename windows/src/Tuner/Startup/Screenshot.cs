using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Tuner.Core;
using Tuner.Views;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT.Interop;
using static Tuner.Platform.Native;

namespace Tuner.Startup;

/// <summary>
/// --screenshot &lt;png&gt;: lays out the window's content with the pretend toy
/// and renders it to a PNG. This is Issun's Startup/Screenshot.cs, step for
/// step, and that file records what each step is for and when it was seen to
/// be needed.
///
/// A session runs this while the owner is using the PC, so nothing may appear
/// on the desktop, take focus or show in the taskbar (CLAUDE.md). WinUI can't
/// render a page that is in no window, so the page goes in a real window that
/// is a tool window (no taskbar button), never activated, and cloaked, which
/// keeps the compositor from ever putting it on screen. The window is kept
/// referenced until the render is done: a window nothing refers to is
/// collected and closes mid-render.
///
/// The whole page is rendered, top to bottom, at the window's inside width.
/// Mica can't be rendered, so the page gets the theme's solid base color,
/// which is what Windows shows where Mica is off.
///
/// The pretend toy runs on a clock of its own, moved on by hand, so each phase
/// comes out the same every time and takes no real time.
/// </summary>
public static class Screenshot
{
    private const double Scale = 1.25;

    public static async Task<int> RunAsync(StartupOptions options)
    {
        var path = Path.GetFullPath(options.ScreenshotPath!);
        Window? window = null;
        try
        {
            // A disconnected session renders, but wrongly (Issun, Nov 12, 2026:
            // twice the size, with controls drawn in states they weren't in).
            // The picture would pass for the window, so refuse.
            if (SessionDisconnected())
                throw new InvalidOperationException(
                    "this Windows session is disconnected, and what WinUI draws then isn't what the window looks like. Reconnect to the PC and try again.");

            var viewModel = Play(options);
            var page = new Border
            {
                Background = PageBackground(options.Theme),
                Width = MainWindow.ClientWidth,
                VerticalAlignment = VerticalAlignment.Top,
                Child = new MainView(viewModel),
            };
            var loaded = new TaskCompletionSource();
            page.Loaded += (_, _) => loaded.TrySetResult();

            // An outer scroller gives the view as much height as it wants; the
            // window itself can stay small.
            var scroller = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            window = new Window { Content = scroller };
            var hwnd = WindowNative.GetWindowHandle(window);
            var style = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, (style | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~(nint)WS_EX_APPWINDOW);
            var cloak = 1;
            var hr = DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref cloak, sizeof(int));
            if (hr != 0)
                throw new InvalidOperationException($"couldn't keep the screenshot window off the screen (DWM cloak 0x{hr:x8})");
            var dpi = GetDpiForWindow(hwnd) / 96.0;
            window.AppWindow.ResizeClient(new SizeInt32((int)(page.Width * dpi) + 40, (int)(900 * dpi)));
            window.AppWindow.Show(false);

            if (await Task.WhenAny(loaded.Task, Task.Delay(TimeSpan.FromSeconds(10))) != loaded.Task)
                throw new InvalidOperationException("the page never loaded");
            await Task.Delay(TimeSpan.FromMilliseconds(600));

            // Scrolled through to the bottom, as a person would, so that
            // anything built only when it comes into view is built.
            // RenderAsync draws the whole page whatever the scroll position.
            for (var offset = 0.0; ; offset += scroller.ViewportHeight * 0.75)
            {
                scroller.ChangeView(null, Math.Min(offset, scroller.ScrollableHeight), null, disableAnimation: true);
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                if (offset >= scroller.ScrollableHeight)
                    break;
            }

            // Rendered at 1.25x whatever the screen's own scaling. An element's
            // RasterizationScale multiplies its XamlRoot's, which follows the
            // screen, and RenderAsync multiplies the size it's asked for by the
            // same, so both are divided by it.
            var root = page.XamlRoot?.RasterizationScale is > 0 and var r ? r : 1;
            page.RasterizationScale = Scale / root;
            page.UpdateLayout();
            await Task.Delay(TimeSpan.FromMilliseconds(400));

            var bitmap = new RenderTargetBitmap();
            int wide = (int)Math.Ceiling(page.ActualWidth * Scale / root), high = (int)Math.Ceiling(page.ActualHeight * Scale / root);
            await bitmap.RenderAsync(page, wide, high);
            var pixels = (await bitmap.GetPixelsAsync()).ToArray();
            if (bitmap.PixelHeight >= 4096 || bitmap.PixelWidth >= 4096)
                throw new InvalidOperationException($"the render reached RenderTargetBitmap's 4096 px limit ({bitmap.PixelWidth}x{bitmap.PixelHeight}) and would be cut off");

            // A locked or disconnected session renders nothing: every pixel
            // comes back transparent, and a blank PNG would pass for a picture
            // of the window.
            var drawn = false;
            for (var i = 3; i < pixels.Length; i += 4)
            {
                if (pixels[i] != 0)
                {
                    drawn = true;
                    break;
                }
            }
            if (!drawn)
                throw new InvalidOperationException(
                    "the render came out blank (every pixel transparent). Nothing is drawn while Windows is locked or the session is disconnected. Unlock the PC and try again.");

            await SavePngAsync(path, pixels, bitmap.PixelWidth, bitmap.PixelHeight);
            var boxes = WriteTextBoxes(page, Path.ChangeExtension(path, ".text.json"), bitmap.PixelWidth / page.ActualWidth);
            var done = $"wrote {path} ({bitmap.PixelWidth}x{bitmap.PixelHeight}) and its {boxes} pieces of text";
            App.Log.Write("[app] screenshot: " + done);
            Console.Out.WriteLine(done);
            return 0;
        }
        catch (Exception ex)
        {
            App.Log.Error("screenshot failed", ex);
            Console.Error.WriteLine("screenshot failed: " + ex);
            return 1;
        }
        finally
        {
            window?.Close();
            GC.KeepAlive(window);
        }
    }

    /// <summary>
    /// The pretend toy, played forward to the moment asked for, 50 ms at a
    /// time, as the window's timer plays it.
    /// </summary>
    private static MainViewModel Play(StartupOptions options)
    {
        var clock = new ManualClock();
        var radio = new DemoRadio(clock, options.DemoToy);
        var toy = new Toy(radio, clock);
        toy.Log.Add(TunerInfo.LogTitle(demo: true));
        var viewModel = new MainViewModel(toy, radio, clock);
        radio.Start();

        void Run(double seconds)
        {
            for (var tick = 0; tick < Math.Round(seconds / MainViewModel.TickEvery); tick++)
            {
                clock.Advance(MainViewModel.TickEvery);
                radio.Tick();
                viewModel.Tick();
            }
        }

        if (options.DemoPhase is DemoPhase.Searching or DemoPhase.BluetoothOff)
        {
            Run(0.5);
            if (options.DemoPhase == DemoPhase.BluetoothOff)
            {
                // With the words WindowsRadio has for it, which go in the log.
                toy.HandleEvent(new RadioEvent.Unavailable(RadioTrouble.Off, "Bluetooth is turned off"));
                Run(MainViewModel.TickEvery);
            }
        }
        else
        {
            // The pretend toy is found 1.5 s in, then connects, says what it
            // is and answers for its battery.
            Run(3);
            if (!viewModel.IsReady)
                throw new InvalidOperationException("the pretend toy wasn't ready 3 seconds in");
            if (options.DemoPhase == DemoPhase.Running)
            {
                // Every slider three fifths of the way along, in whole steps,
                // Top at 90 and Bottom at 10, and every switch on, so that
                // every control shows a value.
                foreach (var control in viewModel.Controls)
                {
                    if (control.IsSwitch)
                        control.IsOn = true;
                    else
                        control.Value = control.Control.Role switch
                        {
                            ControlRole.Top => 90,
                            ControlRole.Bottom => 10,
                            _ => Math.Round(control.Maximum * 3 / 5 / control.StepFrequency) * control.StepFrequency,
                        };
                }
                if (viewModel.HasPatterns)
                    viewModel.PatternIndex = Array.IndexOf(VibePatterns.All, VibePattern.Wave);
                Run(1);
            }
        }
        if (options.Expanded)
            viewModel.LogExpanded = true;
        App.Log.Write($"[app] screenshot: the pretend toy {options.DemoToy}, {options.DemoPhase}, theme {options.Theme}, log {(options.Expanded ? "open" : "closed")}");
        return viewModel;
    }

    /// <summary>
    /// The theme's solid base color, what Windows shows where Mica is off.
    /// Issun found the brush missing by its key in Windows Sandbox, so when the
    /// lookup fails, WinUI's own values for it are used (#202020 dark, #F3F3F3
    /// light) and the log says so.
    /// </summary>
    private static Brush PageBackground(ThemeChoice theme)
    {
        if (Application.Current.Resources.TryGetValue("SolidBackgroundFillColorBaseBrush", out var found) && found is Brush brush)
            return brush;
        App.Log.Write("[app] screenshot: SolidBackgroundFillColorBaseBrush isn't in the app's resources, so WinUI's value for it is used");
        var dark = theme == ThemeChoice.Dark || (theme == ThemeChoice.System && Application.Current.RequestedTheme == ApplicationTheme.Dark);
        return new SolidColorBrush(dark ? Windows.UI.Color.FromArgb(255, 0x20, 0x20, 0x20) : Windows.UI.Color.FromArgb(255, 0xF3, 0xF3, 0xF3));
    }

    /// <summary>The session this process runs in is disconnected (WTSDisconnected), as when Remote Desktop was closed without signing out.</summary>
    private static bool SessionDisconnected()
    {
        try
        {
            if (!WTSQuerySessionInformationW(0, -1 /* this session */, 8 /* WTSConnectState */, out var buffer, out _))
                return false;
            var state = Marshal.ReadInt32(buffer);
            WTSFreeMemory(buffer);
            return state == 4; // WTSDisconnected
        }
        catch (Exception ex)
        {
            App.Log.Error("couldn't read the session's state", ex);
            return false;
        }
    }

    private static async Task SavePngAsync(string path, byte[] bgra, int width, int height)
    {
        using var memory = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, memory);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)width, (uint)height, 96 * Scale, 96 * Scale, bgra);
        await encoder.FlushAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await memory.AsStreamForRead().CopyToAsync(file);
    }

    /// <summary>
    /// Beside the PNG, where each visible piece of text is in it, in the PNG's
    /// pixels: <c>[{"text": "...", "x": .., "y": .., "w": .., "h": ..}]</c>,
    /// for the wording page. Returns how many there are.
    /// </summary>
    private static int WriteTextBoxes(FrameworkElement page, string jsonPath, double scale)
    {
        var boxes = new List<object>();
        void Walk(DependencyObject node)
        {
            if (node is UIElement { Visibility: Visibility.Collapsed } or UIElement { Opacity: 0 })
                return;
            string? text = node switch
            {
                TextBlock block => block.Text,
                TextBox box => box.Text,
                _ => null,
            };
            if (text is { Length: > 0 } && node is FrameworkElement element && element.ActualWidth > 0 && element.ActualHeight > 0)
            {
                var bounds = element.TransformToVisual(page).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
                boxes.Add(new { text, x = Math.Round(bounds.X * scale), y = Math.Round(bounds.Y * scale), w = Math.Round(bounds.Width * scale), h = Math.Round(bounds.Height * scale) });
                if (node is TextBox)
                    return; // its inner parts repeat the same text
            }
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }
        Walk(page);
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(boxes, new JsonSerializerOptions { WriteIndented = true }));
        return boxes.Count;
    }
}
