using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using DigitalDownforceSimRacing.IRacingTeammate;

internal static class RaceViewSmoke
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        var reminders = new List<string> { "2026-creventic-992-spa-4", "2026-creventic-992-spa-1" };
        int saves = 0;
        int opened = 0;
        var opening = new DateTimeOffset(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
        var settingsDirectory = Path.Combine(Path.GetDirectoryName(args[0]), Guid.NewGuid().ToString("N"));
        var store = new SettingsStore(settingsDirectory);
        var preferences = new LauncherSettings { ShowRaces = true };
        var definitions = new List<AppDefinition> { new AppDefinition { Key = "smoke-app", CandidatePaths = new string[0] } };
        preferences.Apps.Add(new AppSetting { Key = "smoke-app", Hidden = true, DelaySeconds = 9 });
        Directory.CreateDirectory(settingsDirectory);
        TestCalendarFeed(settingsDirectory, opening);
        using (var host = new Form { ClientSize = new Size(755, 400), BackColor = Livery.Background,
            Font = new Font("Segoe UI", 9), StartPosition = FormStartPosition.Manual, Location = new Point(-30000, -30000) })
        using (var view = new RaceView(settingsDirectory, reminders, preferences.RaceFilters, delegate { opened++; }, opening))
        {
            view.FiltersChanged += delegate { store.Save(preferences); };
            view.RemindersChanged += delegate { saves++; };
            host.Controls.Add(view);
            host.Show();
            Application.DoEvents();
            if (view.TakeDueReminders(opening.AddSeconds(-1)).Count != 0 || reminders.Count != 1)
                throw new Exception("Reminder fired early or an expired reminder survived.");
            if (view.TakeDueReminders(opening).Single().Id != "2026-creventic-992-spa-4" ||
                view.TakeDueReminders(opening.AddMinutes(1)).Count != 0 || saves != 2)
                throw new Exception("Registration reminder must fire once at its opening.");

            var list = view.Controls.OfType<FlowLayoutPanel>().Single(panel => panel.AutoScroll);
            var filters = view.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<Button>()
                .ToDictionary(button => button.AccessibleName);
            Pick(filters["Auto"], "Porsche 911 Cup (992.2)");
            Pick(filters["Trať"], "Spa-Francorchamps");
            Pick(filters["Typ závodu"], "Endurance");
            view.RefreshRows(opening);
            if (list.Controls.Count != 1) throw new Exception("Combined filters did not isolate the future Spa slot.");
            Pick(filters["Typ závodu"], "Vše");
            Pick(filters["Trať"], "Five Flags Speedway");
            view.RefreshRows(opening);
            if (list.Controls.Count != 0) throw new Exception("Mismatched car and track were included.");
            foreach (Button button in filters.Values) Pick(button, "Vše");
            view.RefreshRows(opening);
            var upcoming = list.Controls.Cast<Button>().Select(row => (RaceEvent)row.Tag).ToList();
            if (upcoming.Select(race => race.Name).Distinct().Count() < 140 ||
                upcoming.SelectMany(race => race.Categories).Distinct().Count() != 8)
                throw new Exception("Upcoming list omitted current season disciplines or special events.");
            var hourly = list.Controls.Cast<Button>().First(row =>
                ((RaceEvent)row.Tag).Name.StartsWith("Mini Stock Rookie Series"));
            var repeating = (RaceEvent)hourly.Tag;
            if (repeating.RaceLaps != 35 || repeating.NextStart(opening) != opening.AddMinutes(15) ||
                repeating.NextStart(opening.AddMinutes(15)) != opening.AddMinutes(45) ||
                !hourly.Text.Contains("35 kol   ·   Start za 15 min"))
                throw new Exception("Recurring starts must roll forward with the published offset and lap count.");
            Pick(filters["Třída aut"], "GT3");
            Pick(filters["Typ závodu"], "Endurance");
            view.RefreshRows(opening);
            var gt3 = list.Controls.Cast<Button>().Select(row => (RaceEvent)row.Tag).ToList();
            var imsa = gt3.FirstOrDefault(race => race.Name == "IMSA Endurance Series");
            if (imsa == null || !imsa.CarClasses.Contains("LMP2") || !imsa.CarClasses.Contains("GTP") ||
                gt3.Any(race => !race.CarClasses.Contains("GT3")) ||
                !gt3.Any(race => race.Name.StartsWith("GT Endurance Series") && race.Start == opening.AddHours(4)))
                throw new Exception("GT3 must include multiclass IMSA and the published Sebring slot.");
            var imsaRow = list.Controls.Cast<Button>().First(row => row.Tag == imsa);
            if (!imsaRow.Text.Contains("2 h 40 min   ·   Start za 3 h"))
                throw new Exception("The IMSA row must show its published duration and start countdown.");
            view.TakeDueReminders(opening.AddMinutes(1));
            if (!imsaRow.Text.Contains("Start za 2 h 59 min"))
                throw new Exception("The live timer must update the countdown on the existing row.");
            reminders.Add(imsa.Id);
            if (imsa.Registration.HasValue || view.TakeDueReminders(opening.AddHours(2).AddMinutes(29)).Count != 0 ||
                view.TakeDueReminders(opening.AddHours(2).AddMinutes(30)).Single() != imsa ||
                view.TakeDueReminders(opening.AddHours(2).AddMinutes(31)).Count != 0)
                throw new Exception("Unconfirmed registration must trigger one start reminder, 30 minutes before.");
            view.RefreshRows(opening);
            Pick(filters["Třída aut"], "LMP2");
            view.RefreshRows(opening);
            if (!list.Controls.Cast<Button>().Any(row => row.Tag == imsa))
                throw new Exception("The same multiclass IMSA slot must also appear under LMP2.");
            Pick(filters["Třída aut"], "GTP");
            view.RefreshRows(opening);
            var gtp = list.Controls.Cast<Button>().Select(row => (RaceEvent)row.Tag).ToList();
            if (!gtp.Contains(imsa) || gtp.Any(race => race.Name.StartsWith("GT Endurance Series")))
                throw new Exception("GTP must include the IMSA Sebring slot and exclude the GT3-only Sebring race.");
            Pick(filters["Hlavní kategorie"], "Sports Car");
            view.RefreshRows(opening);
            if (!list.Controls.Cast<Button>().Any(row => row.Tag == imsa))
                throw new Exception("Sports Car must combine with GTP and Endurance.");
            Pick(filters["Hlavní kategorie"], "Open Wheeler");
            view.RefreshRows(opening);
            if (!list.Controls.Cast<Button>().Any(row => row.Tag == imsa))
                throw new Exception("Adding Open Wheeler must keep Sports Car and the GTP filter.");
            Pick(filters["Třída aut"], "Vše");
            Pick(filters["Typ závodu"], "Vše");
            view.RefreshRows(opening);
            var combined = list.Controls.Cast<Button>().Select(row => (RaceEvent)row.Tag).ToList();
            if (!combined.Contains(imsa) || !combined.Any(race => race.Categories.Contains("Formula Car")) ||
                combined.Any(race => !race.Categories.Contains("Formula Car") && !race.Categories.Contains("Sports Car")))
                throw new Exception("The combined filter must include both selected disciplines and exclude others.");
            Pick(filters["Třída aut"], "GTP");
            Pick(filters["Typ závodu"], "Endurance");
            Pick(filters["Hlavní kategorie"], "Sports Car");
            view.RefreshRows(opening);
            if (list.Controls.Count != 0) throw new Exception("Open Wheeler must exclude IMSA.");
            Pick(filters["Třída aut"], "Vše");
            Pick(filters["Typ závodu"], "Vše");
            view.RefreshRows(opening);
            var formula = list.Controls.Cast<Button>().Select(row => (RaceEvent)row.Tag).ToList();
            if (formula.Count == 0 || formula.Any(race => !race.Categories.Contains("Formula Car")))
                throw new Exception("Open Wheeler must map to the Formula Car discipline.");
            Pick(filters["Hlavní kategorie"], "Vše");
            Pick(filters["Hlavní kategorie"], "Oval");
            Pick(filters["Typ závodu"], "Special Events");
            view.RefreshRows(opening);
            if (!list.Controls.Cast<Button>().Any(row => ((RaceEvent)row.Tag).Name == "Winter Derby"))
                throw new Exception("Oval must include the bundled Winter Derby special event.");
            Pick(filters["Hlavní kategorie"], "Vše");
            view.RefreshRows(opening);
            var buttons = view.Controls.OfType<FlowLayoutPanel>().Single(panel => !panel.AutoScroll).Controls.OfType<Button>().ToArray();
            buttons[1].PerformClick();
            if (opened != 1) throw new Exception("The Open iRacing action was not invoked.");
            var selected = (Button)list.Controls[1];
            if (selected.Text.Contains("Start za"))
                throw new Exception("Date-only events must not show a countdown.");
            selected.PerformClick();
            view.RefreshRows(opening);
            if (selected.FlatAppearance.BorderSize != 1 ||
                !view.Controls.OfType<Label>().Any(label => label.Text.Contains("Přesný start")))
                throw new Exception("Clicking a race must select the row and show registration details.");
            if (buttons[0].Enabled) throw new Exception("A reminder was offered without a registration time.");
            Pick(filters["Hlavní kategorie"], "Sports Car");
            Pick(filters["Hlavní kategorie"], "Open Wheeler");
            Pick(filters["Třída aut"], "GT3");
            Pick(filters["Typ závodu"], "Endurance");
            view.RefreshRows(opening);
            using (var bitmap = new Bitmap(host.Width, host.Height))
            {
                host.DrawToBitmap(bitmap, new Rectangle(Point.Empty, host.Size));
                bitmap.Save(args[0], System.Drawing.Imaging.ImageFormat.Png);
            }
            var restored = new SettingsStore(settingsDirectory).Load(definitions);
            if (!restored.ShowRaces || !restored.Apps.Single().Hidden || restored.Apps.Single().DelaySeconds != 9 ||
                !restored.RaceFilters.Disciplines.SequenceEqual(new[] { "Formula Car", "Sports Car" }) ||
                restored.RaceFilters.CarClass != "GT3" || restored.RaceFilters.RaceType != "Endurance")
                throw new Exception("The visible tab, app preferences and race filters must survive a restart.");
            using (var restarted = new RaceView(settingsDirectory, restored.RaceReminders, restored.RaceFilters, delegate { }, opening))
            {
                var restoredList = restarted.Controls.OfType<FlowLayoutPanel>().Single(panel => panel.AutoScroll);
                if (!list.Controls.Cast<Button>().Select(row => ((RaceEvent)row.Tag).Id).SequenceEqual(
                    restoredList.Controls.Cast<Button>().Select(row => ((RaceEvent)row.Tag).Id)))
                    throw new Exception("The reopened race view must immediately apply saved filters.");
            }
            var profile = Path.Combine(settingsDirectory, "settings.xml");
            File.WriteAllText(profile, "<interrupted");
            var recovered = new SettingsStore(settingsDirectory).Load(definitions);
            if (!recovered.ShowRaces || recovered.RaceFilters.CarClass != "GT3" || !recovered.Apps.Single().Hidden)
                throw new Exception("An invalid profile must be recovered from its last good copy.");
            File.WriteAllText(profile, "<preserve this");
            File.WriteAllText(profile + ".bak", "<and this");
            var brokenStore = new SettingsStore(settingsDirectory);
            brokenStore.Save(brokenStore.Load(definitions));
            if (brokenStore.Error == null || File.ReadAllText(profile) != "<preserve this" ||
                File.ReadAllText(profile + ".bak") != "<and this")
                throw new Exception("Loading an unrecoverable profile must preserve both files and report the error.");
        }
        File.Delete(Path.Combine(settingsDirectory, "settings.xml"));
        File.Delete(Path.Combine(settingsDirectory, "settings.xml.bak"));
        Directory.Delete(settingsDirectory);
        Console.WriteLine("PASS: calendar refresh, offline cache, live race filters, settings and reminders.");
    }

    private static void TestCalendarFeed(string directory, DateTimeOffset opening)
    {
        string season, specials;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SeasonSchedule"))
        using (var reader = new StreamReader(stream)) season = reader.ReadToEnd();
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("RaceSchedule"))
        using (var reader = new StreamReader(stream)) specials = reader.ReadToEnd();
        string revision = new string('a', 40);
        var downloads = new List<string>();
        var feed = new RaceCalendarFeed(directory, url =>
        {
            downloads.Add(url);
            if (url.EndsWith("/main")) return "{\"object\":{\"sha\":\"" + revision + "\"}}";
            if (!url.Contains("/" + revision + "/")) throw new Exception("Both feeds must use the same pinned revision.");
            return url.EndsWith("season-schedule.json") ? season : specials;
        });
        string cache = Path.Combine(directory, "calendar-cache.json");
        RaceCalendarSnapshot original = feed.Refresh(null);
        if (downloads.Count != 3 || original.Races.Count < 100 ||
            !Object.ReferenceEquals(original, feed.Refresh(original)) || downloads.Count != 4 ||
            feed.LoadCache().Revision != revision)
            throw new Exception("Calendar should be cached and unchanged revisions should skip data downloads.");
        revision = new string('b', 40);
        specials = specials.Replace("Creventic 992 Endurance Cup", "Updated Creventic 992 Endurance Cup");
        RaceCalendarSnapshot updated = feed.Refresh(original);
        if (!updated.Races.Any(race => race.Name == "Updated Creventic 992 Endurance Cup") || updated.Revision != revision)
            throw new Exception("A new calendar revision must replace the old races.");

        using (var offline = new RaceView(directory, new List<string>(),
            new RaceFilterSettings { CarClass = "Porsche Cup", Track = "Spa-Francorchamps" }, delegate { }, opening))
        {
            var list = offline.Controls.OfType<FlowLayoutPanel>().Single(panel => panel.AutoScroll);
            if (list.Controls.Count != 1 || !list.Controls[0].Text.Contains("Updated Creventic"))
                throw new Exception("The offline app must open with cached data and restored filters.");
        }
        string saved = File.ReadAllText(cache);
        revision = new string('c', 40);
        season = "[]";
        try
        {
            feed.Refresh(updated);
            throw new Exception("An incomplete calendar was accepted.");
        }
        catch (InvalidDataException) { }
        if (saved != File.ReadAllText(cache)) throw new Exception("An invalid download changed the last good calendar.");
        File.WriteAllText(cache, "{}");
        if (feed.LoadCache() != null) throw new Exception("An invalid cache must fall back to bundled data.");
        File.Delete(cache);
    }

    private static void Pick(Button filter, string value)
    {
        filter.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == value).PerformClick();
    }
}
