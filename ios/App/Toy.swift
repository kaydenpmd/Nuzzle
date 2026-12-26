import Combine
import CoreBluetooth
import Foundation

/// A rolling record of what was sent and received. Each line also goes to the
/// log file (LogFile.swift), which keeps them all.
///
/// Kept apart from `Toy` on purpose: a pattern writes up to twenty lines a
/// second, and as its own object that redraws the log screen and nothing else.
final class ToyLog: ObservableObject {
    @Published private(set) var lines: [String] = []

    private let limit = 200
    /// The time to the second, as the Windows app's log and Issun's show it.
    /// The file's lines have the date and the milliseconds, from `LogFile`.
    private let clock = DateFormatter(fixedFormat: "HH:mm:ss")

    var text: String { lines.joined(separator: "\n") }

    /// Log sharing gets `shared`, the words the call gives for the line, and
    /// nothing else of it (LogFile.swift).
    func add(_ text: String, shared: LogMessage? = nil) {
        let now = Date()
        lines.append("\(clock.string(from: now))  \(text)")
        if lines.count > limit {
            lines.removeFirst(lines.count - limit)
        }
        LogFile.write(text, shared: shared, at: now)
    }
}

/// How long the phone has been awake since it last started, in seconds. It is
/// the clock Toy.cs times patterns by, and a change to the phone's time
/// doesn't move it.
private func uptime() -> TimeInterval {
    ProcessInfo.processInfo.systemUptime
}

/// A move due within a nanosecond is due, as in the model (SLACK in
/// checks/model/toy.py). Its times are sums of fractions of a second, which a
/// binary fraction only comes close to.
private let slack = 1e-9

/// What is waiting to be written to the toy, oldest first. Outbox.cs is the
/// same queue on Windows.
///
/// A level that hasn't gone out yet is replaced by the newer one for the same
/// motor, so a slow link falls behind by one write and no more.
private struct Outbox {
    private var queue: [String] = []

    var isEmpty: Bool { queue.isEmpty }

    mutating func add(_ command: String) {
        if let motor = Outbox.motor(of: command),
           let index = queue.firstIndex(where: { Outbox.motor(of: $0) == motor }) {
            queue[index] = command
        } else {
            queue.append(command)
        }
    }

    mutating func take() -> String? {
        queue.isEmpty ? nil : queue.removeFirst()
    }

    mutating func clear() {
        queue.removeAll()
    }

    /// "Vibrate1" for "Vibrate1:12;". Nil for anything that isn't a level.
    static func motor(of command: String) -> String? {
        command.hasPrefix("Vibrate") ? String(command.prefix { $0 != ":" }) : nil
    }
}

/// One toy: finding it, connecting, and keeping it at the levels the screen
/// asks for.
///
/// A toy comes one of two ways, as in the model (checks/model/toy.py). A
/// Lovense toy is found by Bluetooth and asked what it is, and Lovense.swift
/// says what it can do and writes its commands. A described toy says what it
/// can do itself, and its levels go out as numbers. So far only the demo's
/// pretend toys are described.
///
/// Everything here runs on the main thread. The central manager is created
/// with a nil queue, which means its callbacks arrive there too.
final class Toy: NSObject, ObservableObject {

    enum Link: Equatable {
        case bluetoothOff
        case notAllowed
        case unsupported
        case searching
        case connecting(String)
        case ready
    }

    @Published private(set) var link: Link = .searching
    @Published private(set) var bluetoothName = ""
    /// The toy's own model code, e.g. "P" for an Edge. Empty until it answers.
    @Published private(set) var model = ""
    @Published private(set) var firmware = ""
    @Published private(set) var battery: Int?
    /// The name a described toy goes by. Empty for a Lovense toy.
    @Published private(set) var name = ""

    /// What the toy can do. Empty until it is known.
    @Published private(set) var features: [Feature] = []
    /// The controls the screen gives those features, as `linked` has them
    /// (Features.controls).
    @Published private(set) var controls: [Control] = []
    /// Where each part's control is, one entry per feature: a slider's
    /// position, or 1 and 0 for a switch. Before any pattern.
    @Published private(set) var base: [Int] = []
    /// Which rotations go the other way.
    @Published private(set) var reversed: [Bool] = []
    /// The Linked Motors switch. Turning it on or off changes the controls
    /// and nothing in the toy.
    @Published var linked = true {
        didSet {
            guard linked != oldValue else { return }
            controls = Features.controls(features, linked: linked)
        }
    }
    /// Strokes per minute. 0 is not stroking.
    @Published private(set) var speed = 0
    /// Where strokes turn, as percentages of the stroker's range.
    @Published private(set) var top = 100
    @Published private(set) var bottom = 0
    @Published var pattern: VibePattern = .steady {
        didSet { patternStart = uptime() }
    }
    /// Seconds per pattern cycle. The pattern keeps its place in the cycle
    /// and goes on at the new speed. Without this, moving the Cycle slider
    /// jumped it to another place in the cycle at every step.
    @Published var period: Double = 2 {
        didSet {
            guard period != oldValue else { return }
            let now = uptime()
            patternStart = now - (now - patternStart) * period / oldValue
        }
    }

    let log = ToyLog()

    var isRunning: Bool { speed > 0 || base.contains { $0 > 0 } }

    /// Patterns move the vibration motors and nothing else.
    var hasPatterns: Bool { !motors.isEmpty }

    /// Only a Lovense toy can be told to turn off.
    var canPowerOff: Bool { link == .ready && !described }

    var displayName: String {
        if !name.isEmpty { return name }
        if let known = Lovense.friendlyName(model: model) { return "Lovense \(known)" }
        return bluetoothName.isEmpty ? "Toy" : bluetoothName
    }

    private var central: CBCentralManager!
    private var peripheral: CBPeripheral?
    private var tx: CBCharacteristic?
    private var rx: CBCharacteristic?

    /// Replies can arrive split across notifications, so they collect here
    /// until a semicolon closes one.
    private var incoming = ""
    /// True when the toy said what it can do, rather than Lovense.swift.
    private var described = false
    /// The parts the pump keeps at a level, the vibration motors among them,
    /// which Linked Motors and the patterns move, and the part the Stroke
    /// section drives.
    private var leveled: [Int] = []
    private var motors: [Int] = []
    private var stroke: Int?
    /// The value last sent to each part. Nil means "unknown, send it".
    private var sent: [Int?] = []
    /// When the move under way ends, on `uptime()`, and whether it went to
    /// the top.
    private var strokeEnd: TimeInterval?
    private var strokeUp = false
    private var patternStart = uptime()
    private var pumpTimer: Timer?
    private var batteryTimer: Timer?
    private var identifyTries = 0
    /// The next DeviceType try. One at a time, as Toy.cs keeps one time for it.
    private var identifyWork: DispatchWorkItem?
    private var outbox = Outbox()
    /// Set while writes wait in the outbox for room in Core Bluetooth.
    private var waitingForRoom = false
    /// Goes up every time a connection is dropped or given up on, so a delayed
    /// block can tell it belongs to a connection that no longer exists.
    private var session = 0

    override init() {
        super.init()
        // The demo has no Bluetooth at all (the extension at the end of this
        // file).
        if Toy.isDemo {
            startDemo()
        } else if CBCentralManager.authorization == .notDetermined {
            // The first time Nuzzle opens, iOS's question about Bluetooth,
            // which comes with the central manager, waits for the answer to
            // the App Analytics page's.
            Task { @MainActor in
                await LogSharing.answered()
                central = CBCentralManager(delegate: self, queue: nil)
            }
        } else {
            central = CBCentralManager(delegate: self, queue: nil)
        }
    }

    // MARK: What the screen can ask for

    /// Where a control stands: a slider's position, or 1 for a switch that is
    /// on and 0 for one that is off. SwiftUI can still ask about a control of
    /// a toy that has just gone, so a part that no longer exists stands at 0.
    func position(of control: Control) -> Int {
        switch control.role {
        case .linked: return linked ? 1 : 0
        case .reverse: return reversed.indices.contains(control.feature) && reversed[control.feature] ? 1 : 0
        case .speed: return speed
        case .top: return top
        case .bottom: return bottom
        case .level where linked && motors.contains(control.feature): return linkedLevel(control.feature)
        case .level, .toggle: return base.indices.contains(control.feature) ? base[control.feature] : 0
        }
    }

    /// Where the one slider for linked motors stands, in the steps of motor
    /// `index`: at that motor's level while the others are at the same share
    /// of their ranges, as moving the slider leaves them. After `linked` is
    /// turned on they may not be, and until the slider is moved it stands at
    /// the strongest motor's level.
    private func linkedLevel(_ index: Int) -> Int {
        let most = Features.steps(features[index])
        if motors.allSatisfy({ base[$0] == Features.scale(base[index], wide: Features.steps(features[$0]), narrow: most) }) {
            return base[index]
        }
        return motors.map { Features.scale(base[$0], wide: most, narrow: Features.steps(features[$0])) }.max() ?? 0
    }

    /// Moves a control: a slider to `position`, a switch on for 1 and off
    /// for 0.
    func setPosition(_ position: Int, of control: Control) {
        switch control.role {
        case .linked: linked = position > 0
        case .reverse: setReversed(position > 0, index: control.feature)
        case .speed: setSpeed(position)
        case .top: setTop(position)
        case .bottom: setBottom(position)
        case .level, .toggle: setLevel(position, index: control.feature)
        }
    }

    /// Moves the slider or switch of part `index`. With Linked Motors on, a
    /// vibration motor takes the others with it, each to the same share of
    /// its own range.
    func setLevel(_ position: Int, index: Int) {
        // Only a toy that is ready can be given a level. Without this, a
        // slider still being dragged at the moment the connection drops would
        // leave its level behind, and the toy would start by itself when it
        // came back.
        guard link == .ready, leveled.contains(index) else { return }
        let feature = features[index]
        let most = Features.steps(feature)
        let position = max(0, min(most, position))
        if motors.contains(index) && linked {
            // A two-way binding can send back the position its slider already
            // shows. That is no move, so motors at different levels stay there.
            if position == linkedLevel(index) { return }
            for other in motors {
                base[other] = Features.scale(position, wide: Features.steps(features[other]), narrow: most)
            }
        } else {
            base[index] = position
        }
    }

    func setReversed(_ on: Bool, index: Int) {
        guard link == .ready, leveled.contains(index), features[index].turnsEitherWay else { return }
        reversed[index] = on
    }

    func setSpeed(_ strokes: Int) {
        guard link == .ready, stroke != nil else { return }
        speed = max(0, min(Features.mostSpeed, strokes))
    }

    /// Top stays above Bottom.
    func setTop(_ percent: Int) {
        guard link == .ready, stroke != nil else { return }
        top = max(bottom + 1, min(100, percent))
    }

    /// Bottom stays below Top.
    func setBottom(_ percent: Int) {
        guard link == .ready, stroke != nil else { return }
        bottom = max(0, min(top - 1, percent))
    }

    /// Every level to zero, every switch off and any stroking over, all
    /// written now rather than on the next tick.
    func stop() {
        base = Array(repeating: 0, count: features.count)
        speed = 0
        pump()
    }

    func powerOff() {
        stop()
        send(Lovense.powerOff)
    }

    // MARK: Keeping the toy at the asked-for levels

    /// Runs ten times a second while connected. Works out what each part
    /// should be doing right now and sends only what changed, which is also
    /// what keeps a dragged slider from flooding the toy with commands. A
    /// pattern moves the vibration motors and nothing else.
    private func pump() {
        guard link == .ready else { return }
        let now = uptime()
        let strength = pattern.strength(at: now - patternStart, period: period)
        for index in leveled {
            let feature = features[index]
            var want = Features.value(feature, position: base[index], reversed: reversed[index])
            if motors.contains(index) {
                want = VibePattern.level(base: want, strength: strength)
            }
            if sent[index] != want, sendValue(index, want, milliseconds: 0) {
                sent[index] = want
            }
        }
        strokeOn(now)
    }

    /// Sends a stroker its next move when the one under way ends: to Top,
    /// then to Bottom, and so on, each taking half a stroke. A move ends when
    /// it was planned to, so the strokes keep their speed though the pump
    /// runs only ten times a second. A new Speed, Top or Bottom starts with
    /// the next move. With Speed at 0 no more moves go out, and the move
    /// under way finishes.
    private func strokeOn(_ now: TimeInterval) {
        guard let stroke, speed > 0 else {
            strokeEnd = nil
            return
        }
        if let strokeEnd, now < strokeEnd - slack { return }
        let move = 30.0 / Double(speed)
        // After a long stall the moves start over from now, rather than one
        // going out for every move missed.
        var end = now + move
        if let strokeEnd, strokeEnd + move > now + slack {
            end = strokeEnd + move
        }
        let up = !strokeUp
        let target = Features.percentValue(features[stroke], percent: up ? top : bottom)
        if sendValue(stroke, target, milliseconds: Int(((end - now) * 1000).rounded())) {
            strokeUp = up
            strokeEnd = end
        }
    }

    /// Sends part `index` a value: as a number for a described toy, or as a
    /// Lovense command.
    private func sendValue(_ index: Int, _ value: Int, milliseconds: Int) -> Bool {
        if described {
            // Only the demo's pretend toys are described so far, and what
            // would go to the toy goes to the log only.
            let took = milliseconds > 0 ? " in \(milliseconds) ms" : ""
            log.add("→ Feature \(index): \(features[index].kind) \(value)\(took)")
            return true
        }
        // A Lovense toy's parts are its motors and nothing else.
        guard let motor = motors.firstIndex(of: index) else { return false }
        return motors.count == 1 ? send(Lovense.vibrateAll(value)) : send(Lovense.vibrate(motor: motor + 1, value))
    }

    @discardableResult
    private func send(_ command: String) -> Bool {
        // A described toy isn't spoken to in Lovense's words.
        guard !described else { return false }
        if Toy.isDemo { return sendToDemo(command) }
        guard tx != nil, peripheral?.state == .connected else { return false }
        outbox.add(command)
        log.add("→ \(command)")
        flush()
        return true
    }

    /// Writes what the outbox holds, oldest first, while Core Bluetooth has
    /// room. A write without response that fails says nothing (Apple's page
    /// for writeValue(_:for:type:)), so the rest waits in the outbox until
    /// Core Bluetooth calls peripheralIsReady(toSendWriteWithoutResponse:).
    private func flush() {
        guard let peripheral, let tx, peripheral.state == .connected else { return }
        // Lovense's characteristic takes both kinds of write. Buttplug writes
        // without a response, so this does too where the toy offers it.
        let withoutResponse = tx.properties.contains(.writeWithoutResponse)
        while !withoutResponse || peripheral.canSendWriteWithoutResponse, let command = outbox.take() {
            peripheral.writeValue(Data(command.utf8), for: tx, type: withoutResponse ? .withoutResponse : .withResponse)
        }
        let full = !outbox.isEmpty
        if full != waitingForRoom {
            waitingForRoom = full
            log.add(full ? "Core Bluetooth is full. Writes wait for room" : "Core Bluetooth has room again")
        }
    }

    private func startTimers() {
        stopTimers()
        // .common, not the default mode: a default-mode timer stops firing
        // while a finger is dragging a slider, which is exactly when the
        // levels are changing.
        let pumping = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in
            self?.pump()
        }
        RunLoop.main.add(pumping, forMode: .common)
        pumpTimer = pumping

        // Nothing asks a described toy for its battery here: what found the
        // toy reports it.
        guard !described else { return }
        let checking = Timer(timeInterval: 60, repeats: true) { [weak self] _ in
            _ = self?.send(Lovense.battery)
        }
        RunLoop.main.add(checking, forMode: .common)
        batteryTimer = checking
    }

    private func stopTimers() {
        pumpTimer?.invalidate()
        pumpTimer = nil
        batteryTimer?.invalidate()
        batteryTimer = nil
    }

    // MARK: Finding and losing the toy

    private func search() {
        guard central.state == .poweredOn else { return }
        link = .searching
        log.add("Searching", shared: "Searching")
        // No service filter: third-generation toys advertise one of about
        // forty service UUIDs. The name is the simpler thing to match.
        central.scanForPeripherals(withServices: nil, options: nil)
    }

    /// Forgets the current toy. The sliders go to zero so that a reconnect
    /// never starts the toy on its own.
    private func reset() {
        session += 1
        stopTimers()
        outbox.clear()
        waitingForRoom = false
        peripheral?.delegate = nil
        peripheral = nil
        tx = nil
        rx = nil
        incoming = ""
        described = false
        identifyTries = 0
        know([])
        battery = nil
        model = ""
        firmware = ""
        bluetoothName = ""
        name = ""
    }

    /// Takes the toy's features. Every control starts again from zero.
    private func know(_ features: [Feature]) {
        self.features = features
        controls = Features.controls(features, linked: linked)
        base = Array(repeating: 0, count: features.count)
        reversed = Array(repeating: false, count: features.count)
        sent = Array(repeating: nil, count: features.count)
        speed = 0
        strokeEnd = nil
        strokeUp = false
        leveled = Features.controls(features, linked: false).filter { $0.role == .level || $0.role == .toggle }.map(\.feature)
        motors = leveled.filter { features[$0].kind == "vibrate" }
        stroke = Features.strokeFeature(features)
    }

    /// Ends the connection and searches again. `shared` is what log sharing
    /// gets of the reason, without the toy's Bluetooth name.
    private func abandon(_ reason: String, shared: LogMessage) {
        log.add(reason, shared: shared)
        if let peripheral {
            central.cancelPeripheralConnection(peripheral)
        }
        reset()
        search()
    }

    /// The toy's model in a shared line: its name from Lovense.swift's list,
    /// never the code the toy sent, which could be anything.
    private static func sharedModel(_ model: String) -> LogMessage {
        guard let name = Lovense.friendlyName(model: model) else { return "a model Nuzzle doesn't know" }
        return "a Lovense \(name, privacy: .public)"
    }

    /// Asks the toy what it is, up to five times half a second apart, the
    /// same schedule Buttplug uses. A toy that never answers is still usable.
    private func identify() {
        guard link != .ready, peripheral != nil else { return }
        guard identifyTries < 5 else {
            model = Lovense.model(fromBluetoothName: bluetoothName) ?? ""
            know(Lovense.features(model: model))
            let guess = model.isEmpty ? "a one-motor toy" : "model " + model
            let shared: LogMessage = model.isEmpty ? "a one-motor toy" : Self.sharedModel(model)
            log.add("No DeviceType answer. Treating it as " + guess, shared: "No DeviceType answer. Treating it as \(shared)")
            becomeReady()
            return
        }
        identifyTries += 1
        send(Lovense.deviceType)
        identifyWork?.cancel()
        let session = self.session
        let next = DispatchWorkItem { [weak self] in
            guard let self, self.session == session else { return }
            self.identify()
        }
        identifyWork = next
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.5, execute: next)
    }

    private func becomeReady() {
        guard link != .ready else { return }
        link = .ready
        sent = Array(repeating: nil, count: features.count)
        startTimers()
        // A described toy isn't asked: send refuses it.
        send(Lovense.battery)
    }

    private func handle(_ message: String) {
        let reply = Lovense.parse(message)
        // Of what the toy says, log sharing gets its model alone.
        if case .deviceType(let model, _) = reply {
            log.add("← \(message)", shared: "The toy is \(Self.sharedModel(model))")
        } else {
            log.add("← \(message)")
        }
        switch reply {
        case .deviceType(let model, let firmware):
            // A toy that turns out to be another model than the one guessed
            // from its name starts again from zero.
            if self.model != model {
                self.model = model
                know(Lovense.features(model: model))
            }
            self.firmware = firmware
            becomeReady()
        case .battery(let level):
            batteryReading(level)
        case .powerOff:
            // The toy is turning off. Windows hadn't noticed one 8.75 seconds
            // after the app's own PowerOff; (Nov 29, 2026), so the connection
            // ends here, as it does on Windows.
            abandon("Turned off", shared: "Turned off")
        case .ok, .error, .other:
            break
        }
    }

    private func batteryReading(_ level: Int) {
        if level == 0, battery == nil {
            // Not measured yet, so not shown. The Edge 2 answered 0
            // first each time it had been switched off and on, and a real
            // reading a minute later (Nov 29, 2026). A Lovense toy is asked
            // again soon, and the timer then goes on once a minute from
            // there. A described toy has no timer here.
            batteryTimer?.fireDate = Date(timeIntervalSinceNow: 5)
        } else {
            battery = level
        }
    }

    /// A toy that says what it can do, rather than being asked as a Lovense
    /// toy is: the model's "described" event. Only the demo's pretend toys
    /// come this way so far.
    private func describe(_ name: String, _ features: [Feature]) {
        guard link != .ready else { return }
        described = true
        self.name = name
        know(features)
        log.add("\(name): \(Features.described(features))")
        becomeReady()
    }
}

// MARK: - The phone's Bluetooth

extension Toy: CBCentralManagerDelegate {

    func centralManagerDidUpdateState(_ central: CBCentralManager) {
        reset()
        switch central.state {
        case .poweredOn:
            search()
        case .poweredOff:
            link = .bluetoothOff
        case .unauthorized:
            link = .notAllowed
        case .unsupported:
            link = .unsupported
        case .resetting, .unknown:
            link = .searching
        @unknown default:
            link = .searching
        }
    }

    func centralManager(_ central: CBCentralManager, didDiscover peripheral: CBPeripheral,
                        advertisementData: [String: Any], rssi RSSI: NSNumber) {
        guard self.peripheral == nil else { return }
        let advertised = advertisementData[CBAdvertisementDataLocalNameKey] as? String
        guard let name = advertised ?? peripheral.name, Lovense.isLovenseName(name) else { return }

        central.stopScan()
        // Held in a property because Core Bluetooth doesn't keep the
        // peripheral alive itself; let it go and the connection never lands.
        self.peripheral = peripheral
        bluetoothName = name
        link = .connecting(name)
        log.add("Found \(name)", shared: "Found a toy")
        central.connect(peripheral, options: nil)

        // connect() never times out on its own.
        let session = self.session
        DispatchQueue.main.asyncAfter(deadline: .now() + 15) { [weak self] in
            guard let self, self.session == session, self.link != .ready else { return }
            self.abandon("No answer from \(name) after 15 seconds", shared: "No answer from the toy after 15 seconds")
        }
    }

    func centralManager(_ central: CBCentralManager, didConnect peripheral: CBPeripheral) {
        guard peripheral === self.peripheral else { return }
        log.add("Connected", shared: "Connected")
        peripheral.delegate = self
        peripheral.discoverServices(nil)
    }

    func centralManager(_ central: CBCentralManager, didFailToConnect peripheral: CBPeripheral, error: Error?) {
        guard peripheral === self.peripheral else { return }
        let shared: LogMessage = error.map { "Couldn't connect: \($0)" } ?? "Couldn't connect: no reason given"
        abandon("Couldn't connect: \(error?.localizedDescription ?? "no reason given")", shared: shared)
    }

    func centralManager(_ central: CBCentralManager, didDisconnectPeripheral peripheral: CBPeripheral, error: Error?) {
        guard peripheral === self.peripheral else { return }
        let shared: LogMessage = error.map { "Disconnected: \($0)" } ?? "Disconnected"
        log.add("Disconnected" + (error.map { ": \($0.localizedDescription)" } ?? ""), shared: shared)
        reset()
        search()
    }
}

// MARK: - The toy

extension Toy: CBPeripheralDelegate {

    func peripheral(_ peripheral: CBPeripheral, didDiscoverServices error: Error?) {
        guard peripheral === self.peripheral else { return }
        if let error {
            abandon("Couldn't connect: \(error.localizedDescription)", shared: "Couldn't connect: \(error)")
            return
        }
        let services = peripheral.services ?? []
        log.add("Services: " + services.map { $0.uuid.uuidString }.joined(separator: ", "))
        guard !services.isEmpty else {
            abandon("The toy offered no services", shared: "The toy offered no services")
            return
        }
        // If none of them is a known Lovense service, look inside all of
        // them: the write-and-notify pair is recognizable on its own.
        let known = services.filter { Lovense.isLovenseService($0.uuid.uuidString) }
        for service in (known.isEmpty ? services : known) {
            peripheral.discoverCharacteristics(nil, for: service)
        }
    }

    func peripheral(_ peripheral: CBPeripheral, didDiscoverCharacteristicsFor service: CBService, error: Error?) {
        guard peripheral === self.peripheral, tx == nil else { return }
        if let error {
            log.add("Couldn't read the characteristics of service \(service.uuid.uuidString): \(error.localizedDescription)",
                    shared: "Couldn't read the characteristics of a service: \(error)")
            return
        }
        let characteristics = service.characteristics ?? []
        let writable = characteristics.first {
            $0.properties.contains(.writeWithoutResponse) || $0.properties.contains(.write)
        }
        let notifying = characteristics.first { $0.properties.contains(.notify) }
        guard let writable, let notifying else { return }

        tx = writable
        rx = notifying
        log.add("Using service \(service.uuid.uuidString)")
        peripheral.setNotifyValue(true, for: notifying)
    }

    func peripheral(_ peripheral: CBPeripheral, didUpdateNotificationStateFor characteristic: CBCharacteristic, error: Error?) {
        guard peripheral === self.peripheral, characteristic.uuid == rx?.uuid else { return }
        if let error {
            log.add("Couldn't listen for replies: \(error.localizedDescription)", shared: "Couldn't listen for replies: \(error)")
        }
        identifyTries = 0
        identify()
    }

    func peripheralIsReady(toSendWriteWithoutResponse peripheral: CBPeripheral) {
        guard peripheral === self.peripheral else { return }
        flush()
    }

    func peripheral(_ peripheral: CBPeripheral, didUpdateValueFor characteristic: CBCharacteristic, error: Error?) {
        guard peripheral === self.peripheral, characteristic.uuid == rx?.uuid,
              let data = characteristic.value else { return }
        incoming += String(decoding: data, as: UTF8.self)
        while let end = incoming.firstIndex(of: ";") {
            let message = String(incoming[..<end])
            incoming.removeSubrange(...end)
            // The Edge 2 answers each Vibrate command with the command and a
            // second semicolon ("Vibrate1:3;;"). Nothing between the two is a reply.
            if !message.isEmpty {
                handle(message)
            }
        }
        // A reply is a few dozen characters at most. Anything this long
        // without a semicolon is noise.
        if incoming.count > 200 {
            incoming = ""
        }
    }
}

// MARK: - The demo

/// With `-demo` the app has a ready toy from the moment it opens, for
/// pictures from a simulator, which has no Bluetooth. Nothing here touches
/// Core Bluetooth, and what would go to the toy goes to the log only.
///
/// The toy is an Edge, or the one `-demo-toy` names, as `--demo-toy` does on
/// Windows. The Edge and the Hush answer DeviceType; as the Edge 2
/// did, and the first Battery; with 85. Nothing answers after that, so Turn
/// Toy Off writes PowerOff; and the pretend toy stays ready. The others are
/// described toys, with the features Buttplug's config gives the real ones.
/// The Windows app's DemoRadio pretends more, with a toy that is found,
/// connects and answers. Without `-demo` none of this runs.
extension Toy {
    static let isDemo = ProcessInfo.processInfo.arguments.contains("-demo")

    static let demoToy: String = {
        let arguments = ProcessInfo.processInfo.arguments
        guard let index = arguments.firstIndex(of: "-demo-toy"), arguments.indices.contains(index + 1) else { return "edge" }
        return arguments[index + 1]
    }()

    /// The pretend toys that say what they can do: features.py's PRETEND and
    /// DemoRadio.Pretend on Windows, with the features Buttplug's config gives
    /// the real ones (Oct 3, 2026).
    static let pretendToys: KeyValuePairs<String, (name: String, spec: String)> = [
        "nora": ("Lovense Nora", "vibrate:0:20,rotate:-20:20,battery:0:100"),
        "max": ("Lovense Max", "vibrate:0:20,constrict:0:3,battery:0:100"),
        "keon": ("Kiiroo Keon", "hw_position_with_duration:0:99,battery:0:100"),
        "vibsiren": ("JoyHub VibSiren", "vibrate:0:255,vibrate:0:255,oscillate:0:255,temperature:0:1"),
    ]

    /// What a pretend toy says its battery is.
    static let pretendBattery = 85

    private func startDemo() {
        if let pretend = Toy.pretendToys.first(where: { $0.key == Toy.demoToy })?.value {
            log.add("A pretend \(pretend.name), with no Bluetooth")
            let features = Features.parse(pretend.spec)
            describe(pretend.name, features)
            if features.contains(where: { $0.kind == "battery" }) {
                log.add("← Battery \(Toy.pretendBattery)")
                batteryReading(Toy.pretendBattery)
            }
            return
        }
        let hush = Toy.demoToy == "hush"
        bluetoothName = hush ? "LVS-Hush" : "LVS-Edge"
        log.add("A pretend \(bluetoothName), with no Bluetooth")
        // The two answers go through the same code as a real toy's. The
        // address is the one DemoRadio gives.
        handle(hush ? "Z:11:0082059AD3BD" : "P:243:0082059AD3BD")
        handle("\(Toy.pretendBattery)")
    }

    private func sendToDemo(_ command: String) -> Bool {
        log.add("→ \(command)")
        return true
    }
}
