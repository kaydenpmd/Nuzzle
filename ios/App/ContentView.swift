import SwiftUI
import UIKit

struct ContentView: View {
    @EnvironmentObject private var toy: Toy
    @Environment(\.openURL) private var openURL
    @Environment(\.dynamicTypeSize) private var typeSize
    @Environment(\.verticalSizeClass) private var verticalSizeClass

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
            // The last section, as Ammy's is.
            Section {
                LabeledContent("Version", value: Bundle.main.displayVersion)
                    .copyMenu(Bundle.main.displayVersion, for: "the version")
            }
        }
        // No title, since Dec 30, 2026, when the owner had the app's name
        // taken out of all three apps. Apple's Toolbars page says not to title
        // a window with the app's name, and that the title area can stay
        // empty.
        .modifier(UntitledPageTop())
        // Magic Tap, VoiceOver's two-finger double tap, stops the toy. With no
        // toy ready it changes nothing, because the pump writes nothing then.
        // Each page of the stack has its own, because each page is in a
        // hosting controller of its own, which an action outside the stack
        // may not reach, as the bar's room doesn't (BarRoom). The one outside
        // the stack is for Stop, which is the stack's from iOS 26.
        .accessibilityAction(.magicTap) { magicTap() }
        .modifier(StopBarStack(actions: barActions))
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
            // The iPhone's alone.
            "Height class = \(verticalSizeClass == .compact ? "compact, an iPhone on its side" : "regular")",
        ]
        return lines
    }

    private func titles(_ controls: [Control]) -> String {
        controls.isEmpty ? "none" : controls.map(\.title).joined(separator: ", ")
    }

    // MARK: Status

    private var statusSection: some View {
        // At the accessibility text sizes the symbol and the spinner leave too
        // little room between them for "Looking" or "Connecting", and iOS broke
        // the word in two. So there they share a line below the words. Apple's
        // Typography page suggests text above secondary items, such as glyphs,
        // at large sizes. An iPhone on its side has the room.
        let stacked = typeSize.isAccessibilitySize && verticalSizeClass != .compact
        return Section {
            Group {
                if stacked {
                    VStack(alignment: .leading, spacing: 12) {
                        statusWords
                        HStack(spacing: 12) {
                            statusIcon
                            if looking { ProgressView() }
                        }
                    }
                } else {
                    HStack(spacing: 12) {
                        statusIcon
                        statusWords
                        // While the app looks for a toy, the spinner Ammy shows
                        // while it waits for an answer, in the same place, at
                        // the end of the row, and at the system's own size,
                        // since Dec 23, 2026, when the owner said yes to it.
                        if looking {
                            Spacer()
                            ProgressView()
                        }
                    }
                }
            }
            .animation(.default, value: looking)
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

    /// The title says the same in words.
    private var statusIcon: some View {
        Image(systemName: statusSymbol)
            .font(.title2)
            .foregroundStyle(toy.link == .ready ? Color.accentColor : Color.secondary)
            .accessibilityHidden(true)
    }

    private var statusWords: some View {
        VStack(alignment: .leading, spacing: .rowLineGap) {
            Text(statusTitle)
                .font(.headline)
            if let detail = statusDetail {
                Text(detail)
                    .font(.subheadline)
                    // In a list's rows `.secondary` ignores Increase Contrast,
                    // and this follows it.
                    .foregroundStyle(Color.secondary)
            }
        }
    }

    /// While the app looks for a toy, and while it connects to the one it
    /// found.
    private var looking: Bool {
        switch toy.link {
        case .searching, .connecting:
            return true
        case .ready, .bluetoothOff, .notAllowed, .unsupported:
            return false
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
        // The reason iOS gave when it asked, read from the same key, so the
        // two always say the same.
        case .notAllowed: return Bundle.main.object(forInfoDictionaryKey: "NSBluetoothAlwaysUsageDescription") as? String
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
            // A segmented control's words stay small at every text size, so at
            // the accessibility sizes the patterns are rows with a check mark,
            // as Settings shows a choice.
            if typeSize.isAccessibilitySize {
                patternPicker
                    .pickerStyle(.inline)
                    .labelsHidden()
            } else {
                patternPicker
                    .pickerStyle(.segmented)
            }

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

    private var patternPicker: some View {
        Picker("Pattern", selection: $toy.pattern) {
            ForEach(VibePattern.allCases) { choice in
                Text(choice.title).tag(choice)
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
            // A row with an arrow that opens the log's page, as Ammy's History
            // row opens its page, since Dec 23, 2026, when the owner said yes
            // to it. It was a button that opened the log in a sheet.
            NavigationLink("Log") {
                LogView(log: toy.log, actions: barActions)
                    // Magic Tap stops the toy on the log's page too.
                    .accessibilityAction(.magicTap) { magicTap() }
            }
        }
    }

    /// Stop and Turn Off, while a toy is ready to be stopped.
    private var barActions: BarActions? {
        guard toy.link == .ready else { return nil }
        return BarActions(stop: pressStop, turnOff: toy.canPowerOff ? pressTurnOff : nil)
    }

    // MARK: What the person did

    // Each is acted on first and written in the log file after, so nothing
    // stands between Stop and the stop, as in the Windows app's MainView. A
    // finger that's still on a slider doesn't start the toy again.

    private func pressStop() {
        toy.stop()
        SliderTouches.shared.letGo(because: "Stop was pressed")
        LogFile.write("[screen] Stop pressed")
    }

    private func magicTap() {
        toy.stop()
        SliderTouches.shared.letGo(because: "Magic Tap stopped the toy")
        LogFile.write("[screen] Stop by Magic Tap")
    }

    private func pressTurnOff() {
        toy.powerOff()
        SliderTouches.shared.letGo(because: "Turn Off was pressed")
        LogFile.write("[screen] Turn Off pressed")
    }

    private func openSettings() {
        if let url = URL(string: UIApplication.openSettingsURLString) {
            openURL(url)
        }
        LogFile.write("[screen] Open Settings pressed")
    }
}

/// What the buttons at the foot of the screen do.
struct BarActions {
    let stop: () -> Void
    /// Nil for a toy that can't be told to turn off. Only a Lovense toy can.
    let turnOff: (() -> Void)?
}

/// Stop and Turn Off, at the foot of the screen and at the foot of the log,
/// side by side as Ammy's Stop and Restart are, since Dec 26, 2026, when the
/// owner asked for "a split stop/turn off situation" and for Stop in "the same
/// style as ammy's": a glass button of the system's large size with its word
/// in Medium. Until then Stop was alone and red, and Turn Toy Off was a row of
/// the list. Stop is never disabled, because it has to work even if the screen
/// and the toy have somehow fallen out of step.
struct BarButtons: View {
    let actions: BarActions
    @Environment(\.dynamicTypeSize) private var typeSize
    @Environment(\.verticalSizeClass) private var verticalSizeClass

    var body: some View {
        // At the accessibility text sizes half the screen is too narrow for
        // Turn Off, so the two are stacked. On an iPhone's side they stay
        // side by side, because a stack would take 248 of an SE's 375 pt.
        let stacked = typeSize.isAccessibilitySize && verticalSizeClass != .compact
        let layout = stacked ? AnyLayout(VStackLayout(spacing: gap)) : AnyLayout(HStackLayout(spacing: gap))
        let buttons = layout {
            button("Stop", action: actions.stop)
            if let turnOff = actions.turnOff {
                // The red word is the owner's choice of Dec 26, 2026. On a
                // glass button iOS 27.2 draws the destructive role's word
                // white, so the color is set here.
                button("Turn Off", action: turnOff)
                    .foregroundStyle(.red)
            }
        }
        if #available(iOS 26.0, *) {
            GlassEffectContainer(spacing: gap) { buttons.buttonStyle(.glass) }
        } else {
            buttons.buttonStyle(.bordered)
        }
    }

    /// Ammy's room between its two buttons, and the room iOS leaves between a
    /// tab bar and the search button beside it. Ammy's AmmyApp.swift says how
    /// it was measured (`buttonGap`).
    private let gap: CGFloat = 8

    private func button(_ title: LocalizedStringKey, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .fontWeight(.medium)
                .frame(maxWidth: .infinity)
        }
        .controlSize(.large)
    }
}

/// The buttons' place over the foot of the screen, which is Ammy's buttons'
/// place: where iOS puts its own wide bottom button, 38 pt from each side and
/// from the bottom of the screen, and no wider than 326 pt in a regular-width
/// window and on an iPhone's side. The system exposes none of these numbers,
/// and Ammy's AmmyApp.swift says where each was measured (`edgeGap`, `sideGap`
/// and `continueWidth`).
private struct StopPlacement: ViewModifier {
    /// The window's bottom safe area, which the bottom gap counts from.
    let bottomSafeArea: CGFloat
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    @Environment(\.verticalSizeClass) private var verticalSizeClass
    @Environment(\.dynamicTypeSize) private var typeSize

    /// The buttons' widest, or nil where they span the gaps, as in Ammy
    /// (`widest`). An iPhone on its side is the only window with the compact
    /// height. There half of 326 pt is too narrow for Turn Off at the
    /// accessibility text sizes.
    private var widest: CGFloat? {
        if verticalSizeClass == .compact { return typeSize.isAccessibilitySize ? nil : 326 }
        return horizontalSizeClass == .regular ? 326 : nil
    }

    func body(content: Content) -> some View {
        content
            .background(alignment: .top) { BlurStart() }
            .frame(maxWidth: widest)
            // iOS 26 doesn't give the page a touch from the bar's top down.
            // On an SE's side the first slider is right over Stop, so there
            // the bar starts at its buttons.
            .padding(.top, verticalSizeClass == .compact ? 0 : nil)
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
    /// Where the thumb is, between steps while a finger has it, and the level
    /// that came of it, or nil while that's being set.
    private struct Hold {
        let position: Double
        var level: Double?
        /// How many times the thumb was put back in a row. Each one draws the
        /// slider again, because iOS has moved the thumb by then.
        var returns = 0
    }
    @State private var held: Hold?
    private let touches = SliderTouches.shared

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                Spacer()
                shown
                    .monospacedDigit()
                    .foregroundStyle(Color.secondary)
            }
            // Read once, as the slider's label and value. On its own the
            // slider would say what share of its range it is at.
            .accessibilityHidden(true)
            Slider(value: thumb, in: range)
                .accessibilityLabel(title)
                .accessibilityValue(spoken)
                // VoiceOver moves the slider one step at a time. A stepped
                // slider in accessibilityRepresentation would too, but it
                // isn't drawn, so XCUITest found no thumb in it to drag.
                .accessibilityAdjustableAction { direction in
                    switch direction {
                    case .increment: level = min(level + step, range.upperBound)
                    case .decrement: level = max(level - step, range.lowerBound)
                    @unknown default: break
                    }
                }
                .onChange(of: touches.areDown) {
                    // The finger has lifted, so the thumb slides to the step.
                    if !touches.areDown { withAnimation { returnThumb() } }
                }
                .onAppear {
                    touches.watch()
                    // The toy can disconnect and come back while a finger
                    // rests where its slider was.
                    touches.letGo(because: "the slider is new")
                }
        }
    }

    /// Puts the thumb at `level`.
    private func returnThumb() {
        held = Hold(position: level, level: level, returns: (held?.returns ?? 0) + 1)
    }

    /// The thumb: where the finger holds it, or else at `level`. Moving it
    /// moves `level` to the nearest step. The body reads `held` here, so that
    /// each value redraws the slider.
    ///
    /// A hold counts only while `level` is still the one that came of it. So
    /// Stop takes the thumb to 0, and the next drag starts from there.
    private var thumb: Binding<Double> {
        let position = if let held, held.level == nil || held.level == level { held.position } else { level }
        return Binding {
            position
        } set: { value in
            guard touches.mayMove() else {
                returnThumb()
                return
            }
            // The place goes first. SwiftUI draws the slider for each of the
            // two changes, and the new level with the old place would put the
            // thumb on the step for a moment.
            held = Hold(position: value)
            let nearest = range.lowerBound + ((value - range.lowerBound) / step).rounded() * step
            if nearest != level {
                level = nearest
            }
            held?.level = level
            // iOS 26 can send the last values after the finger has lifted.
            if !touches.areDown { withAnimation { returnThumb() } }
        }
    }
}

/// Everything sent to the toy and everything it said back, on a page of its
/// own. When something doesn't work, this is the first thing to read, and
/// Share sends it on. The log file in the Files app has the same lines and
/// more.
struct LogView: View {
    @ObservedObject var log: ToyLog
    /// Stop and Turn Off, at the foot of the page while a toy is ready, as
    /// they are at the foot of the main screen. Nil while no toy is ready.
    let actions: BarActions?

    var body: some View {
        // Made once for the page and for Share, because a pattern adds up to
        // 40 lines a second while the page shows.
        let text = log.text
        Group {
            if log.lines.isEmpty {
                // Ammy's empty History has the same symbol and the same kind
                // of words, as Files' empty Recents does, and it takes the
                // list's place in the same way. In iOS 27.2, as an overlay on
                // the log's empty scroll view, it was 64 pt wide, the scroll
                // view was 0 pt wide, and the page was blank (the Screens lab,
                // runs 51348688988 and 51359150873).
                ContentUnavailableView(
                    "No Entries",
                    systemImage: "clock.fill",
                    description: Text("What the app sends to the toy and what the toy says back appear here.")
                )
            } else {
                ScrollView {
                    Text(text)
                        .font(.system(.footnote, design: .monospaced))
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .textSelection(.enabled)
                        .padding()
                }
                // The page opens at its newest line, at the bottom.
                .defaultScrollAnchor(.bottom)
                .modifier(ShortLogAtTop())
            }
        }
        .stopBarPage(actions, background: .background)
        .navigationTitle("Log")
        .navigationBarTitleDisplayMode(.inline)
        .toolbar {
            ToolbarItem(placement: .primaryAction) {
                ShareLink(item: text)
            }
        }
        .onAppear { LogFile.write("[screen] Log opened") }
        .onDisappear { LogFile.write("[screen] Log closed") }
    }
}

/// From iOS 18, a log shorter than its page starts at the top of the page, as
/// the Windows app's log does, while the page still opens at its newest line.
/// It's Apple's own example for `defaultScrollAnchor(_:for:)`. iOS 17 has no
/// anchor for the alignment alone, so there a short log is at the foot.
private struct ShortLogAtTop: ViewModifier {
    func body(content: Content) -> some View {
        if #available(iOS 18.0, *) {
            content.defaultScrollAnchor(.topLeading, for: .alignment)
        } else {
            content
        }
    }
}

private extension View {
    /// Stop's bar over the foot of the screen, while a toy is ready. Turn Off
    /// is in it too, for a toy that can be told to turn off. From iOS 26
    /// it's a bar on the main screen's stack with no background, as Ammy's
    /// bar has none, and the rows blur as they pass behind Stop. Before iOS 26
    /// each page of the stack has one, on `background`, the page's own, so
    /// nothing shows through around it.
    func stopBar<Background: ShapeStyle>(_ actions: BarActions?, background: Background, height: Binding<CGFloat>? = nil) -> some View {
        modifier(StopBar(actions: actions, background: background, height: height))
    }

    /// Stop at the foot of a page of the main screen's stack. From iOS 26 the
    /// bar is the stack's, and the page gets the bar's room from `BarRoom`.
    /// Before iOS 26 the page has a bar of its own.
    func stopBarPage<Background: ShapeStyle>(_ actions: BarActions?, background: Background) -> some View {
        modifier(StopBarPage(actions: actions, background: background))
    }
}

private struct StopBarPage<Background: ShapeStyle>: ViewModifier {
    let actions: BarActions?
    let background: Background
    @Environment(\.stopBarRoom) private var room

    func body(content: Content) -> some View {
        if #available(iOS 26.0, *) {
            content
                // Rows and the log's lines blur and fade as they pass behind
                // Stop, as rows do behind Ammy's buttons and text behind the
                // wide button of iOS's own welcome pages. iOS 27's automatic
                // style doesn't blur them. In iOS 27.2 it drew nothing behind
                // a glass Stop (the bar lab, run 51295478009).
                .scrollEdgeEffectStyle(.soft, for: .bottom)
                .overlay {
                    BarRoom(height: room)
                        .frame(width: 0, height: 0)
                }
        } else {
            content.stopBar(actions, background: background)
        }
    }
}

extension EnvironmentValues {
    /// The room Stop's bar takes at the foot of each page of the main
    /// screen's stack, from iOS 26: Stop's height while it shows, and 0
    /// while it doesn't.
    @Entry var stopBarRoom: CGFloat = 0
}

private struct StopBar<Background: ShapeStyle>: ViewModifier {
    let actions: BarActions?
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
                if let actions {
                    BarButtons(actions: actions)
                        .modifier(StopPlacement(bottomSafeArea: bottomSafeArea))
                        .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { height?.wrappedValue = $0 }
                }
            }
        } else {
            content.safeAreaInset(edge: .bottom) {
                if let actions {
                    BarButtons(actions: actions)
                        .modifier(StopPlacement(bottomSafeArea: bottomSafeArea))
                        // On an iPhone's side the buttons are narrower than
                        // the page, and the rows pass behind the whole bar.
                        .frame(maxWidth: .infinity)
                        .background(background)
                }
            }
        }
    }
}

/// The main screen's navigation stack, with Stop over the foot of the screen
/// while a toy is ready, so it stays on screen while the list scrolls. From
/// iOS 26 Stop is a bar on the stack, which stays where it is while the log's
/// page slides in over the list. It went there for the large title, which a
/// `safeAreaBar` on the list made jump as it collapsed (Ammy's HISTORY.md,
/// Nov 2, 2026). The list has had no title since Dec 30, 2026.
/// The stack's bar doesn't give its room to the pages inside
/// the stack (FB23732628), so each page gets the bar's height in UIKit's own
/// safe area, from `BarRoom`, as Ammy's main screen does. The list takes it
/// as it takes the home indicator's, and the list's usual room below the
/// last row comes on top of that. iOS receives the room too, and rests
/// Picture in Picture above it. Until Dec 23, 2026, the list had the bar's
/// height as `safeAreaPadding`, which changes SwiftUI's layout and not
/// UIKit's safe area, so Picture in Picture could cover Stop, as it covered
/// Ammy's bar (Ammy's HISTORY.md, Nov 18, 2026). Before iOS 26 the bar is the
/// list's, from `stopBar`.
private struct StopBarStack: ViewModifier {
    let actions: BarActions?
    /// Stop's height, measured while it shows.
    @State private var barHeight: CGFloat = 0

    func body(content: Content) -> some View {
        let stack = NavigationStack {
            content.stopBarPage(actions, background: Color(.systemGroupedBackground))
        }
        if #available(iOS 26.0, *) {
            stack
                .stopBar(actions, background: Color(.systemGroupedBackground), height: $barHeight)
                .environment(\.stopBarRoom, actions == nil ? 0 : barHeight)
        } else {
            stack
        }
    }
}

/// Gives the page it is in the bar's room as UIKit safe area, on the view
/// controller the navigation controller holds for the page. iOS rests Picture
/// in Picture 10 pt above the bottom safe area an app's page reports to
/// SpringBoard, and room that SwiftUI reserves by itself (safeAreaBar,
/// safeAreaInset, safeAreaPadding) never reaches UIKit. It is Ammy's
/// `BarRoom`, in Ammy's `AmmyApp.swift`, and a fix to one goes to the other.
/// Each page of the main screen's stack has one, from `stopBarPage`.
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

extension View {
    /// Touch and hold offers Copy, which takes the row's whole text (HIG,
    /// Labels). It's Ammy's `copyMenu`, a menu rather than `.textSelection`,
    /// which picks only the word under the finger.
    func copyMenu(_ text: String, for part: String) -> some View {
        contextMenu {
            Button("Copy", systemImage: "document.on.document") {
                UIPasteboard.general.string = text
                LogFile.write("[screen] Copy pressed for \(part)")
            }
        }
    }
}

extension Bundle {
    /// The version, as the Version row shows it: the date of the commit CI
    /// built, with the dev label, such as "2026.12.23-dev" (build-ipa.yml).
    /// A day's later releases have their number after the date. It's Ammy's
    /// `displayVersion`.
    var displayVersion: String {
        infoDictionary?["CFBundleShortVersionString"] as? String ?? "?"
    }
}
