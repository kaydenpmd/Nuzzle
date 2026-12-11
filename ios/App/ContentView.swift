import SwiftUI
import UIKit

struct ContentView: View {
    @EnvironmentObject private var toy: Toy
    @Environment(\.openURL) private var openURL
    @State private var showingLog = false

    var body: some View {
        VStack(spacing: 0) {
            ScrollView {
                VStack(spacing: 16) {
                    statusCard
                    if toy.link == .ready {
                        if !intensityControls.isEmpty {
                            intensityCard
                        }
                        if !strokeControls.isEmpty {
                            strokeCard
                        }
                        // Patterns move the vibration motors, so they are
                        // only there for a toy that vibrates.
                        if toy.hasPatterns {
                            patternCard
                        }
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
        // gets the first value as both old and new. Lines come and go with
        // the toy's controls, so a line is new when the old ones don't have it.
        .onChange(of: recorded, initial: true) { old, new in
            let first = old == new
            let before = Set(old)
            for line in new where first || !before.contains(line) {
                LogFile.write("[screen] \(line)")
            }
        }
        .onChange(of: keepAwake) { _, awake in
            UIApplication.shared.isIdleTimerDisabled = awake
        }
    }

    /// What the screen shows and what was asked of it, one line each, for the
    /// log file. These are the names and values the Windows app writes after
    /// "[window]" (Recorded and OnControlChanged in App.xaml.cs), True and
    /// False included. Each of the toy's controls has a line with its title
    /// and the value it shows, On or Off for a switch.
    private var recorded: [String] {
        var lines = [
            "StatusTitle = \(statusTitle)",
            "StatusDetail = \(statusDetail ?? "")",
            "Intensity = \(titles(intensityControls))",
            "Stroke = \(titles(strokeControls))",
        ]
        lines += toy.controls.map { "\($0.title) = \(shownValue($0))" }
        lines += [
            "PatternIndex = \(VibePattern.allCases.firstIndex(of: toy.pattern) ?? -1)",
            "Period = \(String(format: "%g", toy.period))",
            "KeepAwake = \(keepAwake ? "True" : "False")",
        ]
        return lines
    }

    private func titles(_ controls: [Control]) -> String {
        controls.isEmpty ? "none" : controls.map(\.title).joined(separator: ", ")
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

    // MARK: The toy's controls

    // Each part of the toy has a control, in the order Features.controls
    // gives them: Intensity for the parts kept at a level, and Stroke for a
    // stroker's speed and where its strokes turn.

    private var intensityControls: [Control] { toy.controls.filter { !$0.isStroke } }

    private var strokeControls: [Control] { toy.controls.filter(\.isStroke) }

    private var intensityCard: some View {
        GroupBox("Intensity") {
            VStack(spacing: 16) {
                ForEach(intensityControls) { control in
                    controlView(control)
                }
            }
            .padding(.top, 4)
        }
    }

    private var strokeCard: some View {
        GroupBox("Stroke") {
            VStack(alignment: .leading, spacing: 16) {
                ForEach(strokeControls) { control in
                    controlView(control)
                }
                Text("Strokes run while this screen is showing.")
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
            .padding(.top, 4)
        }
    }

    @ViewBuilder
    private func controlView(_ control: Control) -> some View {
        if control.isSlider {
            let at = toy.position(of: control)
            LevelSlider(title: control.title, level: slider(control),
                        range: 0...Double(control.steps), step: Double(control.step),
                        shown: Text(Features.text(control, position: at)), spoken: spoken(control, at))
        } else {
            Toggle(control.title, isOn: toggle(control))
        }
    }

    /// The value a control shows, for the log file.
    private func shownValue(_ control: Control) -> String {
        let at = toy.position(of: control)
        return control.isSlider ? Features.text(control, position: at) : (at > 0 ? "On" : "Off")
    }

    /// A slider's value as VoiceOver says it: as the screen shows it, with a
    /// temperature's unit in full.
    private func spoken(_ control: Control, _ position: Int) -> String {
        control.unit == Features.celsius ? "\(position + control.offset) degrees Celsius" : Features.text(control, position: position)
    }

    /// Sliders work in Doubles; the toy takes whole steps. Which part of the
    /// toy a control reads and moves is the toy's to say (`Toy.position(of:)`).
    private func slider(_ control: Control) -> Binding<Double> {
        Binding(
            get: { Double(toy.position(of: control)) },
            set: { toy.setPosition(Int($0.rounded()), of: control) }
        )
    }

    private func toggle(_ control: Control) -> Binding<Bool> {
        Binding(
            get: { toy.position(of: control) > 0 },
            set: { toy.setPosition($0 ? 1 : 0, of: control) }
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

    /// The screen stays on while a pattern or strokes are running, because
    /// both stop moving the moment the phone locks: the phone sends every
    /// step of them.
    private var keepAwake: Bool {
        toy.link == .ready && (toy.speed > 0 || (toy.isRunning && toy.pattern != .steady))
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
            // Only a Lovense toy can be told to turn off.
            if toy.canPowerOff {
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

/// A slider with its title and value above it, for each of the toy's sliders
/// and for the pattern's cycle.
struct LevelSlider: View {
    let title: String
    @Binding var level: Double
    let range: ClosedRange<Double>
    let step: Double
    /// The value as the screen shows it and as VoiceOver says it.
    let shown: Text
    let spoken: String

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                Spacer()
                shown
                    .monospacedDigit()
                    .foregroundStyle(.secondary)
            }
            // Read once, as the slider's label and value. On its own the
            // slider would say what share of its range it is at.
            .accessibilityHidden(true)
            Slider(value: $level, in: range, step: step)
                .accessibilityLabel(title)
                .accessibilityValue(spoken)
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
