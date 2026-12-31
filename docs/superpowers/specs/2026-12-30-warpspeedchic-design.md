# WarpSpeedChic: design

Status: approved in conversation, 2026-12-30. Items marked **(call)** were filled in while writing.

## Intent

A personal script that closes background apps before gaming works well, but its list is hard-coded to one PC. Friends asked for it. Make a public, open-source Windows app that anyone can fit to their own PC, including someone who has never opened a script.

## Goals

- Download one file, open it, tick apps, press one button. No installation.
- Show running apps with friendly names and the RAM and VRAM each uses.
- Remember the user's choices.
- Show RAM and VRAM gained afterwards.
- "Done playing" reopens what was closed.
- English and Portuguese, following the Windows display language.

## Non-goals

Uninstalling or permanently disabling anything, registry tweaks, overclocking, automatic game detection, silent updates, telemetry.

## Second release: game profiles

Not part of this build. A small "Game profiles" link opens a separate view, so the main window stays simple. A profile is a game plus its own list of apps to close. Its Play button or desktop shortcut closes the apps, launches the game, and offers to reopen everything when the game exits. Always-on detection was considered and rejected: it uses the memory the app exists to free, and its questions could appear over a loading game.

## Anti-goals

- Losing someone's unsaved work without asking.
- Destabilising Windows, or touching antivirus or anti-cheat.
- Closing anything the user did not tick.

## Behaviour

**List.** One row per running app belonging to the current user in the current session.
- Hidden: anything under the Windows folder, this app, antivirus and anti-cheat.
- Exception: a program named in the catalog may be shown even if it lives in the Windows folder (part of Phone Link does).
- Apps ticked before start ticked. On first run nothing is ticked.

**Catalog.** A plain text file built into the app lists common background apps: friendly name, the processes that make them up, and any service that restarts them. Catalog apps carry a "Suggested" label, and "Tick suggested" selects them all. Apps with a service (VPNs, remote access) are listed but not suggested, and games are never in the catalog. People can contribute lines.

**Start.**
1. If a ticked app has a running catalog service, stop it through one Windows admin prompt. If declined, carry on and say so.
2. Ask every visible window of the ticked apps to close, and wait up to 5 seconds.
3. End processes that have no visible window. They have no polite way to close. **(call)** Without this, almost every tray app would raise a question every time.
4. If any still show a window (typically "save changes?"), ask once, naming them, before forcing. The default answer is to leave them open.
5. Show "All set, you're now Warp Speed Chic!" with the RAM and VRAM gained, and name anything that could not be closed.

**Done playing.** Restart the stopped services (admin prompt), then reopen closed apps that are not already running. Apps come back fresh. The closed list survives closing WarpSpeedChic, and is discarded after a PC restart. **(call)**

**Memory figures.** RAM is the private working set, matching Task Manager. VRAM is dedicated GPU memory. If a PC has no dedicated VRAM reading, the VRAM figures are hidden. **(call)**

**Updates.** On opening, check the latest GitHub release. If it is newer, show "Update available"; one click downloads it, verifies it against the SHA-256 GitHub publishes for the file, swaps the exe and restarts. Never install without the click. A setting turns the check off. If offline, stay quiet. If the exe's folder cannot be written to, open the release page instead. **(call)**

**One-time permission (optional).** The first time a service has to change, explain the admin prompt and offer "Always allow". That installs a copy of the app in Program Files and a scheduled task that runs it as SYSTEM, which this user may start. It accepts only catalog services. It is replaced, with one prompt, after an update, and removed by unticking "Skip the admin prompt".

## Constraints

- Windows 10 and 11, 64-bit.
- Runs without admin rights. Only stopping and starting services is elevated, and that step accepts only services named in the built-in catalog.
- Network access only to GitHub, only for updates.
- The `.exe` is unsigned, so Windows may show an "unknown publisher" warning. The README explains it and how to build from source.
- The existing personal script is not modified.
- Nothing is published to GitHub without explicit approval.

## Approaches

| Approach | Trade-off |
|---|---|
| **C# app on the .NET Framework built into Windows (picked)** | Tiny file, nothing to install, and anyone can build it with the compiler Windows already has. Limited to older C# syntax. |
| PowerShell script with a window | Closest to the original, but downloaded scripts are blocked by default and look suspicious to non-technical people. |
| Electron or modern .NET | Nicer tooling, but a download of tens of MB or more, and Electron uses the RAM this app exists to free. |

## Left to the builder

Exact wording, spacing, dark theme colours, icon. MIT licence **(call)**. Name: WarpSpeedChic, with the subtitle "close background apps before you play".
