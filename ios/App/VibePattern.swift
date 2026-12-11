import Foundation

/// A shape laid over the slider levels as time passes.
///
/// The sliders say how strong; the pattern says what fraction of that to send
/// right now. Patterns are driven from the phone ten times a second (see
/// `Toy.pump`), so they only move while the app is on screen. A steady level
/// needs no driving and carries on when the phone locks.
enum VibePattern: String, CaseIterable, Identifiable {
    case steady
    case pulse
    case wave
    case climb

    var id: String { rawValue }

    var title: String {
        switch self {
        case .steady: return "Steady"
        case .pulse: return "Pulse"
        case .wave: return "Wave"
        case .climb: return "Climb"
        }
    }

    /// The fraction of the slider level to send, 0...1, `time` seconds into a
    /// pattern whose cycle lasts `period` seconds.
    func strength(at time: TimeInterval, period: TimeInterval) -> Double {
        guard self != .steady, period > 0, time >= 0 else { return 1 }
        let phase = (time / period).truncatingRemainder(dividingBy: 1)  // 0..<1
        switch self {
        case .steady:
            return 1
        case .pulse:
            // On for the first half of the cycle, off for the second.
            return phase < 0.5 ? 1 : 0
        case .wave:
            // Swells from nothing to full and back, smoothly.
            return 0.5 - 0.5 * cos(2 * Double.pi * phase)
        case .climb:
            // Builds from nothing to full, then drops and starts over.
            return phase
        }
    }

    /// The whole-number level to send for a slider at `base`, out of any
    /// motor's range, under a pattern at `strength`, which is 0...1. Halves
    /// round away from zero, as in the C# and the model.
    static func level(base: Int, strength: Double) -> Int {
        Int((Double(base) * strength).rounded())
    }
}
