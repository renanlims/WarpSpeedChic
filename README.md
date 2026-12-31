# WarpSpeedChic

Close background apps before you play.

[Leia em português](README.pt-BR.md)

**[Download WarpSpeedChic.exe](https://github.com/renanlims/WarpSpeedChic/releases/latest/download/WarpSpeedChic.exe)** for Windows 10 or 11, 64-bit. There is no setup to run.

![The app listing running programs with the RAM and VRAM each one uses](docs/screenshot-en.png)

## How to use it

1. Open WarpSpeedChic and tick the apps you want closed. It remembers your choices.
2. Press **Start game mode**, then open your game.
3. When you finish, press **Done playing** to reopen what was closed.

Apps marked **Suggested** are common background apps. Hover over a name to see where the program is. Nothing closes unless you tick it.

The app is in English or Portuguese. It follows your Windows display language: Portuguese if Windows is in Portuguese, English for everything else.

## "Windows protected your PC"

Windows shows this for programs from publishers it does not recognise. Avoiding it usually means paying for a signing certificate, which this free project does not have. To continue, choose **More info**, then **Run anyway**. If you would rather not trust a download, read the code here and [build it yourself](#build-it-yourself).

## What to expect

- Apps are asked to close normally first. If one still has a window open, perhaps because of unsaved work, you are asked before it is forced. Apps with no window, such as those in the system tray, are closed directly.
- Reopened apps start fresh. They may not return to exactly where you left them.
- Nothing is uninstalled or permanently disabled. The list of closed apps is forgotten when you restart the PC.
- Windows components and known antivirus and anti-cheat programs are left out of the list.
- A few apps, such as Parsec and Tailscale, restart themselves through a Windows service. Closing those needs admin permission, and nothing else does. See [Skipping the admin prompt](#skipping-the-admin-prompt). They are never suggested, because you may rely on them for remote access or a VPN.
- Steam and games are never suggested, because closing Steam can close your game.

## Skipping the admin prompt

If you close apps such as Parsec or Tailscale, Windows asks for admin permission each time. The first time, WarpSpeedChic explains this and offers **Always allow**, so you only approve it once.

Choosing it adds two things to your PC:

- a copy of the app in `C:\Program Files\WarpSpeedChic`, where only administrators can change it
- a Windows scheduled task named `WarpSpeedChic` that runs that copy with system rights

The copy only closes or starts apps that have a service listed in [`src/catalog.txt`](src/catalog.txt), and refuses anything else. Other programs on your account could also use it to close or start those same apps. Windows asks once more after each WarpSpeedChic update, because the copy has to be replaced.

To remove both, untick **Skip the admin prompt**. Do this before deleting the app.

## Privacy

The app collects nothing. It goes online only to ask GitHub whether there is a newer version, and installs one only when you click the update button. Untick **Check for updates** to stop that. Your choices are stored in `%APPDATA%\WarpSpeedChic`.

## Feedback and contributions

You don't need to know how to code to help. All you need is a free GitHub account, and you can write in English or Portuguese.

- **[Suggest an app](https://github.com/renanlims/WarpSpeedChic/issues/new?template=1-suggest-an-app.yml)** that should be marked **Suggested**.
- **[Report a problem](https://github.com/renanlims/WarpSpeedChic/issues/new?template=2-report-a-problem.yml)** if something didn't close, didn't reopen or didn't work.
- **[Share an idea or feedback](https://github.com/renanlims/WarpSpeedChic/issues/new?template=3-share-an-idea.yml)**, including anything you found confusing.

An app doesn't have to be on the suggested list to be closed. You can already tick any app the window shows.

### Add an app yourself

If you're comfortable with GitHub, you can edit the list directly:

1. Open [`src/catalog.txt`](https://github.com/renanlims/WarpSpeedChic/edit/main/src/catalog.txt) for editing. GitHub makes your own copy to work on.
2. Add one line under the right heading: the app's name, then its `.exe` names without `.exe`, main one first. For example:

   ```text
   Epic Games Launcher | EpicGamesLauncher, EpicWebHelper |
   ```

3. Choose **Propose changes**, then **Create pull request**, and say how you tested it.

Leave the part after the last `|` empty unless the app restarts itself through a Windows service. Please leave out games, because closing them could end someone's game. For code changes, run the tests first (see below).

## Build it yourself

You need no extra tools, because Windows includes the compiler. Download the code, open PowerShell in its folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The app appears in `dist`. Add `-Test` to run the tests.

## License

[MIT](LICENSE)
