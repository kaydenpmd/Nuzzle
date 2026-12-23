import XCTest

/// Lab only, on the branch slider-lab, never merged: drags Vibration 1 slowly between steps and lets go, while listing-pictures.yml records the screen. Linked Motors is on as the demo opens, so Vibration 2 should move with it. XCUIElement has no increment or decrement on iOS, so the test can't move a slider as VoiceOver does. It logs the value and position VoiceOver reads instead, which come from the stepped slider in `accessibilityRepresentation`.
final class SliderTests: XCTestCase {
    private let environment = ProcessInfo.processInfo.environment
    private var outDir: URL { environment["LISTING_OUT"].map { URL(filePath: $0) } ?? .temporaryDirectory }

    /// Adds a line to slider.txt, with the time, which the recording's frames are matched against.
    private func log(_ line: String) {
        print("[slider] \(line)")
        let text = Date.now.formatted(Date.ISO8601FormatStyle(includingFractionalSeconds: true)) + " " + line + "\n"
        let url = outDir.appending(path: "slider.txt")
        if let handle = try? FileHandle(forWritingTo: url) {
            _ = try? handle.seekToEnd()
            try? handle.write(contentsOf: Data(text.utf8))
            try? handle.close()
        } else {
            try? text.write(to: url, atomically: true, encoding: .utf8)
        }
    }

    /// The value VoiceOver reads, and the position of the slider it reads it from.
    private func value(_ element: XCUIElement) -> String {
        "\(element.value as? String ?? "no value") at \(element.normalizedSliderPosition)"
    }

    @MainActor
    func testDragAndLetGo() {
        let app = XCUIApplication(bundleIdentifier: "com.local.nuzzle")
        app.launchArguments = ["-demo"]
        app.launch()
        _ = app.wait(for: .runningForeground, timeout: 20)
        let one = app.sliders["Vibration 1"].firstMatch
        let two = app.sliders["Vibration 2"].firstMatch
        guard one.waitForExistence(timeout: 20), two.exists else {
            try? app.debugDescription.write(to: outDir.appending(path: "slider-unfinished__tree.txt"), atomically: true, encoding: .utf8)
            XCTFail("Nuzzle's demo didn't show Vibration 1 and Vibration 2")
            return
        }
        one.adjust(toNormalizedSliderPosition: 0.6)
        log("adjusted: one \(value(one)), two \(value(two)), one's frame \(one.frame), two's frame \(two.frame)")
        try? app.debugDescription.write(to: outDir.appending(path: "slider__tree.txt"), atomically: true, encoding: .utf8)

        // Slowly to the left, held, then let go between steps.
        Thread.sleep(forTimeInterval: 1)
        let start = one.coordinate(withNormalizedOffset: CGVector(dx: 0.6, dy: 0.5))
        log("slow drag starts")
        start.press(forDuration: 0.5, thenDragTo: one.coordinate(withNormalizedOffset: CGVector(dx: 0.27, dy: 0.5)), withVelocity: XCUIGestureVelocity(50), thenHoldForDuration: 1)
        log("slow drag let go: one \(value(one)), two \(value(two))")
        Thread.sleep(forTimeInterval: 2)
        log("after the snap: one \(value(one)), two \(value(two))")

        // Faster to the right, let go at once.
        let thumb = one.coordinate(withNormalizedOffset: CGVector(dx: 0.27, dy: 0.5))
        log("fast drag starts")
        thumb.press(forDuration: 0.3, thenDragTo: one.coordinate(withNormalizedOffset: CGVector(dx: 0.83, dy: 0.5)), withVelocity: XCUIGestureVelocity(400), thenHoldForDuration: 0)
        log("fast drag let go: one \(value(one)), two \(value(two))")
        Thread.sleep(forTimeInterval: 2)
        log("after the snap: one \(value(one)), two \(value(two))")
        app.terminate()
        log("done")
    }

    /// Nuzzle, started with -labAdjust, moves Vibration 1 as VoiceOver's swipes do (AdjustLab.swift) from 4 s after it opens, once a second. This logs what XCUITest reads meanwhile.
    @MainActor
    func testAdjust() {
        let app = XCUIApplication(bundleIdentifier: "com.local.nuzzle")
        app.launchArguments = ["-demo", "-labAdjust"]
        app.launch()
        _ = app.wait(for: .runningForeground, timeout: 20)
        let one = app.sliders["Vibration 1"].firstMatch
        let two = app.sliders["Vibration 2"].firstMatch
        guard one.waitForExistence(timeout: 20), two.exists else {
            XCTFail("Nuzzle's demo didn't show Vibration 1 and Vibration 2")
            return
        }
        for second in 0..<10 {
            log("adjust lab +\(second) s: one \(value(one)), two \(value(two))")
            Thread.sleep(forTimeInterval: 1)
        }
        app.terminate()
        log("adjust lab done")
    }
}
