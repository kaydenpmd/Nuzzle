using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Tuner.Bluetooth;
using Tuner.Core;
using Tuner.Platform;
using WinRT.Interop;

namespace Tuner;

/// <summary>
/// Startup and shutdown. TunerApp.swift's job, plus the three things a Windows
/// app has to do for itself: tick, keep its log on disk, and stop the toy on
/// the way out.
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

    /// <summary>
    /// What the file says of the window: what it shows of the toy, and what
    /// was asked of it. The view model's other properties only repeat these
    /// or the toy's own log.
    /// </summary>
    private static readonly string[] Recorded =
    [
        nameof(MainViewModel.StatusTitle), nameof(MainViewModel.StatusDetail),
        nameof(MainViewModel.Level1), nameof(MainViewModel.Level2), nameof(MainViewModel.Linked),
        nameof(MainViewModel.PatternIndex), nameof(MainViewModel.Period), nameof(MainViewModel.KeepAwake),
    ];

    private MainWindow? _window;
    private MainViewModel? _viewModel;
    private Toy? _toy;
    private IRadio? _radio;
    private DemoRadio? _demo;
    private DispatcherQueueTimer? _timer;
    private bool _quitting;
    /// <summary>How many of the toy's log lines are in the file.</summary>
    private int _copied;

    public App()
    {
        // Every run starts the file with what is running. The line's own
        // stamp says when.
        var options = Environment.GetCommandLineArgs().Skip(1).ToArray();
        Log.Write("==== Tuner " + TunerInfo.Display + ", commit " + TunerInfo.Commit
            + ", UTC" + DateTimeOffset.Now.ToString("zzz", CultureInfo.InvariantCulture)
            + ", options: " + (options.Length > 0 ? string.Join(" ", options) : "none"));
        Log.Write("[app] " + Environment.OSVersion.VersionString + ", .NET " + Environment.Version + ", " + Environment.ProcessPath);

        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            FailToStart(ex);
        }

        // The three handlers Issun's Startup/CrashHandlers.cs installs.
        //
        // On the window's thread. Handled, so one bad refresh doesn't take
        // the window down with the toy still running. Never silent: it goes
        // in the file with where it was thrown, and in the log the window
        // shows, once and not again for every tick it repeats on.
        UnhandledException += (_, e) =>
        {
            if (Fault("unexpected error on the window's thread: " + e.Message, e.Exception))
                _toy?.Log.Add("Unexpected error: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
            e.Handled = true;
        };
        // On any other thread. .NET ends the process when this returns, so
        // the file is closed here, with the error in it.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Error("unexpected error on another thread, Tuner is closing", e.ExceptionObject as Exception);
            Log.Close();
        };
        // A task that failed with nobody waiting for it. Nothing stops.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("a task failed with nobody waiting for it", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>
    /// The log on disk. Static so that the window's own code can add a line
    /// without being handed it, as anything in Issun can call its Log.
    /// </summary>
    internal static LogFile Log { get; } = new(LogFile.DefaultPath, SystemClock.Instance);

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Launch();
        }
        catch (Exception ex)
        {
            FailToStart(ex);
        }
    }

    private void Launch()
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
            _radio = new WindowsRadio(dispatcher, (where, exception) => Fault("Bluetooth, " + where, exception), text => Note("[radio] " + text));
        }

        _toy = new Toy(_radio, clock);
        _toy.Log.Add("Tuner " + TunerInfo.Display + (demo ? ", with a pretend toy" : ""));
        // The view model starts listening to the radio here, so it has to
        // exist before the radio starts.
        _viewModel = new MainViewModel(_toy, _radio);
        _viewModel.PropertyChanged += OnViewModelChanged;

        _window = new MainWindow(_viewModel);
        _window.AppWindow.Closing += OnClosing;
        // The scale says which display this was: the owner's PC is used at
        // more than one.
        var inside = _window.AppWindow.ClientSize;
        var outside = _window.AppWindow.Size;
        Note($"[window] {inside.Width}x{inside.Height} px inside, {outside.Width}x{outside.Height} px with Windows' frame, at {Native.GetDpiForWindow(WindowNative.GetWindowHandle(_window))} dpi");

        _timer = dispatcher.CreateTimer();
        _timer.Interval = TickEvery;
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        _radio.Start();
        _window.Activate();
        Note("[app] started");
    }

    /// <summary>
    /// A start that fails ends the process and says why. Left to the handler
    /// in the constructor it would be marked handled, and what stayed behind
    /// would be a process with no window and nothing to close it with.
    /// Issun's App.OnLaunched ends a failed start the same way.
    /// </summary>
    private void FailToStart(Exception exception)
    {
        Fault("couldn't start", exception);
        Log.Close();
        Native.MessageBoxW(0, "Tuner couldn't start.\n\n" + exception.Message + "\n\nThe details are in " + Log.FilePath + ".", "Tuner", Native.MB_ICONERROR);
        Environment.Exit(1);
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
    /// Puts the toy's new log lines in the file. The toy's log counts one
    /// revision a line and keeps its newest 200, far more than it gains
    /// between two calls: this runs whenever the view model says the log has
    /// changed, and before each line of the app's own.
    /// </summary>
    private void CopyToyLog()
    {
        if (_toy is null)
            return;
        var lines = _toy.Log.Lines;
        var fresh = Math.Min(_toy.Log.Revision - _copied, lines.Count);
        for (var index = lines.Count - fresh; index < lines.Count; index++)
            Log.WriteTimed(lines[index]);
        _copied = _toy.Log.Revision;
    }

    /// <summary>
    /// A line of the app's own in the file, after whatever the toy's log has
    /// gained, so the file stays in the order things happened. Window's
    /// thread only.
    /// </summary>
    private void Note(string text)
    {
        CopyToyLog();
        Log.Write(text);
    }

    /// <summary>An error in the file, in its place as <see cref="Note"/> puts a line. Window's thread only. False when it only repeats the error before it.</summary>
    private bool Fault(string what, Exception? exception)
    {
        CopyToyLog();
        return Log.Error(what, exception);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The window's log changes when the toy's log has gained a line.
        if (e.PropertyName == nameof(MainViewModel.LogText))
            CopyToyLog();
        else if (e.PropertyName is { } name && Array.IndexOf(Recorded, name) >= 0)
            Note("[window] " + name + " = " + Convert.ToString(typeof(MainViewModel).GetProperty(name)?.GetValue(sender), CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Closing the window stops the toy first. The close is held back until
    /// the Stop has been written, or two seconds have passed, and then let
    /// through. Another close in that time is held back too. Let through, it
    /// would end the app before the Stop had gone.
    /// </summary>
    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs e)
    {
        e.Cancel = true;
        if (_quitting)
        {
            Note("[window] closing again, held back until the toy has stopped");
            return;
        }
        _quitting = true;
        Note("[window] closing");

        _timer?.Stop();
        _viewModel?.Stop();
        Power.KeepAwake(false);
        try
        {
            if (_radio is not null)
                await _radio.CloseAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            // Closing anyway.
            Fault("couldn't close the radio", ex);
        }
        Note("[app] closed");
        Log.Close();
        // The app's own close goes through.
        sender.Closing -= OnClosing;
        _window?.Close();
        Exit();
    }
}
