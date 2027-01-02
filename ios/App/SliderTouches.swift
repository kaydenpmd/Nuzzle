import Observation
import UIKit
import UIKit.UIGestureRecognizerSubclass

/// The finger on a slider, as UIKit tells the window of it.
///
/// SwiftUI's `onEditingChanged` can't be relied on for this. As a finger
/// lifts, iOS 26 can say that it took the slider again, send more values and
/// never say that it let go. iOS 27 can leave out that a finger let go, and
/// then that the next one took the slider (HISTORY.md, Dec 30, 2026).
@MainActor @Observable
final class SliderTouches {
    static let shared = SliderTouches()

    /// Whether a finger is on a slider.
    private(set) var areDown = false

    /// The last finger that landed on a slider.
    private struct Finger {
        /// Which way the screen was turned then.
        let turn: UIInterfaceOrientation?
        var hasLetGo = false
    }
    @ObservationIgnored private var finger: Finger?

    /// Whether the last finger that landed on a slider may still move it.
    ///
    /// A turn of the screen takes the slider from under the finger. iOS then
    /// sends the finger's new place on it, at the turn, as the finger moves
    /// and as it lifts, and the toy would get it.
    func mayMove() -> Bool {
        if let finger, finger.turn != screenTurn { letGo(because: "the screen turned") }
        return finger?.hasLetGo != true
    }

    /// Keeps the finger that's on a slider from moving it until it lands on
    /// it again.
    func letGo(because reason: String) {
        guard finger?.hasLetGo == false else { return }
        finger?.hasLetGo = true
        if areDown { LogFile.write("[screen] The finger on a slider no longer moves it, because \(reason)") }
    }

    /// Which way the screen is turned. It comes from the window, because
    /// SwiftUI's size classes are the same on both sides.
    private var screenTurn: UIInterfaceOrientation? {
        windowScenes.first?.effectiveGeometry.interfaceOrientation
    }

    private var windowScenes: [UIWindowScene] {
        UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }
    }

    /// Watches the app's window from now on. A slider calls this as it
    /// appears, so the window is there.
    func watch() {
        for window in windowScenes.flatMap(\.windows)
        where !(window.gestureRecognizers ?? []).contains(where: { $0 is Watcher }) {
            window.addGestureRecognizer(Watcher())
        }
    }

    /// Gets each touch before the view it's on does, and leaves the touch to
    /// that view. It never recognizes anything, so no other gesture waits for
    /// it.
    private final class Watcher: UIGestureRecognizer {
        init() {
            super.init(target: nil, action: nil)
            cancelsTouchesInView = false
            delaysTouchesEnded = false
        }

        override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent) {
            guard touches.contains(where: isOnSlider) else { return }
            SliderTouches.shared.finger = Finger(turn: SliderTouches.shared.screenTurn)
            SliderTouches.shared.areDown = true
        }

        override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent) {
            lookAgain(event)
        }

        override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent) {
            lookAgain(event)
        }

        /// The list's scrolling would end it otherwise, and it would miss the
        /// next finger that lands.
        override func canBePrevented(by preventingGestureRecognizer: UIGestureRecognizer) -> Bool {
            false
        }

        private func lookAgain(_ event: UIEvent) {
            guard SliderTouches.shared.areDown else { return }
            SliderTouches.shared.areDown = (event.allTouches ?? []).contains {
                isOnSlider($0) && $0.phase != .ended && $0.phase != .cancelled
            }
        }

        private func isOnSlider(_ touch: UITouch) -> Bool {
            guard let view = touch.view else { return false }
            return sequence(first: view, next: \.superview).contains { $0 is UISlider }
        }
    }
}
