namespace Tuner.Core.Tests;

public class StartupOptionsTests
{
    private static string Problems(params string[] args) => string.Join(" | ", StartupOptions.Parse(args).Problems);

    [Fact]
    public void NothingMeansTheRealThing()
    {
        var options = StartupOptions.Parse([]);
        Assert.False(options.Demo);
        Assert.Null(options.ScreenshotPath);
        Assert.Equal(ThemeChoice.System, options.Theme);
        Assert.Equal("", Problems());
    }

    [Fact]
    public void AScreenshotTakesItsOwnOptions()
    {
        var options = StartupOptions.Parse(["--screenshot", "a.png", "--theme", "dark", "--demo-phase", "running", "--expanded", "--demo-toy", "hush"]);
        Assert.Equal("a.png", options.ScreenshotPath);
        Assert.Equal(ThemeChoice.Dark, options.Theme);
        Assert.Equal(DemoPhase.Running, options.DemoPhase);
        Assert.True(options.Expanded);
        Assert.Equal(DemoToy.Hush, options.DemoToy);
        Assert.Equal("", string.Join(" | ", options.Problems));
    }

    [Fact]
    public void EveryPretendToyHasAName()
    {
        foreach (var toy in Enum.GetValues<DemoToy>())
            Assert.Equal(toy, StartupOptions.Parse(["--demo", "--demo-toy", toy.ToString().ToLowerInvariant()]).DemoToy);
    }

    [Fact]
    public void EveryPhaseHasAName()
    {
        Assert.Equal(DemoPhase.Searching, StartupOptions.Parse(["--demo-phase", "searching"]).DemoPhase);
        Assert.Equal(DemoPhase.BluetoothOff, StartupOptions.Parse(["--demo-phase", "bluetooth-off"]).DemoPhase);
        Assert.Equal(DemoPhase.Ready, StartupOptions.Parse(["--demo-phase", "ready"]).DemoPhase);
        Assert.Equal(DemoPhase.Running, StartupOptions.Parse(["--demo-phase", "running"]).DemoPhase);
    }

    [Fact]
    public void AMistypedArgumentIsAProblem()
    {
        // Passed over, --screenshoot would open the window and start looking
        // for a real toy.
        Assert.Null(StartupOptions.Parse(["--screenshoot", "a.png"]).ScreenshotPath);
        Assert.Equal("unknown argument --screenshoot | unknown argument a.png", Problems("--screenshoot", "a.png"));
    }

    [Fact]
    public void AValueThatIsMissingOrWrongIsAProblem()
    {
        Assert.Equal("--screenshot needs a value", Problems("--screenshot", "--demo"));
        Assert.Equal("--theme takes light, dark or system, not blue", Problems("--theme", "blue"));
        Assert.Equal("--demo-toy takes edge, hush, nora, max, keon or vibsiren, not lush", Problems("--demo", "--demo-toy", "lush"));
        Assert.Equal("--demo-phase takes searching, bluetooth-off, ready or running, not later", Problems("--demo-phase", "later"));
    }
}
