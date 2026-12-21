// Data types and alert planning. Mirrors Model.cs of the Windows widget.
import Foundation

struct Competition: Identifiable {
    let id: String
    let name: String
    let short: String
    let color: String
    let onByDefault: Bool

    static let all: [Competition] = [
        Competition(id: "esp.1", name: "LaLiga", short: "LaLiga", color: "FF5A5F", onByDefault: true),
        Competition(id: "eng.1", name: "Premier League", short: "Premier", color: "A66BFF", onByDefault: true),
        Competition(id: "esp.copa_del_rey", name: "Copa del Rey", short: "Copa", color: "F5B942", onByDefault: true),
        Competition(id: "uefa.champions", name: "Champions League", short: "UCL", color: "4C8DFF", onByDefault: true),
        Competition(id: "ita.1", name: "Serie A", short: "Serie A", color: "2FC4B2", onByDefault: false),
        Competition(id: "ger.1", name: "Bundesliga", short: "Bundes", color: "E8486B", onByDefault: false),
        Competition(id: "fra.1", name: "Ligue 1", short: "Ligue 1", color: "9BD64A", onByDefault: false),
        Competition(id: "uefa.europa", name: "Europa League", short: "UEL", color: "FF8A3D", onByDefault: false),
    ]
}

struct Team {
    var id: String
    var name: String
    var fullName: String
    var logo: String
    var score: String
}

struct Match: Identifiable {
    var id: String
    var competitionID: String
    var kickoff: Date
    var live: Bool
    var finished: Bool
    var timeUnknown: Bool
    var clock: String
    var round: String
    var home: Team
    var away: Team

    var competition: Competition { Competition.all.first { $0.id == competitionID } ?? Competition.all[0] }
}

struct PlannedAlert {
    let key: String
    let match: Match
    let lead: Int       // 30 or 5
    let fireDate: Date
}

enum AlertPlanner {
    /// Every alert still to be delivered. `recorded` maps alert keys to the time they were scheduled for;
    /// an entry in the past means that alert has already been shown.
    static func plan(matches: [Match], following: Set<String>, recorded: [String: Date], now: Date) -> [PlannedAlert] {
        var planned: [PlannedAlert] = []
        for match in matches {
            if match.timeUnknown || match.finished || match.live { continue }
            if !following.contains(match.home.id) && !following.contains(match.away.id) { continue }
            let left = match.kickoff.timeIntervalSince(now)
            if left <= 0 { continue }

            for lead in [30, 5] {
                let key = "\(match.id):\(lead):\(Int(match.kickoff.timeIntervalSince1970))"
                let due = match.kickoff.addingTimeInterval(TimeInterval(-lead * 60))
                if due > now {
                    planned.append(PlannedAlert(key: key, match: match, lead: lead, fireDate: due))
                } else if lead == (left <= 300 ? 5 : 30) {
                    // Already inside the window (app started late): send now, once.
                    if let earlier = recorded[key], earlier <= now { continue }
                    planned.append(PlannedAlert(key: key, match: match, lead: lead, fireDate: now))
                }
            }
        }
        return planned.sorted { $0.fireDate < $1.fireDate }
    }
}
