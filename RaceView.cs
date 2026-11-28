using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace DigitalDownforceSimRacing.IRacingTeammate
{
    internal sealed class RaceView : TableLayoutPanel
    {
        private List<RaceEvent> races;
        private readonly RaceCalendarFeed calendarFeed;
        private RaceCalendarSnapshot calendarSnapshot;
        private DateTime nextCalendarCheckUtc;
        private bool checkingCalendar;
        private string calendarStatus;
        private readonly string customSchedulePath;
        private readonly List<string> reminders;
        private readonly RaceFilterSettings filterSettings;
        private Button cars, carClasses, tracks, raceTypes;
        private TableLayoutPanel filters;
        private readonly HashSet<string> selectedDisciplines = new HashSet<string>(StringComparer.Ordinal);
        private readonly FlowLayoutPanel raceList;
        private RaceEvent selectedRace;
        private readonly Label hint, status;
        private readonly Button reminder, refreshCalendar;
        private string scheduleError;
        private static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");
        private DateTimeOffset nextRefreshAt;
        public event Action RemindersChanged;
        public event Action FiltersChanged;

        internal RaceView(string settingsDirectory, List<string> reminders, RaceFilterSettings filterSettings,
            Action openIRacing, DateTimeOffset? initialTime = null)
        {
            this.reminders = reminders;
            this.filterSettings = filterSettings;
            if (filterSettings.Disciplines != null)
                selectedDisciplines.UnionWith(filterSettings.Disciplines.Where(value => value != null &&
                    RaceSchedule.Disciplines.ContainsKey(value)));
            customSchedulePath = Path.Combine(settingsDirectory, "race-schedule.json");
            calendarFeed = new RaceCalendarFeed(settingsDirectory);
            calendarSnapshot = calendarFeed.LoadCache();
            if (calendarSnapshot != null)
            {
                DateTime checkedUtc = calendarFeed.LastCheckedUtc;
                if (checkedUtc <= DateTime.UtcNow) nextCalendarCheckUtc = checkedUtc.AddDays(1);
            }
            LoadRaces();

            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            ColumnCount = 1;
            RowCount = 5;
            RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
            RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            DateTimeOffset now = initialTime ?? DateTimeOffset.UtcNow;
            RebuildFilters(now);

            status = MakeLabel();
            Controls.Add(status, 0, 1);
            raceList = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, AutoScroll = true,
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AccessibleName = "Nadcházející závody"
            };
            raceList.Resize += delegate { ResizeRaceRows(); };
            Controls.Add(raceList, 0, 2);

            hint = MakeLabel();
            Controls.Add(hint, 0, 3);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            reminder = new LiveryButton("Připomenout registraci", Livery.SurfaceLight, Livery.Text, 182);
            var open = new LiveryButton("Otevřít iRacing", Livery.Gold, Livery.Text, 135);
            refreshCalendar = new LiveryButton("Obnovit rozpis", Livery.SurfaceLight, Livery.Text, 138);
            actions.Controls.Add(reminder);
            actions.Controls.Add(open);
            actions.Controls.Add(refreshCalendar);
            Controls.Add(actions, 0, 4);
            open.Click += delegate { openIRacing(); };
            refreshCalendar.Click += delegate { CheckCalendar(false); };
            reminder.Click += delegate
            {
                RaceEvent race = selectedRace;
                if (race == null || !race.ReminderAt.HasValue || DateTimeOffset.UtcNow >= race.ReminderAt.Value) return;
                if (!reminders.Remove(race.Id)) reminders.Add(race.Id);
                if (RemindersChanged != null) RemindersChanged();
                UpdateSelection(DateTimeOffset.UtcNow);
            };
            RefreshRows(now);
        }

        private static List<RaceEvent> ReadBundled(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
                return RaceSchedule.Parse(reader.ReadToEnd());
        }

        private void LoadRaces()
        {
            races = calendarSnapshot == null ? ReadBundled("RaceSchedule").Concat(ReadBundled("SeasonSchedule")).ToList() :
                new List<RaceEvent>(calendarSnapshot.Races);
            scheduleError = null;
            if (!File.Exists(customSchedulePath)) return;
            try
            {
                List<RaceEvent> custom = RaceSchedule.Parse(File.ReadAllText(customSchedulePath));
                var bundled = races.ToDictionary(race => race.Id);
                foreach (RaceEvent race in custom)
                {
                    RaceEvent original;
                    if (!race.Categories.Any(RaceSchedule.Disciplines.ContainsKey) &&
                        bundled.TryGetValue(race.Id, out original))
                        race.Categories = race.Categories.Concat(original.Categories.Where(RaceSchedule.Disciplines.ContainsKey)).ToArray();
                }
                var ids = new HashSet<string>(custom.Select(race => race.Id));
                races.RemoveAll(race => ids.Contains(race.Id));
                races.AddRange(custom);
            }
            catch (Exception) { scheduleError = "Vlastní rozpis nelze načíst. Zkontroluj soubor race-schedule.json."; }
        }

        private void RebuildFilters(DateTimeOffset now)
        {
            if (filters != null) filters.Dispose();
            filters = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, Margin = Padding.Empty };
            for (int i = 0; i < 4; i++) filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            filters.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var upcoming = races.Where(race => race.Upcoming(now)).ToList();
            Button disciplines = AddFilter(filters, 0, 0, "Hlavní kategorie", RaceSchedule.Disciplines.Keys,
                value => RaceSchedule.Disciplines[value], selectedDisciplines);
            disciplines.BackColor = Livery.Surface;
            disciplines.FlatAppearance.BorderColor = Livery.Gold;
            disciplines.FlatAppearance.BorderSize = 1;
            disciplines.TextAlign = ContentAlignment.MiddleLeft;
            disciplines.Padding = new Padding(12, 0, 12, 0);
            filters.SetColumnSpan(disciplines, filters.ColumnCount);
            carClasses = AddFilter(filters, 0, 1, "Třída aut", upcoming.SelectMany(race => race.CarClasses),
                initialValue: filterSettings.CarClass);
            cars = AddFilter(filters, 1, 1, "Auto", upcoming.SelectMany(race => race.Cars), initialValue: filterSettings.Car);
            tracks = AddFilter(filters, 2, 1, "Trať", upcoming.Select(race => race.Track), initialValue: filterSettings.Track);
            raceTypes = AddFilter(filters, 3, 1, "Typ závodu", upcoming.SelectMany(race => race.Categories)
                .Where(category => !RaceSchedule.Disciplines.ContainsKey(category)), initialValue: filterSettings.RaceType);
            Controls.Add(filters, 0, 0);
        }

        internal void CheckCalendar(bool automatic)
        {
            Form host = FindForm();
            if (host == null || checkingCalendar || (automatic && DateTime.UtcNow < nextCalendarCheckUtc)) return;
            checkingCalendar = true;
            refreshCalendar.Enabled = false;
            refreshCalendar.Text = "Ověřuji rozpis…";
            RaceCalendarSnapshot previous = calendarSnapshot;
            ThreadPool.QueueUserWorkItem(delegate
            {
                RaceCalendarSnapshot result = null;
                try { result = calendarFeed.Refresh(previous); }
                catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("Race calendar refresh failed: " + ex.Message); }
                try
                {
                    host.BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        checkingCalendar = false;
                        refreshCalendar.Enabled = true;
                        refreshCalendar.Text = "Obnovit rozpis";
                        nextCalendarCheckUtc = DateTime.UtcNow.AddHours(result == null ? 1 : 24);
                        if (!automatic)
                            calendarStatus = result == null ? "Obnovení selhalo. Zobrazuje se poslední dostupný rozpis." :
                                Object.ReferenceEquals(result, previous) ? "Na GitHubu je stejný rozpis." : "Rozpis byl obnoven.";
                        else if (result != null)
                            calendarStatus = null;
                        if (result != null && !Object.ReferenceEquals(result, previous))
                        {
                            string selectedId = selectedRace == null ? null : selectedRace.Id;
                            calendarSnapshot = result;
                            LoadRaces();
                            selectedRace = races.FirstOrDefault(race => race.Id == selectedId);
                            RebuildFilters(DateTimeOffset.UtcNow);
                        }
                        RefreshRows(DateTimeOffset.UtcNow);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        internal void RefreshRows(DateTimeOffset now)
        {
            nextRefreshAt = now.AddSeconds(-now.Second).AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond)).AddMinutes(1);
            var visible = RaceSchedule.Upcoming(races, now, cars.Tag as string, tracks.Tag as string,
                raceTypes.Tag as string, carClasses.Tag as string, selectedDisciplines).ToList();
            if (!visible.Contains(selectedRace)) selectedRace = null;
            if (!visible.SequenceEqual(raceList.Controls.Cast<Button>().Select(row => (RaceEvent)row.Tag)))
            {
                raceList.SuspendLayout();
                foreach (Control row in raceList.Controls.Cast<Control>().ToArray()) row.Dispose();
                foreach (RaceEvent race in visible)
                {
                    var row = new LiveryButton("", Livery.Surface, Livery.Text, 300)
                    {
                        Tag = race, Height = 68, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                        Padding = new Padding(12, 0, 8, 0), Margin = new Padding(0, 0, 0, 4)
                    };
                    row.Click += delegate
                    {
                        selectedRace = race;
                        UpdateSelection(DateTimeOffset.UtcNow);
                    };
                    raceList.Controls.Add(row);
                }
                ResizeRaceRows();
                raceList.ResumeLayout();
            }
            foreach (Button row in raceList.Controls)
            {
                var race = (RaceEvent)row.Tag;
                DateTimeOffset? start = race.NextStart(now);
                if (start.HasValue && start.Value < nextRefreshAt) nextRefreshAt = start.Value;
                string caption = FormatRace(race, now, start);
                if (row.Text != caption) row.Text = caption;
            }
            status.Text = scheduleError ?? calendarStatus ?? (visible.Count == 0 ? "Žádné termíny pro tento výběr. Zkus změnit filtry." :
                "Termíny: " + visible.Count + "   ·   Přesné časy jsou místní.");
            UpdateSelection(now);
        }

        internal List<RaceEvent> TakeDueReminders(DateTimeOffset now)
        {
            var due = new List<RaceEvent>();
            bool changed = false;
            foreach (RaceEvent race in races)
            {
                if (!reminders.Contains(race.Id)) continue;
                bool upcoming = race.Upcoming(now);
                bool ready = upcoming && race.ReminderAt.HasValue && now >= race.ReminderAt.Value;
                if (ready) due.Add(race);
                if (!upcoming || ready) changed |= reminders.Remove(race.Id);
            }
            if (changed && RemindersChanged != null) RemindersChanged();
            if (Visible && (changed || now >= nextRefreshAt)) RefreshRows(now);
            return due;
        }

        private void ResizeRaceRows()
        {
            foreach (Control row in raceList.Controls)
                row.Width = Math.Max(1, raceList.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        }

        private void UpdateSelection(DateTimeOffset now)
        {
            RaceEvent race = selectedRace;
            foreach (Button row in raceList.Controls)
            {
                row.FlatAppearance.BorderColor = Livery.GoldBright;
                row.FlatAppearance.BorderSize = row.Tag == race ? 1 : 0;
            }
            reminder.Enabled = race != null && race.ReminderAt.HasValue && now < race.ReminderAt.Value;
            reminder.Text = race != null && reminders.Contains(race.Id) ? "Zrušit připomínku" :
                race != null && !race.Registration.HasValue ? "Připomenout závod" : "Připomenout registraci";
            hint.Text = race == null ? "" : race.Registration.HasValue ?
                "Otevření registrace " + race.Registration.Value.LocalDateTime.ToString("d.M. HH:mm", Czech) :
                race.Start.HasValue ? "Registraci ověř v iRacing · připomínka 30 min před startem" :
                !String.IsNullOrWhiteSpace(race.Cadence) ? "Rozpis iRacing · " + race.Cadence :
                "Přesný start zatím není v rozpisu.";
        }

        private Button AddFilter(TableLayoutPanel filters, int column, int row, string title,
            IEnumerable<string> values, Func<string, string> displayValue = null, HashSet<string> selection = null,
            string initialValue = null)
        {
            string caption = title + " · ";
            if (displayValue != null) caption = title + "  ▾  ";
            Func<string, string> label = value => displayValue == null ? value : displayValue(value);
            Func<string> currentLabel = delegate
            {
                return selection == null ? initialValue ?? "Vše" : selection.Count == 0 ? "Vše" :
                    String.Join(" + ", selection.Select(label).OrderBy(name => name));
            };
            var button = new LiveryButton(caption + currentLabel(), Livery.SurfaceLight, Livery.Text, 150)
            {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 6),
                AccessibleName = title, AutoEllipsis = true, Tag = initialValue
            };
            var menu = new ContextMenuStrip();
            if (selection != null)
                menu.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
                {
                    if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
                };
            button.ContextMenuStrip = menu;
            button.Disposed += delegate { menu.Dispose(); };
            if (initialValue != null) values = values.Concat(new[] { initialValue });
            foreach (string value in new string[] { null }.Concat(values.Distinct().OrderBy(label)))
            {
                string text = value == null ? "Vše" : label(value);
                var item = new ToolStripMenuItem(text) { Checked = selection == null ? value == initialValue :
                    value == null ? selection.Count == 0 : selection.Contains(value), Tag = value };
                item.Click += delegate
                {
                    if (selection == null)
                    {
                        button.Tag = value;
                        initialValue = value;
                        foreach (ToolStripMenuItem choice in menu.Items) choice.Checked = choice == item;
                    }
                    else
                    {
                        if (value == null) selection.Clear();
                        else if (!selection.Add(value)) selection.Remove(value);
                        foreach (ToolStripMenuItem choice in menu.Items)
                            choice.Checked = choice.Tag == null ? selection.Count == 0 :
                                selection.Contains((string)choice.Tag);
                    }
                    button.Text = caption + currentLabel();
                    button.AccessibleDescription = button.Text;
                    filterSettings.Disciplines = selectedDisciplines.OrderBy(name => name).ToList();
                    filterSettings.CarClass = carClasses.Tag as string;
                    filterSettings.Car = cars.Tag as string;
                    filterSettings.Track = tracks.Tag as string;
                    filterSettings.RaceType = raceTypes.Tag as string;
                    if (FiltersChanged != null) FiltersChanged();
                    calendarStatus = null;
                    RefreshRows(DateTimeOffset.UtcNow);
                };
                menu.Items.Add(item);
            }
            button.Click += delegate { menu.Show(button, new Point(0, button.Height)); };
            filters.Controls.Add(button, column, row);
            return button;
        }

        private static Label MakeLabel()
        {
            return new Label { Dock = DockStyle.Fill, ForeColor = Livery.Silver, AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
        }

        private static string FormatRace(RaceEvent race, DateTimeOffset now, DateTimeOffset? start)
        {
            string lineup = String.Join(", ", race.CarClasses.Length > 0 ? race.CarClasses : race.Cars);
            string duration = race.RaceMinutes > 0 ? FormatMinutes(race.RaceMinutes) :
                race.RaceLaps > 0 ? race.RaceLaps + (race.RaceLaps == 1 ? " kolo" : race.RaceLaps < 5 ? " kola" : " kol") +
                    (race.FeatureRace ? " (finále)" : "") : "Délka neuvedena";
            int minutesUntilStart = start.HasValue ? (int)Math.Ceiling((start.Value - now).TotalMinutes) : 0;
            string countdown = start.HasValue ? "   ·   Start za " + (minutesUntilStart >= 1440 ?
                minutesUntilStart / 1440 + " d " + minutesUntilStart % 1440 / 60 + " h" :
                FormatMinutes(minutesUntilStart)) : "";
            return FormatStart(race, start) + "   |   " + race.Name + "\r\n" +
                race.Track + (lineup.Length > 0 ? "   ·   " + lineup : "") + "\r\n" + duration + countdown;
        }

        private static string FormatMinutes(int minutes)
        {
            if (minutes < 60) return minutes + " min";
            return minutes / 60 + " h" + (minutes % 60 == 0 ? "" : " " + minutes % 60 + " min");
        }

        private static string FormatStart(RaceEvent race, DateTimeOffset? start)
        {
            if (start.HasValue) return start.Value.LocalDateTime.ToString("ddd d.M. HH:mm", Czech);
            string first = race.FirstDay.ToString("d.M.", Czech);
            return race.FirstDay == race.LastDay ? first : first + " – " + race.LastDay.ToString("d.M.", Czech);
        }
    }
}
