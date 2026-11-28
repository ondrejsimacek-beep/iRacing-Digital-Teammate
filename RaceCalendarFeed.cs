using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DigitalDownforceSimRacing.IRacingTeammate
{
    public sealed class RaceCalendarSnapshot
    {
        public string Revision { get; set; }
        public string Season { get; set; }
        public string Specials { get; set; }
        internal List<RaceEvent> Races { get; set; }
    }

    internal sealed class RaceCalendarFeed
    {
        private const string Repository = "ondrejsimacek-beep/iRacing-Digital-Teammate";
        private const string HeadUrl = "https://api.github.com/repos/" + Repository + "/git/ref/heads/main";
        private const string RawUrl = "https://raw.githubusercontent.com/" + Repository + "/";
        private const int DownloadLimit = 2000000;
        private readonly string cachePath;
        private readonly Func<string, string> download;
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = 10000000 };

        internal RaceCalendarFeed(string directory, Func<string, string> download = null)
        {
            cachePath = Path.Combine(directory, "calendar-cache.json");
            this.download = download ?? Download;
        }

        internal DateTime LastCheckedUtc { get { return File.GetLastWriteTimeUtc(cachePath); } }

        internal RaceCalendarSnapshot LoadCache()
        {
            try
            {
                if (!File.Exists(cachePath) || new FileInfo(cachePath).Length > 10000000) return null;
                return Validate(serializer.Deserialize<RaceCalendarSnapshot>(File.ReadAllText(cachePath)));
            }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        internal RaceCalendarSnapshot Refresh(RaceCalendarSnapshot current)
        {
            var reference = serializer.Deserialize<Dictionary<string, object>>(download(HeadUrl));
            object target, hash;
            var commit = reference != null && reference.TryGetValue("object", out target) ?
                target as Dictionary<string, object> : null;
            string revision = commit != null && commit.TryGetValue("sha", out hash) ? hash as string : null;
            if (!IsRevision(revision)) throw new InvalidDataException("GitHub did not return a valid calendar revision.");
            if (current != null && current.Revision == revision && File.Exists(cachePath))
            {
                File.SetLastWriteTimeUtc(cachePath, DateTime.UtcNow);
                return current;
            }

            string root = RawUrl + revision + "/";
            var snapshot = Validate(new RaceCalendarSnapshot
            {
                Revision = revision,
                Season = download(root + "season-schedule.json"),
                Specials = download(root + "race-schedule.json")
            });
            Save(snapshot);
            return snapshot;
        }

        private static bool IsRevision(string value)
        {
            return value != null && Regex.IsMatch(value, "\\A[0-9a-f]{40}\\z", RegexOptions.CultureInvariant);
        }

        private static RaceCalendarSnapshot Validate(RaceCalendarSnapshot snapshot)
        {
            if (snapshot == null || !IsRevision(snapshot.Revision) || String.IsNullOrWhiteSpace(snapshot.Season) ||
                String.IsNullOrWhiteSpace(snapshot.Specials) || snapshot.Season.Length > DownloadLimit ||
                snapshot.Specials.Length > DownloadLimit)
                throw new InvalidDataException("Calendar download is incomplete.");
            List<RaceEvent> season = RaceSchedule.Parse(snapshot.Season);
            List<RaceEvent> specials = RaceSchedule.Parse(snapshot.Specials);
            if (season.Count < 100 || season.Any(race => !race.SeasonRound) ||
                specials.Any(race => race.SeasonRound) ||
                season.Select(race => race.Id).Intersect(specials.Select(race => race.Id)).Any())
                throw new InvalidDataException("Calendar download contains invalid or missing rounds.");
            specials.AddRange(season);
            snapshot.Races = specials;
            return snapshot;
        }

        private void Save(RaceCalendarSnapshot snapshot)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
            string temp = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(serializer.Serialize(snapshot));
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(cachePath)) File.Replace(temp, cachePath, null);
                else File.Move(temp, cachePath);
            }
            finally
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string Download(string address)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.AllowAutoRedirect = false;
            request.UserAgent = "DDS-iRacing-Digital-Teammate";
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), new UTF8Encoding(false, true)))
            {
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException("Calendar response " + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture));
                var result = new StringBuilder();
                var buffer = new char[4096];
                int count;
                while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (result.Length + count > DownloadLimit) throw new InvalidDataException("Calendar download is too large.");
                    result.Append(buffer, 0, count);
                }
                return result.ToString();
            }
        }
    }
}
