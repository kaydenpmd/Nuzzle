import SwiftUI

@main
struct TunerApp: App {
    /// One `Toy` for the life of the app. Creating it is what asks for
    /// Bluetooth permission on first launch.
    @StateObject private var toy = Toy()

    var body: some Scene {
        WindowGroup {
            ContentView()
                .environmentObject(toy)
        }
    }
}
