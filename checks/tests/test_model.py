"""Runs the model against Buttplug's Lovense test cases and against everything
CLAUDE.md says the apps must do.

    python -m unittest discover -s checks -t .

These tests are what make the model worth trusting. The C# is then held to
the model: ParityTests.cs plays it the sessions in checks/sessions.py and asks
it the questions in ParityData.cs, and ToyTests.cs restates the main rules
below in C#.
"""

import math
import unittest

from checks import buttplug_cases
from checks.model import features as parts
from checks.model import lovense
from checks.model.features import Feature
from checks.model.toy import Link, Outbox, Toy, motor_of, short_uuid
from checks.model.vibe_pattern import VibePattern

EDGE_SERVICE = "50300001-0023-4bd4-bbd5-a6920e4c5653"
SERVICES = [
    "00001800-0000-1000-8000-00805f9b34fb",
    "0000180a-0000-1000-8000-00805f9b34fb",
    EDGE_SERVICE,
]


def motors(toy: Toy) -> int:
    """How many vibration motors the toy has, as far as it knows."""
    return sum(1 for feature in toy.features if feature.kind == "vibrate")


class ManualClock:
    """Counts whole milliseconds, so that stepping it 0.05 s twenty times
    lands on exactly the second and not a hair short of it."""

    def __init__(self, start: float = 1000.0) -> None:
        self.milliseconds = round(start * 1000)

    @property
    def now(self) -> float:
        return self.milliseconds / 1000

    def __call__(self) -> float:
        return self.now

    def advance(self, seconds: float) -> None:
        self.milliseconds += round(seconds * 1000)


class Rig:
    """A Toy with a clock that moves when told to, and a record of its writes
    and of the connections it let go."""

    def __init__(self) -> None:
        self.clock = ManualClock()
        self.written: list[tuple[int, str]] = []
        self.disconnected: list[int] = []
        #: What a described toy was sent: (connection, feature, value, milliseconds).
        self.outputs: list[tuple[int, int, int, int]] = []
        self.toy = Toy(lambda conn, data: self.written.append((conn, data.decode())), self.clock,
                       disconnect=self.disconnected.append,
                       output=lambda *sent: self.outputs.append(sent))

    def take(self) -> list[str]:
        commands = [command for _, command in self.written]
        self.written.clear()
        return commands

    def said(self) -> list[str]:
        """The log without its times."""
        return [line.split("  ", 1)[1] for line in self.toy.log.lines]

    def connect(self, name: str = "LVS-Edge36", conn: int = 1) -> None:
        """Everything the radio reports up to the moment replies can arrive."""
        toy = self.toy
        toy.handle_event(("scanning",))
        toy.handle_event(("found", conn, name))
        toy.handle_event(("connected", conn, SERVICES))
        toy.handle_event(("using", conn, EDGE_SERVICE))
        toy.handle_event(("listening", conn, None))

    def ready(self, identity: bytes = b"P:36:0082059AD3BD;", name: str = "LVS-Edge36", conn: int = 1) -> None:
        """Connected, identified, and past the first pump, with nothing left
        in the record of writes."""
        self.connect(name, conn)
        self.toy.handle_event(("notified", conn, identity))
        self.step(0.1)
        self.take()

    def step(self, seconds: float) -> None:
        self.clock.advance(seconds)
        self.toy.tick()

    def run(self, seconds: float, tick: float = 0.05) -> None:
        """Lets time pass the way the app does: a tick every 50 ms."""
        for _ in range(round(seconds / tick)):
            self.step(tick)


class LovenseTests(unittest.TestCase):
    def test_names(self):
        self.assertTrue(lovense.is_lovense_name("LVS-Edge36"))
        self.assertTrue(lovense.is_lovense_name("LOVE-Max"))
        self.assertFalse(lovense.is_lovense_name("AirPods"))
        self.assertFalse(lovense.is_lovense_name("lvs-edge36"))
        self.assertFalse(lovense.is_lovense_name(""))
        self.assertFalse(lovense.is_lovense_name(None))

    def test_buttplug_looks_for_the_same_names(self):
        self.assertEqual(sorted(prefix + "*" for prefix in lovense.NAME_PREFIXES), buttplug_cases.NAMES)

    def test_every_service_in_buttplugs_config_is_recognised(self):
        self.assertEqual(len(buttplug_cases.SERVICES), 41)
        for uuid, ends in buttplug_cases.SERVICES.items():
            self.assertTrue(lovense.is_lovense_service(uuid), uuid)
            self.assertTrue(lovense.is_lovense_service(uuid.upper()), uuid)
            # The apps pick TX and RX by what they can do, never by UUID,
            # which only works if they are two different characteristics.
            self.assertNotEqual(ends["tx"], ends["rx"])
        self.assertTrue(lovense.is_lovense_service("FFF0"))

    def test_other_services_are_not(self):
        for uuid in ["180A", "180F", "00001800-0000-1000-8000-00805f9b34fb",
                     "0000180a-0000-1000-8000-00805f9b34fb", "6e400002-b5a3-f393-e0a9-e50e24dcca9e", ""]:
            self.assertFalse(lovense.is_lovense_service(uuid), uuid)

    def test_two_motor_models_agree_with_buttplug(self):
        two = set(buttplug_cases.TWO_MOTOR)
        # Osci 3. Buttplug's source says it may use a newer command format, so
        # it is left as a one-motor toy on purpose until someone has one.
        two.discard("OC")
        self.assertEqual(two, lovense.TWO_MOTOR_MODELS)
        for model in two:
            self.assertEqual(lovense.motor_count(model), 2)
        for model in ["Z", "S", "A", "", "ZZ", "p"]:
            self.assertEqual(lovense.motor_count(model), 1)

    def test_friendly_names(self):
        self.assertEqual(lovense.friendly_name("P"), "Edge")
        self.assertEqual(lovense.friendly_name("Z"), "Hush")
        self.assertEqual(lovense.friendly_name("EB"), "Hyphy")
        self.assertIsNone(lovense.friendly_name("QQ"))
        self.assertIsNone(lovense.friendly_name(""))

    def test_model_from_bluetooth_name(self):
        self.assertEqual(lovense.model_from_bluetooth_name("LVS-Edge36"), "P")
        self.assertEqual(lovense.model_from_bluetooth_name("LVS-P36"), "P")
        self.assertEqual(lovense.model_from_bluetooth_name("LVS-A011"), "A")
        self.assertEqual(lovense.model_from_bluetooth_name("LVS-Hush12"), "Z")
        self.assertEqual(lovense.model_from_bluetooth_name("LOVE-edge"), "P")
        self.assertEqual(lovense.model_from_bluetooth_name("LVS-eb7"), "EB")
        self.assertIsNone(lovense.model_from_bluetooth_name("LVS-DoesntMatter"))
        self.assertIsNone(lovense.model_from_bluetooth_name("LVS-36"))
        self.assertIsNone(lovense.model_from_bluetooth_name("LVS-"))
        self.assertIsNone(lovense.model_from_bluetooth_name("Edge36"))

    def test_commands_stay_in_range(self):
        self.assertEqual(lovense.vibrate_all(25), "Vibrate:20;")
        self.assertEqual(lovense.vibrate_all(-3), "Vibrate:0;")
        self.assertEqual(lovense.vibrate_all(7), "Vibrate:7;")
        self.assertEqual(lovense.vibrate(1, 12), "Vibrate1:12;")
        self.assertEqual(lovense.vibrate(2, 99), "Vibrate2:20;")
        self.assertEqual(lovense.DEVICE_TYPE, "DeviceType;")
        self.assertEqual(lovense.BATTERY, "Battery;")
        self.assertEqual(lovense.POWER_OFF, "PowerOff;")

    def test_replies(self):
        self.assertEqual(lovense.parse("OK").kind, "ok")
        self.assertEqual(lovense.parse("ERR").kind, "error")
        reply = lovense.parse("P:36:0082059AD3BD")
        self.assertEqual((reply.kind, reply.model, reply.firmware), ("deviceType", "P", "36"))
        reply = lovense.parse("EI:3:AABBCCDDEEFF")
        self.assertEqual((reply.kind, reply.model, reply.firmware), ("deviceType", "EI", "3"))
        self.assertEqual((lovense.parse("85").kind, lovense.parse("85").level), ("battery", 85))
        self.assertEqual((lovense.parse("s85").kind, lovense.parse("s85").level), ("battery", 85))
        self.assertEqual(lovense.parse("100").level, 100)
        self.assertEqual(lovense.parse("0").level, 0)
        self.assertEqual(lovense.parse(" 85\r\n").level, 85)
        for text in ["101", "", "s", "12:34", "-5", "8.5", "ok", "99999999999999999999", ":36", "P36"]:
            self.assertEqual(lovense.parse(text).kind, "other", text)
        self.assertEqual(lovense.parse("  hello ").text, "hello")
        # A Status reply looks like a tiny battery reading. The apps never
        # send Status, so they never get one.
        self.assertEqual(lovense.parse("2").kind, "battery")
        # What the Edge 2 said on Nov 29, 2026.
        self.assertEqual(lovense.parse("POWEROFF").kind, "powerOff")
        self.assertEqual(lovense.parse("poweroff").kind, "other")
        self.assertEqual(lovense.parse("Vibrate1:3").kind, "other")
        self.assertEqual(lovense.parse("Vibrate:3").kind, "other", "an echo, not a model called Vibrate")
        self.assertEqual(lovense.parse("Preset:3").kind, "other", "model codes are one or two letters")
        self.assertEqual((lovense.parse("s0").kind, lovense.parse("s0").level), ("battery", 0))


class VibePatternTests(unittest.TestCase):
    def test_titles(self):
        self.assertEqual([p.title for p in VibePattern], ["Steady", "Pulse", "Wave", "Climb"])

    def test_steady_is_always_full(self):
        for time in [0, 0.3, 5, 1e6]:
            self.assertEqual(VibePattern.STEADY.strength(time, 2), 1)

    def test_pulse_is_on_then_off(self):
        self.assertEqual(VibePattern.PULSE.strength(0.0, 2), 1)
        self.assertEqual(VibePattern.PULSE.strength(0.99, 2), 1)
        self.assertEqual(VibePattern.PULSE.strength(1.0, 2), 0)
        self.assertEqual(VibePattern.PULSE.strength(1.99, 2), 0)
        self.assertEqual(VibePattern.PULSE.strength(2.0, 2), 1)

    def test_wave_swells_and_falls(self):
        self.assertAlmostEqual(VibePattern.WAVE.strength(0, 2), 0, places=12)
        self.assertAlmostEqual(VibePattern.WAVE.strength(0.5, 2), 0.5, places=12)
        self.assertAlmostEqual(VibePattern.WAVE.strength(1, 2), 1, places=12)
        self.assertAlmostEqual(VibePattern.WAVE.strength(1.5, 2), 0.5, places=12)

    def test_climb_builds_then_drops(self):
        self.assertEqual(VibePattern.CLIMB.strength(0, 4), 0)
        self.assertAlmostEqual(VibePattern.CLIMB.strength(3, 4), 0.75, places=12)
        self.assertEqual(VibePattern.CLIMB.strength(4, 4), 0)

    def test_nonsense_times_and_periods_mean_full(self):
        for pattern in VibePattern:
            self.assertEqual(pattern.strength(1, 0), 1)
            self.assertEqual(pattern.strength(1, -2), 1)
            self.assertEqual(pattern.strength(-1, 2), 1)
            self.assertEqual(pattern.strength(math.nan, 2), 1)
            self.assertEqual(pattern.strength(1, math.nan), 1)

    def test_levels_round_halves_up(self):
        self.assertEqual(VibePattern.level(20, 0.5), 10)
        self.assertEqual(VibePattern.level(5, 0.5), 3)    # 2.5, where Python's own round() gives 2
        self.assertEqual(VibePattern.level(1, 0.5), 1)    # 0.5
        self.assertEqual(VibePattern.level(3, 0.5), 2)    # 1.5
        self.assertEqual(VibePattern.level(0, 1), 0)
        self.assertEqual(VibePattern.level(20, 1), 20)
        self.assertEqual(VibePattern.level(20, 0), 0)
        self.assertEqual(VibePattern.level(255, 1), 255, "any motor's range, not only Lovense's")

    def test_strengths_and_levels_stay_in_range(self):
        for pattern in VibePattern:
            for period in [0.5, 2, 8]:
                for tick in range(400):
                    strength = pattern.strength(tick * 0.1, period)
                    self.assertTrue(0 <= strength <= 1, (pattern, period, tick, strength))
                    self.assertTrue(0 <= VibePattern.level(20, strength) <= 20)


class ButtplugCaseTests(unittest.TestCase):
    """What Buttplug's own tests expect of a Lovense client, byte for byte."""

    def run_case(self, case):
        rig = Rig()
        toy = rig.toy
        # Starting up: the first write must be Buttplug's first write, and its
        # notification must identify the toy.
        rig.connect("LVS-DoesntMatter")
        self.assertEqual([c.encode() for c in rig.take()], case["init_writes"], case["file"])
        for data in case["init_notifications"]:
            toy.handle_event(("notified", 1, data))
        self.assertIs(toy.link, Link.READY)
        self.assertEqual(toy.display_name, case["expected_name"])
        self.assertEqual(rig.take(), ["Battery;"])

        # The app's first pump brings every motor to a known zero. Buttplug
        # has no such step, so let it happen and compare from there on.
        rig.step(0.1)
        rig.take()
        toy.linked = False

        expected_battery = None
        for step in case["steps"]:
            kind = step[0]
            if kind == "vibrate":
                for index, speed in step[1]:
                    toy.set_level(VibePattern.level(lovense.MAX_LEVEL, speed), index)
                rig.step(0.1)
            elif kind == "stop":
                toy.stop()
            elif kind == "battery":
                toy.send(lovense.BATTERY)
                expected_battery = step[1]
            elif kind == "writes":
                self.assertEqual([c.encode() for c in rig.take()], step[1], case["file"])
            elif kind == "notifications":
                for data in step[1]:
                    toy.handle_event(("notified", 1, data))
                if expected_battery is not None:
                    self.assertEqual(toy.battery, round(expected_battery * 100))

    def test_edge(self):
        self.run_case(buttplug_cases.CASES[0])

    def test_single_vibrator(self):
        self.run_case(buttplug_cases.CASES[1])

    def test_battery(self):
        self.run_case(buttplug_cases.CASES[2])


class ToyTests(unittest.TestCase):
    def test_starts_out_searching_with_nothing_to_say(self):
        rig = Rig()
        self.assertIs(rig.toy.link, Link.SEARCHING)
        self.assertEqual(rig.toy.base, [])
        self.assertFalse(rig.toy.send("Battery;"))
        rig.step(1)
        self.assertEqual(rig.take(), [])

    def test_connecting_asks_what_the_toy_is(self):
        rig = Rig()
        rig.toy.handle_event(("scanning",))
        rig.toy.handle_event(("found", 1, "LVS-Edge36"))
        self.assertIs(rig.toy.link, Link.CONNECTING)
        self.assertEqual(rig.toy.bluetooth_name, "LVS-Edge36")
        rig.toy.handle_event(("connected", 1, SERVICES))
        self.assertFalse(rig.toy.send("Battery;"), "nothing to write to yet")
        rig.toy.handle_event(("using", 1, EDGE_SERVICE))
        self.assertEqual(rig.take(), [])
        rig.toy.handle_event(("listening", 1, None))
        self.assertEqual(rig.take(), ["DeviceType;"])
        self.assertIs(rig.toy.link, Link.CONNECTING)

    def test_an_answer_makes_it_ready(self):
        rig = Rig()
        rig.connect()
        rig.take()
        rig.toy.handle_event(("notified", 1, b"P:36:0082059AD3BD;"))
        toy = rig.toy
        self.assertIs(toy.link, Link.READY)
        self.assertEqual((toy.model, toy.firmware, motors(toy)), ("P", "36", 2))
        self.assertEqual(toy.features, lovense.features("P"))
        self.assertTrue(toy.can_power_off)
        self.assertEqual(toy.display_name, "Lovense Edge")
        self.assertEqual(rig.take(), ["Battery;"])
        # The first pump puts both motors at a known zero.
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:0;", "Vibrate2:0;"])
        # No more DeviceType once it has answered.
        rig.run(3)
        self.assertEqual(rig.take(), [])

    def test_asks_five_times_then_goes_by_the_name(self):
        rig = Rig()
        rig.connect("LVS-Edge36")
        asked_at = [rig.clock.now] if rig.take() == ["DeviceType;"] else []
        start = rig.clock.now
        for _ in range(100):
            rig.step(0.05)
            if "DeviceType;" in rig.take():
                asked_at.append(rig.clock.now)
            if rig.toy.link is Link.READY:
                break
        self.assertEqual([round(t - start, 2) for t in asked_at], [0, 0.5, 1.0, 1.5, 2.0])
        self.assertEqual(round(rig.clock.now - start, 2), 2.5)
        self.assertEqual((rig.toy.model, motors(rig.toy)), ("P", 2))
        self.assertTrue(any("No DeviceType answer. Treating it as model P" in line for line in rig.toy.log.lines))

    def test_a_silent_toy_with_an_unknown_name_gets_one_slider(self):
        rig = Rig()
        rig.connect("LVS-DoesntMatter")
        rig.run(2.5)
        self.assertIs(rig.toy.link, Link.READY)
        self.assertEqual((rig.toy.model, motors(rig.toy)), ("", 1))
        self.assertEqual(rig.toy.display_name, "LVS-DoesntMatter")
        self.assertTrue(any("Treating it as a one-motor toy" in line for line in rig.toy.log.lines))
        rig.take()
        rig.toy.set_level(9, 0)
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate:9;"])

    def test_a_late_answer_still_counts(self):
        rig = Rig()
        rig.connect("LVS-DoesntMatter")
        rig.run(2.5)
        rig.toy.set_level(6, 0)
        rig.step(0.1)
        self.assertEqual(rig.take()[-1], "Vibrate:6;")
        # It turns out to be an Edge. Its two motors start again from zero,
        # sent by name.
        rig.toy.handle_event(("notified", 1, b"P:36:0082059AD3BD;"))
        self.assertEqual(motors(rig.toy), 2)
        self.assertEqual(rig.toy.base, [0, 0, 0])
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:0;", "Vibrate2:0;"])

    def test_listening_trouble_is_logged_and_not_fatal(self):
        rig = Rig()
        toy = rig.toy
        toy.handle_event(("found", 1, "LVS-Hush12"))
        toy.handle_event(("connected", 1, SERVICES))
        toy.handle_event(("using", 1, EDGE_SERVICE))
        toy.handle_event(("listening", 1, "Unreachable"))
        self.assertTrue(any("Couldn't listen for replies: Unreachable" in line for line in toy.log.lines))
        rig.run(2.5)
        self.assertIs(toy.link, Link.READY)
        self.assertEqual(toy.model, "Z")

    def test_levels_go_out_on_the_pump_and_only_when_changed(self):
        rig = Rig()
        rig.ready()
        rig.toy.linked = False
        rig.toy.set_level(5, 0)
        self.assertEqual(rig.take(), [], "nothing is written from the slider itself")
        rig.step(0.05)
        self.assertEqual(rig.take(), [], "the pump runs every tenth of a second, not every tick")
        rig.step(0.05)
        self.assertEqual(rig.take(), ["Vibrate1:5;"])
        rig.run(1)
        self.assertEqual(rig.take(), [], "an unchanged level is not written again")
        rig.toy.set_level(5, 1)
        rig.toy.set_level(7, 1)
        rig.toy.set_level(9, 1)
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate2:9;"], "a dragged slider sends where it ended up")

    def test_linked_motors_move_together(self):
        rig = Rig()
        rig.ready()
        self.assertTrue(rig.toy.linked)
        rig.toy.set_level(14, 1)
        self.assertEqual(rig.toy.base, [14, 14, 0])
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:14;", "Vibrate2:14;"])
        rig.toy.linked = False
        rig.toy.set_level(3, 0)
        self.assertEqual(rig.toy.base, [3, 14, 0])
        rig.toy.set_level(4, 2)
        self.assertEqual(rig.toy.base, [3, 14, 0], "the third feature is the battery")
        rig.toy.set_level(99, 1)
        self.assertEqual(rig.toy.base, [3, 20, 0])

    def test_a_one_motor_toy_uses_one_command(self):
        rig = Rig()
        rig.ready(b"Z:11:0082059AD3BD;", "LVS-Hush11")
        self.assertEqual(rig.toy.display_name, "Lovense Hush")
        rig.toy.linked = False
        rig.toy.set_level(8, 0)
        self.assertEqual(rig.toy.base, [8, 0])
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate:8;"])

    def test_stop_is_written_at_once(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(12, 0)
        rig.step(0.1)
        rig.take()
        rig.toy.stop()
        self.assertEqual(rig.take(), ["Vibrate1:0;", "Vibrate2:0;"], "no waiting for the next pump")
        self.assertEqual(rig.toy.base, [0, 0, 0])
        self.assertFalse(rig.toy.is_running)
        rig.toy.stop()
        self.assertEqual(rig.take(), [], "already at zero")

    def test_power_off_stops_first(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(12, 0)
        rig.step(0.1)
        rig.take()
        rig.toy.power_off()
        self.assertEqual(rig.take(), ["Vibrate1:0;", "Vibrate2:0;", "PowerOff;"])
        self.assertEqual(rig.disconnected, [], "not until the toy says it is turning off")

    def test_battery_is_asked_at_the_start_and_every_minute(self):
        rig = Rig()
        rig.connect()
        rig.toy.handle_event(("notified", 1, b"P:36:0082059AD3BD;"))
        self.assertIn("Battery;", rig.take())
        rig.toy.handle_event(("notified", 1, b"85;"))
        self.assertEqual(rig.toy.battery, 85)
        rig.run(59.9)
        self.assertNotIn("Battery;", rig.take())
        rig.run(0.2)
        self.assertEqual(rig.take().count("Battery;"), 1)
        rig.toy.handle_event(("notified", 1, b"s84;"))
        self.assertEqual(rig.toy.battery, 84)
        rig.run(60)
        self.assertEqual(rig.take().count("Battery;"), 1)

    def test_a_long_stall_does_not_fire_every_missed_beat(self):
        rig = Rig()
        rig.ready()
        rig.step(600)  # the PC slept for ten minutes
        self.assertEqual(rig.take().count("Battery;"), 1)
        rig.step(0.05)
        self.assertEqual(rig.take(), [])

    def test_pulse_switches_on_and_off(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(10, 0)
        rig.toy.period = 2.0
        # Chosen halfway between two pumps, so that the moments the pattern
        # switches (1 s, 2 s, ...) fall between pumps too and not on one.
        rig.step(0.05)
        started = rig.clock.now
        rig.toy.pattern = VibePattern.PULSE
        seen = []
        for _ in range(80):  # four seconds
            rig.step(0.05)
            for command in rig.take():
                seen.append((round(rig.clock.now - started, 2), command))
        self.assertEqual(seen, [
            (0.05, "Vibrate1:10;"), (0.05, "Vibrate2:10;"),
            (1.05, "Vibrate1:0;"), (1.05, "Vibrate2:0;"),
            (2.05, "Vibrate1:10;"), (2.05, "Vibrate2:10;"),
            (3.05, "Vibrate1:0;"), (3.05, "Vibrate2:0;"),
        ])

    def test_choosing_a_pattern_starts_it_from_the_beginning(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(20, 0)
        rig.run(1.35)
        rig.take()
        rig.toy.period = 4.0
        rig.toy.pattern = VibePattern.CLIMB
        rig.step(0.05)
        self.assertEqual(rig.take(), ["Vibrate1:0;", "Vibrate2:0;"], "0.05 s into a four-second climb: 20 x 0.0125")
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:1;", "Vibrate2:1;"], "0.15 s in: 20 x 0.0375")
        rig.step(0.1)
        self.assertEqual(rig.take(), [], "0.25 s in: 20 x 0.0625 is still 1")
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:2;", "Vibrate2:2;"], "0.35 s in: 20 x 0.0875")

    def test_a_new_cycle_changes_the_speed_and_keeps_the_place(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(20, 0)
        rig.toy.period = 4.0
        rig.toy.pattern = VibePattern.CLIMB
        rig.run(1.0)
        rig.take()
        rig.toy.period = 2.0
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:6;", "Vibrate2:6;"],
                         "a quarter of the way up, then 0.1 s at the new speed: 20 x 0.3. A jump would give 20 x 0.55")

    def test_wave_never_writes_more_than_the_pump_allows(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(20, 0)
        rig.toy.period = 0.5
        rig.toy.pattern = VibePattern.WAVE
        rig.run(5)
        commands = rig.take()
        self.assertLessEqual(len(commands), 2 * 50 + 2)
        self.assertTrue(all(c.startswith("Vibrate") for c in commands))

    def test_losing_the_toy_zeroes_the_sliders(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(15, 0)
        rig.toy.pattern = VibePattern.WAVE
        rig.toy.period = 3.0
        rig.step(0.1)
        rig.toy.handle_event(("notified", 1, b"85;"))
        rig.take()
        rig.toy.handle_event(("ended", 1, "Disconnected"))
        toy = rig.toy
        self.assertIs(toy.link, Link.SEARCHING)
        self.assertEqual(toy.base, [])
        self.assertEqual(toy.features, [])
        self.assertEqual((toy.model, toy.firmware, toy.bluetooth_name, toy.battery), ("", "", "", None))
        self.assertIn("Disconnected", toy.log.lines[-1])
        rig.run(2)
        self.assertEqual(rig.take(), [], "nothing is written to a toy that isn't there")
        # What the person chose stays chosen.
        self.assertIs(toy.pattern, VibePattern.WAVE)
        self.assertEqual(toy.period, 3.0)

    def test_reconnecting_never_starts_the_toy(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(15, 0)
        rig.step(0.1)
        rig.toy.handle_event(("ended", 1, "Disconnected"))
        rig.take()
        rig.connect(conn=2)
        rig.toy.handle_event(("notified", 2, b"P:36:0082059AD3BD;"))
        rig.run(1)
        self.assertEqual(rig.written, [(2, "DeviceType;"), (2, "Battery;"), (2, "Vibrate1:0;"), (2, "Vibrate2:0;")])

    def test_a_slider_moved_with_no_toy_changes_nothing(self):
        rig = Rig()
        rig.toy.set_level(9, 0)
        self.assertEqual(rig.toy.base, [])
        rig.connect()
        rig.toy.set_level(9, 0)
        self.assertEqual(rig.toy.base, [], "not until the toy is ready")
        rig.toy.handle_event(("notified", 1, b"P:36:0082059AD3BD;"))
        rig.toy.set_level(9, 0)
        self.assertEqual(rig.toy.base, [9, 9, 0])
        # The connection drops while a slider is still being dragged.
        rig.toy.handle_event(("ended", 1, "Disconnected"))
        rig.toy.set_level(12, 0)
        self.assertEqual(rig.toy.base, [])
        self.assertFalse(rig.toy.is_running)
        rig.take()
        rig.connect(conn=2)
        rig.toy.handle_event(("notified", 2, b"P:36:0082059AD3BD;"))
        rig.run(1)
        self.assertEqual(rig.take(), ["DeviceType;", "Battery;", "Vibrate1:0;", "Vibrate2:0;"])

    def test_words_from_an_old_connection_change_nothing(self):
        rig = Rig()
        rig.ready()
        rig.toy.handle_event(("ended", 1, "Disconnected"))
        rig.connect(conn=2)
        rig.take()
        rig.toy.handle_event(("notified", 1, b"Z:11:0082059AD3BD;"))
        self.assertIs(rig.toy.link, Link.CONNECTING)
        rig.toy.handle_event(("ended", 1, "Disconnected"))
        self.assertIs(rig.toy.link, Link.CONNECTING)
        self.assertEqual(rig.toy.bluetooth_name, "LVS-Edge36")
        rig.toy.handle_event(("notified", 2, b"P:36:0082059AD3BD;"))
        self.assertIs(rig.toy.link, Link.READY)

    def test_a_second_toy_is_ignored_while_one_is_held(self):
        rig = Rig()
        rig.ready()
        rig.toy.handle_event(("found", 2, "LVS-Hush12"))
        self.assertEqual(rig.toy.bluetooth_name, "LVS-Edge36")
        self.assertIs(rig.toy.link, Link.READY)

    def test_bluetooth_trouble_shows_as_the_right_state(self):
        for reason, link, problem in [
            ("off", Link.BLUETOOTH_OFF, ""),
            ("missing", Link.UNSUPPORTED, ""),
            ("denied", Link.NOT_ALLOWED, ""),
            ("error", Link.SEARCHING, "Bluetooth didn't answer"),
        ]:
            rig = Rig()
            rig.ready()
            rig.toy.set_level(10, 0)
            rig.toy.handle_event(("unavailable", reason, "Bluetooth didn't answer"))
            self.assertIs(rig.toy.link, link, reason)
            self.assertEqual(rig.toy.problem, problem, reason)
            self.assertEqual(rig.toy.base, [], reason)
            self.assertEqual(rig.toy.bluetooth_name, "", reason)
            rig.toy.handle_event(("scanning",))
            self.assertIs(rig.toy.link, Link.SEARCHING)
            self.assertEqual(rig.toy.problem, "")

    def test_a_failed_write_is_sent_again(self):
        rig = Rig()
        rig.ready()
        rig.toy.linked = False
        rig.toy.set_level(6, 0)
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:6;"])
        rig.toy.handle_event(("write_failed", 1, b"Vibrate1:6;", "Unreachable"))
        self.assertTrue(any("Couldn't send Vibrate1:6; (Unreachable)" in line for line in rig.toy.log.lines))
        rig.step(0.1)
        self.assertEqual(rig.take(), ["Vibrate1:6;", "Vibrate2:0;"], "every level, since none is known any more")

    def test_replies_split_across_notifications(self):
        rig = Rig()
        rig.connect()
        rig.toy.handle_event(("notified", 1, b"P:36:00820"))
        self.assertIs(rig.toy.link, Link.CONNECTING)
        rig.toy.handle_event(("notified", 1, b"59AD3BD;85;O"))
        self.assertIs(rig.toy.link, Link.READY)
        self.assertEqual((rig.toy.model, rig.toy.battery), ("P", 85))
        rig.toy.handle_event(("notified", 1, b"K;"))
        self.assertTrue(rig.toy.log.lines[-1].endswith("← OK"))

    def test_the_toy_saying_it_turns_off_ends_the_connection(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(8, 0)
        rig.step(0.1)
        rig.take()
        # The toy's own button: it says so, then goes.
        rig.toy.handle_event(("notified", 1, b"POWEROFF;"))
        toy = rig.toy
        self.assertIs(toy.link, Link.SEARCHING)
        self.assertEqual(toy.base, [])
        self.assertEqual(toy.bluetooth_name, "")
        self.assertEqual(rig.disconnected, [1], "the radio is told to let the connection go")
        self.assertEqual(rig.said()[-2:], ["← POWEROFF", "Turned off"])
        rig.run(1)
        self.assertEqual(rig.take(), [], "nothing is written to a toy that has gone")
        # The radio's own word on the connection comes later and changes nothing.
        lines = len(toy.log.lines)
        toy.handle_event(("ended", 1, "Disconnected"))
        self.assertEqual(len(toy.log.lines), lines)
        rig.connect(conn=2)
        toy.handle_event(("notified", 2, b"P:36:0082059AD3BD;"))
        rig.run(1)
        self.assertEqual(rig.take(), ["DeviceType;", "Battery;", "Vibrate1:0;", "Vibrate2:0;"])

    def test_a_first_battery_reading_of_zero_is_asked_again_soon(self):
        rig = Rig()
        rig.connect()
        rig.toy.handle_event(("notified", 1, b"P:36:0082059AD3BD;"))
        self.assertIn("Battery;", rig.take())
        rig.toy.handle_event(("notified", 1, b"s0;"))
        self.assertIsNone(rig.toy.battery, "not shown")
        rig.run(4.9)
        self.assertNotIn("Battery;", rig.take())
        rig.run(0.2)
        self.assertEqual(rig.take().count("Battery;"), 1, "five seconds later")
        rig.toy.handle_event(("notified", 1, b"0;"))
        self.assertIsNone(rig.toy.battery)
        rig.run(5.1)
        self.assertEqual(rig.take().count("Battery;"), 1, "and again")
        rig.toy.handle_event(("notified", 1, b"78;"))
        self.assertEqual(rig.toy.battery, 78)
        # The last ask was at 10.1 seconds, and the next is a minute after it.
        rig.run(59.8)
        self.assertNotIn("Battery;", rig.take(), "back to once a minute")
        rig.run(0.2)
        self.assertEqual(rig.take().count("Battery;"), 1)

    def test_empty_replies_are_skipped(self):
        rig = Rig()
        rig.ready()
        rig.toy.handle_event(("notified", 1, b"Vibrate1:3;;Vibrate2:3;;"))
        rig.toy.handle_event(("notified", 1, b";"))
        self.assertEqual(rig.said()[-2:], ["← Vibrate1:3", "← Vibrate2:3"])

    def test_noise_without_a_semicolon_is_dropped(self):
        rig = Rig()
        rig.connect()
        rig.toy.handle_event(("notified", 1, b"x" * 201))
        rig.toy.handle_event(("notified", 1, b"P:36:0082059AD3BD;"))
        self.assertIs(rig.toy.link, Link.READY)
        self.assertEqual(rig.toy.model, "P")

    def test_the_log_keeps_the_last_200_lines(self):
        rig = Rig()
        for index in range(450):
            rig.toy.log.add(f"line {index}")
        self.assertEqual(len(rig.toy.log.lines), 200)
        self.assertTrue(rig.toy.log.lines[0].endswith("line 250"))
        self.assertTrue(rig.toy.log.lines[-1].endswith("line 449"))
        self.assertEqual(rig.toy.log.revision, 450)
        self.assertEqual(rig.toy.log.text.count("\n"), 199)

    def test_the_log_reads_like_the_iphones(self):
        rig = Rig()
        rig.ready()
        rig.toy.set_level(3, 0)
        rig.step(0.1)
        said = [line.split("  ", 1)[1] for line in rig.toy.log.lines]
        self.assertEqual(said, [
            "Searching",
            "Found LVS-Edge36",
            "Connected",
            "Services: 1800, 180A, 50300001-0023-4BD4-BBD5-A6920E4C5653",
            "Using service 50300001-0023-4BD4-BBD5-A6920E4C5653",
            "→ DeviceType;",
            "← P:36:0082059AD3BD",
            "→ Battery;",
            "→ Vibrate1:0;",
            "→ Vibrate2:0;",
            "→ Vibrate1:3;",
            "→ Vibrate2:3;",
        ])

    def test_short_uuids(self):
        self.assertEqual(short_uuid("0000fff0-0000-1000-8000-00805f9b34fb"), "FFF0")
        self.assertEqual(short_uuid("0000180A-0000-1000-8000-00805F9B34FB"), "180A")
        self.assertEqual(short_uuid(EDGE_SERVICE), EDGE_SERVICE.upper())
        self.assertEqual(short_uuid("6e400001-b5a3-f393-e0a9-e50e24dcca9e"), "6E400001-B5A3-F393-E0A9-E50E24DCCA9E")
        self.assertEqual(short_uuid("12345678-0000-1000-8000-00805f9b34fb"), "12345678-0000-1000-8000-00805F9B34FB")
        self.assertEqual(short_uuid("fff0"), "FFF0")


class FeatureTests(unittest.TestCase):
    """The rules that turn what a toy can do into the controls on screen."""

    def roles(self, spec: str, linked: bool = False) -> list[tuple[str, int, str]]:
        return [(c.role, c.feature, c.title) for c in parts.controls(parts.parse(spec), linked)]

    def test_the_edge_has_linked_motors_and_two_vibrations(self):
        self.assertEqual(self.roles(parts.spec(lovense.features("P"))), [
            ("linked", -1, "Linked motors"), ("level", 0, "Vibration 1"), ("level", 1, "Vibration 2"),
        ])

    def test_linked_motors_have_one_slider(self):
        self.assertEqual(self.roles(parts.spec(lovense.features("P")), linked=True), [
            ("linked", -1, "Linked motors"), ("level", 0, "Vibration"),
        ])
        # In the first motor's place, with the range of the motor with the
        # most steps. The other parts keep their own controls.
        self.assertEqual(self.roles("led:0:1,vibrate:0:3,rotate:-20:20,vibrate:0:100,vibrate:0:100", linked=True), [
            ("linked", -1, "Linked motors"), ("switch", 0, "Light"), ("level", 3, "Vibration"),
            ("level", 2, "Rotation"), ("reverse", 2, "Reverse rotation"),
        ])

    def test_a_one_motor_toy_has_one_vibration(self):
        for linked in (True, False):
            self.assertEqual(self.roles(parts.spec(lovense.features("Z")), linked), [("level", 0, "Vibration")])

    def test_a_rotation_that_turns_either_way_has_reverse_under_it(self):
        self.assertEqual(self.roles(parts.PRETEND["nora"][1]), [
            ("level", 0, "Vibration"), ("level", 1, "Rotation"), ("reverse", 1, "Reverse rotation"),
        ])
        self.assertEqual(self.roles("rotate:0:255"), [("level", 0, "Rotation")])

    def test_numbers_count_within_a_kind(self):
        self.assertEqual(self.roles("rotate:-20:20,vibrate:0:20,rotate:-20:20"), [
            ("level", 0, "Rotation 1"), ("reverse", 0, "Reverse rotation 1"), ("level", 1, "Vibration"),
            ("level", 2, "Rotation 2"), ("reverse", 2, "Reverse rotation 2"),
        ])

    def test_switches_for_heat_light_and_spray_that_are_on_or_off(self):
        self.assertEqual(self.roles("temperature:0:1,led:0:1,spray:0:1,constrict:0:1"), [
            ("switch", 0, "Heat"), ("switch", 1, "Light"), ("switch", 2, "Spray"), ("level", 3, "Air pump"),
        ])

    def test_a_stroker_gets_the_stroke_section_in_place_of_its_oscillation(self):
        self.assertEqual(self.roles(parts.PRETEND["keon"][1]), [
            ("speed", 0, "Speed"), ("top", 0, "Top"), ("bottom", 0, "Bottom"),
        ])
        # The Solace Pro and the OSSM take either a position or a speed.
        self.assertEqual(self.roles("hw_position_with_duration:0:100,oscillate:0:20,battery:0:100"), [
            ("speed", 0, "Speed"), ("top", 0, "Top"), ("bottom", 0, "Bottom"),
        ])
        # The Umove Device drives its stroke by its timed position.
        self.assertEqual(self.roles("vibrate:0:10000,hw_position_with_duration:0:632,position:0:632,temperature:37:42"), [
            ("level", 0, "Vibration"), ("level", 3, "Heat"), ("speed", 1, "Speed"), ("top", 1, "Top"), ("bottom", 1, "Bottom"),
        ])
        self.assertEqual(self.roles("position:0:1000"), [("speed", 0, "Speed"), ("top", 0, "Top"), ("bottom", 0, "Bottom")])

    def test_readings_and_unknown_kinds_get_no_control(self):
        self.assertEqual(self.roles("battery:0:100,pressure:0:2000,unknown:0:5"), [])
        self.assertEqual(self.roles(""), [])

    def test_iphone_titles_are_title_style(self):
        found = parts.controls(parts.parse("vibrate:0:20,vibrate:0:20,constrict:0:3,rotate:-20:20"), linked=False)
        self.assertEqual([c.ios_title for c in found],
                         ["Linked Motors", "Vibration 1", "Vibration 2", "Air Pump", "Rotation", "Reverse Rotation"])

    def test_steps_values_and_what_the_slider_shows(self):
        edge = Feature("vibrate", 0, 20)
        wide = Feature("vibrate", 0, 255)
        nora = Feature("rotate", -20, 20)
        heat = Feature("temperature", 37, 42)
        self.assertEqual([parts.steps(f) for f in (edge, wide, nora, heat)], [20, 100, 20, 5])
        self.assertEqual(parts.value(edge, 12), 12)
        self.assertEqual(parts.value(edge, 25), 20, "never past the toy's range")
        self.assertEqual(parts.value(wide, 50), 128, "127.5, a half, goes up")
        self.assertEqual(parts.value(wide, 100), 255)
        self.assertEqual(parts.value(nora, 8, True), -8)
        self.assertEqual(parts.value(heat, 0), 37)
        self.assertEqual(parts.value(heat, 3), 40)
        self.assertEqual(parts.percent_value(Feature("hw_position_with_duration", 0, 99), 90), 89)
        self.assertEqual(parts.percent_value(Feature("hw_position_with_duration", 0, 99), 50), 50)
        level, = parts.controls([edge], linked=False)
        percent, = parts.controls([wide], linked=False)
        degrees, = parts.controls([heat], linked=False)
        speed = parts.controls([Feature("position", 0, 100)], linked=False)[0]
        self.assertEqual([parts.text(level, 12), parts.text(percent, 45), parts.text(speed, 60)],
                         ["12", "45%", "60 per minute"])
        self.assertEqual([parts.text(degrees, 3), parts.text(degrees, 3, ios=True)], ["40 °C", "40° C"])

    def test_spec_reads_back(self):
        for _, spec in parts.PRETEND.values():
            self.assertEqual(parts.spec(parts.parse(spec)), spec)


class DescribedToyTests(unittest.TestCase):
    """A toy that comes with its own features, as the demos' pretend toys do."""

    def rig(self, key: str) -> Rig:
        rig = Rig()
        name, spec = parts.PRETEND[key]
        rig.toy.handle_event(("scanning",))
        rig.toy.handle_event(("found", 1, name))
        rig.toy.handle_event(("described", 1, name, parts.parse(spec)))
        rig.step(0.1)
        rig.outputs.clear()
        return rig

    def test_ready_on_its_features_with_no_lovense_bytes(self):
        rig = self.rig("nora")
        toy = rig.toy
        self.assertIs(toy.link, Link.READY)
        self.assertEqual(toy.display_name, "Lovense Nora")
        self.assertFalse(toy.can_power_off)
        self.assertEqual(rig.written, [], "nothing is asked of it in Lovense's words")
        toy.power_off()
        self.assertEqual(rig.written, [])

    def test_levels_go_out_as_numbers_on_the_pump(self):
        rig = self.rig("nora")
        rig.toy.set_level(8, 1)
        rig.toy.set_reversed(True, 1)
        self.assertEqual(rig.outputs, [])
        rig.step(0.1)
        self.assertEqual(rig.outputs, [(1, 1, -8, 0)])

    def test_each_control_reads_and_moves_its_own_part(self):
        toy = self.rig("vibsiren").toy
        toy.set_position(toy.controls[0], 0)
        _, first, _, _, heat = toy.controls
        toy.set_position(first, 60)
        toy.set_position(heat, 1)
        self.assertEqual([toy.position(control) for control in toy.controls], [0, 60, 0, 0, 1])
        self.assertEqual(toy.base, [60, 0, 0, 1])
        self.assertTrue(toy.has_patterns)
        nora = self.rig("nora").toy
        _, _, reverse = nora.controls
        nora.set_position(reverse, 1)
        self.assertEqual((nora.position(reverse), nora.reversed), (1, [False, True, False]))
        keon = self.rig("keon").toy
        speed, top, bottom = keon.controls
        keon.set_position(speed, 60)
        keon.set_position(top, 90)
        keon.set_position(bottom, 10)
        self.assertEqual([keon.position(control) for control in keon.controls], [60, 90, 10])
        self.assertFalse(keon.has_patterns, "patterns move vibration motors only")

    def test_turning_linked_motors_on_moves_nothing_until_the_slider_moves(self):
        toy = self.rig("vibsiren").toy
        toy.linked = False
        toy.set_level(20, 0)
        toy.set_level(70, 1)
        toy.linked = True
        slider = toy.controls[1]
        self.assertEqual((slider.title, toy.position(slider)), ("Vibration", 70), "the strongest motor's level")
        toy.set_position(slider, 70)
        self.assertEqual(toy.base, [20, 70, 0, 0], "the position it shows is no move")
        toy.set_position(slider, 71)
        self.assertEqual(toy.base, [71, 71, 0, 0])

    def test_the_slider_stays_where_it_was_put_when_ranges_differ(self):
        rig = Rig()
        rig.toy.handle_event(("found", 1, "Toy"))
        rig.toy.handle_event(("described", 1, "Toy", parts.parse("vibrate:0:3,vibrate:0:100")))
        slider = rig.toy.controls[1]
        for position in range(101):
            rig.toy.set_position(slider, position)
            self.assertEqual(rig.toy.position(slider), position)
        self.assertEqual(rig.toy.base, [3, 100])

    def test_stop_ends_everything_at_once(self):
        rig = self.rig("vibsiren")
        rig.toy.set_level(60, 0)
        rig.toy.set_level(1, 3)
        rig.step(0.1)
        rig.outputs.clear()
        rig.toy.stop()
        self.assertEqual(rig.outputs, [(1, 0, 0, 0), (1, 1, 0, 0), (1, 3, 0, 0)])
        self.assertFalse(rig.toy.is_running)

    def test_strokes_turn_at_top_and_bottom_and_stop_with_stop(self):
        rig = self.rig("keon")
        rig.toy.set_top(80)
        rig.toy.set_bottom(20)
        rig.toy.set_speed(60)
        self.assertTrue(rig.toy.is_running)
        rig.run(1)
        self.assertEqual(rig.outputs, [(1, 0, 79, 500), (1, 0, 20, 500)], "to Top first, half a second each way")
        rig.toy.stop()
        rig.run(2)
        self.assertEqual(len(rig.outputs), 2, "no move after Stop")
        self.assertFalse(rig.toy.is_running)

    def test_losing_it_forgets_its_features(self):
        rig = self.rig("keon")
        rig.toy.set_speed(60)
        rig.toy.handle_event(("ended", 1, "Disconnected"))
        self.assertEqual((rig.toy.features, rig.toy.speed, rig.toy.name), ([], 0, ""))
        self.assertFalse(rig.toy.can_power_off)


class OutboxTests(unittest.TestCase):
    def drain(self, outbox):
        taken = []
        while (data := outbox.take()) is not None:
            taken.append(data.decode())
        return taken

    def test_keeps_order(self):
        outbox = Outbox()
        for command in [b"DeviceType;", b"Battery;", b"Vibrate1:3;", b"PowerOff;"]:
            outbox.add(command)
        self.assertEqual(len(outbox), 4)
        self.assertEqual(self.drain(outbox), ["DeviceType;", "Battery;", "Vibrate1:3;", "PowerOff;"])
        self.assertIsNone(outbox.take())

    def test_a_newer_level_replaces_the_one_still_waiting(self):
        outbox = Outbox()
        for command in [b"Vibrate1:3;", b"Vibrate2:3;", b"Battery;", b"Vibrate1:9;", b"Vibrate1:12;", b"Vibrate2:0;"]:
            outbox.add(command)
        self.assertEqual(self.drain(outbox), ["Vibrate1:12;", "Vibrate2:0;", "Battery;"])

    def test_one_motor_levels_replace_each_other_too(self):
        outbox = Outbox()
        for command in [b"Vibrate:3;", b"Vibrate:4;", b"Vibrate1:5;"]:
            outbox.add(command)
        self.assertEqual(self.drain(outbox), ["Vibrate:4;", "Vibrate1:5;"])

    def test_a_write_that_failed_goes_next_unless_a_newer_level_is_waiting(self):
        outbox = Outbox()
        for command in [b"Vibrate1:0;", b"Battery;"]:
            outbox.add(command)
        for command in [b"Vibrate1:12;", b"Vibrate2:12;", b"PowerOff;"]:
            outbox.put_back(command)
        self.assertEqual(self.drain(outbox), ["PowerOff;", "Vibrate2:12;", "Vibrate1:0;", "Battery;"])

    def test_other_commands_are_never_dropped(self):
        outbox = Outbox()
        for command in [b"Battery;", b"Battery;", b"DeviceType;", b"DeviceType;"]:
            outbox.add(command)
        self.assertEqual(len(outbox), 4)
        outbox.clear()
        self.assertEqual(len(outbox), 0)

    def test_motor_of(self):
        self.assertEqual(motor_of(b"Vibrate1:12;"), "Vibrate1")
        self.assertEqual(motor_of(b"Vibrate:0;"), "Vibrate")
        self.assertIsNone(motor_of(b"Battery;"))
        self.assertIsNone(motor_of(b""))


if __name__ == "__main__":
    unittest.main()
