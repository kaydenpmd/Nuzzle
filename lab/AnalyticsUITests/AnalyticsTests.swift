import XCTest

/// LAB (app-analytics-lab, Dec 29, 2026): never merged. Nuzzle's App Analytics page as it comes up after an install, beside Ammy's, what iOS asks after it, the switch Share App Analytics on Nuzzle's page in Settings, and Copy on Nuzzle's version. It's Ammy's lab of Dec 26, 2026, with Copy added.
final class AnalyticsTests: XCTestCase {
    private let environment = ProcessInfo.processInfo.environment
    private var out: URL { environment["LAB_OUT"].map { URL(filePath: $0) } ?? .temporaryDirectory }
    private var suffix: String { environment["LAB_SUFFIX"] ?? "" }
    private var appName: String { environment["LAB_APP"] ?? "Nuzzle" }
    private var app: XCUIApplication { XCUIApplication(bundleIdentifier: "com.local." + appName.lowercased()) }
    private let springboard = XCUIApplication(bundleIdentifier: "com.apple.springboard")

    override func setUp() { continueAfterFailure = true }

    private func log(_ line: String) {
        print("[analytics] \(line)")
        let text = Date.now.formatted(Date.ISO8601FormatStyle(includingFractionalSeconds: true)) + " \(appName)\(suffix): " + line + "\n"
        let url = out.appending(path: "log.txt")
        if let handle = try? FileHandle(forWritingTo: url) {
            _ = try? handle.seekToEnd()
            try? handle.write(contentsOf: Data(text.utf8))
            try? handle.close()
        } else {
            try? text.write(to: url, atomically: true, encoding: .utf8)
        }
    }

    @MainActor
    private func capture(_ tree: XCUIApplication?, _ what: String) {
        let file = "\(appName.lowercased())-\(what)\(suffix)"
        try? XCUIScreen.main.screenshot().pngRepresentation.write(to: out.appending(path: file + ".png"))
        if let tree { try? tree.debugDescription.write(to: out.appending(path: file + "__tree.txt"), atomically: true, encoding: .utf8) }
        log("picture \(file)")
    }

    /// Whatever iOS is asking, such as Bluetooth, or nil.
    @MainActor
    private func systemQuestion(wait: TimeInterval) -> XCUIElement? {
        let alert = springboard.alerts.firstMatch
        return alert.waitForExistence(timeout: wait) ? alert : nil
    }

    @MainActor
    private func allow(_ question: XCUIElement) {
        for label in ["Allow", "OK", "Allow Full Access"] where question.buttons[label].firstMatch.exists {
            question.buttons[label].firstMatch.tap()
            log("answered iOS with \(label)")
            return
        }
    }

    /// Waits for the page, photographs it once its icon is drawn, and logs where its parts are.
    @MainActor
    @discardableResult
    private func photographPage(_ app: XCUIApplication, _ what: String) -> Bool {
        let title = app.staticTexts["App Analytics"].firstMatch
        guard title.waitForExistence(timeout: 20) else {
            capture(app, what + "-missing")
            XCTFail("no App Analytics page")
            return false
        }
        Thread.sleep(forTimeInterval: 3)
        capture(app, what)
        log("window \(app.windows.firstMatch.frame), title \(title.frame)")
        let text = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Help Kayden'")).firstMatch
        log("text \(text.exists ? "\(text.frame) '\(text.label)'" : "missing")")
        for label in ["Share with Kayden", "Don’t Share"] {
            let button = app.buttons[label].firstMatch
            log("\(label) \(button.exists ? "\(button.frame) hittable \(button.isHittable)" : "missing")")
        }
        log("iOS's own question over the page: \(springboard.alerts.firstMatch.exists ? springboard.alerts.firstMatch.label : "none")")
        return true
    }

    /// The app's page in the Settings app, under Apps. Gives its switch.
    @MainActor
    private func openSettings(_ settings: XCUIApplication) -> XCUIElement? {
        settings.terminate()
        settings.launch()
        let labeled = { (label: String) in settings.descendants(matching: .any).matching(NSPredicate(format: "label == %@", label)).firstMatch }
        let apps = labeled("Apps")
        var swipes = 0
        while !(apps.exists && apps.isHittable) && swipes < 8 {
            settings.swipeUp()
            swipes += 1
        }
        guard apps.exists, apps.isHittable else { capture(settings, "no-apps"); XCTFail("no Apps row"); return nil }
        apps.tap()
        let row = labeled(appName)
        // The list can stay empty for a quarter of a minute on a busy Mac, and makes its rows as it scrolls. Nuzzle's is far down.
        log("the list of apps came: \(labeled("Calendar").waitForExistence(timeout: 90))")
        for _ in 0..<8 where !(row.exists && row.isHittable && row.frame.maxY < settings.frame.maxY - 90) { settings.swipeUp(velocity: 700) }
        guard row.exists else { capture(settings, "no-row"); XCTFail("no \(appName) row"); return nil }
        row.tap()
        let toggle = settings.switches["Share App Analytics"].firstMatch
        guard toggle.waitForExistence(timeout: 8) else { capture(settings, "no-switch"); XCTFail("no Share App Analytics"); return nil }
        Thread.sleep(forTimeInterval: 1.2)
        return toggle
    }

    @MainActor
    private func flip(_ toggle: XCUIElement) {
        let before = toggle.value as? String
        toggle.coordinate(withNormalizedOffset: CGVector(dx: 0.92, dy: 0.5)).tap()
        Thread.sleep(forTimeInterval: 1.5)
        log("switch \(before ?? "?") -> \(toggle.value as? String ?? "?")")
    }

    /// The page, Share with Kayden, what iOS asks then, the switch on, the switch turned off, and the app again.
    @MainActor
    func testShare() {
        let app = app
        app.launchArguments = ["-lab-lines"]
        app.launch()
        guard photographPage(app, "page") else { return }
        app.buttons["Share with Kayden"].firstMatch.tap()
        log("pressed Share with Kayden")
        if let question = systemQuestion(wait: 4) {
            log("iOS asks after the page: \(question.label)")
            capture(nil, "after-question")
            allow(question)
        } else {
            log("iOS asks nothing after the page")
        }
        Thread.sleep(forTimeInterval: 1.5)
        capture(app, "after-share")
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 2)
        let settings = XCUIApplication(bundleIdentifier: "com.apple.Preferences")
        guard let toggle = openSettings(settings) else { return }
        log("switch after Share with Kayden: \(toggle.value ?? "?") \(toggle.frame)")
        capture(settings, "settings-on")
        flip(toggle)
        capture(settings, "settings-off")
        app.activate()
        Thread.sleep(forTimeInterval: 3)
        log("page again after the switch: \(app.staticTexts["App Analytics"].exists)")
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 1.5)
        guard let again = openSettings(settings) else { return }
        flip(again)
        app.activate()
        Thread.sleep(forTimeInterval: 3)
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 1.5)
    }

    /// Don't Share, and a second start, which doesn't ask.
    @MainActor
    func testDontShare() {
        let app = app
        app.launch()
        guard photographPage(app, "page-2") else { return }
        app.buttons["Don’t Share"].firstMatch.tap()
        if let question = systemQuestion(wait: 3) { allow(question) }
        Thread.sleep(forTimeInterval: 1)
        app.terminate()
        app.launch()
        Thread.sleep(forTimeInterval: 3)
        log("page at the second start: \(app.staticTexts["App Analytics"].exists)")
        capture(app, "second-start")
    }

    /// The page alone, for another look or text size, and the text scrolled to its end.
    @MainActor
    func testPage() {
        let app = app
        app.launch()
        guard photographPage(app, "page") else { return }
        if environment["LAB_SCROLL"] == "1" {
            // From the text, because a drag that starts on the buttons doesn't scroll the page.
            for _ in 0..<3 { app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5)).press(forDuration: 0.05, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.1))) }
            Thread.sleep(forTimeInterval: 1)
            capture(app, "page-scrolled")
        }
    }

    /// The pretend Edge's screen as it opens, then its end, where the version is, and Copy on the version.
    @MainActor
    func testVersion() {
        let app = app
        app.launchArguments = ["-demo", "-ShareLog", "NO"]
        app.launch()
        Thread.sleep(forTimeInterval: 3)
        capture(app, "demo")
        let version = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH 'Version'")).firstMatch
        log("the version as the screen opens: \(version.exists ? "\(version.frame) hittable \(version.isHittable)" : "not in the list yet")")
        // Along the leading edge, because a drag that starts on a slider moves it.
        for _ in 0..<4 {
            app.coordinate(withNormalizedOffset: CGVector(dx: 0.03, dy: 0.7))
                .press(forDuration: 0.05, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.03, dy: 0.2)), withVelocity: .slow, thenHoldForDuration: 0.3)
            Thread.sleep(forTimeInterval: 0.8)
        }
        capture(app, "demo-end")
        guard version.exists else { XCTFail("no version"); return }
        log("the version at the end: '\(version.label)' value '\(version.value ?? "none")' \(version.frame) hittable \(version.isHittable)")
        version.press(forDuration: 1.2)
        Thread.sleep(forTimeInterval: 1.2)
        capture(app, "version-menu")
        let copy = app.buttons["Copy"].firstMatch
        guard copy.waitForExistence(timeout: 5) else { XCTFail("no Copy"); return }
        log("Copy \(copy.frame)")
        copy.tap()
        Thread.sleep(forTimeInterval: 1.5)
        capture(app, "version-copied")
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 1.5)
    }
}
