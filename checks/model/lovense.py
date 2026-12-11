"""Everything this app knows about how Lovense toys talk, in one file.

Lovense toys speak plain text over Bluetooth LE: you write a short command
ending in a semicolon to one characteristic ("TX") and the toy answers on
another ("RX"). Nothing here is official. It comes from the Buttplug project's
protocol notes (buttplug.io/stpihkal/protocols/lovense) and its device config,
both checked on Nov 28, 2026. CLAUDE.md lists what was read.

This is the model of ios/App/Lovense.swift and
windows/src/Tuner.Core/Lovense.cs: the same names, the same tables, the same
decisions, in a language that runs anywhere. checks/parity.py compares the
tables in the three files.
"""

from __future__ import annotations

from dataclasses import dataclass

from .features import Feature

# ---------------------------------------------------------------- Finding a toy

#: Advertised names start with one of these, e.g. "LVS-Edge36".
NAME_PREFIXES = ["LVS-", "LOVE-"]

# Service UUIDs, compared in upper case. First and second generation toys use
# fixed services. Third generation toys (the Edge 2 among them) use one of
# about forty UUIDs that differ only in their first group, so they are matched
# by what they share.
FIRST_GENERATION_SERVICE = "FFF0"
#: The same service spelled out in full, which is how Windows reports it.
FIRST_GENERATION_SERVICE_LONG = "0000FFF0-0000-1000-8000-00805F9B34FB"
SECOND_GENERATION_SERVICE = "6E400001-B5A3-F393-E0A9-E50E24DCCA9E"
THIRD_GENERATION_SUFFIX = "-4BD4-BBD5-A6920E4C5653"


def is_lovense_name(name: str | None) -> bool:
    if name is None:
        return False
    return any(name.startswith(prefix) for prefix in NAME_PREFIXES)


def is_lovense_service(uuid_string: str) -> bool:
    uuid = uuid_string.upper()
    return (
        uuid == FIRST_GENERATION_SERVICE
        or uuid == FIRST_GENERATION_SERVICE_LONG
        or uuid == SECOND_GENERATION_SERVICE
        or uuid.endswith(THIRD_GENERATION_SUFFIX)
    )


# ----------------------------------------------------------------------- Models

#: Every vibrating toy takes levels 0...20.
MAX_LEVEL = 20

# The toy answers `DeviceType;` with a short model code. These are the ones
# with two vibration motors that are driven separately, with `Vibrate1` and
# `Vibrate2`. Everything else is treated as one motor.
TWO_MOTOR_MODELS = {
    "P",   # Edge, Edge 2
    "J",   # Dolce
    "EB",  # Hyphy
    "N",   # Gemini
}

MODEL_NAMES = {
    "A": "Nora", "C": "Nora", "B": "Max", "L": "Ambi", "S": "Lush",
    "Z": "Hush", "W": "Domi", "P": "Edge", "O": "Osci", "X": "Ferri",
    "R": "Diamo", "J": "Dolce", "EB": "Hyphy", "N": "Gemini",
}


def motor_count(model: str) -> int:
    return 2 if model in TWO_MOTOR_MODELS else 1


def features(model: str) -> list[Feature]:
    """What the app drives on a toy of this model: its vibration motors and
    its battery, in the order Buttplug's config lists them. Buttplug gives
    some models more, such as the Nora's rotation, which Tuner doesn't send
    yet."""
    return [Feature("vibrate", 0, MAX_LEVEL)] * motor_count(model) + [Feature("battery", 0, 100)]


def friendly_name(model: str) -> str | None:
    """ "Edge" for "P". None when the code isn't one this file knows."""
    return MODEL_NAMES.get(model)


def model_from_bluetooth_name(name: str) -> str | None:
    """A fallback for when the toy never answers `DeviceType;`: newer toys put
    the product name in the Bluetooth name ("LVS-Edge36"), older ones put the
    model code there ("LVS-P36")."""
    prefix = next((p for p in NAME_PREFIXES if name.startswith(p)), None)
    if prefix is None:
        return None
    letters = ""
    for character in name[len(prefix):]:
        if not character.isalpha():
            break
        letters += character
    if not letters:
        return None
    for code, product in MODEL_NAMES.items():
        # "Nora" maps from both A and C; either drives it the same way here.
        if product.lower() == letters.lower():
            return code
    return letters.upper() if len(letters) <= 2 else None


# --------------------------------------------------------------------- Commands

DEVICE_TYPE = "DeviceType;"
BATTERY = "Battery;"
POWER_OFF = "PowerOff;"


def clamp(level: int) -> int:
    return max(0, min(MAX_LEVEL, level))


def vibrate_all(level: int) -> str:
    """Sets every motor at once. The only vibrate command one-motor toys need."""
    return f"Vibrate:{clamp(level)};"


def vibrate(motor: int, level: int) -> str:
    """Sets one motor on a two-motor toy. `motor` counts from 1, as the toy does."""
    return f"Vibrate{motor}:{clamp(level)};"


# ---------------------------------------------------------------------- Replies

@dataclass(frozen=True)
class Reply:
    """One reply from the toy. `kind` says which of the other fields mean
    anything: "ok", "error", "deviceType" (model, firmware), "battery" (level,
    0...100), "powerOff" or "other" (text)."""

    kind: str
    model: str = ""
    firmware: str = ""
    level: int | None = None
    text: str = ""


def parse(text: str) -> Reply:
    """`text` is one reply with its closing semicolon already removed.

    Replies don't say which command they answer, so they are told apart by
    shape: that is how every Lovense client does it.
    """
    text = text.strip()
    if text == "OK":
        return Reply("ok")
    if text == "ERR":
        return Reply("error")
    # The Edge 2 said this as it turned off, from its button and from
    # PowerOff; alike (Nov 29, 2026).
    if text == "POWEROFF":
        return Reply("powerOff")

    # e.g. "P:36:0082059AD3BD" is an Edge on firmware 36. A model code is one
    # or two letters, as all 36 are that Buttplug's Lovense service UUIDs carry
    # in their first two bytes ("P0" is P). So "Vibrate:3", a one-motor toy's
    # echo of its command, isn't one: the Edge 2 echoes its own (Nov 29, 2026).
    parts = text.split(":")
    if len(parts) >= 2 and 1 <= len(parts[0]) <= 2 and all(c.isalpha() for c in parts[0]):
        return Reply("deviceType", model=parts[0], firmware=parts[1])

    # A toy that is busy vibrating prefixes its battery reading with "s".
    digits = text[1:] if text.startswith("s") else text
    if digits != "" and all(c in "0123456789" for c in digits):
        try:
            level = int(digits)
        except ValueError:
            level = None
        if level is not None and 0 <= level <= 100:
            return Reply("battery", level=level)
    return Reply("other", text=text)
