// State, refreshing and notifications.
import Foundation
import UserNotifications

@MainActor
final class Store: ObservableObject {
    @Published private(set) var cache: [String: [Match]] = [:]
    @Published private(set) var following: [String: String]   // team id -> name
    @Published private(set) var enabled: [String]
    @Published var filter: String { didSet { save() } }
    @Published var picking = false { didSet { if picking && !oldValue { refresh(full: true) } } }
    @Published private(set) var loading = false
    @Published private(set) var status = "Loading fixtures..."
    @Published private(set) var failures = 0

    /// Snapshot mode reads nothing from and writes nothing to the user's machine.
    let snapshot: Bool
    private let defaults = UserDefaults.standard
    private var recorded: [String: Date]
    private var lastFullLoad = Date.distantPast
    private var lastSuccess: Date?
    private var reloadRequested = false

    init(snapshot: Bool) {
        self.snapshot = snapshot
        let saved = snapshot ? nil : UserDefaults.standard
        following = saved?.dictionary(forKey: "following") as? [String: String] ?? [:]
        enabled = saved?.stringArray(forKey: "enabled") ?? Competition.all.filter { $0.onByDefault }.map { $0.id }
        filter = saved?.string(forKey: "filter") ?? ""
        recorded = saved?.dictionary(forKey: "alerts") as? [String: Date] ?? [:]
        if snapshot, let list = ProcessInfo.processInfo.environment["FW_FOLLOW"] {
            for entry in list.split(separator: ",") {
                let parts = entry.split(separator: "|").map(String.init)
                if parts.count == 2 { following[parts[0]] = parts[1] }
            }
        }
    }

    private func save() {
        if snapshot { return }
        defaults.set(following, forKey: "following")
        defaults.set(enabled, forKey: "enabled")
        defaults.set(filter, forKey: "filter")
        defaults.set(recorded, forKey: "alerts")
    }

    // MARK: choices

    func isFollowing(_ team: Team) -> Bool { following[team.id] != nil }

    func setFollowing(id: String, name: String, _ follow: Bool) {
        let first = following.isEmpty
        following[id] = follow ? name : nil
        if following.isEmpty && filter == "fav" { filter = "" }
        save()
        if follow {
            requestPermission()
            // Followed teams are tracked in every competition, so the others need fetching now.
            if first { refresh(full: true) }
        }
        scheduleAlerts()
    }

    func setEnabled(_ id: String, _ on: Bool) {
        enabled.removeAll { $0 == id }
        if on { enabled.append(id) }
        if filter != "fav" && !enabled.contains(filter) { filter = "" }
        save()
        refresh(full: true)
    }

    // MARK: data

    private var allMatches: [Match] { cache.values.flatMap { $0 } }

    var visible: [Match] {
        let cutoff = Date().addingTimeInterval(-3 * 3600)
        let today = Calendar.current.startOfDay(for: Date())
        return allMatches
            .filter { match in
                if filter == "fav" { return isFollowing(match.home) || isFollowing(match.away) }
                return enabled.contains(match.competitionID) && (filter.isEmpty || match.competitionID == filter)
            }
            .filter { !$0.finished && ($0.live || $0.kickoff > cutoff || ($0.timeUnknown && $0.kickoff >= today)) }
            .sorted { ($0.live ? 0 : 1, $0.kickoff, $0.id) < ($1.live ? 0 : 1, $1.kickoff, $1.id) }
    }

    /// Followed teams first, then every team seen in the fixtures.
    func teams(matching query: String) -> [(id: String, name: String)] {
        var names = following
        for match in allMatches {
            names[match.home.id] = match.home.fullName
            names[match.away.id] = match.away.fullName
        }
        return names
            .filter { query.isEmpty || $0.value.range(of: query, options: [.caseInsensitive, .diacriticInsensitive]) != nil }
            .map { (id: $0.key, name: $0.value) }
            .sorted { a, b in
                let followedA = following[a.id] != nil, followedB = following[b.id] != nil
                if followedA != followedB { return followedA }
                return a.name.localizedCaseInsensitiveCompare(b.name) == .orderedAscending
            }
    }

    func tick() {
        let now = Date()
        let matchOn = allMatches.contains { $0.live || (!$0.timeUnknown && !$0.finished && $0.kickoff <= now && $0.kickoff > now.addingTimeInterval(-3 * 3600)) }
        if now.timeIntervalSince(lastFullLoad) >= (failures > 0 ? 120 : 1200) {
            refresh(full: true)
        } else if matchOn {
            refresh(full: false)
        } else {
            objectWillChange.send() // keeps "Today" / "Tomorrow" right across midnight
        }
        scheduleAlerts()
    }

    /// full = three months; otherwise only the current month, for live scores.
    func refresh(full: Bool) {
        if loading {
            if full { reloadRequested = true }
            return
        }
        loading = true
        status = "Updating..."

        let everything = picking || !following.isEmpty
        let wanted = Competition.all.map { $0.id }.filter { everything || enabled.contains($0) }
        let calendar = Calendar(identifier: .gregorian)
        let format = DateFormatter()
        format.locale = Locale(identifier: "en_US_POSIX")
        format.dateFormat = "yyyyMM"
        let months = (0..<(full ? 3 : 1)).map { format.string(from: calendar.date(byAdding: .month, value: $0, to: Date())!) }

        Task {
            var failed = 0
            var total = 0
            await withTaskGroup(of: (String, [Match]?).self) { group in
                for competition in wanted {
                    for month in months {
                        total += 1
                        group.addTask {
                            (competition + "|" + month, try? await Feed.load(competition: competition, month: month))
                        }
                    }
                }
                for await (key, matches) in group {
                    if let matches { cache[key] = matches } else { failed += 1 } // keep what was cached
                }
            }

            failures = failed
            if failed < total { lastSuccess = Date() }
            if full { lastFullLoad = Date() }
            loading = false

            let time = DateFormatter()
            time.dateFormat = "HH:mm"
            let updated = lastSuccess.map { time.string(from: $0) } ?? "never"
            status = failed > 0 ? "Some data failed to load. Last update \(updated)" : "Updated \(updated)  ·  times in your local zone"
            scheduleAlerts()

            if reloadRequested {
                reloadRequested = false
                refresh(full: true)
            }
        }
    }

    // MARK: notifications

    func requestPermission() {
        if snapshot { return }
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { [weak self] granted, _ in
            if granted { Task { @MainActor in self?.scheduleAlerts() } }
        }
    }

    /// Alerts are handed to macOS ahead of time, so they arrive even if the widget has been quit.
    func scheduleAlerts() {
        if snapshot { return }
        let center = UNUserNotificationCenter.current()
        center.getNotificationSettings { settings in
            let allowed = settings.authorizationStatus == .authorized || settings.authorizationStatus == .provisional
            Task { @MainActor in if allowed { self.replaceAlerts() } }
        }
    }

    private func replaceAlerts() {
        // Nothing loaded yet: leave what macOS already holds alone.
        if cache.isEmpty && !following.isEmpty { return }
        let now = Date()
        recorded = recorded.filter { $0.value <= now && $0.value > now.addingTimeInterval(-2 * 86400) }

        let center = UNUserNotificationCenter.current()
        center.removeAllPendingNotificationRequests()
        // macOS keeps at most 64 pending notifications per app.
        let planned = AlertPlanner.plan(matches: allMatches, following: Set(following.keys), recorded: recorded, now: now).prefix(60)

        let time = DateFormatter()
        time.dateFormat = "HH:mm"
        for alert in planned {
            let content = UNMutableNotificationContent()
            content.title = "\(alert.match.home.name) v \(alert.match.away.name)"
            let minutes = max(1, Int(ceil(alert.match.kickoff.timeIntervalSince(alert.fireDate) / 60)))
            content.body = "Kicks off in \(minutes) minute\(minutes == 1 ? "" : "s") · \(alert.match.competition.name) · \(time.string(from: alert.match.kickoff))"
            content.sound = .default
            // An alert due right now gets no trigger: a pending one could be cancelled by the next reschedule.
            let wait = alert.fireDate.timeIntervalSince(now)
            let trigger = wait > 1 ? UNTimeIntervalNotificationTrigger(timeInterval: wait, repeats: false) : nil
            center.add(UNNotificationRequest(identifier: alert.key, content: content, trigger: trigger))
            recorded[alert.key] = alert.fireDate
        }
        save()
    }

    func sendTestNotification() {
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { granted, _ in
            guard granted else { return }
            let content = UNMutableNotificationContent()
            content.title = "Football Widget"
            content.body = "Notifications are working."
            content.sound = .default
            UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: "test", content: content, trigger: nil))
        }
    }
}
