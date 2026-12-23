using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Tuner.Bluetooth;
using Tuner.Core;
using Tuner.Platform;
using Tuner.Presentation;
using Tuner.Startup;
using WinRT.Interop;

namespace Tuner;

/// <summary>
/// Startup and shutdown. TunerApp.swift's job, plus the three things a Windows
/// app has to do for itself: tick, keep its log on disk, and stop the toy on
/// the way out. <see cref="StartupOptions"/> lists what the command line takes.
///
/// It follows the shape of Issun's App.xaml.cs, without the tray and the
/// installer that Issun needs and this doesn't yet.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// What the file says of the window: what it shows of the toy, and what
    /// was asked of it. The view model's other properties only repeat these
    /// or the toy's own log. Each of the toy's controls has its own line
    /// (<see cref="OnControlChanged"/>).
    /// </summary>
    private static readonly string[] Recorded =
    [
        nameof(MainViewModel.Problem), nameof(MainViewModel.StatusTitle), nameof(MainViewModel.StatusDetail),
        nameof(MainViewModel.PatternIndex), nameof(MainViewModel.Period), nameof(MainViewModel.KeepAwake),
        nameof(MainViewModel.LogExpanded),
    ];

    private readonly StartupOptions _options;
    private SingleInstance? _instance;
    private MainWindow? _window;
    private MainViewModel? _viewModel;
    private Toy? _toy;
    private IRadio? _radio;
    private DemoRadio? _demo;
    private DispatcherQueueTimer? _timer;
    private bool _quitting;

    public App()
    {
        // Every run starts the file with what is running. The line's own
        // stamp says when.
        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        _options = StartupOptions.Parse(args);
        Log.Write("==== Nuzzle " + TunerInfo.Version + ", commit " + TunerInfo.Commit
            + ", UTC" + DateTimeOffset.Now.ToString("zzz", CultureInfo.InvariantCulture)
            + ", options: " + (args.Length > 0 ? string.Join(" ", args) : "none"));
        Log.Write("[app] " + Environment.OSVersion.VersionString + ", .NET " + Environment.Version + ", " + Environment.ProcessPath);

        // Windows' light or dark mode, unless --theme says otherwise. WinUI
        // takes the theme only here, before anything is drawn, as in Issun.
        switch (_options.Theme)
        {
            case ThemeChoice.Light: RequestedTheme = ApplicationTheme.Light; break;
            case ThemeChoice.Dark: RequestedTheme = ApplicationTheme.Dark; break;
        }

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
            if (Log.Error("unexpected error on the window's thread: " + e.Message, e.Exception))
                _toy?.Log.Add("Unexpected error: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
            e.Handled = true;
        };
        // On any other thread. .NET ends the process when this returns, so
        // the file is closed here, with the error in it.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Error("unexpected error on another thread, Nuzzle is closing", e.ExceptionObject as Exception);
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

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            if (_options.ScreenshotPath is not null)
            {
                // Unattended and out of sight, so no message box: a problem
                // goes to the caller and the log, and the process ends with
                // a code. WinUI's Exit takes no code.
                var code = 2;
                if (_options.Problems.Count > 0)
                {
                    Log.Write("[app] can't take the screenshot: " + string.Join("; ", _options.Problems));
                    Console.Error.WriteLine(string.Join(Environment.NewLine, _options.Problems));
                }
                else
                {
                    code = await Screenshot.RunAsync(_options);
                }
                Log.Close();
                Environment.Exit(code);
                return;
            }
            if (_options.Problems.Count > 0)
                throw new ArgumentException(string.Join("\n", _options.Problems));
            _instance = SingleInstance.TryAcquire(_options.Demo ? "Nuzzle-demo" : "Nuzzle");
            if (_instance is null)
            {
                Log.Write("[app] Nuzzle is already open, so this copy asked it to come forward and ended");
                Log.Close();
                Environment.Exit(0);
                return;
            }
            Launch();
            var dispatcher = DispatcherQueue.GetForCurrentThread();
            _instance.Listen(() => dispatcher.TryEnqueue(BringForward));
        }
        catch (Exception ex)
        {
            FailToStart(ex);
        }
    }

    private void Launch()
    {
        var demo = _options.Demo;
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        var clock = SystemClock.Instance;

        if (demo)
        {
            _demo = new DemoRadio(clock, _options.DemoToy);
            _radio = _demo;
        }
        else
        {
            _radio = new WindowsRadio(dispatcher, (where, exception) => Log.Error("Bluetooth, " + where, exception), text => Log.Write("[radio] " + text));
        }

        _toy = new Toy(_radio, clock);
        // Every line of the toy's log goes in the file as it's added, so the
        // file keeps the order things happened in.
        _toy.Log.Added += Log.Write;
        _toy.Log.Add(TunerInfo.LogTitle(demo));
        // The view model starts listening to the radio here, so it has to
        // exist before the radio starts.
        _viewModel = new MainViewModel(_toy, _radio, clock);
        _viewModel.PropertyChanged += OnViewModelChanged;

        _window = new MainWindow(_viewModel);
        _window.AppWindow.Closing += OnClosing;
        // The scale says which display this was: the owner's PC is used at
        // more than one.
        var inside = _window.AppWindow.ClientSize;
        var outside = _window.AppWindow.Size;
        Log.Write($"[window] {inside.Width}x{inside.Height} px inside, {outside.Width}x{outside.Height} px with Windows' frame, at {Native.GetDpiForWindow(WindowNative.GetWindowHandle(_window))} dpi");

        _timer = dispatcher.CreateTimer();
        // The toy's timers are looked at this often. The pump inside keeps
        // its own ten a second.
        _timer.Interval = TimeSpan.FromSeconds(MainViewModel.TickEvery);
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        _radio.Start();
        _window.Activate();
        Log.Write("[app] started");
    }

    /// <summary>Nuzzle was opened again while it was open.</summary>
    private void BringForward()
    {
        if (_quitting || _window is null)
            return;
        Log.Write("[window] brought forward, because Nuzzle was opened again");
        WindowFit.Bring(_window);
    }

    /// <summary>
    /// A start that fails ends the process and says why. Left to the handler
    /// in the constructor it would be marked handled, and what stayed behind
    /// would be a process with no window and nothing to close it with.
    /// Issun's App.OnLaunched ends a failed start the same way.
    /// </summary>
    private void FailToStart(Exception exception)
    {
        Log.Error("couldn't start", exception);
        Log.Close();
        Native.MessageBoxW(0, "Nuzzle couldn't start.\n\n" + exception.Message + "\n\nThe details are in " + Log.FilePath + ".", "Nuzzle", Native.MB_ICONERROR);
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

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not MainViewModel viewModel)
            return;
        if (e.PropertyName is nameof(MainViewModel.Intensity) or nameof(MainViewModel.Stroke))
        {
            // Other controls, for a toy with other features or for motors
            // that are linked or no longer linked. A control that stays is
            // listened to already, and listening twice would write its lines
            // twice.
            var controls = e.PropertyName == nameof(MainViewModel.Intensity) ? viewModel.Intensity : viewModel.Stroke;
            Log.Write("[window] " + e.PropertyName + " = " + (controls.Count > 0 ? string.Join(", ", controls.Select(control => control.Title)) : "none"));
            foreach (var control in controls)
            {
                control.PropertyChanged -= OnControlChanged;
                control.PropertyChanged += OnControlChanged;
            }
        }
        else if (e.PropertyName is { } name && Array.IndexOf(Recorded, name) >= 0)
        {
            Log.Write("[window] " + name + " = " + Convert.ToString(typeof(MainViewModel).GetProperty(name)?.GetValue(viewModel), CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// A control's value, in the words the window shows: "Vibration 1 = 45%",
    /// "Heat = On". A value the toy refused is written again as the control
    /// is put back.
    /// </summary>
    private static void OnControlChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not ControlViewModel control)
            return;
        if (e.PropertyName == nameof(ControlViewModel.Value))
            Log.Write("[window] " + control.Title + " = " + control.ValueText);
        else if (e.PropertyName == nameof(ControlViewModel.IsOn))
            Log.Write("[window] " + control.Title + " = " + (control.IsOn ? "On" : "Off"));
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
            Log.Write("[window] closing again, held back until the toy has stopped");
            return;
        }
        _quitting = true;
        Log.Write("[window] closing");

        _timer?.Stop();
        _viewModel?.Stop();
        Power.KeepAwake(false);
        // Opened again from here on, Nuzzle starts anew, because this window
        // is going.
        _instance?.Dispose();
        try
        {
            if (_radio is not null)
                await _radio.CloseAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            // Closing anyway.
            Log.Error("couldn't close the radio", ex);
        }
        Log.Write("[app] closed");
        Log.Close();
        // The app's own close goes through.
        sender.Closing -= OnClosing;
        _window?.Close();
        Exit();
    }
}
