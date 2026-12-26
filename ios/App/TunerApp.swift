import SwiftUI

@main
struct TunerApp: App {
    /// One `Toy` for the life of the app. It asks for Bluetooth permission on
    /// first launch, once the App Analytics page is answered, except with
    /// `-demo`.
    @StateObject private var toy = Toy()
    @Environment(\.scenePhase) private var scenePhase

    init() {
        // The log file's first line, which says what is running, goes in
        // ahead of this one.
        LogFile.write("[app] started")
        SigningExpiry.log()
    }

    var body: some Scene {
        WindowGroup {
            ContentView()
                .environmentObject(toy)
                .appAnalyticsPage()
        }
        // ScenePhase's own case names: active, inactive and background.
        .onChange(of: scenePhase) { _, phase in
            LogFile.write("[app] \(phase)")
            if phase == .active {
                SigningExpiry.log()
            }
            // Log sharing sends when Nuzzle comes to the front and when it
            // leaves the screen, at most once an hour.
            if phase != .inactive { LogSharing.sendIfDue() }
        }
    }
}
