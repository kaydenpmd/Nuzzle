"""Whole sessions with a toy, written as scripts and played to the model.

A script is a list of lines: something the radio reports, something the
person does, or time passing. Playing one gives a transcript: every write with
its time and connection, every connection the toy tells the radio to let go
("<time> <conn> disconnect"), the toy's state wherever the script asks for
it, and the log at the end.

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

    level <motor> <level>                 a slider is moved
    linked on|off                         the switch that gives both motors one level
    pattern steady|pulse|wave|climb
    period <seconds>
    stop
    power_off
    send <command>

    step <seconds>                        the clock moves, then one tick
    run <seconds>                         the same in 50 ms ticks, as the app does
    state                                 put the toy's state in the transcript
"""

from __future__ import annotations

from checks import buttplug_cases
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

    def write(conn: int, data: bytes) -> None:
        elapsed = clock.milliseconds - round(START * 1000)
        transcript.append(f"{elapsed} {conn} {data.decode('utf-8')}")

    def disconnect(conn: int) -> None:
        elapsed = clock.milliseconds - round(START * 1000)
        transcript.append(f"{elapsed} {conn} disconnect")

    toy = Toy(write, clock, disconnect=disconnect)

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
        elif op == "level":
            motor, _, level = rest.partition(" ")
            toy.set_level(int(level), int(motor))
        elif op == "linked":
            toy.linked = rest == "on"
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
        else:
            raise ValueError(f"unknown script line: {line}")

    for said in toy.log.lines:
        transcript.append("| " + said.split("  ", 1)[1])
    return transcript


def state_line(toy: Toy) -> str:
    return (
        f"= link={toy.link.value} name={toy.bluetooth_name} model={toy.model} firmware={toy.firmware}"
        f" battery={'-' if toy.battery is None else toy.battery} base={toy.base[0]},{toy.base[1]}"
        f" motors={toy.motor_count} running={'yes' if toy.is_running else 'no'}"
        f" linked={'yes' if toy.linked else 'no'} pattern={toy.pattern.value} period={toy.period:.1f}"
        f" display={toy.display_name} problem={toy.problem}"
    )


def connect(conn: int = 1, name: str = "LVS-Edge36") -> list[str]:
    return ["scanning", f"found {conn} {name}", f"connected {conn}", f"using {conn}", f"listening {conn}"]


def ready(conn: int = 1, name: str = "LVS-Edge36", identity: str = EDGE) -> list[str]:
    return connect(conn, name) + [f"notified {conn} {identity}", "step 0.1"]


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

    "linked sliders": ready() + [
        "level 1 14", "state", "step 0.1", "linked off", "level 0 3", "level 2 4", "level 1 99", "level 0 -4", "state", "step 0.1",
    ],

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

    # What the owner's Edge 2 did on 29 Nov 2026.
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

    "buttplug: edge": from_buttplug(buttplug_cases.CASES[0]),
    "buttplug: single vibrator": from_buttplug(buttplug_cases.CASES[1]),
    "buttplug: battery": from_buttplug(buttplug_cases.CASES[2]),
}
