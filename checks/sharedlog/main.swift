import Foundation

// Checks what the iPhone app keeps for log sharing, with its own LogFile.swift,
// LogMessage.swift and LogSharing.swift. Every line goes in full to the log on
// the iPhone. A shared line has the words its call gives and the time since the
// run started, and never the time of day. run.sh builds and runs it, and any
// FAIL fails the run. Nothing leaves the computer, because the receiver is an
// address where nothing answers.

/// The two folders LogFile.swift asks for, which Linux's Foundation doesn't
/// name, in the folder run.sh makes. NSHomeDirectory() on Linux is the real
/// home folder whatever HOME says, so nothing here uses it.
extension URL {
    private static let testFolder: URL = {
        guard let path = ProcessInfo.processInfo.environment["LOG_TEST_DIR"] else {
            fatalError("Run this with run.sh, which gives it a folder in LOG_TEST_DIR.")
        }
        return URL(fileURLWithPath: path)
    }()
    static let documentsDirectory = testFolder.appendingPathComponent("Documents")
    static let applicationSupportDirectory = testFolder.appendingPathComponent("Application Support")
}

LogSharing.receiver = "http://127.0.0.1:9"

nonisolated(unsafe) var failures = 0

func check(_ condition: Bool, _ what: String) {
    print((condition ? "ok   " : "FAIL ") + what)
    if !condition { failures += 1 }
}

func lines(_ url: URL) -> [String] {
    ((try? String(contentsOf: url, encoding: .utf8)) ?? "").split(separator: "\n").map(String.init)
}

/// Waits up to 5 seconds for the outbox, which LogSharing writes on a queue of
/// its own, to have `count` lines.
func waitForOutbox(_ count: Int) {
    for _ in 0..<250 where lines(LogSharing.outbox).count != count { usleep(20_000) }
}

func matches(_ text: String, _ pattern: String) -> Bool {
    text.range(of: pattern, options: .regularExpression) != nil
}

/// Any "14:03", apart from a stamp of the time since the run started and the
/// offset from UTC.
func hasTimeOfDay(_ line: String) -> Bool {
    matches(line, "(?<!UTC[+-])(?<![0-9:+])[0-9]{1,2}:[0-9]{2}")
}

let log = URL.documentsDirectory.appendingPathComponent("nuzzle.log")
try FileManager.default.createDirectory(at: .documentsDirectory, withIntermediateDirectories: true)

// Before an answer nothing is kept for the receiver.
LogFile.write("Searching", shared: "Searching")
await LogFile.waitUntilWritten()
usleep(200_000)
check(!FileManager.default.fileExists(atPath: LogSharing.outbox.path), "no outbox before an answer")

LogSharing.setAnswer(true)
waitForOutbox(1)
let start = LogSharing.runStart
LogFile.write("Found LVS-Edge", shared: "Found a toy", at: start.addingTimeInterval(0.25))
LogFile.write("→ Vibrate1:12;", at: start.addingTimeInterval(60))
LogFile.write("← P:243:0011223344FF;", shared: "The toy is \("a Lovense Edge" as LogMessage)", at: start.addingTimeInterval(59.9995))
LogFile.write("Turned off", shared: "Turned off", at: start.addingTimeInterval(3725.5))
LogFile.write("Searching", shared: "Searching", at: start.addingTimeInterval(100 * 3600))
await LogFile.waitUntilWritten()
waitForOutbox(5)

let own = lines(log), shared = lines(LogSharing.outbox)
let day = DateFormatter(fixedFormat: "yyyy-MM-dd").string(from: start)
let clock = DateFormatter(fixedFormat: "yyyy-MM-dd HH:mm:ss.SSS")

check(own.first?.hasPrefix(clock.string(from: start) + "  ==== Nuzzle unknown, commit local, ") ?? false, "the log's first line has the run's start: \(own.first ?? "")")
check(own.contains(clock.string(from: start.addingTimeInterval(60)) + "  → Vibrate1:12;"), "the log has the full time of a line that isn't shared")
check(own.contains(clock.string(from: start.addingTimeInterval(3725.5)) + "  Turned off"), "the log has the full time of a shared line")

check(shared.first.map { matches($0, "^==== Nuzzle unknown-local, iOS [0-9.]+, .+, UTC[+-][0-9]{2}:[0-9]{2}, \(day)$") } ?? false, "the run's first line ends in its date: \(shared.first ?? "")")
check(Array(shared.dropFirst()) == [
    "+00:00:00.250  Found a toy",
    "+00:00:59.999  The toy is a Lovense Edge",
    "+01:02:05.500  Turned off",
    "+100:00:00.000  Searching",
], "a shared line has its own words and the time since the run started: \(shared.dropFirst())")
check(!shared.contains(where: hasTimeOfDay), "no shared line has the time of day")
check(hasTimeOfDay(own.last ?? ""), "the check for the time of day finds it in the log")
check(LogSharing.sinceStart(start.addingTimeInterval(-1)) == "+00:00:00.000", "a line older than the run's start has no time")

// A try moves the outbox aside. The new one is the same run's, so it has the
// same first line.
await LogSharing.send()
waitForOutbox(1)
check(lines(LogSharing.waiting) == shared, "a log that didn't get through waits as it was")
check(lines(LogSharing.outbox) == Array(shared.prefix(1)), "the next outbox has the same first line")

LogSharing.setAnswer(false)
for _ in 0..<250 where FileManager.default.fileExists(atPath: LogSharing.waiting.path) { usleep(20_000) }
check(!FileManager.default.fileExists(atPath: LogSharing.outbox.path) && !FileManager.default.fileExists(atPath: LogSharing.waiting.path), "a no deletes everything")

print(failures == 0 ? "all passed" : "\(failures) failed")
exit(failures == 0 ? 0 : 1)
