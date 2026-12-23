import XCTest

/// LAB (log-sharing-ios-lab, Dec 23, 2026): never merged. Photographs Nuzzle's Log Sharing question as it comes up after an install, over the whole screen, and the switch Share Log with Developer above Version at the foot of Nuzzle's screen, in dark mode, for the owner. It is Ammy's lab test of the same name, with Nuzzle's demo in place of Ammy's session. testShare presses Share with Developer and leaves Nuzzle for the Home Screen, which makes it try to send its log to an address that answers nothing, so the log stays on the simulator for log-sharing-lab.yml to copy. testDontShare presses Don't Share, then turns the switch on, and leaves Nuzzle.
final class LogSharingTests: XCTestCase {
    private let environment = ProcessInfo.processInfo.environment
    private var outDir: URL { environment["LISTING_OUT"].map { URL(filePath: $0) } ?? .temporaryDirectory }

    private static let nuzzle = "com.local.nuzzle"

    override func setUp() {
        continueAfterFailure = true
    }

    /// Adds a line to log.txt, which every test of the run adds to.
    private func log(_ line: String) {
        print("[log-sharing] \(line)")
        let text = Date.now.formatted(Date.ISO8601FormatStyle(includingFractionalSeconds: true)) + " " + line + "\n"
        let url = outDir.appending(path: "log.txt")
        if let handle = try? FileHandle(forWritingTo: url) {
            _ = try? handle.seekToEnd()
            try? handle.write(contentsOf: Data(text.utf8))
            try? handle.close()
        } else {
            try? text.write(to: url, atomically: true, encoding: .utf8)
        }
    }

    /// A picture of the screen and the app's accessibility tree, under one name.
    @MainActor
    private func capture(_ app: XCUIApplication, _ name: String) {
        let data = XCUIScreen.main.screenshot().pngRepresentation
        try? data.write(to: outDir.appending(path: name + ".png"))
        try? app.debugDescription.write(to: outDir.appending(path: name + "__tree.txt"), atomically: true, encoding: .utf8)
        log("picture \(name)")
    }

    /// Nuzzle with the demo's pretend Edge, which needs no Bluetooth, and an address for its log that answers nothing.
    @MainActor
    private func launchNuzzle() -> XCUIApplication {
        let app = XCUIApplication(bundleIdentifier: Self.nuzzle)
        app.launchArguments = ["-demo", "-labLogReceiver", "https://127.0.0.1:9"]
        app.launch()
        _ = app.wait(for: .runningForeground, timeout: 20)
        log("launched with \(app.launchArguments)")
        return app
    }

    /// Waits for the question, and logs where its parts are.
    @MainActor
    private func showsQuestion(_ app: XCUIApplication) -> Bool {
        let title = app.navigationBars["Log Sharing"].firstMatch
        guard title.waitForExistence(timeout: 20) else {
            capture(app, "no-page")
            XCTFail("no Log Sharing page in 20 s")
            return false
        }
        // The page's rise and the large title settle.
        Thread.sleep(forTimeInterval: 1.5)
        log("window \(app.windows.firstMatch.frame)")
        log("title \(title.frame)")
        for label in ["Share with Developer", "Don’t Share"] {
            let button = app.buttons[label].firstMatch
            log("\(label): " + (button.exists ? "\(button.frame) hittable \(button.isHittable)" : "missing"))
        }
        let text = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Help improve'")).firstMatch
        log("text: " + (text.exists ? "\(text.frame)" : "missing"))
        return true
    }

    @MainActor
    private func press(_ app: XCUIApplication, _ label: String) {
        let button = app.buttons[label].firstMatch
        guard button.waitForExistence(timeout: 5) else {
            XCTFail("no \(label) button")
            return
        }
        button.tap()
        log("pressed \(label)")
    }

    /// Scrolls Nuzzle's screen until the switch is above Stop, and returns it.
    @MainActor
    private func showSwitch(_ app: XCUIApplication) -> XCUIElement? {
        let toggle = app.switches["Share Log with Developer"].firstMatch
        // A list makes a row only when it comes on screen. On the SE the last
        // section starts below the bar, so swipe until the switch is made.
        var swipes = 0
        while !toggle.waitForExistence(timeout: swipes == 0 ? 10 : 2) && swipes < 6 {
            app.swipeUp()
            swipes += 1
        }
        guard toggle.exists else {
            capture(app, "no-switch")
            XCTFail("Nuzzle's screen has no Share Log with Developer after \(swipes) swipes")
            return nil
        }
        let stop = app.buttons["Stop"].firstMatch
        let barTop = { stop.exists ? stop.frame.minY : app.windows.firstMatch.frame.maxY }
        while toggle.frame.maxY > barTop() - 8 && swipes < 10 {
            app.swipeUp()
            swipes += 1
        }
        Thread.sleep(forTimeInterval: 1.5)
        let version = app.staticTexts["Version"].firstMatch
        log("after \(swipes) swipes, Share Log with Developer is \(toggle.value ?? "unknown") at \(toggle.frame), Version at \(version.exists ? "\(version.frame)" : "missing"), the bar's top at \(barTop())")
        return toggle
    }

    /// The question, Share with Developer, the switch, and a try at sending the log as Nuzzle leaves the screen.
    @MainActor
    func testShare() {
        let app = launchNuzzle()
        guard showsQuestion(app) else { return }
        capture(app, "page")
        press(app, "Share with Developer")
        Thread.sleep(forTimeInterval: 3)
        capture(app, "after-share")
        if showSwitch(app) != nil {
            capture(app, "switch-on")
        }
        // Leaving the screen tries to send the log, in the few seconds iOS gives.
        XCUIDevice.shared.press(.home)
        log("pressed Home")
        Thread.sleep(forTimeInterval: 8)
    }

    /// The question and Don't Share, the switch it leaves off, the switch turned on, and the try as Nuzzle leaves the screen.
    @MainActor
    func testDontShare() {
        let app = launchNuzzle()
        guard showsQuestion(app) else { return }
        press(app, "Don’t Share")
        Thread.sleep(forTimeInterval: 3)
        capture(app, "after-dont-share")
        guard let toggle = showSwitch(app) else { return }
        capture(app, "switch-off")
        // The row's middle is its label, which doesn't turn a switch, so the tap goes to the switch itself.
        let control = toggle.switches.firstMatch
        if control.exists {
            control.tap()
        } else {
            toggle.coordinate(withNormalizedOffset: CGVector(dx: 0.93, dy: 0.5)).tap()
        }
        Thread.sleep(forTimeInterval: 1.5)
        log("after the tap, Share Log with Developer is \(toggle.value ?? "unknown")")
        capture(app, "switch-turned-on")
        XCUIDevice.shared.press(.home)
        log("pressed Home")
        Thread.sleep(forTimeInterval: 8)
    }
}
