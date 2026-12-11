namespace Tuner.Core.Tests;

/// <summary>
/// The rules CLAUDE.md gives for the toy, each as a short test that can be
/// read on its own. ParityTests.Sessions covers the same ground and more, by
/// transcript; these say what the rules are.
/// </summary>
public class ToyTests
{
    [Fact]
    public void StartsOutSearchingWithNothingToSay()
    {
        var rig = new Rig();
        Assert.Equal(Link.Searching, rig.Toy.Link);
        Assert.False(rig.Toy.Send(Lovense.Battery));
        rig.Step(1);
        Assert.Equal("", rig.Take());
    }

    [Fact]
    public void ConnectingAsksWhatTheToyIs()
    {
        var rig = new Rig();
        rig.Toy.HandleEvent(new RadioEvent.Found(1, "LVS-Edge36"));
        Assert.Equal(Link.Connecting, rig.Toy.Link);
        Assert.Equal("LVS-Edge36", rig.Toy.BluetoothName);
        rig.Toy.HandleEvent(new RadioEvent.Connected(1, SessionRunner.Services));
        Assert.False(rig.Toy.Send(Lovense.Battery), "nothing to write to yet");
        rig.Toy.HandleEvent(new RadioEvent.Using(1, SessionRunner.EdgeService));
        Assert.Equal("", rig.Take());
        rig.Toy.HandleEvent(new RadioEvent.Listening(1, null));
        Assert.Equal("DeviceType;", rig.Take());
    }

    [Fact]
    public void AnAnswerMakesItReady()
    {
        var rig = new Rig();
        rig.Connect();
        rig.Take();
        rig.Notify(Rig.Edge);
        Assert.Equal(Link.Ready, rig.Toy.Link);
        Assert.Equal("P", rig.Toy.Model);
        Assert.Equal("36", rig.Toy.Firmware);
        Assert.Equal("vibrate:0:20,vibrate:0:20,battery:0:100", Features.Spec(rig.Toy.Features));
        Assert.Equal("Lovense Edge", rig.Toy.DisplayName);
        Assert.True(rig.Toy.CanPowerOff);
        Assert.Equal("Battery;", rig.Take());
        // The first pump puts both motors at a known zero.
        rig.Step(0.1);
        Assert.Equal("Vibrate1:0; Vibrate2:0;", rig.Take());
    }

    [Fact]
    public void AsksFiveTimesThenGoesByTheName()
    {
        var rig = new Rig();
        rig.Connect("LVS-Edge36");
        rig.Run(2.45);
        Assert.Equal("DeviceType; DeviceType; DeviceType; DeviceType; DeviceType;", rig.Take());
        Assert.Equal(Link.Connecting, rig.Toy.Link);
        rig.Step(0.05);
        Assert.Equal(Link.Ready, rig.Toy.Link);
        Assert.Equal("P", rig.Toy.Model);
        Assert.Contains("No DeviceType answer. Treating it as model P", rig.Said());
    }

    [Fact]
    public void LevelsGoOutOnThePumpAndOnlyWhenChanged()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.Linked = false;
        rig.Toy.SetLevel(5, 0);
        Assert.Equal("", rig.Take());  // nothing is written from the slider itself
        rig.Step(0.05);
        Assert.Equal("", rig.Take());  // the pump runs every tenth of a second, not every tick
        rig.Step(0.05);
        Assert.Equal("Vibrate1:5;", rig.Take());
        rig.Run(1);
        Assert.Equal("", rig.Take());  // an unchanged level is not written again
        rig.Toy.SetLevel(5, 1);
        rig.Toy.SetLevel(7, 1);
        rig.Toy.SetLevel(9, 1);
        rig.Step(0.1);
        Assert.Equal("Vibrate2:9;", rig.Take());  // a dragged slider sends where it ended up
    }

    [Fact]
    public void LinkedSlidersMoveTogether()
    {
        var rig = new Rig();
        rig.Ready();
        Assert.True(rig.Toy.Linked);
        rig.Toy.SetLevel(14, 1);
        Assert.Equal("14,14,0", Base(rig));
        rig.Toy.Linked = false;
        rig.Toy.SetLevel(3, 0);
        rig.Toy.SetLevel(4, 2);   // the third part is the battery
        rig.Toy.SetLevel(99, 1);  // clamped
        Assert.Equal("3,20,0", Base(rig));
    }

    [Fact]
    public void AOneMotorToyUsesOneCommand()
    {
        var rig = new Rig();
        rig.Ready(Rig.Hush, "LVS-Hush11");
        Assert.Equal("Lovense Hush", rig.Toy.DisplayName);
        Assert.Equal("vibrate:0:20,battery:0:100", Features.Spec(rig.Toy.Features));
        rig.Toy.SetLevel(8, 0);
        rig.Step(0.1);
        Assert.Equal("Vibrate:8;", rig.Take());
    }

    [Fact]
    public void StopIsWrittenAtOnce()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.SetLevel(12, 0);
        rig.Step(0.1);
        rig.Take();
        rig.Toy.Stop();
        Assert.Equal("Vibrate1:0; Vibrate2:0;", rig.Take());  // no waiting for the next pump
        Assert.False(rig.Toy.IsRunning);
    }

    [Fact]
    public void PowerOffStopsFirst()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.SetLevel(12, 0);
        rig.Step(0.1);
        rig.Take();
        rig.Toy.PowerOff();
        Assert.Equal("Vibrate1:0; Vibrate2:0; PowerOff;", rig.Take());
    }

    [Fact]
    public void LosingTheToyZeroesTheSliders()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.SetLevel(15, 0);
        rig.Toy.Pattern = VibePattern.Wave;
        rig.Step(0.1);
        rig.Take();
        rig.Toy.HandleEvent(new RadioEvent.Ended(1, "Disconnected"));
        Assert.Equal(Link.Searching, rig.Toy.Link);
        Assert.Equal("", Base(rig));
        Assert.Empty(rig.Toy.Features);
        Assert.Equal("", rig.Toy.Model);
        Assert.Equal("", rig.Toy.BluetoothName);
        Assert.Null(rig.Toy.Battery);
        rig.Run(2);
        Assert.Equal("", rig.Take());  // nothing is written to a toy that isn't there
        Assert.Equal(VibePattern.Wave, rig.Toy.Pattern);  // what the person chose stays chosen
    }

    [Fact]
    public void ReconnectingNeverStartsTheToy()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.SetLevel(15, 0);
        rig.Step(0.1);
        rig.Toy.HandleEvent(new RadioEvent.Ended(1, "Disconnected"));
        // The connection dropped while a slider was still being dragged.
        rig.Toy.SetLevel(12, 0);
        Assert.Equal("", Base(rig));
        rig.Take();
        rig.Connect(conn: 2);
        rig.Toy.SetLevel(9, 0);
        Assert.Equal("", Base(rig));  // not until the toy is ready
        rig.Notify(Rig.Edge, conn: 2);
        rig.Run(1);
        Assert.Equal("DeviceType; Battery; Vibrate1:0; Vibrate2:0;", rig.Take());
    }

    [Fact]
    public void WordsFromAnOldConnectionChangeNothing()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.HandleEvent(new RadioEvent.Ended(1, "Disconnected"));
        rig.Connect(conn: 2);
        rig.Notify(Rig.Hush, conn: 1);
        Assert.Equal(Link.Connecting, rig.Toy.Link);
        rig.Toy.HandleEvent(new RadioEvent.Ended(1, "Disconnected"));
        Assert.Equal("LVS-Edge36", rig.Toy.BluetoothName);
        rig.Notify(Rig.Edge, conn: 2);
        Assert.Equal(Link.Ready, rig.Toy.Link);
        Assert.Equal("P", rig.Toy.Model);
    }

    [Fact]
    public void BluetoothTroubleShowsAsTheRightState()
    {
        var cases = new (RadioTrouble Reason, Link Link, string Problem)[]
        {
            (RadioTrouble.Off, Link.BluetoothOff, ""),
            (RadioTrouble.Missing, Link.Unsupported, ""),
            (RadioTrouble.Denied, Link.NotAllowed, ""),
            (RadioTrouble.Error, Link.Searching, "Bluetooth didn't answer"),
        };
        foreach (var (reason, link, problem) in cases)
        {
            var rig = new Rig();
            rig.Ready();
            rig.Toy.SetLevel(10, 0);
            rig.Toy.HandleEvent(new RadioEvent.Unavailable(reason, "Bluetooth didn't answer"));
            Assert.Equal(link, rig.Toy.Link);
            Assert.Equal(problem, rig.Toy.Problem);
            Assert.Equal("", Base(rig));
            rig.Toy.HandleEvent(new RadioEvent.Scanning());
            Assert.Equal(Link.Searching, rig.Toy.Link);
            Assert.Equal("", rig.Toy.Problem);
        }
    }

    [Fact]
    public void AFailedWriteIsSentAgain()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.Linked = false;
        rig.Toy.SetLevel(6, 0);
        rig.Step(0.1);
        Assert.Equal("Vibrate1:6;", rig.Take());
        rig.Toy.HandleEvent(new RadioEvent.WriteFailed(1, "Vibrate1:6;"u8.ToArray(), "Unreachable"));
        Assert.Contains("Couldn't send Vibrate1:6; (Unreachable)", rig.Said());
        rig.Step(0.1);
        Assert.Equal("Vibrate1:6; Vibrate2:0;", rig.Take());  // every level, since none is known any more
    }

    [Fact]
    public void RepliesSplitAcrossNotifications()
    {
        var rig = new Rig();
        rig.Connect();
        rig.Notify("P:36:00820");
        Assert.Equal(Link.Connecting, rig.Toy.Link);
        rig.Notify("59AD3BD;85;O");
        Assert.Equal(Link.Ready, rig.Toy.Link);
        Assert.Equal(85, rig.Toy.Battery);
        rig.Notify("K;");
        Assert.Equal("← OK", rig.Said()[^1]);
    }

    [Fact]
    public void TheToySayingItTurnsOffEndsTheConnection()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Toy.SetLevel(8, 0);
        rig.Step(0.1);
        rig.Take();
        rig.Notify("POWEROFF;");
        Assert.Equal(Link.Searching, rig.Toy.Link);
        Assert.Equal("", Base(rig));
        Assert.Equal("1", string.Join(" ", rig.Disconnected));  // the radio is told to let the connection go
        Assert.Equal("← POWEROFF | Turned off", string.Join(" | ", rig.Said()[^2..]));
        rig.Run(1);
        Assert.Equal("", rig.Take());  // nothing is written to a toy that has gone
        var lines = rig.Toy.Log.Lines.Count;
        rig.Toy.HandleEvent(new RadioEvent.Ended(1, "Disconnected"));
        Assert.Equal(lines, rig.Toy.Log.Lines.Count);  // the radio's word comes later and changes nothing
    }

    [Fact]
    public void AFirstBatteryReadingOfZeroIsAskedAgainSoon()
    {
        var rig = new Rig();
        rig.Connect();
        rig.Notify(Rig.Edge);
        rig.Notify("s0;");
        Assert.Null(rig.Toy.Battery);  // not shown
        rig.Step(0.1);  // the first pump
        rig.Take();
        rig.Run(4.8);
        Assert.Equal("", rig.Take());
        rig.Run(0.2);
        Assert.Equal("Battery;", rig.Take());  // five seconds later
        rig.Notify("78;");
        Assert.Equal(78, rig.Toy.Battery);
    }

    [Fact]
    public void EmptyRepliesAreSkipped()
    {
        var rig = new Rig();
        rig.Ready();
        rig.Notify("Vibrate1:3;;Vibrate2:3;;");
        rig.Notify(";");
        Assert.Equal("← Vibrate1:3 | ← Vibrate2:3", string.Join(" | ", rig.Said()[^2..]));
    }

    [Fact]
    public void TheLogKeepsTheLast200LinesAndPassesOnEveryOne()
    {
        var log = new ToyLog();
        var passed = new List<string>();
        log.Added += passed.Add;
        for (var index = 0; index < 450; index++)
            log.Add("line " + index);
        Assert.Equal(200, log.Lines.Count);
        Assert.EndsWith("line 250", log.Lines[0]);
        Assert.EndsWith("line 449", log.Lines[^1]);
        Assert.Equal(450, passed.Count);
        Assert.Equal(log.Lines[^1], passed[^1]);
    }

    [Fact]
    public void LogLinesStartWithTheTime()
    {
        var log = new ToyLog();
        log.Add("hello");
        // "HH:mm:ss.fff  hello"
        var line = log.Lines[0];
        Assert.Equal(19, line.Length);
        Assert.Equal(':', line[2]);
        Assert.Equal(':', line[5]);
        Assert.Equal('.', line[8]);
        Assert.Equal("  hello", line[12..]);
    }

    [Fact]
    public void ADescribedToyIsReadyOnItsFeaturesAlone()
    {
        var rig = new Rig();
        rig.Described(DemoToy.Nora);
        Assert.Equal(Link.Ready, rig.Toy.Link);
        Assert.Equal("Lovense Nora", rig.Toy.DisplayName);
        Assert.False(rig.Toy.CanPowerOff);
        rig.Toy.PowerOff();
        Assert.Equal("", rig.Take());  // nothing is asked of it in Lovense's words
    }

    [Fact]
    public void ADescribedToysValuesGoOutAsNumbersOnThePump()
    {
        var rig = new Rig();
        rig.Described(DemoToy.Nora);
        rig.Toy.SetLevel(8, 1);
        rig.Toy.SetReversed(true, 1);
        Assert.Empty(rig.Outputs);
        rig.Step(0.1);
        Assert.Equal([(1, 1, -8, 0)], rig.Outputs);
        Assert.Equal("→ Feature 1: rotate -8", rig.Said()[^1]);
    }

    [Fact]
    public void LinkedMotorsGoToTheSameShareOfTheirOwnRanges()
    {
        var rig = new Rig();
        rig.Described(DemoToy.VibSiren);
        rig.Toy.SetLevel(60, 1);
        Assert.Equal("60,60,0,0", Base(rig));
        rig.Step(0.1);
        Assert.Equal([(1, 0, 153, 0), (1, 1, 153, 0)], rig.Outputs);  // 60% of 255
    }

    [Fact]
    public void StopEndsEveryPartAtOnce()
    {
        var rig = new Rig();
        rig.Described(DemoToy.VibSiren);
        rig.Toy.SetLevel(60, 0);
        rig.Toy.SetLevel(1, 3);
        rig.Step(0.1);
        rig.Outputs.Clear();
        rig.Toy.Stop();
        Assert.Equal([(1, 0, 0, 0), (1, 1, 0, 0), (1, 3, 0, 0)], rig.Outputs);
        Assert.False(rig.Toy.IsRunning);
    }

    [Fact]
    public void StrokesTurnAtTopAndBottomAndStopWithStop()
    {
        var rig = new Rig();
        rig.Described(DemoToy.Keon);
        rig.Toy.SetTop(80);
        rig.Toy.SetBottom(20);
        rig.Toy.SetSpeed(60);
        Assert.True(rig.Toy.IsRunning);
        rig.Run(1);
        Assert.Equal([(1, 0, 79, 500), (1, 0, 20, 500)], rig.Outputs);  // to Top first, half a second each way
        rig.Toy.Stop();
        rig.Run(2);
        Assert.Equal(2, rig.Outputs.Count);  // no move after Stop
        Assert.False(rig.Toy.IsRunning);
    }

    [Fact]
    public void TopAndBottomStayApart()
    {
        var rig = new Rig();
        rig.Described(DemoToy.Keon);
        rig.Toy.SetBottom(100);
        Assert.Equal((100, 99), (rig.Toy.Top, rig.Toy.Bottom));
        rig.Toy.SetTop(0);
        Assert.Equal((100, 99), (rig.Toy.Top, rig.Toy.Bottom));
        rig.Toy.SetBottom(30);
        rig.Toy.SetTop(0);
        Assert.Equal((31, 30), (rig.Toy.Top, rig.Toy.Bottom));
    }

    [Fact]
    public void LosingADescribedToyForgetsItsFeatures()
    {
        var rig = new Rig();
        rig.Described(DemoToy.Keon);
        rig.Toy.SetSpeed(60);
        rig.Toy.HandleEvent(new RadioEvent.Ended(1, "Disconnected"));
        Assert.Empty(rig.Toy.Features);
        Assert.Equal(0, rig.Toy.Speed);
        Assert.Equal("Toy", rig.Toy.DisplayName);
        Assert.False(rig.Toy.CanPowerOff);
    }

    private static string Base(Rig rig) => string.Join(",", rig.Toy.Base);
}
