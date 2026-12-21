// The widget's face.
import SwiftUI

extension Color {
    init(hex: String) {
        let value = UInt32(hex, radix: 16) ?? 0
        self.init(red: Double(value >> 16 & 255) / 255, green: Double(value >> 8 & 255) / 255, blue: Double(value & 255) / 255)
    }
    static let widgetBackground = Color(hex: "151922")
    static let followed = Color(hex: "FFD34D")
    static let muted = Color(hex: "8A95AB")
}

struct WidgetView: View {
    @ObservedObject var store: Store
    @State private var search = ""

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            header
            if store.picking {
                picker
            } else {
                chips
                fixtures
            }
            Text(store.status).font(.system(size: 10.5)).foregroundColor(.muted).lineLimit(1)
        }
        .padding(12)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .background(Color.widgetBackground)
        .foregroundColor(Color(hex: "E8ECF5"))
        .ignoresSafeArea()
    }

    private var header: some View {
        HStack(spacing: 12) {
            Text("Fixtures").font(.system(size: 17, weight: .semibold))
            Spacer()
            Button(store.picking ? "Done" : "★") { search = ""; store.picking.toggle() }.help("Follow teams")
            Button("↻") { store.refresh(full: true) }.help("Refresh now")
        }
        .buttonStyle(.plain)
    }

    // MARK: fixtures

    private var chips: some View {
        LazyVGrid(columns: [GridItem(.adaptive(minimum: 62), spacing: 5)], alignment: .leading, spacing: 5) {
            chip("", "All", .white)
            if !store.following.isEmpty { chip("fav", "★ Mine", .followed) }
            ForEach(Competition.all.filter { store.enabled.contains($0.id) }) { c in
                chip(c.id, c.short, Color(hex: c.color))
            }
        }
    }

    private func chip(_ id: String, _ text: String, _ color: Color) -> some View {
        let selected = store.filter == id
        return Button { store.filter = id } label: {
            Text(text).font(.system(size: 11.5)).lineLimit(1)
                .frame(maxWidth: .infinity).padding(.vertical, 3)
                .background(selected ? color : Color.white.opacity(0.12))
                .foregroundColor(selected ? Color(hex: "10131A") : Color(hex: "C9D1E0"))
                .clipShape(Capsule())
        }
        .buttonStyle(.plain)
    }

    private var days: [(label: String, matches: [Match])] {
        var result: [(label: String, matches: [Match])] = []
        for match in store.visible.prefix(80) {
            let label = match.live ? "Live now" : dayLabel(match.kickoff)
            if result.last?.label != label { result.append((label, [])) }
            result[result.count - 1].matches.append(match)
        }
        return result
    }

    private func dayLabel(_ date: Date) -> String {
        if Calendar.current.isDateInToday(date) { return "Today" }
        if Calendar.current.isDateInTomorrow(date) { return "Tomorrow" }
        let format = DateFormatter()
        format.locale = Locale(identifier: "en_US_POSIX")
        format.dateFormat = "EEE d MMM"
        return format.string(from: date)
    }

    private var fixtures: some View {
        ScrollView {
            // A second column of matches appears once two of these fit.
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 270), spacing: 4)], alignment: .leading, spacing: 4) {
                ForEach(days, id: \.label) { day in
                    Section {
                        ForEach(day.matches) { match in row(match) }
                    } header: {
                        Text(day.label.uppercased())
                            .font(.system(size: 10.5, weight: .bold))
                            .foregroundColor(day.label == "Live now" ? Color(hex: "FF5A5F") : .muted)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(.top, 6)
                    }
                }
            }
            if days.isEmpty && !store.loading {
                Text(store.filter == "fav" ? "No upcoming matches for your teams yet."
                     : store.failures > 0 ? "Could not reach the fixtures service. Retrying shortly."
                     : "No upcoming matches published yet.")
                    .font(.system(size: 12)).foregroundColor(.muted).padding(.top, 20)
            }
        }
    }

    private func row(_ match: Match) -> some View {
        let time = DateFormatter()
        time.dateFormat = "HH:mm"
        return HStack(spacing: 6) {
            RoundedRectangle(cornerRadius: 2).fill(Color(hex: match.competition.color)).frame(width: 3)
            Text(match.live ? match.clock : match.timeUnknown ? "TBC" : time.string(from: match.kickoff))
                .font(.system(size: 12.5, weight: .semibold))
                .foregroundColor(match.live ? Color(hex: "FF5A5F") : Color(hex: "E8ECF5"))
                .frame(width: 46)
            VStack(alignment: .leading, spacing: 2) {
                teamLine(match.home)
                teamLine(match.away)
            }
            Spacer(minLength: 0)
            if match.live {
                VStack(spacing: 2) {
                    Text(match.home.score)
                    Text(match.away.score)
                }
                .font(.system(size: 13, weight: .bold))
            }
        }
        .padding(.horizontal, 6).padding(.vertical, 5)
        .frame(height: 48)
        .background(Color.white.opacity(0.08))
        .clipShape(RoundedRectangle(cornerRadius: 8))
        .help(match.round.isEmpty ? match.competition.name : "\(match.competition.name) · \(match.round)")
        .contextMenu {
            ForEach([match.home, match.away], id: \.id) { team in
                Button((store.isFollowing(team) ? "Unfollow " : "Follow ") + team.name) {
                    store.setFollowing(id: team.id, name: team.fullName, !store.isFollowing(team))
                }
            }
        }
    }

    private func teamLine(_ team: Team) -> some View {
        HStack(spacing: 7) {
            Crest(url: team.logo)
            Text((store.isFollowing(team) ? "★ " : "") + team.name)
                .font(.system(size: 12.5, weight: store.isFollowing(team) ? .semibold : .regular))
                .foregroundColor(store.isFollowing(team) ? .followed : Color(hex: "E8ECF5"))
                .lineLimit(1)
        }
    }

    // MARK: team picker

    private var picker: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("Tick a team to get alerts 30 and 5 minutes before kickoff.")
                .font(.system(size: 11)).foregroundColor(.muted)
            TextField("Search teams", text: $search).textFieldStyle(.roundedBorder)
            ScrollView {
                LazyVStack(alignment: .leading, spacing: 6) {
                    ForEach(store.teams(matching: search), id: \.id) { team in
                        Toggle(team.name, isOn: Binding(
                            get: { store.following[team.id] != nil },
                            set: { store.setFollowing(id: team.id, name: team.name, $0) }))
                            .toggleStyle(.checkbox)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }
}

/// Club badge; ESPN's "-dark" artwork is drawn for dark backgrounds but not every club has it.
struct Crest: View {
    let url: String

    var body: some View {
        AsyncImage(url: URL(string: url.replacingOccurrences(of: "/teamlogos/soccer/500/", with: "/teamlogos/soccer/500-dark/"))) { phase in
            switch phase {
            case .success(let image): image.resizable().scaledToFit()
            case .failure:
                AsyncImage(url: URL(string: url)) { $0.resizable().scaledToFit() } placeholder: { Color.clear }
            default: Color.clear
            }
        }
        .frame(width: 16, height: 16)
    }
}
