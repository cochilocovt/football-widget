# Football Widget

Upcoming LaLiga, Premier League, Copa del Rey and Champions League matches on your desktop, in your local time, with kickoff alerts for the teams you follow. For Windows and macOS.

- **[Download for Windows](https://github.com/cochilocovt/football-widget/releases/latest/download/FootballWidget.exe)**
- **[Download for Mac](https://github.com/cochilocovt/football-widget/releases/latest/download/FootballWidget-mac.dmg)**

## Install (Windows 10 or 11)

1. Download `FootballWidget.exe` and double-click it.
2. If Windows shows **"Windows protected your PC"**, click **More info**, then **Run anyway**. This appears because the app is not code-signed. Only do this if you downloaded it from this page or got it from someone you trust.
3. Click **Yes** to install. No admin rights and nothing else to download.

## Install (macOS 13 or later)

1. Download `FootballWidget-mac.dmg`, open it and drag **Football Widget** into **Applications**.
2. Open it. macOS will say it cannot verify the app, because it is not notarized by Apple. Close that message, go to **System Settings > Privacy & Security**, scroll down and click **Open Anyway**.
3. A football icon appears in the menu bar, and the widget on your desktop.

## Follow teams

Click the star in the widget header and tick your teams, or right-click a match. You get a notification 30 minutes and 5 minutes before kickoff. Followed teams are tracked in all eight competitions. Matches in other tournaments (FA Cup and so on) are not covered.

- **Windows:** the widget must be running (it starts with Windows) and the PC awake.
- **Mac:** allow notifications when asked. Alerts already scheduled arrive even if you quit the widget.

## Use

- Drag the title to move it, drag an edge or corner to resize.
- Add Serie A, Bundesliga, Ligue 1 or Europa League, or keep it on top: right-click on Windows, menu bar icon on Mac.
- Uninstall: right-click menu on Windows; on Mac, quit and move the app to the Bin.

## Good to know

- Match data comes from ESPN's public feed. It is unofficial and could stop working if ESPN changes it.
- The app connects only to ESPN, for fixtures and club crests. It stores its settings on your PC and collects nothing.
- If Windows **Smart App Control** is switched on, it blocks unsigned apps like this one and offers no "Run anyway" button.

## Build from source

Uses the C# compiler that ships with Windows, so there is nothing to install.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`install.ps1` builds and installs in one step; `install.ps1 -Uninstall` removes it. `tests\run.ps1` checks the alert timing.

On a Mac: `bash mac/test.sh` and `bash mac/build.sh`.
