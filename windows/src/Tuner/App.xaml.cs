using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Tuner.Bluetooth;
using Tuner.Core;
using Tuner.Platform;

namespace Tuner;

/// <summary>
/// Startup and shutdown. TunerApp.swift's job, plus the two things a Windows
/// app has to do for itself: tick, and stop the toy on the way out.
///
///   Tuner.exe                        the real thing
///   Tuner.exe --demo                 a pretend Edge; no Bluetooth is touched
///   Tuner.exe --demo --demo-toy hush a pretend one-motor toy
///
/// WRITTEN BLIND, like everything in this project (CLAUDE.md). It follows the
/// shape of Issun's App.xaml.cs, without the tray, the installer and the
/// single-instance lock that Issun needs and this doesn't yet.
/// </summary>
public partial class App : Application
{
    /// <summary>How often the toy's timers are looked at. The pump inside keeps its own ten a second.</summary>
    private static readonly TimeSpan TickEvery = TimeSpan.FromMilliseconds(50);

    private MainWindow? _window;
    private MainViewModel? _viewModel;
    private Toy? _toy;
    private IRadio? _radio;
    private DemoRadio? _demo;
    private DispatcherQueueTimer? _timer;
    private bool _quitting;

    public App()
    {
        InitializeComponent();
        // Handled, so one bad refresh doesn't take the window down with the
        // toy still running. Never silent: it goes in the log, which the
        // window shows.
        UnhandledException += (_, e) =>
        {
            _toy?.Log.Add("Unexpected error: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var options = Environment.GetCommandLineArgs().Skip(1).ToArray();
        var demo = options.Contains("--demo");
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        var clock = SystemClock.Instance;

        if (demo)
        {
            var which = Array.IndexOf(options, "--demo-toy");
            _demo = new DemoRadio(clock, which >= 0 && which + 1 < options.Length ? options[which + 1] : "edge");
            _radio = _demo;
        }
        else
        {
            _radio = new WindowsRadio(dispatcher);
        }

        _toy = new Toy(_radio.Write, clock);
        _toy.Log.Add("Tuner " + TunerInfo.Display + (demo ? ", with a pretend toy" : ""));
        // The view model starts listening to the radio here, so it has to
        // exist before the radio starts.
        _viewModel = new MainViewModel(_toy, _radio);

        _window = new MainWindow(_viewModel);
        _window.AppWindow.Closing += OnClosing;

        _timer = dispatcher.CreateTimer();
        _timer.Interval = TickEvery;
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        _radio.Start();
        _window.Activate();
    }

    private void OnTick()
    {
        if (_quitting || _viewModel is null)
            return;
        _demo?.Tick();
        _viewModel.Tick();
        Power.KeepAwake(_viewModel.KeepAwake);
    }

    /// <summary>
    /// Closing the window stops the toy first. The close is held back until
    /// the Stop has been written, or two seconds have passed, and then let
    /// through.
    /// </summary>
    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs e)
    {
        if (_quitting)
            return;
        _quitting = true;
        e.Cancel = true;

        _timer?.Stop();
        _viewModel?.Stop();
        Power.KeepAwake(false);
        try
        {
            if (_radio is not null)
                await _radio.CloseAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
            // Closing anyway.
        }
        _window?.Close();
        Exit();
    }
}
