import SwiftUI
import UIKit

/// Lab only, on the branch slider-lab, never merged. Started with -labAdjust,
/// Nuzzle moves Vibration 1 as VoiceOver's swipes do, through its
/// accessibility element's increment and decrement, and logs the value
/// VoiceOver reads after each. A step is 1 of the Edge's 20, and the slider's
/// own increment would move it by a tenth of its range, 2. The thumb's binding
/// logs each time it's set, which only a drag or the slider's own increment
/// does. Then it does the same to Lab control, a stepped slider as the
/// release had it, to tell whether these increments reach any slider.
@MainActor
enum AdjustLab {
    static func run() {
        guard ProcessInfo.processInfo.arguments.contains("-labAdjust") else { return }
        Task {
            try? await Task.sleep(for: .seconds(4))
            let bundles = Bundle.allBundles.map { ($0.bundlePath as NSString).lastPathComponent }.filter { $0.hasSuffix(".axbundle") }
            let frameworks = Bundle.allFrameworks.map { ($0.bundlePath as NSString).lastPathComponent }.filter { $0.contains("Accessibility") }
            LogFile.write("[lab] accessibility bundles: \(bundles.isEmpty ? "none" : bundles.joined(separator: ", ")); frameworks: \(frameworks.joined(separator: ", ")); VoiceOver running \(UIAccessibility.isVoiceOverRunning)")
            for label in ["Vibration 1", "Lab control"] {
                for action in ["increment", "increment", "increment", "decrement"] {
                    guard let element = element(label) else {
                        LogFile.write("[lab] no adjustable element named \(label)")
                        break
                    }
                    LogFile.write("[lab] \(action) on \(label), a \(type(of: element)), value \(element.accessibilityValue ?? "none")")
                    if action == "increment" {
                        element.accessibilityIncrement()
                    } else {
                        element.accessibilityDecrement()
                    }
                    try? await Task.sleep(for: .seconds(1))
                    LogFile.write("[lab] after \(action): \(label) \(Self.element(label)?.accessibilityValue ?? "none"), Vibration 2 \(Self.element("Vibration 2")?.accessibilityValue ?? "none")")
                }
            }
            LogFile.write("[lab] done")
        }
    }

    private static func element(_ label: String) -> NSObject? {
        let windows = UIApplication.shared.connectedScenes.compactMap { ($0 as? UIWindowScene)?.keyWindow }
        for window in windows {
            if let found = find(label, in: window, depth: 0) {
                return found
            }
        }
        return nil
    }

    private static func find(_ label: String, in object: NSObject, depth: Int) -> NSObject? {
        guard depth < 80 else { return nil }
        if object.accessibilityLabel == label, object.accessibilityTraits.contains(.adjustable) {
            return object
        }
        var children = (object.accessibilityElements ?? []).compactMap { $0 as? NSObject }
        if children.isEmpty {
            let count = object.accessibilityElementCount()
            if count != NSNotFound, count > 0 {
                children = (0..<count).compactMap { object.accessibilityElement(at: $0) as? NSObject }
            }
        }
        if let view = object as? UIView {
            children += view.subviews
        }
        for child in children {
            if let found = find(label, in: child, depth: depth + 1) {
                return found
            }
        }
        return nil
    }
}
