import Foundation

/// Everything this app knows about how Lovense toys talk, in one file.
///
/// Lovense toys speak plain text over Bluetooth LE: you write a short command
/// ending in a semicolon to one characteristic ("TX") and the toy answers on
/// another ("RX"). Nothing here is official. It comes from the Buttplug
/// project's protocol notes (buttplug.io/stpihkal/protocols/lovense) and its
/// device config, both checked on Nov 28, 2026. CLAUDE.md lists what was read.
enum Lovense {

    // MARK: Finding a toy

    /// Advertised names start with one of these, e.g. "LVS-Edge36".
    static let namePrefixes = ["LVS-", "LOVE-"]

    /// Service UUIDs, written the way `CBUUID.uuidString` prints them.
    /// First and second generation toys use fixed services. Third generation
    /// toys (the Edge 2 among them) use one of about forty UUIDs that differ
    /// only in their first group, so they are matched by what they share.
    static let firstGenerationService = "FFF0"
    /// The same service spelled out in full, in case it is ever reported that way.
    static let firstGenerationServiceLong = "0000FFF0-0000-1000-8000-00805F9B34FB"
    static let secondGenerationService = "6E400001-B5A3-F393-E0A9-E50E24DCCA9E"
    static let thirdGenerationSuffix = "-4BD4-BBD5-A6920E4C5653"

    static func isLovenseName(_ name: String?) -> Bool {
        guard let name else { return false }
        return namePrefixes.contains { name.hasPrefix($0) }
    }

    static func isLovenseService(_ uuidString: String) -> Bool {
        let uuid = uuidString.uppercased()
        return uuid == firstGenerationService
            || uuid == firstGenerationServiceLong
            || uuid == secondGenerationService
            || uuid.hasSuffix(thirdGenerationSuffix)
    }

    // MARK: Models

    /// Every vibrating toy takes levels 0...20.
    static let maxLevel = 20

    /// The toy answers `DeviceType;` with a short model code. These are the
    /// ones with two vibration motors that are driven separately, with
    /// `Vibrate1` and `Vibrate2`. Everything else is treated as one motor.
    private static let twoMotorModels: Set<String> = [
        "P",   // Edge, Edge 2
        "J",   // Dolce
        "EB",  // Hyphy
        "N",   // Gemini
    ]

    /// In the order the C# and the Python list them, which is the order a name
    /// is looked up in. A Dictionary's order would change from run to run.
    private static let modelNames: KeyValuePairs<String, String> = [
        "A": "Nora", "C": "Nora", "B": "Max", "L": "Ambi", "S": "Lush",
        "Z": "Hush", "W": "Domi", "P": "Edge", "O": "Osci", "X": "Ferri",
        "R": "Diamo", "J": "Dolce", "EB": "Hyphy", "N": "Gemini",
    ]

    static func motorCount(model: String) -> Int {
        twoMotorModels.contains(model) ? 2 : 1
    }

    /// What a toy of this model can do, in Features.swift's terms: one
    /// vibration motor or two, each 0...20, and a battery.
    static func features(model: String) -> [Feature] {
        Array(repeating: Feature(kind: "vibrate", low: 0, high: maxLevel), count: motorCount(model: model))
            + [Feature(kind: "battery", low: 0, high: 100)]
    }

    /// "Edge" for "P". Nil when the code isn't one this file knows.
    static func friendlyName(model: String) -> String? {
        modelNames.first { $0.key == model }?.value
    }

    /// A fallback for when the toy never answers `DeviceType;`: newer toys
    /// put the product name in the Bluetooth name ("LVS-Edge36"), older ones
    /// put the model code there ("LVS-P36").
    static func model(fromBluetoothName name: String) -> String? {
        guard let prefix = namePrefixes.first(where: { name.hasPrefix($0) }) else { return nil }
        let letters = String(name.dropFirst(prefix.count).prefix(while: { $0.isLetter }))
        guard !letters.isEmpty else { return nil }
        if let known = modelNames.first(where: { $0.value.caseInsensitiveCompare(letters) == .orderedSame }) {
            // "Nora" maps from both A and C; either drives it the same way here.
            return known.key
        }
        return letters.count <= 2 ? letters.uppercased() : nil
    }

    // MARK: Commands

    static let deviceType = "DeviceType;"
    static let battery = "Battery;"
    static let powerOff = "PowerOff;"

    /// Sets every motor at once. The only vibrate command one-motor toys need.
    static func vibrateAll(_ level: Int) -> String {
        "Vibrate:\(clamp(level));"
    }

    /// Sets one motor on a two-motor toy. `motor` counts from 1, as the toy does.
    static func vibrate(motor: Int, _ level: Int) -> String {
        "Vibrate\(motor):\(clamp(level));"
    }

    static func clamp(_ level: Int) -> Int {
        max(0, min(maxLevel, level))
    }

    // MARK: Replies

    enum Reply: Equatable {
        case ok
        case error
        /// e.g. "P:36:0082059AD3BD" is an Edge on firmware 36.
        case deviceType(model: String, firmware: String)
        /// 0...100
        case battery(Int)
        /// The toy is turning off, from its button or from `PowerOff;`.
        case powerOff
        case other(String)
    }

    /// `text` is one reply with its closing semicolon already removed.
    /// Replies don't say which command they answer, so they are told apart by
    /// shape: that is how every Lovense client does it.
    static func parse(_ text: String) -> Reply {
        let text = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if text == "OK" { return .ok }
        if text == "ERR" { return .error }
        // The Edge 2 said this as it turned off, from its button and
        // from PowerOff; alike (Nov 29, 2026).
        if text == "POWEROFF" { return .powerOff }

        // A model code is one or two letters, as all 36 are that Buttplug's
        // Lovense service UUIDs carry in their first two bytes ("P0" is P). So
        // "Vibrate:3", a one-motor toy's echo of its command, isn't one: the
        // Edge 2 echoes its own (Nov 29, 2026).
        let parts = text.split(separator: ":", omittingEmptySubsequences: false).map(String.init)
        if parts.count >= 2, (1...2).contains(parts[0].count), parts[0].allSatisfy({ $0.isLetter }) {
            return .deviceType(model: parts[0], firmware: parts[1])
        }

        // A toy that is busy vibrating prefixes its battery reading with "s".
        let digits = text.hasPrefix("s") ? String(text.dropFirst()) : text
        if !digits.isEmpty, digits.allSatisfy({ $0.isNumber }), let level = Int(digits), (0...100).contains(level) {
            return .battery(level)
        }
        return .other(text)
    }
}
