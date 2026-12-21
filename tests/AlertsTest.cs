// Run with tests\run.ps1. Checks when kickoff alerts fire.
using System;
using System.Collections.Generic;
using System.Linq;

namespace FootballWidget
{
    static class AlertsTest
    {
        static int failures;
        static readonly DateTime Now = new DateTime(2027, 1, 2, 18, 0, 0, DateTimeKind.Local);
        static readonly HashSet<string> Following = new HashSet<string> { "1" };

        static Match In(double minutes, string homeId = "1", bool timeUnknown = false, bool finished = false)
        {
            return new Match
            {
                Id = "m1",
                Kickoff = Now.AddMinutes(minutes),
                TimeUnknown = timeUnknown,
                Finished = finished,
                Home = new Team { Id = homeId, Name = "Home" },
                Away = new Team { Id = "9", Name = "Away" }
            };
        }

        static List<Alert> Due(Match match, ICollection<string> sent = null)
        {
            return Alerts.Due(new[] { match }, Following, sent ?? new HashSet<string>(), Now);
        }

        static void Check(string name, bool ok)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + name);
            if (!ok) failures++;
        }

        static int Main()
        {
            Check("nothing earlier than 30 minutes", Due(In(31)).Count == 0);
            Check("30 minute alert", Due(In(30)).Single().Lead == 30);
            Check("5 minute alert", Due(In(5)).Single().Lead == 5);
            Check("late start reports real minutes left", Due(In(19.5)).Single().Minutes == 20);
            Check("nothing once kicked off", Due(In(0)).Count == 0);
            Check("team not followed", Due(In(30, homeId: "2")).Count == 0);
            Check("unannounced time", Due(In(30, timeUnknown: true)).Count == 0);
            Check("finished or postponed", Due(In(30, finished: true)).Count == 0);

            var sent = new HashSet<string> { Due(In(30)).Single().Key };
            Check("30 minute alert not repeated", Due(In(30), sent).Count == 0);
            Check("5 minute alert still fires after the 30", Alerts.Due(new[] { In(30) }, Following, sent, Now.AddMinutes(26)).Single().Lead == 5);
            Check("rescheduled match alerts again", Alerts.Due(new[] { In(90) }, Following, sent, Now.AddMinutes(61)).Count == 1);

            Check("key records kickoff for pruning", Alerts.KickoffOf(Due(In(30)).Single().Key) == Now.AddMinutes(30).ToUniversalTime());

            Console.WriteLine(failures == 0 ? "all passed" : failures + " failed");
            return failures;
        }
    }
}
