# OpenSosaria

An open-source, cross-platform engine for **Akalabeth: World of Doom** and **Ultima I–V**, written in C# on .NET 10
and MonoGame. It is the sister project of [OpenPhantasie](https://github.com/jjanow/OpenPhantasie) and
[OpenGoldBox](https://github.com/jjanow/OpenGoldBox) and is built the same way.

## Goals

- **Six games, one engine.** Akalabeth, Ultima I: The First Age of Darkness, Ultima II: The Revenge of the
  Enchantress, Ultima III: Exodus, Ultima IV: Quest of the Avatar and Ultima V: Warriors of Destiny, played from one
  launcher with one set of controls.
- **Bring your own files.** OpenSosaria ships no original game data. A built-in importer reads your own copy of each
  game (for example the DOS versions sold today, or disk images of the original releases) and builds the game data on
  your machine.
- **Faithful first.** Each game plays 1:1 with a chosen original version. The original program is studied routine by
  routine and its behaviour ported whole, checked side by side against the original running in an emulator. Anything
  not yet confirmed is marked `[?]` in the specs and the code; nothing is guessed. Where the program and the manual
  disagree, the difference is written up.
- **Quality of life as options.** Conveniences that later games and ports added (mouse support, larger maps, faster
  animation, better menus, auto-mapping and the like) are settings you switch on. Off means the original.
- **Keyboard, mouse and gamepad**: each one plays every game on its own.
- **Pick your art.** Each game can use the art and sound of any port it shipped on that you own (Apple II, DOS, C64,
  Amiga, Atari ST and others), with a sensible default per game.
- **Your character across the series**, following the transfers the originals allowed, and options to carry later
  games' features into earlier ones.
- **Cross-platform**: Linux, Windows and macOS.

## Status

**Akalabeth is the playable game in [OpenSosaria v1.0.0](https://github.com/jjanow/OpenSosaria/releases/tag/v1.0.0).**
The importer supports the 1980 California Pacific Apple II retail Akalabeth D13.
The Client plays the imported title plates and both wipes, then continues through roll review,
class selection, the opening shop, overworld movement, town shopping, first-person dungeon exploration
and combat, and the castle audience through knighthood. A fresh import supplies the Apple II
overworld symbols, dungeon graphics and command text. The overworld and dungeon views keep
recent commands beside the food, hit points and gold display. The Client plays the Apple II
speaker cues for blocked movement, traps, treasure, hits and amulets from the imported text.
Headless sessions can load startup text and start character creation and the opening shop from an imported
module. Headless tests also cover surface turns, dungeon generation and combat, and the castle audience
through knighthood.

**Ultima I DOS startup and format verification.** The importer reads the 25 files from the extracted 1987
retail DOS edition of the remake. It decodes the overworld, settlement layouts and DOS graphics,
and verifies that it can reconstruct every input file. Headless startup supports character creation
and the four-slot DOS roster. The selected character can start a headless overworld session at the saved
position. The session supports walking or movement from a mounted save, explicit and idle passes,
a tile-frame viewport, and saving to the selected slot. Ready selects a weapon, armour or spell.
Outdoor Cast uses the readied spell, including Prayer, Magic Missile and Kill. Ztats exposes live
statistics and possessions across inventory pages. Outdoor resurrection restores life and food
and applies the DOS equipment and transport losses. Headless town and castle play supports movement,
local actors, player attacks, and returning to the overworld. Town counters buy and sell armour
and weapons, sell food and vehicles, and serve ale and advice. Magic shops display their stock
and prices, including the experience cost for Kill. Castle audiences offer healing and quests.
The fourth-quadrant gem reward grants nine cache pickups for that visit. Use Get on a cache tile
or from one tile away horizontally or vertically. Headless dungeon play supports entry, relative
turning and stepping, climbing ladders and returning to the overworld. Ultima I gameplay is in development.

After building in Release mode, pass the directory that contains `ULTIMA.EXE` and `MAP.BIN`.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import ultima1-dos ultima1-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify ultima1-dos ultima1-module
```

### Run Akalabeth

Download the v1.0.0 source archive and [build with the .NET 10 SDK](#build-and-test). Import your D13 into
a new or empty directory. The verifier rebuilds the disk and its file payloads from the module and compares
each block with your image.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import disk.d13 akalabeth-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify disk.d13 akalabeth-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --check-module akalabeth-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --preview-title akalabeth-module
```

Add `--character-rom <file>` to the launch command to use a 2,048-byte Apple II Plus character ROM
from your own files. Reimport the D13 for the retail castle, combat and memorial text.
The retail Mage shop restrictions apply to both shops. Castle quest credit requires defeating the assigned creature.

Before starting, click **Options**, press **F1**, or press **Start** on a gamepad. Each setting starts off.
Choices apply for the current launch and carry over when you create a new character after death.

- **Playbook difficulty scaling** multiplies each monster's difficulty-1 starting HP by the selected difficulty.
- **Dungeon-exit HP for kills only** adds HP to the exit award when a hit kills a monster.
- **Repeatable lucky number zero** gives the same first roll and overworld whenever you enter zero, even
  if you reroll before leaving the shop.

Press Space, click the welcome screen, or press A on a gamepad to start. The title takes about 47 seconds
to reach the lucky-number prompt. Type the numbers and press Enter, click the on-screen keys, or select
those keys with the D-pad and A.
Press **Y** to keep the roll or **N** to reroll, then **F** for Fighter or **M** for Mage.
Use the arrow keys with Enter, the D-pad with A, or the mouse to select options on both screens and in the shop.
In either shop, use the key beside an item to buy it. The shop page shows the live inventory
and the price, lot size and damage reference. Review previous purchases with **Page Up** and **Page Down**, the gamepad shoulder
buttons or the on-screen history buttons. Press **Q** or select **Leave shop** to return to the overworld
after a brief farewell.
The first shop opens onto the starting town. Move with the arrow keys, D-pad, or by clicking a
neighboring tile. Press **X**, press **A** on the gamepad, or click the center tile to enter a location.
The highlighted tile marks your position. Food, hit points and gold appear in the lower panel after
your first turn.
Open statistics on the surface or underground with **S**, gamepad **X**, or the statistics button.
You can type a reply or return immediately with **Enter**, gamepad **A**, or **Return** on screen.
In dungeons, use the arrows, D-pad or on-screen buttons to step forward and turn.
Use **X**, gamepad **A** or the ladder button to climb
between floors or return to the overworld. Press **A** or **Escape** on the keyboard, press the gamepad's
**right bumper**, or click **Attack** to choose a weapon. Use the displayed shortcut, the D-pad with
gamepad **A**, or click an option to select a weapon, axe mode or amulet effect. Use **Enter**, gamepad
**A**, or the on-screen continue button to acknowledge a paused attack or creature turn.
When a character dies, the restart panel appears below the last scene. Press **Escape** or
**Enter**, click **Create a new character**, or press gamepad **A** to restart.

At the castle, type your name and press **Enter**, or use the on-screen keys with the mouse or gamepad.
Press **Y** to accept the quest or any other keyboard key to decline. You can also select **Accept**
or **Decline** with the mouse or the D-pad and **A**. Press any key, click **Continue**, or press
gamepad **A** to acknowledge the audience and return to the overworld.

The [game-data format](docs/data-format.md) describes the module resources and reconstruction recipes.
See the [bug-fix log](docs/bug-fixes.md) and [differences from the original games](docs/original-game-differences.md)
for changes implemented in OpenSosaria.

## Build and test

Install the .NET 10 SDK and run these commands from the repository root. The tests need no game files.

```sh
dotnet build OpenSosaria.sln --configuration Release
dotnet test OpenSosaria.sln --configuration Release --no-build
```

## Layout

| Path | What it is |
|---|---|
| `src/OpenSosaria.Core` | Rules, game state, world, conversation, combat, saves. No graphics; unit-tested. |
| `src/OpenSosaria.Data` | The open game-data format, schemas and loaders. |
| `src/OpenSosaria.Importer` | Converts your original games (and their saves) into game data. |
| `src/OpenSosaria.Importer.Cli` | Command-line entry point for the importer. |
| `src/OpenSosaria.Client` | The MonoGame front end. |
| `src/OpenSosaria.Tools` | Developer tools: viewers, script runners, comparisons against the originals. |
| `tests/` | Tests for each project. |

## License

MIT (see [LICENSE](LICENSE)). This covers OpenSosaria's own code and documentation only. The original games, their
content and their trademarks belong to their respective owners; OpenSosaria is not affiliated with or endorsed by them.
