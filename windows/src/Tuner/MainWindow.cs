using Microsoft.UI.Xaml;
using Tuner.Core;
using Tuner.Presentation;
using Tuner.Views;

namespace Tuner;

/// <summary>
/// The window is only a frame for <see cref="MainView"/>, as Issun's is.
/// Closing it stops the toy and ends the app (App.OnClosing).
///
/// The sizes are Issun's. The window was 480 wide until Dec 23, 2026, which
/// made each card 432, and below 476 the toolkit's SettingsCard moves what's
/// at its right under its title (SettingsCardWrapThreshold).
/// </summary>
public sealed class MainWindow : Window
{
    /// <summary>The inside's width in view pixels, which --screenshot renders the window's content at too.</summary>
    public const double ClientWidth = 560;

    public MainWindow(MainViewModel viewModel)
    {
        Content = new MainView(viewModel);
        WindowFit.Prepare(this, "Nuzzle", ClientWidth, 820, 520, 640);
    }
}
