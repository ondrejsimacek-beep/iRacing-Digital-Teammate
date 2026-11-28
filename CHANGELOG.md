# Changelog

All notable changes to iRacing Digital Teammate are documented here.

The project uses semantic versioning. GitHub release tags use the `vX.Y.Z` format.

## [2.10.0] - 2026-11-28

- Refresh race calendar data from GitHub independently of app updates. Use the cached or bundled calendar when offline.

## [2.9.4] - 2026-11-28

- Remember the selected Applications or Races view and all race filters across restarts and updates.
- Replace settings atomically and recover the last readable profile if the primary file is damaged.

## [2.9.3] - 2026-11-28

- Show published race lengths in time or laps and add a live countdown for exact and unambiguous recurring starts.

## [2.9.2] - 2026-11-28

- Allow multiple disciplines to be selected together in the primary race filter.

## [2.9.1] - 2026-11-28

- Add a primary filter for iRacing disciplines, including Open Wheeler and Oval, alongside the existing race-type and car-class filters.

## [2.9.0] - 2026-11-28

- Include upcoming rounds from the public 2026 Season 4 schedule alongside Special Events.
- Filter by car class across multiclass series and show published endurance starts in local time.

## [2.8.1] - 2026-11-28

### Fixed

- Show races as clickable rows with a visible selection and use button menus for race filters.

## [2.8.0] - 2026-11-28

### Added

- Race view for selected Special Events and endurance races, with car, track and
  category filters, registration reminders and an action to open iRacing.

## [2.7.0] - 2026-11-23

### Changed

- Auto Mode still starts companions with the simulator, but now keeps them running
  between simulator sessions until iRacing UI and the simulator have both closed.
- Preserve managed processes and explicit external-cleanup choices across sessions
  in the same client cycle. A new simulator session starts only missing selected apps.
- Cancel pending cleanup if iRacing UI or the simulator reopens, or Auto Mode is disabled.
- Do not lose a simulator-start event when another launcher operation is in progress.

## [2.6.1] - 2026-11-01

### Fixed

- Recover a missing DDS Telemetry Coach executable path while Teammate is running,
  and save the detected path without requiring Rescan or a launcher restart.
- Recheck missing executable paths before manual and Auto Mode launches, so apps
  installed after Teammate started are no longer skipped using stale settings.

## [2.6.0] - 2026-10-29

### Added

- Click an app's icon to start that app immediately, without changing its USE setting for Auto Mode.

### Changed

- Start CONSPIT Launcher first and SimConnect Manager second in both manual and automatic stacks.
- Skip the launch delay for apps that are already running during a manual stack start.

## [2.5.2] - 2026-10-20

### Added

- Added DDS Telemetry Coach to the race stack, enabled by default. Standard per-user
  installations and already-running portable copies are detected automatically;
  other portable copies can be selected with Browse.

## [2.5.1] - 2026-10-20

### Added

- Added an explicit, default-off Close external option for irDashies and SimConnect
  Manager, so users can choose to close updater-started copies after a session.
- Added a restricted one-time elevated cleanup task for SimConnect Manager when
  its updater leaves the app running as administrator.

### Fixed

- Track same-installation child processes when a launcher exits after handing off
  to an executable with a different name, so session cleanup can stop them.

## [2.5.0] - 2026-10-07

### Added

- Added a copyable Last Session report for Auto Mode launches, skipped or externally
  running apps, Crew Chief updater restarts, and session cleanup results.
- Saved the latest session report locally beside the application settings.

## [2.4.1] - 2026-09-24

### Fixed

- Keep Crew Chief attached to a Teammate-managed session when its updater restarts it.
- Show whether a running application is managed by Teammate or was started externally.

## [2.4.0] - 2026-09-09

### Added

- Added automatic detection and lifecycle support for MOZA Pit House.

### Fixed

- Decoupled Auto Mode from Start with Windows so enabling Auto Mode no longer creates
  or restores a Windows startup shortcut after the user has disabled it.

## [2.3.0] - 2026-08-30

### Added

- Added a silent automatic update check after startup and while Teammate remains active,
  limited to once every 24 hours.
- Added a notification-area alert and menu action when a new version is available.
- Kept update downloads and installation behind explicit user confirmation.

## [2.2.1] - 2026-08-30

### Fixed

- Added a restricted one-time Task Scheduler bridge for the administrator-only CONSPIT Launcher.
- CONSPIT can now start without a UAC prompt on every iRacing session and is stopped through the same elevated task when the session ends.
- Limited the elevated bridge to `ConspitLink2.0.exe` installed under Program Files.

## [2.2.0] - 2026-08-28

### Added

- Added background update downloads from GitHub Releases.
- Added SHA-256 verification before an update installer can run.
- Added silent in-place installation followed by an automatic minimized restart in the notification area.

### Changed

- Updated repository references for the iRacing Digital Teammate product name.

## [2.1.1] - 2026-08-28

### Changed

- Replaced the decorative sidebar navigation with a live status panel for the iRacing session, configured race stack, and Auto Mode.
- Simplified the sidebar hierarchy while preserving the restrained DDS visual treatment.

## [2.1.0] - 2026-08-28

### Added

- Added a per-user Windows installer that creates Start menu entries, registers the app in Installed apps, and provides a standard uninstaller.
- Kept a portable ZIP release for users who do not want to install the application.

### Changed

- Renamed the product to iRacing Digital Teammate.
- Softened the interface to a graphite and near-black base with restrained violet and blue accents inspired by the DDS banner.
- Moved settings to `%APPDATA%\DDS\iRacing Digital Teammate` with automatic migration from previous releases.

## [2.0.0] - 2026-08-28

### Changed

- Rebranded the launcher from its previous identity to Digital Downforce Sim Racing (DDS).
- Reworked the full interface around the DDS violet, magenta, blue, cyan, and silver palette.
- Replaced the previous artwork, application icon, tray icon, company metadata, and public documentation with the supplied DDS logo and banner.
- Moved settings to `%APPDATA%\DDS\iRacing Teammate` while automatically migrating existing user configuration.

## [1.2.3] - 2026-08-26

### Added

- Automatic detection and lifecycle support for Edge Overlays.

## [1.2.2] - 2026-08-20

### Added

- Notification-area mode with restore and explicit exit actions.

### Changed

- Start with Windows now launches Teammate minimized to the notification area.
- Closing or minimizing the main window keeps Auto Mode running in the tray.

## [1.2.1] - 2026-08-19

### Added

- Automatic detection and lifecycle support for CONSPIT Launcher and SimConnect Manager.

### Fixed

- Track replacement and child processes started by self-updating launchers, so
  Electron/Squirrel applications such as irDashies close with the iRacing session.

## [1.2.0] - 2026-08-19

### Added

- Start with Windows toggle for the current user.
- Auto Mode tied to the real iRacing simulator session lifecycle.
- Automatic companion-app cleanup after a three-second session-end confirmation.
- GitHub Releases update checker.
- Automatic repository embedding during GitHub Actions builds.
- GitHub build and release workflows.
- Support for irDashies, GO Fast, iRSidekick, VRS Telemetry Logger, Kapps,
  Joel Real Timing, OpenKneeboard, and Marvin's AIRA.
- Hide/show controls for individual application cards.

### Changed

- iRacing detection now reads its installed location and scans fixed-drive game folders.
- Garage61 detection supports its current roaming installation directory.
- Brand artwork is embedded in the executable.

## [1.0.0] - 2026-08-19

- Initial Windows launcher with sequential race-stack launch, safe tracked-process
  shutdown, application discovery, persistent configuration, and livery-inspired UI.
