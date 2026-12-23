import XCTest

/// Lab only, on the branch slider-lab, never merged: drags Vibration 1 slowly between steps and lets go, while listing-pictures.yml records the screen. Linked Motors is on as the demo opens, so Vibration 2 should move with it. XCUIElement has no increment or decrement on iOS, so the test can't move a slider as VoiceOver does. It logs the value and position VoiceOver reads instead. A press has to start on the thumb, which a screenshot finds, because UISlider ignores a press anywhere else.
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

    /// Where a slider's thumb is, in points from the screen's left edge: the middle of the widest run of white on the slider's middle row in a screenshot. In dark mode the thumb is the only white there.
    @MainActor
    private func thumbX(_ slider: XCUIElement, in app: XCUIApplication) -> CGFloat? {
        guard let image = XCUIScreen.main.screenshot().image.cgImage else { return nil }
        let scale = CGFloat(image.width) / app.windows.firstMatch.frame.width
        let width = image.width, height = image.height
        var pixels = [UInt8](repeating: 0, count: width * height * 4)
        let drawn: Bool = pixels.withUnsafeMutableBytes { buffer in
            guard let context = CGContext(data: buffer.baseAddress, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4, space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return false }
            context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
            return true
        }
        guard drawn else { return nil }
        let row = min(height - 1, Int((slider.frame.midY * scale).rounded()))
        let left = max(0, Int(slider.frame.minX * scale)), right = min(width - 1, Int(slider.frame.maxX * scale))
        var best = (start: 0, length: 0), run = (start: 0, length: 0)
        for x in left...right {
            let at = (row * width + x) * 4
            if pixels[at] > 230 && pixels[at + 1] > 230 && pixels[at + 2] > 230 {
                run = run.length == 0 ? (x, 1) : (run.start, run.length + 1)
                if run.length > best.length { best = run }
            } else {
                run = (0, 0)
            }
        }
        guard best.length > 0 else { return nil }
        return (CGFloat(best.start) + CGFloat(best.length) / 2) / scale
    }

    /// Presses a slider's thumb, which the screenshot finds, and drags it by `steps` of its 20 at `speed` points a second.
    @MainActor
    private func drag(_ slider: XCUIElement, in app: XCUIApplication, steps: CGFloat, speed: CGFloat, hold: TimeInterval, _ name: String) {
        guard let x = thumbX(slider, in: app) else {
            log("\(name): no thumb found")
            XCTFail("no thumb found for the \(name)")
            return
        }
        let origin = app.coordinate(withNormalizedOffset: .zero)
        let from = origin.withOffset(CGVector(dx: x, dy: slider.frame.midY))
        let to = origin.withOffset(CGVector(dx: x + steps * slider.frame.width / 20, dy: slider.frame.midY))
        log("\(name) starts at the thumb, x \(x)")
        from.press(forDuration: 0.4, thenDragTo: to, withVelocity: XCUIGestureVelocity(speed), thenHoldForDuration: hold)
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
        Thread.sleep(forTimeInterval: 2)
        log("start: one \(value(one)), two \(value(two)), one's frame \(one.frame), two's frame \(two.frame)")
        try? app.debugDescription.write(to: outDir.appending(path: "slider__tree.txt"), atomically: true, encoding: .utf8)

        // Slowly to the right across three steps, held, then let go between the third and the fourth.
        drag(one, in: app, steps: 3.4, speed: 20, hold: 1, "slow drag")
        log("slow drag let go: one \(value(one)), two \(value(two))")
        Thread.sleep(forTimeInterval: 2)
        log("after the snap: one \(value(one)), two \(value(two))")

        // Faster to the right, let go at once between steps.
        drag(one, in: app, steps: 10.6, speed: 400, hold: 0, "fast drag")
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
