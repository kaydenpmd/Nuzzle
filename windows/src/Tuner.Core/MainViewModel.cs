using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Tuner.Core;

/// <summary>The same base Issun's view models have (its ViewModels/Observable.cs), with PutBack, which Issun's hasn't.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Raise(name);
        return true;
    }

    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>
    /// When what the window asked for isn't what it got (a slider moved with
    /// no toy to move, a value out of range), the control is told to read its
    /// property again, or it would go on showing what was asked for.
    /// </summary>
    protected void PutBack(bool refused, [CallerMemberName] string? name = null)
    {
        if (refused)
            Raise(name);
    }
}

/// <summary>
/// What the window shows and what it can ask for: ContentView.swift's
/// decisions, without its layout. The window binds to this and holds nothing
/// of its own.
///
/// It lives in Tuner.Core, where Issun keeps its view models beside the
/// window, so that it can be tested without one. It needs no dispatcher: the
/// window's timer calls <see cref="Tick"/>, and the radio's events arrive on
/// the window's thread already.
///
/// Every word here that a person reads is the Windows wording of the iPhone
/// app's (ContentView.swift), by Microsoft's rules ("Interface text" in
/// CLAUDE.md).
/// </summary>
public sealed class MainViewModel : Observable
{
    public const double MinPeriod = 0.5;
    public const double MaxPeriod = 8.0;

    /// <summary>How often the window's timer calls <see cref="Tick"/>, in seconds.</summary>
    public const double TickEvery = 0.05;

    /// <summary>How long Copy log's result stays beside it, in seconds, as Issun's Flash keeps its words.</summary>
    public const double CopyResultSeconds = 3.0;

    /// <summary>
    /// How often the open log box takes in new lines, in seconds, as often as
    /// Issun's does. The toy's log gains up to 40 lines a second while a
    /// pattern runs, and each update lays the box out again.
    /// </summary>
    public const double LogEvery = 0.2;

    /// <summary>
    /// How many lines past the toy log's own 200 the box may hold before it is
    /// given the 200 again. That moves the text under a reader who has
    /// scrolled up, so it happens once in 60 lines rather than at every line.
    /// Issun's LogTail does the same.
    /// </summary>
    private const int LogSlack = 60;

    private readonly Toy _toy;
    private readonly IClock _clock;

    // The log box. Lines wait here until the next time the box takes them.
    // _logInBox counts the lines in the box and those waiting for it. A stale
    // box is given the whole log the next time it can take lines.
    private readonly StringBuilder _logWaiting = new();
    private int _logInBox;
    private bool _logBoxStale;
    private bool _logExpanded;
    private double _logDueAt = double.NegativeInfinity;

    private string _copyResult = "";
    private double _copyResultUntil;

    private string _problem = "";
    private bool _hasStatus;
    private string _statusTitle = "";
    private string _statusDetail = "";
    private bool _isWaiting;
    private bool _isReady;
    private bool _canTurnOff;
    private IReadOnlyList<Feature> _featuresShown = [];
    private IReadOnlyList<Control> _controlsShown = [];
    private IReadOnlyList<ControlViewModel> _intensity = [];
    private IReadOnlyList<ControlViewModel> _stroke = [];
    private bool _hasIntensity;
    private bool _hasStroke;
    private bool _hasPatterns;
    private int _patternIndex;
    private bool _isPatterned;
    private double _period = 2.0;
    private string _periodText = "";
    private bool _keepAwake;

    public MainViewModel(Toy toy, IRadio radio, IClock clock)
    {
        _toy = toy;
        _clock = clock;
        PatternTitles = VibePatterns.All.Select(pattern => pattern.Title()).ToArray();
        _logInBox = toy.Log.Lines.Count;
        _logBoxStale = _logInBox == 0;
        toy.Log.Added += OnLogAdded;
        radio.Event += OnRadioEvent;
        Refresh();
    }

    // -- What the window shows

    /// <summary>
    /// What's wrong with Bluetooth and what to do about it, for the InfoBar at
    /// the top of the window. Empty while nothing is.
    /// </summary>
    public string Problem { get => _problem; private set => Set(ref _problem, value); }

    /// <summary>
    /// False while Bluetooth is off, not allowed or not there. Nothing looks
    /// for a toy then, so there's no status, and <see cref="Problem"/> says why.
    /// </summary>
    public bool HasStatus { get => _hasStatus; private set => Set(ref _hasStatus, value); }

    public string StatusTitle { get => _statusTitle; private set => Set(ref _statusTitle, value); }

    public string StatusDetail { get => _statusDetail; private set => Set(ref _statusDetail, value); }

    /// <summary>Looking for a toy or connecting to one. A spinner in the status card shows it.</summary>
    public bool IsWaiting { get => _isWaiting; private set => Set(ref _isWaiting, value); }

    /// <summary>The sliders, the patterns and Stop are only there for a toy that is ready.</summary>
    public bool IsReady { get => _isReady; private set => Set(ref _isReady, value); }

    /// <summary>Turn toy off is only there for a toy that can be told to turn off, which means a Lovense toy.</summary>
    public bool CanTurnOff { get => _canTurnOff; private set => Set(ref _canTurnOff, value); }

    /// <summary>Every control, the Intensity section's and then the Stroke section's, in the toy's order. A new list whenever the toy's features or Linked motors change.</summary>
    public IReadOnlyList<ControlViewModel> Controls { get; private set; } = [];

    /// <summary>
    /// The Intensity section's sliders and switches: one for each part the toy
    /// keeps at a level, or one for all its linked motors, in the order
    /// <see cref="Features.Controls"/> gives them. A new list whenever the
    /// toy's features or Linked motors change.
    /// </summary>
    public IReadOnlyList<ControlViewModel> Intensity { get => _intensity; private set => Set(ref _intensity, value); }

    /// <summary>The Stroke section's three sliders, for a toy that strokes.</summary>
    public IReadOnlyList<ControlViewModel> Stroke { get => _stroke; private set => Set(ref _stroke, value); }

    public bool HasIntensity { get => _hasIntensity; private set => Set(ref _hasIntensity, value); }

    public bool HasStroke { get => _hasStroke; private set => Set(ref _hasStroke, value); }

    /// <summary>Patterns move the vibration motors, so they are only there for a toy that has one.</summary>
    public bool HasPatterns { get => _hasPatterns; private set => Set(ref _hasPatterns, value); }

    public IReadOnlyList<string> PatternTitles { get; }

    /// <summary>The cycle slider is only there for a pattern that has a cycle.</summary>
    public bool IsPatterned { get => _isPatterned; private set => Set(ref _isPatterned, value); }

    public string PeriodText { get => _periodText; private set => Set(ref _periodText, value); }

    /// <summary>The whole log, for the log box when it takes everything again, and for Copy log.</summary>
    public string LogText => _toy.Log.Lines.Count == 0 ? "Nothing yet" : _toy.Log.Text;

    /// <summary>
    /// Raised with text to add to the end of the log box, or with reload set
    /// when the box should take <see cref="LogText"/> whole. An event rather
    /// than a bound property, as in Issun: setting 200 lines again at every new
    /// one would lose the box's scroll position and selection.
    /// </summary>
    public event Action<string, bool>? LogUpdated;

    /// <summary>Whether Copy log worked, for three seconds after it's pressed. Empty the rest of the time.</summary>
    public string CopyResult { get => _copyResult; private set => Set(ref _copyResult, value); }

    /// <summary>
    /// True while the toy is running. The window keeps the PC and its screen
    /// awake for as long: a sleeping PC drops the connection, and a locked
    /// screen puts Stop out of reach.
    /// </summary>
    public bool KeepAwake { get => _keepAwake; private set => Set(ref _keepAwake, value); }

    public string Version => TunerInfo.Version;

    // -- What the window can change. Each control changes its own part of the toy (ControlViewModel).

    public int PatternIndex
    {
        get => _patternIndex;
        set
        {
            // A RadioButtons with nothing chosen reports -1. Not a pattern.
            if (value >= 0 && value < VibePatterns.All.Length && VibePatterns.All[value] != _toy.Pattern)
                _toy.Pattern = VibePatterns.All[value];
            Refresh();
            PutBack(value != _patternIndex);
        }
    }

    /// <summary>Seconds per pattern cycle, in half seconds from 0.5 to 8.</summary>
    public double Period
    {
        get => _period;
        set
        {
            if (!double.IsNaN(value))
            {
                var halves = Math.Round(value * 2, MidpointRounding.AwayFromZero) / 2;
                _toy.Period = Math.Clamp(halves, MinPeriod, MaxPeriod);
            }
            Refresh();
            PutBack(value != _period);
        }
    }

    /// <summary>The log box takes no lines while it's closed, and takes the whole log once when it's opened.</summary>
    public bool LogExpanded
    {
        get => _logExpanded;
        set
        {
            if (Set(ref _logExpanded, value) && value && _logBoxStale)
                ReloadLog();
        }
    }

    public void ShowCopyResult(bool copied)
    {
        CopyResult = copied ? "Copied" : "Couldn't copy. Try again.";
        _copyResultUntil = _clock.Now + CopyResultSeconds;
    }

    /// <summary>Never refused: it has to work even if the window and the toy have somehow fallen out of step.</summary>
    public void Stop()
    {
        _toy.Stop();
        Refresh();
    }

    public void PowerOff()
    {
        _toy.PowerOff();
        Refresh();
    }

    /// <summary>The window's timer calls this every <see cref="TickEvery"/>.</summary>
    public void Tick()
    {
        _toy.Tick();
        Refresh();
    }

    private void OnRadioEvent(RadioEvent radioEvent)
    {
        _toy.HandleEvent(radioEvent);
        Refresh();
    }

    private void OnLogAdded(string line)
    {
        _logInBox++;
        if (_logExpanded)
            _logWaiting.Append('\n').Append(line);
        else
            _logBoxStale = true;
    }

    /// <summary>Hands the waiting lines to the log box, at most once in <see cref="LogEvery"/>.</summary>
    private void TakeLog()
    {
        var now = _clock.Now;
        if (_logWaiting.Length == 0 || !Toy.Due(_logDueAt, now))
            return;
        _logDueAt = now + LogEvery;
        if (!_logExpanded)
            _logBoxStale = true;   // the log closed before these lines went in
        else if (_logBoxStale || _logInBox > ToyLog.Limit + LogSlack)
            ReloadLog();
        else
            LogUpdated?.Invoke(_logWaiting.ToString(), false);
        _logWaiting.Clear();
    }

    /// <summary>
    /// Gives the box the whole log. A box that shows "Nothing yet" stays
    /// stale, so the first line takes the place of those words.
    /// </summary>
    private void ReloadLog()
    {
        _logWaiting.Clear();
        _logInBox = _toy.Log.Lines.Count;
        _logBoxStale = _logInBox == 0;
        LogUpdated?.Invoke("", true);
    }

    /// <summary>
    /// Copies the toy's state into the properties the window is bound to.
    /// Each one tells the window only if it actually changed, so calling this
    /// twenty times a second costs nothing.
    /// </summary>
    private void Refresh()
    {
        var link = _toy.Link;
        var ready = link == Link.Ready;

        Problem = link switch
        {
            Link.BluetoothOff => "Bluetooth is off. Turn it on in Settings or in Quick Settings.",
            Link.NotAllowed => "Windows is keeping this app from using Bluetooth. Check Privacy & security in Settings.",
            Link.Unsupported => "This app needs a Bluetooth 4.0 or newer adapter, and this PC doesn't have one.",
            _ => _toy.Problem,
        };
        (StatusTitle, StatusDetail) = link switch
        {
            Link.BluetoothOff or Link.NotAllowed or Link.Unsupported => ("", ""),
            Link.Searching => ("Looking for a toy", "Turn the toy on and keep it close."),
            Link.Connecting => ("Connecting to " + _toy.BluetoothName, ""),
            _ => (_toy.DisplayName, _toy.Battery is { } battery
                ? "Battery " + battery.ToString(CultureInfo.InvariantCulture) + "%"
                : "Connected"),
        };
        HasStatus = StatusTitle.Length > 0;
        IsWaiting = link is Link.Searching or Link.Connecting;

        IsReady = ready;
        CanTurnOff = _toy.CanPowerOff;

        // A toy with other features gets all its controls made again. Linked
        // motors changes only the vibration sliders, so the other controls
        // stay the same objects, and the window keeps their cards. After
        // IsReady, so that the window has moved focus off a control that goes
        // with a lost toy before the control is taken away.
        if (!ReferenceEquals(_controlsShown, _toy.Controls))
        {
            var kept = ReferenceEquals(_featuresShown, _toy.Features) ? Controls : [];
            _featuresShown = _toy.Features;
            _controlsShown = _toy.Controls;
            Controls = [.. _controlsShown.Select(control =>
                kept.FirstOrDefault(shown => shown.Control == control) ?? new ControlViewModel(control, _toy, Refresh))];
            Intensity = [.. Controls.Where(control => !control.Control.IsStroke)];
            Stroke = [.. Controls.Where(control => control.Control.IsStroke)];
        }
        foreach (var control in Controls)
            control.Refresh();
        HasIntensity = ready && Intensity.Count > 0;
        HasStroke = ready && Stroke.Count > 0;
        HasPatterns = ready && _toy.HasPatterns;

        Set(ref _patternIndex, Array.IndexOf(VibePatterns.All, _toy.Pattern), nameof(PatternIndex));
        IsPatterned = _toy.Pattern != VibePattern.Steady;
        Set(ref _period, _toy.Period, nameof(Period));
        PeriodText = _toy.Period.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        KeepAwake = ready && _toy.IsRunning;

        if (Toy.Due(_copyResultUntil, _clock.Now))
            CopyResult = "";
        TakeLog();
    }
}
