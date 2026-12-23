using System.Text;

namespace Tuner.Core.Tests;

/// <summary>
/// The C# against the Python model (checks/model). The model is run where
/// this project can't be: against the Buttplug project's own Lovense test
/// cases, by checks/tests/test_model.py. Its answers are frozen into
/// ParityData.cs by checks/generate_parity.py, and each test here asks the C#
/// the same questions.
///
/// When one of these fails, the C# and the model disagree. Unless the rule
/// itself is meant to change, it is the C# that is wrong. If the rule is
/// meant to change, change the model and the Swift too (CLAUDE.md, "Keeping
/// the two apps in step").
/// </summary>
public class ParityTests
{
    [Fact]
    public void Services()
    {
        foreach (var uuid in ParityData.Services)
            Assert.True(Lovense.IsLovenseService(uuid), uuid);
        foreach (var uuid in ParityData.NotServices)
            Assert.False(Lovense.IsLovenseService(uuid), uuid);
    }

    [Fact]
    public void Names()
    {
        foreach (var (name, isLovense) in ParityData.Names)
            Assert.True(Lovense.IsLovenseName(name) == isLovense, name);
        Assert.False(Lovense.IsLovenseName(null));
    }

    [Fact]
    public void Replies()
    {
        foreach (var (text, kind, model, firmware, level, other) in ParityData.Replies)
        {
            var reply = Lovense.Parse(text);
            var got = $"{SessionRunner.LowerFirst(reply.Kind.ToString())}/{reply.Model}/{reply.Firmware}/{reply.Level}/{reply.Text}";
            var want = $"{kind}/{model}/{firmware}/{level}/{other}";
            Assert.True(want == got, $"\"{text}\": the model says {want}, the C# says {got}");
        }
    }

    [Fact]
    public void NameFallbacks()
    {
        foreach (var (name, model) in ParityData.NameFallbacks)
        {
            var got = Lovense.ModelFromBluetoothName(name);
            Assert.True(model == got, $"{name}: the model says {model ?? "null"}, the C# says {got ?? "null"}");
        }
    }

    [Fact]
    public void Models()
    {
        foreach (var (model, motors, friendly) in ParityData.Models)
        {
            Assert.True(motors == Lovense.MotorCount(model), $"motor count of \"{model}\"");
            Assert.True(friendly == Lovense.FriendlyName(model), $"name of \"{model}\"");
        }
    }

    [Fact]
    public void Commands()
    {
        foreach (var (level, all, first, second) in ParityData.Commands)
        {
            Assert.Equal(all, Lovense.VibrateAll(level));
            Assert.Equal(first, Lovense.Vibrate(1, level));
            Assert.Equal(second, Lovense.Vibrate(2, level));
        }
    }

    [Fact]
    public void Strengths()
    {
        foreach (var (pattern, time, period, strength) in ParityData.Strengths)
        {
            var got = Enum.Parse<VibePattern>(pattern, ignoreCase: true).Strength(time, period);
            // Not exact equality: the table is written to ten decimal places,
            // because Wave goes through a cosine and two machines' cosines can
            // differ in the last bit.
            Assert.True(Math.Abs(got - strength) < 1e-9,
                $"{pattern} at {time} s of a {period} s cycle: the model says {strength}, the C# says {got}");
        }
    }

    [Fact]
    public void Levels()
    {
        foreach (var (baseLevel, strength, level) in ParityData.Levels)
        {
            var got = VibePatterns.Level(baseLevel, strength);
            Assert.True(level == got, $"{baseLevel} x {strength}: the model says {level}, the C# says {got}");
        }
    }

    [Fact]
    public void ShortUuids()
    {
        foreach (var (uuid, shortened) in ParityData.ShortUuids)
            Assert.Equal(shortened, Toy.ShortUuid(uuid));
    }

    [Fact]
    public void MotorOf()
    {
        foreach (var (command, motor) in ParityData.MotorOf)
        {
            var got = Outbox.MotorOf(Encoding.ASCII.GetBytes(command));
            Assert.True(motor == got, $"\"{command}\": the model says {motor ?? "null"}, the C# says {got ?? "null"}");
        }
    }

    [Fact]
    public void LovenseFeatures()
    {
        foreach (var (model, spec) in ParityData.LovenseFeatures)
        {
            var got = Features.Spec(Lovense.Features(model));
            Assert.True(spec == got, $"\"{model}\": the model says {spec}, the C# says {got}");
        }
    }

    /// <summary>The controls each list of features gets, in order, with Linked motors on and off.</summary>
    [Fact]
    public void Controls()
    {
        foreach (var (spec, linked, want) in ParityData.Controls)
        {
            var got = string.Join(" | ", Features.Controls(Features.Parse(spec), linked).Select(c =>
                $"{SessionRunner.LowerFirst(c.Role.ToString())} {c.Feature} \"{c.Title}\" {c.Steps} {c.Step} {c.Offset} \"{c.Unit}\""));
            Assert.True(want == got, $"\"{spec}\"{(linked ? ", linked" : "")}:\n    the model: {want}\n    the C#:    {got}");
        }
    }

    [Fact]
    public void Values()
    {
        foreach (var (spec, position, reversed, value) in ParityData.Values)
        {
            var got = Features.Value(Features.Parse(spec)[0], position, reversed);
            Assert.True(value == got, $"{spec} at {position}{(reversed ? ", reversed" : "")}: the model says {value}, the C# says {got}");
        }
    }

    [Fact]
    public void PercentValues()
    {
        foreach (var (spec, percent, value) in ParityData.PercentValues)
        {
            var got = Features.PercentValue(Features.Parse(spec)[0], percent);
            Assert.True(value == got, $"{spec} at {percent}%: the model says {value}, the C# says {got}");
        }
    }

    [Fact]
    public void Texts()
    {
        foreach (var (spec, position, shown) in ParityData.Texts)
        {
            var got = Features.Text(Features.Controls(Features.Parse(spec), linked: false)[0], position);
            Assert.True(shown == got, $"{spec} at {position}: the model says \"{shown}\", the C# says \"{got}\"");
        }
    }

    /// <summary>
    /// Whole sessions with a toy, played to <see cref="Toy"/> and compared
    /// with what the model did, line by line. The three whose names start
    /// "buttplug:" are Buttplug's own test cases.
    /// </summary>
    [Fact]
    public void Sessions()
    {
        var problems = new List<string>();
        foreach (var (name, script, transcript) in ParityData.Sessions)
        {
            List<string> got;
            try
            {
                got = SessionRunner.Play(script);
            }
            catch (Exception ex)
            {
                problems.Add($"\"{name}\" threw {ex.GetType().Name}: {ex.Message}");
                continue;
            }

            var shared = Math.Min(got.Count, transcript.Length);
            var line = 0;
            while (line < shared && got[line] == transcript[line])
                line++;
            if (line == transcript.Length && line == got.Count)
                continue;

            var want = line < transcript.Length ? transcript[line] : "(nothing more)";
            var have = line < got.Count ? got[line] : "(nothing more)";
            problems.Add($"\"{name}\", transcript line {line + 1}:\n    the model: {want}\n    the C#:    {have}");
        }
        Assert.True(problems.Count == 0,
            $"{problems.Count} of {ParityData.Sessions.Length} sessions differ from the model.\n" + string.Join("\n", problems));
    }
}
