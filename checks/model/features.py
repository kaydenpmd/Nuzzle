"""What a toy can do, and the controls the screen gives each part of it.

A toy's features are Buttplug's: each is one thing the toy does, such as
vibrate or rotate, or one reading it gives, such as its battery, in the order
Buttplug's device config lists them, with the range of values it takes.
Tuner's Lovense code gives the list for the toys it drives
(`lovense.features`), and a pretend toy brings its own.

The rules here turn a list of features into the controls the screen shows.
Both apps follow them: windows/src/Tuner.Core/Features.cs and
ios/App/Features.swift are this file in C# and in Swift, and the parity
checks hold the three to the same answers.

    python -m unittest discover -s checks -t .
"""

from __future__ import annotations

from dataclasses import dataclass

#: Parts that are on or off, when their range is 0 to 1. They get a switch.
SWITCH_KINDS = ["temperature", "led", "spray"]

#: Parts that move to a position. A toy with one gets the Stroke section,
#: which drives the first hw_position_with_duration, or the first position
#: when it has none. Every toy in Buttplug's config that has a position has a
#: hw_position_with_duration too (Oct 3, 2026).
STROKE_KINDS = ["hw_position_with_duration", "position"]

#: What each part is called on screen: Windows' words first, the iPhone's
#: second. A number follows when a toy has more than one of a kind.
TITLES = {
    "vibrate": ("Vibration", "Vibration"),
    "rotate": ("Rotation", "Rotation"),
    "oscillate": ("Oscillation", "Oscillation"),
    "constrict": ("Air pump", "Air Pump"),
    "temperature": ("Heat", "Heat"),
    "led": ("Light", "Light"),
    "spray": ("Spray", "Spray"),
}

LINKED_TITLES = ("Linked motors", "Linked Motors")
REVERSE_TITLES = ("Reverse rotation", "Reverse Rotation")
SPEED_TITLES = ("Speed", "Speed")
TOP_TITLES = ("Top", "Top")
BOTTOM_TITLES = ("Bottom", "Bottom")

#: The longest a slider is, in steps. A part with a longer range gets 100
#: steps, shown as a percentage.
MOST_STEPS = 100

#: The units a slider's value can have. Each platform writes them its own way
#: (`text`).
PERCENT = "%"
CELSIUS = "°C"
PER_MINUTE = "per minute"

#: The Speed slider, in strokes per minute. 0 is not stroking. One stroke is
#: there and back, two moves.
MOST_SPEED = 120
SPEED_STEP = 5

#: The pretend toys of both apps' demos that bring their own features, each
#: with the features Buttplug's config gives the real one (Oct 3, 2026). The
#: demos' Edge and Hush are Lovense toys instead, which answer as the Edge 2
#: did.
PRETEND = {
    "nora": ("Lovense Nora", "vibrate:0:20,rotate:-20:20,battery:0:100"),
    "max": ("Lovense Max", "vibrate:0:20,constrict:0:3,battery:0:100"),
    "keon": ("Kiiroo Keon", "hw_position_with_duration:0:99,battery:0:100"),
    "vibsiren": ("JoyHub VibSiren", "vibrate:0:255,vibrate:0:255,oscillate:0:255,temperature:0:1"),
}

#: What a pretend toy says its battery is, as the demos' Edge does.
PRETEND_BATTERY = 85


@dataclass(frozen=True)
class Feature:
    """One part of a toy, as Buttplug's device config gives it: its kind and
    the lowest and highest values it takes. A rotation whose lowest value is
    below 0 turns either way."""

    kind: str
    low: int
    high: int

    @property
    def turns_either_way(self) -> bool:
        return self.kind == "rotate" and self.low < 0

    @property
    def is_switch(self) -> bool:
        return self.kind in SWITCH_KINDS and self.low == 0 and self.high == 1


@dataclass(frozen=True)
class Control:
    """One control on the screen.

    `role` says what it is: "linked" (the Linked motors switch), "level" (a
    slider), "switch", "reverse" (the switch that turns a rotation the other
    way), or "speed", "top" and "bottom" (the Stroke section's sliders). The
    roles level, speed, top and bottom are sliders, and the rest switches.
    `feature` is the index of the part it drives in the toy's features, -1 for
    Linked motors. The one slider for linked motors has the index of the motor
    with the most steps. A slider goes from 0 to `steps` in steps of `step`,
    and shows its position plus `offset`, followed by `unit`.
    """

    role: str
    feature: int
    title: str
    ios_title: str
    steps: int = 1
    step: int = 1
    offset: int = 0
    unit: str = ""


def lowest(feature: Feature) -> int:
    """The value a part rests at: 0, or for heat set in degrees, its lowest
    temperature. A rotation that turns either way rests at 0."""
    return max(feature.low, 0)


def span(feature: Feature) -> int:
    return feature.high - lowest(feature)


def steps(feature: Feature) -> int:
    """How many steps the part's slider has."""
    return min(span(feature), MOST_STEPS)


def scale(position: int, wide: int, narrow: int) -> int:
    """`position` out of `narrow`, as a position out of `wide`, rounded to the
    nearest whole number with halves going up. Whole numbers only, so the
    three languages can't disagree. Anything below 1 gives 0, which also
    keeps Python's division, which rounds down, and C#'s and Swift's, which
    round toward zero, from parting ways."""
    if position <= 0 or wide <= 0 or narrow <= 0:
        return 0
    return (2 * position * wide + narrow) // (2 * narrow)


def value(feature: Feature, position: int, reversed_: bool = False) -> int:
    """What the toy is sent for a slider or switch at `position`."""
    position = max(0, min(steps(feature), position))
    whole = span(feature)
    sent = lowest(feature) + (position if whole <= MOST_STEPS else scale(position, whole, MOST_STEPS))
    return -sent if reversed_ else sent


def percent_value(feature: Feature, percent: int) -> int:
    """What a stroker is sent for a position given as a percentage of its range."""
    percent = max(0, min(100, percent))
    return feature.low + scale(percent, feature.high - feature.low, 100)


def stroke_feature(features: list[Feature]) -> int | None:
    """The index of the part the Stroke section drives, if the toy has one."""
    for kind in STROKE_KINDS:
        for index, feature in enumerate(features):
            if feature.kind == kind:
                return index
    return None


def controls(features: list[Feature], linked: bool) -> list[Control]:
    """The controls a toy with these features gets, in the order the screen
    shows them.

    Each part gets one control, in the order the toy lists them. Linked motors
    goes first, for two or more vibration motors. While it's on (`linked`),
    the motors share one slider, in the first one's place and with the range
    of the motor with the most steps. A rotation that turns either way has
    Reverse rotation under it. A stroker's parts that move get the Stroke
    section's three sliders, last. A stroker that also oscillates, as the
    Solace Pro and the OSSM do, takes either a position or a speed for the
    same motion, so its oscillation gets no control of its own.
    """
    stroke = stroke_feature(features)

    def shown(feature: Feature) -> bool:
        if feature.kind not in TITLES:
            return False
        return not (feature.kind == "oscillate" and stroke is not None)

    def level(index: int, title: str, ios_title: str) -> Control:
        feature = features[index]
        if span(feature) > MOST_STEPS:
            offset, unit = 0, PERCENT
        else:
            offset, unit = lowest(feature), CELSIUS if feature.kind == "temperature" else ""
        return Control("level", index, title, ios_title, steps(feature), 1, offset, unit)

    counts: dict[str, int] = {}
    for feature in features:
        if shown(feature):
            counts[feature.kind] = counts.get(feature.kind, 0) + 1

    found: list[Control] = []
    motors = [index for index, feature in enumerate(features) if feature.kind == "vibrate"]
    if len(motors) >= 2:
        found.append(Control("linked", -1, *LINKED_TITLES))
    seen: dict[str, int] = {}
    for index, feature in enumerate(features):
        if not shown(feature):
            continue
        title, ios_title = TITLES[feature.kind]
        if linked and len(motors) >= 2 and index in motors:
            if index == motors[0]:
                # The first of the motors that have the most steps.
                found.append(level(max(motors, key=lambda motor: steps(features[motor])), title, ios_title))
            continue
        seen[feature.kind] = seen.get(feature.kind, 0) + 1
        number = f" {seen[feature.kind]}" if counts[feature.kind] > 1 else ""
        if feature.is_switch:
            found.append(Control("switch", index, title + number, ios_title + number))
            continue
        found.append(level(index, title + number, ios_title + number))
        if feature.turns_either_way:
            found.append(Control("reverse", index, REVERSE_TITLES[0] + number, REVERSE_TITLES[1] + number))
    if stroke is not None:
        found.append(Control("speed", stroke, *SPEED_TITLES, MOST_SPEED, SPEED_STEP, 0, PER_MINUTE))
        found.append(Control("top", stroke, *TOP_TITLES, 100, 1, 0, PERCENT))
        found.append(Control("bottom", stroke, *BOTTOM_TITLES, 100, 1, 0, PERCENT))
    return found


def text(control: Control, position: int, ios: bool = False) -> str:
    """A slider's value as the screen shows it beside the slider: "12",
    "45%", "40 °C", "60 per minute". Microsoft puts a space between a number
    and its unit. Apple writes a temperature "40° C"."""
    shown = position + control.offset
    if control.unit == PERCENT:
        return f"{shown}%"
    if control.unit == CELSIUS:
        return f"{shown}° C" if ios else f"{shown} °C"
    if control.unit:
        return f"{shown} {control.unit}"
    return str(shown)


def spec(features: list[Feature]) -> str:
    """A feature list as one line of text, "vibrate:0:20,battery:0:100", for
    the sessions' scripts and transcripts."""
    return ",".join(f"{f.kind}:{f.low}:{f.high}" for f in features)


def parse(text_: str) -> list[Feature]:
    """The other way: a line from `spec` back into features."""
    found = []
    for part in filter(None, text_.split(",")):
        kind, low, high = part.split(":")
        found.append(Feature(kind, int(low), int(high)))
    return found


def described(features: list[Feature]) -> str:
    """The features as the log says them: "vibrate 0 to 20, battery 0 to 100"."""
    return ", ".join(f"{f.kind} {f.low} to {f.high}" for f in features)
