import XCTest

/// Takes Nuzzle's pictures for its listing: the main screen with the demo's pretend Edge running, as the Windows app's --screenshot shows its pretend toy running (windows/src/Tuner/Startup/Screenshot.cs), with the sliders three fifths of the way along and Wave chosen. It is Ammy's pictures/ListingUITests/ListingTests.swift, cut down to Nuzzle's demo, which needs no receiver and no Bluetooth.
///
/// listing-pictures.yml installs Nuzzle as a release is built and passes in LISTING_OUT, the folder for the picture, its accessibility tree and a log of every step.
///
/// Ammy's and Albums' pictures/ListingUITests/ListingTests.swift have the same log and capture. A fix to one of them goes to all three.
final class ListingTests: XCTestCase {
    private let environment = ProcessInfo.processInfo.environment
    private var outDir: URL { environment["LISTING_OUT"].map { URL(filePath: $0) } ?? .temporaryDirectory }

    private static let nuzzle = "com.local.nuzzle"

    /// Adds a line to log.txt, which every try and every test of the run adds to.
    private func log(_ line: String) {
        print("[listing] \(line)")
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

    @MainActor
    func testMainScreen() {
        let app = XCUIApplication(bundleIdentifier: Self.nuzzle)
        // -demo gives a ready Edge from the moment the app opens, with no Bluetooth (Toy.swift, "The demo").
        // -ShareLog NO answers the Log Sharing question, so it stays away.
        app.launchArguments = ["-demo", "-ShareLog", "NO"]
        app.launch()
        _ = app.wait(for: .runningForeground, timeout: 20)
        log("launched with \(app.launchArguments)")

        // Stop shows once the toy is ready. Linked Motors is on as the app opens, so the first vibration slider moves both of the Edge's motors.
        let stop = app.buttons["Stop"].firstMatch
        let slider = app.sliders["Vibration 1"].firstMatch
        let wave = app.buttons["Wave"].firstMatch
        guard stop.waitForExistence(timeout: 20), slider.waitForExistence(timeout: 5), wave.exists else {
            capture(app, "unfinished")
            XCTFail("Nuzzle's demo didn't show a ready Edge with Vibration 1 and Wave")
            return
        }
        slider.adjust(toNormalizedSliderPosition: 0.6)
        wave.tap()
        // XCTest waits for the app to go idle before it reads an element, so once Wave reads as selected, its animation is over. If Wave isn't chosen, the job ends with no picture rather than one of another pattern.
        let chosen = XCTNSPredicateExpectation(predicate: NSPredicate(format: "isSelected == true"), object: wave)
        guard XCTWaiter().wait(for: [chosen], timeout: 5) == .completed else {
            capture(app, "unfinished")
            XCTFail("Wave wasn't chosen")
            return
        }
        log("Vibration 1 at \(slider.value as? String ?? "no value"), Wave chosen")
        capture(app, "main")
        app.terminate()
        log("done")
    }
}
