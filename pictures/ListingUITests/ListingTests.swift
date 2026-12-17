import XCTest

/// Takes Nuzzle's pictures for its listing: the main screen with the demo's pretend Edge running, as the Windows app's --screenshot shows its pretend toy running (windows/src/Tuner/Startup/Screenshot.cs), with the sliders three fifths of the way along and Wave chosen. It is Ammy's pictures/ListingUITests/ListingTests.swift, cut down to Nuzzle's demo, which needs no receiver and no Bluetooth.
///
/// listing-pictures.yml installs Nuzzle as a release is built and passes in LISTING_OUT, the folder for the picture, its accessibility tree and a log of every step.
final class ListingTests: XCTestCase {
    private var outDir: URL { URL(fileURLWithPath: ProcessInfo.processInfo.environment["LISTING_OUT"] ?? NSTemporaryDirectory()) }

    private static let nuzzle = "com.local.nuzzle"

    /// Adds a line to log.txt, which every try adds to.
    private func log(_ line: String) {
        print("[listing] \(line)")
        let text = String(format: "%.3f ", Date().timeIntervalSince1970) + line + "\n"
        let url = outDir.appendingPathComponent("log.txt")
        if let handle = try? FileHandle(forWritingTo: url) {
            handle.seekToEndOfFile()
            handle.write(Data(text.utf8))
            try? handle.close()
        } else {
            try? text.write(to: url, atomically: true, encoding: .utf8)
        }
    }

    /// A picture of the screen and the app's accessibility tree, under one name.
    @MainActor
    private func capture(_ app: XCUIApplication, _ name: String) {
        let data = XCUIScreen.main.screenshot().pngRepresentation
        try? data.write(to: outDir.appendingPathComponent(name + ".png"))
        try? app.debugDescription.write(to: outDir.appendingPathComponent(name + "__tree.txt"), atomically: true, encoding: .utf8)
        log("picture \(name)")
    }

    @MainActor
    func testMainScreen() {
        let app = XCUIApplication(bundleIdentifier: Self.nuzzle)
        // -demo gives a ready Edge from the moment the app opens, with no Bluetooth (Toy.swift, "The demo").
        app.launchArguments = ["-demo"]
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
        Thread.sleep(forTimeInterval: 2)
        log("Vibration 1 at \(slider.value as? String ?? "no value"), Wave chosen: \(wave.isSelected)")
        capture(app, "main")
        app.terminate()
        log("done")
    }
}
