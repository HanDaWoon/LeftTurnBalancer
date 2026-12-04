# Left Turn Balancer

[한국어](README.ko.md) · [Paradox Mods](https://mods.paradoxplaza.com/mods/170620/Windows)

A Cities: Skylines II code mod that distributes left-turning cars and delivery trucks between a dedicated left-turn lane and a shared straight/left lane. For example, if both lanes can lead into the same next road, the mod directs some left-turning traffic into the dedicated lane to leave room for vehicles going straight. It also uses the shared lane when the dedicated lane gets busier.

## Install and enable

1. Subscribe to [Left Turn Balancer on Paradox Mods](https://mods.paradoxplaza.com/mods/170620/Windows) and enable it in your active playset.
2. Open **Options → Left Turn Balancer** and turn on **Balance left-turn traffic**. The option is off by default.
3. Run the simulation and watch an approach where both lanes can complete the same left turn. After changing lane connections, give vehicles time to receive updated routes.

Version **1.2.0** supports Cities: Skylines II **1.7.0f1** on Windows. The options are available in English, Korean, Japanese, and Simplified Chinese. The mod has no required DLC or other mod dependencies. If you use a lane-connector mod, its connections still determine which lane choices are legal.

## When it changes a lane choice

- Both turn connectors and the lanes on either side must fit the vehicle's existing route. The mod looks for a dedicated left-turn approach and a shared straight/left approach at the same junction. Junctions with additional eligible connectors or a shared approach that also offers a right turn stay under the game's normal selection.
- The mod compares recent left turns, planned left turns, and through traffic waiting on each approach. It periodically checks upcoming turns before the game's navigation update. Its short history is rebuilt as vehicles move through the city.
- The feature applies to private cars and delivery trucks. Emergency responders, public transport, and bicycles follow their usual routing. The mod skips invalid or updating routes and leaves fixed or reserved turns to the game.
- Access restrictions, vehicle-type restrictions, lane connections, and signals still apply. The mod changes a lane choice within the route. It cannot add turning capacity when the downstream road or the whole junction is blocked.

## Troubleshooting and removal

- **The setting is missing.** Check that the active playset contains the code mod and restart the game after installing it.
- **A particular junction looks unchanged.** Verify that both approaches can complete the same left turn and that both connect to the road segments the vehicle will use next. Some custom lane layouts have different connectors even when the road markings look the same. Let newly routed vehicles reach the junction.
- **Check the log.** In the game's user-data folder, search `Player.log` for `[LeftTurnBalancer]`. A `Loaded` entry confirms initialization. `Planned 1 eligible left turns` records the first assignment in a city.
- **Turn it off.** Disable **Balance left-turn traffic** to stop new mod assignments. Vehicles with an existing lane choice may follow it until the game replans their route. There is no mod-specific city save data to migrate. You can also remove the mod from your playset between sessions.

## Build and verify

Run these commands in PowerShell 7 from the repository root. Pass `-GamePath` to each script for a custom Steam library.

```powershell
./build.ps1
./verify-offline.ps1
./verify-installation.ps1
```

The offline checks cover lane-choice bias, road and navigation guards, and the expiry of recorded assignments. The installation check resolves game references and confirms that the mod runs before the game's navigation system. A simulation test in an existing city also recorded a successful lane assignment on 1.7.0f1.

For a local test, close the game and copy `dist/LeftTurnBalancer` into `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods`. Use one copy of the mod per playset. The build uses assemblies from the installed game.
