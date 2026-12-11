namespace Tuner.Core.Tests;

public class VibePatternTests
{
    [Fact]
    public void TitlesInTheOrderTheWindowOffersThem()
    {
        Assert.Equal("Steady, Pulse, Wave, Climb", string.Join(", ", VibePatterns.All.Select(p => p.Title())));
    }

    [Fact]
    public void PulseIsOnThenOff()
    {
        Assert.Equal(1.0, VibePattern.Pulse.Strength(0.0, 2));
        Assert.Equal(1.0, VibePattern.Pulse.Strength(0.99, 2));
        Assert.Equal(0.0, VibePattern.Pulse.Strength(1.0, 2));
        Assert.Equal(0.0, VibePattern.Pulse.Strength(1.99, 2));
        Assert.Equal(1.0, VibePattern.Pulse.Strength(2.0, 2));
    }

    [Fact]
    public void ClimbBuildsThenDrops()
    {
        Assert.Equal(0.0, VibePattern.Climb.Strength(0, 4));
        Assert.Equal(0.75, VibePattern.Climb.Strength(3, 4));
        Assert.Equal(0.0, VibePattern.Climb.Strength(4, 4));
    }

    /// <summary>The table in ParityData can't hold a NaN, so these are here.</summary>
    [Fact]
    public void NonsenseTimesAndPeriodsMeanFull()
    {
        foreach (var pattern in VibePatterns.All)
        {
            Assert.Equal(1.0, pattern.Strength(1, 0));
            Assert.Equal(1.0, pattern.Strength(1, -2));
            Assert.Equal(1.0, pattern.Strength(-1, 2));
            Assert.Equal(1.0, pattern.Strength(double.NaN, 2));
            Assert.Equal(1.0, pattern.Strength(1, double.NaN));
        }
    }

    [Fact]
    public void LevelsRoundHalvesUp()
    {
        Assert.Equal(10, VibePatterns.Level(20, 0.5));
        Assert.Equal(3, VibePatterns.Level(5, 0.5));   // 2.5, where rounding to even would give 2
        Assert.Equal(1, VibePatterns.Level(1, 0.5));   // 0.5
        Assert.Equal(2, VibePatterns.Level(3, 0.5));   // 1.5
        Assert.Equal(255, VibePatterns.Level(255, 1));  // any motor's range, not only Lovense's
    }

    [Fact]
    public void StrengthsAndLevelsStayInRange()
    {
        foreach (var pattern in VibePatterns.All)
        {
            foreach (var period in new[] { 0.5, 2.0, 8.0 })
            {
                for (var tick = 0; tick < 400; tick++)
                {
                    var strength = pattern.Strength(tick * 0.1, period);
                    Assert.True(strength >= 0 && strength <= 1, $"{pattern} {period} {tick}: {strength}");
                    var level = VibePatterns.Level(20, strength);
                    Assert.True(level >= 0 && level <= 20, $"{pattern} {period} {tick}: {level}");
                }
            }
        }
    }
}
