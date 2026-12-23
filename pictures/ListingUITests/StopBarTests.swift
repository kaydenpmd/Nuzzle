import XCTest

/// Lab only, on the branches stop-bar-lab, stop-bar-lab-2 and stop-bar-lab-3, never merged. On stop-bar-lab-2 and stop-bar-lab-3, with BarRoom, only "after", and on stop-bar-lab-3 the log is a page. It photographs each version of Stop's bar that ContentView.swift's `labBar` draws. For each one it takes the main screen at rest, then the list dragged up so its rows pass under the bar, then the log's sheet, whose newest lines sit under its own Stop. The drag starts on the status card, which is no control, and holds still at its end, so the list doesn't coast.
final class StopBarTests: XCTestCase {
    private let environment = ProcessInfo.processInfo.environment
    private var outDir: URL { environment["LISTING_OUT"].map { URL(filePath: $0) } ?? .temporaryDirectory }

    private static let nuzzle = "com.local.nuzzle"

    /// Adds a line to bar.txt, with the time.
    private func log(_ line: String) {
        print("[bar] \(line)")
        let text = Date.now.formatted(Date.ISO8601FormatStyle(includingFractionalSeconds: true)) + " " + line + "\n"
        let url = outDir.appending(path: "bar.txt")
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

    /// Drags the list up by `distance` points from the status card, slowly, and holds at the end.
    @MainActor
    private func drag(_ app: XCUIApplication, by distance: CGFloat) {
        let card = app.staticTexts["Lovense Edge, Battery 85%"].firstMatch
        let from = card.exists ? card : app.collectionViews.firstMatch
        let start = from.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        let end = start.withOffset(CGVector(dx: 0, dy: -distance))
        start.press(forDuration: 0.3, thenDragTo: end, withVelocity: .slow, thenHoldForDuration: 0.6)
        sleep(1)
    }

    @MainActor
    func testVersions() {
        for version in ["after"] {
            let app = XCUIApplication(bundleIdentifier: Self.nuzzle)
            // -demo gives a ready Edge from the moment the app opens, with no Bluetooth (Toy.swift, "The demo").
            app.launchArguments = ["-demo", "-labBar", version]
            app.launch()
            let stop = app.buttons["Stop"].firstMatch
            guard stop.waitForExistence(timeout: 20) else {
                capture(app, "\(version)-unfinished")
                XCTFail("\(version): no Stop")
                app.terminate()
                continue
            }
            sleep(1)
            log("\(version): Stop at \(stop.frame), window \(app.windows.firstMatch.frame)")
            capture(app, "\(version)-rest")

            drag(app, by: 140)
            log("\(version): after the drag, Stop at \(stop.frame)")
            capture(app, "\(version)-scrolled")

            // The Log row is near the foot of the list. Drag again until it's above Stop, then open it.
            let logButton = app.buttons["Log"].firstMatch
            for _ in 0..<3 where !(logButton.exists && logButton.frame.maxY < stop.frame.minY - 8) {
                drag(app, by: 200)
            }
            guard logButton.exists, logButton.frame.maxY < stop.frame.minY - 8 else {
                log("\(version): Log not above Stop, at \(logButton.frame)")
                app.terminate()
                continue
            }
            logButton.tap()
            // On stop-bar-lab-3 the log is a page of its own, with Stop at its foot.
            _ = app.navigationBars["Log"].waitForExistence(timeout: 5)
            sleep(1)
            log("\(version): the log's Stop at \(app.buttons.matching(identifier: "Stop").allElementsBoundByIndex.map(\.frame))")
            capture(app, "\(version)-log")
            app.terminate()
        }
        log("done")
    }
}
