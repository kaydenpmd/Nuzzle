using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Tuner.Core;
using Windows.ApplicationModel.DataTransfer;

namespace Tuner.Views;

/// <summary>
/// The window's content: ContentView.swift's layout. Everything it shows and
/// everything its controls do is in <see cref="MainViewModel"/>. Code-behind
/// has only what a binding can't do: the buttons' lines in the log file, the
/// clipboard, adding to the log box without losing the reader's place, a card
/// for each of the toy's controls, and where focus goes when the toy is lost.
/// </summary>
public sealed partial class MainView : UserControl
{
    private ScrollViewer? _logScroller;

    public MainView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        // Subscribed before InitializeComponent, and so before x:Bind's own
        // handler, so that a lost toy is seen here while the controls it
        // hides are still on screen.
        viewModel.PropertyChanged += OnViewModelChanged;
        InitializeComponent();
        ShowCards(IntensityCards, viewModel.Intensity);
        ShowCards(StrokeCards, viewModel.Stroke);

        // The log box as Issun's MainView fills it, kept in step by hand.
        viewModel.LogUpdated += OnLogUpdated;
        LogBox.Text = viewModel.LogText;
        LogBox.Loaded += (_, _) =>
        {
            // Opening the log scrolls to the newest line, as a terminal does.
            _logScroller = FindScroller(LogBox);
            ScrollLogToEnd();
        };
        Unloaded += (_, _) =>
        {
            viewModel.PropertyChanged -= OnViewModelChanged;
            viewModel.LogUpdated -= OnLogUpdated;
        };
    }

    public MainViewModel ViewModel { get; }

    // The buttons come through here so that the log file can say they were
    // pressed. Nothing else would: a press that changes nothing leaves no
    // other line. Each press is acted on first and written down after, so
    // nothing ever stands between Stop and the stop.

    private void OnStop(object sender, RoutedEventArgs e)
    {
        ViewModel.Stop();
        App.Log.Write("[window] Stop pressed");
    }

    // Esc. Handled keeps the accelerator from pressing the button as well,
    // which would stop the toy a second time and write "Stop pressed".
    private void OnStopKey(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        ViewModel.Stop();
        e.Handled = true;
        App.Log.Write("[window] Esc pressed");
    }

    private void OnPowerOff(object sender, RoutedEventArgs e)
    {
        ViewModel.PowerOff();
        App.Log.Write("[window] Turn toy off pressed");
    }

    private async void OnCopyLog(object sender, RoutedEventArgs e)
    {
        var copied = await CopyAsync(ViewModel.LogText);
        ViewModel.ShowCopyResult(copied);
        App.Log.Write("[window] Copy log pressed, " + (copied ? "and the log was copied" : "and the log wasn't copied"));
    }

    // As Issun's DesktopShell.OpenFolder does it: the folder is made first,
    // so that there's always one to open, and Explorer can take seconds to
    // start, so it's asked off the window's thread.
    private void OnOpenLogFolder(object sender, RoutedEventArgs e)
    {
        Task.Run(() =>
        {
            try
            {
                var folder = Directory.CreateDirectory(Path.GetDirectoryName(App.Log.FilePath)!);
                using var _ = Process.Start(new ProcessStartInfo(folder.FullName) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                App.Log.Error("couldn't open the log's folder", ex);
            }
        });
        App.Log.Write("[window] Open log folder pressed");
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.Intensity):
                ShowCards(IntensityCards, ViewModel.Intensity);
                break;
            case nameof(MainViewModel.Stroke):
                ShowCards(StrokeCards, ViewModel.Stroke);
                break;
            case nameof(MainViewModel.IsReady) when !ViewModel.IsReady:
                MoveFocusToLog();
                break;
        }
    }

    /// <summary>
    /// A new card for each new control, from SwitchCard or SliderCard in
    /// MainView.xaml, never one that showed another control. A control that
    /// stays keeps its card, so the keyboard's focus and Narrator stay on
    /// Linked motors when it's turned. Controls that stay never change places.
    /// </summary>
    private void ShowCards(Panel section, IReadOnlyList<ControlViewModel> controls)
    {
        var cards = section.Children;
        for (var place = cards.Count - 1; place >= 0; place--)
        {
            if (!controls.Contains(((FrameworkElement)cards[place]).DataContext))
                cards.RemoveAt(place);
        }
        for (var place = 0; place < controls.Count; place++)
        {
            var control = controls[place];
            if (place < cards.Count && ((FrameworkElement)cards[place]).DataContext == control)
                continue;
            var card = (FrameworkElement)((DataTemplate)Resources[control.IsSwitch ? "SwitchCard" : "SliderCard"]).LoadContent();
            card.DataContext = control;
            cards.Insert(place, card);
        }
    }

    /// <summary>
    /// When the toy is lost, the sliders, Turn toy off and Stop go. Focus on
    /// one of them would go nowhere, so it moves to the log's header, the
    /// first control that stays.
    /// </summary>
    private void MoveFocusToLog()
    {
        if (XamlRoot is null)
            return;
        for (var element = FocusManager.GetFocusedElement(XamlRoot) as DependencyObject; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element != ReadyPanel && element != StopBar && element != PowerOffButton)
                continue;
            if (FocusManager.FindFirstFocusableElement(LogExpander) is UIElement header && header.Focus(FocusState.Programmatic))
                App.Log.Write("[window] focus moved to the log's header, because the control that had it went with the toy");
            return;
        }
    }

    private void OnLogUpdated(string appended, bool reload)
    {
        // New lines are followed only if the reader was already at the
        // bottom. If they scrolled up to read something, new lines mustn't
        // scroll it away.
        var scroller = _logScroller;
        var atEnd = scroller is null || scroller.VerticalOffset + scroller.ViewportHeight >= scroller.ExtentHeight - 4;
        var offset = scroller?.VerticalOffset ?? 0;
        LogBox.Text = reload ? ViewModel.LogText : LogBox.Text + appended;
        if (atEnd)
            ScrollLogToEnd();
        else
            DispatcherQueue.TryEnqueue(() => scroller?.ChangeView(null, offset, null, disableAnimation: true));
    }

    private void ScrollLogToEnd() =>
        DispatcherQueue.TryEnqueue(() => _logScroller?.ChangeView(null, _logScroller.ScrollableHeight, null, disableAnimation: true));

    private static ScrollViewer? FindScroller(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer scroller)
                return scroller;
            if (FindScroller(child) is { } found)
                return found;
        }
        return null;
    }

    /// <summary>
    /// Puts the log on the clipboard, trying five times: another program
    /// holding the clipboard for a moment makes a single try fail. When it
    /// still can't, the log file says why, and the result is false. Issun's
    /// DesktopShell.CopyAsync does the same, kept in step by hand. The text
    /// stays out of clipboard history and the cloud clipboard, because the log
    /// holds every command and the toy's address, and the cloud clipboard
    /// would send it over the network. A refusal from Windows counts as a
    /// failed try.
    /// </summary>
    private static async Task<bool> CopyAsync(string text)
    {
        var options = new ClipboardContentOptions { IsAllowedInHistory = false, IsRoamable = false };
        for (var attempt = 1; ; attempt++)
        {
            string trouble;
            try
            {
                var package = new DataPackage();
                package.SetText(text);
                if (Clipboard.SetContentWithOptions(package, options))
                {
                    // Flush leaves the text on the clipboard after Nuzzle closes,
                    // rather than asking a process that has gone for it.
                    Clipboard.Flush();
                    return true;
                }
                trouble = "Windows didn't take it";
            }
            catch (ExternalException ex)
            {
                trouble = "the clipboard is busy (" + ex.Message + ")";
            }
            if (attempt == 5)
            {
                App.Log.Write("[window] couldn't copy the log: " + trouble);
                return false;
            }
            await Task.Delay(60 * attempt);
        }
    }
}
