namespace Tuner.Core;

/// <summary>
/// One control in the window: the slider or the switch for one part of the
/// toy, or Linked motors, as <see cref="Features.Controls"/> lays them out.
/// The window's card for a control binds to this.
///
/// <see cref="MainViewModel"/> makes a new set whenever the toy's features
/// change, and new sliders for the motors whenever Linked motors is turned. It
/// keeps each in step with the toy at every tick. Which part of the toy a
/// control reads and moves is the toy's to say (<see cref="Toy.Position"/> and
/// <see cref="Toy.SetPosition"/>).
/// </summary>
public sealed class ControlViewModel : Observable
{
    private readonly Toy _toy;
    private readonly Action _changed;
    private double _value;
    private bool _isOn;

    /// <param name="changed">Called after each change the window asks for, to bring the whole window up to date: moving one vibration motor can move the others.</param>
    internal ControlViewModel(Control control, Toy toy, Action changed)
    {
        Control = control;
        _toy = toy;
        _changed = changed;
        Refresh();
    }

    public Control Control { get; }

    public string Title => Control.Title;

    public bool IsSwitch => !Control.IsSlider;

    public double Maximum => Control.Steps;

    public double StepFrequency => Control.Step;

    /// <summary>
    /// What Page Up and Page Down move: a quarter of the slider in whole
    /// steps, and at least one step. That is 5 of a Lovense toy's 20 steps, as
    /// before features.
    /// </summary>
    public double LargeChange => Math.Max(Control.Step, Control.Steps / 4 / Control.Step * Control.Step);

    /// <summary>A slider's position. Sliders work in doubles; the toy takes whole steps.</summary>
    public double Value
    {
        get => _value;
        set
        {
            if (!double.IsNaN(value))
                _toy.SetPosition(Control, (int)Math.Round(value, MidpointRounding.AwayFromZero));
            _changed();
            PutBack(value != _value);
        }
    }

    /// <summary>
    /// What a slider's number counts, for Narrator, which reads the number
    /// alone. A percentage needs none: its slider runs from 0 to 100.
    /// </summary>
    public string HelpText => Control.Unit switch
    {
        Features.PerMinute => "Strokes per minute.",
        Features.Celsius => "Degrees Celsius.",
        _ => "",
    };

    /// <summary>A slider's value as the window shows it beside the slider: "12", "45%", "60 per minute".</summary>
    public string ValueText => Features.Text(Control, (int)_value);

    /// <summary>A switch's state.</summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            _toy.SetPosition(Control, value ? 1 : 0);
            _changed();
            PutBack(value != _isOn);
        }
    }

    /// <summary>
    /// Copies the toy's state into the properties the control is bound to.
    /// Only for a control of the toy's current <see cref="Toy.Controls"/>.
    /// </summary>
    internal void Refresh()
    {
        var position = _toy.Position(Control);
        if (IsSwitch)
            Set(ref _isOn, position > 0, nameof(IsOn));
        // ValueText is worked out from Value, so it is new by the time
        // anything hears that Value changed: the log's line among them.
        else if (Set(ref _value, position, nameof(Value)))
            Raise(nameof(ValueText));
    }
}
