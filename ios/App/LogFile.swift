import Foundation

/// Nuzzle's log on disk, nuzzle.log in the app's Documents folder, which the
/// Files app shows under On My iPhone. It has every line the Log screen
/// shows, and around them what the app and the screen did. After a run that
/// went wrong it is what to read, and it is still there after the app has
/// quit unexpectedly. The Windows app's Platform/LogFile.cs keeps the same
/// log on the PC.
///
/// Ammy's Ammy/LogFile.swift and Albums' Shared/LogFile.swift are copies of
/// this file, kept in step by hand. A fix to one goes to the others.
///
/// A line is stamped on the thread that writes it and goes to the file on a
/// serial queue of its own, so the main thread never waits for the disk. Each
/// line goes to the file as it comes, which keeps it if the app crashes. The
/// file is synchronized at most once a second, which keeps it if the phone
/// restarts too. A pattern writes up to 40 lines a second, too many to
/// synchronize after each one as Ammy's KeepAliveJournal does.
///
/// Past 5 MB the file moves to nuzzle.log.old and a new one starts, as the
/// Windows app's log does. One old file is kept.
///
/// Log sharing (LogSharing.swift) gets a line only when its call gives the
/// words to share, once the person has said it may. Every other line is in
/// this log alone. Ammy and Albums share every line with its private values
/// taken out, and Nuzzle doesn't, so that a line about the toy that someone
/// adds later isn't shared by mistake (logs/NOTES.md in the site's
/// repository).
enum LogFile {
    private static let maxBytes: UInt64 = 5 * 1024 * 1024
    private static let queue = DispatchQueue(label: "com.local.nuzzle.log", qos: .utility)
    private static let url = URL.documentsDirectory.appendingPathComponent("nuzzle.log")
    private static let oldURL = url.appendingPathExtension("old")

    // These are used on `queue` only.
    private static let stamp = DateFormatter(fixedFormat: "yyyy-MM-dd HH:mm:ss.SSS")
    private static var file: FileHandle?
    private static var syncPending = false
    /// The lines that couldn't be written since the last one that could, and
    /// why the last of them couldn't.
    private static var lost = 0
    private static var lostError: NSError?

    /// One line, stamped with `date`. The first call of a run puts the run's
    /// first line in ahead of it. Log sharing gets `shared`, the words the
    /// call gives for the line, and nothing else of it. They never say what
    /// the toy does or is told to do. They may name the toy's model, which
    /// the Log Sharing question says, and never its Bluetooth name.
    static func write(_ text: String, shared: LogMessage? = nil, at date: Date = Date()) {
        _ = header
        // A pattern writes up to 40 lines a second with no `shared`, so the
        // setting is read only for a line that has one.
        enqueue(text, shared: shared.flatMap { LogSharing.isWriting ? $0.shared : nil }, at: date)
    }

    /// A line for this log alone, as every line is without `shared`.
    /// LogSharing.swift, which Ammy and Albums have too, writes its own
    /// lines this way.
    static func writeUnshared(_ text: String, at date: Date = Date()) {
        write(text, at: date)
    }

    /// Returns once every line written before the call is in the file. Log
    /// sharing waits for it before it ends a background task. iOS may suspend
    /// the app as soon as that task ends, and a line still on the queue would
    /// then wait until the app runs again, or be lost if iOS ends the app
    /// first.
    static func waitUntilWritten() async {
        await withCheckedContinuation { continuation in
            queue.async { continuation.resume() }
        }
    }

    /// The first line of every run says what is running, as the Windows app's
    /// does. Its own stamp says when. Log sharing's outbox is put in step
    /// with the setting first, so it's there for the first line that goes to
    /// it.
    private static let header: Void = {
        LogSharing.apply()
        let info = Bundle.main.infoDictionary ?? [:]
        let version = info["CFBundleShortVersionString"] as? String ?? "unknown"
        let commit = info["GitCommit"] as? String ?? "local"
        let system = ProcessInfo.processInfo.operatingSystemVersionString
        let options = ProcessInfo.processInfo.arguments.dropFirst()
        let given = options.isEmpty ? "none" : options.joined(separator: " ")
        enqueue("==== Nuzzle \(version), commit \(commit), \(timeZone()), iOS \(system), options: \(given)", at: Date())
    }()

    /// "UTC+01:00 Europe/London". The Windows app gives the offset the same way.
    private static func timeZone() -> String {
        DateFormatter(fixedFormat: "'UTC'xxx").string(from: Date()) + " " + TimeZone.current.identifier
    }

    private static func enqueue(_ text: String, shared: String? = nil, at date: Date) {
        queue.async {
            let stamped = stamp.string(from: date) + "  "
            append(stamped + text + "\n")
            if let shared {
                LogSharing.add(stamped + shared)
            }
        }
    }

    /// On `queue` only.
    private static func append(_ line: String) {
        do {
            let handle = try file ?? openFile()
            file = handle
            if lost > 0, let lostError {
                try writeLost(lostError, to: handle)
            }
            try handle.write(contentsOf: Data(line.utf8))
            synchronizeSoon()
            // Full. The next line opens the file again, and openFile moves a
            // full one aside first.
            if try handle.offset() > maxBytes {
                closeFile()
            }
        } catch {
            // There is nowhere to report a log that can't be written. This
            // line is lost, and the next one tries the file again and says how
            // many were lost, as Issun's LogFileWriter.cs does.
            lost += 1
            lostError = error as NSError
            closeFile()
        }
    }

    /// The line that says how many lines before it couldn't be written, in
    /// the words of Issun's log, with the last one's reason. Ammy's and
    /// Albums' copies share it too. Nuzzle's stays in this log, because many
    /// of Nuzzle's lines are what it sent the toy, so their count, and the
    /// moment the file works again, would say when the toy was busy. On
    /// `queue` only.
    private static func writeLost(_ error: NSError, to handle: FileHandle) throws {
        let note = stamp.string(from: Date()) + "  [log] \(lost == 1 ? "1 line" : "\(lost) lines") before this one couldn't be written to this file: "
        try handle.write(contentsOf: Data((note + error.localizedDescription + "\n").utf8))
        lost = 0
    }

    /// Synchronizes the file a second from now, unless that is already due.
    /// On `queue` only.
    private static func synchronizeSoon() {
        guard !syncPending else { return }
        syncPending = true
        queue.asyncAfter(deadline: .now() + 1) {
            syncPending = false
            try? file?.synchronize()
            // If the file was deleted or moved while open, as the Files app
            // can do, later lines would go where nobody can read them.
            // Closing it here makes the next line create the file again.
            if file != nil, !FileManager.default.fileExists(atPath: url.path(percentEncoded: false)) {
                closeFile()
            }
        }
    }

    /// Opens the file to add to, moving a full one aside first.
    private static func openFile() throws -> FileHandle {
        let manager = FileManager.default
        let path = url.path(percentEncoded: false)
        let size = (try? manager.attributesOfItem(atPath: path))?[.size] as? NSNumber
        if let size, size.uint64Value > maxBytes {
            try? manager.removeItem(at: oldURL)
            try? manager.moveItem(at: url, to: oldURL)
        }
        if !manager.fileExists(atPath: path) {
            manager.createFile(atPath: path, contents: nil)
        }
        let handle = try FileHandle(forWritingTo: url)
        try handle.seekToEnd()
        return handle
    }

    private static func closeFile() {
        try? file?.close()
        file = nil
    }
}

extension DateFormatter {
    /// A formatter for one fixed format, such as a log's time stamps. A fixed
    /// format needs a fixed locale, or the phone's own settings, such as
    /// 12-hour time, can change it (Apple's Technical Q&A QA1480).
    convenience init(fixedFormat: String) {
        self.init()
        locale = Locale(identifier: "en_US_POSIX")
        dateFormat = fixedFormat
    }
}

extension LogSharing {
    /// Nuzzle's part of log sharing. It asks first, and its copy has no
    /// number, so that nobody can put its logs together into a record of when
    /// one person used a toy. The text is the one in logs/NOTES.md in the
    /// site's repository.
    static let app = App(
        name: "Nuzzle",
        address: "nuzzle/ios",
        text: "Help improve Nuzzle by sharing its log with the developer. The log says when Nuzzle connected and disconnected, your toy’s model, and what went wrong. It never says what the toy was doing. You can change this later in Nuzzle.",
        numbersItsCopy: false,
        folder: { .applicationSupportDirectory },
        defaultsSuite: { nil }
    )
}
