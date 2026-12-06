import SwiftUI
import UIKit

struct ContentView: View {
    @EnvironmentObject private var toy: Toy
    @Environment(\.openURL) private var openURL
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
                StopButton(action: pressStop)
            }
        }
        .sheet(isPresented: $showingLog, onDismiss: { LogFile.write("[screen] Log closed") }) {
            LogView(log: toy.log, stop: toy.link == .ready ? pressStop : nil)
                // A sheet is a presentation of its own, so it gets Magic Tap too.
                .accessibilityAction(.magicTap) { magicTap() }
        }
        // Magic Tap, VoiceOver's two-finger double tap, stops the toy. With no
        // toy ready it changes nothing, because the pump writes nothing then.
        .accessibilityAction(.magicTap) { magicTap() }
        // Every line of `recorded` goes in the log file when the screen
        // appears, and each line again whenever it changes. The first call
        // gets the first value as both old and new.
        .onChange(of: recorded, initial: true) { old, new in
            let first = old == new
            for (index, line) in new.enumerated() where first || line != old[index] {
                LogFile.write("[screen] \(line)")
            }
        }
        .onChange(of: keepAwake) { _, awake in
            UIApplication.shared.isIdleTimerDisabled = awake
        }
    }

    /// What the screen shows and what was asked of it, one line each, for the
    /// log file. These are the names and values the Windows app writes after
    /// "[window]" (Recorded in App.xaml.cs), True and False included.
    private var recorded: [String] {
        [
            "StatusTitle = \(statusTitle)",
            "StatusDetail = \(statusDetail ?? "")",
            "Level1 = \(toy.base[0])",
            "Level2 = \(toy.base[1])",
            "Linked = \(toy.linked ? "True" : "False")",
            "PatternIndex = \(VibePattern.allCases.firstIndex(of: toy.pattern) ?? -1)",
            "Period = \(String(format: "%g", toy.period))",
            "KeepAwake = \(keepAwake ? "True" : "False")",
        ]
    }

    // MARK: Status

    private var statusCard: some View {
        GroupBox {
            VStack(alignment: .leading) {
                HStack(spacing: 12) {
                    // The title says the same in words.
                    Image(systemName: statusSymbol)
                        .font(.title2)
                        .foregroundStyle(toy.link == .ready ? Color.accentColor : Color.secondary)
                        .accessibilityHidden(true)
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
                // VoiceOver reads the title and the detail as one.
                .accessibilityElement(children: .combine)

                // Apple's Writing page asks for a button that goes to a
                // setting, not directions to it. This opens the app's own
                // page in Settings, where the Bluetooth switch is.
                if toy.link == .notAllowed {
                    Button {
                        openSettings()
                    } label: {
                        Text("Open Settings")
                            .minimumHitRegion(alignment: .leading)
                    }
                }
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
        case .notAllowed: return "Bluetooth isn’t allowed"
        case .unsupported: return "No Bluetooth on this device"
        case .searching: return "Looking for a toy"
        case .connecting(let name): return "Connecting to \(name)"
        case .ready: return toy.displayName
        }
    }

    private var statusDetail: String? {
        switch toy.link {
        case .bluetoothOff: return "Turn it on in Control Center or Settings."
        case .notAllowed: return nil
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
                    Toggle("Linked Motors", isOn: $toy.linked)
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
    /// is also where Linked Motors is applied.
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
                    LevelSlider(title: "Cycle", level: $toy.period, range: 0.5...8, step: 0.5,
                                shown: Text("\(toy.period, specifier: "%.1f") s"), spoken: spokenPeriod)
                    Text("Patterns run while this screen is showing. A steady level keeps going when the phone locks.")
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
            }
            .padding(.top, 4)
        }
    }

    /// The cycle as VoiceOver says it, with the unit in full: "2.5 seconds".
    private var spokenPeriod: String {
        if toy.period == 1 { return "1 second" }
        return "\(toy.period.formatted(.number.precision(.fractionLength(0...1)))) seconds"
    }

    /// The screen stays on while a pattern is running, because the pattern
    /// stops moving the moment the phone locks.
    private var keepAwake: Bool {
        toy.link == .ready && toy.isRunning && toy.pattern != .steady
    }

    // MARK: Bottom

    private var footer: some View {
        HStack {
            Button {
                showingLog = true
                LogFile.write("[screen] Log pressed")
            } label: {
                Text("Log")
                    .minimumHitRegion(alignment: .leading)
            }
            Spacer()
            if toy.link == .ready {
                Button(role: .destructive) {
                    toy.powerOff()
                    LogFile.write("[screen] Turn Toy Off pressed")
                } label: {
                    Text("Turn Toy Off")
                        .minimumHitRegion(alignment: .trailing)
                }
            }
        }
        .font(.subheadline)
        .padding(.horizontal, 4)
    }

    // MARK: What the person did

    // Each is acted on first and written in the log file after, so nothing
    // stands between Stop and the stop, as in the Windows app's MainView.

    private func pressStop() {
        toy.stop()
        LogFile.write("[screen] Stop pressed")
    }

    private func magicTap() {
        toy.stop()
        LogFile.write("[screen] Stop by Magic Tap")
    }

    private func openSettings() {
        if let url = URL(string: UIApplication.openSettingsURLString) {
            openURL(url)
        }
        LogFile.write("[screen] Open Settings pressed")
    }
}

/// Stop, at the foot of the screen and at the foot of the log. Never
/// disabled, because it has to work even if the screen and the toy have
/// somehow fallen out of step.
struct StopButton: View {
    let action: () -> Void

    var body: some View {
        Button(action: action) {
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

/// A slider with its title and value above it, for a motor's level and for
/// the pattern's cycle.
struct LevelSlider: View {
    let title: String
    @Binding var level: Double
    var range = 0...Double(Lovense.maxLevel)
    var step = 1.0
    /// The value as the screen shows it and as VoiceOver says it, where that
    /// isn't the level as a whole number.
    var shown: Text? = nil
    var spoken: String? = nil

    private var value: Text { shown ?? Text("\(Int(level))") }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                Spacer()
                value
                    .monospacedDigit()
                    .foregroundStyle(.secondary)
            }
            // Read once, as the slider's label and value. On its own the
            // slider would say what share of its range it is at.
            .accessibilityHidden(true)
            Slider(value: $level, in: range, step: step)
                .accessibilityLabel(title)
                .accessibilityValue(spoken ?? "\(Int(level))")
        }
    }
}

/// Everything sent to the toy and everything it said back. When something
/// doesn't work, this is the first thing to read, and Share sends it on. The
/// log file in the Files app has the same lines and more.
struct LogView: View {
    @ObservedObject var log: ToyLog
    /// Stop, at the foot of the log while a toy is ready, as it is at the
    /// foot of the screen the log covers. Nil while no toy is ready.
    let stop: (() -> Void)?
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            ScrollView {
                Text(log.lines.isEmpty ? "Nothing yet" : log.text)
                    .font(.system(.footnote, design: .monospaced))
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .textSelection(.enabled)
                    .padding()
            }
            // The newest line is at the bottom.
            .defaultScrollAnchor(.bottom)
            .safeAreaInset(edge: .bottom) {
                if let stop {
                    StopButton(action: stop)
                        // The log would show through around the button.
                        .background(.background)
                }
            }
            .navigationTitle("Log")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    // The sheet saves nothing, so it closes with Apple's close
                    // button, the standard symbol (the Human Interface
                    // Guidelines' Sheets and Toolbars pages). The role is iOS
                    // 26's, and before it the button says Done.
                    if #available(iOS 26.0, *) {
                        Button(role: .close) {
                            dismiss()
                        }
                    } else {
                        Button("Done") {
                            dismiss()
                        }
                    }
                }
                ToolbarItem(placement: .primaryAction) {
                    ShareLink(item: log.text)
                }
            }
        }
    }
}

private extension View {
    /// At least 44 by 44 points to tap, the hit region Apple's Human Interface
    /// Guidelines ask of a button (Buttons, "Make buttons easy for people to
    /// use"). SwiftUI has no named value for it. It goes on a button's label,
    /// because the label's shape is what can be tapped.
    func minimumHitRegion(alignment: Alignment) -> some View {
        frame(minWidth: 44, minHeight: 44, alignment: alignment)
            .contentShape(.rect)
    }
}
