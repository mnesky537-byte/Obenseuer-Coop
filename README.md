# Obenseuer Co-op — Spacewar fork

Play Obenseuer with your friends. One player hosts their save, and up to three friends join their world through a Steam lobby.

The host's world is the real one. Guests play inside a copy of it, and everything they do goes through the host. A guest's own saves are never touched. The host keeps each guest's inventory and money, so a guest who rejoins later picks up where they left off.

This is a fork of [Obenseuer Co-op](https://github.com/axewoo/Obenseuer-Coop) 0.12.2 (`fixes-game-0.5.19`). The game runs through **Spacewar (AppID 480)**: Steam sees it under that AppID, so hosting, inviting and joining a lobby work the same way for everyone in it.

## What this fork changes

- **The game launches through Spacewar (AppID 480).** The SpacewarLink plugin binds the Steam layer to AppID 480 before the game initialises Steam, writes `steam_appid.txt` and stops Steam from relaunching the game under its own AppID. `SteamFix64.dll` makes a current Steam client accept that AppID. Steam lists you as playing Spacewar, and the lobby works normally.
- **A profiler.** Every 10 seconds the mod writes one `prof:` line to the log: frames, GC collections, GUI time and the most expensive co-op ticks.
- **Build fixes.** A fresh checkout builds: the project targets the .NET Framework 4.7.2 reference assemblies and takes `BepInEx.dll` and `0Harmony.dll` from the BepInEx core folder, so it needs no BepInEx NuGet packages.

## What is shared

- Lobby and joining through Steam invites, with friends-only lobbies of up to 4 players
- The host's clock and weather, plus a sleep vote: time only skips once everyone is in bed
- Other players, shown as characters with their name, look and pose, including sitting on seats
- Building: placing, moving and removing furniture
- Floor items, coins and containers, with a lock so only one player uses a container at a time
- Doors, locks, switches and other interactables
- Crafting stations, liquids and station power
- Shops, vending machines, dialogue and quests (only the host can start a quest)
- Free roam: players can split up and travel to different areas
- Elevators, trains, the sauna, slot machines and timed processes
- Death and respawn, plus a separate prison for each player
- Text chat, players on the map, and a players panel

## Requirements

- Obenseuer 0.5.19, with the Steam client running
- BepInEx 6 (Unity.Mono, x64) or BepInEx 5.4.23 or newer (Mono, x64)
- [Obenseuer Modding Framework](https://github.com/NomadsReach/Obenseuer-Modding-Framework) 0.9.0 or newer, including its WebUi module. Without WebUi you get a simpler lobby panel.

Everyone in a lobby needs the same build of this mod. A lobby refuses a player on a different version. Mixing BepInEx 5 and BepInEx 6 players is fine.

## Install

1. Install BepInEx and the Obenseuer Modding Framework for your loader.
2. Make a folder `BepInEx\plugins\ObenseuerCoop\` in the game folder.
3. Copy the DLL for your loader into it, along with the `web` and `fonts` folders:
   - BepInEx 6: `ObenseuerCoop.dll`
   - BepInEx 5: `ObenseuerCoop.BepInEx5.dll`

   Both come out of `bin\` and `bin\be5\` when you build from source, and the `web` and `fonts` folders are copied next to them automatically.
4. Copy `SpacewarLink.dll`, `SteamFix64.dll` and `SteamFix.ini` into `BepInEx\plugins\SpacewarLink\`. On the first launch the plugin creates `BepInEx\config\obenseuer.coop.spacewar.cfg` and writes `steam_appid.txt` (`480`) next to `Obenseuer.exe`.
5. In that config set `ShowStatus = false`.
6. Start Steam, then run `Obenseuer.exe` from the game folder.

Do not disable SpacewarLink or SteamFix64. Without them the game gets AppID 0 and the lobby does not work.

## Playing

1. The host opens Multiplayer in the main menu, presses Host lobby and then Invite friends.
2. Friends accept the Steam invite.
3. The host presses Load world and picks a save.
4. Once the host is in the world, friends press Join world. If several friends join at once, the host sends the world to them one at a time.

When the host leaves or closes the game, everyone else goes back to the main menu.

### Keys

| Key | What it does |
|---|---|
| F8 | Host a lobby |
| F7 | Leave the lobby |
| T | Open chat (`/help` lists the commands) |
| / | Open chat with a command started |
| F9 | Players panel (while paused) |
| F6 | Host only: ask everyone in other areas to come to you |
| F7 / F8 | When the host travels somewhere: go with them / stay |
| F7 / F8 | After dying: respawn outside your apartment door / load a save (host) or rejoin the host (guest) |

F8 and F7 can be rebound in the Mods menu under Mod Keybinds. The chat keys are in the config file.

## Spacewar files

| File | What it does |
|---|---|
| `steam_appid.txt` next to `Obenseuer.exe` | Holds `480`. SpacewarLink writes it next to the game executable. |
| `BepInEx\plugins\SpacewarLink\SpacewarLink.dll` | Binds the Steam layer to AppID 480, initialises Steam before the game does, blocks Steam from relaunching the game under its own AppID, and creates a `SteamManager` if the scene has none. |
| `BepInEx\plugins\SpacewarLink\SteamFix64.dll` + `SteamFix.ini` | Makes a current Steam client accept AppID 480. Without it the game gets AppID 0. `SteamFix.ini` also keeps the Steam overlay off. |
| `BepInEx\config\obenseuer.coop.spacewar.cfg` | The plugin's settings. `Force`, `AppId = 480`, `WriteAppIdFile`, `BlockRestart` and `EarlyInit` are the ones that make the launch work. |

## Settings

These are in `BepInEx\config\obenseuer.coop.cfg`. Most of them can also be changed in game; see [In-game settings](#in-game-settings).

| Setting | Default | What it does |
|---|---|---|
| `[Co-op] TimerSpeed` | 1 | Speeds up timed processes: upgrades, station crafting, furniture blueprints and plant growth. The host's value applies to everyone. 1 is normal speed. |
| `[Coop] SendLook` | true | Sends your character's look to the other players. |
| `[Map] ShowOtherPlayers` | true | Shows the other players on the map. The host is shown in gold. |
| `[Chat] OpenKey` | T | Opens chat. |
| `[Chat] OpenKeyAlt` | / | Opens chat with a slash already typed. |
| `[General] ClockSnapMinutes` | 5 | Guests only: if the clock drifts from the host's by more than this many game minutes, it jumps straight to the host's time. |
| `[General] ClockSmoothSeconds` | 2 | Guests only: how quickly a smaller clock drift is smoothed out. |
| `[Debug] Enabled` | true | Writes co-op details to the log. F10 turns it on and off in game. |

The log is in `BepInEx\logs\obenseuer.coop.log`. Please attach it if you report a problem.

## In-game settings

Press Esc in game. A **Co-op config** panel opens in the top-left corner, over the pause menu. Hover a row to see what it does. The panel edits the same keys as `BepInEx\config\obenseuer.coop.cfg` and saves them at once:

- Send look
- Timer speed (the host sets it for the lobby)
- Players on map
- Clock snap and clock smooth (guests)
- Mirror puppet
- Debug lines and debug verbose

Everything in the panel applies immediately — no need to rejoin the lobby, reload the world or restart the game. Only the mod keybinds and the startup self-checks need a restart, and they are not in the panel.

## Dialogue above heads

When a player talks to an NPC, the dialogue line appears above the speaker: the NPC's line above the NPC, the player's chosen reply above the player. Skipping a line removes it above the head too. The line is drawn on a screen-space overlay, so props and character heads never hide it. It stays while you are within 10 m of the speaker, keeps a constant size up to 3 m and shrinks further away. For the local conversation the game aims the dialogue camera at the NPC's `lookAtTarget`, so the line is placed at the screen centre; for another player's conversation the same `lookAtTarget` is used as the world anchor, which every client has, so everyone sees the line above the same head. Everyone in the same area sees it: the host and the guests broadcast their dialogues to each other.

The font is Erika Ormig. Put `Erika Ormig.ttf` into `BepInEx\plugins\ObenseuerCoop\fonts\` (the build copies the `fonts` folder next to the DLL). Without the file the mod falls back to the font the game uses in its dialogue window.

## Known limits

- Thunder is rolled separately on each machine, so it can differ between players.
- A guest who is exhausted does not pass out.
- When you leave a session, your clock goes back to where it was when the session started.

## Building from source

You need the .NET SDK and the game with BepInEx and the Obenseuer Modding Framework installed.

    dotnet build -c Release

That builds the BepInEx 6 version to `bin\`. For BepInEx 5:

    dotnet build -c Release -p:Loader=BepInEx5

That one goes to `bin\be5\`.

The build takes every reference from the game folder and the BepInEx core folder; there are no NuGet packages to restore. It looks for the game in the default Steam folder. Set it with `-p:GameDir=...`, the `OBENSEUER_DIR` environment variable, or a `GameDir.user.props` file in the repo root. If the BepInEx core is somewhere else, pass `-p:BepInExCore=...`.

The framework DLLs must be installed for the same loader you build: `ObenseuerCore` and `ObenseuerCore.WebUi` for BepInEx 6, or their `.BepInEx5` flavours for BepInEx 5.

## Credits

- [Obenseuer Co-op](https://github.com/axewoo/Obenseuer-Coop) by axewoo, the upstream mod this fork is based on
- [Obenseuer Modding Framework](https://github.com/NomadsReach/Obenseuer-Modding-Framework) by NomadsReach
- SpacewarLink and SteamFix ship with the Spacewar set-up

## License

MIT, see [LICENSE](LICENSE).
