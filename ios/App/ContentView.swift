import SwiftUI
import UIKit

struct ContentView: View {
    @EnvironmentObject private var toy: Toy
    @Environment(\.openURL) private var openURL
    @State private var showingLog = false

    var body: some View {
        // A grouped list, as Settings shows a device's controls, since
        // Dec 17, 2026, when the owner said yes to it. It was cards in a
        // scroll view.
        Form {
            statusSection
            if toy.link == .ready {
                if !intensityControls.isEmpty {
                    intensitySection
                }
                if !strokeControls.isEmpty {
                    strokeSection
                }
                // Patterns move the vibration motors, so they are
                // only there for a toy that vibrates.
                if toy.hasPatterns {
                    patternSection
                }
            }
            logSection
            // Only a Lovense toy can be told to turn off.
            if toy.canPowerOff {
                turnOffSection
            }
        }
        // The large title, as Ammy's main screen has its name, since Dec 22,
        // 2026, when the owner asked for it: "add a title to the top of
        // nuzzle on ios btw".
        .navigationTitle("Nuzzle")
        .modifier(StopBarStack(stop: stop))
        .sheet(isPresented: $showingLog, onDismiss: { LogFile.write("[screen] Log closed") }) {
            LogView(log: toy.log, stop: stop)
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

    private var statusSection: some View {
        Section {
            HStack(spacing: 12) {
                // The title says the same in words.
                Image(systemName: statusSymbol)
                    .font(.title2)
                    .foregroundStyle(toy.link == .ready ? Color.accentColor : Color.secondary)
                    .accessibilityHidden(true)
                VStack(alignment: .leading, spacing: .rowLineGap) {
                    Text(statusTitle)
                        .font(.headline)
                    if let detail = statusDetail {
                        Text(detail)
                            .font(.subheadline)
                            .foregroundStyle(.secondary)
                    }
                }
            }
            // VoiceOver reads the title and the detail as one.
            .accessibilityElement(children: .combine)

            // Apple's Writing page asks for a button that goes to a
            // setting, not directions to it. This opens the app's own
            // page in Settings, where the Bluetooth switch is.
            if toy.link == .notAllowed {
                Button("Open Settings", action: openSettings)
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
        // The words of the question iOS asked, so the reason is the same.
        case .notAllowed: return "The app uses Bluetooth to find your toy and send it the levels you set."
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

    private var intensitySection: some View {
        Section("Intensity") {
            ForEach(intensityControls) { control in
                controlView(control)
            }
        }
    }

    private var strokeSection: some View {
        Section {
            ForEach(strokeControls) { control in
                controlView(control)
            }
        } header: {
            Text("Stroke")
        } footer: {
            Text("Strokes run while this screen is showing.")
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
            set: { on in
                // Linked Motors gives the motors one slider or one each, and
                // the list animates the rows that go and come, as Settings'
                // lists do when a switch shows or hides rows.
                withAnimation(control.role == .linked ? .default : nil) {
                    toy.setPosition(on ? 1 : 0, of: control)
                }
            }
        )
    }

    // MARK: Pattern

    private var patternSection: some View {
        Section {
            Picker("Pattern", selection: $toy.pattern) {
                ForEach(VibePattern.allCases) { choice in
                    Text(choice.title).tag(choice)
                }
            }
            .pickerStyle(.segmented)

            if toy.pattern != .steady {
                LevelSlider(title: "Cycle", level: $toy.period, range: 0.5...8, step: 0.5,
                            shown: Text("\(toy.period, specifier: "%.1f") s"), spoken: spokenPeriod)
            }
        } header: {
            Text("Pattern")
        } footer: {
            if toy.pattern != .steady {
                Text("Patterns run while this screen is showing. A steady level keeps going when the phone locks.")
            }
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

    private var logSection: some View {
        Section {
            Button("Log", action: pressLog)
        }
    }

    private var turnOffSection: some View {
        Section {
            Button("Turn Toy Off", role: .destructive, action: pressTurnOff)
        }
    }

    /// Stop, while a toy is ready to be stopped.
    private var stop: (() -> Void)? {
        toy.link == .ready ? pressStop : nil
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

    private func pressLog() {
        showingLog = true
        LogFile.write("[screen] Log pressed")
    }

    private func pressTurnOff() {
        toy.powerOff()
        LogFile.write("[screen] Turn Toy Off pressed")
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
/// somehow fallen out of step. It's built as Ammy's Stop is, a glass button
/// of the system's large size with its word in Medium, as the owner asked on
/// Dec 23, 2026, that the apps match. It stays red, because it's the one
/// control on the screen that has to stand out.
struct StopButton: View {
    let action: () -> Void

    var body: some View {
        let button = Button(action: action) {
            Text("Stop")
                .fontWeight(.medium)
                .frame(maxWidth: .infinity)
        }
        .controlSize(.large)
        .tint(.red)
        if #available(iOS 26.0, *) {
            button.buttonStyle(.glassProminent)
        } else {
            button.buttonStyle(.borderedProminent)
        }
    }
}

/// Stop's place over the foot of the screen, which is Ammy's buttons' place:
/// where iOS puts its own wide bottom button, 38 pt from each side and from
/// the bottom of the screen, and no wider than 326 pt in a regular-width
/// window. The system exposes none of these numbers, and Ammy's AmmyApp.swift
/// says where each was measured (`edgeGap`, `sideGap` and `regularWidth`).
private struct StopPlacement: ViewModifier {
    /// The window's bottom safe area, which the bottom gap counts from.
    let bottomSafeArea: CGFloat
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass

    func body(content: Content) -> some View {
        content
            .frame(maxWidth: horizontalSizeClass == .regular ? 326 : nil)
            .padding(.top)
            .padding(.bottom, max(0, 38 - bottomSafeArea))
            .padding(.horizontal, 38)
    }
}

/// A slider with its title and value above it, for each of the toy's sliders
/// and for the pattern's cycle. A finger moves the thumb smoothly, and the
/// value, shown and sent to the toy, is the nearest step. When the finger
/// lifts, the thumb slides to that step. The owner asked for it on Dec 22,
/// 2026: "and make nuzzle's bars slide smoothly and then snap to the nearest
/// point after letting go".
struct LevelSlider: View {
    let title: String
    @Binding var level: Double
    let range: ClosedRange<Double>
    let step: Double
    /// The value as the screen shows it and as VoiceOver says it.
    let shown: Text
    let spoken: String
    /// Where a finger holds the thumb, between steps, or nil while no finger
    /// does.
    @State private var held: Double?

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
            Slider(value: thumb, in: range, onEditingChanged: { editing in
                // The finger has lifted, so the thumb slides to the step.
                if !editing {
                    withAnimation { held = nil }
                }
            })
            .accessibilityLabel(title)
            .accessibilityValue(spoken)
            // VoiceOver moves the slider one step at a time. A stepped slider
            // in accessibilityRepresentation would too, but it isn't drawn,
            // so XCUITest found no thumb in it to drag.
            .accessibilityAdjustableAction { direction in
                switch direction {
                case .increment: level = min(level + step, range.upperBound)
                case .decrement: level = max(level - step, range.lowerBound)
                @unknown default: break
                }
            }
            // A slider that goes away under a finger, as when the toy
            // disconnects, leaves no hold behind.
            .onDisappear { held = nil }
        }
    }

    /// The thumb: where the finger holds it, or else at `level`. Moving it
    /// moves `level` to the nearest step. The body reads `held` here, so that
    /// a new hold redraws the slider.
    private var thumb: Binding<Double> {
        let position = held ?? level
        return Binding {
            position
        } set: { value in
            held = value
            let nearest = range.lowerBound + ((value - range.lowerBound) / step).rounded() * step
            if nearest != level {
                level = nearest
            }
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
                if !log.lines.isEmpty {
                    Text(log.text)
                        .font(.system(.footnote, design: .monospaced))
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .textSelection(.enabled)
                        .padding()
                }
            }
            // Ammy's empty History has the same symbol and the same kind of
            // words, as Files' empty Recents does.
            .overlay {
                if log.lines.isEmpty {
                    ContentUnavailableView(
                        "No Entries",
                        systemImage: "clock.fill",
                        description: Text("What the app sends to the toy and what the toy says back appear here.")
                    )
                }
            }
            // The newest line is at the bottom.
            .defaultScrollAnchor(.bottom)
            .stopBar(stop, background: .background)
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
    /// Stop over the foot of the screen, while a toy is ready, in the log, and
    /// on the main screen before iOS 26. From iOS 26 it's a bar, which fades
    /// what scrolls under it as the system's own bars do. Before iOS 26 it
    /// sits on `background`, the screen's own, so nothing shows through
    /// around it.
    func stopBar<Background: ShapeStyle>(_ stop: (() -> Void)?, background: Background, height: Binding<CGFloat>? = nil) -> some View {
        modifier(StopBar(stop: stop, background: background, height: height))
    }
}

private struct StopBar<Background: ShapeStyle>: ViewModifier {
    let stop: (() -> Void)?
    let background: Background
    /// Set to Stop's height while it shows, for `StopBarStack`, whose list
    /// doesn't get the bar's room by itself.
    let height: Binding<CGFloat>?
    /// The window's bottom safe area, which Stop's bottom gap counts from.
    @State private var bottomSafeArea: CGFloat = 0

    func body(content: Content) -> some View {
        bar(on: content)
            // Read outside the bar, which adds its own height to the safe
            // area of whatever it's on.
            .onGeometryChange(for: CGFloat.self) { $0.safeAreaInsets.bottom } action: { bottomSafeArea = $0 }
    }

    @ViewBuilder
    private func bar(on content: Content) -> some View {
        if #available(iOS 26.0, *) {
            content.safeAreaBar(edge: .bottom) {
                if let stop {
                    StopButton(action: stop)
                        .modifier(StopPlacement(bottomSafeArea: bottomSafeArea))
                        .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { height?.wrappedValue = $0 }
                }
            }
        } else {
            content.safeAreaInset(edge: .bottom) {
                if let stop {
                    StopButton(action: stop)
                        .modifier(StopPlacement(bottomSafeArea: bottomSafeArea))
                        .background(background)
                }
            }
        }
    }
}

/// The main screen's navigation stack, with Stop over the foot of the screen
/// while a toy is ready, so it stays on screen while the list scrolls. From
/// iOS 26 Stop is a bar on the stack. On the list, a `safeAreaBar` makes the
/// large title jump as it collapses: in Ammy's lab of Nov 2, 2026, the list
/// leapt 52 pt ahead of the finger in one frame on iOS 26.5 (Ammy's
/// HISTORY.md). The stack's bar doesn't give its room to the list inside the
/// stack (FB23732628), so the page gets the bar's height in UIKit's own safe
/// area, from `BarRoom`, as Ammy's does. The list takes it from there as it
/// takes the home indicator's, keeps its own room below its last row on top
/// of that, and fades out under Stop with the system's own edge effect. iOS
/// receives the room too, and rests Picture in Picture above it. Until Dec 23,
/// 2026, the list had the bar's height as `safeAreaPadding`, which iOS never
/// sees: the rows showed under Stop with a hard edge (the bar lab, run
/// 51295478009), and Picture in Picture could cover Stop, as it covered
/// Ammy's bar (Ammy's HISTORY.md, Nov 18, 2026). Before iOS 26 the bar is the
/// list's, from `stopBar`, because `safeAreaInset` doesn't make the title
/// jump.
private struct StopBarStack: ViewModifier {
    let stop: (() -> Void)?
    /// Stop's height, measured while it shows.
    @State private var barHeight: CGFloat = 0

    func body(content: Content) -> some View {
        if #available(iOS 26.0, *) {
            NavigationStack {
                content.overlay {
                    BarRoom(height: stop == nil ? 0 : barHeight)
                        .frame(width: 0, height: 0)
                }
            }
            .stopBar(stop, background: Color(.systemGroupedBackground), height: $barHeight)
        } else {
            NavigationStack {
                content.stopBar(stop, background: Color(.systemGroupedBackground))
            }
        }
    }
}

/// Gives the page it is in the bar's room as UIKit safe area, on the view
/// controller the navigation controller holds for the page. iOS rests Picture
/// in Picture 10 pt above the bottom safe area an app's page reports to
/// SpringBoard, and room that SwiftUI reserves by itself (safeAreaBar,
/// safeAreaInset, safeAreaPadding) never reaches UIKit. It is Ammy's
/// `BarRoom`, in Ammy's `AmmyApp.swift`, and a fix to one goes to the other.
/// Only the main screen gets it, because the log's Stop is a bar on the log's
/// own scroll view, which gives the scroll view its room.
private struct BarRoom: UIViewControllerRepresentable {
    var height: CGFloat

    func makeUIViewController(context: Context) -> Setter { Setter() }

    func updateUIViewController(_ setter: Setter, context: Context) {
        setter.height = height
    }

    final class Setter: UIViewController {
        var height: CGFloat = 0 {
            didSet { if height != oldValue { apply() } }
        }

        override func loadView() {
            view = UIView()
            view.isUserInteractionEnabled = false
        }

        override func didMove(toParent parent: UIViewController?) {
            super.didMove(toParent: parent)
            if parent != nil { apply() }
        }

        override func viewIsAppearing(_ animated: Bool) {
            super.viewIsAppearing(animated)
            apply()
        }

        /// The view controller the navigation controller holds, with this one
        /// somewhere inside it.
        private var page: UIViewController? {
            var candidate = parent
            while let controller = candidate {
                if controller.parent is UINavigationController { return controller }
                candidate = controller.parent
            }
            return nil
        }

        private func apply() {
            guard let page else {
                let chain = sequence(first: self as UIViewController, next: \.parent)
                    .map { String(String(describing: type(of: $0)).prefix(40)) }
                    .joined(separator: " in ")
                LogFile.write("[bar] bar room \(height) pt, with no page to give it to yet, \(chain)")
                return
            }
            let old = page.additionalSafeAreaInsets.bottom
            guard old != height else { return }
            page.additionalSafeAreaInsets.bottom = height
            LogFile.write("[bar] bar room changed from \(old) to \(height) pt, page \(String(String(describing: type(of: page)).prefix(40)))")
        }
    }
}

extension CGFloat {
    /// The room between the two lines of a list row, such as a title and the
    /// line under it. It's the room between the two lines of Settings' rows in
    /// Screen Time, and Ammy's. Measured, since the system exposes no value for
    /// it, in iOS 27.2 on the SE (Ammy's look audit of Dec 16, 2026).
    static let rowLineGap: CGFloat = 4
}
