# Contributing to Avalon 3D

Thanks for helping. Small, focused pull requests are the easiest to review and merge.

## Good places to start

- **Translations.** UI strings live in `unity/AvalonUnity/Assets/StreamingAssets/Lang/<code>.json` (English is the built-in default). Fix a language, or add one by copying an existing file.
- **Bots.** Each game has a computer player next to its rules (for example `Scripts/Core/Isle.cs` → `IsleBot`, or the bot code inside `Scripts/Game/HeartsTable.cs` and `PokerTable.cs`). Make one smarter, then show it wins more often.
- **Bugs.** Anything in the issue list with the `bug` label.
- **New table games.** Follow `Scripts/Game/MiniTable.cs`: one class per game, plus a bot and a play test.

## Setup

1. Install Unity **6000.5.0f1** and the **.NET 8 SDK**.
2. Clone the repo and open `unity/AvalonUnity` in Unity Hub. The main scene is `Assets/Avalon/Scenes/Main.unity`.
3. Run the rules tests: `dotnet test core.tests`

## Before you open a pull request

- `dotnet test core.tests` passes.
- The project compiles in Unity with no new errors.
- For gameplay changes, run the batch play test for that game (see "How it is tested" in the README) and attach one screenshot.
- On-screen text is in sentence case and goes through the language files.

## Assets and names

- Only add assets you are allowed to redistribute (CC0, CC BY, OFL, MIT or similar), and add a line to `CREDITS.md`.
- Never use names, logos, card art or layouts from commercial board games. Use your own names and art.

## Code style

- C#, 4-space indent, one game per file. Use `#nullable enable` in new files.
- Keep game rules in `Scripts/Core` free of `UnityEngine`, so they can be unit-tested.

By contributing you agree that your code is released under the MIT License of this repo.
