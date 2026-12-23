"""One toy: keeping it at the levels the screen asks for.

The model of windows/src/Tuner.Core/Toy.cs, method for method, and of the
logic in ios/App/Toy.swift: what is sent, when, and what is made of each
reply.

A toy comes one of two ways. A Lovense toy is found by Bluetooth and asked
what it is, and Tuner's Lovense code says what it can do and writes its
commands. A described toy comes with a list of its features from the radio
("described" in `Toy.handle_event`), and its levels go back to the radio as
numbers (`output`). The pretend toys of the demo are described toys, and so
will be the toys Buttplug's library finds.

On Windows the Bluetooth side is its own class (WindowsRadio) that reports to
`Toy.handle_event`; the events are listed there. On the iPhone, Core Bluetooth
calls straight into Toy.swift, which decides the same things at the same
moments.

Nothing here touches Bluetooth or the clock directly: bytes go out through the
`write` function given to `Toy`, a described toy's levels through `output`, a
connection to let go goes to `disconnect`, and the time comes from `clock`, so
all of it runs in a test.
"""

from __future__ import annotations

import enum
import time
from datetime import datetime
from typing import Callable

from . import features as parts
from . import lovense
from .features import Feature
from .vibe_pattern import VibePattern, _rounded


class ToyLog:
    """A rolling record of what was sent and received."""

    LIMIT = 200

    def __init__(self) -> None:
        self.lines: list[str] = []
        #: Goes up with every line, so the screen knows when to redraw.
        self.revision = 0

    @property
    def text(self) -> str:
        return "\n".join(self.lines)

    def add(self, text: str) -> None:
        self.lines.append(f"{datetime.now().strftime('%H:%M:%S.%f')[:-3]}  {text}")
        if len(self.lines) > self.LIMIT:
            del self.lines[: len(self.lines) - self.LIMIT]
        self.revision += 1


class Link(enum.Enum):
    BLUETOOTH_OFF = "bluetoothOff"
    NOT_ALLOWED = "notAllowed"
    UNSUPPORTED = "unsupported"
    SEARCHING = "searching"
    #: The toy's name is in `Toy.bluetooth_name`.
    CONNECTING = "connecting"
    READY = "ready"


class Toy:
    #: Seconds between pump runs: ten a second.
    PUMP_INTERVAL = 0.1
    BATTERY_INTERVAL = 60.0
    #: How soon the battery is asked again when the toy's first answer is 0.
    #: The Edge 2 answered 0 first each time it had been switched off
    #: and on, and a real reading a minute later (Nov 29, 2026).
    BATTERY_RETRY_INTERVAL = 5.0
    #: `DeviceType;` is asked up to five times half a second apart, the same
    #: schedule Buttplug uses.
    IDENTIFY_INTERVAL = 0.5
    IDENTIFY_TRIES = 5
    #: A reply is a few dozen characters at most. Anything this long without a
    #: semicolon is noise.
    INCOMING_LIMIT = 200

    def __init__(
        self,
        write: Callable[[int, bytes], None],
        clock: Callable[[], float] = time.monotonic,
        log: ToyLog | None = None,
        disconnect: Callable[[int], None] | None = None,
        output: Callable[[int, int, int, int], None] | None = None,
    ) -> None:
        self._write = write
        self._disconnect = disconnect
        self._output_to = output
        self._clock = clock
        self.log = log if log is not None else ToyLog()

        self.link = Link.SEARCHING
        self.bluetooth_name = ""
        #: The toy's own model code, e.g. "P" for an Edge. Empty until it answers.
        self.model = ""
        self.firmware = ""
        self.battery: int | None = None
        #: What Bluetooth said was wrong, when it was something `link` has no
        #: case for. Windows only; the window shows it under the status.
        self.problem = ""
        #: The name a described toy goes by. Empty for a Lovense toy.
        self.name = ""

        #: What the toy can do. Empty until it is known.
        self.features: list[Feature] = []
        #: The controls the screen gives those features, as `linked` has them
        #: (features.controls).
        self.controls: list[parts.Control] = []
        #: Where each part's control is, one entry per feature: a slider's
        #: position, or 1 and 0 for a switch. Before any pattern.
        self.base: list[int] = []
        #: Which rotations go the other way.
        self.reversed: list[bool] = []
        self._linked = True
        #: Strokes per minute. 0 is not stroking.
        self.speed = 0
        #: Where strokes turn, as percentages of the stroker's range.
        self.top = 100
        self.bottom = 0
        self._period = 2.0
        self._pattern = VibePattern.STEADY
        self._pattern_start = clock()

        #: Which of the radio's connections this is. None means no toy.
        self._conn: int | None = None
        #: True once the radio has found the characteristic to write to.
        self._attached = False
        #: True when the radio said what the toy can do, rather than Tuner's
        #: Lovense code.
        self._described = False
        #: The parts the pump keeps at a level, the vibration motors among them,
        #: which Linked motors and the patterns move, and the part the Stroke
        #: section drives.
        self._leveled: list[int] = []
        self._motors: list[int] = []
        self._stroke: int | None = None
        #: Replies can arrive split across notifications, so they collect here
        #: until a semicolon closes one.
        self._incoming = ""
        #: The value last sent to each part. None means "unknown, send it".
        self._sent: list[int | None] = []
        #: When the move under way ends, and whether it went to the top.
        self._stroke_end: float | None = None
        self._stroke_up = False
        self._identify_tries = 0
        # When each timer next fires, on `clock`. None means it isn't running.
        self._identify_at: float | None = None
        self._pump_at: float | None = None
        self._battery_at: float | None = None

    # -- What the screen reads

    @property
    def pattern(self) -> VibePattern:
        return self._pattern

    @pattern.setter
    def pattern(self, value: VibePattern) -> None:
        self._pattern = value
        self._pattern_start = self._clock()

    @property
    def period(self) -> float:
        """Seconds per pattern cycle."""
        return self._period

    @period.setter
    def period(self, seconds: float) -> None:
        # The pattern keeps its place in the cycle and goes on at the new
        # speed. Without this, moving the Cycle slider jumped it to another
        # place in the cycle at every step.
        if seconds == self._period:
            return
        now = self._clock()
        self._pattern_start = now - (now - self._pattern_start) * seconds / self._period
        self._period = seconds

    @property
    def linked(self) -> bool:
        """The Linked motors switch. Turning it on or off changes the controls
        and nothing in the toy."""
        return self._linked

    @linked.setter
    def linked(self, on: bool) -> None:
        if on == self._linked:
            return
        self._linked = on
        self.controls = parts.controls(self.features, on)

    @property
    def is_running(self) -> bool:
        return self.speed > 0 or any(level > 0 for level in self.base)

    @property
    def has_patterns(self) -> bool:
        """Patterns move the vibration motors and nothing else."""
        return len(self._motors) > 0

    @property
    def can_power_off(self) -> bool:
        """Only a Lovense toy can be told to turn off."""
        return self.link is Link.READY and not self._described

    @property
    def display_name(self) -> str:
        if self.name:
            return self.name
        known = lovense.friendly_name(self.model)
        if known is not None:
            return f"Lovense {known}"
        return self.bluetooth_name or "Toy"

    # -- What the screen can ask for

    def position(self, control: parts.Control) -> int:
        """Where a control stands: a slider's position, or 1 for a switch that
        is on and 0 for one that is off."""
        if control.role == "linked":
            return int(self.linked)
        if control.role == "reverse":
            return int(self.reversed[control.feature])
        if control.role == "speed":
            return self.speed
        if control.role == "top":
            return self.top
        if control.role == "bottom":
            return self.bottom
        if self.linked and control.feature in self._motors:
            return self._linked_level(control.feature)
        return self.base[control.feature]

    def _linked_level(self, index: int) -> int:
        """Where the one slider for linked motors stands, in the steps of motor
        `index`: at that motor's level while the others are at the same share
        of their ranges, as moving the slider leaves them. After Linked motors
        is turned on they may not be, and until the slider is moved it stands
        at the strongest motor's level."""
        most = parts.steps(self.features[index])
        levels = [(self.base[motor], parts.steps(self.features[motor])) for motor in self._motors]
        if all(level == parts.scale(self.base[index], steps, most) for level, steps in levels):
            return self.base[index]
        return max(parts.scale(level, most, steps) for level, steps in levels)

    def set_position(self, control: parts.Control, position: int) -> None:
        """Moves a control: a slider to `position`, a switch on for 1 and off
        for 0."""
        if control.role == "linked":
            self.linked = position > 0
        elif control.role == "reverse":
            self.set_reversed(position > 0, control.feature)
        elif control.role == "speed":
            self.set_speed(position)
        elif control.role == "top":
            self.set_top(position)
        elif control.role == "bottom":
            self.set_bottom(position)
        else:
            self.set_level(position, control.feature)

    def set_level(self, position: int, index: int) -> None:
        """Moves the slider or switch of part `index`. With Linked motors on,
        a vibration motor takes the others with it, each to the same share of
        its own range."""
        # Only a toy that is ready can be given a level. Without this, a
        # slider still being dragged at the moment the connection drops would
        # leave its level behind, and the toy would start by itself when it
        # came back.
        if self.link is not Link.READY or index not in self._leveled:
            return
        feature = self.features[index]
        most = parts.steps(feature)
        position = max(0, min(most, position))
        if index in self._motors and self.linked:
            # A two-way binding can send back the position its slider already
            # shows. That is no move, so motors at different levels stay there.
            if position == self._linked_level(index):
                return
            for other in self._motors:
                self.base[other] = parts.scale(position, parts.steps(self.features[other]), most)
        else:
            self.base[index] = position

    def set_reversed(self, on: bool, index: int) -> None:
        if self.link is Link.READY and index in self._leveled and self.features[index].turns_either_way:
            self.reversed[index] = on

    def set_speed(self, strokes: int) -> None:
        if self.link is Link.READY and self._stroke is not None:
            self.speed = max(0, min(parts.MOST_SPEED, strokes))

    def set_top(self, percent: int) -> None:
        """Top stays above Bottom."""
        if self.link is Link.READY and self._stroke is not None:
            self.top = max(self.bottom + 1, min(100, percent))

    def set_bottom(self, percent: int) -> None:
        """Bottom stays below Top."""
        if self.link is Link.READY and self._stroke is not None:
            self.bottom = max(0, min(self.top - 1, percent))

    def stop(self) -> None:
        """Every level to zero, every switch off and any stroking over, all
        written now rather than on the next tick."""
        self.base = [0] * len(self.features)
        self.speed = 0
        self._pump()

    def power_off(self) -> None:
        self.stop()
        self.send(lovense.POWER_OFF)

    # -- Keeping the toy at the asked-for levels

    def tick(self) -> None:
        """Runs whatever is due. The screen calls this many times a second;
        each timer inside keeps its own pace."""
        now = self._clock()
        if _due(self._identify_at, now):
            self._identify_at = None
            self._identify()
        if self.link is not Link.READY:
            return
        if _due(self._battery_at, now):
            self._battery_at = _next(self._battery_at, self.BATTERY_INTERVAL, now)
            self.send(lovense.BATTERY)
        if _due(self._pump_at, now):
            self._pump_at = _next(self._pump_at, self.PUMP_INTERVAL, now)
            self._pump()

    def _pump(self) -> None:
        """Runs ten times a second while connected. Works out what each part
        should be doing right now and sends only what changed, which is also
        what keeps a dragged slider from flooding the toy with commands. A
        pattern moves the vibration motors and nothing else."""
        if self.link is not Link.READY:
            return
        now = self._clock()
        strength = self._pattern.strength(now - self._pattern_start, self.period)
        for index in self._leveled:
            feature = self.features[index]
            want = parts.value(feature, self.base[index], self.reversed[index])
            if index in self._motors:
                want = VibePattern.level(want, strength)
            if self._sent[index] != want and self._send_value(index, want, 0):
                self._sent[index] = want
        self._stroke_on(now)

    def _stroke_on(self, now: float) -> None:
        """Sends a stroker its next move when the one under way ends: to Top,
        then to Bottom, and so on, each taking half a stroke. A move ends when
        it was planned to, so the strokes keep their speed though the pump
        runs only ten times a second. A new Speed, Top or Bottom starts with
        the next move. With Speed at 0 no more moves go out, and the move
        under way finishes."""
        if self._stroke is None or self.speed <= 0:
            self._stroke_end = None
            return
        if self._stroke_end is not None and not _due(self._stroke_end, now):
            return
        move = 30.0 / self.speed
        end = now + move if self._stroke_end is None else _next(self._stroke_end, move, now)
        up = not self._stroke_up
        target = parts.percent_value(self.features[self._stroke], self.top if up else self.bottom)
        if self._send_value(self._stroke, target, int(_rounded((end - now) * 1000))):
            self._stroke_up = up
            self._stroke_end = end

    def _send_value(self, index: int, value: int, milliseconds: int) -> bool:
        """Sends part `index` a value: as a number to the radio for a
        described toy, or as a Lovense command."""
        if self._described:
            if self._conn is None or self._output_to is None:
                return False
            self._output_to(self._conn, index, value, milliseconds)
            took = f" in {milliseconds} ms" if milliseconds > 0 else ""
            self.log.add(f"→ Feature {index}: {self.features[index].kind} {value}{took}")
            return True
        # A Lovense toy's parts are its motors and nothing else.
        if len(self._motors) == 1:
            return self.send(lovense.vibrate_all(value))
        return self.send(lovense.vibrate(self._motors.index(index) + 1, value))

    def send(self, command: str) -> bool:
        if self._conn is None or not self._attached:
            return False
        self._write(self._conn, command.encode("utf-8"))
        self.log.add(f"→ {command}")
        return True

    # -- Finding and losing the toy

    def _reset(self) -> None:
        """Forgets the current toy. The sliders go to zero so that a reconnect
        never starts the toy on its own."""
        self._conn = None
        self._attached = False
        self._described = False
        self._identify_at = None
        self._pump_at = None
        self._battery_at = None
        self._incoming = ""
        self._identify_tries = 0
        self._know([])
        self.battery = None
        self.model = ""
        self.firmware = ""
        self.bluetooth_name = ""
        self.name = ""

    def _know(self, features: list[Feature]) -> None:
        """Takes the toy's features. Every control starts again from zero."""
        self.features = list(features)
        self.controls = parts.controls(self.features, self.linked)
        self.base = [0] * len(features)
        self.reversed = [False] * len(features)
        self._sent = [None] * len(features)
        self.speed = 0
        self._stroke_end = None
        self._stroke_up = False
        self._leveled = [control.feature for control in parts.controls(self.features, linked=False)
                         if control.role in ("level", "switch")]
        self._motors = [index for index in self._leveled if features[index].kind == "vibrate"]
        self._stroke = parts.stroke_feature(features)

    def _identify(self) -> None:
        """Asks the toy what it is, up to five times half a second apart. A
        toy that never answers is still usable."""
        if self.link is Link.READY or self._conn is None:
            return
        if self._identify_tries >= self.IDENTIFY_TRIES:
            self.model = lovense.model_from_bluetooth_name(self.bluetooth_name) or ""
            self._know(lovense.features(self.model))
            guess = "model " + self.model if self.model else "a one-motor toy"
            self.log.add("No DeviceType answer. Treating it as " + guess)
            self._become_ready()
            return
        self._identify_tries += 1
        self.send(lovense.DEVICE_TYPE)
        self._identify_at = self._clock() + self.IDENTIFY_INTERVAL

    def _become_ready(self) -> None:
        if self.link is Link.READY:
            return
        self.link = Link.READY
        self._sent = [None] * len(self.features)
        now = self._clock()
        self._pump_at = now + self.PUMP_INTERVAL
        if not self._described:
            self._battery_at = now + self.BATTERY_INTERVAL
            self.send(lovense.BATTERY)

    def _handle(self, message: str) -> None:
        self.log.add(f"← {message}")
        reply = lovense.parse(message)
        if reply.kind == "deviceType":
            # A toy that turns out to be another model than the one guessed
            # from its name starts again from zero.
            if self.model != reply.model:
                self.model = reply.model
                self._know(lovense.features(self.model))
            self.firmware = reply.firmware
            self._become_ready()
        elif reply.kind == "battery":
            self._battery_reading(reply.level)
        elif reply.kind == "powerOff":
            # The toy is turning off. Windows hadn't noticed one 8.75 seconds
            # after the app's own PowerOff; (Nov 29, 2026), so the connection
            # ends here.
            self._abandon("Turned off")

    def _battery_reading(self, level: int) -> None:
        if level == 0 and self.battery is None:
            # Not measured yet, so not shown. A Lovense toy is asked again
            # soon. A described toy's radio decides when it asks.
            if not self._described:
                self._battery_at = self._clock() + self.BATTERY_RETRY_INTERVAL
        else:
            self.battery = level

    def _abandon(self, reason: str) -> None:
        """Ends the connection from this side, as if it had dropped: says why
        in the log, forgets the toy, and tells the radio to let it go.
        Toy.swift's abandon does the same."""
        conn = self._conn
        self.log.add(reason)
        self._reset()
        self.link = Link.SEARCHING
        if conn is not None and self._disconnect is not None:
            self._disconnect(conn)

    # -- What the radio reports

    def handle_event(self, event: tuple) -> None:
        """Takes one event from the radio. Each is a tuple that starts with
        its name (in C#, a RadioEvent record of that name); everything about
        one connection carries that connection's number, so a late word from a
        connection already given up on changes nothing.

            ("scanning",)                         looking for a toy
            ("unavailable", reason, detail)       "off", "missing", "denied" or "error"
            ("found", conn, name)                 a toy was seen; connecting to it
            ("connected", conn, [service uuids])
            ("using", conn, service uuid)         the write characteristic is known
            ("listening", conn, error or None)    replies are (or aren't) coming
            ("notified", conn, bytes)             the toy said something
            ("write_failed", conn, bytes, error)
            ("ended", conn, text)                 the connection is over; text is the log line

        A described toy has none of the four that carry Lovense's bytes
        (connected, using, listening and notified), and two of its own:

            ("described", conn, name, [Feature])  the toy is ready, and this is what it can do
            ("battery", conn, level)              its battery, 0...100
        """
        kind = event[0]

        if kind == "scanning":
            self.problem = ""
            self.link = Link.SEARCHING
            self.log.add("Searching")
            return

        if kind == "unavailable":
            _, reason, detail = event
            self._reset()
            self.problem = ""
            if reason == "off":
                self.link = Link.BLUETOOTH_OFF
            elif reason == "denied":
                self.link = Link.NOT_ALLOWED
            elif reason == "missing":
                self.link = Link.UNSUPPORTED
            else:
                self.link = Link.SEARCHING
                self.problem = detail
            self.log.add(f"Bluetooth isn't available: {detail}")
            return

        if kind == "found":
            _, conn, name = event
            if self._conn is not None:
                return
            self._conn = conn
            self.bluetooth_name = name
            self.link = Link.CONNECTING
            self.log.add(f"Found {name}")
            return

        # Everything below belongs to one connection.
        if len(event) < 2 or event[1] != self._conn:
            return

        if kind == "connected":
            self.log.add("Connected")
            self.log.add("Services: " + ", ".join(short_uuid(uuid) for uuid in event[2]))
        elif kind == "using":
            self._attached = True
            self.log.add(f"Using service {short_uuid(event[2])}")
        elif kind == "listening":
            if event[2]:
                self.log.add(f"Couldn't listen for replies: {event[2]}")
            self._identify_tries = 0
            self._identify()
        elif kind == "notified":
            self._notified(event[2])
        elif kind == "described":
            if self.link is Link.READY:
                return
            _, _, name, features = event
            self._described = True
            self.name = name
            self._know(features)
            self.log.add(f"{name}: {parts.described(features)}")
            self._become_ready()
        elif kind == "battery":
            self.log.add(f"← Battery {event[2]}")
            self._battery_reading(event[2])
        elif kind == "write_failed":
            _, _, data, error = event
            self.log.add(f"Couldn't send {data.decode('utf-8', 'replace')} ({error})")
            # Whatever the toy is doing now, it isn't known any more. The next
            # pump sends every level again.
            self._sent = [None] * len(self.features)
        elif kind == "ended":
            self.log.add(event[2])
            self._reset()
            self.link = Link.SEARCHING

    def _notified(self, data: bytes) -> None:
        self._incoming += data.decode("utf-8", "replace")
        while ";" in self._incoming:
            message, _, self._incoming = self._incoming.partition(";")
            # The Edge 2 answers each Vibrate command with the command and a
            # second semicolon ("Vibrate1:3;;"). Nothing between the two is a reply.
            if message:
                self._handle(message)
        if len(self._incoming) > self.INCOMING_LIMIT:
            self._incoming = ""


#: A timer due within a nanosecond is due. Its times are sums of tenths of a
#: second, which a binary fraction only comes close to, and without this a
#: beat can land a whole tick late.
SLACK = 1e-9


def _due(at: float | None, now: float) -> bool:
    return at is not None and now >= at - SLACK


def _next(due: float, interval: float, now: float) -> float:
    """When a repeating timer fires next. After a long stall (a sleeping PC)
    it starts over from now rather than firing once for every beat it missed."""
    due += interval
    return due if due > now + SLACK else now + interval


_BLUETOOTH_BASE_TAIL = "-0000-1000-8000-00805F9B34FB"


def short_uuid(uuid: str) -> str:
    """A UUID the way the iPhone's log prints it: upper case, and four digits
    for the standard short ones. Windows always gives the long form."""
    uuid = uuid.upper()
    if len(uuid) == 36 and uuid.startswith("0000") and uuid.endswith(_BLUETOOTH_BASE_TAIL):
        return uuid[4:8]
    return uuid


class Outbox:
    """What is waiting to be written to the toy, oldest first.

    A level that hasn't gone out yet is replaced by the newer one for the same
    motor, so a slow link falls behind by one write and no more. Toy.swift has
    the same queue for the iPhone.
    """

    def __init__(self) -> None:
        self._queue: list[bytes] = []

    def __len__(self) -> int:
        return len(self._queue)

    def add(self, data: bytes) -> None:
        motor = motor_of(data)
        if motor is not None:
            for index, queued in enumerate(self._queue):
                if motor_of(queued) == motor:
                    self._queue[index] = data
                    return
        self._queue.append(data)

    def put_back(self, data: bytes) -> None:
        """Puts a write that failed back at the front, so it goes out next. A
        level is dropped instead when a newer one for its motor is waiting,
        because that one replaces it anyway."""
        motor = motor_of(data)
        if motor is not None and any(motor_of(waiting) == motor for waiting in self._queue):
            return
        self._queue.insert(0, data)

    def take(self) -> bytes | None:
        return self._queue.pop(0) if self._queue else None

    def clear(self) -> None:
        self._queue.clear()


def motor_of(data: bytes) -> str | None:
    """ "Vibrate1" for b"Vibrate1:12;". None for anything that isn't a level."""
    text = data.decode("ascii", "replace")
    if not text.startswith("Vibrate"):
        return None
    return text.split(":", 1)[0]
