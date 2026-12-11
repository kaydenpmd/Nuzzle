namespace Tuner.Core.Tests;

/// <summary>
/// A whole session against the pretend toy that <c>--demo</c> uses: the
/// <see cref="Toy"/> and an <see cref="IRadio"/> wired together the way the
/// app wires them, with a clock the test moves.
/// </summary>
public class DemoRadioTests
{
    private sealed class Session
    {
        public Session(DemoToy toy = DemoToy.Edge)
        {
            Radio = new DemoRadio(Clock, toy);
            Toy = new Toy(Radio, Clock);
            Radio.Event += Toy.HandleEvent;
            Radio.Start();
        }

        public ManualClock Clock { get; } = new();
        public DemoRadio Radio { get; }
        public Toy Toy { get; }

        /// <summary>What the app's timer does every <see cref="MainViewModel.TickEvery"/>.</summary>
        public void Run(double seconds)
        {
            var ticks = (int)Math.Round(seconds / MainViewModel.TickEvery);
            for (var tick = 0; tick < ticks; tick++)
            {
                Clock.Advance(MainViewModel.TickEvery);
                Radio.Tick();
                Toy.Tick();
            }
        }

        public string Take()
        {
            var commands = string.Join(" ", Radio.Written);
            Radio.Written.Clear();
            return commands;
        }

        /// <summary>The toy's log without its times.</summary>
        public List<string> Said() => Toy.Log.Lines.Select(SessionRunner.Said).ToList();
    }

    [Fact]
    public void TheDemoToyIsFoundIdentifiedAndDriven()
    {
        var session = new Session();
        session.Run(0.05);
        Assert.Equal(Link.Searching, session.Toy.Link);
        session.Run(1.5);
        Assert.Equal(Link.Connecting, session.Toy.Link);
        Assert.Equal("LVS-Edge36", session.Toy.BluetoothName);
        session.Run(1.0);
        Assert.Equal(Link.Ready, session.Toy.Link);
        Assert.Equal("Lovense Edge", session.Toy.DisplayName);
        Assert.Equal(85, session.Toy.Battery);
        Assert.Equal("DeviceType; Battery; Vibrate1:0; Vibrate2:0;", session.Take());

        session.Toy.Linked = false;
        session.Toy.SetLevel(7, 1);
        session.Run(0.1);
        Assert.Equal("Vibrate2:7;", session.Take());
        session.Run(0.1);
        Assert.Equal("← Vibrate2:7", session.Said()[^1]);  // echoed as the Edge 2 does, the empty reply after it skipped
        session.Toy.Stop();
        Assert.Equal("Vibrate2:0;", session.Take());
    }

    [Fact]
    public void TurnedOffItGoesAwayAndComesBackStopped()
    {
        var session = new Session();
        session.Run(3);
        session.Toy.SetLevel(12, 0);
        session.Run(0.1);
        session.Take();

        session.Toy.PowerOff();
        Assert.Equal("Vibrate1:0; Vibrate2:0; PowerOff;", session.Take());
        session.Run(0.5);
        Assert.Equal(Link.Searching, session.Toy.Link);
        Assert.Empty(session.Toy.Base);
        Assert.Contains("← POWEROFF", session.Said());
        Assert.Contains("Turned off", session.Said());

        session.Run(5);
        Assert.Equal(Link.Ready, session.Toy.Link);
        Assert.Equal("DeviceType; Battery; Vibrate1:0; Vibrate2:0;", session.Take());
    }

    [Fact]
    public void TheDemoHushHasOneMotor()
    {
        var session = new Session(DemoToy.Hush);
        session.Run(3);
        Assert.Equal("Lovense Hush", session.Toy.DisplayName);
        Assert.Equal("vibrate:0:20,battery:0:100", Features.Spec(session.Toy.Features));
        session.Take();
        session.Toy.SetLevel(4, 0);
        session.Run(0.1);
        Assert.Equal("Vibrate:4;", session.Take());
    }

    [Fact]
    public void TheOtherPretendToysSayWhatTheyCanDo()
    {
        foreach (var (toy, (name, spec)) in DemoRadio.Pretend)
        {
            var session = new Session(toy);
            session.Run(1.5);
            Assert.Equal(Link.Connecting, session.Toy.Link);
            session.Run(0.6);
            Assert.Equal(Link.Ready, session.Toy.Link);
            Assert.Equal(name, session.Toy.DisplayName);
            Assert.Equal(spec, Features.Spec(session.Toy.Features));
            Assert.False(session.Toy.CanPowerOff);
            session.Run(0.1);
            Assert.Equal(spec.Contains("battery") ? 85 : null, session.Toy.Battery);
            Assert.Equal("", session.Take());  // no Lovense words
        }
    }

    [Fact]
    public void ThePretendMaxIsSentNumbers()
    {
        var session = new Session(DemoToy.Max);
        session.Run(3);
        session.Radio.Outputs.Clear();
        session.Toy.SetLevel(2, 1);
        session.Run(0.1);
        Assert.Equal([(1, 2, 0)], session.Radio.Outputs);
        Assert.Equal("→ Feature 1: constrict 2", session.Said()[^1]);
    }

    [Fact]
    public async Task ClosedItSaysNoMore()
    {
        var session = new Session();
        session.Run(1);
        await session.Radio.CloseAsync(TimeSpan.FromSeconds(1));
        session.Run(5);
        Assert.Equal(Link.Searching, session.Toy.Link);
    }
}
