using System.Text;

namespace Tuner.Core.Tests;

public class OutboxTests
{
    private static Outbox Holding(params string[] commands)
    {
        var outbox = new Outbox();
        foreach (var command in commands)
            outbox.Add(Encoding.ASCII.GetBytes(command));
        return outbox;
    }

    private static string Drain(Outbox outbox)
    {
        var taken = new List<string>();
        while (outbox.TryTake(out var data))
            taken.Add(Encoding.ASCII.GetString(data));
        return string.Join(" ", taken);
    }

    [Fact]
    public void KeepsOrder()
    {
        var outbox = Holding("DeviceType;", "Battery;", "Vibrate1:3;", "PowerOff;");
        Assert.Equal(4, outbox.Count);
        Assert.Equal("DeviceType; Battery; Vibrate1:3; PowerOff;", Drain(outbox));
        Assert.False(outbox.TryTake(out _));
    }

    [Fact]
    public void ANewerLevelReplacesTheOneStillWaiting()
    {
        var outbox = Holding("Vibrate1:3;", "Vibrate2:3;", "Battery;", "Vibrate1:9;", "Vibrate1:12;", "Vibrate2:0;");
        Assert.Equal("Vibrate1:12; Vibrate2:0; Battery;", Drain(outbox));
    }

    [Fact]
    public void OneMotorLevelsReplaceEachOtherToo()
    {
        Assert.Equal("Vibrate:4; Vibrate1:5;", Drain(Holding("Vibrate:3;", "Vibrate:4;", "Vibrate1:5;")));
    }

    [Fact]
    public void AWriteThatFailedGoesNextUnlessANewerLevelIsWaiting()
    {
        var outbox = Holding("Vibrate1:0;", "Battery;");
        outbox.PutBack(Encoding.ASCII.GetBytes("Vibrate1:12;"));
        outbox.PutBack(Encoding.ASCII.GetBytes("Vibrate2:12;"));
        outbox.PutBack(Encoding.ASCII.GetBytes("PowerOff;"));
        Assert.Equal("PowerOff; Vibrate2:12; Vibrate1:0; Battery;", Drain(outbox));
    }

    [Fact]
    public void OtherCommandsAreNeverDropped()
    {
        var outbox = Holding("Battery;", "Battery;", "DeviceType;", "DeviceType;");
        Assert.Equal(4, outbox.Count);
        outbox.Clear();
        Assert.Equal(0, outbox.Count);
    }
}
