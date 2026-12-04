# Left Turn Balancer

[한국어](README.ko.md) · [Paradox Mods](https://mods.paradoxplaza.com/mods/170620/Windows)

A Cities: Skylines II code mod that balances private cars and delivery trucks across eligible left-turn lanes. It prefers a dedicated left-turn lane when both a dedicated lane and a shared through/left lane connect to the route. It uses the shared lane as more cars queue for the dedicated lane. Vehicle restrictions, lane connections, reservations, and traffic signals are respected.

Enable **Balance left-turn traffic** in the game's **Left Turn Balancer** options. The option is off by default. Version **1.2.0** supports PC game build **1.7.0f1**. The options are available in English, Korean, Japanese, and Simplified Chinese.

## Build and verify

Run these commands in PowerShell 7 from the repository root. Pass `-GamePath` to each script for a custom Steam library.

```powershell
./build.ps1
./verify-offline.ps1
./verify-installation.ps1
```

For a local test, close the game and copy `dist/LeftTurnBalancer` into the game's user-data `Mods` folder. The mod uses the installed game's assemblies at build time.
