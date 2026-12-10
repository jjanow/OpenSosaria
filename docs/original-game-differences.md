# Differences from the original games

This log records implemented departures from each game's selected original edition. Entries give the edition, original
behavior, OpenSosaria behavior, and the setting and default for any optional change. See the [bug-fix log](bug-fixes.md)
for defects corrected in OpenSosaria or in its ports of the originals.

## Implemented differences

- **2026-12-09, Ultima I DOS text glyphs in the chamber notices and ending.** The 1987 DOS retail remake
  prints the time-machine panels, the defeat and victory notices and the restart line in the display
  adapter's 8 by 8 ROM font, which is not part of the game files. With the DOS pack the Client prints the
  same characters in the same text cells and colours with a monospace face fitted to each cell, and draws
  its own diamond for the gem marks. Everything around the text matches the original. The
  `--adapter-font <file>` option (a 2,048-byte dump of the player's own 8 by 8 adapter font) prints those cells,
  the title captions and the gem marks with the original glyphs instead; off by default.
- **2026-12-09, Ultima I flight messages and labels.** The 1987 DOS retail remake keeps every line in its
  message window during flight (the board line, the countdown, the lift-off line, then each event) and uses
  abbreviated counter labels. With the DOS pack the Client prints the countdown, the lift-off line and the
  shield-drained line as the original does (read from the player's `SPACE.EXE`, importer 1.8.0) and keeps the
  board line, the countdown, the lift-off line and each event in its flight panel, but uses its own board line
  ("Board"), its own wording for the other flight events, prints no line for flight commands, and uses its own
  counter labels (Shields, Fuel, Experience, Coin). The Vitesse pack prints the same imported lines, as the Apple
  IIGS program holds the same text, and ends its countdown with the separator after "1" as that program does. The
  DOS rules' death on a launch with no shields, which the IIGS program lacks, prints the shield-drained line with
  the Vitesse pack and nothing with the DOS pack.

- **2026-12-09, Ultima I prompt timeout and light-speed sounds.** The Apple IIGS Vitesse remake gives up on a
  prompt after five seconds and plays its blocked-move sample. OpenSosaria keeps the DOS rules base's
  own prompt deadline and plays that sample when it passes. In the DOS pack, the jump to light speed clicks its
  frames one per flight frame after the jump, because the Client does not show the jump animation.
- **2026-12-09, Ultima I dungeon view with the Apple IIGS pack.** With the Vitesse pack selected,
  the Client draws dungeons with the 1994 Apple IIGS edition's corridor lines and creature, chest and
  coffin pictures, but over the 1987 DOS retail remake's floor. That floor has no trapdoor cells, so the
  view never shows one. The Client keeps its depth and facing line above the view. The original prints those
  and the name of what it sees in its own text areas. Without the pack, or with a pack imported
  before this change, the DOS presentation remains.
- **2026-12-09, Ultima I Vitesse music envelopes.** The 1994 Apple IIGS Vitesse edition plays its songs
  through Apple's MIDI Synth tool, and OpenSosaria uses the tool's own envelope steps. For notes below 36,
  where the tool's decay-gain lookup reads past its table, no extra decay step is added. With decay gain 1
  the tool also adds none there; the one other instrument that plays such notes already decays instantly.
  The Client plays the songs in mono as a stock IIGS does. These rules are always active.
- **2026-12-09, Ultima I DOS title.** The 1987 DOS retail remake shows a title screen while it
  loads the castle picture, dissolves the publisher logo in as fast as the processor allows and prints
  its captions in the display adapter's font. OpenSosaria skips the loading screen, spreads the
  dissolve over 28 timer ticks (about 1.5 seconds), draws the captions in its own monospaced font in
  the same text cells, and picks the castle pennant frames with its own random numbers.
- **2026-12-08, Ultima I idle creature flicker.** While waiting for a command, the 1987 DOS retail
  remake flickers outdoor creatures using the game's own random numbers, so later combat and
  encounter rolls depend on how long the player waits. OpenSosaria flickers them with a separate
  random source and leaves the game's rolls untouched.
- **2026-12-08, Ultima I DOS speaker cues.** The 1987 DOS retail remake stops the game while each
  speaker sound plays. OpenSosaria keeps the game responsive and plays the cues one after another.
- **2026-12-06, Ultima I chamber evasion and casting.** The 1987 DOS retail remake uses Stamina to
  resolve Mondain's melee evasion and Intelligence for the player's casting reliability. OpenSosaria
  uses Agility and Wisdom, respectively. Clerics pass the casting check and Magic Missile uses
  Intelligence for damage. These rules are always active.
- **2026-12-06, Ultima I high-speed view change.** The 1987 DOS retail remake accepts a switch from front
  to top view at any speed in a sector clear of enemies. OpenSosaria triggers a fatal collision at speeds
  seven and eight in a clear sector and returns the character to the surface for resurrection.
  This rule is always active.
- **2026-12-05, Ultima I dungeon and overlay presentation.** The 1987 DOS retail remake shows
  wireframe dungeon figures, sprite-based space views and a keyboard-driven ending. The Client uses
  a wireframe with labeled fixtures and creatures, a sector plot and cockpit, and the player's
  imported chamber and ending artwork. Each screen accepts on-screen, keyboard and gamepad input.
  The final panel stays open until you close the Client. This layout applies throughout the preview.
- **2026-12-05, Ultima I startup and surface preview.** The 1987 DOS retail remake uses a timed
  text and graphics introduction, a keyboard roster and a command prompt below the tile display.
  The Client uses the imported DOS castle plate and EGA tiles in a window with selectable roster,
  character and command options. Mouse and gamepad can also enter a name on screen. The command
  history can scroll alongside the live stats. This layout applies throughout the preview.
- **2026-12-05, Ultima I chamber damage roll.** In the 1987 DOS retail remake, a weapon or Magic Missile
  roll whose range is exactly two through two can stall the encounter. OpenSosaria continues with a base roll
  of two and applies the ordinary multiplier where relevant. This rule is always active.
- **2026-12-05, Ultima I dungeon evasion.** The 1987 DOS retail remake uses Stamina and
  equipped armour to determine whether a dungeon creature's attack misses. OpenSosaria uses
  Agility with the same threshold, armour term and damage rules. This behavior is always active.
- **2026-12-04, Ultima I castle Get position.** The 1987 DOS retail remake accepts Get on
  the castle cache tile. OpenSosaria also lets players use Get one tile away horizontally or
  vertically. Each pickup uses one permission. This behavior is always active.
- **2026-12-04, Ultima I spell purchase cost.** The 1987 DOS retail remake charges only gold.
  OpenSosaria keeps those gold prices and also requires and spends 10 experience for Kill,
  as in the 1986 Apple II remake. Other spells cost only gold. This behavior is always active.
- **2026-12-04, Ultima I Agility and evasion.** The 1987 DOS retail remake checks Stamina
  and equipped armour when monsters attack outdoors or guards attack in a town or castle.
  OpenSosaria uses the 1981 Apple II evasion checks, which use Agility and equipped armour.
  The DOS damage rolls still apply on hits. This behavior is always active.
- **2026-12-04, Ultima I resurrection over open water.** The 1987 DOS retail remake continues
  to search for a landing site even when its candidate sequence repeats. OpenSosaria ends the
  search when the sequence repeats and reports that the character is stranded. The restored stats
  and penalties remain in the current session. This behavior is always active.
- **2026-12-04, Ultima I dismount at the world edge.** In the 1987 DOS retail remake, X-it can
  count bytes beyond the map buffer as nearby land. OpenSosaria keeps the linear ground scan
  within the map buffer. This behavior is always active.
- **2026-12-04, Akalabeth optional rules.** The 1980 California Pacific Apple II program adds a
  difficulty term to initial monster HP, banks dungeon-exit HP on every successful hit and continues the
  current random sequence when the player enters lucky number zero. Three independent options are off
  by default. **Playbook difficulty scaling** multiplies the difficulty-1 starting HP by the selected
  difficulty. **Dungeon-exit HP for kills only** banks the same award on the killing blow. **Repeatable
  lucky number zero** restores the cold-start random state before the first roll and again before overworld
  generation. Open **Options** on the welcome screen to choose rules for the current session.
- **2026-12-04, Ultima I outdoor save.** In the 1987 DOS retail remake, Q saves the roster character
  and returns to play. The headless outdoor session saves the current turn and ends after a successful
  write, following the IBM reference card. This behavior is always active.
- **2026-12-03, Akalabeth castle quest credit.** The 1980 California Pacific Apple II program completes
  the quest on any successful hit against the assigned creature. OpenSosaria completes it when the
  assigned creature dies, matching Lord British's instructions. The rule is always active.
- **2026-12-03, Akalabeth castle preview.** The 1980 California Pacific Apple II castle audience
  uses a full-screen text conversation and single-key responses. The Client uses the imported
  dialogue and adds a name keypad and response controls below it. Keyboard navigation, mouse and
  gamepad operate those controls. The text area can grow to show long names and whole lines.
  Earlier imports use the Client dialogue until reimported.
- **2026-12-03, Akalabeth shop and statistics preview.** The 1980 California Pacific Apple II
  program shares a full text page between the shops and statistics. The Client uses the imported
  shop page and adds purchase and reply controls underneath. It retains past purchase responses
  for review and shows overflow from long statistics replies below the price reference.
- **2026-12-03, Akalabeth overworld and dungeon preview.** The Client places its command buttons and
  acknowledgments below the 1980 California Pacific Apple II mixed-mode display. The dungeon adds
  a header with floor, coordinates and facing. Current imports supply graphics and combat text.
  Earlier imports may use the labeled map, preview wireframe and Client text until reimported.
- **2026-12-03, Akalabeth character preview.** The 1980 California Pacific Apple II program
  adds the class prompt below the roll question and reads a single key for both prompts. The
  Client adds labeled choices below the text page. Arrow keys and Enter, clicks and gamepad
  confirm operate those choices in addition to the original shortcuts.
- **2026-12-03, Akalabeth restart preview.** The 1980 California Pacific Apple II program
  writes the memorial one line at a time below the last scene. The Client draws the complete
  memorial after the starvation warning interval or the fatal combat pause. It shows a restart
  control below the memorial. Escape, Enter, a click or gamepad confirm returns to the lucky-number
  prompt. Earlier imports use the Client memorial until reimported.
- **2026-12-02, Akalabeth outdoor attack.** The 1980 California Pacific Apple II program treats outdoor
  attack as an idle turn and consumes one food. OpenSosaria follows the playbook and makes attack
  unavailable on the surface, including the original Escape alias. The rule is always active.
- **2026-12-03, Akalabeth text and title preview.** The 1980 California Pacific Apple II program
  uses the machine's character generator and keyboard. The Client uses a system monospace font
  by default. The `--character-rom` option draws the text grid with the player's Apple II Plus
  character ROM. A numeric keypad below the grid supports mouse and gamepad input. Wipe timing
  uses the reference boot's column timing with evenly spaced writes within each column.
- **2026-12-03, Akalabeth speaker playback.** The 1980 California Pacific Apple II program waits
  for each bell before continuing its output. The Client plays the imported bell sequences in
  order while the text and scene update at their usual pace.
