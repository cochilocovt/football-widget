// Data types and alert timing for the football widget.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace FootballWidget
{
    class Competition
    {
        public string Id;
        public string Name;
        public string Short;
        public string Color;
        public bool OnByDefault;

        public Competition(string id, string name, string shortName, string color, bool onByDefault)
        {
            Id = id; Name = name; Short = shortName; Color = color; OnByDefault = onByDefault;
        }

        public static readonly Competition[] All =
        {
            new Competition("esp.1", "LaLiga", "LaLiga", "#FF5A5F", true),
            new Competition("eng.1", "Premier League", "Premier", "#A66BFF", true),
            new Competition("esp.copa_del_rey", "Copa del Rey", "Copa", "#F5B942", true),
            new Competition("uefa.champions", "Champions League", "UCL", "#4C8DFF", true),
            new Competition("ita.1", "Serie A", "Serie A", "#2FC4B2", false),
            new Competition("ger.1", "Bundesliga", "Bundes", "#E8486B", false),
            new Competition("fra.1", "Ligue 1", "Ligue 1", "#9BD64A", false),
            new Competition("uefa.europa", "Europa League", "UEL", "#FF8A3D", false)
        };
    }

    class Team
    {
        public string Id;
        public string Name;
        public string FullName;
        public string Logo;
        public string Score;
    }

    class Match
    {
        public string Id;
        public Competition Competition;
        public DateTime Kickoff;   // local time
        public bool Live;
        public bool Finished;
        public bool TimeUnknown;
        public string Clock;
        public string Round;
        public Team Home;
        public Team Away;
    }

    class Alert
    {
        public string Key;
        public Match Match;
        public int Lead;     // 30 or 5
        public int Minutes;  // actual minutes left, for the message
    }

    // Decides which kickoff alerts are due. Pure, so tests\AlertsTest.cs can exercise it.
    static class Alerts
    {
        public static List<Alert> Due(IEnumerable<Match> matches, ICollection<string> following,
            ICollection<string> sent, DateTime now)
        {
            var due = new List<Alert>();
            foreach (var match in matches)
            {
                if (match.TimeUnknown || match.Finished || match.Live) continue;
                if (!following.Contains(match.Home.Id) && !following.Contains(match.Away.Id)) continue;

                double left = (match.Kickoff - now).TotalMinutes;
                if (left <= 0 || left > 30) continue;

                // Only the nearest alert: starting the PC 4 minutes before kickoff sends one, not two.
                int lead = left <= 5 ? 5 : 30;
                var key = match.Id + ":" + lead + ":" + match.Kickoff.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
                if (!sent.Contains(key))
                    due.Add(new Alert { Key = key, Match = match, Lead = lead, Minutes = (int)Math.Ceiling(left) });
            }
            return due;
        }

        public static DateTime KickoffOf(string key)
        {
            long ticks;
            var last = key.Substring(key.LastIndexOf(':') + 1);
            return long.TryParse(last, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)
                ? new DateTime(ticks, DateTimeKind.Utc) : DateTime.MinValue;
        }
    }
}
