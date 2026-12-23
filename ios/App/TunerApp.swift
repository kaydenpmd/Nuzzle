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
    }

    var body: some Scene {
        WindowGroup {
            ContentView()
                .environmentObject(toy)
                // Lab only: -labAdjust moves Vibration 1 as VoiceOver does.
                .task { AdjustLab.run() }
        }
        // ScenePhase's own case names: active, inactive and background.
        .onChange(of: scenePhase) { _, phase in
            LogFile.write("[app] \(phase)")
            if phase == .active {
                SigningExpiry.log()
            }
        }
    }
}
