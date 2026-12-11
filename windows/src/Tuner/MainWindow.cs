using Microsoft.UI.Xaml;
using Tuner.Core;
using Tuner.Presentation;
using Tuner.Views;

namespace Tuner;

/// <summary>
/// The window is only a frame for <see cref="MainView"/>, as Issun's is.
/// Closing it stops the toy and ends the app (App.OnClosing).
/// </summary>
public sealed class MainWindow : Window
{
    /// <summary>The inside's width in view pixels.</summary>
    public const double ClientWidth = 480;

    public MainWindow(MainViewModel viewModel)
    {
        Content = new MainView(viewModel);
        WindowFit.Prepare(this, "Nuzzle", ClientWidth, 780, 360, 420);
    }
}
