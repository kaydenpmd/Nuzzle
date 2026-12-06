using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Tuner.Core;
using Windows.ApplicationModel.DataTransfer;

namespace Tuner.Views;

/// <summary>
/// The window's content: ContentView.swift's layout. Everything it shows and
/// everything its controls do is in <see cref="MainViewModel"/>; code-behind
/// has only what a binding can't do.
/// </summary>
public sealed partial class MainView : UserControl
{
    public MainView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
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

    private void OnPowerOff(object sender, RoutedEventArgs e)
    {
        ViewModel.PowerOff();
        App.Log.Write("[window] Turn toy off pressed");
    }

    private async void OnCopyLog(object sender, RoutedEventArgs e)
    {
        await CopyAsync(ViewModel.LogText);
        App.Log.Write("[window] Copy pressed");
    }

    /// <summary>
    /// Puts the log on the clipboard, trying five times: another program
    /// holding the clipboard for a moment makes a single try fail. When it
    /// still can't, the log file says why. Issun's DesktopShell.CopyAsync
    /// does the same, kept in step by hand. Unlike Issun's, this one keeps the
    /// text out of clipboard history and the cloud clipboard, because the log
    /// holds every command and the toy's address, and the cloud clipboard
    /// would send it over the network. It also counts a refusal from Windows
    /// as a failed try.
    /// </summary>
    private static async Task CopyAsync(string text)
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
                    // Flush leaves the text on the clipboard after Tuner closes,
                    // rather than asking a process that has gone for it.
                    Clipboard.Flush();
                    return;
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
                return;
            }
            await Task.Delay(60 * attempt);
        }
    }
}
