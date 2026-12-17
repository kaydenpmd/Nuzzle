"""Checks that the iPhone app, the Windows app and the model agree on the facts.

    python checks/parity.py

The protocol's tables and the timings exist three times: in Swift
(ios/App), in C# (windows/src/Tuner.Core) and in the Python model
(checks/model). This reads each value out of each source file and fails if
any of the three differ, or if it can no longer find one where it expects to.
When that happens after an edit, the edit was made in one place and not the
others. CLAUDE.md, "Keeping the two apps in step".

It compares facts, not behavior. Behavior is what the model's tests and the
C# parity tests are for. Needs nothing but Python 3.10 or later.
"""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT))

from checks.model import features, lovense  # noqa: E402
from checks.model.toy import Toy, ToyLog  # noqa: E402
from checks.model.vibe_pattern import VibePattern  # noqa: E402

problems: list[str] = []


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def find(text: str, pattern: str, what: str, where: str, flags: int = re.S):
    match = re.search(pattern, text, flags)
    if not match:
        problems.append(f"Couldn't find {what} in {where}. If the code was reshaped, update checks/parity.py to match.")
        return None
    return match.group(1)


def strings(block: str | None) -> list[str]:
    """Every "quoted string" in a piece of source, with // comments ignored."""
    if block is None:
        return []
    block = re.sub(r"//[^\n]*", "", block)
    return re.findall(r'"([^"]*)"', block)


def number(text: str | None):
    if text is None:
        return None
    value = float(text)
    return int(value) if value == int(value) else value


def compare(what: str, swift, csharp, model) -> None:
    if swift == csharp == model:
        print(f"  same   {what}: {model!r}")
    else:
        problems.append(f"{what} differs:\n      Swift  {swift!r}\n      C#     {csharp!r}\n      model  {model!r}")


def compare_one(what: str, where: str, code, model) -> None:
    """For what each app has its own of, such as its titles: one app's value
    against the model's."""
    if code == model:
        print(f"  same   {what}: {model!r}")
    else:
        problems.append(f"{what} differs:\n      {where:<6} {code!r}\n      model  {model!r}")


def main() -> int:
    s_lovense = read("ios/App/Lovense.swift")
    s_pattern = read("ios/App/VibePattern.swift")
    s_toy = read("ios/App/Toy.swift")
    c_lovense = read("windows/src/Tuner.Core/Lovense.cs")
    c_pattern = read("windows/src/Tuner.Core/VibePattern.cs")
    c_toy = read("windows/src/Tuner.Core/Toy.cs")
    c_log = read("windows/src/Tuner.Core/ToyLog.cs")
    c_radio = read("windows/src/Tuner/Bluetooth/WindowsRadio.cs")
    s_features = read("ios/App/Features.swift")
    c_features = read("windows/src/Tuner.Core/Features.cs")
    c_demo = read("windows/src/Tuner.Core/DemoRadio.cs")

    print("Lovense")
    compare("name prefixes",
            strings(find(s_lovense, r"namePrefixes\s*=\s*\[(.*?)\]", "namePrefixes", "Lovense.swift")),
            strings(find(c_lovense, r"NamePrefixes\s*=\s*\[(.*?)\]", "NamePrefixes", "Lovense.cs")),
            lovense.NAME_PREFIXES)
    for swift, csharp, value in [
        ("firstGenerationService", "FirstGenerationService", lovense.FIRST_GENERATION_SERVICE),
        ("firstGenerationServiceLong", "FirstGenerationServiceLong", lovense.FIRST_GENERATION_SERVICE_LONG),
        ("secondGenerationService", "SecondGenerationService", lovense.SECOND_GENERATION_SERVICE),
        ("thirdGenerationSuffix", "ThirdGenerationSuffix", lovense.THIRD_GENERATION_SUFFIX),
        ("deviceType", "DeviceType", lovense.DEVICE_TYPE),
        ("battery", "Battery", lovense.BATTERY),
        ("powerOff", "PowerOff", lovense.POWER_OFF),
    ]:
        compare(csharp,
                find(s_lovense, rf'static let {swift}\s*=\s*"([^"]*)"', swift, "Lovense.swift"),
                find(c_lovense, rf'const string {csharp}\s*=\s*"([^"]*)"', csharp, "Lovense.cs"),
                value)
    compare("the top level",
            number(find(s_lovense, r"static let maxLevel\s*=\s*(\d+)", "maxLevel", "Lovense.swift")),
            number(find(c_lovense, r"const int MaxLevel\s*=\s*(\d+)", "MaxLevel", "Lovense.cs")),
            lovense.MAX_LEVEL)
    compare("two-motor models",
            sorted(strings(find(s_lovense, r"twoMotorModels:\s*Set<String>\s*=\s*\[(.*?)\n    \]", "twoMotorModels", "Lovense.swift"))),
            sorted(strings(find(c_lovense, r"TwoMotorModels\s*=\s*\[(.*?)\n    \];", "TwoMotorModels", "Lovense.cs"))),
            sorted(lovense.TWO_MOTOR_MODELS))
    swift_names = strings(find(s_lovense, r"modelNames:\s*KeyValuePairs<String,\s*String>\s*=\s*\[(.*?)\n    \]", "modelNames", "Lovense.swift"))
    csharp_names = strings(find(c_lovense, r"ModelNames\s*=\s*\[(.*?)\n    \];", "ModelNames", "Lovense.cs"))
    compare("model names, in order",
            list(zip(swift_names[0::2], swift_names[1::2])),
            list(zip(csharp_names[0::2], csharp_names[1::2])),
            list(lovense.MODEL_NAMES.items()))
    compare("the one-motor command",
            find(s_lovense, r'"(Vibrate:)\\\(clamp\(level\)\);"', "vibrateAll", "Lovense.swift"),
            find(c_lovense, r'"(Vibrate:)" \+ Clamp\(level\)', "VibrateAll", "Lovense.cs"),
            lovense.vibrate_all(0)[:8])
    compare("the two-motor command",
            find(s_lovense, r'"(Vibrate)\\\(motor\):\\\(clamp\(level\)\);"', "vibrate(motor:)", "Lovense.swift"),
            find(c_lovense, r'"(Vibrate)" \+ motor\.ToString', "Vibrate", "Lovense.cs"),
            lovense.vibrate(1, 0)[:7])

    print("VibePattern")
    compare("patterns, in order",
            re.findall(r"^\s*case (\w+)$", find(s_pattern, r"enum VibePattern[^{]*\{(.*?)var id", "the cases", "VibePattern.swift") or "", re.M),
            [name.lower() for name in re.findall(r"^\s*(\w+),$", find(c_pattern, r"public enum VibePattern\s*\{(.*?)\}", "the enum", "VibePattern.cs") or "", re.M)],
            [pattern.value for pattern in VibePattern])
    compare("pattern titles",
            re.findall(r'case \.\w+: return "(\w+)"', s_pattern),
            re.findall(r'VibePattern\.\w+ => "(\w+)"', c_pattern),
            [pattern.title for pattern in VibePattern])

    print("Features")
    for swift, csharp, value in [
        ("switchKinds", "SwitchKinds", features.SWITCH_KINDS),
        ("strokeKinds", "StrokeKinds", features.STROKE_KINDS),
    ]:
        compare(csharp,
                strings(find(s_features, rf"static let {swift}\s*=\s*\[(.*?)\]", swift, "Features.swift")),
                strings(find(c_features, rf"{csharp}\s*=\s*\[(.*?)\]", csharp, "Features.cs")),
                value)
    for swift, csharp, value in [
        ("mostSteps", "MostSteps", features.MOST_STEPS),
        ("mostSpeed", "MostSpeed", features.MOST_SPEED),
        ("speedStep", "SpeedStep", features.SPEED_STEP),
    ]:
        compare(csharp,
                number(find(s_features, rf"static let {swift}\s*=\s*(\d+)", swift, "Features.swift")),
                number(find(c_features, rf"const int {csharp}\s*=\s*(\d+)", csharp, "Features.cs")),
                value)
    for swift, csharp, value in [
        ("percent", "Percent", features.PERCENT),
        ("celsius", "Celsius", features.CELSIUS),
        ("perMinute", "PerMinute", features.PER_MINUTE),
    ]:
        compare(f"the unit {csharp}",
                find(s_features, rf'static let {swift}\s*=\s*"([^"]*)"', swift, "Features.swift"),
                find(c_features, rf'const string {csharp}\s*=\s*"([^"]*)"', csharp, "Features.cs"),
                value)
    swift_titles = strings(find(s_features, r"titles:\s*KeyValuePairs<String,\s*String>\s*=\s*\[(.*?)\n    \]", "titles", "Features.swift"))
    csharp_titles = strings(find(c_features, r"Titles = new Dictionary<string, string>\s*\{(.*?)\n    \};", "Titles", "Features.cs"))
    compare("the kinds that get a control, in order", swift_titles[0::2], csharp_titles[0::2], list(features.TITLES))
    compare_one("the Windows app's titles", "C#", csharp_titles[1::2], [titles[0] for titles in features.TITLES.values()])
    compare_one("the iPhone app's titles", "Swift", swift_titles[1::2], [titles[1] for titles in features.TITLES.values()])
    for swift, csharp, titles in [
        ("linkedTitle", "LinkedTitle", features.LINKED_TITLES),
        ("reverseTitle", "ReverseTitle", features.REVERSE_TITLES),
        ("speedTitle", "SpeedTitle", features.SPEED_TITLES),
        ("topTitle", "TopTitle", features.TOP_TITLES),
        ("bottomTitle", "BottomTitle", features.BOTTOM_TITLES),
    ]:
        compare_one(csharp, "C#", find(c_features, rf'const string {csharp}\s*=\s*"([^"]*)"', csharp, "Features.cs"), titles[0])
        compare_one(swift, "Swift", find(s_features, rf'static let {swift}\s*=\s*"([^"]*)"', swift, "Features.swift"), titles[1])

    print("The demos' pretend toys")
    swift_pretend = strings(find(s_toy, r"pretendToys:\s*KeyValuePairs<[^=]*=\s*\[(.*?)\n    \]", "pretendToys", "Toy.swift"))
    csharp_pretend = re.findall(r'\[DemoToy\.(\w+)\] = \("([^"]*)", "([^"]*)"\)', find(c_demo, r"Pretend = new Dictionary<[^>]*>\s*\{(.*?)\n    \};", "Pretend", "DemoRadio.cs") or "")
    compare("toys, names and features, in order",
            [tuple(swift_pretend[i:i + 3]) for i in range(0, len(swift_pretend), 3)],
            [(key.lower(), name, spec) for key, name, spec in csharp_pretend],
            [(key, name, spec) for key, (name, spec) in features.PRETEND.items()])
    compare("their battery",
            number(find(s_toy, r"static let pretendBattery\s*=\s*(\d+)", "pretendBattery", "Toy.swift")),
            number(find(c_demo, r"const int PretendBattery\s*=\s*(\d+)", "PretendBattery", "DemoRadio.cs")),
            features.PRETEND_BATTERY)

    print("Toy")
    compare("seconds between pumps",
            number(find(s_toy, r"let pumping = Timer\(timeInterval:\s*([\d.]+)", "the pump timer", "Toy.swift")),
            number(find(c_toy, r"const double PumpInterval\s*=\s*([\d.]+)", "PumpInterval", "Toy.cs")),
            Toy.PUMP_INTERVAL)
    compare("seconds between battery checks",
            number(find(s_toy, r"let checking = Timer\(timeInterval:\s*([\d.]+)", "the battery timer", "Toy.swift")),
            number(find(c_toy, r"const double BatteryInterval\s*=\s*([\d.]+)", "BatteryInterval", "Toy.cs")),
            number(str(Toy.BATTERY_INTERVAL)))
    compare("seconds before asking again after a first battery reading of 0",
            number(find(s_toy, r"batteryTimer\?\.fireDate = Date\(timeIntervalSinceNow:\s*([\d.]+)\)", "the battery retry", "Toy.swift")),
            number(find(c_toy, r"const double BatteryRetryInterval\s*=\s*([\d.]+)", "BatteryRetryInterval", "Toy.cs")),
            number(str(Toy.BATTERY_RETRY_INTERVAL)))
    compare("seconds between DeviceType tries",
            number(find(s_toy, r"send\(Lovense\.deviceType\).*?\.now\(\) \+ ([\d.]+)", "the identify delay", "Toy.swift")),
            number(find(c_toy, r"const double IdentifyInterval\s*=\s*([\d.]+)", "IdentifyInterval", "Toy.cs")),
            Toy.IDENTIFY_INTERVAL)
    compare("DeviceType tries",
            number(find(s_toy, r"guard identifyTries < (\d+)", "the identify limit", "Toy.swift")),
            number(find(c_toy, r"const int IdentifyTries\s*=\s*(\d+)", "IdentifyTries", "Toy.cs")),
            Toy.IDENTIFY_TRIES)
    compare("most characters kept waiting for a semicolon",
            number(find(s_toy, r"incoming\.count > (\d+)", "the incoming limit", "Toy.swift")),
            number(find(c_toy, r"const int IncomingLimit\s*=\s*(\d+)", "IncomingLimit", "Toy.cs")),
            Toy.INCOMING_LIMIT)
    compare("log lines kept",
            number(find(s_toy, r"private let limit = (\d+)", "the log limit", "Toy.swift")),
            number(find(c_log, r"const int Limit\s*=\s*(\d+)", "Limit", "ToyLog.cs")),
            ToyLog.LIMIT)

    # This one has no model: it is Bluetooth's. The two apps' versions aren't
    # compared, because CI makes the iPhone app's from the date of the commit
    # it builds, and its source holds only the dev label.
    print("Outside the model")
    swift_timeout = number(find(s_toy, r"\.now\(\) \+ (\d+)\) \{ \[weak self\] in\s*guard let self, self\.session == session, self\.link != \.ready", "the connect timeout", "Toy.swift"))
    csharp_timeout = number(find(c_radio, r"ConnectTimeout\s*=\s*TimeSpan\.FromSeconds\((\d+)\)", "ConnectTimeout", "WindowsRadio.cs"))
    compare("seconds a toy gets to connect", swift_timeout, csharp_timeout, swift_timeout)

    if problems:
        print(f"\n{len(problems)} problem(s):")
        for problem in problems:
            print("  - " + problem)
        return 1
    print("\nThe Swift, the C# and the model agree.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
