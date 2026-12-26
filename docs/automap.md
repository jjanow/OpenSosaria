# The automap

An option of every game, off by default (`automap` in the settings). It shows what the player has already seen. None of the originals has it.
With the option off a game has no map object, no key for it and writes no file.

## What is recorded

- Only what the game's own view has just shown, cell by cell, each as it was seen last. Dark or hidden cells stay unseen.
- Recording reads the game and changes nothing: no turn, no random number, no time. While the map is open the game stands still.
- Left out: people and creatures, traps, and secret doors, which are recorded as the wall they look like. What passes in a moment (explosions,
  moongates, whirlpools) gives the ground under it.
- Dungeon corridors follow each game's own rules of sight. In the dark only the cell where the party stands becomes known, and the map shows where it is.
- Gems, helms and other overviews of a whole place are not recorded.
- In Ultima III ships, horses and chests lie in the map itself and are drawn where they were seen. In I, IV and V such things are not drawn.
- Ultima I rolls a dungeon's chests anew at each visit, and the map keeps them as they were seen last.
- In space, in Mondain's chamber and in endings there is no map.

The code is in `OpenSosaria.Core/Automap` and in an `Automap` file beside each game's session.

## Where it is kept

- `OpenSosaria.automap` in the folder of the saved games: a line with the version, a SHA-256 of the rest, and the packed records. The original games never look for
  that name. A file that is missing, damaged, or of another game or version is an empty map, never an error.
- It is written just after the game itself has saved, and holds one record per saved game: one for each place of Ultima I's roster, otherwise one.
- A record names its owners (characters, or the world in Akalabeth) and how far the game was. It is dropped if none of its owners is in the saved game, or if it is
  from a later moment than the saved game. Akalabeth and Ultima II have no count of turns, so only the owner is compared there.
- A new character begins with an empty map. Ultima III's new party of characters with the names of the old one, formed while the option was off, gets the old map.
- An autosave holds the map of its own moment (`Automap.Copy`). The map in the player's own folder is not touched.
- Akalabeth keeps the map with the kept game ("Keep the game when leaving"). Otherwise it lasts as long as the session.

## How it is shown

- F2 or the left trigger opens and closes it, and so does a click on the mark that appears when the pointer is near the upper edge. Escape and the pad's Back and B close it. Key and
  button can be changed like the others.
- Land and places are drawn with the tiles of the chosen graphics, dungeons as a plan of 32 pixels a cell. The chosen colours hold for the map too.
- A map larger than the window opens around the party and is moved with the arrows, the D-pad or left stick, by dragging, or up and down with the wheel. It is never made smaller.
- Switching the option in a game holds for that session, in the launcher for good.
