import Foundation

/// One part of a toy, as Buttplug's device config gives it: its kind, by
/// Buttplug's name for it, and the lowest and highest values it takes. A
/// rotation whose lowest value is below 0 turns either way.
struct Feature: Equatable {
    let kind: String
    let low: Int
    let high: Int

    var turnsEitherWay: Bool { kind == "rotate" && low < 0 }

    var isSwitch: Bool { Features.switchKinds.contains(kind) && low == 0 && high == 1 }
}

/// One control on the screen. `feature` is the index of the part it drives in
/// the toy's features, -1 for Linked Motors. The one slider for linked motors
/// has the index of the motor with the most steps. A slider goes from 0 to
/// `steps` in steps of `step`, and shows its position plus `offset`, followed
/// by `unit`.
struct Control: Equatable, Identifiable {
    /// What a control is. `toggle` is the model's and the C#'s "switch",
    /// which is a word Swift keeps for itself.
    enum Role {
        /// The Linked Motors switch.
        case linked
        /// A part's slider.
        case level
        /// A part that is on or off.
        case toggle
        /// The switch that turns a rotation the other way.
        case reverse
        /// The Stroke section's sliders.
        case speed, top, bottom
    }

    let role: Role
    let feature: Int
    let title: String
    var steps = 1
    var step = 1
    var offset = 0
    var unit = ""

    var isSlider: Bool { [.level, .speed, .top, .bottom].contains(role) }

    /// The three sliders of the Stroke section.
    var isStroke: Bool { [.speed, .top, .bottom].contains(role) }

    /// No two controls of one toy share a role and a part.
    var id: String { "\(role) \(feature)" }
}

/// What a toy can do, and the controls the screen gives each part of it.
///
/// A toy's features are Buttplug's: each is one thing the toy does, such as
/// vibrate or rotate, or one reading it gives, such as its battery, in the
/// order Buttplug's device config lists them. `Lovense.features(model:)` gives
/// the list for the toys this app drives, and a described toy brings its own.
///
/// This is checks/model/features.py in Swift, name for name, and
/// windows/src/Tuner.Core/Features.cs is the same in C#. Nothing can run this
/// file outside Xcode, so it is kept in step by reading it beside the other
/// two, and checks/parity.py compares its tables with theirs.
enum Features {
    /// Parts that are on or off, when their range is 0 to 1. They get a switch.
    static let switchKinds = ["temperature", "led", "spray"]

    /// Parts that move to a position. A toy with one gets the Stroke section,
    /// which drives the first hw_position_with_duration, or the first position
    /// when it has none. Every toy in Buttplug's config that has a position
    /// has a hw_position_with_duration too (Oct 3, 2026).
    static let strokeKinds = ["hw_position_with_duration", "position"]

    /// What each part is called on the screen. A number follows when a toy
    /// has more than one of a kind. The Windows app's titles are in
    /// Features.cs, in sentence case, as Microsoft's rules ask.
    static let titles: KeyValuePairs<String, String> = [
        "vibrate": "Vibration",
        "rotate": "Rotation",
        "oscillate": "Oscillation",
        "constrict": "Air Pump",
        "temperature": "Heat",
        "led": "Light",
        "spray": "Spray",
    ]

    static let linkedTitle = "Linked Motors"
    static let reverseTitle = "Reverse Rotation"
    static let speedTitle = "Speed"
    static let topTitle = "Top"
    static let bottomTitle = "Bottom"

    /// The longest a slider is, in steps. A part with a longer range gets 100
    /// steps, shown as a percentage.
    static let mostSteps = 100

    /// The units a slider's value can have. Each platform writes them its own
    /// way (`text`).
    static let percent = "%"
    static let celsius = "°C"
    static let perMinute = "per minute"

    /// The Speed slider, in strokes per minute. 0 is not stroking. One stroke
    /// is there and back, two moves.
    static let mostSpeed = 120
    static let speedStep = 5

    static func title(of kind: String) -> String? {
        titles.first { $0.key == kind }?.value
    }

    /// The value a part rests at: 0, or for heat set in degrees, its lowest
    /// temperature. A rotation that turns either way rests at 0.
    static func lowest(_ feature: Feature) -> Int {
        max(feature.low, 0)
    }

    static func span(_ feature: Feature) -> Int {
        feature.high - lowest(feature)
    }

    /// How many steps the part's slider has.
    static func steps(_ feature: Feature) -> Int {
        min(span(feature), mostSteps)
    }

    /// `position` out of `narrow`, as a position out of `wide`, rounded to the
    /// nearest whole number with halves going up. Whole numbers only, so the
    /// three languages can't disagree. Anything below 1 gives 0.
    static func scale(_ position: Int, wide: Int, narrow: Int) -> Int {
        guard position > 0, wide > 0, narrow > 0 else { return 0 }
        return (2 * position * wide + narrow) / (2 * narrow)
    }

    /// What the toy is sent for a slider or switch at `position`.
    static func value(_ feature: Feature, position: Int, reversed: Bool = false) -> Int {
        let position = max(0, min(steps(feature), position))
        let whole = span(feature)
        let sent = lowest(feature) + (whole <= mostSteps ? position : scale(position, wide: whole, narrow: mostSteps))
        return reversed ? -sent : sent
    }

    /// What a stroker is sent for a position given as a percentage of its range.
    static func percentValue(_ feature: Feature, percent: Int) -> Int {
        let percent = max(0, min(100, percent))
        return feature.low + scale(percent, wide: feature.high - feature.low, narrow: 100)
    }

    /// The index of the part the Stroke section drives, if the toy has one.
    static func strokeFeature(_ features: [Feature]) -> Int? {
        for kind in strokeKinds {
            if let index = features.firstIndex(where: { $0.kind == kind }) {
                return index
            }
        }
        return nil
    }

    /// The controls a toy with these features gets, in the order the screen
    /// shows them.
    ///
    /// Each part gets one control, in the order the toy lists them. Linked
    /// Motors goes first, for two or more vibration motors. While it's on
    /// (`linked`), the motors share one slider, in the first one's place and
    /// with the range of the motor with the most steps. A rotation that turns
    /// either way has Reverse Rotation under it. A stroker's parts that move
    /// get the Stroke section's three sliders, last. A stroker that also
    /// oscillates, as the Solace Pro and the OSSM do, takes either a position
    /// or a speed for the same motion, so its oscillation gets no control of
    /// its own.
    static func controls(_ features: [Feature], linked: Bool) -> [Control] {
        let stroke = strokeFeature(features)
        func shown(_ feature: Feature) -> Bool {
            title(of: feature.kind) != nil && !(feature.kind == "oscillate" && stroke != nil)
        }
        func level(_ index: Int, _ title: String) -> Control {
            let feature = features[index]
            let (offset, unit) = span(feature) > mostSteps
                ? (0, percent)
                : (lowest(feature), feature.kind == "temperature" ? celsius : "")
            return Control(role: .level, feature: index, title: title, steps: steps(feature), step: 1, offset: offset, unit: unit)
        }

        var counts: [String: Int] = [:]
        for feature in features where shown(feature) {
            counts[feature.kind, default: 0] += 1
        }

        var found: [Control] = []
        let motors = features.indices.filter { features[$0].kind == "vibrate" }
        if motors.count >= 2 {
            found.append(Control(role: .linked, feature: -1, title: linkedTitle))
        }
        var seen: [String: Int] = [:]
        for (index, feature) in features.enumerated() where shown(feature) {
            let name = title(of: feature.kind) ?? feature.kind
            if linked && motors.count >= 2 && feature.kind == "vibrate" {
                // The first of the motors that have the most steps.
                if index == motors.first, let widest = motors.max(by: { steps(features[$0]) < steps(features[$1]) }) {
                    found.append(level(widest, name))
                }
                continue
            }
            seen[feature.kind, default: 0] += 1
            let number = counts[feature.kind, default: 0] > 1 ? " \(seen[feature.kind, default: 0])" : ""
            if feature.isSwitch {
                found.append(Control(role: .toggle, feature: index, title: name + number))
                continue
            }
            found.append(level(index, name + number))
            if feature.turnsEitherWay {
                found.append(Control(role: .reverse, feature: index, title: reverseTitle + number))
            }
        }
        if let stroke {
            found.append(Control(role: .speed, feature: stroke, title: speedTitle, steps: mostSpeed, step: speedStep, offset: 0, unit: perMinute))
            found.append(Control(role: .top, feature: stroke, title: topTitle, steps: 100, step: 1, offset: 0, unit: percent))
            found.append(Control(role: .bottom, feature: stroke, title: bottomTitle, steps: 100, step: 1, offset: 0, unit: percent))
        }
        return found
    }

    /// A slider's value as the screen shows it beside the slider: "12",
    /// "45%", "40° C", "60 per minute". Apple's style guide writes a
    /// temperature as "104° F", under "temperatures".
    static func text(_ control: Control, position: Int) -> String {
        let shown = position + control.offset
        switch control.unit {
        case "": return "\(shown)"
        case percent: return "\(shown)%"
        case celsius: return "\(shown)° C"
        default: return "\(shown) \(control.unit)"
        }
    }

    /// A feature list as one line of text, "vibrate:0:20,battery:0:100", as
    /// the demo's pretend toys are written.
    static func spec(_ features: [Feature]) -> String {
        features.map { "\($0.kind):\($0.low):\($0.high)" }.joined(separator: ",")
    }

    /// The other way: a line from `spec` back into features.
    static func parse(_ text: String) -> [Feature] {
        text.split(separator: ",").map { part in
            let pieces = part.split(separator: ":", omittingEmptySubsequences: false).map(String.init)
            return Feature(kind: pieces[0], low: Int(pieces[1]) ?? 0, high: Int(pieces[2]) ?? 0)
        }
    }

    /// The features as the log says them: "vibrate 0 to 20, battery 0 to 100".
    static func described(_ features: [Feature]) -> String {
        features.map { "\($0.kind) \($0.low) to \($0.high)" }.joined(separator: ", ")
    }
}
