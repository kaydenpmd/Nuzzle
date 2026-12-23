namespace Tuner.Core.Tests;

/// <summary>
/// The window's side of things, without a window: what it would show, and
/// what happens when its controls change. Run against the pretend toy.
/// </summary>
public class MainViewModelTests
{
    private sealed class Screen
    {
        public Screen(DemoToy toy = DemoToy.Edge)
        {
            Radio = new DemoRadio(Clock, toy);
            Toy = new Toy(Radio, Clock);
            ViewModel = new MainViewModel(Toy, Radio, Clock);
            ViewModel.PropertyChanged += (_, e) =>
            {
                Changed.Add(e.PropertyName ?? "");
                // Each control's own changes, as "Vibration Value".
                if (e.PropertyName is nameof(MainViewModel.Intensity) or nameof(MainViewModel.Stroke))
                {
                    foreach (var control in e.PropertyName == nameof(MainViewModel.Intensity) ? ViewModel.Intensity : ViewModel.Stroke)
                        control.PropertyChanged += (_, c) => Changed.Add(control.Title + " " + c.PropertyName);
                }
            };
            Radio.Start();
        }

        public ManualClock Clock { get; } = new();
        public DemoRadio Radio { get; }
        public Toy Toy { get; }
        public MainViewModel ViewModel { get; }
        public List<string> Changed { get; } = [];

        /// <summary>What the window's timer does every <see cref="MainViewModel.TickEvery"/>.</summary>
        public void Run(double seconds)
        {
            var ticks = (int)Math.Round(seconds / MainViewModel.TickEvery);
            for (var tick = 0; tick < ticks; tick++)
            {
                Clock.Advance(MainViewModel.TickEvery);
                Radio.Tick();
                ViewModel.Tick();
            }
        }

        public string Take()
        {
            var commands = string.Join(" ", Radio.Written);
            Radio.Written.Clear();
            return commands;
        }

        /// <summary>The control with this title, in either section.</summary>
        public ControlViewModel Control(string title) =>
            ViewModel.Controls.Single(control => control.Title == title);
    }

    private static string Titles(IEnumerable<ControlViewModel> controls) =>
        string.Join(", ", controls.Select(control => control.Title));

    [Fact]
    public void SaysWhatIsGoingOn()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(0.05);
        Assert.Equal("Looking for a toy", vm.StatusTitle);
        Assert.Equal("Turn the toy on and keep it close.", vm.StatusDetail);
        Assert.True(vm.HasStatus);
        Assert.True(vm.IsWaiting);
        Assert.Equal("", vm.Problem);
        Assert.False(vm.IsReady);

        screen.Run(1.5);
        Assert.Equal("Connecting to LVS-Edge36", vm.StatusTitle);
        Assert.Equal("", vm.StatusDetail);
        Assert.True(vm.IsWaiting);
        Assert.False(vm.IsReady);

        screen.Run(0.7);
        Assert.Equal("Lovense Edge", vm.StatusTitle);
        Assert.Equal("Connected", vm.StatusDetail);
        Assert.True(vm.IsReady);
        Assert.False(vm.IsWaiting);
        Assert.True(vm.CanTurnOff);
        Assert.Equal("Linked motors, Vibration", Titles(vm.Intensity));
        Assert.True(vm.HasIntensity);
        Assert.False(vm.HasStroke);
        Assert.True(vm.HasPatterns);

        screen.Run(0.1);
        Assert.Equal("Battery 85%", vm.StatusDetail);
    }

    [Fact]
    public void BluetoothTroubleIsSaidPlainly()
    {
        var clock = new ManualClock();
        var radio = new DemoRadio(clock);
        var toy = new Toy(radio, clock);
        var vm = new MainViewModel(toy, radio, clock);
        var cases = new (RadioTrouble Reason, string Problem)[]
        {
            (RadioTrouble.Off, "Bluetooth is off. Turn it on in Settings or in Quick Settings."),
            (RadioTrouble.Missing, "This app needs a Bluetooth 4.0 or newer adapter, and this PC doesn't have one."),
            (RadioTrouble.Denied, "Windows is keeping this app from using Bluetooth. Check Privacy & security in Settings."),
        };
        foreach (var (reason, problem) in cases)
        {
            toy.HandleEvent(new RadioEvent.Unavailable(reason, "whatever Windows said"));
            vm.Tick();
            Assert.Equal(problem, vm.Problem);
            // The window isn't looking for a toy, so it doesn't say it is.
            Assert.False(vm.HasStatus);
            Assert.False(vm.IsReady);
        }

        // Something else, which the radio tries again after. The window says
        // what happened, and that it's still looking.
        toy.HandleEvent(new RadioEvent.Unavailable(RadioTrouble.Error, "Bluetooth didn't answer"));
        vm.Tick();
        Assert.Equal("Bluetooth didn't answer", vm.Problem);
        Assert.True(vm.HasStatus);
        Assert.Equal("Looking for a toy", vm.StatusTitle);

        toy.HandleEvent(new RadioEvent.Scanning());
        vm.Tick();
        Assert.Equal("", vm.Problem);
        Assert.Equal("Looking for a toy", vm.StatusTitle);
    }

    [Fact]
    public void OneSliderMovesLinkedMotorsAndEachHasItsOwnWithoutTheSwitch()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(3);
        screen.Take();
        screen.Changed.Clear();
        var linked = screen.Control("Linked motors");
        var both = screen.Control("Vibration");
        Assert.True(linked.IsSwitch);
        Assert.True(linked.IsOn);
        Assert.False(both.IsSwitch);
        Assert.Equal((20, 1, 5), (both.Maximum, both.StepFrequency, both.LargeChange));

        both.Value = 6;
        Assert.Equal(6, both.Value);
        Assert.Equal("6", both.ValueText);
        Assert.Contains("Vibration Value", screen.Changed);
        Assert.True(vm.KeepAwake);
        screen.Run(0.1);
        Assert.Equal("Vibrate1:6; Vibrate2:6;", screen.Take());

        // Off, each motor's own slider comes back at its level. The switch is
        // the same object, so the window keeps its card and the focus on it.
        linked.IsOn = false;
        Assert.Equal("Linked motors, Vibration 1, Vibration 2", Titles(vm.Intensity));
        Assert.Same(linked, screen.Control("Linked motors"));
        Assert.False(linked.IsOn);
        var first = screen.Control("Vibration 1");
        var second = screen.Control("Vibration 2");
        Assert.Equal((6, 6), (first.Value, second.Value));
        second.Value = 11.4;
        Assert.Equal((6, 11), (first.Value, second.Value));
        screen.Run(0.1);
        Assert.Equal("Vibrate2:11;", screen.Take());

        // On again, the slider shows the stronger motor's level, and nothing
        // moves until it does. The binding sending 11 back isn't a move.
        linked.IsOn = true;
        Assert.Equal("Linked motors, Vibration", Titles(vm.Intensity));
        Assert.Same(linked, screen.Control("Linked motors"));
        both = screen.Control("Vibration");
        Assert.Equal(11, both.Value);
        both.Value = 11;
        screen.Run(0.1);
        Assert.Equal("", screen.Take());
        both.Value = 12;
        screen.Run(0.1);
        Assert.Equal("Vibrate1:12; Vibrate2:12;", screen.Take());

        vm.Stop();
        Assert.Equal(0, both.Value);
        Assert.True(linked.IsOn);  // Stop leaves the switch that links the motors as it was
        Assert.False(vm.KeepAwake);
        Assert.Equal("Vibrate1:0; Vibrate2:0;", screen.Take());
    }

    /// <summary>A lost toy comes back stopped, with the switch and the one slider as they were.</summary>
    [Fact]
    public void LinkedMotorsStayLinkedWhenTheConnectionDrops()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(3);
        var linked = screen.Control("Linked motors");
        screen.Control("Vibration").Value = 9;
        screen.Run(0.1);
        screen.Take();

        screen.Radio.Disconnect(1);
        screen.Run(0.05);
        Assert.False(vm.IsReady);
        Assert.Empty(vm.Controls);

        screen.Run(5);
        Assert.True(vm.IsReady);
        Assert.Equal("Linked motors, Vibration", Titles(vm.Intensity));
        Assert.NotSame(linked, screen.Control("Linked motors"));  // and so a new card (HISTORY.md, Dec 11, 2026)
        Assert.True(screen.Control("Linked motors").IsOn);
        Assert.Equal(0, screen.Control("Vibration").Value);
        Assert.False(vm.KeepAwake);
        Assert.Equal("DeviceType; Battery; Vibrate1:0; Vibrate2:0;", screen.Take());
    }

    /// <summary>The log's line for a slider is written when its Value changes, and has to say the new value.</summary>
    [Fact]
    public void ASlidersTextIsNewByTheTimeItsValueIsAnnounced()
    {
        var screen = new Screen();
        screen.Run(3);
        var first = screen.Control("Vibration");
        var heard = new List<string>();
        first.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ControlViewModel.Value))
                heard.Add(first.ValueText);
        };
        first.Value = 7;
        Assert.Equal(["7"], heard);
    }

    [Fact]
    public void AValueTheToyDoesNotTakeIsPutBack()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(3);
        var first = screen.Control("Vibration");
        screen.Changed.Clear();
        first.Value = 25;
        Assert.Equal(20, first.Value);
        // The slider is told to read its value again, or it would stay at 25.
        Assert.Contains("Vibration Value", screen.Changed);

        // A slider left over from a toy that has gone moves nothing.
        vm.PowerOff();
        screen.Run(0.5);
        Assert.Empty(vm.Intensity);
        screen.Changed.Clear();
        first.Value = 9;
        Assert.Empty(screen.Toy.Base);
        Assert.Equal(0, first.Value);
        Assert.Contains("Vibration Value", screen.Changed);
        Assert.False(vm.KeepAwake);
    }

    [Fact]
    public void AOneMotorToyGetsOneSlider()
    {
        var screen = new Screen(DemoToy.Hush);
        var vm = screen.ViewModel;
        screen.Run(3);
        Assert.Equal("Lovense Hush", vm.StatusTitle);
        Assert.True(vm.IsReady);
        Assert.Equal("Vibration", Titles(vm.Intensity));
        screen.Take();
        screen.Control("Vibration").Value = 4;
        screen.Run(0.1);
        Assert.Equal("Vibrate:4;", screen.Take());
    }

    [Fact]
    public void ThePretendNoraTurnsEitherWayAndCantBeTurnedOff()
    {
        var screen = new Screen(DemoToy.Nora);
        var vm = screen.ViewModel;
        screen.Run(3);
        Assert.Equal("Lovense Nora", vm.StatusTitle);
        Assert.Equal("Battery 85%", vm.StatusDetail);
        Assert.Equal("Vibration, Rotation, Reverse rotation", Titles(vm.Intensity));
        Assert.False(vm.CanTurnOff);
        Assert.True(vm.HasPatterns);
        Assert.False(vm.HasStroke);
        screen.Radio.Outputs.Clear();

        screen.Control("Rotation").Value = 8;
        screen.Control("Reverse rotation").IsOn = true;
        screen.Run(0.1);
        Assert.Equal([(1, -8, 0)], screen.Radio.Outputs);
        Assert.True(screen.Control("Reverse rotation").IsOn);
    }

    [Fact]
    public void ThePretendMaxShowsItsAirPumpInItsOwnSteps()
    {
        var screen = new Screen(DemoToy.Max);
        screen.Run(3);
        var pump = screen.Control("Air pump");
        Assert.Equal((3, 1, 1), (pump.Maximum, pump.StepFrequency, pump.LargeChange));
        pump.Value = 2;
        Assert.Equal("2", pump.ValueText);
    }

    [Fact]
    public void ThePretendVibSirenShowsPercentagesAndAHeatSwitch()
    {
        var screen = new Screen(DemoToy.VibSiren);
        var vm = screen.ViewModel;
        screen.Run(3);
        Assert.Equal("Connected", vm.StatusDetail);  // it has no battery to read
        Assert.Equal("Linked motors, Vibration, Oscillation, Heat", Titles(vm.Intensity));
        screen.Radio.Outputs.Clear();

        screen.Control("Vibration").Value = 60;
        Assert.Equal("60%", screen.Control("Vibration").ValueText);
        var heat = screen.Control("Heat");
        Assert.True(heat.IsSwitch);
        heat.IsOn = true;
        screen.Run(0.1);
        Assert.Equal([(0, 153, 0), (1, 153, 0), (3, 1, 0)], screen.Radio.Outputs);

        vm.Stop();
        Assert.False(heat.IsOn);
        Assert.False(vm.KeepAwake);

        // Turning the switch makes only the motors' sliders again.
        var oscillation = screen.Control("Oscillation");
        screen.Control("Linked motors").IsOn = false;
        Assert.Equal("Linked motors, Vibration 1, Vibration 2, Oscillation, Heat", Titles(vm.Intensity));
        Assert.Same(oscillation, screen.Control("Oscillation"));
        Assert.Same(heat, screen.Control("Heat"));
    }

    [Fact]
    public void ThePretendKeonStrokes()
    {
        var screen = new Screen(DemoToy.Keon);
        var vm = screen.ViewModel;
        screen.Run(3);
        Assert.Equal("Kiiroo Keon", vm.StatusTitle);
        Assert.False(vm.HasIntensity);
        Assert.False(vm.HasPatterns);
        Assert.False(vm.CanTurnOff);
        Assert.True(vm.HasStroke);
        Assert.Equal("Speed, Top, Bottom", Titles(vm.Stroke));
        var speed = screen.Control("Speed");
        Assert.Equal((120, 5, 30), (speed.Maximum, speed.StepFrequency, speed.LargeChange));
        Assert.Equal("0 per minute", speed.ValueText);
        Assert.Equal("100%", screen.Control("Top").ValueText);
        Assert.Equal("0%", screen.Control("Bottom").ValueText);
        screen.Radio.Outputs.Clear();

        speed.Value = 60;
        Assert.Equal("60 per minute", speed.ValueText);
        Assert.True(vm.KeepAwake);
        screen.Run(1);
        Assert.Equal([(0, 99, 500), (0, 0, 500)], screen.Radio.Outputs);

        // Bottom stays below Top.
        screen.Control("Bottom").Value = 100;
        Assert.Equal(99, screen.Control("Bottom").Value);

        vm.Stop();
        Assert.Equal(0, speed.Value);
        Assert.False(vm.KeepAwake);
    }

    [Fact]
    public void PatternsAndTheirCycle()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        Assert.Equal("Steady, Pulse, Wave, Climb", string.Join(", ", vm.PatternTitles));
        Assert.Equal(0, vm.PatternIndex);
        Assert.False(vm.IsPatterned);
        Assert.Equal("2.0 s", vm.PeriodText);

        vm.PatternIndex = 2;
        Assert.Equal(VibePattern.Wave, screen.Toy.Pattern);
        Assert.True(vm.IsPatterned);

        vm.Period = 3.26;
        Assert.Equal(3.5, vm.Period);
        Assert.Equal("3.5 s", vm.PeriodText);
        vm.Period = 99;
        Assert.Equal(8.0, vm.Period);
        vm.Period = 0;
        Assert.Equal(0.5, vm.Period);

        screen.Changed.Clear();
        vm.PatternIndex = -1;  // what a RadioButtons reports with nothing chosen
        Assert.Equal(2, vm.PatternIndex);
        Assert.Contains("PatternIndex", screen.Changed);
        vm.PatternIndex = 0;
        Assert.False(vm.IsPatterned);
    }

    [Fact]
    public void TurningTheToyOffHidesTheControls()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(3);
        screen.Control("Vibration").Value = 10;
        screen.Run(0.1);
        vm.PowerOff();
        screen.Run(0.5);
        Assert.False(vm.IsReady);
        Assert.False(vm.CanTurnOff);
        Assert.Empty(vm.Intensity);
        Assert.False(vm.HasIntensity);
        Assert.False(vm.HasPatterns);
        Assert.Equal("Looking for a toy", vm.StatusTitle);
        Assert.False(vm.KeepAwake);
    }

    [Fact]
    public void TheLogIsThereToRead()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        Assert.Equal("Nothing yet", vm.LogText);
        screen.Run(3);
        Assert.Contains("Found LVS-Edge36", vm.LogText);
        Assert.Contains("← P:36:0082059AD3BD", vm.LogText);
    }

    [Fact]
    public void TheLogBoxTakesNewLinesFiveTimesASecondAndOnlyWhileItIsOpen()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        var updates = new List<string>();
        vm.LogUpdated += (text, reload) => updates.Add(reload ? "reload" : text);

        screen.Run(3);
        Assert.Equal("", string.Join(" | ", updates));

        // Opened, it takes the whole log once.
        vm.LogExpanded = true;
        Assert.Equal("reload", string.Join(" | ", updates));
        updates.Clear();

        // Two motors' levels and the toy's echo of each are four lines,
        // handed over no closer together than a fifth of a second.
        screen.Run(1);
        screen.Control("Vibration").Value = 5;
        screen.Run(1);
        Assert.True(updates.Count is > 0 and <= 5, string.Join(" | ", updates));
        Assert.DoesNotContain("reload", updates);
        var added = string.Concat(updates);
        Assert.Contains("→ Vibrate1:5", added);
        Assert.Contains("← Vibrate2:5", added);

        // Closed, it takes nothing, and once opened again it takes everything.
        vm.LogExpanded = false;
        updates.Clear();
        screen.Control("Vibration").Value = 7;
        screen.Run(1);
        Assert.Equal("", string.Join(" | ", updates));
        vm.LogExpanded = true;
        Assert.Equal("reload", string.Join(" | ", updates));
    }

    [Fact]
    public void CopySaysForThreeSecondsWhetherItWorked()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        Assert.Equal("", vm.CopyResult);
        vm.ShowCopyResult(true);
        Assert.Equal("Copied", vm.CopyResult);
        screen.Run(2.9);
        Assert.Equal("Copied", vm.CopyResult);
        screen.Run(0.1);
        Assert.Equal("", vm.CopyResult);
        vm.ShowCopyResult(false);
        Assert.Equal("Couldn't copy. Try again.", vm.CopyResult);
    }

    [Fact]
    public void OnlyWhatChangedIsAnnounced()
    {
        var screen = new Screen();
        screen.Run(3);
        screen.Changed.Clear();
        screen.Run(5);
        // Five quiet seconds: a hundred ticks, and nothing for the window to redraw.
        Assert.Equal("", string.Join(", ", screen.Changed));
    }
}
