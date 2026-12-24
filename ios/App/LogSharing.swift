import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
#if canImport(Glibc)
import Glibc
#endif
#if canImport(SwiftUI)
import SwiftUI
#endif
#if canImport(UIKit)
import UIKit
#endif

/// Log sharing. The lines the app shares go, with their private values taken
/// out (`LogMessage`), to a second file, the outbox, and from there to
/// logs.kaydenpmd.net, where each log waits until the developer's PC fetches
/// it. Only the outbox is ever sent. The owner asked for it on Dec 22, 2026,
/// for all their apps.
///
/// The design is logs/NOTES.md in the site's repository, kaydenpmd/apps, and
/// what each platform says for it is in the design library,
/// cross-platform/log-sharing/NOTES.md. Ammy, Albums and Nuzzle have the same
/// file, byte for byte, and Ammy's tests/log-sharing tests it. Each app's
/// LogFile.swift has what's its own, in `LogSharing.app`, and decides which
/// lines it shares. A fix to one goes to the others.
///
/// Nothing is written to the outbox or sent before the person says yes on the
/// page that asks whether the app may share its log (`LogSharingPage`). The
/// answer is the setting Share Log with Developer, beside the app's version:
/// in the last section of the main screen in Ammy and Nuzzle
/// (`LogSharingToggle`), and on the app's page in the Settings app in Albums,
/// whose screen has no rows. The app sends when it comes to the front and
/// when it leaves the screen, at most once an hour. A log that doesn't get
/// through waits for the next try, so the app never needs to know whether the
/// developer's PC is on.
enum LogSharing {
    /// What's the app's own.
    struct App: Sendable {
        /// The app's name, as the page and each run's first line say it.
        let name: String
        /// The receiver's address for the app, such as "ammy/ios".
        let address: String
        /// The page's text, the design's words for the app.
        let text: String
        /// Whether the app keeps a number for its copy, which tells two
        /// copies' logs apart. Nuzzle keeps none, so that nobody can put its
        /// logs together into a record of one person.
        let numbersItsCopy: Bool
        /// The outbox's folder. Albums' is its App Group's, so its share
        /// extension adds to the same outbox. It's asked for when the outbox
        /// is first used, because finding Albums' App Group writes log lines.
        let folder: @Sendable () -> URL
        /// The defaults suite where the copy's number and the last try's time
        /// are kept, or nil for the app's own. Albums keeps them in its App
        /// Group's, for its share extension. Asked for when first used, as
        /// `folder` is.
        let defaultsSuite: @Sendable () -> String?
    }

    /// The setting's key in UserDefaults, which the switch Share Log with
    /// Developer shows. It has no value until the person answers the page. The listing's pictures and the tests start the app with
    /// `-ShareLog NO`, so that the page stays away and nothing is sent.
    static let settingKey = "ShareLog"
    /// Where the logs go. The tests point it at a receiver of their own.
    nonisolated(unsafe) static var receiver = "https://logs.kaydenpmd.net"
    /// The most that waits to be sent. Past it the oldest half goes. The
    /// receiver refuses more than 1 MiB.
    static let limit = 1_000_000
    /// The least time between two tries.
    static let interval: TimeInterval = 60 * 60
    /// The least time since the last log that got through, for a try that
    /// Ammy makes from the background after a push goes through. Cloudflare's
    /// free plan takes 1,000 logs a day, and a try every hour would take 24
    /// of them for one phone (logs/NOTES.md).
    static let backgroundInterval: TimeInterval = 6 * 60 * 60
    /// How long a try waits for the receiver.
    static let timeout: TimeInterval = 30
    /// What starts the first line of each run, which the PC names the log by.
    static let runMark = "==== "

    private static let queue = DispatchQueue(label: "log-sharing", qos: .utility)
    /// Where shared lines go.
    static let outbox = app.folder().appendingPathComponent("log-outbox.txt")
    /// What a try sends: the outbox moved aside, after any that didn't get
    /// through. It stays until the receiver has it.
    static let waiting = app.folder().appendingPathComponent("log-waiting.txt")
    private static let lastTryKey = "LogSharingLastTry"
    /// The time of the last log that got through, or of the last yes if it
    /// came later, which Ammy's try after a push counts its 6 hours from.
    private static let lastSentKey = "LogSharingLastSent"
    private static let numberKey = "LogSharingCopy"
    private static let defaults = app.defaultsSuite().flatMap { UserDefaults(suiteName: $0) } ?? .standard

    /// Whether this run's first line is in the outbox. On `queue` only.
    nonisolated(unsafe) private static var runWritten = false
    /// The post of the try under way, which a no stops (`apply`). On `queue`
    /// only.
    nonisolated(unsafe) private static var posting: Task<Int?, Never>?
    /// Whether this process is an app extension, such as Albums' share
    /// extension. An extension can't read the setting, which is in the app's
    /// own defaults, so it adds lines to the outbox whenever the app keeps
    /// one, and never makes, deletes or sends one.
    private static let isExtension = Bundle.main.bundleURL.pathExtension == "appex"

    // MARK: The setting

    /// The person's answer: true to share, false not to, and nil until they
    /// have answered the page.
    static var answer: Bool? {
        // bool(forKey:) also reads the "NO" of a launch argument.
        UserDefaults.standard.object(forKey: settingKey) == nil ? nil : UserDefaults.standard.bool(forKey: settingKey)
    }

    /// Whether shared lines go to the outbox: once the person has said yes.
    /// An app extension writes them whenever the app keeps an outbox, which
    /// it does only while the setting is on (`add`).
    static var isWriting: Bool {
        isExtension || answer == true
    }

    /// Saves the person's answer, from the page or the switch, and puts the
    /// outbox in step. `place` says where they gave it, for the app's log.
    static func setAnswer(_ share: Bool, from place: String) {
        UserDefaults.standard.set(share, forKey: settingKey)
        // The first log then goes when the app leaves the screen, instead of
        // at Ammy's first push after the yes, with two lines in it.
        if share {
            defaults.set(Date(), forKey: lastSentKey)
        }
        LogFile.writeUnshared("[logs] \(share ? "sharing" : "not sharing"), as the person chose \(place)")
        apply()
    }

    /// Puts the outbox in step with the setting: a new one, with this run's
    /// first line, when there's none and shared lines should go to it, and
    /// none at all when they shouldn't. Turning the setting off deletes the
    /// outbox at once, and the log that waits too, and stops a try that is
    /// under way, as Nuzzle's Android app does. LogFile calls this before
    /// its first line, and `setAnswer` after each answer. Albums calls it
    /// each time it comes to the front too, because its switch is in the
    /// Settings app, which may have changed the setting meanwhile.
    static func apply() {
        guard !isExtension else { return }
        let writing = isWriting
        queue.async {
            let manager = FileManager.default
            if writing {
                if !manager.fileExists(atPath: outbox.path) {
                    startOutbox()
                }
            } else {
                posting?.cancel()
                if manager.fileExists(atPath: outbox.path) || manager.fileExists(atPath: waiting.path) {
                    try? manager.removeItem(at: outbox)
                    try? manager.removeItem(at: waiting)
                    LogFile.writeUnshared("[logs] deleted what wasn't sent, because sharing is off")
                }
            }
        }
    }

    // MARK: The outbox

    /// Adds a shared line, already stamped, to the outbox. There's no outbox
    /// while sharing is off, and the line then goes nowhere. That's how
    /// Albums' share extension knows, which can't read the setting.
    static func add(_ line: String) {
        queue.async {
            let descriptor = open(outbox.path, O_WRONLY | O_APPEND)
            guard descriptor >= 0 else { return }
            if !runWritten {
                append(run(), to: descriptor)
                runWritten = true
            }
            append(line + "\n", to: descriptor)
            let size = Int(lseek(descriptor, 0, SEEK_END))
            close(descriptor)
            if size > limit {
                trim(outbox)
                // A line too long for the outbox took the outbox with it. The
                // app starts a new one for the lines after it.
                if !isExtension, isWriting, !FileManager.default.fileExists(atPath: outbox.path) {
                    startOutbox()
                }
            }
        }
    }

    /// The run's first line, without a stamp: "==== Ammy
    /// 2026.12.23-dev-a1b2c3d, copy 0123456789abcdef, iOS 27.2, iPhone14,6,
    /// UTC-06:00". It names the device's model, never its name, and gives the
    /// offset from UTC without the time zone's city. An app extension's run
    /// says "extension" after the copy's number.
    static func run() -> String {
        let system = ProcessInfo.processInfo.operatingSystemVersion
        let patch = system.patchVersion > 0 ? ".\(system.patchVersion)" : ""
        let copy = number.map { ", copy \($0)" } ?? ""
        let process = isExtension ? ", extension" : ""
        let offset = DateFormatter(fixedFormat: "'UTC'xxx").string(from: Date())
        return runMark + "\(app.name) \(versionAndCommit)\(copy)\(process), iOS \(system.majorVersion).\(system.minorVersion)\(patch), \(model), \(offset)\n"
    }

    /// "2026.12.23-dev-a1b2c3d", or "2026.12.23-dev-local" for a build made
    /// outside CI.
    static var versionAndCommit: String {
        let info = Bundle.main.infoDictionary ?? [:]
        let version = info["CFBundleShortVersionString"] as? String ?? "unknown"
        let commit = info["GitCommit"] as? String ?? ""
        return version + "-" + (commit.isEmpty ? "local" : commit)
    }

    /// The device's model, such as "iPhone14,6". In the simulator, the model
    /// it plays.
    static var model: String {
        if let played = ProcessInfo.processInfo.environment["SIMULATOR_MODEL_IDENTIFIER"] {
            return played
        }
        var system = utsname()
        uname(&system)
        return withUnsafeBytes(of: &system.machine) { bytes in
            String(decoding: bytes.prefix { $0 != 0 }, as: UTF8.self)
        }
    }

    /// 16 random hex digits that stand for this copy of the app, made at its
    /// first start and kept. They tell two copies apart and say nothing about
    /// the person or the device. Nil in an app that keeps none.
    static let number: String? = {
        guard app.numbersItsCopy else { return nil }
        if let kept = defaults.string(forKey: numberKey), kept.count == 16 {
            return kept
        }
        let made = String(format: "%016llx", UInt64.random(in: .min ... .max))
        defaults.set(made, forKey: numberKey)
        return made
    }()

    /// A new outbox, with this run's first line in it. On `queue` only.
    private static func startOutbox() {
        try? FileManager.default.createDirectory(at: app.folder(), withIntermediateDirectories: true)
        let descriptor = open(outbox.path, O_WRONLY | O_APPEND | O_CREAT, 0o600)
        guard descriptor >= 0 else { return }
        append(run(), to: descriptor)
        runWritten = true
        close(descriptor)
    }

    /// On `queue` only.
    private static func append(_ text: String, to descriptor: Int32) {
        try? FileHandle(fileDescriptor: descriptor).write(contentsOf: Data(text.utf8))
    }

    /// Drops the oldest half of a file past `limit`, as often as it takes.
    /// The half that stays keeps the first line of the run it starts in. A
    /// line that can't fit under `limit` with that first line takes the file
    /// with it. On `queue` only.
    private static func trim(_ url: URL) {
        guard let data = try? Data(contentsOf: url), data.count > limit else { return }
        var lines = String(decoding: data, as: UTF8.self).split(separator: "\n").map(String.init)
        var size = data.count
        while size > limit, lines.count > 1 {
            // When the oldest half is the run's first line alone, that line
            // would go back in and the file would get no shorter, so the line
            // after it goes too.
            let cut = lines.count / 2 == 1 && isRun(lines[0]) ? 2 : lines.count / 2
            let run = lines[..<cut].last { isRun($0) }
            lines.removeFirst(cut)
            if let run, let first = lines.first, !isRun(first) {
                lines.insert(run, at: 0)
            }
            size = lines.reduce(0) { $0 + $1.utf8.count + 1 }
        }
        guard size <= limit, !lines.isEmpty else {
            try? FileManager.default.removeItem(at: url)
            return
        }
        let trimmed = url.appendingPathExtension("trimmed")
        do {
            try Data((lines.joined(separator: "\n") + "\n").utf8).write(to: trimmed)
            _ = rename(trimmed.path, url.path)
        } catch {
            try? FileManager.default.removeItem(at: trimmed)
        }
    }

    private static func isRun(_ line: some StringProtocol) -> Bool {
        line.hasPrefix(runMark)
    }

    // MARK: Sending

    #if canImport(UIKit)
    /// Sends the log if the person said yes and the last try was an hour ago
    /// or more. The app calls this when it comes to the front and when it
    /// leaves the screen. iOS gives an app a few seconds after it leaves the
    /// screen, which `beginBackgroundTask` asks for. Ammy, which works in the
    /// background for days, also calls it after a push goes through, with
    /// `sinceLastSent` of `backgroundInterval`.
    @available(iOSApplicationExtension, unavailable)
    @MainActor
    static func sendIfDue(sinceLastSent wait: TimeInterval = 0) {
        guard takeTry(sinceLastSent: wait) else { return }
        let hold = BackgroundHold()
        hold.task = UIApplication.shared.beginBackgroundTask(withName: "Log sharing") {
            MainActor.assumeIsolated { hold.end() }
        }
        Task {
            await send()
            // iOS may suspend the app as soon as the hold ends, so the try's
            // line goes into the log first. In Nuzzle's log sharing lab, run
            // 51397475943, an iPhone SE's try left no line in the log.
            await LogFile.waitUntilWritten()
            hold.end()
        }
    }

    /// The few seconds iOS gives a try once the app has left the screen.
    @available(iOSApplicationExtension, unavailable)
    @MainActor
    private final class BackgroundHold {
        var task = UIBackgroundTaskIdentifier.invalid

        func end() {
            guard task != .invalid else { return }
            UIApplication.shared.endBackgroundTask(task)
            task = .invalid
        }
    }
    #endif

    /// Whether a try is due: the person said yes, the last try was an hour
    /// ago or more, and the last log that got through was `sinceLastSent` ago
    /// or more. If it is, this one's time is kept, and the next waits an hour
    /// from it.
    static func takeTry(now: Date = Date(), sinceLastSent wait: TimeInterval = 0) -> Bool {
        guard answer == true else { return false }
        if let last = defaults.object(forKey: lastTryKey) as? Date, now.timeIntervalSince(last) < interval {
            return false
        }
        if wait > 0, let sent = defaults.object(forKey: lastSentKey) as? Date, now.timeIntervalSince(sent) < wait {
            return false
        }
        defaults.set(now, forKey: lastTryKey)
        return true
    }

    /// One try: moves the outbox to the end of what waits, sends that, and
    /// deletes it once the receiver has it. A no stops it (`apply`). Nobody
    /// sees a try, even one that fails, and each writes one line to the
    /// app's own log.
    static func send() async {
        let started = Date()
        // The post starts in the step on `queue` that moves the outbox aside,
        // so a no that deletes what was moved also finds the post to stop.
        let tried: (task: Task<Int?, Never>, size: Int)? = await onQueue {
            guard let body = prepare() else { return nil }
            let task = Task { await post(body) }
            posting = task
            return (task: task, size: body.count)
        }
        guard let tried else {
            LogFile.writeUnshared("[logs] nothing to send")
            return
        }
        let status = await tried.task.value
        // This step is on `queue` too, so the line that says the try stopped
        // comes after the one `apply` writes for the no.
        await onQueue { posting = nil }
        let milliseconds = Int(Date().timeIntervalSince(started) * 1000)
        let kilobytes = (tried.size + 1023) / 1024
        switch status {
        case .some(200..<300):
            await onQueue { _ = try? FileManager.default.removeItem(at: waiting) }
            defaults.set(Date(), forKey: lastSentKey)
            LogFile.writeUnshared("[logs] sent \(kilobytes) KB in \(milliseconds) ms")
        case _ where tried.task.isCancelled:
            LogFile.writeUnshared("[logs] stopped the try after \(milliseconds) ms, because sharing is off")
        case .some(let status):
            LogFile.writeUnshared("[logs] the receiver answered \(status) after \(milliseconds) ms, so \(kilobytes) KB wait for the next try")
        case nil:
            LogFile.writeUnshared("[logs] no answer after \(milliseconds) ms, so \(kilobytes) KB wait for the next try")
        }
    }

    /// Moves the outbox to the end of what waits, with a new outbox for the
    /// lines after it, and gives what waits. Nil when nothing does. On
    /// `queue` only.
    private static func prepare() -> Data? {
        let manager = FileManager.default
        if let lines = try? String(contentsOf: outbox, encoding: .utf8),
           lines.split(separator: "\n").contains(where: { !isRun($0) }) {
            let descriptor = open(waiting.path, O_WRONLY | O_APPEND | O_CREAT, 0o600)
            if descriptor >= 0 {
                append(lines, to: descriptor)
                close(descriptor)
            }
            try? manager.removeItem(at: outbox)
            startOutbox()
        }
        trim(waiting)
        guard let data = try? Data(contentsOf: waiting), !data.isEmpty else { return nil }
        return data
    }

    private static func onQueue<T: Sendable>(_ work: @escaping @Sendable () -> T) async -> T {
        await withCheckedContinuation { continuation in
            queue.async {
                continuation.resume(returning: work())
            }
        }
    }

    /// Posts `body` and gives the answer's status, or nil when none came.
    private static func post(_ body: Data) async -> Int? {
        guard let url = URL(string: receiver + "/" + app.address) else { return nil }
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("text/plain; charset=utf-8", forHTTPHeaderField: "Content-Type")
        let configuration = URLSessionConfiguration.ephemeral
        // The limit for the whole try, 30 s, comes before the system's limit
        // of 60 s without data, so the request needs no limit of its own.
        configuration.timeoutIntervalForResource = timeout
        // A redirect isn't followed, so only the receiver's own answer counts.
        // The redirect's answer, such as 307, is the try's answer, and the log
        // waits for the next try. The session's delegate turns redirects down,
        // because Linux's Foundation, where the tests run, never asks a
        // delegate given to `upload` about one.
        let session = URLSession(configuration: configuration, delegate: NoRedirects(), delegateQueue: nil)
        defer { session.finishTasksAndInvalidate() }
        let answer = try? await session.upload(for: request, from: body)
        return (answer?.1 as? HTTPURLResponse)?.statusCode
    }

    /// Turns down every redirect, as Nuzzle's apps for Android and Windows do.
    private final class NoRedirects: NSObject, URLSessionTaskDelegate {
        func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse, newRequest request: URLRequest, completionHandler: @escaping @Sendable (URLRequest?) -> Void) {
            completionHandler(nil)
        }
    }
}

#if canImport(SwiftUI) && canImport(UIKit)
/// The page over the whole screen that asks whether the app may share its
/// log, the first time it opens, as the owner asked on Dec 23, 2026: "for my
/// ios apps i think i would want a whole screen for it on first open too".
/// Apple's guidelines say not to show an alert when an app starts, so it's a
/// page, as iOS shows during setup: a large title, the text and two buttons at
/// the bottom, the first one prominent. Nobody has captured iOS's own page, so
/// it's built from SwiftUI's own parts, as the design library's
/// cross-platform/log-sharing/NOTES.md says.
struct LogSharingPage: View {
    let answer: (Bool) -> Void
    @State private var bottomSafeArea: CGFloat = 0

    var body: some View {
        NavigationStack {
            // A plain list puts its text where the large title starts, at the
            // system's own margin.
            List {
                Text(LogSharing.app.text)
                    .listRowSeparator(.hidden)
            }
            .listStyle(.plain)
            .navigationTitle("Log Sharing")
            .modifier(LogSharingButtons(answer: answer, bottomSafeArea: bottomSafeArea))
        }
        .onGeometryChange(for: CGFloat.self) { $0.safeAreaInsets.bottom } action: { bottomSafeArea = $0 }
        .onAppear { LogFile.writeUnshared("[screen] Log Sharing page shown") }
    }
}

/// The page's two buttons, stacked over its foot where iOS puts the wide
/// Continue of its Welcome and What's New sheets: 38 pt from each side and
/// from the bottom of the screen, and at most 326 pt wide in a regular-width
/// window, as on the iPad. The system exposes none of these numbers. They
/// were measured for Ammy's own bar, in iOS 27 simulators and on the owner's
/// iPhone SE (design library, apple/ios-bottom-bar-widths, and Ammy's look
/// audit of Dec 16, 2026, A5). They are 10 pt apart, as on a HomePod setup
/// sheet, the one page of iOS's own with two such buttons that was measured:
/// a tinted glass button over a gray one, both 50 pt tall, the system's large
/// size. The words' weights are Ammy's, Semibold for the prominent button, as
/// Start's, and Medium for the other, as Stop's.
private struct LogSharingButtons: ViewModifier {
    let answer: (Bool) -> Void
    /// The window's bottom safe area, which the bottom gap counts from.
    let bottomSafeArea: CGFloat
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass

    func body(content: Content) -> some View {
        if #available(iOS 26.0, *) {
            content.safeAreaBar(edge: .bottom) { buttons }
        } else {
            content.safeAreaInset(edge: .bottom) {
                buttons.background(.bar)
            }
        }
    }

    private var buttons: some View {
        VStack(spacing: 10) {
            Button {
                LogFile.writeUnshared("[screen] Share with Developer pressed on the Log Sharing page")
                answer(true)
            } label: {
                Text("Share with Developer")
                    .fontWeight(.semibold)
                    .frame(maxWidth: .infinity)
            }
            .modifier(PageButtonStyle(prominent: true))
            Button {
                LogFile.writeUnshared("[screen] Don’t Share pressed on the Log Sharing page")
                answer(false)
            } label: {
                Text("Don’t Share")
                    .fontWeight(.medium)
                    .frame(maxWidth: .infinity)
            }
            .modifier(PageButtonStyle(prominent: false))
        }
        .controlSize(.large)
        .frame(maxWidth: horizontalSizeClass == .regular ? 326 : nil)
        .padding(.horizontal, 38)
        .padding(.bottom, max(0, 38 - bottomSafeArea))
    }
}

/// The system's glass button, tinted when `prominent`, or before iOS 26 its
/// bordered one.
private struct PageButtonStyle: ViewModifier {
    let prominent: Bool

    func body(content: Content) -> some View {
        if #available(iOS 26.0, *) {
            if prominent {
                content.buttonStyle(.glassProminent)
            } else {
                content.buttonStyle(.glass)
            }
        } else {
            if prominent {
                content.buttonStyle(.borderedProminent)
            } else {
                content.buttonStyle(.bordered)
            }
        }
    }
}

/// The switch Share Log with Developer, right above Version in the last
/// section of the main screen in Ammy and Nuzzle, as the owner asked on Dec
/// 23, 2026: "and actually put diagnostic data with version". Albums' screen
/// has no rows, so its switch is on its page in the Settings app, from its
/// Settings.bundle.
struct LogSharingToggle: View {
    @AppStorage(LogSharing.settingKey) private var share = false

    var body: some View {
        // The binding calls setAnswer only for the person's own change,
        // which it logs. An answer on the page moves the switch by itself,
        // through UserDefaults, and isn't logged twice.
        Toggle("Share Log with Developer", isOn: Binding(get: { share }, set: { LogSharing.setAnswer($0, from: "with Share Log with Developer") }))
    }
}

extension View {
    /// Shows the log sharing page over the whole screen until the person has
    /// answered it, which the listing's pictures and the tests do with
    /// `-ShareLog NO`.
    func logSharingPage() -> some View {
        modifier(LogSharingPageShown())
    }
}

private struct LogSharingPageShown: ViewModifier {
    @State private var showing = LogSharing.answer == nil

    func body(content: Content) -> some View {
        content.fullScreenCover(isPresented: $showing) {
            LogSharingPage { share in
                LogSharing.setAnswer(share, from: "on the Log Sharing page")
                showing = false
            }
        }
    }
}
#endif
