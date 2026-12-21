# Football Widget

Upcoming LaLiga, Premier League, Copa del Rey and Champions League matches on your Windows desktop, in your local time.

**[Download FootballWidget.exe](https://github.com/cochilocovt/football-widget/releases/latest/download/FootballWidget.exe)**

## Install (Windows 10 or 11)

1. Download `FootballWidget.exe` and double-click it.
2. If Windows shows **"Windows protected your PC"**, click **More info**, then **Run anyway**. This appears because the app is not code-signed. Only do this if you downloaded it from this page or got it from someone you trust.
3. Click **Yes** to install. No admin rights and nothing else to download.

## Use

- Drag the title to move it, drag an edge or corner to resize.
- Right-click to add Serie A, Bundesliga, Ligue 1 or Europa League, keep it on top, or uninstall.

## Good to know

- Match data comes from ESPN's public feed. It is unofficial and could stop working if ESPN changes it.
- The app connects only to ESPN, for fixtures and club crests. It stores its settings on your PC and collects nothing.
- If Windows **Smart App Control** is switched on, it blocks unsigned apps like this one and offers no "Run anyway" button.

## Build from source

Uses the C# compiler that ships with Windows, so there is nothing to install.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`install.ps1` builds and installs in one step; `install.ps1 -Uninstall` removes it.
