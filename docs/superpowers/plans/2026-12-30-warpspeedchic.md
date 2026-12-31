# WarpSpeedChic Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A no-install Windows app that closes the background apps a user ticks, shows the RAM and VRAM gained, and reopens them afterwards.

**Architecture:** Logic lives in small static classes with no UI dependency, tested by a console test program. One WPF window, its XAML embedded and loaded with `XamlReader`, calls them on a background thread. The same exe runs elevated with a service argument for the one admin step.

**Tech Stack:** C# 5, .NET Framework 4.8, WPF, WMI, DXGI. Compiled by `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.

**Spec:** `docs/superpowers/specs/2026-12-30-warpspeedchic-design.md`

## Global Constraints

- Windows 10 and 11, 64-bit. C# 5 syntax only (no `$""`, `?.`, `nameof`, expression bodies).
- No third-party dependencies. Network access only to GitHub, only for updates, never installed without a click.
- Manifest is `asInvoker`; only service stop/start is elevated, and only for services in the built-in catalog.
- Never close anything the user did not tick. Never force an app with a visible window without asking.
- All user-visible text exists in English and Portuguese.
- Never modify the original personal script or its folder. Tests only close processes they started.
- No personal data in the repo: commits use the GitHub noreply address, set for this repo only.
- Do not create the GitHub repo, push, or release without the user's explicit yes.

## Review Focus

1. A "save changes?" dialog is open: the app stays open unless the user agrees to force it (Task 3).
2. The admin prompt is declined: other apps still close and the user is told (Task 3).
3. The settings file is corrupt or missing: the app starts with nothing ticked (Task 2).
4. An app updated or was removed while closed, so its saved path is gone: skip it, reopen the rest, name it (Task 3).
5. No dedicated GPU or no GPU counters: VRAM is hidden and nothing crashes (Task 1).

## Files

| File | Responsibility |
|---|---|
| `build.ps1` | Compile app to `dist\WarpSpeedChic.exe`; `-Test` compiles and runs tests |
| `src/catalog.txt`, `src/Catalog.cs` | Known background apps, protected names |
| `src/Memory.cs` | RAM and VRAM, total and per process |
| `src/AppScanner.cs` | Running processes to list rows |
| `src/Store.cs` | Saved ticks and closed-app list |
| `src/Closer.cs`, `src/Services.cs` | Close, reopen, elevated service step |
| `src/Updater.cs` | Check, verify and install a newer release | and Portuguese text |
| `src/MainWindow.xaml`, `src/MainWindow.cs`, `src/Program.cs` | Window and entry point |
| `src/app.manifest`, `src/app.ico` | DPI awareness, `asInvoker`, icon |
| `tests/Tests.cs` | Assert-based console tests; exit code 1 on failure |

---

### Task 1: Build, catalog and running-app list

**Files:** Create `build.ps1`, `.gitignore` (`dist/`), `src/catalog.txt`, `src/Catalog.cs`, `src/Memory.cs`, `src/AppScanner.cs`, `tests/Tests.cs`

**Produces:**
- `class CatalogApp { string Name; string[] Processes; string[] Services; }`
- `Catalog.Parse(string text) -> List<CatalogApp>`, `Catalog.All`, `Catalog.IsProtected(string processName) -> bool`
- `struct MemoryUse { long Ram; long Vram; }`, `Memory.PerProcess() -> Dictionary<int, MemoryUse>`, `Memory.FreeRam() -> long`, `Memory.FreeVram() -> long?` (bytes)
- `class ProcInfo { int Id; string Name; string Path; string Description; DateTime Started; }`
- `class AppRow { string Key; string Name; bool Suggested; string[] Services; List<ProcInfo> Processes; long Ram; long Vram; }`
- `AppScanner.Snapshot() -> List<ProcInfo>`, `AppScanner.Group(List<ProcInfo>, List<CatalogApp>, Dictionary<int, MemoryUse>, string windowsDir) -> List<AppRow>`

- [ ] **Step 1:** `git init -b main`; set repo-local `user.email` to `<id>+renanlims@users.noreply.github.com` (id from `gh api user --jq .id`) and `user.name` to `renanlims`. Commit `docs/`.
- [ ] **Step 2: Write failing tests**

```csharp
Parse("# note\nParsec | parsecd | Parsec\nDiscord | Discord |\n")
  // 2 apps; [0].Services == {"Parsec"}; [1].Services is empty
Parse("broken line")                       // throws FormatException naming the line
IsProtected("vgtray"), IsProtected("EasyAntiCheat"), IsProtected("SecurityHealthSystray") // true
Group: opera + opera_crashreporter         // one "Opera GX" row, Ram summed, Suggested
Group: unknown foo.exe, Description "Foo"  // row "Foo", Key "foo", not Suggested
Group: unknown foo.exe, no Description     // row "foo"
Group: C:\Windows\x.exe                    // hidden
Group: CrossDeviceResume in C:\Windows\SystemApps // shown under "Phone Link"
Group: C:\WindowsOld\y.exe                 // shown (folder match, not prefix match)
Group: "easyanticheat" in any folder       // hidden
Memory.PickAdapter(no usage rows)          // null, so FreeVram is null
Memory.FreeRam() > 0; PerProcess() contains the test process with Ram > 0
```

- [ ] **Step 3:** Run `.\build.ps1 -Test`. Expected: compile failure, types missing.
- [ ] **Step 4: Implement**
  - Catalog format: `Name | process, process | service, service`; `#` starts a comment. Seed it from the original script's list (its `$apps` and `$servicos`), plus Chrome, Brave, Spotify, Slack, Zoom, Telegram, OneDrive, Skype, Steam's rivals' launchers (EA, Ubisoft Connect, GOG Galaxy, Battle.net), and Adobe Creative Cloud. Do not list Steam or AnyDesk: closing Steam can close a game, and AnyDesk is deliberate remote access.
  - `Snapshot`: current session and current user only. Get the path with `QueryFullProcessImageName` and `PROCESS_QUERY_LIMITED_INFORMATION`; skip processes that cannot be read. Exclude this process.
  - Protected also covers any process under an antivirus product's folder (WMI `root\SecurityCenter2`, `AntiVirusProduct.pathToSignedProductExe`); ignore the query if it fails.
  - Per process: `Win32_PerfRawData_PerfProc_Process.WorkingSetPrivate` and `Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory.DedicatedUsage` (sum rows by the pid in `pid_<n>_luid_...`).
  - `FreeVram`: DXGI `EnumAdapters1`/`GetDesc1` for size, matched by LUID to `..._GPUAdapterMemory.DedicatedUsage`. `PickAdapter` takes the matched adapter with the most dedicated memory; virtual displays can duplicate an adapter without a usage row.
- [ ] **Step 5:** Run `.\build.ps1 -Test`. Expected: all pass. Commit.

### Task 2: Remembered choices

**Files:** Create `src/Store.cs`; modify `tests/Tests.cs`

**Produces:**
- `class ClosedApp { string Key; string Name; string Path; string AppId; string[] Services; }`
- `class Store { Store(string folder); HashSet<string> Ticked; List<ClosedApp> Closed; void Load(DateTime bootTime); void Save(); }`

- [ ] **Step 1: Write failing tests** in a temp folder

```csharp
save ticked {"discord"} and one ClosedApp, load       // same values back
load with a boot time more than 1 minute newer        // Closed empty, Ticked kept
load with no file; load with file content "{garbage"  // empty store, no exception
```

- [ ] **Step 2:** Run tests. Expected: FAIL.
- [ ] **Step 3: Implement** with `JavaScriptSerializer`, one `settings.json`. The app uses `%APPDATA%\WarpSpeedChic`. Save by writing a temp file and replacing, so a crash cannot truncate it. The 1-minute margin absorbs clock drift.
- [ ] **Step 4:** Run tests. Expected: PASS. Commit.

### Task 3: Close and reopen

**Files:** Create `src/Closer.cs`, `src/Services.cs`; modify `tests/Tests.cs`

**Consumes:** `AppRow`, `ClosedApp`, `Catalog.All`

**Produces:**
- `class CloseResult { List<ClosedApp> Closed; List<string> Failed; bool ServicesDeclined; }`
- `Closer.Close(List<AppRow> rows, int waitMs, Func<List<string>, bool> askForce, Func<string, string[], bool> runServices) -> CloseResult`
- `Closer.Reopen(List<ClosedApp> apps, HashSet<string> runningKeys, Func<string, string[], bool> runServices) -> List<string>` (names that could not be reopened)
- `Services.RunElevated(string verb, string[] names) -> bool` (false if declined or failed), `Services.Execute(string verb, string[] names) -> int` (exit code), `Services.Allowed(string[] names) -> bool`

- [ ] **Step 1: Write failing tests.** Compile a small helper exe with a mode argument: `normal` window, `stubborn` window that cancels closing, `hidden` with no window.

```csharp
normal   // exits, askForce never called, in Closed
hidden   // exits, askForce never called, in Closed
stubborn, askForce returns false // still running, in Failed, not in Closed
stubborn, askForce returns true  // exits, in Closed
process already gone before Close // no exception
pid reused (Started differs)      // that process is not touched
runServices returns false         // ServicesDeclined, other apps still closed
Services.Allowed({"Parsec"}) true; Allowed({"WinDefend"}) false; Allowed({}) false
Reopen: one missing path, one helper // helper starts, missing name returned
Reopen: key already running          // not started twice
```

- [ ] **Step 2:** Run tests. Expected: FAIL.
- [ ] **Step 3: Implement** in the spec's order.
  - Polite close: `EnumWindows`, then post `WM_CLOSE` to every visible top-level window of the row's processes.
  - Before each kill, recheck process start time against `ProcInfo.Started`.
  - `runServices` gets `"stop"` or `"start"` and only services that are running (for stop). Skip it when there are none.
  - Reopen target: the first catalog process that was running, else the row's oldest process. Packaged apps record `GetApplicationUserModelId` and start through `explorer.exe shell:AppsFolder\<AppId>`; others start by path with their own folder as working directory.
  - `RunElevated` relaunches this exe with `--services stop|start Name,Name` and verb `runas`; `Execute` refuses names that fail `Allowed`.
- [ ] **Step 4:** Run tests. Expected: PASS. Commit.

### Task 4: Updates

**Files:** Create `src/Updater.cs`; modify `src/Store.cs`, `tests/Tests.cs`

**Produces:**
- `class Release { Version Version; string Url; string Sha256; }`
- `Updater.ParseRelease(string json) -> Release` (null when unusable), `Updater.IsNewer(Release r, Version current) -> bool`
- `Updater.Check() -> Release` (null on any network failure), `Updater.Install(Release r, string exePath, Action<string, string> download) -> void` (download takes url, target file)
- `Updater.CleanUp(string exePath)` deletes `<exe>.old` and `<exe>.new`
- `Store.CheckUpdates` (bool, default true)

- [ ] **Step 1: Write failing tests**

```csharp
ParseRelease(tag "v1.2.0", asset WarpSpeedChic.exe with digest "sha256:<64 hex>") // 1.2.0, url, hash
ParseRelease: no matching asset, no digest, url not under https://github.com/renanlims/WarpSpeedChic/releases/download/, bad tag, "{garbage" // null each
IsNewer: 1.2.0 over 1.1.9 true; 1.10.0 over 1.9.0 true; same version false; older false
Install, matching hash   // exe replaced, old content in <exe>.old
Install, wrong hash      // throws, exe unchanged, no <exe>.new left
Install, download throws // throws, exe unchanged, no <exe>.new left
Store: CheckUpdates defaults true, survives save and load
```

- [ ] **Step 2:** Run tests. Expected: FAIL.
- [ ] **Step 3: Implement.** `GET https://api.github.com/repos/renanlims/WarpSpeedChic/releases/latest`, TLS 1.2, User-Agent `WarpSpeedChic`, 10 second timeout. A running exe can be renamed but not overwritten: rename to `.old`, move `.new` into place, and restore `.old` if that move fails.
- [ ] **Step 4:** Run tests. Expected: PASS. Commit.
### Task 5: The window

**Files:** Create `src/Strings.cs`, `src/MainWindow.xaml`, `src/MainWindow.cs`, `src/Program.cs`, `src/app.manifest`, `src/app.ico`; modify `build.ps1`, `tests/Tests.cs`

**Consumes:** everything above.
**Produces:** `Strings.Get(string key) -> string`, `Strings.Language` (`"pt"` when the UI culture is Portuguese, else `"en"`), `dist\WarpSpeedChic.exe`

- [ ] **Step 1: Write failing tests:** both languages have identical key sets with no empty values; the embedded XAML loads; `Strings.Get` on every key used in the XAML succeeds.
- [ ] **Step 2:** Run tests. Expected: FAIL.
- [ ] **Step 3: Implement**
  - Layout from the approved sketch: free RAM and VRAM on top; scrolling list with tick, name, "Suggested" label, RAM, VRAM, sorted by RAM; then "Tick suggested", "Refresh", "Start game mode", "Done playing".
  - After closing: "All set, you're now Warp Speed Chic!" above the gains. "Update available" button only when there is one; a "Check for updates" tick controls the check. contrast, full keyboard use, and names for screen readers.
  - Scan and close off the UI thread, buttons disabled meanwhile. "Start" is disabled with nothing ticked; "Done playing" is disabled with nothing to reopen.
  - Unticked-but-not-running choices are kept when saving. Save the closed list right after closing.
  - The force question names the apps, warns about unsaved work, and defaults to No.
  - `Program.Main` handles `--services` before any UI. One instance at a time through a mutex. Unhandled errors show a message instead of vanishing.
- [ ] **Step 4:** Run tests. Expected: PASS.
- [ ] **Step 5: Check the real app** with a harmless app started for the purpose (Notepad with unsaved text): it is listed, the force question appears, No keeps it open, Yes closes it, "Done playing" reopens it. Take screenshots in both languages and at 150% scaling. Commit.

### Task 6: Ready to share

**Files:** Create `README.md`, `README.pt-BR.md`, `LICENSE` (MIT), `docs/screenshot-en.png`, `docs/screenshot-pt.png`

- [ ] **Step 1:** Write both READMEs: what it does, screenshot, download button (latest release), three steps, the "unknown publisher" warning and why it appears, what it never touches, that it contacts only GitHub and how to turn that off, how to add an app to the catalog, how to build (`.\build.ps1`). Screenshots must show only sample apps, not the user's own list.
- [ ] **Step 2:** From a fresh clone in a temp folder, run `.\build.ps1 -Test` then `.\build.ps1`. Expected: tests pass and `dist\WarpSpeedChic.exe` opens.
- [ ] **Step 3:** Search the tracked files and `git log --format=%ae` for the user's email, PC name and Windows username. Expected: none. Commit.
- [ ] **Step 4:** Ask the user to try the app and approve publishing. Only after a yes: `gh repo create WarpSpeedChic --public --source . --push`, then `gh release create v1.0.0 dist\WarpSpeedChic.exe`.
