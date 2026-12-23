import UIKit
import XCTest

/// Photographs the app's screen in a simulator, for the Screens workflow
/// (.github/workflows/screens.yml). It is the Barq mock-up's
/// ScreenshotTests.swift, cut down to the app's one screen.
///
/// A simulator has no Bluetooth, so the first launch, without `-demo`, shows
/// what the app says about that. If iOS asks about Bluetooth, the question is
/// photographed and then answered as LAB_BLUETOOTH says: allow, the default,
/// or deny. When Bluetooth isn't allowed, Open Settings is pressed and what it
/// opens is photographed too. The second launch, with `-demo`, has a ready
/// Edge and no Bluetooth. It is photographed as it opens, then with Pulse
/// chosen and scrolled to the bottom, then with the log open over it. Then
/// each of the demo's other pretend toys is launched with `-demo-toy` and
/// photographed as it opens and scrolled to the bottom, for the controls
/// each one gets.
///
/// The workflow runs it once in dark mode and once in light, and says which in
/// LAB_SUFFIX. Everything goes to LAB_OUT: a picture per step, the
/// accessibility tree beside each picture, and a log of what was done
/// (seconds since 1970).
final class ScreenshotTests: XCTestCase {
    private var outDir: String { ProcessInfo.processInfo.environment["LAB_OUT"] ?? NSTemporaryDirectory() }
    private var suffix: String { ProcessInfo.processInfo.environment["LAB_SUFFIX"] ?? "" }
    private var denyBluetooth: Bool { ProcessInfo.processInfo.environment["LAB_BLUETOOTH"] == "deny" }
    private var logName: String { "screens\(suffix).txt" }
    private var lines: [String] = []

    private func now() -> String { String(format: "%.3f", Date().timeIntervalSince1970) }

    private func write(_ text: String, to name: String) {
        try? text.write(toFile: (outDir as NSString).appendingPathComponent(name), atomically: true, encoding: .utf8)
    }

    private func log(_ line: String) {
        lines.append("\(now()) \(line)")
        print("[lab] \(line)")
        write(lines.joined(separator: "\n") + "\n", to: logName)
    }

    /// A picture of the screen and the app's accessibility tree, under one name.
    @MainActor
    private func capture(_ app: XCUIApplication, _ name: String) {
        let data = XCUIScreen.main.screenshot().pngRepresentation
        try? data.write(to: URL(fileURLWithPath: outDir).appendingPathComponent(name + suffix + ".png"))
        write(app.debugDescription, to: name + suffix + "__tree.txt")
        log("shot \(name)")
    }

    /// One slow drag up the screen's leading edge, so the page rests where the
    /// finger lifts. The edge, because a drag that starts on a slider moves
    /// the slider.
    @MainActor
    private func scrollUp(_ app: XCUIApplication) {
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.03, dy: 0.7))
            .press(forDuration: 0.05, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.03, dy: 0.25)),
                   withVelocity: .slow, thenHoldForDuration: 0.3)
        Thread.sleep(forTimeInterval: 1.5)
    }

    /// Launches Tuner with these arguments and waits for it to settle.
    @MainActor
    private func launch(_ arguments: [String]) -> XCUIApplication {
        let app = XCUIApplication()
        app.launchArguments = arguments
        app.launch()
        _ = app.wait(for: .runningForeground, timeout: 20)
        Thread.sleep(forTimeInterval: 2.5)
        return app
    }

    /// Taps the element if it turns up within 5 seconds, and lets what follows
    /// settle. False when it never turns up.
    @MainActor
    @discardableResult
    private func tap(_ element: XCUIElement, _ name: String) -> Bool {
        guard element.waitForExistence(timeout: 5) else {
            log("no \(name) to tap")
            return false
        }
        element.tap()
        Thread.sleep(forTimeInterval: 2)
        log("tapped \(name)")
        return true
    }

    /// Answers a question from iOS, such as the one about Bluetooth, as
    /// LAB_BLUETOOTH says. False when no question is up.
    @MainActor
    private func answerSystemQuestion() -> Bool {
        let springboard = XCUIApplication(bundleIdentifier: "com.apple.springboard")
        let labels = denyBluetooth ? ["Don’t Allow", "Don't Allow"] : ["Allow", "OK"]
        for label in labels {
            let button = springboard.buttons[label].firstMatch
            if button.exists {
                log("system question: '\(label)'")
                button.tap()
                Thread.sleep(forTimeInterval: 2)
                return true
            }
        }
        return false
    }

    @MainActor
    func testScreens() {
        photographWithoutDemo()
        photographSearching()
        photographDenied()
        photographShortLog()
        photographUnlinked()
        photographDemo()
        photographPretendToys()
        log("done")
    }

    @MainActor
    private func photographWithoutDemo() {
        let app = launch([])
        capture(app, "launch")
        // A second question can follow the first, such as one about turning
        // Bluetooth on.
        var answered = 0
        while answered < 2, answerSystemQuestion() {
            answered += 1
            capture(app, "launch-answered\(answered)")
        }
        if denyBluetooth, tap(app.buttons["Open Settings"].firstMatch, "Open Settings") {
            let settings = XCUIApplication(bundleIdentifier: "com.apple.Preferences")
            _ = settings.wait(for: .runningForeground, timeout: 10)
            Thread.sleep(forTimeInterval: 2.5)
            capture(settings, "open-settings")
            settings.terminate()
            app.activate()
        }
        // With no toy and no demo, the log is empty.
        if tap(app.buttons["Log"].firstMatch, "Log") {
            capture(app, "log-empty")
        }
        app.terminate()
    }

    /// Lab only: the demo with no toy, which keeps looking for one.
    @MainActor
    private func photographSearching() {
        let app = launch(["-demo", "-demo-toy", "none"])
        Thread.sleep(forTimeInterval: 1)
        capture(app, "demo-searching")
        app.terminate()
    }

    /// Lab only: the demo as if Bluetooth weren't allowed, with the reason
    /// the status gives.
    @MainActor
    private func photographDenied() {
        let app = launch(["-demo", "-demo-toy", "denied"])
        capture(app, "demo-denied")
        app.terminate()
    }

    /// Lab only: the log's page right after the demo's Edge connects, when
    /// the log is shorter than the page. On the SE, Stop covers half of the
    /// Log row as the app opens, and a tap at the row's middle pressed Stop
    /// (run 51348688988), so the page is scrolled first, as in
    /// `photographDemo`.
    @MainActor
    private func photographShortLog() {
        let app = launch(["-demo"])
        scrollUp(app)
        if tap(app.buttons["Log"].firstMatch, "Log") {
            capture(app, "demo-log-short")
        }
        app.terminate()
    }

    /// Lab only: the demo with Linked Motors off, which gives each motor a
    /// slider of its own. The list is then longer than a Face ID iPhone's
    /// screen too, and its foot is under Stop as the app opens. The switch
    /// isn't saved, so the next launch has it on again.
    @MainActor
    private func photographUnlinked() {
        let app = launch(["-demo"])
        if tap(app.switches["Linked Motors"].switches.firstMatch, "Linked Motors") {
            capture(app, "demo-unlinked")
        }
        app.terminate()
    }

    @MainActor
    private func photographDemo() {
        let app = launch(["-demo"])
        capture(app, "demo")
        // A pattern other than Steady shows the Cycle slider and the note under it.
        tap(app.buttons["Pulse"].firstMatch, "Pulse")
        scrollUp(app)
        scrollUp(app)
        capture(app, "demo-scrolled")
        if tap(app.buttons["Log"].firstMatch, "Log") {
            capture(app, "demo-log")
        }
        app.terminate()
    }

    /// The names are Toy.swift's, in `pretendToys` and the Hush.
    @MainActor
    private func photographPretendToys() {
        for toy in ["hush", "nora", "max", "keon", "vibsiren"] {
            let app = launch(["-demo", "-demo-toy", toy])
            capture(app, "demo-\(toy)")
            scrollUp(app)
            scrollUp(app)
            capture(app, "demo-\(toy)-scrolled")
            app.terminate()
        }
    }
}
