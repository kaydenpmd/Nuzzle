"""Whole sessions with a toy, written as scripts and played to the model.

A script is a list of lines: something the radio reports, something the
person does, or time passing. Playing one gives a transcript: every write with
its time and connection, every value sent to a described toy ("<time> <conn>
output <feature> <value> <milliseconds>"), every connection the toy tells the
radio to let go ("<time> <conn> disconnect"), the toy's state wherever the
script asks for it, and the log at the end.

checks/generate_parity.py writes each script and its transcript into the C#
tests (ParityData.cs). The C# tests play the same scripts to the real Toy
class with SessionRunner.cs, which is this file's `play` in C#, and must get
the same transcripts. So if you change `play`, change SessionRunner.cs.

Script lines:

    scanning                              the radio is looking
    unavailable <reason> <detail...>      off, missing, denied or error
    found <conn> <name>
    connected <conn>                      with the usual three services
    using <conn>
    listening <conn> [error...]
    notified <conn> <text>                the toy says <text>
    write_failed <conn> <command> <error...>
    ended <conn> <text...>
    described <conn> <spec> <name...>     a described toy is ready; features.spec says how to read <spec>
    battery <conn> <level>                a described toy's battery

    level <feature> <position>            a slider is moved, or a switch: 1 is on, 0 off
    linked on|off                         the switch that gives the vibration motors one slider
    move <place> <position>               the control at <place> on the screen, from 0, is moved
    reverse <feature> on|off              the switch that turns a rotation the other way
    speed <strokes per minute>
    top <percent>
    bottom <percent>
    pattern steady|pulse|wave|climb
    period <seconds>
    stop
    power_off
    send <command>

    step <seconds>                        the clock moves, then one tick
    run <seconds>                         the same in 50 ms ticks, as the app does
    state                                 put the toy's state in the transcript
    controls                              put the screen's controls in it, and where each stands
"""

from __future__ import annotations

from checks import buttplug_cases
from checks.model import features as parts
from checks.model import lovense
from checks.model.toy import Toy
from checks.model.vibe_pattern import VibePattern

EDGE_SERVICE = "50300001-0023-4bd4-bbd5-a6920e4c5653"
SERVICES = [
    "00001800-0000-1000-8000-00805f9b34fb",
    "0000180a-0000-1000-8000-00805f9b34fb",
    EDGE_SERVICE,
]
START = 1000.0
TICK = 0.05

EDGE = "P:36:0082059AD3BD;"
HUSH = "Z:11:0082059AD3BD;"


class ManualClock:
    """Counts whole milliseconds. The same clock as ManualClock in Clock.cs."""

    def __init__(self, start: float = START) -> None:
        self.milliseconds = round(start * 1000)

    def __call__(self) -> float:
        return self.milliseconds / 1000

    def advance(self, seconds: float) -> None:
        self.milliseconds += round(seconds * 1000)


def play(script: list[str]) -> list[str]:
    clock = ManualClock()
    transcript: list[str] = []

    def elapsed() -> int:
        return clock.milliseconds - round(START * 1000)

    def write(conn: int, data: bytes) -> None:
        transcript.append(f"{elapsed()} {conn} {data.decode('utf-8')}")

    def disconnect(conn: int) -> None:
        transcript.append(f"{elapsed()} {conn} disconnect")

    def output(conn: int, feature: int, value: int, milliseconds: int) -> None:
        transcript.append(f"{elapsed()} {conn} output {feature} {value} {milliseconds}")

    toy = Toy(write, clock, disconnect=disconnect, output=output)

    def step(seconds: float) -> None:
        clock.advance(seconds)
        toy.tick()

    for line in script:
        op, _, rest = line.partition(" ")
        if op == "scanning":
            toy.handle_event(("scanning",))
        elif op == "unavailable":
            reason, _, detail = rest.partition(" ")
            toy.handle_event(("unavailable", reason, detail))
        elif op == "found":
            conn, _, name = rest.partition(" ")
            toy.handle_event(("found", int(conn), name))
        elif op == "connected":
            toy.handle_event(("connected", int(rest), SERVICES))
        elif op == "using":
            toy.handle_event(("using", int(rest), EDGE_SERVICE))
        elif op == "listening":
            conn, _, error = rest.partition(" ")
            toy.handle_event(("listening", int(conn), error or None))
        elif op == "notified":
            conn, _, text = rest.partition(" ")
            toy.handle_event(("notified", int(conn), text.encode("utf-8")))
        elif op == "write_failed":
            conn, _, more = rest.partition(" ")
            command, _, error = more.partition(" ")
            toy.handle_event(("write_failed", int(conn), command.encode("utf-8"), error))
        elif op == "ended":
            conn, _, text = rest.partition(" ")
            toy.handle_event(("ended", int(conn), text))
        elif op == "described":
            conn, _, more = rest.partition(" ")
            spec, _, name = more.partition(" ")
            toy.handle_event(("described", int(conn), name, parts.parse(spec)))
        elif op == "battery":
            conn, _, level = rest.partition(" ")
            toy.handle_event(("battery", int(conn), int(level)))
        elif op == "level":
            feature, _, position = rest.partition(" ")
            toy.set_level(int(position), int(feature))
        elif op == "linked":
            toy.linked = rest == "on"
        elif op == "move":
            place, _, position = rest.partition(" ")
            toy.set_position(toy.controls[int(place)], int(position))
        elif op == "reverse":
            feature, _, on = rest.partition(" ")
            toy.set_reversed(on == "on", int(feature))
        elif op == "speed":
            toy.set_speed(int(rest))
        elif op == "top":
            toy.set_top(int(rest))
        elif op == "bottom":
            toy.set_bottom(int(rest))
        elif op == "pattern":
            toy.pattern = VibePattern(rest)
        elif op == "period":
            toy.period = float(rest)
        elif op == "stop":
            toy.stop()
        elif op == "power_off":
            toy.power_off()
        elif op == "send":
            toy.send(rest)
        elif op == "step":
            step(float(rest))
        elif op == "run":
            for _ in range(round(float(rest) / TICK)):
                step(TICK)
        elif op == "state":
            transcript.append(state_line(toy))
        elif op == "controls":
            transcript.append("= " + ", ".join(f"{c.title} {toy.position(c)} of {c.steps}" for c in toy.controls))
        else:
            raise ValueError(f"unknown script line: {line}")

    for said in toy.log.lines:
        transcript.append("| " + said.split("  ", 1)[1])
    return transcript


def state_line(toy: Toy) -> str:
    return (
        f"= link={toy.link.value} name={toy.bluetooth_name} model={toy.model} firmware={toy.firmware}"
        f" battery={'-' if toy.battery is None else toy.battery} features={parts.spec(toy.features)}"
        f" base={','.join(str(level) for level in toy.base)}"
        f" reversed={','.join(str(index) for index, on in enumerate(toy.reversed) if on)}"
        f" running={'yes' if toy.is_running else 'no'} linked={'yes' if toy.linked else 'no'}"
        f" speed={toy.speed} top={toy.top} bottom={toy.bottom}"
        f" pattern={toy.pattern.value} period={toy.period:.1f}"
        f" display={toy.display_name} turns_off={'yes' if toy.can_power_off else 'no'} problem={toy.problem}"
    )


def connect(conn: int = 1, name: str = "LVS-Edge36") -> list[str]:
    return ["scanning", f"found {conn} {name}", f"connected {conn}", f"using {conn}", f"listening {conn}"]


def ready(conn: int = 1, name: str = "LVS-Edge36", identity: str = EDGE) -> list[str]:
    return connect(conn, name) + [f"notified {conn} {identity}", "step 0.1"]


def described(key: str) -> list[str]:
    """One of the demos' pretend toys, found and ready, past its first pump."""
    name, spec = parts.PRETEND[key]
    return ["scanning", f"found 1 {name}", f"described 1 {spec} {name}", "step 0.1"]


def from_buttplug(case: dict) -> list[str]:
    """One of Buttplug's own test cases as a script. test_model.py checks the
    writes against Buttplug's bytes; this puts the same run in front of the C#."""
    script = connect(name="LVS-DoesntMatter")
    script += [f"notified 1 {data.decode()}" for data in case["init_notifications"]]
    script += ["state", "step 0.1", "linked off"]
    for step in case["steps"]:
        if step[0] == "vibrate":
            for index, speed in step[1]:
                script.append(f"level {index} {VibePattern.level(lovense.MAX_LEVEL, speed)}")
            script.append("step 0.1")
        elif step[0] == "stop":
            script.append("stop")
        elif step[0] == "battery":
            script.append(f"send {lovense.BATTERY}")
        elif step[0] == "notifications":
            script += [f"notified 1 {data.decode()}" for data in step[1]]
    script.append("state")
    return script


SCRIPTS: dict[str, list[str]] = {
    "from found to ready": connect() + ["state", f"notified 1 {EDGE}", "state", "run 3", "state"],

    "a toy that never answers is known by its name": connect() + ["run 2.45", "state", "step 0.05", "state", "level 0 9", "step 0.1", "state"],

    "a silent toy with an unknown name gets one motor, until it answers":
        connect(name="LVS-DoesntMatter") + ["run 2.5", "state", "level 1 6", "step 0.1", f"notified 1 {EDGE}", "state", "step 0.1"],

    "replies that can't be listened for": [
        "found 1 LVS-Hush12", "connected 1", "using 1", "listening 1 Unreachable", "run 2.5", "state",
    ],

    "levels go out on the pump and only when changed": ready() + [
        "linked off", "level 0 5", "step 0.05", "step 0.05", "run 1",
        "level 1 5", "level 1 7", "level 1 9", "step 0.1",
    ],

    "linked motors": ready() + [
        "level 1 14", "state", "step 0.1", "linked off", "level 0 3", "level 2 4", "level 1 99", "level 0 -4", "state", "step 0.1",
    ],

    # Turned on with the motors at 12 and 5, the slider shows 12. Sent back to
    # it, 12 moves nothing, and 7 moves both.
    "linked motors share one slider, and turning them on moves nothing": ready() + [
        "controls", "move 1 12", "controls", "step 0.1", "linked off", "controls", "step 0.1", "move 2 5", "step 0.1",
        "linked on", "controls", "step 0.1", "move 1 12", "step 0.1", "state", "move 1 7", "step 0.1", "controls",
        "linked off", "controls", "step 0.1",
    ],

    "three linked motors": [
        "scanning", "found 1 Toy", "described 1 vibrate:0:20,vibrate:0:20,vibrate:0:20 Toy", "step 0.1",
        "controls", "move 1 9", "step 0.1", "controls", "linked off", "controls", "move 3 20", "step 0.1",
        "linked on", "controls", "step 0.1", "move 1 19", "step 0.1", "controls", "stop", "controls",
    ],

    # The second motor has the most steps, so the slider goes to 100. At 50 the
    # first motor is at 2 of 3, and the slider still says 50.
    "linked motors with different ranges": [
        "scanning", "found 1 Toy", "described 1 vibrate:0:3,vibrate:0:100 Toy", "step 0.1",
        "controls", "move 1 50", "step 0.1", "controls", "linked off", "controls", "move 1 3", "move 2 10", "step 0.1",
        "linked on", "controls", "step 0.1", "move 1 100", "step 0.1", "state", "move 1 99", "step 0.1", "controls",
    ],

    "two linked motors beside a rotation": [
        "scanning", "found 1 Toy", "described 1 vibrate:0:20,rotate:-20:20,vibrate:0:20 Toy", "step 0.1",
        "controls", "move 2 6", "move 3 1", "step 0.1", "move 1 10", "step 0.1", "controls", "linked off", "controls",
        "step 0.1", "linked on", "controls", "state",
    ],

    "a one-motor toy has no switch to link": ready(name="LVS-Hush11", identity=HUSH) + [
        "controls", "move 0 4", "step 0.1", "linked off", "controls", "linked on", "controls", "step 0.1", "state",
    ],

    # The bug of Dec 11, 2026, was in the window. Here the toy comes back
    # stopped, with the switch as it was.
    "a dropped connection while the motors are linked": ready() + [
        "linked off", "move 1 9", "move 2 4", "linked on", "step 0.1", "ended 1 Disconnected", "controls", "scanning",
    ] + connect(2)[1:] + [f"notified 2 {EDGE}", "controls", "run 1", "state", "linked off", "controls", "run 0.2"],

    "a one-motor toy": ready(name="LVS-Hush11", identity=HUSH) + [
        "state", "linked off", "level 0 8", "state", "step 0.1", "level 1 3", "step 0.1", "stop", "stop", "power_off",
    ],

    "stop and power off": ready() + ["level 0 12", "step 0.1", "stop", "state", "stop", "level 0 7", "step 0.1", "power_off", "state"],

    "battery at the start and every minute": ready() + [
        "notified 1 85;", "state", "run 59.85", "run 0.2", "notified 1 s84;", "state", "run 60",
    ],

    "a long stall fires each timer once": ready() + ["level 0 4", "step 600", "step 0.05", "step 0.05", "run 60"],

    "pulse": ready() + ["level 0 10", "period 2.0", "step 0.05", "pattern pulse", "run 4.2", "pattern steady", "step 0.1"],

    "climb": ready() + [
        "level 0 20", "run 1.35", "period 4.0", "pattern climb", "step 0.05", "step 0.1", "step 0.1", "step 0.1", "run 8",
    ],

    "wave, both motors at their own levels": ready() + [
        "linked off", "level 0 20", "level 1 13", "period 2.9", "step 0.05", "pattern wave", "run 6.5",
        "period 0.7", "run 1.5", "stop",
    ],

    "losing the toy and getting it back": ready() + [
        "level 0 15", "period 3.0", "pattern wave", "step 0.1", "notified 1 85;", "state",
        "ended 1 Disconnected", "state", "run 2", "scanning",
    ] + connect(2)[1:] + [f"notified 2 {EDGE}", "run 1", "state"],

    "words from an old connection": ready() + [
        "ended 1 Disconnected", "scanning", "found 2 LVS-Edge36", "connected 2", "using 2", "listening 2",
        f"notified 1 {HUSH}", "state", "ended 1 Disconnected", "state", "write_failed 1 Vibrate1:3; Unreachable",
        f"notified 2 {EDGE}", "state",
    ],

    "a second toy while one is held": ready() + ["found 2 LVS-Hush12", "state", "connected 2", "using 2", "listening 2", "state"],

    "bluetooth switched off": ready() + ["level 0 10", "step 0.1", "unavailable off Bluetooth is turned off", "state", "run 1", "scanning", "state"],
    "no bluetooth": ["unavailable missing No Bluetooth adapter found", "state", "run 1", "scanning", "state"],
    "bluetooth not allowed": ["unavailable denied Windows won't let this app use Bluetooth", "state"],
    "bluetooth trouble of another kind": ready() + ["unavailable error Bluetooth didn't answer", "state", "scanning", "state"],

    "a failed write is sent again": ready() + [
        "linked off", "level 0 6", "step 0.1", "write_failed 1 Vibrate1:6; Unreachable", "step 0.1", "step 0.1",
    ],

    "replies in pieces": connect() + ["notified 1 P:36:00820", "state", "notified 1 59AD3BD;85;O", "state", "notified 1 K;", "notified 1 ERR;", "notified 1 ;;"],

    "noise without a semicolon": connect() + ["notified 1 " + "x" * 201, f"notified 1 {EDGE}", "state"],

    "sending before there is anything to write to": ["send Battery;", "stop", "power_off", "level 0 5", "run 1", "state", "found 1 LVS-Edge36", "send Battery;", "connected 1", "send Battery;", "state"],

    "a slider still moving when the toy is lost": ready() + [
        "level 0 10", "step 0.1", "ended 1 Disconnected", "level 0 12", "level 1 7", "state", "scanning",
    ] + connect(2)[1:] + ["level 0 9", "state", f"notified 2 {EDGE}", "run 1", "state"],

    # What the Edge 2 did on Nov 29, 2026.
    "the toy turns itself off": ready() + [
        "level 0 8", "step 0.1", "notified 1 POWEROFF;", "state", "run 1", "ended 1 Disconnected", "state", "scanning",
    ] + connect(2)[1:] + [f"notified 2 {EDGE}", "run 1", "state"],

    "turned off from the app": ready() + ["level 0 8", "step 0.1", "power_off", "notified 1 POWEROFF;", "state", "run 1"],

    "the toy turns off before it has said what it is": connect() + ["notified 1 POWEROFF;", "state", "run 3", "state"],

    "a reply behind POWEROFF is dropped with the connection": ready() + ["notified 1 POWEROFF;85;", "state", "run 1"],

    "a first battery reading of zero is asked again soon": connect() + [
        f"notified 1 {EDGE}", "notified 1 s0;", "state", "run 4.9", "run 0.2", "notified 1 0;", "state",
        "run 5.1", "notified 1 78;", "state", "run 59.8", "run 0.2",
    ],

    "echoes with a second semicolon": ready() + [
        "level 0 3", "step 0.1", "notified 1 Vibrate1:3;;Vibrate2:3;;", "notified 1 ;", "state",
    ],

    "a one-motor toy's echo isn't a model": ready(name="LVS-Hush11", identity=HUSH) + [
        "level 0 4", "step 0.1", "notified 1 Vibrate:4;;", "state", "step 0.1",
    ],

    # Toys that bring their own features: the demos' pretend ones, and
    # Buttplug's toys later.
    "a pretend nora: rotation turns either way, and a pattern moves the vibration only": described("nora") + [
        "state", "level 0 10", "level 1 8", "step 0.1", "reverse 1 on", "step 0.1", "state",
        "period 2.0", "pattern pulse", "run 1.2", "stop", "state", "run 0.5",
    ],

    "a pretend max: an air pump with 4 steps": described("max") + [
        "level 1 5", "step 0.1", "level 1 2", "level 0 20", "period 1.0", "pattern climb", "run 1", "stop", "state",
    ],

    "a pretend keon strokes between top and bottom": described("keon") + [
        f"battery 1 {parts.PRETEND_BATTERY}", "state", "top 90", "bottom 10", "speed 60", "run 2.2",
        "speed 70", "run 1.6", "top 50", "run 1", "stop", "state", "run 1", "speed 120", "step 0.1", "state",
    ],

    "a pretend vibsiren: linked percentages, oscillation and a heat switch": described("vibsiren") + [
        "level 0 50", "step 0.1", "state", "linked off", "level 1 100", "level 2 40", "level 3 1", "step 0.1",
        "state", "period 3.0", "pattern wave", "run 1", "stop", "state", "step 0.1",
    ],

    "linked motors each go to the same share of their own range": [
        "scanning", "found 1 Toy", "described 1 vibrate:0:100,vibrate:0:3 Toy", "step 0.1",
        "level 0 50", "step 0.1", "level 1 1", "step 0.1", "state",
    ],

    "what a toy can't do changes nothing": described("max") + [
        "level 2 5", "level 7 1", "level -1 1", "reverse 0 on", "reverse 1 on", "speed 60", "top 50", "bottom 20",
        "step 0.1", "state",
    ],

    "top and bottom stay apart": described("keon") + [
        "bottom 95", "state", "top 30", "bottom 30", "state", "top 0", "state", "bottom -5", "top 140", "state",
    ],

    "a stroker that is lost stops, and doesn't start again": described("keon") + [
        "speed 60", "run 1.2", "ended 1 Disconnected", "state", "run 1", "scanning", "found 2 Kiiroo Keon",
        f"described 2 {parts.PRETEND['keon'][1]} Kiiroo Keon", "run 1", "state",
    ],

    "a long stall while stroking starts the next move from now": described("keon") + [
        "speed 30", "run 1.1", "step 600", "step 0.1", "run 1.1",
    ],

    "a described toy before and after it is ready": [
        "scanning", "found 1 Kiiroo Keon", "level 0 5", "speed 60", "state",
        f"described 1 {parts.PRETEND['keon'][1]} Kiiroo Keon", "described 1 vibrate:0:20 Other", "state",
        "battery 1 0", "state", "battery 2 50", "battery 1 64", "state", "power_off", "run 0.5",
    ],

    "heat set in degrees": [
        "scanning", "found 1 Toy", "described 1 temperature:37:42 Toy", "step 0.1", "state",
        "level 0 3", "step 0.1", "stop", "state",
    ],

    "buttplug: edge": from_buttplug(buttplug_cases.CASES[0]),
    "buttplug: single vibrator": from_buttplug(buttplug_cases.CASES[1]),
    "buttplug: battery": from_buttplug(buttplug_cases.CASES[2]),
}
