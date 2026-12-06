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
            ViewModel.PropertyChanged += (_, e) => Changed.Add(e.PropertyName ?? "");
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
    }

    [Fact]
    public void SaysWhatIsGoingOn()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(0.05);
        Assert.Equal("Looking for a toy", vm.StatusTitle);
        Assert.Equal("Turn the toy on and keep it close.", vm.StatusDetail);
        Assert.True(vm.HasStatusDetail);
        Assert.False(vm.HasProblem);
        Assert.False(vm.IsReady);

        screen.Run(1.5);
        Assert.Equal("Connecting to LVS-Edge36", vm.StatusTitle);
        Assert.False(vm.HasStatusDetail);
        Assert.False(vm.IsReady);

        screen.Run(0.7);
        Assert.Equal("Lovense Edge", vm.StatusTitle);
        Assert.Equal("Connected", vm.StatusDetail);
        Assert.True(vm.IsReady);
        Assert.True(vm.HasTwoMotors);
        Assert.Equal("Motor 1", vm.FirstMotorTitle);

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
        var cases = new (RadioTrouble Reason, string Title)[]
        {
            (RadioTrouble.Off, "Bluetooth is off"),
            (RadioTrouble.Missing, "No Bluetooth on this PC"),
            (RadioTrouble.Denied, "Bluetooth isn't allowed"),
        };
        foreach (var (reason, title) in cases)
        {
            toy.HandleEvent(new RadioEvent.Unavailable(reason, "whatever Windows said"));
            vm.Tick();
            Assert.Equal(title, vm.StatusTitle);
            Assert.True(vm.HasStatusDetail);
            Assert.True(vm.HasProblem);
            Assert.False(vm.IsReady);
        }
        toy.HandleEvent(new RadioEvent.Unavailable(RadioTrouble.Error, "Bluetooth didn't answer"));
        vm.Tick();
        Assert.Equal("Looking for a toy", vm.StatusTitle);
        Assert.Equal("Bluetooth didn't answer", vm.StatusDetail);
        Assert.False(vm.HasProblem);
    }

    [Fact]
    public void ASliderSetsALevelAndLinkedOnesMoveTogether()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(3);
        screen.Take();
        screen.Changed.Clear();

        vm.Level1 = 6;
        Assert.Equal(6, vm.Level1);
        Assert.Equal(6, vm.Level2);
        Assert.Equal("6", vm.Level1Text);
        Assert.Equal("6", vm.Level2Text);
        Assert.Contains("Level2", screen.Changed);
        Assert.True(vm.KeepAwake);
        screen.Run(0.1);
        Assert.Equal("Vibrate1:6; Vibrate2:6;", screen.Take());

        vm.Linked = false;
        vm.Level2 = 11.4;
        Assert.Equal(6, vm.Level1);
        Assert.Equal(11, vm.Level2);
        screen.Run(0.1);
        Assert.Equal("Vibrate2:11;", screen.Take());

        vm.Stop();
        Assert.Equal(0, vm.Level1);
        Assert.Equal(0, vm.Level2);
        Assert.False(vm.KeepAwake);
        Assert.Equal("Vibrate1:0; Vibrate2:0;", screen.Take());
    }

    [Fact]
    public void ASliderMovedWithNoToyIsPutBack()
    {
        var screen = new Screen();
        var vm = screen.ViewModel;
        screen.Run(0.5);
        screen.Changed.Clear();
        vm.Level1 = 9;
        Assert.Equal(0, vm.Level1);
        Assert.Equal(0, screen.Toy.Base[0]);
        // The slider is told to read its value again, or it would stay at 9.
        Assert.Contains("Level1", screen.Changed);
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
        Assert.False(vm.HasTwoMotors);
        Assert.Equal("Level", vm.FirstMotorTitle);
        screen.Take();
        vm.Level1 = 4;
        screen.Run(0.1);
        Assert.Equal("Vibrate:4;", screen.Take());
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
        vm.Level1 = 10;
        screen.Run(0.1);
        vm.PowerOff();
        screen.Run(0.5);
        Assert.False(vm.IsReady);
        Assert.False(vm.HasTwoMotors);
        Assert.Equal("Looking for a toy", vm.StatusTitle);
        Assert.Equal(0, vm.Level1);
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
        vm.Level1 = 5;
        screen.Run(1);
        Assert.True(updates.Count is > 0 and <= 5, string.Join(" | ", updates));
        Assert.DoesNotContain("reload", updates);
        var added = string.Concat(updates);
        Assert.Contains("→ Vibrate1:5", added);
        Assert.Contains("← Vibrate2:5", added);

        // Closed, it takes nothing, and once opened again it takes everything.
        vm.LogExpanded = false;
        updates.Clear();
        vm.Level1 = 7;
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
