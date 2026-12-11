"""A shape laid over the slider levels as time passes.

The sliders say how strong; the pattern says what fraction of that to send
right now. The app drives patterns ten times a second (`Toy.pump`).

The model of ios/App/VibePattern.swift and
windows/src/Tuner.Core/VibePattern.cs.
"""

from __future__ import annotations

import enum
import math


class VibePattern(enum.Enum):
    STEADY = "steady"
    PULSE = "pulse"
    WAVE = "wave"
    CLIMB = "climb"

    @property
    def title(self) -> str:
        return {
            VibePattern.STEADY: "Steady",
            VibePattern.PULSE: "Pulse",
            VibePattern.WAVE: "Wave",
            VibePattern.CLIMB: "Climb",
        }[self]

    def strength(self, time: float, period: float) -> float:
        """The fraction of the slider level to send, 0...1, `time` seconds
        into a pattern whose cycle lasts `period` seconds."""
        if self is VibePattern.STEADY or not period > 0 or not time >= 0:
            return 1.0
        phase = math.fmod(time / period, 1)  # 0..<1
        if self is VibePattern.PULSE:
            # On for the first half of the cycle, off for the second.
            return 1.0 if phase < 0.5 else 0.0
        if self is VibePattern.WAVE:
            # Swells from nothing to full and back, smoothly.
            return 0.5 - 0.5 * math.cos(2 * math.pi * phase)
        # Climb: builds from nothing to full, then drops and starts over.
        return phase

    @staticmethod
    def level(base: int, strength: float) -> int:
        """The whole-number value to send for a motor whose slider asks for
        `base`, under a pattern at `strength`."""
        return int(_rounded(base * strength))


def _rounded(value: float) -> float:
    """Swift's `Double.rounded()` and C#'s `MidpointRounding.AwayFromZero`: to
    the nearest whole number, halves away from zero. Python's own round()
    sends halves to the even neighbor: a slider at 5 at half strength would
    send 2 where the apps send 3.

    Not floor(value + 0.5): that is wrong for the number just under a half,
    where the addition itself rounds up to 1.
    """
    lower = math.floor(value)
    fraction = value - lower
    if fraction > 0.5:
        return lower + 1
    if fraction < 0.5:
        return lower
    return lower + 1 if value > 0 else lower
