using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace DigitalDownforceSimRacing.IRacingTeammate
{
    public sealed class RaceEvent
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Track { get; set; }
        public string[] Cars { get; set; }
        public string[] CarClasses { get; set; }
        public string[] Categories { get; set; }
        public bool SeasonRound { get; set; }
        public string Cadence { get; set; }
        public int RaceMinutes { get; set; }
        public int RaceLaps { get; set; }
        public bool FeatureRace { get; set; }
        public int RepeatMinutes { get; set; }
        public int StartOffsetMinutes { get; set; }
        public string StartUtc { get; set; }
        public string RegistrationUtc { get; set; }
        public string FirstDate { get; set; }
        public string LastDate { get; set; }

        internal DateTimeOffset? Start { get; set; }
        internal DateTimeOffset? Registration { get; set; }
        internal DateTimeOffset? ReminderAt
        {
            get { return Registration ?? (Start.HasValue ? (DateTimeOffset?)Start.Value.AddMinutes(-30) : null); }
        }
        internal DateTime FirstDay { get; set; }
        internal DateTime LastDay { get; set; }

        internal bool Upcoming(DateTimeOffset now)
        {
            if (Start.HasValue) return now < Start.Value;
            if (RepeatMinutes > 0) return NextStart(now).HasValue;
            return (SeasonRound ? now.UtcDateTime : now.LocalDateTime).Date <= LastDay;
        }

        internal DateTimeOffset? NextStart(DateTimeOffset now)
        {
            if (Start.HasValue) return now < Start.Value ? Start : null;
            if (RepeatMinutes == 0 || now.UtcDateTime.Date > LastDay) return null;

            var anchor = new DateTimeOffset(FirstDay, TimeSpan.Zero).AddMinutes(StartOffsetMinutes);
            double minutes = (now - anchor).TotalMinutes;
            if (minutes < 0) return anchor;
            var next = anchor.AddMinutes((Math.Floor(minutes / RepeatMinutes) + 1) * RepeatMinutes);
            return next.UtcDateTime.Date <= LastDay ? (DateTimeOffset?)next : null;
        }

    }

    internal static class RaceSchedule
    {
        internal static readonly Dictionary<string, string> Disciplines = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Formula Car", "Open Wheeler" },
            { "Sports Car", "Sports Car" },
            { "Oval", "Oval" },
            { "Dirt Oval", "Dirt Oval" },
            { "Dirt Road", "Dirt Road" },
            { "Unranked", "Unranked" }
        };

        internal static List<RaceEvent> Parse(string json)
        {
            var rows = new JavaScriptSerializer().Deserialize<List<RaceEvent>>(json);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (rows == null) throw new InvalidDataException("Expected a list of races.");
            foreach (RaceEvent race in rows)
            {
                if (race == null || String.IsNullOrWhiteSpace(race.Id) || !ids.Add(race.Id) ||
                    String.IsNullOrWhiteSpace(race.Name) || String.IsNullOrWhiteSpace(race.Track) ||
                    (!HasValues(race.Cars) && !(race.SeasonRound && race.Cars != null && race.Cars.Length == 0)) ||
                    !HasValues(race.Categories))
                    throw new InvalidDataException("Each race needs a unique ID, name, track, cars and category.");
                race.CarClasses = race.CarClasses ?? new string[0];
                if (race.CarClasses.Any(String.IsNullOrWhiteSpace))
                    throw new InvalidDataException("Car class names must not be blank.");
                if (race.RaceMinutes < 0 || race.RaceLaps < 0 || (race.RaceMinutes > 0 && race.RaceLaps > 0))
                    throw new InvalidDataException("Race duration must be in minutes or laps.");
                if (race.RepeatMinutes < 0 || race.RepeatMinutes > 1440 || race.StartOffsetMinutes < 0 ||
                    (race.RepeatMinutes == 0 ? race.StartOffsetMinutes != 0 :
                        !race.SeasonRound || !String.IsNullOrEmpty(race.StartUtc) ||
                        1440 % race.RepeatMinutes != 0 || race.StartOffsetMinutes >= race.RepeatMinutes))
                    throw new InvalidDataException("Invalid recurring start time.");
                if (!String.IsNullOrEmpty(race.StartUtc))
                {
                    race.Start = ParseUtc(race.StartUtc);
                    if (!String.IsNullOrEmpty(race.RegistrationUtc))
                    {
                        race.Registration = ParseUtc(race.RegistrationUtc);
                        if (race.Registration >= race.Start)
                            throw new InvalidDataException("Registration must open before the start.");
                    }
                }
                else
                {
                    DateTime first, last;
                    if (!String.IsNullOrEmpty(race.RegistrationUtc) ||
                        !DateTime.TryParseExact(race.FirstDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out first) ||
                        !DateTime.TryParseExact(race.LastDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out last) ||
                        first > last)
                        throw new InvalidDataException("A race without a start time needs a valid date range.");
                    race.FirstDay = first;
                    race.LastDay = last;
                }
            }
            return rows;
        }

        internal static IEnumerable<RaceEvent> Upcoming(IEnumerable<RaceEvent> races, DateTimeOffset now,
            string car, string track, string raceType, string carClass, HashSet<string> disciplines)
        {
            return races.Where(race => race.Upcoming(now) &&
                (car == null || race.Cars.Contains(car)) &&
                (carClass == null || race.CarClasses.Contains(carClass)) &&
                (track == null || race.Track == track) &&
                (raceType == null || race.Categories.Contains(raceType)) &&
                (disciplines.Count == 0 || race.Categories.Any(disciplines.Contains)))
                .OrderBy(race => race.Start.HasValue ? race.Start.Value.LocalDateTime : race.FirstDay);
        }

        private static bool HasValues(string[] values)
        {
            return values != null && values.Length > 0 && values.All(x => !String.IsNullOrWhiteSpace(x));
        }

        private static DateTimeOffset ParseUtc(string value)
        {
            DateTimeOffset result;
            if (!DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out result))
                throw new InvalidDataException("Use ISO UTC times, e.g. 2026-11-28T16:00:00Z.");
            return result;
        }
    }
}
