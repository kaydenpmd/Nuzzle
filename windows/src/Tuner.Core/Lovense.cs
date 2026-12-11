using System.Globalization;

namespace Tuner.Core;

public enum ReplyKind
{
    Ok,
    Error,
    /// <summary>e.g. "P:36:0082059AD3BD" is an Edge on firmware 36. <see cref="Reply.Model"/> and <see cref="Reply.Firmware"/> are set.</summary>
    DeviceType,
    /// <summary><see cref="Reply.Level"/> is 0...100.</summary>
    Battery,
    /// <summary>The toy is turning off, from its button or from <c>PowerOff;</c>.</summary>
    PowerOff,
    /// <summary><see cref="Reply.Text"/> is what the toy said.</summary>
    Other,
}

/// <summary>One reply from the toy. <see cref="Kind"/> says which of the other fields mean anything.</summary>
public readonly record struct Reply(ReplyKind Kind, string Model = "", string Firmware = "", int? Level = null, string Text = "");

/// <summary>
/// Everything this app knows about how Lovense toys talk, in one file.
///
/// Lovense toys speak plain text over Bluetooth LE: you write a short command
/// ending in a semicolon to one characteristic ("TX") and the toy answers on
/// another ("RX"). Nothing here is official. It comes from the Buttplug
/// project's protocol notes (buttplug.io/stpihkal/protocols/lovense) and its
/// device config, both checked on Nov 28, 2026. CLAUDE.md lists what was read.
///
/// This is ios/App/Lovense.swift in C#, name for name. checks/parity.py
/// compares the tables in the two files and in the Python model.
/// </summary>
public static class Lovense
{
    // -- Finding a toy

    /// <summary>Advertised names start with one of these, e.g. "LVS-Edge36".</summary>
    public static readonly string[] NamePrefixes = ["LVS-", "LOVE-"];

    // Service UUIDs, compared in upper case. First and second generation toys
    // use fixed services. Third generation toys (the Edge 2 among them) use
    // one of about forty UUIDs that differ only in their first group, so they
    // are matched by what they share.
    public const string FirstGenerationService = "FFF0";
    /// <summary>The same service spelled out in full, which is how Windows reports it.</summary>
    public const string FirstGenerationServiceLong = "0000FFF0-0000-1000-8000-00805F9B34FB";
    public const string SecondGenerationService = "6E400001-B5A3-F393-E0A9-E50E24DCCA9E";
    public const string ThirdGenerationSuffix = "-4BD4-BBD5-A6920E4C5653";

    public static bool IsLovenseName(string? name)
    {
        if (name is null)
            return false;
        foreach (var prefix in NamePrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public static bool IsLovenseService(string uuidString)
    {
        var uuid = uuidString.ToUpperInvariant();
        return uuid == FirstGenerationService
            || uuid == FirstGenerationServiceLong
            || uuid == SecondGenerationService
            || uuid.EndsWith(ThirdGenerationSuffix, StringComparison.Ordinal);
    }

    // -- Models

    /// <summary>Every vibrating toy takes levels 0...20.</summary>
    public const int MaxLevel = 20;

    /// <summary>
    /// The toy answers <c>DeviceType;</c> with a short model code. These are
    /// the ones with two vibration motors that are driven separately, with
    /// <c>Vibrate1</c> and <c>Vibrate2</c>. Everything else is treated as one motor.
    /// </summary>
    public static readonly string[] TwoMotorModels =
    [
        "P",   // Edge, Edge 2
        "J",   // Dolce
        "EB",  // Hyphy
        "N",   // Gemini
    ];

    /// <summary>In the order the Swift and the Python list them, which is the order a name is looked up in.</summary>
    public static readonly (string Code, string Name)[] ModelNames =
    [
        ("A", "Nora"), ("C", "Nora"), ("B", "Max"), ("L", "Ambi"), ("S", "Lush"),
        ("Z", "Hush"), ("W", "Domi"), ("P", "Edge"), ("O", "Osci"), ("X", "Ferri"),
        ("R", "Diamo"), ("J", "Dolce"), ("EB", "Hyphy"), ("N", "Gemini"),
    ];

    public static int MotorCount(string model) => Array.IndexOf(TwoMotorModels, model) >= 0 ? 2 : 1;

    /// <summary>
    /// What the app drives on a toy of this model: its vibration motors and
    /// its battery, in the order Buttplug's config lists them. Buttplug gives
    /// some models more, such as the Nora's rotation, which this app doesn't
    /// send yet.
    /// </summary>
    public static IReadOnlyList<Feature> Features(string model) =>
        [.. Enumerable.Repeat(new Feature("vibrate", 0, MaxLevel), MotorCount(model)), new Feature("battery", 0, 100)];

    /// <summary>"Edge" for "P". Null when the code isn't one this file knows.</summary>
    public static string? FriendlyName(string model)
    {
        foreach (var (code, name) in ModelNames)
        {
            if (code == model)
                return name;
        }
        return null;
    }

    /// <summary>
    /// A fallback for when the toy never answers <c>DeviceType;</c>: newer
    /// toys put the product name in the Bluetooth name ("LVS-Edge36"), older
    /// ones put the model code there ("LVS-P36").
    /// </summary>
    public static string? ModelFromBluetoothName(string name)
    {
        string? prefix = null;
        foreach (var candidate in NamePrefixes)
        {
            if (name.StartsWith(candidate, StringComparison.Ordinal))
            {
                prefix = candidate;
                break;
            }
        }
        if (prefix is null)
            return null;

        var end = prefix.Length;
        while (end < name.Length && char.IsLetter(name[end]))
            end++;
        var letters = name[prefix.Length..end];
        if (letters.Length == 0)
            return null;

        foreach (var (code, product) in ModelNames)
        {
            // "Nora" maps from both A and C; either drives it the same way here.
            if (string.Equals(product, letters, StringComparison.OrdinalIgnoreCase))
                return code;
        }
        return letters.Length <= 2 ? letters.ToUpperInvariant() : null;
    }

    // -- Commands

    public const string DeviceType = "DeviceType;";
    public const string Battery = "Battery;";
    public const string PowerOff = "PowerOff;";

    public static int Clamp(int level) => Math.Max(0, Math.Min(MaxLevel, level));

    /// <summary>Sets every motor at once. The only vibrate command one-motor toys need.</summary>
    public static string VibrateAll(int level) =>
        "Vibrate:" + Clamp(level).ToString(CultureInfo.InvariantCulture) + ";";

    /// <summary>Sets one motor on a two-motor toy. <paramref name="motor"/> counts from 1, as the toy does.</summary>
    public static string Vibrate(int motor, int level) =>
        "Vibrate" + motor.ToString(CultureInfo.InvariantCulture) + ":" + Clamp(level).ToString(CultureInfo.InvariantCulture) + ";";

    // -- Replies

    /// <summary>
    /// <paramref name="text"/> is one reply with its closing semicolon already
    /// removed. Replies don't say which command they answer, so they are told
    /// apart by shape: that is how every Lovense client does it.
    /// </summary>
    public static Reply Parse(string text)
    {
        text = text.Trim();
        if (text == "OK")
            return new Reply(ReplyKind.Ok);
        if (text == "ERR")
            return new Reply(ReplyKind.Error);
        // The Edge 2 said this as it turned off, from its button and
        // from PowerOff; alike (Nov 29, 2026).
        if (text == "POWEROFF")
            return new Reply(ReplyKind.PowerOff);

        // A model code is one or two letters, as all 36 are that Buttplug's
        // Lovense service UUIDs carry in their first two bytes ("P0" is P). So
        // "Vibrate:3", a one-motor toy's echo of its command, isn't one: the
        // Edge 2 echoes its own (Nov 29, 2026).
        var parts = text.Split(':');
        if (parts.Length >= 2 && parts[0].Length is 1 or 2 && AllOf(parts[0], char.IsLetter))
            return new Reply(ReplyKind.DeviceType, Model: parts[0], Firmware: parts[1]);

        // A toy that is busy vibrating prefixes its battery reading with "s".
        var digits = text.StartsWith('s') ? text[1..] : text;
        if (digits.Length > 0
            && AllOf(digits, char.IsAsciiDigit)
            && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var level)
            && level is >= 0 and <= 100)
        {
            return new Reply(ReplyKind.Battery, Level: level);
        }
        return new Reply(ReplyKind.Other, Text: text);
    }

    private static bool AllOf(string text, Func<char, bool> test)
    {
        foreach (var character in text)
        {
            if (!test(character))
                return false;
        }
        return true;
    }
}
