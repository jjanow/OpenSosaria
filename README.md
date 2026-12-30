# OpenSosaria

An open-source, cross-platform engine for **Akalabeth: World of Doom** and **Ultima I–V**, written in C# on .NET 10
and MonoGame. It is the sister project of [OpenPhantasie](https://github.com/jjanow/OpenPhantasie) and
[OpenGoldBox](https://github.com/jjanow/OpenGoldBox) and is built the same way.

**Questions, ideas, or just retro RPG talk?** Join the Discord server
[Disassemble Your Party](https://discord.gg/EWZm3q2znf).

## Goals

- **Six games, one engine.** Akalabeth, Ultima I: The First Age of Darkness, Ultima II: The Revenge of the
  Enchantress, Ultima III: Exodus, Ultima IV: Quest of the Avatar and Ultima V: Warriors of Destiny, played from one
  launcher with one set of controls.
- **Bring your own files.** OpenSosaria ships no original game data. A built-in importer reads your own copy of each
  game (for example the DOS versions sold today, or disk images of the original releases) and builds the game data on
  your machine.
- **Compatible first.** Each game behaves as a chosen original version does, so your saves, maps and the manual's
  instructions all work. The engine is our own code: each rule is written up as a behavioural spec, implemented in
  C#, and checked against your copy of the original running in an emulator. Anything not yet confirmed or only estimated
  is marked `[?]` or `[~]` in the specs and the code. Where the program and the manual disagree, the difference
  is written up.
- **Quality of life as options.** Conveniences that later games and ports added (mouse support, larger maps, faster
  animation, better menus, auto-mapping and the like) are settings you switch on. Off means the original.
- **Keyboard, mouse and gamepad**: each one plays every game on its own.
- **Pick your art.** Each game can use the art and sound of any port it shipped on that you own (Apple II, DOS, C64,
  Amiga, Atari ST and others), with a sensible default per game.
- **Your character across the series**, as far as the originals allowed it: Ultima V takes yours from Ultima IV.
- **Cross-platform**: Linux, Windows and macOS.

## Screenshots

Everything below is drawn from a player's own copies of the games (Origin's 1987 and 1988 DOS editions). None of the games' pictures or text
ship with OpenSosaria.

| | |
|---|---|
| ![Ultima V outdoors: the hero south of the stone hut, with the party and the last commands on the right](docs/images/ultima5-outdoors.png) | ![Ultima V: the hut where the game begins](docs/images/ultima5-hut.png) |
| **Ultima V**: outside the hut | **Ultima V**: where the game begins |
| ![Ultima IV: the hero beside a castle on the map of Britannia](docs/images/ultima4-britannia.png) | ![Ultima IV: the cards Compassion and Honor above one of the questions](docs/images/ultima4-virtues.png) |
| **Ultima IV**: the first steps in Britannia | **Ultima IV**: the questions that make your character |
| ![The title and menu of Ultima V](docs/images/ultima5-title.png) | ![The title of Ultima III: Exodus above its moving map](docs/images/ultima3-title.png) |
| **Ultima V**: the title | **Ultima III**: the title, in the CGA's colours |

## Status

**[OpenSosaria v5.2.0](https://github.com/jjanow/OpenSosaria/releases/tag/v5.2.0) plays Akalabeth and Ultima I, II, III, IV and V.**

### Start here: the launcher

Download the file for your computer from the [latest release](https://github.com/jjanow/OpenSosaria/releases/latest) and unpack it.
Nothing else has to be installed.

| Computer | File | Start |
|---|---|---|
| Windows | `OpenSosaria-<version>-win-x64.zip` | `OpenSosaria.exe` in the folder `OpenSosaria` |
| Linux | `OpenSosaria-<version>-linux-x64.tar.gz` | `OpenSosaria` in the folder `OpenSosaria` |
| Mac with Apple silicon | `OpenSosaria-<version>-osx-arm64.tar.gz` | `OpenSosaria.app` |
| Mac with an Intel processor | `OpenSosaria-<version>-osx-x64.tar.gz` | `OpenSosaria.app` |

On Linux, `OpenSosaria.png` in the folder is the icon, for a menu entry of your own.

The files are not signed by a registered publisher. If Windows says that it protected your PC, choose **More info**, then **Run anyway**.
If macOS refuses to open the app, allow it under **System Settings > Privacy & Security** with **Open Anyway**.

You can also [build it from the source](#build-and-test) and start the Client without arguments:

```sh
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll
```

1. Choose **Import games from a folder**, go to the folder that holds your copies and choose **Look for games in this folder**. The folders in
   it are searched too. Your files are only read.
2. Choose **Import everything found**, or one game. The launcher says what is missing or cannot be used, and why.
3. Choose a game, then **Play**. After the game the launcher comes back.

These copies are recognized:

| Game | Needed | Optional graphics and sound |
|---|---|---|
| Akalabeth | D13 disk image of the 1980 California Pacific Apple II edition | |
| Ultima I | folder with the files of the 1987 DOS edition | Apple IIGS Vitesse edition: both forks of `UltimaI`, extracted with CiderPress II's NAPS preservation |
| Ultima II | the files of the three disks of the 1983 Sierra DOS edition, each disk in a folder of its own | folder with the files of the PC-9801 Program disk (Pony Canyon, 1989) |
| Ultima III | folder with the files of Origin's 1987 DOS edition | IPF or ADF image of the 1986 Amiga disk |
| Ultima IV | the files of Origin's 1987 DOS edition, in one folder or with each disk in a folder of its own | IPF or ADF image of the 1988 Amiga disk |
| Ultima V | the files of both 720 KB disks (Program and Player) of version 1.16 of Origin's 1988 DOS edition, in one folder or with each disk in a folder of its own | image of the FM Towns disc: the `.cue` or `.ccd` with its image (an `.iso` has no title music) |

An edition can be added later: import again from the folder that holds it. The launcher remembers the other files, and your saved games stay.

A game's page has its saved games (nine separate folders), the graphics and sound to use, and its options. **Settings** has the window size, full
screen (F11 at any time), the volume, and the keys and gamepad buttons. To quit from any screen of a game, press F10, hold the gamepad's Back button, or in full
screen click the mark in the upper right corner. Letters stay with the games' commands. Keyboard, mouse and gamepad
each work on every page.

Conveniences that the originals do not have, all off until you switch them on:

- **Autosave**: every three minutes of play, where the game itself could save, a copy beside your saved games. The game's page offers to go on from it.
- **Pace**: twice or four times as fast while you wait for a game. At its prompts time runs as always.
- **Automap** (F2 or the gamepad's left trigger): what you have already seen, outdoors, in places and in dungeons. [Details](docs/automap.md)
- **Colours**: greyscale, sepia, warm, cool or a green monitor.
- **Keep the game when leaving**, for Akalabeth, which saves nothing itself.

Imported games, saved games and settings are kept in your user folder for program data (`~/.local/share/OpenSosaria` on Linux,
`%LOCALAPPDATA%\OpenSosaria` on Windows, `~/Library/Application Support/OpenSosaria` on macOS). `--library <folder>` uses another one.

To go on with a player folder that you used from the command line, copy its files into `saves/<game>/1` there, for example `saves/ultima4/1`.

Everything can also be done from the command line, as described below. `--settings <file>` gives a game started that way the launcher's settings.

### The games

Akalabeth was first released in [v1.0.0](https://github.com/jjanow/OpenSosaria/releases/tag/v1.0.0).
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

**Ultima I plays from startup through the ending**, with the rules of the 1987 retail DOS remake. The importer
reads its 25 files. The DOS presentation is the default; the Apple IIGS Vitesse presentation is optional.
Deliberate departures from the DOS edition are listed in the [differences log](docs/original-game-differences.md).

**Ultima II plays from startup through the Minax ending in the 1983 Sierra IBM DOS retail edition.** Extract each of your
three disks into a separate directory. The importer verifies the Program Master executable as an
edition identifier and reads the maps, actors, dialogue, player record and CGA artwork from those
directories. Headless sessions cover character creation, Earth travel on foot, horseback, by frigate and plane, time doors,
rocket launch, hyperspace, travel to the nine other planets and return to Earth, settlement dialogue and commerce,
surface combat and equipment, Get, Steal, and Offer exchanges including Enilno and the Planet X ring quest.
Tower and dungeon sessions support relative movement, climbing, descending, monster combat, treasures,
torches and spells. The Client includes the CGA title and demo, original command and status text,
PC speaker cues, timed disk transfers, and the castle-collapse and scrolling Earth victory sequence.
With your own copy of the 1989 Pony Canyon PC-9801 edition, Ultima II also plays with that version's 640 by 400 color
graphics, FM and PSG music, sound effects and illustrated ending, using the Sierra DOS rules and English text. Extract
its Program disk into a separate directory and append `--pc98-program-directory <directory>` to both import and
verify. The Client then uses the PC-9801 presentation by default; launch with `--dos-presentation` for Sierra DOS.
Control-P turns its music and effects off and on during play.
Re-import older modules into a new directory for all presentation resources. Existing
player directories can continue with the fresh module.

The PC-9801 programs print Japanese text and punctuation from the computer's own font ROM, which is not part of the game
files. Add `--pc98-font <file>` with a 288,768-byte dump from your own machine (`font_rs.rom` in a PC-9801RS ROM set) for
the original glyphs. Without it the Client uses its own punctuation and a Japanese font installed on your system.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima2 "Program Master" "Player Master" Galactic ultima2-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify-ultima2 "Program Master" "Player Master" Galactic ultima2-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --preview-ultima2 ultima2-module ultima2-player
```

Options on the Ultima II main menu (F1, Start on a gamepad, or the button) holds optional rules. **Manual Strength
bonuses** gives new Fighters the Sierra manual's +10 Strength instead of the DOS program's +15. It is off by default.

Use a separate player directory for each character. The arrow keys move or turn, the letter commands work
as described in the manual, and Space passes. Click the on-screen commands or use the gamepad D-pad
to move, Start to select a command and A to confirm. Press Q on foot on Earth to save to the player
directory and continue. The original automatic Earth Player Disk writes also occur when entering or
leaving a location, crossing a time door, or launching a rocket from the Earth surface. The Client
holds input through the measured IBM PC disk transfers, interior redraws and speaker cues. Supply
`--adapter-font <file>` with your own 2,048-byte DOS adapter font for the original text glyphs.

**Ultima III plays from the title through the ending**, with the rules, graphics and sound of Origin's 1987 DOS edition, and optionally the
graphics, music and sound of the 1986 Amiga edition. Copy
the files of your disk into one directory. The importer checks the programs, which identify the edition, and reads the maps, towne talk,
battlefields, pictures, text and speaker cues.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima3 ultima3-dos ultima3-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify-ultima3 ultima3-dos ultima3-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --preview-ultima3 ultima3-module ultima3-player
```

Use an empty player directory, or put copies of your DOS `ROSTER.ULT`, `PARTY.ULT` and `SOSARIA.ULT` there. The game
writes the same three files, and the original reads them back. Choose **Organize a Party** to create characters and form a
party of up to four, then **Journey Onward**. The arrow keys move, the letter commands work as described in the manual and
Space passes. Press Q in Sosaria to save and stop; Journey Onward goes on from there. As in
the original, entering a place and each death also save. Deliberate departures from the DOS edition are listed in the
[differences log](docs/original-game-differences.md).

With your own copy of the 1986 Amiga edition, Ultima III also plays with that version's 16-color graphics, title, character
page, music and sound effects, using the DOS rules and text. Append `--amiga-disk <file>` with an IPF or ADF image of its disk
to both import and verify. The Client then uses the Amiga presentation by default; launch with `--dos-presentation` for the DOS
one. The options (F1, or Start on a gamepad) turn the music and all sound off and on.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima3 ultima3-dos ultima3-module --amiga-disk ultima3-amiga.ipf
```

A module imported without the disk stays valid. To add the Amiga presentation, import into a new directory and keep using your
player directory.

With the mouse, click the buttons below the screen, or a point of the view to move towards it. In a fight,
directions count from the character whose turn it is. On a gamepad, the D-pad
moves, LB and RB choose a key, A presses it, Y passes, Back is Esc and Start opens the options.

**Ultima IV plays from the title through the ending**, with the rules, graphics and speaker sound of Origin's 1987 DOS edition. Copy the files of your disk into one directory; an
installed copy works too.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima4 ultima4-dos ultima4-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify-ultima4 ultima4-dos ultima4-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --preview-ultima4 ultima4-module ultima4-player
```

Use an empty player directory. The game keeps its saves there and never changes your own files. Start a new game to answer the
gypsy's questions, or choose **Journey Onward** to go on. Q saves, in Britannia and in dungeons. Where the DOS program breaks a
promise of its manual, OpenSosaria follows the manual, and it fixes eight of the program's faults; see the
[differences log](docs/original-game-differences.md) and the [bug-fix log](docs/bug-fixes.md).

The game shows the EGA's graphics. Add `--cga-presentation` or `--tandy-presentation` for those of the other two adapters.

With your own copy of Origin's 1988 Amiga edition, Ultima IV also plays with that version's graphics, music and sound effects, using
the DOS rules and text. Append `--amiga-disk <file>` with an IPF or ADF image of its disk to both import and verify. The Client then uses
the Amiga presentation by default; launch with `--dos-presentation` for the EGA's. The options (F1, or Start on a gamepad) turn the music
and all sound off and on.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima4 ultima4-dos ultima4-module --amiga-disk ultima4-amiga.ipf
```

**Ultima V plays from the title through the ending**, with the rules, graphics and speaker sound of version 1.16 of Origin's 1988 DOS edition.
Copy the files of your Program and Player disks into one directory. Other versions, such as 1.14 on 360 KB disks, are refused.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima5 ultima5-dos ultima5-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify-ultima5 ultima5-dos ultima5-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --preview-ultima5 ultima5-module ultima5-player
```

With your own copy of Fujitsu's FM Towns edition, Ultima V also plays with that version's graphics, music and sound effects, using the DOS rules
and its English text. Append `--fmtowns-disc <image>` to both import and verify. The Client then uses the FM Towns presentation by default; launch with
`--dos-presentation` for the EGA's. The options turn the music and all sound off and on. To add the disc later from the command line, import into a new directory
and keep your player directory.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import-ultima5 ultima5-dos ultima5-module --fmtowns-disc ultima5-fmtowns.cue
```

Use an empty player directory. The game keeps its saves there and never changes your own files. To bring your character from Ultima IV, add
`--ultima4 ultima4-player`, with the player directory of that game, right after `ultima5-player`, then choose **Transfer** in the title's menu; the launcher looks in that game's saves by itself.
Add `--cga-presentation` or `--tandy-presentation` for the graphics of those adapters instead of the EGA's. Where the DOS program
breaks a promise of its manuals OpenSosaria mostly follows the manuals, and it fixes the program's known faults; see the
[differences log](docs/original-game-differences.md) and the [bug-fix log](docs/bug-fixes.md).

### Run Ultima I

After building in Release mode, pass the directory that contains `ULTIMA.EXE` and `MAP.BIN`.
You can use your v1.1.2 module and existing roster with v1.1.3. If you imported Ultima I before v1.1.2,
import again into a new directory for the corrected IBM PC/XT speaker timing and all the flight text.

```sh
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll import ultima1-dos ultima1-module
dotnet src/OpenSosaria.Importer.Cli/bin/Release/net10.0/OpenSosaria.Importer.Cli.dll verify ultima1-dos ultima1-module
dotnet src/OpenSosaria.Client/bin/Release/net10.0/OpenSosaria.Client.dll --preview-ultima1 ultima1-module ultima1-roster
```

Use an empty roster directory or put copies of your DOS `PLAYER1.U1` through `PLAYER4.U1`
files there. Use the listed keys or click the options to create or continue a character.
On a gamepad, use the D-pad and A to select options, including the on-screen name keyboard.
Move with arrow keys, the D-pad, or the on-screen directions. Press E or gamepad A to enter
a location. Press Space or gamepad B to pass. Press Start on a gamepad to select from the
command panel. Q or **Save and quit** outdoors writes the selected slot and returns to the roster.
In a dungeon, Up steps forward, Left and Right turn, and Down turns around. K or gamepad A climbs
the ladder underfoot. In space, use V or gamepad A to change views and I to turn on the sector scan.

Fresh imports include the DOS speaker sounds for steps, blocked moves, refusals, combat, magic, traps,
rewards, death, resurrection and flight, and the outdoor water and flag animation. They also include the DOS
title's Origin logo, castle pennants and captions, the death skull, and the original line-drawn dungeon view with
its creatures, ladders, doors and chests. The flight view uses the imported DOS ship and landmark artwork.
Modules from an older importer still load, but show the earlier title and dungeon views until you import again.
Text in the DOS presentation uses OpenSosaria's own typeface by default, because the original prints through the
display adapter's ROM font, which is not part of the game files. To use the original glyphs, add
`--adapter-font <file>` to the Client command with a 2,048-byte dump of an 8 by 8 adapter font from your own PC.

If you also own the Vitesse Apple IIGS edition, you can use its startup plates, maps, town art, flight sprites,
dungeon view and creature pictures, death and ending pictures, sampled sounds and all nine songs with the DOS
rules and roster. Extract `UltimaI` with CiderPress II's NAPS preservation mode.
Pass the resulting resource fork (the filename ending in `#b3db02r`) with `--iigs-resource-fork <file>`, followed
by the program file (the data fork, ending in `#b3db02`) with `--iigs-program <file>`, to both the import and
verify commands. Use a new module directory. A module made with only the resource fork keeps the DOS dungeon
view until you import again with both files. Add `--dos-presentation` to the Client
command to use the DOS title and speaker cues with that module.

### Run Akalabeth

The launcher imports and starts it. For the command line, [build the source with the .NET 10 SDK](#build-and-test). Import your D13 into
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
| `src/OpenSosaria.Core` | Rules, game state and sessions, one folder per game plus the shared map session. No graphics; unit-tested. |
| `src/OpenSosaria.Data` | Loads imported modules and turns their tables and text into Core's rule data. |
| `src/OpenSosaria.Importer` | Converts your original games (and their saves) into game data. |
| `src/OpenSosaria.Importer.Cli` | Command-line entry point for the importer. |
| `src/OpenSosaria.Client` | The MonoGame front end and the launcher. |
| `src/OpenSosaria.Tools` | Placeholder for developer tools; empty so far. |
| `tests/` | Tests for each project. |

## License

MIT (see [LICENSE](LICENSE); [other software in the downloads](THIRD-PARTY-NOTICES.md)). This covers OpenSosaria's own code and documentation only. The original games, their
content and their trademarks belong to their respective owners; OpenSosaria is not affiliated with or endorsed by them.
