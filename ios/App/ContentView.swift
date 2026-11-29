import SwiftUI
import UIKit

struct ContentView: View {
    @EnvironmentObject private var toy: Toy
    @State private var showingLog = false

    /// What the two motors are called on screen. Which one is which on the
    /// Edge 2 hasn't been checked against a real toy: run one slider at a
    /// time, feel which end moves, and rename these.
    private let motorNames = ["Motor 1", "Motor 2"]

    var body: some View {
        VStack(spacing: 0) {
            ScrollView {
                VStack(spacing: 16) {
                    statusCard
                    if toy.link == .ready {
                        intensityCard
                        patternCard
                    }
                    footer
                }
                .padding()
            }
            // Outside the scroll view so it never scrolls out of reach.
            if toy.link == .ready {
                stopButton
            }
        }
        .sheet(isPresented: $showingLog) {
            LogView(log: toy.log)
        }
        .onChange(of: keepAwake) { _, awake in
            UIApplication.shared.isIdleTimerDisabled = awake
        }
    }

    // MARK: Status

    private var statusCard: some View {
        GroupBox {
            HStack(spacing: 12) {
                Image(systemName: statusSymbol)
                    .font(.title2)
                    .foregroundStyle(toy.link == .ready ? Color.accentColor : Color.secondary)
                    .frame(width: 32)
                VStack(alignment: .leading, spacing: 2) {
                    Text(statusTitle)
                        .font(.headline)
                    if let detail = statusDetail {
                        Text(detail)
                            .font(.subheadline)
                            .foregroundStyle(.secondary)
                    }
                }
                Spacer(minLength: 0)
            }
        }
    }

    private var statusSymbol: String {
        switch toy.link {
        case .ready:
            return "dot.radiowaves.left.and.right"
        case .searching, .connecting:
            return "antenna.radiowaves.left.and.right"
        case .bluetoothOff, .notAllowed, .unsupported:
            return "exclamationmark.triangle"
        }
    }

    private var statusTitle: String {
        switch toy.link {
        case .bluetoothOff: return "Bluetooth is off"
        case .notAllowed: return "Bluetooth isn't allowed"
        case .unsupported: return "No Bluetooth on this device"
        case .searching: return "Looking for a toy"
        case .connecting(let name): return "Connecting to \(name)"
        case .ready: return toy.displayName
        }
    }

    private var statusDetail: String? {
        switch toy.link {
        case .bluetoothOff: return "Turn it on in Control Center or Settings."
        case .notAllowed: return "Allow Bluetooth for this app in Settings."
        case .unsupported: return nil
        case .searching: return "Turn the toy on and keep it close."
        case .connecting: return nil
        case .ready:
            if let battery = toy.battery { return "Battery \(battery)%" }
            return "Connected"
        }
    }

    // MARK: Intensity

    private var intensityCard: some View {
        GroupBox("Intensity") {
            VStack(spacing: 16) {
                if toy.motorCount > 1 {
                    Toggle("Move both together", isOn: $toy.linked)
                    LevelSlider(title: motorNames[0], level: level(0))
                    LevelSlider(title: motorNames[1], level: level(1))
                } else {
                    LevelSlider(title: "Level", level: level(0))
                }
            }
            .padding(.top, 4)
        }
    }

    /// Sliders work in Doubles; the toy takes whole levels. `Toy.setLevel`
    /// is also where "move both together" is applied.
    private func level(_ motor: Int) -> Binding<Double> {
        Binding(
            get: { Double(toy.base[motor]) },
            set: { toy.setLevel(Int($0.rounded()), motor: motor) }
        )
    }

    // MARK: Pattern

    private var patternCard: some View {
        GroupBox("Pattern") {
            VStack(alignment: .leading, spacing: 16) {
                Picker("Pattern", selection: $toy.pattern) {
                    ForEach(VibePattern.allCases) { choice in
                        Text(choice.title).tag(choice)
                    }
                }
                .pickerStyle(.segmented)

                if toy.pattern != .steady {
                    VStack(alignment: .leading, spacing: 4) {
                        HStack {
                            Text("Cycle")
                            Spacer()
                            Text("\(toy.period, specifier: "%.1f") s")
                                .monospacedDigit()
                                .foregroundStyle(.secondary)
                        }
                        Slider(value: $toy.period, in: 0.5...8, step: 0.5)
                    }
                    Text("Patterns run while this screen is showing. A steady level keeps going when the phone locks.")
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
            }
            .padding(.top, 4)
        }
    }

    /// The screen stays on while a pattern is running, because the pattern
    /// stops moving the moment the phone locks.
    private var keepAwake: Bool {
        toy.link == .ready && toy.isRunning && toy.pattern != .steady
    }

    // MARK: Bottom

    private var footer: some View {
        HStack {
            Button("Log") {
                showingLog = true
            }
            Spacer()
            if toy.link == .ready {
                Button("Turn toy off", role: .destructive) {
                    toy.powerOff()
                }
            }
        }
        .font(.subheadline)
        .padding(.horizontal, 4)
    }

    /// Never disabled: it has to work even if the screen and the toy have
    /// somehow fallen out of step.
    private var stopButton: some View {
        Button {
            toy.stop()
        } label: {
            Text("Stop")
                .font(.headline)
                .frame(maxWidth: .infinity)
        }
        .buttonStyle(.borderedProminent)
        .controlSize(.large)
        .tint(.red)
        .padding()
    }
}

struct LevelSlider: View {
    let title: String
    @Binding var level: Double

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                Spacer()
                Text("\(Int(level))")
                    .monospacedDigit()
                    .foregroundStyle(.secondary)
            }
            Slider(value: $level, in: 0...Double(Lovense.maxLevel), step: 1)
        }
    }
}

/// Everything sent to the toy and everything it said back. When something
/// doesn't work, this is the first thing to read, and Share sends it on.
struct LogView: View {
    @ObservedObject var log: ToyLog
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            ScrollView {
                Text(log.lines.isEmpty ? "Nothing yet." : log.text)
                    .font(.system(.footnote, design: .monospaced))
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .textSelection(.enabled)
                    .padding()
            }
            .navigationTitle("Log")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Done") {
                        dismiss()
                    }
                }
                ToolbarItem(placement: .primaryAction) {
                    ShareLink(item: log.text)
                }
            }
        }
    }
}
