# Changelog

All notable changes to PCOpti are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.1.0] - 2026-12-06

### Added
- **Windows** page for non-FPS clean-ups: turn off web results in Start search, turn off Widgets / News and interests,
  limit Delivery Optimization to Microsoft's servers, and turn off hibernation to free the space used by `hiberfil.sys`.
- New gaming tweaks: turn off power throttling (Moderate), Windows 11 optimizations for windowed games, turn off the
  Sticky Keys / Filter Keys / Toggle Keys shortcuts, and turn off Memory Integrity (Advanced, with a clear security
  warning; unavailable when it's locked by policy).
- New service: Program Compatibility Assistant (set to Manual).
- **Home**: 90-second history graphs for CPU, RAM, disk and GPU; a "This PC" card (Windows, CPU, GPU and driver date,
  memory, free space, uptime); and **Things worth checking**, a short list of real issues such as a missing or old GPU
  driver, background recording, a nearly full drive or many startup apps. Each item links to the page that fixes it.
  There's still no score.
- **Network**: a connection test (latency, jitter and packet loss to your router and public servers, with a plain-English
  verdict) and a DNS speed test comparing your current DNS with Cloudflare, Google and Quad9. Quad9 added to the DNS switcher.
- **Cleaner**: browser caches (Chrome, Edge, Brave, Firefox), crash dumps and Windows Error Reporting files, and
  "Clean selected" with a single confirmation that lists every category and its size.
- **Startup Apps**: search, an All / Enabled / Disabled filter, and "show in Explorer" for each entry.
- **Backup & Restore**: revert a single change from its row, and export the change log to a text file.
- Each tweak card now shows an expected-impact badge ("Small gain", "Varies by PC", "Comfort, not FPS"...) and a
  "What exactly changes" section listing the exact registry values or commands.
- Tweak pages are grouped into sections (Power, Graphics, Input...) with search and an All / Not applied / Applied filter.
- Small notifications in the bottom-right corner after an action finishes.
- Sidebar counters (tweaks applied, startup apps enabled, space to clean, active changes).
- Keyboard shortcuts: Ctrl+1...Ctrl+9 for the pages, Ctrl+, for Settings.
- Window size and position are remembered. Subtle page transitions, with a "Reduce animations" setting.

### Changed
- Tweak status now distinguishes "Applied by PCOpti" (revertible to the saved value) from "Already set" (Windows was
  already configured that way).

## [1.0.0] - 2026-11-25

### Added
- Home page with live CPU, RAM, disk and GPU usage and a short guide. There is no "optimise everything" button.
- **Gaming Tweaks**, each applied and reverted individually: High Performance and Ultimate Performance power plans,
  Game Mode, Xbox Game Bar shortcuts, Game DVR background recording, Hardware-Accelerated GPU Scheduling,
  mouse acceleration, visual effects, transparency, background Store apps and notification pop-ups.
- **Startup Apps**: Run keys, Startup folders and Task Scheduler logon tasks, each with an enable/disable switch.
  It uses the same mechanism as Task Manager, so nothing is ever deleted.
- **Cleaner**: temp files, Windows Update cache, shader caches, thumbnail cache and Recycle Bin. Each shows its size first and asks for confirmation.
- **Network**: flush DNS, reset Winsock, and switch DNS between Cloudflare, Google and Automatic, with exact restore of the original settings.
- **Services**: a curated list of six services that are safe to set to Manual.
- **Game Boost**: close the background apps you pick (and reopen them later), and raise a game's CPU priority.
- **Backup & Restore**: an automatic backup before every change, a per-tweak Revert, "Revert all PCOpti changes",
  an optional System Restore point and a change log you can view.
- **Settings**: accent colour, and an update check that only notifies (off by default).
- Windows installer (`PCOpti-Setup-vX.Y.Z.exe`, built with Inno Setup): installs to Program Files, adds Start menu
  and optional desktop shortcuts, and uninstalls cleanly from Settings > Apps.
- Portable single-file `PCOpti.exe` (zip), self-contained, so no .NET install is needed.
- App icon.

[Unreleased]: https://github.com/isxxc21/PCOptim/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/isxxc21/PCOptim/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/isxxc21/PCOptim/releases/tag/v1.0.0
