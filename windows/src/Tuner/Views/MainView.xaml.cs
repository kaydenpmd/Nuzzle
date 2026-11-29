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

    private void OnCopyLog(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(ViewModel.LogText);
        Clipboard.SetContent(package);
        App.Log.Write("[window] Copy pressed");
    }
}
