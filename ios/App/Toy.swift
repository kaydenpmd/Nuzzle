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
    private let clock = DateFormatter(fixedFormat: "HH:mm:ss.SSS")

    var text: String { lines.joined(separator: "\n") }

    func add(_ text: String) {
        let now = Date()
        lines.append("\(clock.string(from: now))  \(text)")
        if lines.count > limit {
            lines.removeFirst(lines.count - limit)
        }
        LogFile.write(text, at: now)
    }
}

/// How long the phone has been awake since it last started, in seconds. It is
/// the clock Toy.cs times patterns by, and a change to the phone's time
/// doesn't move it.
private func uptime() -> TimeInterval {
    ProcessInfo.processInfo.systemUptime
}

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

/// One Lovense toy: finding it, connecting, and keeping it at the levels the
/// screen asks for.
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

    /// What the sliders ask for, 0...20 per motor, before any pattern.
    /// Always two entries; a one-motor toy uses the first.
    @Published private(set) var base = [0, 0]
    @Published var linked = true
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

    var motorCount: Int { Lovense.motorCount(model: model) }
    var isRunning: Bool { base.contains { $0 > 0 } }

    var displayName: String {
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
    /// The level last written to each motor. Nil means "unknown, send it".
    private var sent: [Int?] = [nil, nil]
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
        } else {
            central = CBCentralManager(delegate: self, queue: nil)
        }
    }

    // MARK: What the screen can ask for

    func setLevel(_ level: Int, motor: Int) {
        // Only a toy that is ready can be given a level. Without this, a
        // slider still being dragged at the moment the connection drops would
        // leave its level behind, and the toy would start by itself when it
        // came back.
        guard link == .ready else { return }
        let level = Lovense.clamp(level)
        if linked || motorCount == 1 {
            base = [level, level]
        } else if base.indices.contains(motor) {
            base[motor] = level
        }
    }

    /// Everything to zero, written now rather than on the next tick.
    func stop() {
        base = [0, 0]
        pump()
    }

    func powerOff() {
        stop()
        send(Lovense.powerOff)
    }

    // MARK: Keeping the toy at the asked-for levels

    /// Runs ten times a second while connected. Works out what each motor
    /// should be doing right now and writes only what changed, which is also
    /// what keeps a dragged slider from flooding the toy with commands.
    private func pump() {
        guard link == .ready else { return }
        let strength = pattern.strength(at: uptime() - patternStart, period: period)
        if motorCount == 1 {
            let want = VibePattern.level(base: base[0], strength: strength)
            if sent[0] != want, send(Lovense.vibrateAll(want)) {
                sent[0] = want
            }
        } else {
            for motor in 0..<2 {
                let want = VibePattern.level(base: base[motor], strength: strength)
                if sent[motor] != want, send(Lovense.vibrate(motor: motor + 1, want)) {
                    sent[motor] = want
                }
            }
        }
    }

    @discardableResult
    private func send(_ command: String) -> Bool {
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
        log.add("Searching")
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
        sent = [nil, nil]
        identifyTries = 0
        base = [0, 0]
        battery = nil
        model = ""
        firmware = ""
        bluetoothName = ""
    }

    private func abandon(_ reason: String) {
        log.add(reason)
        if let peripheral {
            central.cancelPeripheralConnection(peripheral)
        }
        reset()
        search()
    }

    /// Asks the toy what it is, up to five times half a second apart, the
    /// same schedule Buttplug uses. A toy that never answers is still usable.
    private func identify() {
        guard link != .ready, peripheral != nil else { return }
        guard identifyTries < 5 else {
            model = Lovense.model(fromBluetoothName: bluetoothName) ?? ""
            let guess = model.isEmpty ? "a one-motor toy" : "model " + model
            log.add("No DeviceType answer. Treating it as " + guess)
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
        sent = [nil, nil]
        startTimers()
        send(Lovense.battery)
    }

    private func handle(_ message: String) {
        log.add("← \(message)")
        switch Lovense.parse(message) {
        case .deviceType(let model, let firmware):
            if self.model != model {
                self.model = model
                sent = [nil, nil]
            }
            self.firmware = firmware
            becomeReady()
        case .battery(let level):
            if level == 0, battery == nil {
                // The owner's Edge 2 answered 0 first each time it had been
                // switched off and on, and a real reading a minute later
                // (29 Nov 2026). Not shown, and asked again soon. The timer
                // then goes on once a minute from there.
                batteryTimer?.fireDate = Date(timeIntervalSinceNow: 5)
            } else {
                battery = level
            }
        case .powerOff:
            // The toy is turning off. Windows hadn't noticed one 8.75 seconds
            // after the app's own PowerOff; (29 Nov 2026), so the connection
            // ends here, as it does on Windows.
            abandon("Turned off")
        case .ok, .error, .other:
            break
        }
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
        log.add("Found \(name)")
        central.connect(peripheral, options: nil)

        // connect() never times out on its own.
        let session = self.session
        DispatchQueue.main.asyncAfter(deadline: .now() + 15) { [weak self] in
            guard let self, self.session == session, self.link != .ready else { return }
            self.abandon("No answer from \(name) after 15 seconds")
        }
    }

    func centralManager(_ central: CBCentralManager, didConnect peripheral: CBPeripheral) {
        guard peripheral === self.peripheral else { return }
        log.add("Connected")
        peripheral.delegate = self
        peripheral.discoverServices(nil)
    }

    func centralManager(_ central: CBCentralManager, didFailToConnect peripheral: CBPeripheral, error: Error?) {
        guard peripheral === self.peripheral else { return }
        abandon("Couldn't connect: \(error?.localizedDescription ?? "no reason given")")
    }

    func centralManager(_ central: CBCentralManager, didDisconnectPeripheral peripheral: CBPeripheral, error: Error?) {
        guard peripheral === self.peripheral else { return }
        log.add("Disconnected" + (error.map { ": \($0.localizedDescription)" } ?? ""))
        reset()
        search()
    }
}

// MARK: - The toy

extension Toy: CBPeripheralDelegate {

    func peripheral(_ peripheral: CBPeripheral, didDiscoverServices error: Error?) {
        guard peripheral === self.peripheral else { return }
        if let error {
            abandon("Couldn't connect: \(error.localizedDescription)")
            return
        }
        let services = peripheral.services ?? []
        log.add("Services: " + services.map { $0.uuid.uuidString }.joined(separator: ", "))
        guard !services.isEmpty else {
            abandon("The toy offered no services")
            return
        }
        // If none of them is a known Lovense service, look inside all of
        // them: the write-and-notify pair is recognisable on its own.
        let known = services.filter { Lovense.isLovenseService($0.uuid.uuidString) }
        for service in (known.isEmpty ? services : known) {
            peripheral.discoverCharacteristics(nil, for: service)
        }
    }

    func peripheral(_ peripheral: CBPeripheral, didDiscoverCharacteristicsFor service: CBService, error: Error?) {
        guard peripheral === self.peripheral, tx == nil else { return }
        if let error {
            log.add("Couldn't read the characteristics of service \(service.uuid.uuidString): \(error.localizedDescription)")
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
            log.add("Couldn't listen for replies: \(error.localizedDescription)")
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

/// With `-demo` the app has a ready Edge from the moment it opens, for
/// pictures from a simulator, which has no Bluetooth. Nothing here touches
/// Core Bluetooth, and what would go to the toy goes to the log only. The
/// pretend toy answers DeviceType; as the owner's Edge 2 did, and the first
/// Battery; with 85. Nothing answers after that, so Turn Toy Off writes
/// PowerOff; and the pretend toy stays ready. The Windows app's DemoRadio
/// pretends more, with a toy that is found, connects and answers. Without
/// `-demo` none of this runs.
extension Toy {
    static let isDemo = ProcessInfo.processInfo.arguments.contains("-demo")

    private func startDemo() {
        log.add("A pretend LVS-Edge, with no Bluetooth")
        bluetoothName = "LVS-Edge"
        // The two answers go through the same code as a real toy's. The
        // address is the one DemoRadio gives.
        handle("P:243:0082059AD3BD")
        handle("85")
    }

    private func sendToDemo(_ command: String) -> Bool {
        log.add("→ \(command)")
        return true
    }
}
