# GTAG Database Checker

A small Gorilla Tag mod (BepInEx) that checks the players in your room against a public list of flagged accounts and shows a notification when it finds one.

- **No menu.** It runs in the background. No buttons, no pages, no key to press.
- **Custom notification cards** in the top-right corner of your view (top-left if you set `Side = Left`; VR and desktop): rounded dark card, colored accent border and soft glow that pulse, round badge icon (`!` for alerts, `i` for system cards), a pill chip (`FLAGGED`, `SYSTEM`), player name, flag label and a drain bar. Cards slide in and fade out.
- **Optional halo** above flagged players: a thin fixed ring, a soft ring that pulses outward and a small center diamond, colored with the color from the list.
- **Auto-updating list.** Downloads `playerlist.json` at startup and refreshes it every few minutes, so new entries apply without restarting the game.

The list comes from:
`https://raw.githubusercontent.com/Twil1ght-L4D2/GorillaTag-ModChecker-List/refs/heads/main/playerlist.json`

> Preview the notification cards in a browser: open `preview.html` (fake game background, buttons to trigger cards, corner and duration controls).

---

## Download

- DLL: [GtDatabaseChecker.dll](https://github.com/Twil1ght-L4D2/GTDatabaseChecker/raw/main/release/GtDatabaseChecker.dll)
- Releases: [github.com/Twil1ght-L4D2/GTDatabaseChecker/releases](https://github.com/Twil1ght-L4D2/GTDatabaseChecker/releases)
- Source code: [github.com/Twil1ght-L4D2/GTDatabaseChecker](https://github.com/Twil1ght-L4D2/GTDatabaseChecker)

The project is open source under the MIT license. See [LICENSE](LICENSE).

---

## Installation

1. Install [BepInEx](https://github.com/BepInEx/BepInEx) (the version used by Gorilla Tag mods).
2. Copy `GtDatabaseChecker.dll` into:
   `Gorilla Tag/BepInEx/plugins/`
3. Start the game. On spawn you get a short card: `Database ready · N flagged players`.

The mod does not need the list file on disk. It always downloads the latest version.

---

## What happens in a room

- When you join a room, every flagged player already present gets one card:
  `DATABASE CHECKER` / `PlayerName` / `Cheater - Mod Menu` / `FLAGGED`.
- When a flagged player joins after you, you get the same notification.
- A flagged player gets only one notification per visit to the room. If they leave and join again, you get it again.
- A pulsing ring floats above each flagged player's head (can be turned off).

If the download fails (offline, GitHub down), the mod keeps the last good list it downloaded in this session. If no list was ever downloaded, no player is flagged. The mod never flags players on its own.

---

## Configuration

The first launch creates `BepInEx/config/yorha.databasechecker.cfg`.

| Section | Key | Default | Meaning |
|---|---|---|---|
| Notifications | `Enabled` | `true` | Show notifications for flagged players. |
| Notifications | `DurationSeconds` | `8` | How long a notification stays on screen. |
| Notifications | `NotifyOnRoomJoin` | `true` | Alert for flagged players already in the room when you join. |
| Notifications | `NotifyOnPlayerJoin` | `true` | Alert when a flagged player joins after you. |
| Notifications | `Side` | `Right` | Screen corner for the cards: `Right` or `Left`. |
| Halo | `Enabled` | `true` | Show a colored ring above flagged players. |
| Database | `Url` | *(public list URL)* | URL of the `playerlist.json` file. |
| Database | `RefreshMinutes` | `5` | How often the list is downloaded again (minimum 1). |

Changes to `Halo.Enabled` and `Notifications.Enabled` apply live. Other values apply on the next refresh or restart.

---

## List format

`playerlist.json` is a JSON object with a `specialPlayers` array:

```json
{
  "version": "1.4.0",
  "description": "Public list of flagged Gorilla Tag accounts",
  "specialPlayers": [
    {
      "userId": "1F36F73CEB9D3418",
      "label": "Cheater - Mod Menu",
      "color": "#FF1744"
    }
  ]
}
```

- `userId`: the player's Photon / PlayFab ID. This is the ID Gorilla Tag shows in the player's info; it cannot be changed by renaming.
- `label`: text shown in the notification.
- `color`: hex color (`#RRGGBB` or `RRGGBB`) used for the halo. White if missing or invalid.

The mod ignores rows with an empty `userId`.

---

## Build from source

Requirements: .NET SDK, Gorilla Tag with BepInEx installed at the default Steam path.

```powershell
dotnet build GtDatabaseChecker.csproj -c Release
```

The build copies `GtDatabaseChecker.dll` to `BepInEx/plugins` automatically. Paths to the Gorilla Tag DLLs are at the top of `GtDatabaseChecker.csproj`; edit them if your install is not at `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag`.

The notification cards are built in `NotificationUi.cs` with Unity UI and TextMeshPro, with no external UI library. Users only install one file.

---

## Notes

- The checker only reads the public list. It does not detect mods from game data, and it does not send anything about you or other players.
- The list is maintained by its authors. A flag is a claim from that list, not a proof.

---

## License

MIT. See [LICENSE](LICENSE).
