import Foundation

/// When iOS stops opening this copy of the app. A sideloaded app carries the
/// provisioning profile it was signed with, embedded.mobileprovision, and iOS
/// opens the app only until the profile's ExpirationDate: 7 days after
/// signing with a free Apple ID, and a year with a paid one. A copy that is
/// already running keeps running past it. A certificate that a later signing
/// replaced stops the app sooner, and the profile doesn't show that.
///
/// The profile is a property list inside a signature (CMS), and the list is
/// stored whole, as XML, so it is read from between "<?xml" and "</plist>".
/// The signature isn't checked, because iOS checked it before opening the app.
///
/// Ammy, Albums and Nuzzle have the same file. A fix to one goes to all three.
enum SigningExpiry {
    /// What the profile says.
    enum Reading: Equatable {
        /// No profile, as in the simulator and in an App Store build.
        case missing
        /// A profile with no date to read, and why.
        case unreadable(String)
        case profile(name: String?, created: Date?, expires: Date)
    }

    /// Read once, because the profile can't change while the app runs.
    /// Installing a new copy ends this process.
    static let reading = read(Bundle.main.url(forResource: "embedded", withExtension: "mobileprovision"))

    /// The profile's ExpirationDate, or nil when there is none to read.
    static var date: Date? {
        if case .profile(_, _, let expires) = reading { return expires }
        return nil
    }

    /// One line in the log, which the apps write when they start and each
    /// time they come back to the front. The line stays in the app's own log
    /// and out of the copy shared with the developer (`LogSharing`). The
    /// profile's name in it is text that the signing app chose, and Nuzzle
    /// shares only the lines that logs/NOTES.md in the site's repository
    /// lists. `writeUnshared` takes a string in all three apps, so they keep
    /// one copy of this file.
    static func log(at now: Date = Date()) {
        LogFile.writeUnshared("[signing] " + describe(reading, at: now))
    }

    static func read(_ url: URL?) -> Reading {
        guard let url else { return .missing }
        do {
            return parse(try Data(contentsOf: url))
        } catch {
            return .unreadable("embedded.mobileprovision couldn't be read: \(error.localizedDescription)")
        }
    }

    static func parse(_ data: Data) -> Reading {
        guard let start = data.range(of: Data("<?xml".utf8)),
              let end = data.range(of: Data("</plist>".utf8), in: start.upperBound..<data.endIndex) else {
            return .unreadable("embedded.mobileprovision has no property list in its \(data.count) bytes")
        }
        let list = Data(data[start.lowerBound..<end.upperBound])
        guard let profile = (try? PropertyListSerialization.propertyList(from: list, format: nil)) as? [String: Any] else {
            return .unreadable("embedded.mobileprovision's property list couldn't be read")
        }
        guard let expires = profile["ExpirationDate"] as? Date else {
            return .unreadable("embedded.mobileprovision has no ExpirationDate")
        }
        return .profile(name: profile["Name"] as? String, created: profile["CreationDate"] as? Date, expires: expires)
    }

    /// "profile "Name", made 2026-12-22 19:53:12, expires 2026-12-29 19:53:12,
    /// 6 days 23 hours from now", in the log's own time zone.
    static func describe(_ reading: Reading, at now: Date) -> String {
        switch reading {
        case .missing:
            return "no embedded.mobileprovision, as in the simulator and in an App Store build"
        case .unreadable(let why):
            return why
        case let .profile(name, created, expires):
            let stamp = DateFormatter(fixedFormat: "yyyy-MM-dd HH:mm:ss")
            var parts = ["profile \"\(name ?? "with no name")\""]
            if let created { parts.append("made \(stamp.string(from: created))") }
            parts.append("expires \(stamp.string(from: expires))")
            parts.append(distance(from: now, to: expires))
            return parts.joined(separator: ", ")
        }
    }

    /// "6 days 23 hours from now", or "2 hours ago" once the date has passed.
    static func distance(from now: Date, to date: Date) -> String {
        let hours = Int(abs(date.timeIntervalSince(now)) / 3600)
        func count(_ n: Int, _ unit: String) -> String { "\(n) \(unit)\(n == 1 ? "" : "s")" }
        let span = hours < 24
            ? count(hours, "hour")
            : count(hours / 24, "day") + " " + count(hours % 24, "hour")
        return date > now ? span + " from now" : span + " ago"
    }
}
