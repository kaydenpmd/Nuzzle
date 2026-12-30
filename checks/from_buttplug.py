"""Copies what Tuner's tests need out of a Buttplug checkout.

Buttplug (github.com/buttplugio/buttplug) is where everything known here about
the Lovense protocol comes from. Its test suite says, byte for byte, what a
correct client writes to an Edge and to a one-motor toy, and its device config
lists every Lovense service and model. This script turns those into plain
Python data in checks/buttplug_cases.py, so the checks run on a PC that has
neither Buttplug nor a YAML parser.

Run it again when Buttplug has changed and you want to know whether Tuner
still agrees with it:

    git clone --depth 1 https://github.com/buttplugio/buttplug
    python checks/from_buttplug.py buttplug
    python -m unittest discover -s checks -t .
    python checks/generate_parity.py

Needs PyYAML (pip install pyyaml). Run it with -I if the checkout isn't one
you trust: it only reads files, but Python would otherwise look for modules in
the folder it is run from.
"""
import pathlib
import pprint
import subprocess
import sys

import yaml

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE / "buttplug_cases.py"

CASES = [
    "test_lovense_edge.yaml",
    "test_lovense_single_vibrator.yaml",
    "test_lovense_battery_non_default.yaml",
]
CASE_DIR = "crates/buttplug_tests/tests/util/device_test/device_test_case"
CONFIG = "crates/buttplug_server_device_config/device-config/protocols/lovense.yml"


class Tagged:
    def __init__(self, tag, value):
        self.tag, self.value = tag, value


def load_case(path):
    class Loader(yaml.SafeLoader):
        pass

    def construct(loader, suffix, node):
        if isinstance(node, yaml.MappingNode):
            value = loader.construct_mapping(node, deep=True)
        elif isinstance(node, yaml.SequenceNode):
            value = loader.construct_sequence(node, deep=True)
        else:
            value = loader.construct_scalar(node)
        return Tagged(suffix, value)

    Loader.add_multi_constructor("!", construct)
    return yaml.load(path.read_text(encoding="utf-8"), Loader=Loader)


def flatten(steps):
    for step in steps:
        if step.tag == "VersionGated":
            yield from flatten(step.value["commands"])
        else:
            yield step


def writes(step, name):
    out = []
    for command in step.value["commands"]:
        if command.tag == "Write":
            if command.value["write_with_response"] is not False:
                sys.exit(f"{name}: Buttplug now writes with a response. Tuner writes without; look into it.")
            out.append(bytes(command.value["data"]))
    return out


def notifications(step):
    return [bytes(note["data"]) for event in step.value["events"] for note in event.value]


def convert(path):
    case = load_case(path)
    out = {
        "file": path.name,
        "expected_name": case["devices"][0]["expected_name"],
        "init_writes": [],
        "init_notifications": [],
        "steps": [],
    }
    for step in case["device_init"]:
        if step.tag == "Commands":
            out["init_writes"] += writes(step, path.name)
        elif step.tag == "Events":
            out["init_notifications"] += notifications(step)
    for step in flatten(case["device_commands"]):
        if step.tag == "Messages":
            for message in step.value["messages"]:
                if message.tag == "Vibrate":
                    out["steps"].append(("vibrate", [(part["Index"], part["Speed"]) for part in message.value]))
                elif message.tag == "Stop":
                    out["steps"].append(("stop",))
                elif message.tag == "Battery":
                    out["steps"].append(("battery", message.value["expected_power"]))
                else:
                    sys.exit(f"{path.name}: a {message.tag} message. This script doesn't know that kind yet.")
        elif step.tag == "Commands":
            out["steps"].append(("writes", writes(step, path.name)))
        elif step.tag == "Events":
            out["steps"].append(("notifications", notifications(step)))
    return out


def main(root):
    root = pathlib.Path(root)
    cases = [convert(root / CASE_DIR / name) for name in CASES]

    config = yaml.safe_load((root / CONFIG).read_text(encoding="utf-8"))
    services = {}
    for uuid, ends in config["communication"][0]["btle"]["services"].items():
        services[uuid.lower()] = {"tx": ends["tx"].lower(), "rx": ends["rx"].lower()}
    names = sorted(config["communication"][0]["btle"]["names"])

    # Models with exactly two outputs, both of them vibration. Those are the
    # ones driven with Vibrate1 and Vibrate2.
    two_motor = set()
    for entry in config["configurations"]:
        outputs = [list(f["output"].keys()) for f in entry.get("features", []) if f.get("output")]
        if len(outputs) == 2 and all(o == ["vibrate"] for o in outputs):
            two_motor.update(entry["identifier"])

    try:
        commit = subprocess.run(
            ["git", "-C", str(root), "log", "-1", "--format=%h, %ad", "--date=format:%-d %b %Y"],
            capture_output=True, text=True, check=True,
        ).stdout.strip()
    except Exception:
        commit = "unknown"

    text = (
        '"""What the Buttplug project says a Lovense client must do.\n\n'
        "Written by checks/from_buttplug.py; don't edit it by hand.\n"
        f"From Buttplug commit {commit}.\n"
        "Buttplug is Copyright (c) 2016-2023, Nonpolynomial Labs, LLC, and\n"
        "checks/Buttplug-LICENSE.txt has its license.\n"
        '"""\n\n'
        f"COMMIT = {commit!r}\n\n"
        "# Each case: the writes a correct client makes while starting up, what the\n"
        "# toy answers, then steps. A step is what the client is asked to do\n"
        '# ("vibrate", "stop", "battery"), what it must then have written ("writes"),\n'
        '# or something the toy says ("notifications").\n'
        f"CASES = {pprint.pformat(cases, width=100, sort_dicts=False)}\n\n"
        "# Every Lovense service in Buttplug's device config, with the characteristic\n"
        "# a client writes to (tx) and the one it listens on (rx).\n"
        f"SERVICES = {pprint.pformat(services, width=100, sort_dicts=False)}\n\n"
        "# The Bluetooth names Buttplug looks for. A * stands for anything.\n"
        f"NAMES = {pprint.pformat(names, width=100)}\n\n"
        "# Models with two vibration motors and nothing else.\n"
        f"TWO_MOTOR = {pprint.pformat(sorted(two_motor), width=100)}\n"
    )
    OUT.write_text(text, encoding="utf-8", newline="\n")
    print(f"Wrote {OUT.relative_to(HERE.parent)}: {len(cases)} cases, {len(services)} services, "
          f"{len(names)} names, two-motor models {sorted(two_motor)}")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
