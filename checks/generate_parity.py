"""Writes the model's answers into the C# tests as literals.

    python checks/generate_parity.py

It rewrites windows/tests/Tuner.Core.Tests/ParityData.cs: tables of inputs and
what the Python model makes of them, and whole sessions (checks/sessions.py)
with the transcript the model gives. ParityTests.cs asks the C# the same
questions and plays it the same sessions, so `dotnet test` says where the C#
and the model disagree.

Issun freezes relay.py's behavior into its C# tests the same way
(tests/Issun.Core.Tests/*/generate_parity.py there).

Run it after any change to checks/model or checks/sessions.py, and commit the
new ParityData.cs with the change. Needs nothing but Python 3.10 or later.
"""
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT))

from checks import buttplug_cases, sessions  # noqa: E402
from checks.model import features as model_parts  # noqa: E402
from checks.model import lovense  # noqa: E402
from checks.model import vibe_pattern as vibe_pattern_module  # noqa: E402
from checks.model.toy import motor_of, short_uuid  # noqa: E402
from checks.model.vibe_pattern import VibePattern  # noqa: E402

OUT = ROOT / "windows" / "tests" / "Tuner.Core.Tests" / "ParityData.cs"


def cs(value) -> str:
    """A Python value as a C# literal."""
    if value is None:
        return "null"
    if isinstance(value, bool):
        return "true" if value else "false"
    if isinstance(value, int):
        return str(value)
    if isinstance(value, float):
        text = repr(value)
        return text if any(c in text for c in ".eE") else text + ".0"
    if isinstance(value, str):
        out = []
        for character in value:
            if character == "\\":
                out.append("\\\\")
            elif character == '"':
                out.append('\\"')
            elif character == "\r":
                out.append("\\r")
            elif character == "\n":
                out.append("\\n")
            elif character == "\t":
                out.append("\\t")
            elif 32 <= ord(character) < 127:
                out.append(character)
            else:
                # Escaped, so the file is plain ASCII whatever reads it.
                out.append(f"\\u{ord(character):04X}")
        return '"' + "".join(out) + '"'
    raise TypeError(type(value))


def table(name: str, kind: str, rows: list[tuple], comment: str) -> str:
    lines = [f"    /// <summary>{comment}</summary>", f"    public static readonly {kind}[] {name} =", "    ["]
    for row in rows:
        if isinstance(row, tuple):
            lines.append("        (" + ", ".join(cs(v) for v in row) + "),")
        else:
            lines.append("        " + cs(row) + ",")
    lines.append("    ];")
    return "\n".join(lines)


def check_wave_is_stable() -> None:
    """A wave's strength comes out of a cosine, and two platforms' cosines can
    differ in the last bit. That only matters where a level sits exactly on a
    half and the last bit decides which way it rounds. The sessions are chosen
    so that none does; this makes sure they still are."""
    original_level = VibePattern.level
    original_strength = VibePattern.strength
    last = {"pattern": None}

    def strength(self, time, period):
        last["pattern"] = self
        return original_strength(self, time, period)

    def level(base, strength_value):
        result = original_level(base, strength_value)
        if last["pattern"] is VibePattern.WAVE:
            for nudge in (-1e-9, 1e-9):
                nudged = min(1.0, max(0.0, strength_value + nudge))
                if original_level(base, nudged) != result:
                    raise SystemExit(
                        f"A wave session sends level {base} x {strength_value!r}, which is on the edge "
                        "between two levels. Change the session's levels, cycle or timing a little."
                    )
        return result

    vibe_pattern_module.VibePattern.strength = strength
    vibe_pattern_module.VibePattern.level = staticmethod(level)
    try:
        for script in sessions.SCRIPTS.values():
            sessions.play(script)
    finally:
        vibe_pattern_module.VibePattern.strength = original_strength
        vibe_pattern_module.VibePattern.level = staticmethod(original_level)


def main() -> None:
    check_wave_is_stable()
    parts = []

    services = sorted(buttplug_cases.SERVICES) + ["FFF0", "fff0", "6E400001-B5A3-F393-E0A9-E50E24DCCA9E"]
    assert all(lovense.is_lovense_service(u) for u in services)
    parts.append(table("Services", "string", services,
                       "Every Lovense service in Buttplug's device config, and three other spellings."))
    not_services = ["180A", "180F", "00001800-0000-1000-8000-00805f9b34fb", "0000180a-0000-1000-8000-00805f9b34fb",
                    "6e400002-b5a3-f393-e0a9-e50e24dcca9e", "50300002-0023-4bd4-bbd5-a6920e4c5653x", ""]
    assert not any(lovense.is_lovense_service(u) for u in not_services)
    parts.append(table("NotServices", "string", not_services, "Services that are not Lovense's."))

    names = ["LVS-Edge36", "LOVE-Max", "LVS-", "AirPods", "lvs-edge36", "", " LVS-Edge36", "XLVS-Edge36"]
    parts.append(table("Names", "(string Name, bool IsLovense)", [(n, lovense.is_lovense_name(n)) for n in names],
                       "Bluetooth names, and whether each is a Lovense toy's."))

    replies = ["OK", "ERR", "P:36:0082059AD3BD", "EI:3:AABBCCDDEEFF", "Z:11:", "P:", "85", "s85", "100", "0", "s0", " 85\r\n",
               "101", "", "s", "ss5", "12:34", "-5", "+5", "8.5", "ok", "err", "99999999999999999999", ":36", "P36", "P1:36",
               "  hello ", "2", "007", "s100", "s101", "a:b:c:d", "٣", "POWEROFF", "poweroff", " POWEROFF ", "Vibrate1:3", "Vibrate:3", "vibrate:3", "Preset:3", "Edg:1"]
    rows = []
    for text in replies:
        reply = lovense.parse(text)
        rows.append((text, reply.kind, reply.model, reply.firmware, reply.level, reply.text))
    parts.append(table("Replies", "(string Text, string Kind, string Model, string Firmware, int? Level, string Other)", rows,
                       "What the toy might say, and what is made of it."))

    fallbacks = ["LVS-Edge36", "LVS-P36", "LVS-A011", "LVS-Hush12", "LOVE-edge", "LVS-eb7", "LVS-Nora", "LVS-EDGE",
                 "LVS-DoesntMatter", "LVS-36", "LVS-", "Edge36", "LVS-Z", "LOVE-xy1", "LVS-abc"]
    parts.append(table("NameFallbacks", "(string Name, string? Model)",
                       [(n, lovense.model_from_bluetooth_name(n)) for n in fallbacks],
                       "The model a silent toy is taken to be, from its Bluetooth name."))

    models = sorted(lovense.MODEL_NAMES) + ["", "ZZ", "p", "OC", "EI"]
    parts.append(table("Models", "(string Model, int Motors, string? Friendly)",
                       [(m, lovense.motor_count(m), lovense.friendly_name(m)) for m in models],
                       "Model codes: how many motors, and the name shown."))

    levels = [-3, 0, 1, 7, 12, 20, 21, 99]
    parts.append(table("Commands", "(int Level, string All, string First, string Second)",
                       [(n, lovense.vibrate_all(n), lovense.vibrate(1, n), lovense.vibrate(2, n)) for n in levels],
                       "The vibrate commands for a level, clamped to 0...20."))

    rows = []
    times = [k * 0.05 for k in range(41)] + [0.123, 2.5, 7.77, 100.03, 3600.0]
    for pattern in VibePattern:
        for period in [0.5, 2.0, 3.0, 8.0]:
            for time in times:
                # Ten decimal places, so that this file comes out the same
                # whichever machine writes it: Wave goes through a cosine, and
                # two machines' cosines can differ in the last bit.
                rows.append((pattern.value, time, period, round(pattern.strength(time, period), 10)))
    parts.append(table("Strengths", "(string Pattern, double Time, double Period, double Strength)", rows,
                       "How strong each pattern is at a time into a cycle of a given length, to ten decimal places."))

    rows = []
    strengths = [0.0, 0.0125, 0.025, 0.05, 0.1, 0.125, 0.25, 1 / 3, 0.375, 0.49999999999999994, 0.5, 0.625, 2 / 3, 0.75, 0.9, 1.0]
    for base in range(0, 22):
        for strength in strengths:
            rows.append((base, strength, VibePattern.level(base, strength)))
    parts.append(table("Levels", "(int Base, double Strength, int Level)", rows,
                       "The level sent for a slider at Base under a pattern at Strength. Halves round away from zero."))

    uuids = ["0000fff0-0000-1000-8000-00805f9b34fb", "0000180A-0000-1000-8000-00805F9B34FB",
             "50300001-0023-4bd4-bbd5-a6920e4c5653", "6e400001-b5a3-f393-e0a9-e50e24dcca9e",
             "12345678-0000-1000-8000-00805f9b34fb", "fff0", ""]
    parts.append(table("ShortUuids", "(string Uuid, string Short)", [(u, short_uuid(u)) for u in uuids],
                       "UUIDs as the log prints them."))

    commands = ["Vibrate1:12;", "Vibrate2:0;", "Vibrate:5;", "Battery;", "DeviceType;", "PowerOff;", "", "Vibrate"]
    parts.append(table("MotorOf", "(string Command, string? Motor)", [(c, motor_of(c.encode())) for c in commands],
                       "Which motor a queued command sets, if it sets one."))

    parts.append(table("LovenseFeatures", "(string Model, string Spec)",
                       [(m, model_parts.spec(lovense.features(m))) for m in models],
                       "What the app drives on each Lovense model, as features.spec writes it."))

    specs = [model_parts.spec(lovense.features("P")), model_parts.spec(lovense.features("Z"))]
    specs += [spec for _, spec in model_parts.PRETEND.values()]
    specs += [
        "", "battery:0:100,pressure:0:2000,unknown:0:5", "rotate:0:255", "rotate:-20:20,vibrate:0:20,rotate:-20:20",
        "temperature:0:1,led:0:1,spray:0:1,constrict:0:1", "hw_position_with_duration:0:100,oscillate:0:20,battery:0:100",
        "vibrate:0:10000,hw_position_with_duration:0:632,position:0:632,temperature:37:42", "position:0:1000",
        "vibrate:0:100,vibrate:0:3", "vibrate:0:10,vibrate:0:10,vibrate:0:5", "temperature:0:50", "led:0:3",
        "vibrate:0:101,oscillate:0:100,constrict:0:7,rotate:-100:100",
    ]
    specs += ["vibrate:0:3,rotate:-20:20,vibrate:0:100,vibrate:0:100"]
    rows = []
    for spec in specs:
        for linked in [True, False]:
            rows.append((spec, linked, " | ".join(f'{c.role} {c.feature} "{c.title}" {c.steps} {c.step} {c.offset} "{c.unit}"'
                                                  for c in model_parts.controls(model_parts.parse(spec), linked))))
    parts.append(table("Controls", "(string Spec, bool Linked, string Controls)", rows,
                       "The controls each list of features gets with Linked motors on and off, in order, each as role, feature, title, steps, step, offset and unit."))

    rows = []
    for spec in ["vibrate:0:20", "vibrate:0:255", "vibrate:0:10000", "vibrate:0:101", "rotate:-20:20", "rotate:-99:99",
                 "temperature:37:42", "temperature:0:1", "constrict:0:3", "oscillate:0:100"]:
        feature, = model_parts.parse(spec)
        for position in [-3, 0, 1, 2, 7, 12, 19, 20, 21, 33, 50, 99, 100, 101]:
            for reversed_ in [False, True]:
                rows.append((spec, position, reversed_, model_parts.value(feature, position, reversed_)))
    parts.append(table("Values", "(string Spec, int Position, bool Reversed, int Value)", rows,
                       "What a part is sent for its slider or switch at a position."))

    rows = []
    for spec in ["hw_position_with_duration:0:99", "hw_position_with_duration:0:100", "hw_position_with_duration:0:632",
                 "position:0:1000", "hw_position_with_duration:0:4"]:
        feature, = model_parts.parse(spec)
        for percent in [-5, 0, 1, 10, 33, 50, 67, 90, 99, 100, 120]:
            rows.append((spec, percent, model_parts.percent_value(feature, percent)))
    parts.append(table("PercentValues", "(string Spec, int Percent, int Value)", rows,
                       "What a stroker is sent for a position given as a percentage."))

    rows = []
    for spec in ["vibrate:0:20", "vibrate:0:255", "temperature:37:42", "position:0:100"]:
        control = model_parts.controls(model_parts.parse(spec), linked=False)[0]
        for position in [0, 3, 12, 45, 60, 100]:
            rows.append((spec, position, model_parts.text(control, position)))
    parts.append(table("Texts", "(string Spec, int Position, string Text)", rows,
                       "A slider's value as the window shows it, for the first control of each list."))

    lines = ["    /// <summary>Whole sessions: a script (checks/sessions.py says how to read one) and the transcript the model gives.</summary>",
             "    public static readonly (string Name, string[] Script, string[] Transcript)[] Sessions =", "    ["]
    total = 0
    for name, script in sessions.SCRIPTS.items():
        transcript = sessions.play(script)
        total += len(transcript)
        lines.append("        (")
        lines.append(f"            {cs(name)},")
        lines.append("            [")
        lines += [f"                {cs(line)}," for line in script]
        lines.append("            ],")
        lines.append("            [")
        lines += [f"                {cs(line)}," for line in transcript]
        lines.append("            ]")
        lines.append("        ),")
    lines.append("    ];")
    parts.append("\n".join(lines))

    text = (
        "// Written by checks/generate_parity.py from the Python model (checks/model).\n"
        "// Don't edit it by hand: change the model, run the script again, and make\n"
        "// the C# agree with what it writes here.\n"
        "//\n"
        f"// The services and the three \"buttplug:\" sessions come from Buttplug commit {buttplug_cases.COMMIT}.\n"
        "\n"
        "namespace Tuner.Core.Tests;\n"
        "\n"
        "internal static class ParityData\n"
        "{\n"
        + "\n\n".join(parts)
        + "\n}\n"
    )
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="ascii", newline="\n")
    print(f"Wrote {OUT.relative_to(ROOT)}: {len(sessions.SCRIPTS)} sessions ({total} transcript lines), "
          f"{len(text.splitlines())} lines in all")


if __name__ == "__main__":
    main()
