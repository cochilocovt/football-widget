// Alert timing checks. Run with mac/test.sh.
import Foundation

var failures = 0
let now = Date(timeIntervalSince1970: 1_798_891_200)
let following: Set<String> = ["1"]

func match(_ minutes: Double, home: String = "1", timeUnknown: Bool = false, finished: Bool = false) -> Match {
    Match(id: "m1", competitionID: "eng.1", kickoff: now.addingTimeInterval(minutes * 60), live: false,
          finished: finished, timeUnknown: timeUnknown, clock: "", round: "",
          home: Team(id: home, name: "Home", fullName: "Home", logo: "", score: ""),
          away: Team(id: "9", name: "Away", fullName: "Away", logo: "", score: ""))
}

func plan(_ m: Match, _ recorded: [String: Date] = [:], at: Date = now) -> [PlannedAlert] {
    AlertPlanner.plan(matches: [m], following: following, recorded: recorded, now: at)
}

func check(_ name: String, _ ok: Bool) {
    print((ok ? "ok    " : "FAIL  ") + name)
    if !ok { failures += 1 }
}

let early = plan(match(90))
check("schedules both alerts ahead", early.map { $0.lead } == [30, 5])
check("at 30 and 5 minutes before", early.map { $0.fireDate } == [now.addingTimeInterval(60 * 60), now.addingTimeInterval(85 * 60)])

let late = plan(match(20))
check("late start sends the 30 now and keeps the 5", late.map { $0.lead } == [30, 5] && late[0].fireDate == now)
check("very late start sends only the 5", plan(match(4)).map { $0.lead } == [5])
check("nothing once kicked off", plan(match(0)).isEmpty)
check("team not followed", plan(match(90, home: "2")).isEmpty)
check("unannounced time", plan(match(90, timeUnknown: true)).isEmpty)
check("finished or postponed", plan(match(90, finished: true)).isEmpty)

let shown = [late[0].key: now]
check("delivered alert not repeated", plan(match(20), shown, at: now.addingTimeInterval(60)).map { $0.lead } == [5])

print(failures == 0 ? "all passed" : "\(failures) failed")
exit(failures == 0 ? 0 : 1)
