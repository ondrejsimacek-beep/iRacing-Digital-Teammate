using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DigitalDownforceSimRacing.IRacingTeammate
{
    public static class Livery
    {
        public static readonly Color Background = Color.FromArgb(13, 15, 23);
        public static readonly Color Sidebar = Color.FromArgb(16, 18, 28);
        public static readonly Color Surface = Color.FromArgb(22, 25, 36);
        public static readonly Color SurfaceLight = Color.FromArgb(31, 35, 49);
        public static readonly Color Carbon = Color.FromArgb(10, 12, 19);
        public static readonly Color Gold = Color.FromArgb(119, 79, 184);
        public static readonly Color GoldBright = Color.FromArgb(178, 126, 226);
        public static readonly Color Silver = Color.FromArgb(215, 224, 239);
        public static readonly Color Blue = Color.FromArgb(69, 157, 210);
        public static readonly Color Text = Color.FromArgb(241, 244, 250);
        public static readonly Color Muted = Color.FromArgb(145, 153, 171);
        public static readonly Color Border = Color.FromArgb(47, 47, 65);
        public static readonly Color Success = Color.FromArgb(46, 212, 184);
        public static readonly Color Error = Color.FromArgb(255, 92, 122);
    }

    public class LauncherForm : Form
    {
        private readonly List<AppDefinition> definitions;
        private readonly SettingsStore store;
        private readonly SessionJournal journal;
        private readonly LauncherSettings settings;
        private readonly ProcessController processes;
        private readonly Dictionary<string, AppCard> cards;
        private readonly HashSet<string> externalCleanupForSession = new HashSet<string>();
        private readonly FlowLayoutPanel cardsFlow;
        private readonly RaceView raceView;
        private readonly Action<bool> showRaces;
        private readonly Label activityLabel;
        private readonly Label stackStatusLabel;
        private readonly LiveryButton startButton;
        private readonly LiveryButton stopButton;
        private readonly LiveryButton hiddenButton;
        private LiveryButton startupButton;
        private LiveryButton updateButton;
        private LiveryButton autoModeButton;
        private Label sidebarSessionState;
        private Label sidebarStackState;
        private Label sidebarAutoState;
        private readonly System.Windows.Forms.Timer refreshTimer;
        private readonly System.Windows.Forms.Timer automaticUpdateTimer;
        private volatile bool operationRunning;
        private volatile bool autoTransitionRunning;
        private bool showHidden;
        private readonly AutoModeLifecycle autoLifecycle = new AutoModeLifecycle();
        private readonly bool previewMode;
        private readonly bool startMinimized;
        private NotifyIcon trayIcon;
        private ToolStripMenuItem updateAvailableMenuItem;
        private UpdateCheckResult pendingUpdate;
        private bool exitRequested;
        private bool trayHintShown;
        private bool raceBalloon;

        public LauncherForm(bool previewMode, bool startMinimized)
        {
            this.previewMode = previewMode;
            this.startMinimized = startMinimized;
            definitions = AppCatalog.Create();
            store = new SettingsStore();
            settings = store.Load(definitions);
            journal = new SessionJournal(store.DirectoryPath);
            processes = new ProcessController();
            processes.RestartAdopted += delegate(AppDefinition definition)
            {
                journal.Record(definition.Name + " restarted after an update; replacement is managed.");
            };
            cards = new Dictionary<string, AppCard>();

            Text = "iRacing Digital Teammate — Digital Downforce Sim Racing";
            Size = new Size(1280, 820);
            MinimumSize = new Size(1080, 700);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Livery.Background;
            ForeColor = Livery.Text;
            Font = new Font("Segoe UI", 9F);
            Icon = CreateAppIcon();
            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Opacity = 0D;
            }

            TableLayoutPanel shell = new TableLayoutPanel();
            shell.Dock = DockStyle.Fill;
            shell.ColumnCount = 2;
            shell.RowCount = 1;
            shell.BackColor = Livery.Background;
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 236F));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            Controls.Add(shell);

            shell.Controls.Add(BuildSidebar(), 0, 0);

            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.Padding = new Padding(28, 24, 28, 20);
            main.BackColor = Livery.Background;
            main.RowCount = 4;
            main.ColumnCount = 1;
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 166F));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            shell.Controls.Add(main, 1, 0);

            HeroPanel hero = new HeroPanel();
            hero.Dock = DockStyle.Fill;
            hero.Margin = new Padding(0, 0, 0, 14);
            main.Controls.Add(hero, 0, 0);

            var viewButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            var appsButton = new LiveryButton("Aplikace", Livery.SurfaceLight, Livery.Text, 118);
            var racesButton = new LiveryButton("Závody", Livery.SurfaceLight, Livery.Text, 118);
            viewButtons.Controls.Add(appsButton);
            viewButtons.Controls.Add(racesButton);
            main.Controls.Add(viewButtons, 0, 1);

            var content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            main.Controls.Add(content, 0, 2);
            var appsView = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            appsView.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
            appsView.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            content.Controls.Add(appsView);
            raceView = new RaceView(store.DirectoryPath, settings.RaceReminders, settings.RaceFilters, OpenIRacingForRace);
            raceView.RemindersChanged += SaveSettings;
            raceView.FiltersChanged += SaveSettings;
            content.Controls.Add(raceView);
            showRaces = delegate(bool show)
            {
                appsView.Visible = !show;
                raceView.Visible = show;
                appsButton.ForeColor = show ? Livery.Text : Livery.GoldBright;
                racesButton.ForeColor = show ? Livery.GoldBright : Livery.Text;
                appsButton.FlatAppearance.BorderSize = show ? 0 : 1;
                racesButton.FlatAppearance.BorderSize = show ? 1 : 0;
                appsButton.FlatAppearance.BorderColor = Livery.Gold;
                racesButton.FlatAppearance.BorderColor = Livery.Gold;
                if (show)
                {
                    raceView.BringToFront();
                    raceView.RefreshRows(DateTimeOffset.UtcNow);
                }
            };
            appsButton.Click += delegate { SelectView(false); };
            racesButton.Click += delegate { SelectView(true); };
            showRaces(!previewMode && settings.ShowRaces);

            Panel actions = new Panel();
            actions.Dock = DockStyle.Fill;
            actions.BackColor = Livery.Background;
            appsView.Controls.Add(actions, 0, 0);

            stackStatusLabel = new Label();
            stackStatusLabel.Text = "RACE STACK";
            stackStatusLabel.ForeColor = Livery.Muted;
            stackStatusLabel.Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
            stackStatusLabel.AutoSize = true;
            stackStatusLabel.Location = new Point(0, 4);
            actions.Controls.Add(stackStatusLabel);

            Label sectionTitle = new Label();
            sectionTitle.Text = "Your software lineup";
            sectionTitle.ForeColor = Livery.Text;
            sectionTitle.Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold);
            sectionTitle.AutoSize = true;
            sectionTitle.Location = new Point(-1, 24);
            actions.Controls.Add(sectionTitle);

            FlowLayoutPanel actionButtons = new FlowLayoutPanel();
            actionButtons.Dock = DockStyle.Right;
            actionButtons.Width = 555;
            actionButtons.FlowDirection = FlowDirection.RightToLeft;
            actionButtons.WrapContents = false;
            actionButtons.Padding = new Padding(0, 11, 0, 10);
            actionButtons.BackColor = Livery.Background;
            actions.Controls.Add(actionButtons);

            startButton = new LiveryButton("START RACE STACK", Livery.Gold, Color.FromArgb(18, 18, 18), 176);
            startButton.Click += delegate { StartStack(); };
            actionButtons.Controls.Add(startButton);

            stopButton = new LiveryButton("STOP LAUNCHED", Livery.SurfaceLight, Livery.Text, 145);
            stopButton.Click += delegate { StopStack(); };
            actionButtons.Controls.Add(stopButton);

            LiveryButton scanButton = new LiveryButton("RESCAN", Livery.SurfaceLight, Livery.Silver, 96);
            scanButton.Click += delegate { Rescan(); };
            actionButtons.Controls.Add(scanButton);

            hiddenButton = new LiveryButton("HIDDEN", Livery.SurfaceLight, Livery.Silver, 104);
            hiddenButton.Click += delegate
            {
                showHidden = !showHidden;
                ApplyHiddenFilter();
            };
            actionButtons.Controls.Add(hiddenButton);

            cardsFlow = new FlowLayoutPanel();
            cardsFlow.Dock = DockStyle.Fill;
            cardsFlow.AutoScroll = true;
            cardsFlow.WrapContents = true;
            cardsFlow.BackColor = Livery.Background;
            cardsFlow.Padding = new Padding(0, 2, 0, 8);
            cardsFlow.Margin = new Padding(0);
            appsView.Controls.Add(cardsFlow, 0, 1);
            cardsFlow.Resize += delegate { ResizeCards(); };

            foreach (AppDefinition definition in definitions)
            {
                AppSetting setting = FindSetting(definition.Key);
                AppCard card = new AppCard(definition, setting, previewMode);
                card.LaunchRequested += delegate(object sender, EventArgs e)
                {
                    AppCard clicked = (AppCard)sender;
                    StartApps(new List<AppDefinition> { clicked.Definition });
                };
                card.ToggleChanged += delegate { SaveSettings(); UpdateStackStatus(); };
                card.ExternalStopChanged += delegate(object sender, EventArgs e)
                {
                    AppCard changed = (AppCard)sender;
                    if (changed.Setting.StopExternalAfterSession && changed.Definition.Key == "simconnectmanager")
                    {
                        string error;
                        if (!ElevatedTaskBridge.EnsureExternalStopConfigured(out error))
                        {
                            changed.SetExternalStop(false);
                            MessageBox.Show(this, "SimConnect cleanup needs one-time Windows approval.\n\n" + error,
                                "iRacing Digital Teammate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                    }
                    store.Save(settings);
                };
                card.BrowseRequested += delegate(object sender, EventArgs e) { BrowseFor((AppCard)sender); };
                card.HideRequested += delegate(object sender, EventArgs e)
                {
                    AppCard changed = (AppCard)sender;
                    changed.Setting.Hidden = !changed.Setting.Hidden;
                    store.Save(settings);
                    ApplyHiddenFilter();
                };
                cards[definition.Key] = card;
                cardsFlow.Controls.Add(card);
            }

            Panel activity = new Panel();
            activity.Dock = DockStyle.Fill;
            activity.BackColor = Livery.Sidebar;
            activity.Padding = new Padding(14, 9, 14, 0);
            main.Controls.Add(activity, 0, 3);

            Label activityDot = new Label();
            activityDot.Text = "●";
            activityDot.ForeColor = Livery.Gold;
            activityDot.AutoSize = true;
            activityDot.Location = new Point(13, 11);
            activity.Controls.Add(activityDot);

            activityLabel = new Label();
            activityLabel.Text = "Ready. Choose your lineup and start the race stack.";
            activityLabel.ForeColor = Livery.Muted;
            activityLabel.AutoEllipsis = true;
            activityLabel.Location = new Point(34, 11);
            activityLabel.Size = new Size(770, 20);
            activityLabel.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            activity.Controls.Add(activityLabel);
            if (store.Error != null) SetActivity(store.Error, Livery.Error);

            LinkLabel sessionLogLink = new LinkLabel();
            sessionLogLink.Text = "LAST SESSION";
            sessionLogLink.LinkColor = Livery.Blue;
            sessionLogLink.ActiveLinkColor = Livery.GoldBright;
            sessionLogLink.VisitedLinkColor = Livery.Blue;
            sessionLogLink.TextAlign = ContentAlignment.MiddleCenter;
            sessionLogLink.Dock = DockStyle.Right;
            sessionLogLink.Width = 132;
            sessionLogLink.LinkClicked += delegate { ShowSessionLog(); };
            activity.Controls.Add(sessionLogLink);
            activity.Resize += delegate
            {
                activityLabel.Width = Math.Max(100, sessionLogLink.Left - activityLabel.Left - 12);
            };

            refreshTimer = new System.Windows.Forms.Timer();
            refreshTimer.Interval = 1200;
            refreshTimer.Tick += delegate { RefreshStatuses(); CheckRaceReminders(); };
            refreshTimer.Start();

            automaticUpdateTimer = new System.Windows.Forms.Timer();
            automaticUpdateTimer.Interval = 60 * 60 * 1000;
            automaticUpdateTimer.Tick += CheckForAutomaticUpdates;
            if (!previewMode) automaticUpdateTimer.Start();

            if (!previewMode) InitializeTray();
            Shown += delegate
            {
                ApplyHiddenFilter();
                ResizeCards();
                RefreshStatuses();
                UpdateStackStatus();
                if (this.startMinimized)
                {
                    Opacity = 1D;
                    BeginInvoke(new MethodInvoker(delegate { MinimizeToTray(false); }));
                }
                if (!previewMode)
                    BeginInvoke(new MethodInvoker(delegate { CheckForAutomaticUpdates(this, EventArgs.Empty); }));
            };
        }

        private void SelectView(bool show)
        {
            showRaces(show);
            if (settings.ShowRaces == show) return;
            settings.ShowRaces = show;
            SaveSettings();
        }

        private void SaveSettings()
        {
            if (previewMode) return;
            store.Save(settings);
            if (store.Error != null) SetActivity(store.Error, Livery.Error);
        }

        private Control BuildSidebar()
        {
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Fill;
            sidebar.BackColor = Livery.Sidebar;
            sidebar.Padding = new Padding(22, 26, 22, 22);

            BrandLogo logo = new BrandLogo();
            logo.Location = new Point(20, 26);
            logo.Size = new Size(70, 58);
            sidebar.Controls.Add(logo);

            Label brand = new Label();
            brand.Text = "DIGITAL DOWNFORCE\nSIM RACING";
            brand.ForeColor = Livery.Text;
            brand.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            brand.Location = new Point(94, 34);
            brand.Size = new Size(132, 45);
            sidebar.Controls.Add(brand);

            Panel goldRule = new Panel();
            goldRule.BackColor = Livery.Gold;
            goldRule.Location = new Point(22, 108);
            goldRule.Size = new Size(42, 3);
            sidebar.Controls.Add(goldRule);

            Label statusTitle = new Label();
            statusTitle.Text = "LIVE STATUS";
            statusTitle.ForeColor = Livery.Muted;
            statusTitle.Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold);
            statusTitle.Location = new Point(23, 145);
            statusTitle.AutoSize = true;
            sidebar.Controls.Add(statusTitle);

            Panel status = new Panel();
            status.BackColor = Livery.Carbon;
            status.Location = new Point(22, 172);
            status.Size = new Size(192, 218);
            status.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            sidebar.Controls.Add(status);

            Panel statusRail = new Panel();
            statusRail.BackColor = Livery.Gold;
            statusRail.Location = new Point(0, 0);
            statusRail.Size = new Size(2, 218);
            status.Controls.Add(statusRail);

            Label sessionTitle = new Label();
            sessionTitle.Text = "●  IRACING SESSION";
            sessionTitle.ForeColor = Livery.GoldBright;
            sessionTitle.Font = new Font("Segoe UI Semibold", 8F, FontStyle.Bold);
            sessionTitle.Location = new Point(14, 14);
            sessionTitle.AutoSize = true;
            status.Controls.Add(sessionTitle);

            sidebarSessionState = AddStatusRow(status, "SESSION", 52);
            sidebarStackState = AddStatusRow(status, "RACE STACK", 84);
            sidebarAutoState = AddStatusRow(status, "AUTO MODE", 116);

            Panel separator = new Panel();
            separator.BackColor = Livery.Border;
            separator.Location = new Point(14, 151);
            separator.Size = new Size(164, 1);
            status.Controls.Add(separator);

            Label statusHint = new Label();
            statusHint.Text = "Apps start with the simulator and stay running until iRacing UI closes.";
            statusHint.ForeColor = Livery.Muted;
            statusHint.Font = new Font("Segoe UI", 7.6F);
            statusHint.Location = new Point(14, 164);
            statusHint.Size = new Size(164, 42);
            status.Controls.Add(statusHint);

            autoModeButton = new LiveryButton("AUTO MODE", Livery.SurfaceLight, Livery.Silver, 192);
            autoModeButton.Location = new Point(22, 498);
            autoModeButton.Click += delegate { ToggleAutoMode(); };
            sidebar.Controls.Add(autoModeButton);

            startupButton = new LiveryButton("START WITH WINDOWS", Livery.SurfaceLight, Livery.Silver, 192);
            startupButton.Location = new Point(22, 548);
            startupButton.Click += delegate { ToggleStartup(); };
            sidebar.Controls.Add(startupButton);

            updateButton = new LiveryButton("CHECK FOR UPDATES", Livery.SurfaceLight, Livery.Silver, 192);
            updateButton.Location = new Point(22, 598);
            updateButton.Click += delegate { CheckForUpdates(); };
            sidebar.Controls.Add(updateButton);

            LiveryButton folder = new LiveryButton("OPEN CONFIG", Livery.SurfaceLight, Livery.Silver, 192);
            folder.Location = new Point(22, 478);
            folder.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            folder.Click += delegate
            {
                Directory.CreateDirectory(store.DirectoryPath);
                System.Diagnostics.Process.Start("explorer.exe", store.DirectoryPath);
            };
            sidebar.Controls.Add(folder);

            Label footer = new Label();
            footer.Text = "IRACING DIGITAL TEAMMATE  •  " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) +
                "\nBY DDS";
            footer.ForeColor = Color.FromArgb(91, 98, 106);
            footer.Font = new Font("Segoe UI Semibold", 7.3F, FontStyle.Bold);
            footer.Location = new Point(22, 735);
            footer.Size = new Size(190, 38);
            footer.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            sidebar.Controls.Add(footer);

            sidebar.Resize += delegate
            {
                autoModeButton.Top = Math.Max(450, sidebar.ClientSize.Height - 262);
                startupButton.Top = Math.Max(500, sidebar.ClientSize.Height - 212);
                updateButton.Top = Math.Max(550, sidebar.ClientSize.Height - 162);
                folder.Top = Math.Max(500, sidebar.ClientSize.Height - 112);
                footer.Top = Math.Max(550, sidebar.ClientSize.Height - 55);
            };

            RefreshAutoModeButton();
            if (!previewMode && StartupManager.IsEnabled())
                StartupManager.SetEnabled(true, Application.ExecutablePath);
            RefreshStartupButton();

            return sidebar;
        }

        private static Label AddStatusRow(Control parent, string text, int top)
        {
            Label name = new Label();
            name.Text = text;
            name.ForeColor = Livery.Muted;
            name.Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold);
            name.Location = new Point(14, top);
            name.AutoSize = true;
            parent.Controls.Add(name);

            Label value = new Label();
            value.Text = "—";
            value.ForeColor = Livery.Silver;
            value.Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold);
            value.Location = new Point(94, top);
            value.Size = new Size(84, 18);
            value.TextAlign = ContentAlignment.TopRight;
            parent.Controls.Add(value);
            return value;
        }

        private AppSetting FindSetting(string key)
        {
            return settings.Apps.First(delegate(AppSetting item) { return item.Key == key; });
        }

        private void ToggleStartup()
        {
            bool enable = !StartupManager.IsEnabled();
            string executable = Application.ExecutablePath;
            if (StartupManager.SetEnabled(enable, executable))
            {
                RefreshStartupButton();
                SetActivity(enable ? "Teammate will start when you sign in to Windows." :
                    "Windows startup disabled.", enable ? Livery.Success : Livery.Muted);
            }
            else
            {
                MessageBox.Show(this, "Windows startup could not be changed.", "iRacing Digital Teammate",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ToggleAutoMode()
        {
            settings.AutoModeEnabled = !settings.AutoModeEnabled;
            store.Save(settings);
            if (settings.AutoModeEnabled)
            {
                autoLifecycle.ResetSessionDetection();
                SetActivity("Auto Mode enabled — waiting for an iRacing session.", Livery.Success);
            }
            else
            {
                if (autoLifecycle.StackActive)
                    journal.Record("Auto Mode disabled; automatic cleanup on client close will not run.");
                SetActivity("Auto Mode disabled. Running applications were left untouched.", Livery.Muted);
            }
            RefreshAutoModeButton();
            RefreshStartupButton();
        }

        private void RefreshAutoModeButton()
        {
            if (autoModeButton == null) return;
            autoModeButton.Text = settings.AutoModeEnabled ? "AUTO MODE  •  ON" : "AUTO MODE  •  OFF";
            autoModeButton.ForeColor = settings.AutoModeEnabled ? Livery.GoldBright : Livery.Silver;
        }

        private void RefreshStartupButton()
        {
            if (startupButton == null) return;
            bool enabled = StartupManager.IsEnabled();
            startupButton.Text = enabled ? "START WITH WINDOWS  •  ON" : "START WITH WINDOWS  •  OFF";
            startupButton.ForeColor = enabled ? Livery.GoldBright : Livery.Silver;
        }

        private void CheckForUpdates()
        {
            ClearPendingUpdate();
            CheckForUpdates(false);
        }

        private void CheckForAutomaticUpdates(object sender, EventArgs e)
        {
            raceView.CheckCalendar(true);
            StartAutomaticUpdateCheck();
        }

        private void StartAutomaticUpdateCheck()
        {
            if (updateButton == null || !updateButton.Enabled) return;
            DateTime now = DateTime.UtcNow;
            DateTime last = settings.LastAutomaticUpdateCheckUtc;
            if (last != DateTime.MinValue && last <= now && now - last < TimeSpan.FromHours(24D))
                return;

            settings.LastAutomaticUpdateCheckUtc = now;
            store.Save(settings);
            CheckForUpdates(true);
        }

        private void CheckForUpdates(bool automatic)
        {
            if (updateButton == null || !updateButton.Enabled) return;
            updateButton.Enabled = false;
            updateButton.Text = "CHECKING…";
            if (!automatic)
                SetActivity("Checking GitHub Releases for updates…", Livery.GoldBright);

            Thread worker = new Thread(delegate()
            {
                string repository = UpdateChecker.ResolveRepository(settings.UpdateRepository);
                UpdateCheckResult result = UpdateChecker.Check(repository);
                Ui(delegate
                {
                    updateButton.Enabled = true;
                    updateButton.Text = "CHECK FOR UPDATES";

                    if (!result.Configured)
                    {
                        if (automatic) return;
                        SetActivity("Update checker is ready; GitHub repository is not configured yet.", Livery.Muted);
                        DialogResult open = MessageBox.Show(this,
                            "The update checker is implemented, but the GitHub repository has not been assigned yet.\n\n" +
                            "After the repository is created, set UpdateRepository in settings.xml to owner/repository.\n\n" +
                            "Open the configuration folder now?",
                            "GitHub update source", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                        if (open == DialogResult.Yes)
                        {
                            Directory.CreateDirectory(store.DirectoryPath);
                            System.Diagnostics.Process.Start("explorer.exe", store.DirectoryPath);
                        }
                        return;
                    }

                    if (!String.IsNullOrWhiteSpace(result.Error))
                    {
                        if (automatic) return;
                        SetActivity("Update check failed.", Livery.Error);
                        MessageBox.Show(this, "GitHub update check failed:\n\n" + result.Error,
                            "iRacing Digital Teammate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    if (result.UpdateAvailable)
                    {
                        SetActivity("A new version " + result.LatestVersion + " is available.", Livery.Success);
                        if (automatic)
                            ShowUpdateAvailableNotification(result);
                        else
                            PromptToDownloadUpdate(result);
                    }
                    else if (!automatic)
                    {
                        Version current = Assembly.GetExecutingAssembly().GetName().Version;
                        SetActivity("iRacing Digital Teammate is up to date.", Livery.Success);
                        MessageBox.Show(this,
                            "You are running the latest version (" + current.ToString(3) + ").",
                            "No updates available", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void ShowUpdateAvailableNotification(UpdateCheckResult update)
        {
            pendingUpdate = update;
            if (updateAvailableMenuItem != null)
            {
                updateAvailableMenuItem.Text = "Install update " + update.LatestVersion;
                updateAvailableMenuItem.Visible = true;
            }
            if (trayIcon != null)
            {
                raceBalloon = false;
                trayIcon.ShowBalloonTip(8000, "iRacing Digital Teammate update",
                    "Version " + update.LatestVersion + " is available. Click to review it.",
                    ToolTipIcon.Info);
            }
        }

        private void OfferPendingUpdate()
        {
            UpdateCheckResult update = pendingUpdate;
            if (update == null) return;
            ClearPendingUpdate();
            RestoreFromTray();
            PromptToDownloadUpdate(update);
        }

        private void ClearPendingUpdate()
        {
            pendingUpdate = null;
            if (updateAvailableMenuItem != null) updateAvailableMenuItem.Visible = false;
        }

        private void PromptToDownloadUpdate(UpdateCheckResult update)
        {
            DialogResult download = MessageBox.Show(this,
                "A new iRacing Digital Teammate version " + update.LatestVersion + " is available.\n\n" +
                "Download and verify the update in the background?",
                "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (download == DialogResult.Yes)
                DownloadUpdate(update);
        }

        private void DownloadUpdate(UpdateCheckResult update)
        {
            updateButton.Enabled = false;
            updateButton.Text = "DOWNLOADING…";
            SetActivity("Downloading and verifying " + update.LatestVersion + "…", Livery.GoldBright);

            Thread worker = new Thread(delegate()
            {
                UpdateDownloadResult download = UpdateInstaller.DownloadAndVerify(update);
                Ui(delegate
                {
                    updateButton.Enabled = true;
                    updateButton.Text = "CHECK FOR UPDATES";

                    if (!download.Succeeded)
                    {
                        SetActivity("Update download or verification failed.", Livery.Error);
                        MessageBox.Show(this,
                            "The update could not be downloaded safely:\n\n" + download.Error +
                            "\n\nNo changes were made to the installed application.",
                            "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    SetActivity("Update " + update.LatestVersion + " is downloaded and verified.", Livery.Success);
                    DialogResult install = MessageBox.Show(this,
                        "Update " + update.LatestVersion + " was downloaded and verified.\n\n" +
                        "Install it now? Teammate will close and restart minimized beside the clock.",
                        "Update ready", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (install != DialogResult.Yes) return;

                    try
                    {
                        SetActivity("Installing update…", Livery.GoldBright);
                        UpdateInstaller.Launch(download.InstallerPath);
                        Application.Exit();
                    }
                    catch (Exception ex)
                    {
                        SetActivity("Update installation could not start.", Livery.Error);
                        MessageBox.Show(this, "The verified installer could not be started:\n\n" + ex.Message,
                            "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void ResizeCards()
        {
            int scrollbar = cardsFlow.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
            int usable = cardsFlow.ClientSize.Width - cardsFlow.Padding.Horizontal - scrollbar - 16;
            int columns = usable >= 700 ? 2 : 1;
            int width = Math.Max(360, usable / columns - 8);
            foreach (AppCard card in cards.Values) card.Width = width;
        }

        private void ApplyHiddenFilter()
        {
            int hiddenCount = settings.Apps.Count(delegate(AppSetting item) { return item.Hidden; });
            foreach (KeyValuePair<string, AppCard> pair in cards)
                pair.Value.Visible = showHidden || !pair.Value.Setting.Hidden;
            hiddenButton.Text = showHidden ? "HIDE HIDDEN" : "HIDDEN (" + hiddenCount + ")";
            hiddenButton.ForeColor = showHidden ? Livery.GoldBright : Livery.Silver;
            ResizeCards();
        }

        private void BrowseFor(AppCard card)
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "Select " + card.Definition.Name + " executable";
            dialog.Filter = "Applications (*.exe)|*.exe|All files (*.*)|*.*";
            dialog.CheckFileExists = true;
            if (!String.IsNullOrWhiteSpace(card.Setting.Path) && File.Exists(card.Setting.Path))
                dialog.InitialDirectory = Path.GetDirectoryName(card.Setting.Path);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                card.Setting.Path = dialog.FileName;
                card.Setting.Enabled = true;
                card.RefreshView(processes.IsRunning(card.Definition), processes.IsManaged(card.Definition));
                store.Save(settings);
                SetActivity(card.Definition.Name + " is configured.", Livery.Success);
                UpdateStackStatus();
            }
            dialog.Dispose();
        }

        private void Rescan()
        {
            int found = 0;
            foreach (AppDefinition definition in definitions)
            {
                AppSetting setting = FindSetting(definition.Key);
                if (String.IsNullOrWhiteSpace(setting.Path) || !File.Exists(setting.Path))
                {
                    string detected = AppCatalog.DetectPath(definition);
                    if (!String.IsNullOrWhiteSpace(detected))
                    {
                        setting.Path = detected;
                        found++;
                    }
                }
                cards[definition.Key].RefreshView(processes.IsRunning(definition), processes.IsManaged(definition));
            }
            store.Save(settings);
            SetActivity(found == 0 ? "Scan complete. No new applications found." :
                "Scan complete. Found " + found + " new application" + (found == 1 ? "." : "s."),
                found == 0 ? Livery.Muted : Livery.Success);
            UpdateStackStatus();
        }

        private void StartStack()
        {
            StartApps(definitions.Where(delegate(AppDefinition definition)
            {
                return FindSetting(definition.Key).Enabled;
            }).ToList());
        }

        private void OpenIRacingForRace()
        {
            foreach (var process in System.Diagnostics.Process.GetProcessesByName("iRacingUI"))
            using (process)
            {
                IntPtr window = process.MainWindowHandle;
                if (window == IntPtr.Zero) continue;
                if (IsIconic(window)) ShowWindow(window, 9);
                SetForegroundWindow(window);
            }
            AppDefinition iracing = definitions.First(app => app.Key == "iracing");
            if (processes.IsRunning(iracing)) return;
            if (operationRunning)
            {
                SetActivity("Počkej na dokončení právě probíhající operace.", Livery.GoldBright);
                return;
            }
            StartApps(new List<AppDefinition> { iracing });
        }

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        private void CheckRaceReminders()
        {
            if (trayIcon == null) return;
            List<RaceEvent> due = raceView.TakeDueReminders(DateTimeOffset.UtcNow);
            if (due.Count == 0) return;
            raceBalloon = true;
            bool confirmed = due.All(race => race.Registration.HasValue);
            string message = due.Count == 1 ? due[0].Name + " · start v " +
                due[0].Start.Value.LocalDateTime.ToString("HH:mm") :
                confirmed ? "Otevřela se registrace pro " + due.Count + " závodů." :
                "Připomínky pro " + due.Count + " závodů. Registraci ověř v iRacing.";
            trayIcon.ShowBalloonTip(8000, confirmed ? "iRacing · Registrace otevřena" : "iRacing · Připomínka závodu",
                message, ToolTipIcon.Info);
        }

        private void StartApps(List<AppDefinition> selected)
        {
            if (operationRunning) return;
            RefreshLaunchPaths(selected);
            operationRunning = true;
            SetButtonsEnabled(false);
            Thread worker = new Thread(delegate()
            {
                int launched = 0;
                string startError = "";
                foreach (AppDefinition definition in selected)
                {
                    AppSetting setting = FindSetting(definition.Key);
                    if (String.IsNullOrWhiteSpace(setting.Path) || !File.Exists(setting.Path))
                    {
                        startError = "Select its executable with BROWSE first.";
                        Ui(delegate { SetActivity("Skipped " + definition.Name + " — select its executable first.", Livery.Error); });
                        continue;
                    }
                    Ui(delegate { SetActivity("Starting " + definition.Name + "…", Livery.GoldBright); });
                    bool wasRunning = processes.IsRunning(definition);
                    string error;
                    if (processes.Launch(definition, setting.Path, out error))
                    {
                        if (!wasRunning) launched++;
                        Ui(delegate { cards[definition.Key].RefreshView(true, processes.IsManaged(definition)); });
                        if (!wasRunning && setting.DelaySeconds > 0) Thread.Sleep(setting.DelaySeconds * 1000);
                    }
                    else
                    {
                        startError = error;
                        Ui(delegate { SetActivity("Could not start " + definition.Name + ": " + error, Livery.Error); });
                    }
                }
                Ui(delegate
                {
                    bool singleRunning = selected.Count == 1 && processes.IsRunning(selected[0]);
                    SetActivity(selected.Count == 1 ?
                        selected[0].Name + (singleRunning ? " is running." : " could not be started: " + startError) :
                        "Race stack ready — " + launched + " application" + (launched == 1 ? "" : "s") + " started.",
                        selected.Count == 1 && !singleRunning ? Livery.Error : Livery.Success);
                    operationRunning = false;
                    SetButtonsEnabled(true);
                    RefreshStatuses();
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void StopStack()
        {
            if (operationRunning) return;
            operationRunning = true;
            SetButtonsEnabled(false);
            Thread worker = new Thread(delegate()
            {
                int stopped = 0;
                for (int i = definitions.Count - 1; i >= 0; i--)
                {
                    AppDefinition definition = definitions[i];
                    if (processes.StopTracked(definition)) stopped++;
                }
                Ui(delegate
                {
                    SetActivity(stopped == 0 ? "No Teammate-launched processes are running." :
                        "Stopped " + stopped + " launched application" + (stopped == 1 ? "." : "s."),
                        stopped == 0 ? Livery.Muted : Livery.GoldBright);
                    operationRunning = false;
                    SetButtonsEnabled(true);
                    RefreshStatuses();
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void RefreshLaunchPaths(IEnumerable<AppDefinition> apps)
        {
            bool changed = false;
            foreach (AppDefinition definition in apps)
                changed = AppCatalog.RefreshMissingPath(definition, FindSetting(definition.Key)) || changed;
            if (changed) store.Save(settings);
        }

        private void RefreshStatuses()
        {
            RefreshLaunchPaths(definitions.Where(delegate(AppDefinition app) { return app.Key == "ddscoach"; }));
            foreach (AppDefinition definition in definitions)
                cards[definition.Key].RefreshView(processes.IsRunning(definition), processes.IsManaged(definition));
            UpdateStackStatus();
            HandleAutoMode();
        }

        private void HandleAutoMode()
        {
            if (previewMode) return;
            bool firstSession = !autoLifecycle.StackActive;
            AutoModeAction action = autoLifecycle.Poll(settings.AutoModeEnabled,
                ProcessController.IsIRacingSessionRunning(), ProcessController.IsIRacingClientRunning(),
                operationRunning || autoTransitionRunning);
            if (action == AutoModeAction.StartStack)
            {
                StartAutoStack(firstSession);
            }
            else if (action == AutoModeAction.KeepRunning)
            {
                journal.Record("Simulator session ended; companion apps are kept running until iRacing UI closes.");
                SetActivity("Simulator closed — keeping apps running until iRacing UI closes.", Livery.Success);
            }
            else if (action == AutoModeAction.StopStack) ScheduleAutoStop();
        }

        private void StartAutoStack(bool firstSession)
        {
            if (operationRunning) return;
            List<AppDefinition> selected = definitions.Where(delegate(AppDefinition definition)
            {
                return definition.Key != "iracing" && FindSetting(definition.Key).Enabled;
            }).ToList();
            RefreshLaunchPaths(selected);
            if (firstSession)
            {
                externalCleanupForSession.Clear();
                journal.Begin();
            }
            journal.Record(firstSession ? "iRacing session detected; Auto Mode is starting selected apps." :
                "Next simulator session detected; existing apps are retained and missing apps are started.");
            operationRunning = true;
            SetButtonsEnabled(false);
            SetActivity("iRacing session detected — starting companion applications…", Livery.GoldBright);

            Thread worker = new Thread(delegate()
            {
                int launched = 0;
                foreach (AppDefinition definition in selected)
                    if (FindSetting(definition.Key).StopExternalAfterSession)
                        externalCleanupForSession.Add(definition.Key);

                foreach (AppDefinition definition in selected)
                {
                    if (!ProcessController.IsIRacingSessionRunning())
                    {
                        journal.Record("Session ended during startup; remaining apps were not started.");
                        break;
                    }
                    AppSetting setting = FindSetting(definition.Key);
                    if (String.IsNullOrWhiteSpace(setting.Path) || !File.Exists(setting.Path))
                    {
                        journal.Record("Skipped " + definition.Name + ": executable is not configured or missing.");
                        Ui(delegate { SetActivity("Auto Mode skipped " + definition.Name + " — executable not configured.", Livery.Error); });
                        continue;
                    }

                    bool wasRunning = processes.IsRunning(definition);
                    bool wasManaged = wasRunning && processes.IsManaged(definition);
                    string error;
                    if (processes.Launch(definition, setting.Path, out error))
                    {
                        if (!wasRunning) launched++;
                        bool managedNow = processes.IsManaged(definition);
                        journal.Record(wasRunning ?
                            definition.Name + (wasManaged ? " was already managed; no new launch." :
                                (externalCleanupForSession.Contains(definition.Key) ?
                                    " was already running outside Teammate; opted into session cleanup." :
                                    " was already running outside Teammate; left untouched.")) :
                            "Launch requested for " + definition.Name + (managedNow ?
                                "; Teammate manages this instance." : "; managed process not confirmed yet."));
                        Ui(delegate { cards[definition.Key].RefreshView(true, managedNow); });
                        if (!wasRunning && setting.DelaySeconds > 0) Thread.Sleep(setting.DelaySeconds * 1000);
                    }
                    else
                    {
                        journal.Record("Could not start " + definition.Name + ": " + error);
                        Ui(delegate { SetActivity("Auto Mode could not start " + definition.Name + ": " + error, Livery.Error); });
                    }
                }

                journal.Record("Startup complete: " + launched + " app(s) launched for this session.");
                Ui(delegate
                {
                    SetActivity("Auto Mode active — " + launched + " companion application" +
                        (launched == 1 ? "" : "s") + " started for this session.", Livery.Success);
                    operationRunning = false;
                    SetButtonsEnabled(true);
                    RefreshStatuses();
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void ScheduleAutoStop()
        {
            if (autoTransitionRunning) return;
            autoTransitionRunning = true;
            journal.Record("iRacing UI and simulator closed; waiting 3 seconds to confirm shutdown.");
            SetActivity("iRacing client closed — confirming shutdown…", Livery.GoldBright);

            Thread worker = new Thread(delegate()
            {
                Thread.Sleep(3000);
                if (!CanAutoCleanup())
                {
                    journal.Record("Shutdown cancelled: Auto Mode was disabled or iRacing is running again.");
                    autoTransitionRunning = false;
                    return;
                }

                while (operationRunning)
                {
                    Thread.Sleep(200);
                    if (!CanAutoCleanup())
                    {
                        journal.Record("Shutdown cancelled: Auto Mode was disabled or iRacing is running again.");
                        autoTransitionRunning = false;
                        return;
                    }
                }

                operationRunning = true;
                int stopped = 0;
                bool cleanupComplete = true;
                for (int i = definitions.Count - 1; i >= 0; i--)
                {
                    if (!CanAutoCleanup())
                    {
                        cleanupComplete = false;
                        journal.Record("Cleanup interrupted: Auto Mode was disabled or iRacing reopened.");
                        break;
                    }
                    AppDefinition definition = definitions[i];
                    if (definition.Key == "iracing") continue;
                    bool selected = FindSetting(definition.Key).Enabled;
                    bool wasManaged = processes.IsManaged(definition);
                    bool wasRunning = processes.IsRunning(definition);
                    bool stopRequested = processes.StopTracked(definition);
                    bool stillRunning = processes.IsRunning(definition);
                    if (stopRequested) stopped++;
                    if (externalCleanupForSession.Contains(definition.Key) &&
                        FindSetting(definition.Key).StopExternalAfterSession && stillRunning)
                    {
                        string error;
                        if (ProcessController.StopExternalAfterSession(definition, out error))
                        {
                            if (!stopRequested) stopped++;
                            journal.Record("Closed " + definition.Name + " under explicit external-cleanup opt-in.");
                        }
                        else journal.Record("Could not close " + definition.Name + " under opt-in: " + error);
                        continue;
                    }
                    if (!selected && !wasManaged) continue;
                    if (stopRequested)
                        journal.Record(stillRunning ?
                            "Stop requested for " + definition.Name + "; a process is still running (possibly external)." :
                            "Stopped " + definition.Name + " (Teammate-managed).");
                    else if (wasRunning && !wasManaged)
                        journal.Record("Left " + definition.Name + " running: it was started outside Teammate.");
                    else if (stillRunning)
                        journal.Record("Could not stop " + definition.Name + "; process is still running.");
                    else
                        journal.Record(definition.Name + " was already closed.");
                }

                journal.Record((cleanupComplete ? "Client cleanup complete: " : "Client cleanup interrupted: ") +
                    stopped + " companion app(s) stopped.");
                Ui(delegate
                {
                    if (cleanupComplete) autoLifecycle.CompleteStop();
                    SetActivity((cleanupComplete ? "Client cleanup complete — " : "Client cleanup interrupted — ") +
                        stopped + " companion application" +
                        (stopped == 1 ? "" : "s") + " stopped.", Livery.Success);
                    operationRunning = false;
                    autoTransitionRunning = false;
                    SetButtonsEnabled(true);
                    RefreshStatuses();
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private bool CanAutoCleanup()
        {
            return settings.AutoModeEnabled && AutoModeLifecycle.CanCleanup(
                ProcessController.IsIRacingSessionRunning(), ProcessController.IsIRacingClientRunning());
        }

        private void UpdateStackStatus()
        {
            int selected = settings.Apps.Count(delegate(AppSetting item) { return item.Enabled; });
            int configured = settings.Apps.Count(delegate(AppSetting item) { return item.Enabled && File.Exists(item.Path); });
            stackStatusLabel.Text = "RACE STACK  •  " + selected + " SELECTED  •  " + configured + " READY";
            if (sidebarStackState != null)
            {
                sidebarStackState.Text = configured + " / " + selected + " READY";
                sidebarStackState.ForeColor = configured == selected && selected > 0 ? Livery.Success : Livery.Silver;
            }
            if (sidebarAutoState != null)
            {
                sidebarAutoState.Text = settings.AutoModeEnabled ? "ON" : "OFF";
                sidebarAutoState.ForeColor = settings.AutoModeEnabled ? Livery.GoldBright : Livery.Muted;
            }
            if (sidebarSessionState != null)
            {
                bool sessionRunning = ProcessController.IsIRacingSessionRunning();
                sidebarSessionState.Text = sessionRunning ? "ACTIVE" : "WAITING";
                sidebarSessionState.ForeColor = sessionRunning ? Livery.Success : Livery.Muted;
            }
        }

        private void SetButtonsEnabled(bool enabled)
        {
            startButton.Enabled = enabled;
            stopButton.Enabled = enabled;
            foreach (AppCard card in cards.Values) card.SetLaunchEnabled(enabled);
        }

        private void SetActivity(string text, Color color)
        {
            activityLabel.Text = text;
            activityLabel.ForeColor = color;
        }

        private void ShowSessionLog()
        {
            using (Form window = new Form())
            {
                window.Text = "Last iRacing session - iRacing Digital Teammate";
                window.Size = new Size(720, 500);
                window.MinimumSize = new Size(500, 320);
                window.StartPosition = FormStartPosition.CenterParent;
                window.BackColor = Livery.Background;
                window.ForeColor = Livery.Text;
                using (TextBox log = new TextBox())
                {
                    log.Multiline = true;
                    log.ReadOnly = true;
                    log.ScrollBars = ScrollBars.Both;
                    log.WordWrap = false;
                    log.Dock = DockStyle.Fill;
                    log.BackColor = Livery.Surface;
                    log.ForeColor = Livery.Text;
                    log.Font = new Font("Consolas", 10F);
                    log.Text = journal.Read();
                    window.Controls.Add(log);
                    window.ShowDialog(this);
                }
            }
        }

        private void Ui(MethodInvoker action)
        {
            if (IsDisposed) return;
            try { BeginInvoke(action); } catch { }
        }

        private void InitializeTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Livery.Surface;
            menu.ForeColor = Livery.Text;

            ToolStripMenuItem openItem = new ToolStripMenuItem("Open iRacing Digital Teammate");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { RestoreFromTray(); };
            menu.Items.Add(openItem);

            updateAvailableMenuItem = new ToolStripMenuItem("Review available update");
            updateAvailableMenuItem.Visible = false;
            updateAvailableMenuItem.Click += delegate { OfferPendingUpdate(); };
            menu.Items.Add(updateAvailableMenuItem);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += delegate { ExitFromTray(); };
            menu.Items.Add(exitItem);

            trayIcon = new NotifyIcon();
            trayIcon.Icon = Icon;
            trayIcon.Text = "iRacing Digital Teammate — DDS";
            trayIcon.ContextMenuStrip = menu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
            trayIcon.BalloonTipClicked += delegate
            {
                if (!raceBalloon) { OfferPendingUpdate(); return; }
                RestoreFromTray();
                showRaces(true);
            };

            Resize += delegate
            {
                if (WindowState == FormWindowState.Minimized)
                    BeginInvoke(new MethodInvoker(delegate { MinimizeToTray(false); }));
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!exitRequested && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    MinimizeToTray(true);
                }
            };
            FormClosed += delegate
            {
                if (autoLifecycle.StackActive && settings.AutoModeEnabled)
                    journal.Record("Teammate exited before client cleanup; automatic cleanup will not run.");
                automaticUpdateTimer.Stop();
                automaticUpdateTimer.Dispose();
                if (trayIcon != null)
                {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                    trayIcon = null;
                }
                updateAvailableMenuItem = null;
                menu.Dispose();
            };
        }

        private void MinimizeToTray(bool showHint)
        {
            Hide();
            ShowInTaskbar = false;
            if (showHint && !trayHintShown && trayIcon != null)
            {
                raceBalloon = false;
                trayIcon.ShowBalloonTip(2500, "iRacing Digital Teammate",
                    "Teammate is still running and waiting for an iRacing session.", ToolTipIcon.Info);
                trayHintShown = true;
            }
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        private void ExitFromTray()
        {
            exitRequested = true;
            if (trayIcon != null) trayIcon.Visible = false;
            refreshTimer.Stop();
            automaticUpdateTimer.Stop();
            Close();
        }

        private static Icon CreateAppIcon()
        {
            Bitmap bitmap = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Livery.Background);
                BrandAsset.DrawIcon(g, new Rectangle(1, 1, 30, 30));
            }
            return Icon.FromHandle(bitmap.GetHicon());
        }
    }

    public class AppCard : Panel
    {
        public readonly AppDefinition Definition;
        public readonly AppSetting Setting;
        private readonly CheckBox enabledCheck;
        private readonly CheckBox externalStopCheck;
        private readonly LiveryButton launchButton;
        private readonly Label pathLabel;
        private readonly Label stateLabel;
        private readonly Label dotLabel;
        private readonly Panel accent;
        private readonly LiveryButton hideButton;
        private readonly bool previewMode;

        public event EventHandler ToggleChanged;
        public event EventHandler LaunchRequested;
        public event EventHandler ExternalStopChanged;
        public event EventHandler BrowseRequested;
        public event EventHandler HideRequested;

        public AppCard(AppDefinition definition, AppSetting setting, bool isPreview)
        {
            Definition = definition;
            Setting = setting;
            previewMode = isPreview;
            Height = 112;
            Width = 450;
            BackColor = Livery.Surface;
            Margin = new Padding(0, 0, 14, 14);
            Padding = new Padding(16);

            accent = new Panel();
            accent.BackColor = Livery.Border;
            accent.Dock = DockStyle.Left;
            accent.Width = 3;
            Controls.Add(accent);

            launchButton = new LiveryButton(definition.Initials, Livery.Carbon, Livery.GoldBright, 52);
            launchButton.Location = new Point(18, 18);
            launchButton.Height = 52;
            launchButton.Font = new Font("Segoe UI Semibold", definition.Initials.Length > 2 ? 9F : 12F, FontStyle.Bold);
            launchButton.AccessibleName = "Start " + definition.Name;
            launchButton.Click += delegate { if (LaunchRequested != null) LaunchRequested(this, EventArgs.Empty); };
            new ToolTip().SetToolTip(launchButton, "Start " + definition.Name);
            Controls.Add(launchButton);

            Label name = new Label();
            name.Text = definition.Name;
            name.ForeColor = Livery.Text;
            name.Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold);
            name.Location = new Point(84, 16);
            name.Size = new Size(230, 24);
            name.AutoEllipsis = true;
            name.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            Controls.Add(name);

            Label category = new Label();
            category.Text = definition.Category;
            category.ForeColor = Livery.Blue;
            category.Font = new Font("Segoe UI Semibold", 7F, FontStyle.Bold);
            category.Location = new Point(85, 42);
            category.AutoSize = true;
            Controls.Add(category);

            pathLabel = new Label();
            pathLabel.ForeColor = Livery.Muted;
            pathLabel.Font = new Font("Segoe UI", 7.7F);
            pathLabel.Location = new Point(84, 70);
            pathLabel.Size = new Size(190, 19);
            pathLabel.AutoEllipsis = true;
            pathLabel.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            Controls.Add(pathLabel);

            enabledCheck = new CheckBox();
            enabledCheck.Text = "USE";
            enabledCheck.Checked = setting.Enabled;
            enabledCheck.ForeColor = Livery.Silver;
            enabledCheck.BackColor = Livery.Surface;
            enabledCheck.FlatStyle = FlatStyle.Flat;
            enabledCheck.Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold);
            enabledCheck.Size = new Size(55, 22);
            enabledCheck.Location = new Point(Width - 71, 15);
            enabledCheck.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            enabledCheck.CheckedChanged += delegate
            {
                Setting.Enabled = enabledCheck.Checked;
                accent.BackColor = Setting.Enabled ? Livery.Gold : Livery.Border;
                if (ToggleChanged != null) ToggleChanged(this, EventArgs.Empty);
            };
            Controls.Add(enabledCheck);

            if (definition.Key == "irdashies" || definition.Key == "simconnectmanager")
            {
                externalStopCheck = new CheckBox();
                externalStopCheck.Text = "CLOSE EXTERNAL";
                externalStopCheck.Checked = setting.StopExternalAfterSession;
                externalStopCheck.ForeColor = Livery.Silver;
                externalStopCheck.BackColor = Livery.Surface;
                externalStopCheck.FlatStyle = FlatStyle.Flat;
                externalStopCheck.Font = new Font("Segoe UI Semibold", 7F, FontStyle.Bold);
                externalStopCheck.Size = new Size(150, 20);
                externalStopCheck.Location = new Point(Width - 166, 42);
                externalStopCheck.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                externalStopCheck.AccessibleDescription = "Also close this app when iRacing UI and the simulator close, even if it was already running before the first session. Closes every matching instance.";
                new ToolTip().SetToolTip(externalStopCheck,
                    "When iRacing UI and the simulator close, close all instances, including ones started outside Teammate.");
                externalStopCheck.CheckedChanged += delegate
                {
                    Setting.StopExternalAfterSession = externalStopCheck.Checked;
                    if (ExternalStopChanged != null) ExternalStopChanged(this, EventArgs.Empty);
                };
                Controls.Add(externalStopCheck);
            }

            LiveryButton browse = new LiveryButton("BROWSE", Livery.SurfaceLight, Livery.Silver, 76);
            browse.Height = 28;
            browse.Location = new Point(Width - 92, 67);
            browse.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            browse.Click += delegate { if (BrowseRequested != null) BrowseRequested(this, EventArgs.Empty); };
            Controls.Add(browse);

            hideButton = new LiveryButton("HIDE", Livery.SurfaceLight, Livery.Muted, 58);
            hideButton.Height = 28;
            hideButton.Location = new Point(Width - 158, 67);
            hideButton.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            hideButton.Click += delegate { if (HideRequested != null) HideRequested(this, EventArgs.Empty); };
            Controls.Add(hideButton);

            dotLabel = new Label();
            dotLabel.Text = "●";
            dotLabel.Font = new Font("Segoe UI", 8F);
            dotLabel.AutoSize = true;
            dotLabel.Location = new Point(18, 82);
            Controls.Add(dotLabel);

            stateLabel = new Label();
            stateLabel.Font = new Font("Segoe UI Semibold", 7F, FontStyle.Bold);
            stateLabel.Location = new Point(34, 82);
            stateLabel.Size = new Size(76, 17);
            Controls.Add(stateLabel);

            RefreshView(false, false);
        }

        public void SetExternalStop(bool enabled)
        {
            if (externalStopCheck != null) externalStopCheck.Checked = enabled;
        }

        public void SetLaunchEnabled(bool enabled)
        {
            launchButton.Enabled = enabled;
        }

        public void RefreshView(bool running, bool managed)
        {
            bool exists = previewMode || (!String.IsNullOrWhiteSpace(Setting.Path) && File.Exists(Setting.Path));
            string safePreviewPath = @"C:\Apps\" + Definition.Name.Replace(" ", "") + @"\" + Definition.ProcessName + ".exe";
            pathLabel.Text = exists ? (previewMode ? safePreviewPath : Setting.Path) : "Executable not selected";
            pathLabel.ForeColor = exists ? Livery.Muted : Livery.Error;
            if (running)
            {
                stateLabel.Text = managed ? "MANAGED" : "EXTERNAL";
                stateLabel.ForeColor = managed ? Livery.Success : Livery.Blue;
                dotLabel.ForeColor = stateLabel.ForeColor;
            }
            else if (exists)
            {
                stateLabel.Text = "READY";
                stateLabel.ForeColor = Livery.Muted;
                dotLabel.ForeColor = Livery.Muted;
            }
            else
            {
                stateLabel.Text = "SETUP";
                stateLabel.ForeColor = Livery.Error;
                dotLabel.ForeColor = Livery.Error;
            }
            if (enabledCheck.Checked != Setting.Enabled) enabledCheck.Checked = Setting.Enabled;
            accent.BackColor = Setting.Enabled ? Livery.Gold : Livery.Border;
            hideButton.Text = Setting.Hidden ? "SHOW" : "HIDE";
            hideButton.ForeColor = Setting.Hidden ? Livery.GoldBright : Livery.Muted;
        }
    }

    public class LiveryButton : Button
    {
        private readonly Color normalColor;
        private readonly Color textColor;

        public LiveryButton(string text, Color background, Color foreground, int width)
        {
            Text = text;
            normalColor = background;
            textColor = foreground;
            Width = width;
            Height = 42;
            Margin = new Padding(8, 0, 0, 0);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = background;
            ForeColor = foreground;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 8F, FontStyle.Bold);
            MouseEnter += delegate { BackColor = ControlPaint.Light(normalColor, 0.08F); };
            MouseLeave += delegate { BackColor = normalColor; };
            EnabledChanged += delegate { ForeColor = Enabled ? textColor : Livery.Muted; };
        }
    }

    public class HeroPanel : Panel
    {
        public HeroPanel()
        {
            DoubleBuffered = true;
            BackColor = Livery.Carbon;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = Width;
            int h = Height;

            BrandAsset.DrawBanner(g, new Rectangle(Math.Max(0, w - 470), 0, 470, h));

            using (Brush subtle = new SolidBrush(Color.FromArgb(24, 24, 38)))
                for (int x = -h; x < Math.Max(600, w - 380); x += 24)
                    g.FillPolygon(subtle, new Point[] { new Point(x, h), new Point(x + 9, h), new Point(x + h, 0), new Point(x + h - 9, 0) });

            using (Brush dark = new SolidBrush(Color.FromArgb(236, Livery.Carbon)))
                g.FillRectangle(dark, 0, 0, Math.Max(560, w - 405), h);
            using (Brush magenta = new SolidBrush(Color.FromArgb(120, Livery.Gold)))
                g.FillPolygon(magenta, new Point[] { new Point(w - 420, h), new Point(w - 372, 0), new Point(w - 354, 0), new Point(w - 401, h) });
            using (Brush cyan = new SolidBrush(Color.FromArgb(125, Livery.Blue)))
                g.FillPolygon(cyan, new Point[] { new Point(w - 395, h), new Point(w - 350, 0), new Point(w - 340, 0), new Point(w - 385, h) });

            using (Font kicker = new Font("Segoe UI Semibold", 8F, FontStyle.Bold))
            using (Brush goldText = new SolidBrush(Livery.GoldBright))
                g.DrawString("DIGITAL DOWNFORCE SIM RACING  /  PIT WALL SYSTEM", kicker, goldText, 28, 24);
            using (Font title = new Font("Segoe UI Semibold", 28F, FontStyle.Bold))
            using (Brush text = new SolidBrush(Livery.Text))
                g.DrawString("iRacing Digital Teammate", title, text, 24, 48);
            using (Font subtitle = new Font("Segoe UI", 10F))
            using (Brush muted = new SolidBrush(Livery.Muted))
                g.DrawString("Your software. One grid. Zero pre-race hassle.", subtitle, muted, 29, 103);

            using (Pen line = new Pen(Livery.Gold, 3F)) g.DrawLine(line, 29, 133, 78, 133);
            using (Font version = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold))
            using (Brush silverText = new SolidBrush(Livery.Silver))
                g.DrawString("TEAMMATE FOR YOUR SOFTWARE", version, silverText, 91, 127);
        }
    }

    public static class BrandAsset
    {
        private static Image logo;
        private static Image banner;

        private static Image Load(string resourceName)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (stream == null) return null;
                using (Image source = System.Drawing.Image.FromStream(stream))
                {
                    return new Bitmap(source);
                }
            }
        }

        private static Image Logo
        {
            get { if (logo == null) logo = Load("DdsLogo"); return logo; }
        }

        private static Image Banner
        {
            get { if (banner == null) banner = Load("DdsBanner"); return banner; }
        }

        public static void DrawLogo(Graphics graphics, Rectangle bounds)
        {
            Image image = Logo;
            if (image == null) return;
            Rectangle source = new Rectangle(30, 285, 740, 300);
            float scale = Math.Min((float)bounds.Width / source.Width, (float)bounds.Height / source.Height);
            int width = (int)(source.Width * scale);
            int height = (int)(source.Height * scale);
            int left = bounds.Left + (bounds.Width - width) / 2;
            int top = bounds.Top + (bounds.Height - height) / 2;
            graphics.DrawImage(image, new Rectangle(left, top, width, height), source, GraphicsUnit.Pixel);
        }

        public static void DrawIcon(Graphics graphics, Rectangle bounds)
        {
            Image image = Logo;
            if (image == null) return;
            Rectangle source = new Rectangle(55, 300, 340, 265);
            graphics.DrawImage(image, bounds, source, GraphicsUnit.Pixel);
        }

        public static void DrawBanner(Graphics graphics, Rectangle bounds)
        {
            Image image = Banner;
            if (image == null) return;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(image, bounds);
        }
    }

    public class BrandLogo : Control
    {
        public BrandLogo() { DoubleBuffered = true; BackColor = Livery.Sidebar; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            BrandAsset.DrawLogo(e.Graphics, new Rectangle(0, 4, Width, Height - 8));
        }
    }
}
