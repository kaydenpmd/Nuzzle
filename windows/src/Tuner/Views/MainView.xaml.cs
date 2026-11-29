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

    private void OnCopyLog(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(ViewModel.LogText);
        Clipboard.SetContent(package);
    }
}
