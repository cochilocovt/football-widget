// ESPN's public scoreboard feed. Queried by month: it rejects long date ranges.
import Foundation

enum Feed {
    private static let dates: DateFormatter = {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd'T'HH:mmX"
        return formatter
    }()

    static func load(competition: String, month: String) async throws -> [Match] {
        let url = URL(string: "https://site.api.espn.com/apis/site/v2/sports/soccer/\(competition)/scoreboard?dates=\(month)&limit=300")!
        var request = URLRequest(url: url)
        request.timeoutInterval = 20
        let (data, response) = try await URLSession.shared.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200,
              let root = try JSONSerialization.jsonObject(with: data) as? [String: Any]
        else { throw URLError(.badServerResponse) }
        return parse(root, competition: competition)
    }

    static func parse(_ root: [String: Any], competition: String) -> [Match] {
        let events = root["events"] as? [[String: Any]] ?? []
        return events.compactMap { event in
            guard let id = event["id"] as? String,
                  let kickoff = (event["date"] as? String).flatMap({ dates.date(from: $0) }),
                  let contest = (event["competitions"] as? [[String: Any]])?.first,
                  let type = (event["status"] as? [String: Any])?["type"] as? [String: Any]
            else { return nil }

            var home: Team?
            var away: Team?
            for side in contest["competitors"] as? [[String: Any]] ?? [] {
                let info = side["team"] as? [String: Any] ?? [:]
                let team = Team(id: info["id"] as? String ?? "",
                                name: info["shortDisplayName"] as? String ?? "",
                                fullName: info["displayName"] as? String ?? "",
                                logo: info["logo"] as? String ?? "",
                                score: side["score"] as? String ?? "")
                if side["homeAway"] as? String == "home" { home = team } else { away = team }
            }
            guard let h = home, let a = away else { return nil }

            let state = type["state"] as? String ?? ""
            let short = type["shortDetail"] as? String ?? ""
            let slug = (event["season"] as? [String: Any])?["slug"] as? String ?? ""
            // Cup slugs look like "round-of-16"; league slugs start with the season year.
            let round = slug.first.map { $0.isNumber } ?? true
                ? "" : slug.replacingOccurrences(of: "-", with: " ").capitalized
            return Match(id: id, competitionID: competition, kickoff: kickoff,
                         live: state == "in", finished: state == "post",
                         timeUnknown: short == "TBD" || type["detail"] as? String == "TBD",
                         clock: short, round: round, home: h, away: a)
        }
    }
}
