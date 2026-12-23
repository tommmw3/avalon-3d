<div align="center">

# Avalon 3D

**A 3D game night at a medieval table: a hidden-role deduction game, a harbour-island trading game, a word game and 8 classic table games, all against smart bots or friends online.**

![Unity](https://img.shields.io/badge/Unity-6000.5-000000?logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-0078D6?logo=windows&logoColor=white)
![Tests](https://img.shields.io/badge/core%20tests-39%20passing-2ea44f)
![Languages](https://img.shields.io/badge/UI-21%20languages-orange)
[![License: MIT](https://img.shields.io/badge/license-MIT-yellow)](LICENSE)
[![PRs welcome](https://img.shields.io/badge/PRs-welcome-brightgreen)](CONTRIBUTING.md)

![Avalon table](docs/screenshots/avalon_table.jpg)

[Download](#-quick-start-play-it) · [Games](#-games) · [Build from source](#-build-from-source) · [Online play](#-online-play) · [Project layout](#-project-layout) · [Contributing](CONTRIBUTING.md) · [License](#-license)

</div>

---

## ✨ Highlights

- **Real 3D table, not a menu game.** You sit in a first-person seat, pick up your role card, peek at it, flip vote cards and watch the other players react.
- **Bots that actually play.** Every game has a computer player that follows the rules and plays to win, so you can play alone.
- **Online rooms with no server.** Create a room, share the code, and friends join. No account, no port forwarding (see [online play](#-online-play)).
- **A rules core you can test.** The Avalon rules live in a pure C# library with no Unity dependency and 39 unit tests.
- **Painted cards, real models.** Characters, chess set, chairs and sounds are real, licensed assets, all listed in [CREDITS.md](CREDITS.md).

## 🎲 Games

<table>
<tr>
<td width="50%"><img src="docs/screenshots/avalon_vote.jpg"><br><b>Avalon</b>: 5 to 10 players, good against evil. Pick a team, vote, then play success or fail in secret. Merlin, Percival, Morgana, Mordred, Oberon, the Assassin and the Lady of the Lake are all in.</td>
<td width="50%"><img src="docs/screenshots/harbor_isle.jpg"><br><b>Harbor Isle</b>: settle a hex island, collect the harvest, trade with the other players and build roads, villages and towns. The first to 10 points wins.</td>
</tr>
<tr>
<td><img src="docs/screenshots/word_trail.jpg"><br><b>Word Trail</b>: explain the word to your team without saying it, race the sand timer and move your piece along the trail.</td>
<td><img src="docs/screenshots/landlords.jpg"><br><b>Landlords</b>: walk the 40 squares, buy harbour streets, build cottages and collect the rent.</td>
</tr>
<tr>
<td><img src="docs/screenshots/chess.jpg"><br><b>Chess</b>: a Staunton set, a working 3D chess clock with 10 minutes each, and a bot that thinks.</td>
<td><img src="docs/screenshots/poker.jpg"><br><b>Texas Hold'em</b>: no-limit poker on a padded casino table with chips, blinds, all-ins and side pots.</td>
</tr>
<tr>
<td><img src="docs/screenshots/blackjack.jpg"><br><b>Blackjack</b>: beat the dealer from a six-deck shoe. Hit, stand, double down and split.</td>
<td><img src="docs/screenshots/hearts.jpg"><br><b>Hearts</b>: pass three, dodge the hearts and never eat the queen of spades.</td>
</tr>
<tr>
<td><img src="docs/screenshots/race_home.jpg"><br><b>Race Home</b>: four pawns each, one die, and a lot of knocking each other back home.</td>
<td><img src="docs/screenshots/menu.jpg"><br><b>Plus checkers and dominoes</b>, all picked from one menu.</td>
</tr>
</table>

## 🚀 Quick start (play it)

1. Open the [**Releases**](../../releases) page and download `Avalon-Windows.zip`.
2. Unzip it anywhere. Keep `Avalon.exe` next to the `Avalon_Data` folder.
3. Run `Avalon.exe`, type your name, pick a game and press **Play with computer players**.

> Windows may show "Windows protected your PC" because the exe is not signed. Click **More info**, then **Run anyway**.

**System requirements:** Windows 10 or 11 (64-bit), a DirectX 11 graphics card, about 4 GB of free disk space.

### Controls

| Action | Input |
| --- | --- |
| Look around | Hold the right mouse button and drag, or use the arrow keys / A and D |
| Change the view | `C` |
| Pick, play, vote | Left click |
| Settings (resolution, quality, frame rate) | `Esc` |

## 🛠 Build from source

### Requirements

| Tool | Version |
| --- | --- |
| [Unity Hub](https://unity.com/download) + Unity Editor | **6000.5.0f1** with Windows Build Support |
| [.NET SDK](https://dotnet.microsoft.com/download) | 8.0 or newer (only for the rules core tests) |
| Git | any recent version |

### Clone and open

```powershell
git clone https://github.com/tommmw3/avalon-3d.git
cd avalon-3d
```

1. In Unity Hub, click **Add → Add project from disk** and pick the `unity/AvalonUnity` folder.
2. Open it with Unity **6000.5.0f1**. The first import takes a few minutes while Unity builds its `Library` cache.
3. Open `Assets/Avalon/Scenes/Main.unity` and press **Play**.

### Build the Windows exe from the command line

This builds a headless batch-mode player into `build/Avalon.exe` at the repo root. Close the project in the editor first, because Unity locks it.

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.0f1\Editor\Unity.exe" -batchmode -force-d3d11 -quit -projectPath "$PWD\unity\AvalonUnity" -executeMethod Avalon.Editor.BuildTool.Windows -logFile build.log
```

To build into another folder (for example, while the old build is still running), set `AVALON_BUILD_DIR` first:

```powershell
$env:AVALON_BUILD_DIR = "build2"
```

### Run the rules core tests

```powershell
dotnet test core.tests
```

## 🌐 Online play

Online rooms use a small MQTT client written for this game. Every player connects out to a free public broker (`broker.hivemq.com`, with `broker.emqx.io` as a fallback). Nobody needs to open ports or run a server, and empty seats are filled by bots.

You can also start or join a room from the command line, which is handy for testing with two copies on one PC:

```powershell
.\Avalon.exe -host -room KNIGHTS -players 6 -name Host
```

```powershell
.\Avalon.exe -join KNIGHTS -name Guest
```

| Flag | Meaning |
| --- | --- |
| `-host` | Create a room |
| `-room CODE` | Room code to create (random if left out) |
| `-join CODE` | Join an existing room |
| `-name NAME` | Your player name (up to 16 characters) |
| `-players N` | Table size for Avalon, 5 to 10 |
| `-autobot` | Let a bot play your seat (for tests) |

## 📁 Project layout

```
avalon-3d/
├─ core/                    Avalon rules engine: pure C#, no Unity (netstandard2.1)
├─ core.tests/              39 xUnit tests: setup, knowledge, game flow, Lady of the Lake
├─ core.demo/               Console runner that plays bot-only games
├─ docs/screenshots/        Pictures used in this README
└─ unity/AvalonUnity/
   ├─ Assets/Avalon/
   │  ├─ Scripts/Core/      Rules shared with the Unity side (Avalon.Core asmdef)
   │  ├─ Scripts/Game/      Table, seats, cards and one *Table.cs per board or card game
   │  ├─ Scripts/UI/        HUD, menus and the per-game skins
   │  ├─ Scripts/Net/       Online rooms over MQTT
   │  ├─ Editor/            BuildTool and the batch-mode PlayTest bot runner
   │  └─ Resources/         Cards, felts, fonts, models, sounds and lobby pictures
   └─ Assets/StreamingAssets/Lang/   UI translations
```

### How it is tested

`Avalon.Editor.PlayTest.Run` plays a full game in batch mode with bots in every seat and saves screenshots at fixed moments. Every game was checked this way before it was added. For example, to watch a bot game of poker:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.0f1\Editor\Unity.exe" -batchmode -force-d3d11 -projectPath "$PWD\unity\AvalonUnity" -executeMethod Avalon.Editor.PlayTest.Run -shotDir "$PWD\shots" -logFile "$PWD\shots\log.txt" -mini poker
```

Game ids for `-mini`: `landlords`, `racehome`, `checkers`, `dominoes`, `chess`, `poker`, `blackjack`, `hearts`. Use `-isle` for Harbor Isle, `-words` for Word Trail, or no flag for Avalon.

## 🙏 Credits

All models, textures, fonts and sounds come from free, licensed sources (CC0, CC BY, SIL OFL), including Poly Haven, Quaternius, Kenney, Sketchfab artists and Wikimedia Commons. The full list, with authors and links, is in [CREDITS.md](CREDITS.md).

This is a fan-made, non-commercial project and is not affiliated with any board game publisher.

## 🤝 Contributing

Contributions are welcome: translations, smarter bots, new table games, bug fixes. Read [CONTRIBUTING.md](CONTRIBUTING.md), then pick an issue labelled [good first issue](https://github.com/tommmw3/avalon-3d/labels/good%20first%20issue).

## 📄 License

The code is released under the [MIT License](LICENSE). Third-party assets (models, fonts, sounds) keep their own licences (CC0, CC BY, SIL OFL, BSD-3), listed in [CREDITS.md](CREDITS.md).
