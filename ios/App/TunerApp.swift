import SwiftUI

@main
struct TunerApp: App {
    /// One `Toy` for the life of the app. Creating it is what asks for
    /// Bluetooth permission on first launch, except with `-demo`.
    @StateObject private var toy = Toy()
    @Environment(\.scenePhase) private var scenePhase

    init() {
        // The log file's first line, which says what is running, goes in
        // ahead of this one.
        LogFile.write("[app] started")
        SigningExpiry.log()
        // LAB (log-sharing-ios-lab): never merged. The lab gives an address that answers nothing, so the log stays on the simulator.
        if let lab = UserDefaults.standard.string(forKey: "labLogReceiver") {
            LogSharing.receiver = lab
            LogFile.write("[lab] log sharing sends to \(lab)")
        }
    }

    var body: some Scene {
        WindowGroup {
            ContentView()
                .environmentObject(toy)
                .logSharingPage()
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
