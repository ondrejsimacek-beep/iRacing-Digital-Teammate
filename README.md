# iRacing Digital Teammate

**Teammate for your software — by Digital Downforce Sim Racing.**

A lightweight Windows pit-wall launcher that starts an iRacing software stack in a
predictable order and keeps the pre-race routine in one place.

![iRacing Digital Teammate interface](docs/assets/launcher-preview.png)

## Download

Download the Windows installer from the repository's
[latest GitHub Release](../../releases/latest). Run
`iRacing-Digital-Teammate-Setup-vX.Y.Z.exe`; it installs for the current user
without administrator rights, adds the app to Start and Installed apps, and
provides a standard uninstaller. A portable ZIP is also available.

Windows SmartScreen may warn about unsigned community builds. Verify that the file
came from this repository's Releases page before running it.

## Features

- Subtle graphite Digital Downforce Sim Racing interface with embedded DDS logo and banner artwork.
- Automatic detection of iRacing and common companion applications.
- Sequential launch with an individual delay for every application.
- Click an app's icon to start only that app, even when USE is off. Repeated clicks do not start another copy.
- Stack launches start CONSPIT Launcher first, then SimConnect Manager for the pedals, followed by the other selected apps.
- Live running-state indicators and configurable executable paths.
- Running cards show whether Teammate manages the process or it was started externally.
- Safe **Stop launched** action limited to process trees started by Teammate.
- Hide/show application cards without deleting their configuration.
- Optional **Start with Windows** toggle using the current user's standard Startup folder.
- Notification-area operation: Windows startup, the minimize button, and the window
  close button keep Teammate available beside the clock without occupying the taskbar.
- **Auto Mode** starts selected companion apps when an iRacing simulator session
  begins, keeps them running between sessions, and stops Teammate-launched apps
  only after iRacing UI and the simulator have both closed.
- irDashies and SimConnect Manager offer an optional **Close external** switch. When
  enabled, Auto Mode also closes all running instances of that selected app when
  iRacing UI and the simulator close, including copies started before the session or restarted by an updater.
  The switch defaults off. SimConnect Manager may need one-time Windows approval
  to create a restricted elevated cleanup task; no administrator rights are needed
  for normal Teammate use afterward.
- **Last session** opens a copyable Auto Mode report showing launches, skipped apps,
  externally running apps, updater restarts, and cleanup results. The latest report
  is saved locally as `last-session.txt` beside the settings file.
- A silent update check runs after startup and while Teammate remains active, at most
  once every 24 hours, and announces new versions in the notification area. Downloads
  and installation still require confirmation and use SHA-256 verification before an
  in-place update and restart.
- Persistent settings under `%APPDATA%\DDS\iRacing Digital Teammate`, with automatic
  migration from earlier branded releases.

## Race schedule

Use **Aplikace / Závody** to switch between the launcher and the race schedule.
The race view filters by discipline, car class, car, track and race type and displays published start times
in the Windows local time zone. **Připomenout registraci** saves a reminder for the
selected slot. Teammate can show it from the tray while it is running. When Teammate
starts after registration has opened, it shows pending reminders for races that
have yet to start. **Otevřít iRacing** opens the official client for registration.
In **Hlavní kategorie**, check any combination of disciplines. **Vše** clears that filter.

The included calendar covers 160 series from the official 2026 Season 4 PDF,
plus the remaining published 2026 Special Events.
Multiclass rounds appear under every supported car class in their lineup. Regular
rounds show a date range and the published race frequency. An explicit
recurring timetable shows the next start, and selected endurance series
show individual UTC slots converted to local time. The list displays race lengths
in minutes or laps and a countdown wherever the next start can be determined.
Reminders follow the published registration opening time when available. For a
specific start without a registration time, users can set a reminder 30 minutes
before the race. The calendar excludes
live Hosted and private league sessions.

Use **Obnovit rozpis** to fetch the published calendar immediately. Teammate
checks once a day while running, including at startup if a check is due. After
a successful download it keeps a local copy for offline use. The bundled
schedule is available when there is no readable download.
To add or correct entries, copy `race-schedule.json` from the repository into
the folder opened by **Open config**, edit it, and restart Teammate. Entries with
the same ID replace bundled entries. Keep IDs stable when correcting the same
slot and specify exact times in UTC. See the
[official Special Events calendar](https://www.iracing.com/special-events/) and
[Creventic 992 event details](https://www.iracing.com/this-week-iracing-creventic-992-endurance-cup-special-event/).

To update the season feed, review the
[official season PDF](https://members-assets.iracing.com/public/schedulepdf/SeasonSchedule.pdf)
and run `node tools/import-season-schedule.cjs <pdf-extraction.json> <weekly-cars.json>`.
The Season 4 inputs were the
[November PDF extraction](https://github.com/Girgetto/iracing-calendar/blob/b1f19f8a06b8302c30954fce6a7178aa5c76d032/data/iracing-season-data.json)
and [weekly car and track corrections](https://github.com/SpeedoMacMuffin/iracingSchedule/blob/8aee0af3b1f0c55c78cc4d5e663a57ef8b1eb739/schedule.json)
for the three rotating-car series and rounds for AMSOIL USAC. The importer uses the published frequency for
timeslots. Simulated dates and times in the PDF refer to in-sim conditions.
Merge the generated `season-schedule.json` and any updates to the special
events in `race-schedule.json` into `main`. Supported Teammate versions will
retrieve both files from the same commit. A release tag and a new installer are
unnecessary for data changes.

## Supported software

iRacing, Crew Chief V4, Trading Paints, Garage61, DDS Telemetry Coach, irDashies, Edge Overlays,
GO Fast (GO Setups), SimHub, iOverlay, Racelab, Elgato Stream Deck, CONSPIT
Launcher, SimConnect Manager, MOZA Pit House, iRSidekick, VRS Telemetry Logger,
Kapps, Joel Real Timing, OpenKneeboard, and Marvin's AIRA.

Applications that are not detected automatically can be configured with **Browse**.
DDS Telemetry Coach is detected in its standard per-user installation folder;
running portable copies are also detected. Other portable copies can be selected
with **Browse**. Coach remains a separate app and
uses the same launch and process-ownership rules as the other companions.
If Coach is installed after Teammate is already running, its missing path is
detected and saved automatically. Existing valid custom paths are preserved.

CONSPIT Link 2.0 requires administrator rights. On its first Teammate-managed start,
Windows asks once for permission to create a restricted Task Scheduler bridge. Later
iRacing sessions can start and stop CONSPIT without repeated UAC prompts. The bridge
accepts only `ConspitLink2.0.exe` installed under Program Files.

## Usage

1. Select **Rescan** after the first launch.
2. Use **Browse** for applications that were not detected.
3. Enable the applications that belong in the race stack with **Use**.
4. Select **Start race stack**.
5. Use **Stop launched** only when you intentionally want to close processes that
   were started by Teammate.

With **Auto Mode** enabled, Teammate waits in the background for `iRacingSim*` while
it is running. Enable **Start with Windows** separately if Teammate should be available
automatically after sign-in. Starting the iRacing UI alone does not trigger companion
apps; they start when the simulator session process appears. Ending a simulator
session leaves companions running while iRacing UI is open. The next session reuses
running companions and starts any missing selected apps. Cleanup begins only once
both iRacing UI and the simulator are closed, after a three-second confirmation.
Reopening either during confirmation cancels cleanup. Closing Teammate itself is
not the trigger for companion cleanup.

Closing Teammate itself does not close racing software.
Crew Chief restarts marked by its updater remain managed when Teammate launched the original process.
Use **Exit** from the notification-area icon menu when you want to stop Teammate
completely. Double-click the icon to restore the main window.

## Building from source

Requirements:

- Windows 10 or Windows 11
- .NET Framework C# compiler at
  `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`
- Windows PowerShell

Build locally:

```powershell
.\build.ps1
```

To embed a GitHub update source in a local build:

```powershell
.\build.ps1 -UpdateRepository "owner/iRacing-Digital-Teammate"
```

The executable is written to `dist\iRacing Digital Teammate.exe`. Install Inno
Setup 6 and run `build-installer.ps1` to create the Windows installer. `version.txt`
is the single source of truth for the application version.

## Publishing a release

1. Update `version.txt` and `CHANGELOG.md`.
2. Commit the change.
3. Create and push a matching tag, for example `v1.2.0`.
4. GitHub Actions builds the executable and installer, creates a portable ZIP,
   generates SHA-256 checksums, and publishes a GitHub Release.

The release build automatically embeds the repository identity supplied by GitHub,
so **Check for updates** points to the correct Releases feed without manual source edits.

## Project policy

See [CONTRIBUTING.md](CONTRIBUTING.md) before proposing changes and
[SECURITY.md](SECURITY.md) for responsible vulnerability reporting.

## License and trademarks

Copyright © 2026 Digital Downforce Sim Racing. All rights reserved. See [LICENSE](LICENSE).
The supplied DDS artwork is documented in [docs/BRAND_ASSETS.md](docs/BRAND_ASSETS.md).

iRacing and the names of third-party companion applications are trademarks of their
respective owners. This independent project is not affiliated with or endorsed by
iRacing.com Motorsport Simulations or the listed third-party application vendors.
