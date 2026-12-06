using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Tuner.Core;

/// <summary>The same base Issun's view models have (its ViewModels/Observable.cs).</summary>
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
    /// <summary>Segoe Fluent Icons: Bluetooth, and Warning.</summary>
    private const string BluetoothGlyph = "";
    private const string WarningGlyph = "";

    public const double MinPeriod = 0.5;
    public const double MaxPeriod = 8.0;

    private readonly Toy _toy;
    private int _logRevision = -1;

    private string _statusGlyph = BluetoothGlyph;
    private string _statusTitle = "";
    private string _statusDetail = "";
    private bool _hasStatusDetail;
    private bool _isReady;
    private bool _hasTwoMotors;
    private string _firstMotorTitle = "Level";
    private double _level1;
    private double _level2;
    private string _level1Text = "0";
    private string _level2Text = "0";
    private bool _linked = true;
    private int _patternIndex;
    private bool _isPatterned;
    private double _period = 2.0;
    private string _periodText = "";
    private string _logText = "";
    private bool _keepAwake;

    public MainViewModel(Toy toy, IRadio radio)
    {
        _toy = toy;
        PatternTitles = VibePatterns.All.Select(pattern => pattern.Title()).ToArray();
        radio.Event += OnRadioEvent;
        Refresh();
    }

    // -- What the window shows

    public string StatusGlyph { get => _statusGlyph; private set => Set(ref _statusGlyph, value); }

    public string StatusTitle { get => _statusTitle; private set => Set(ref _statusTitle, value); }

    public string StatusDetail { get => _statusDetail; private set => Set(ref _statusDetail, value); }

    public bool HasStatusDetail { get => _hasStatusDetail; private set => Set(ref _hasStatusDetail, value); }

    /// <summary>The sliders, the patterns and Stop are only there for a toy that is ready.</summary>
    public bool IsReady { get => _isReady; private set => Set(ref _isReady, value); }

    public bool HasTwoMotors { get => _hasTwoMotors; private set => Set(ref _hasTwoMotors, value); }

    /// <summary>
    /// "Motor 1" on a two-motor toy, "Level" on a one-motor one. Which motor
    /// is which on the Edge 2 hasn't been checked against a real toy: run one
    /// slider at a time, feel which end moves, and rename these.
    /// </summary>
    public string FirstMotorTitle { get => _firstMotorTitle; private set => Set(ref _firstMotorTitle, value); }

    public string SecondMotorTitle => "Motor 2";

    public string Level1Text { get => _level1Text; private set => Set(ref _level1Text, value); }

    public string Level2Text { get => _level2Text; private set => Set(ref _level2Text, value); }

    public IReadOnlyList<string> PatternTitles { get; }

    /// <summary>The cycle slider is only there for a pattern that has a cycle.</summary>
    public bool IsPatterned { get => _isPatterned; private set => Set(ref _isPatterned, value); }

    public string PeriodText { get => _periodText; private set => Set(ref _periodText, value); }

    public string LogText { get => _logText; private set => Set(ref _logText, value); }

    /// <summary>
    /// True while the toy is running. The window keeps the PC and its screen
    /// awake for as long: a sleeping PC drops the connection, and a locked
    /// screen puts Stop out of reach.
    /// </summary>
    public bool KeepAwake { get => _keepAwake; private set => Set(ref _keepAwake, value); }

    public string Version => TunerInfo.Display;

    // -- What the window can change

    /// <summary>A slider's value. Sliders work in doubles; the toy takes whole levels.</summary>
    public double Level1
    {
        get => _level1;
        set => SetLevel(value, 0);
    }

    public double Level2
    {
        get => _level2;
        set => SetLevel(value, 1);
    }

    public bool Linked
    {
        get => _linked;
        set
        {
            _toy.Linked = value;
            Refresh();
        }
    }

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

    /// <summary>The window's timer calls this every 50 ms.</summary>
    public void Tick()
    {
        _toy.Tick();
        Refresh();
    }

    private void SetLevel(double value, int motor, [CallerMemberName] string? name = null)
    {
        if (!double.IsNaN(value))
            _toy.SetLevel((int)Math.Round(value, MidpointRounding.AwayFromZero), motor);
        Refresh();
        PutBack(value != (motor == 0 ? _level1 : _level2), name);
    }

    /// <summary>
    /// When what the window asked for isn't what it got (a slider moved with
    /// no toy to move, a value out of range), the control is told to read its
    /// property again, or it would go on showing what was asked for.
    /// </summary>
    private void PutBack(bool refused, [CallerMemberName] string? name = null)
    {
        if (refused)
            Raise(name);
    }

    private void OnRadioEvent(RadioEvent radioEvent)
    {
        _toy.HandleEvent(radioEvent);
        Refresh();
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

        StatusGlyph = link is Link.BluetoothOff or Link.NotAllowed or Link.Unsupported ? WarningGlyph : BluetoothGlyph;
        StatusTitle = link switch
        {
            Link.BluetoothOff => "Bluetooth is off",
            Link.NotAllowed => "Bluetooth isn't allowed",
            Link.Unsupported => "No Bluetooth on this PC",
            Link.Searching => "Looking for a toy",
            Link.Connecting => "Connecting to " + _toy.BluetoothName,
            _ => _toy.DisplayName,
        };
        var detail = link switch
        {
            Link.BluetoothOff => "Turn it on in Settings or in Quick Settings.",
            Link.NotAllowed => "Windows is keeping this app from using Bluetooth. Check Privacy & security in Settings.",
            Link.Unsupported => "This app needs a Bluetooth 4.0 or newer adapter.",
            Link.Searching => _toy.Problem.Length > 0 ? _toy.Problem : "Turn the toy on and keep it close.",
            Link.Connecting => "",
            _ => _toy.Battery is { } battery
                ? "Battery " + battery.ToString(CultureInfo.InvariantCulture) + "%"
                : "Connected",
        };
        StatusDetail = detail;
        HasStatusDetail = detail.Length > 0;

        IsReady = ready;
        HasTwoMotors = ready && _toy.MotorCount > 1;
        FirstMotorTitle = _toy.MotorCount > 1 ? "Motor 1" : "Level";

        Set(ref _level1, _toy.Base[0], nameof(Level1));
        Set(ref _level2, _toy.Base[1], nameof(Level2));
        Level1Text = _toy.Base[0].ToString(CultureInfo.InvariantCulture);
        Level2Text = _toy.Base[1].ToString(CultureInfo.InvariantCulture);
        Set(ref _linked, _toy.Linked, nameof(Linked));

        Set(ref _patternIndex, Array.IndexOf(VibePatterns.All, _toy.Pattern), nameof(PatternIndex));
        IsPatterned = _toy.Pattern != VibePattern.Steady;
        Set(ref _period, _toy.Period, nameof(Period));
        PeriodText = _toy.Period.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        KeepAwake = ready && _toy.IsRunning;

        if (_toy.Log.Revision != _logRevision)
        {
            _logRevision = _toy.Log.Revision;
            LogText = _toy.Log.Lines.Count == 0 ? "Nothing yet" : _toy.Log.Text;
        }
    }
}
