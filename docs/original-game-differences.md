# Differences from the original games

This log records implemented departures from each game's selected original edition. Entries give the edition, original
behavior, OpenSosaria behavior, and the setting and default for any optional change. See the [bug-fix log](bug-fixes.md)
for defects corrected in OpenSosaria or in its ports of the originals.

## Implemented differences

- **2026-12-25, all games: colours.** The launcher's settings and the options in Akalabeth and Ultima II to V can show every game in greyscale, sepia, warmer or cooler colours, or as on a green
  monitor. Only the finished picture changes. Off by default.
- **2026-12-25, all games: pace.** The launcher's settings and the same options let a game go on twice or four times as fast while you wait for it: titles, texts, delays, effects, the moves of others,
  the jump to light speed and the endings. While a game waits for your key, time runs as in the original, so turns that pass by themselves, limits on an answer, held keys and moving water stay as they are;
  so do Ultima I's and II's flights, which look for keys all the time. The rules and the random numbers are the same at every pace. Music keeps its speed, and Ultima III waits for the Amiga's two
  fanfares. Effects that a game stands still for are as much shorter, at the same pitch; the recorded effects of the Amiga, FM Towns and IIgs editions, which play beside the game, stay whole and give way
  to the next one as before. Normal by default.
- **2026-12-25, all games: slots and autosave.** The launcher shows for each of the nine folders for saved games when it was saved and by whom. With the setting Autosave the games also write a copy of
  the whole folder with the present game in it every three minutes of play, beside your own (`1.auto` beside `1`), at the next command prompt where the original's own command would save: outdoors on
  foot in Ultima II (on Earth) and in Ultima I and III, in Britannia and dungeons in Ultima IV, everywhere but in fights in Ultima V. It takes no turn and no random number and shows nothing. The launcher offers to go on
  from it, and asks before it takes the place of a saved game of yours, which then stays beside it (`1.replaced`) until the next time. Off by default.
- **2026-12-25, all games: automap.** With the option, F2, the gamepad's left trigger or a click at the upper right shows a map of what you have already seen, outdoors, in places and in dungeons, over the
  game, which stands still meanwhile. It leaves out people, creatures, traps and secret doors and changes no rule, turn or random number. It is kept beside the saved game in a file of its own, and an autosave has
  its own copy. No original has such a map. Details: [automap](automap.md). Off by default.
- **2026-12-25, Akalabeth: keeping a game.** The Apple II original saves nothing. With "Keep the game when leaving", OpenSosaria writes the whole game, its random numbers included, into a file of its
  own when you leave, as it was at the last command prompt, and the launcher can go on from there. A lost game is not kept, and what was kept before stays. The autosave works here at every command prompt. Off by default.
- **2026-12-24, Ultima V FM Towns graphics.** They go with the rules, the texts and the pace of Origin's 1988 DOS edition (1.16). The first page of the statistics and the lines of messages keep the DOS edition's
  layout, and the transfer from Ultima IV asks for the letter of a drive, not for any key ([list](differences/ultima5.md#layout-with-fm-towns-graphics)). Any key turns a page of the introduction, where Fujitsu's edition wants Return. Its message that the disc is read never comes, as nothing is read. The introduction's small letters come from the
  computer's own memory: without a dump of it (`--fmtowns-font`) the disc's letters of 8 by 8 stand in at twice their height. `--dos-presentation`, `--cga-presentation` and `--tandy-presentation` give the DOS edition's graphics and speaker.
  [Details](re/ultima5/fmtowns-screen.md)
- **2026-12-24, Ultima V FM Towns music and effects.** They go with the rules and the pace of Origin's 1988 DOS edition (1.16), but for what the speaker does and pauses, which take no time, as in Fujitsu's. Views that are watched, flashes and moongates have the times measured with that edition in an emulator; walking and waiting keep the DOS edition's pace. Where that edition has a sound and Fujitsu's has none, as for
  missiles and sweeping spells, there is silence. A song goes on while the original would stand still for a fade or its disc, and the next begins without a pause for the disc. A saved game goes on with the song of the party's
  place, since DOS's saved games do not name one. Leaving a place while somebody plays the harpsichord does not bring the place's song along. ^S turns the effects off as in the DOS edition; the music has a switch in the options.
  Without the player's FM Towns disc the PC speaker is heard. [Details](re/ultima5/fmtowns-audio.md)
- **2026-12-23, Ultima V bugs of the original.** All known mistakes of Origin's 1988 DOS edition (1.16) are corrected, always. What a player may notice: every command takes a turn; creatures and people stay when the party flees from
  them; the night's creatures come from eight in the evening; the guard wants the whole password; shots at nobody cost an arrow; Doom leads up to the Underworld; the Codex can be read for several tasks in one visit after another; southern
  shrines show their ruin. See [bug fixes](bug-fixes.md). [Full list](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V by the manual.** Origin's 1988 DOS edition (1.16) departs from its manuals in these points; OpenSosaria follows them, always. In Quas Xen takes nightshade as a sixth reagent. The morning star hits by strength.
  Giant spiders also spit venom, up to three cells far like snakes. In Vas Por Ylem reaches every enemy. A gem and In Quas Wis show a dungeon's whole level. [Details](differences/ultima5.md)
- **2026-12-23, Ultima V where spells work.** In the DOS edition (1.16) some spells work in fewer places than the manual's chart says. In OpenSosaria a spell works where either allows it: An Grav, An Ex Por and In Ex Por everywhere,
  Rel Hur, In Wis and Wis An Ylem everywhere but in fights. Always active. [Details](differences/ultima5.md#where-spells-work)
- **2026-12-23, Ultima V armour.** In the DOS edition (1.16) armour and the spell of protection have no effect in fights. In OpenSosaria they do. See [bug fixes](bug-fixes.md).
- **2026-12-23, Ultima V computer and disks.** Origin's 1988 DOS edition (1.16) runs at the speed of its machine, asks for its disks and has a Hercules driver. OpenSosaria keeps the pace of a 10 MHz AT with the chosen graphics ([measured](re/ultima5/sound.md#measured-pace)), and shows the EGA
  (default), CGA (`--cga-presentation`) or Tandy graphics (`--tandy-presentation`); Hercules is not offered. A Tandy always keeps its 16 colours, while the original shows a slow one in four. The Avatar of Ultima IV is
  looked for in Ultima IV's folder of saved games, whichever drive letter you press, and Escape ends the question for the disk, which the original repeats for ever.
- **2026-12-24, Ultima V controls.** Below the original's screen the Client shows a strip with the keys the prompt of the moment can use, for mouse and gamepad. The original only takes the keyboard. Every key can still be typed.
  With a gamepad the marker is back on the last command when the next one is asked for.
- **2026-12-23, Ultima V attack on a whirlpool.** In Origin's 1988 DOS edition (1.16) it stops the program. In OpenSosaria there is nothing to attack. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V magic.** Origin's 1988 DOS edition (1.16) hangs when the direction of a cloud spell is passed, and can hang when the charm spell turns the active player. Its Sceptre can damage the saved game away
  from dungeons. OpenSosaria ends the spell, ends the active player, and lets the Sceptre have no effect. See [bug fixes](bug-fixes.md).
- **2026-12-23, Ultima V all asleep in a dungeon.** Origin's 1988 DOS edition (1.16) hangs when a field of sleep takes the whole party in a dungeon. In OpenSosaria turns pass until somebody wakes. See [bug fixes](bug-fixes.md).
- **2026-12-23, Ultima V chests and values from nowhere.** Origin's 1988 DOS edition (1.16) stops at some chests on a dungeon's first floor, and in some places uses whatever lies in memory. OpenSosaria leaves that gold out and
  uses fixed values. It also does not write the file of the Underworld's objects again with the same content at every save. See [bug fixes](bug-fixes.md).
- **2026-12-23, Ultima V loading.** The original stops while it reads its floppy disks. OpenSosaria does not wait.
- **2026-12-23, Ultima V endless fight.** In Origin's 1988 DOS edition (1.16) a battlefield without anyone left alive hangs the program. OpenSosaria
  ends the fight as lost. See [bug fixes](bug-fixes.md).
- **2026-12-23, all games: launcher and window.** The originals start from their own disks and fill the screen. OpenSosaria has a launcher
  that finds your copies in a folder, imports them and starts the games, each with up to nine folders for saved games. The
  window can be shown at one to four times its size or on the full screen (F11), and there is a volume. F10, or holding the gamepad's Back button, asks whether to quit from any screen; the game stands still meanwhile. Akalabeth's three rules options and Ultima II's
  Strength bonuses can also be set there; they stay off until you turn them on. A game started from the command line without `--settings` has
  the usual window, keys and rules.
- **2026-12-23, all games: keys and buttons.** The originals have fixed keys. In the launcher's settings you can give the arrows, Enter,
  Escape, Space, Backspace, the page keys and F1 other keys, those of the number pad included, and change the gamepad's buttons. The letters are the games' commands and
  stay. Nothing is changed unless you choose it.
- **2026-12-22, Ultima IV Amiga graphics.** Origin's 1988 Amiga edition has its own rules, words and pace. OpenSosaria shows its graphics,
  title, story pictures and ending with the rules, texts, random numbers and pace of the 1987 DOS edition. The menu has no "Create new play disk",
  the map of a dungeon's level shows places that the Amiga's leaves out, and the party window's pages have
  the Amiga's layout with the DOS edition's words, at the moments when the DOS edition shows them. Water, flags, shakes and the
  opening of the Codex move at the speed measured on an emulated A500; only in dungeons, where an object in sight
  slows the original down, ours keeps the speed of an empty corridor. A module imported with the Amiga disk uses this presentation; `--dos-presentation`,
  `--cga-presentation` and `--tandy-presentation` select the DOS ones.
- **2026-12-22, Ultima IV Amiga music and effects.** They go with the rules of Origin's 1987 DOS edition. The Volume command turns
  the effects off and on as in the DOS edition, where the Amiga's has four levels; the music has a switch in the options. The songs use the instruments of the disk, which the original fails to
  ([bug fixes](bug-fixes.md)), and run at the pace of an American machine.
- **2026-12-22, Ultima IV weapons and armour.** In Origin's 1987 DOS edition a fighter cannot use the magic axe, bow, wand and magic
  plate, nor tinkers and paladins the wand. In OpenSosaria they can, as the History of Britannia says. This rule is always active.
- **2026-12-22, Ultima IV ships.** The DOS edition lets a ship sail on with a hull of 0. In OpenSosaria it sinks as soon as its hull
  reaches 0, as the History of Britannia says. This rule is always active.
- **2026-12-22, Ultima IV healers.** The DOS edition cures the poor for nothing but refuses them healing and resurrection. In OpenSosaria
  all three are free for a party with less gold than the price. This rule is always active.
- **2026-12-22, Ultima IV used armour.** The DOS edition's armouries pay half the price for used goods, as weapon shops do. In
  OpenSosaria they pay a quarter, because the manual says that they pay badly. This rule is always active.
- **2026-12-22, Ultima IV lightning fields.** In the DOS edition they only bar the way. In OpenSosaria touching one also does the harm of a
  fire field, as the manual warns. This rule is always active.
- **2026-12-22, Ultima IV Open.** In fights and dungeon rooms the DOS edition's spell does not disarm a trapped chest. In OpenSosaria it
  is safe everywhere, as the Book of Mystic Wisdom says. This rule is always active.
- **2026-12-22, Ultima IV copy protection.** Origin's 1987 DOS edition checks that its original disk is in the drive. OpenSosaria
  makes no such check.
- **2026-12-22, Ultima IV disks.** The DOS edition asks for its disks. In OpenSosaria all files are in one place and nothing is
  asked. Saved games go to the player folder given at the start; the original's files are never changed.
- **2026-12-22, Ultima IV display.** OpenSosaria shows the DOS edition's EGA graphics, or with `--cga-presentation` or
  `--tandy-presentation` those of the other adapters; the original looks for the adapter itself. The pace of drawing
  and sound is that of one machine, a 10 MHz AT, on which the original was measured; the original follows the machine it runs on. Pictures
  load in a third of a second. With a CGA the original waits a little longer in its delays and moves the figures of the title faster.
  In OpenSosaria those are the same with all three displays.
- **2026-12-22, Ultima IV controls.** Below the original's screen the Client shows a strip with the keys the prompt of the moment can
  use, for mouse and gamepad. The original only takes the keyboard. Every key can still be typed.
- **2026-12-22, Ultima IV ending.** After the last page the DOS edition stands still until the machine is restarted. OpenSosaria ends
  the game.
- **2026-12-22, Ultima III Amiga presentation.** Origin's 1986 Amiga edition has its own texts in places, menus and windows for the
  mouse, and a party program built from them. OpenSosaria shows the Amiga's graphics, title, character page, music and
  effects with the rules, texts, menus and party program of the DOS edition. The time that the Amiga
  takes to read shops and places from its disk is left out. At the end of the game the Amiga asks after a while to reset the
  machine; OpenSosaria ends the game. The pace was measured in an emulated Amiga 500. A module imported with the Amiga disk uses this presentation;
  `--dos-presentation` selects the DOS one.
- **2026-12-22, Ultima III chest traps.** In Origin's 1987 DOS edition poison and gas each come about once in 500 traps, and a
  bomb leaves the chest's contents whole. In OpenSosaria 3 traps in 16 are poison, 3 gas, 9 acid and 1 a bomb, and a bomb destroys the
  contents, as the Book of Play says. These rules are always active.
- **2026-12-22, Ultima III Quit.** The DOS edition saves and play goes on. OpenSosaria saves and stops play, as the reference
  card describes. This rule is always active.
- **2026-12-22, Ultima III spells.** The DOS edition never fails Fal Divi, fails Appar Unem one time in four, and lets each creature
  escape Noxum and the wizard's last spell one time in four. In OpenSosaria Fal Divi fails one time in four, Appar Unem always
  opens the chest, and Noxum and the wizard's last spell reach every foe, closer to the spell books. These rules are always active.
- **2026-12-22, Ultima III alchemist.** The Book of Play gives the barbarian, illusionist, alchemist and ranger some skill at stealing
  and disarming. The DOS edition leaves out the alchemist. In OpenSosaria the alchemist has the same bonus as the other three, against
  dungeon traps too. This rule is always active.
- **2026-12-22, Ultima III names.** Origin's 1987 DOS edition takes names of up to 9 letters. OpenSosaria takes 13, as the Book of
  Play says, and the save files hold them in the same place. While a name has more than nine letters, the register
  shows ten entries at a time instead of two columns. This rule is always active.
- **2026-12-22, Ultima III register.** The DOS edition marks a character in the party with an asterisk. OpenSosaria draws the
  diamond that the Book of Play describes.
- **2026-12-22, Ultima III Terminate.** The DOS edition deletes a character as soon as its number is entered. OpenSosaria shows the
  name and asks first, as the reference card describes. This rule is always active.
- **2026-12-22, Ultima III copy protection.** Origin's 1987 DOS edition checks a specially made track. When the check
  fails, the title stops or Journey Onward is refused. OpenSosaria makes no such check.
- **2026-12-22, Ultima III scenario disk.** The DOS edition takes 1 to 4 or A to D at its request for the scenario disk as the
  drive to use. In OpenSosaria the request stays and any key answers it. The game's files are in the player folder given
  at the start; those not there yet come from the imported module.
- **2026-12-22, Ultima III controls.** Below the original's screen the Client shows a strip with the keys the
  prompt of the moment can use, for mouse and gamepad, and an options page. The original only takes the keyboard. Every
  key can still be typed, and a wrong one is refused as in the original.
- **2026-12-22, Ultima III noise.** The Client's noises follow the DOS edition's pitch ranges and timing but use random numbers of
  their own, so each is a different sample of the same noise.
- **2026-12-22, Ultima III oracle.** After an offering of 1000 gold or more, Origin's 1987 DOS edition prints stray
  text from its own memory. OpenSosaria prints no verse; the gold is gone in both.
- **2026-12-22, Ultima III fights.** In Origin's 1987 DOS edition a fight goes on for ever once hunger or poison has taken the
  last character. OpenSosaria ends the game there, as after a blow. Lord British, when no way is open to him, no
  longer jumps to a place left over in memory. Both rules are always active.
- **2026-12-22, Ultima III Appar Unem.** Cast in a dungeon fight, the DOS edition's spell can take a chest that is not there from
  two places of the level, because it reads its own drawing routine as the map. OpenSosaria answers that there is no
  chest. This rule is always active.
- **2026-12-21, Ultima II PC-9801 interiors.** The PC-9801 edition draws each tower and dungeon view line by line,
  shows a torch's last turn lit, and picks one of two pictures for each monster class. With the PC-9801
  presentation OpenSosaria shows the finished view after the measured drawing time, turns dark when the DOS rules end the light,
  and always uses the picture whose name matches the DOS monster.
- **2026-12-21, Ultima II PC-9801 startup and character creation.** The Pony Canyon menu and creation pages are
  in Japanese, offer no demonstration, ask race, sex, then class, move points with the number keys, and keep four
  characters on a disk. OpenSosaria puts the DOS edition's English text, demonstration, question order, two-digit
  entry and single character into the original's page layout, and draws its own punctuation where the original
  uses the computer's font ROM. The wait before the map is the DOS edition's, not the
  port's longer load. Applies to the PC-9801 presentation.
- **2026-12-21, Ultima II PC-9801 map pictures.** With this presentation the maps and rules remain Sierra DOS's.
  Where the PC-9801 maps put a sword the DOS maps put a shield, and the reverse. OpenSosaria shows the shield where
  the DOS game gives armour and the sword where it gives weapons. An idle turn still passes after the DOS delay, not
  after the PC-9801's roughly 11 seconds.
- **2026-12-21, Ultima II PC-9801 presentation.** The Pony Canyon presentation combines the
  port's graphical assets and complete ending sequence with the selected Sierra DOS rules, English game labels
  and menu actions. Its Japanese text uses the player's own font ROM with `--pc98-font <file>`, and an installed
  system font without it. The original shows its last ending page for good and reads no key. OpenSosaria returns
  to the menu with Escape at any time during the ending, or with Return once the illustrated pages are up.
  A module imported with the PC-9801 Program files uses this presentation; `--dos-presentation` selects Sierra DOS.
- **2026-12-21, Ultima II PC-9801 command window, space and death.** With the PC-9801 presentation:
  - Messages are the English DOS texts. The Japanese ones fit their lines, ours continue on the next line at a word.
  - Punctuation is drawn by OpenSosaria, because the original takes it from the computer's font ROM.
  - Status leaves out the turn counter, which the DOS game does not keep.
  - The original revives a dead character on Earth with 200 hit points and food and no belongings. OpenSosaria follows
    the DOS rules: the character stays dead, experience also shows zero, and the space bar returns to the menu.
  - Landing follows the DOS rules and path. Any key lands, where the original asks for L, and the rocket survives a
    landing on Earth, where the original burns it up. The burning scene is still shown and heard, without its message,
    which DOS does not have.
  - One Transact in a hundred brings a strange voice with a joke of the port's authors in the original. DOS has no such
    event, and OpenSosaria leaves it out. Minax's first attack opens the original's Japanese message.
  - Shops follow the DOS rules: only Y accepts an offer, without a time limit. The original also accepts Return and
    gives up after 60 polls.
  - Saving shows the DOS rows, without the original's turn count and confirmation, and never asks for a disk.
- **2026-12-21, Ultima II PC-9801 sound.** With the PC-9801 presentation the port's music and buzzer effects replace the
  DOS speaker sounds, and a turn lasts as long as the port's effects. Control-P turns all sound off
  and on as in the original, also with a button for mouse and gamepad. The original saves the choice with the character,
  OpenSosaria keeps it until it is closed, because the DOS save has no place for it. The level of the buzzer against the
  music is an estimate.
- **2026-12-20, Ultima II disk and display timing.** Sierra IBM DOS reads physical floppy disks,
  with delays that vary as the heads seek and the sectors rotate. OpenSosaria reads the imported
  files and waits for representative transfer times measured on an IBM 5150 with PC DOS 1.10.
  The imported disks are selected automatically. Picture and interior redraws appear as completed
  frames and the original speaker cues play during the measured intervals. This presentation is
  always active in the DOS pack.
- **2026-12-20, Ultima II transport theft.** Sierra IBM DOS has no transport theft reward even though
  the manual lists transport. An on-foot character can steal a horse at the southeast town horse
  seller using the normal Steal roll and catch rules. Success mounts the character at no cost.
  This rule is always active.
- **2026-12-20, Ultima II combat defence.** Sierra IBM DOS checks only armour. OpenSosaria uses
  the FM Towns Agility dodge and armour check on the surface and its Stamina, armour and depth
  threshold in towers and dungeons. The selected rules are always active.
- **2026-12-19, Ultima II attributes.** Sierra IBM DOS uses profession-only chances for theft and
  has no Wisdom requirement for spells. OpenSosaria follows the Atari ST and Macintosh rules for both
  attributes. A theft roll must be at most decimal Agility, tripled for a thief. Casting requires
  decimal Wisdom of at least eight times the spell ID before consuming stock. Both rules are always active.
- **2026-12-19, Ultima II guard pursuit.** Sierra IBM DOS changes guard and target behaviour on a successful
  melee hit in a settlement. OpenSosaria sets guards and any targeted actor to pursuit on a resolved hit
  or miss, following the manual. This rule is always active.
- **2026-12-19, Ultima II spell casting.** Sierra IBM DOS permits any profession to attempt a stocked spell
  with a wand or staff, and can consume spells outdoors before failing. OpenSosaria restricts
  casting to clerics and wizards in towers and dungeons, enforces their spell schools, and refuses outdoor
  casting before consuming a spell, following the manual. These restrictions are active in normal play.
- **2026-12-19, Ultima II mounted swamp travel.** Sierra IBM DOS deducts five hit points and 0.38 food
  when a horse or grounded plane attempts to enter swamp, then rejects the step. OpenSosaria
  accepts the step with the same costs if the player survives and is able to move.
  This rule is active in normal play.
- **2026-12-19, Ultima II time door opening.** Sierra IBM DOS opens a scheduled time door on eligible
  terrain occupied by the player. OpenSosaria keeps that square closed during the scheduled
  opening, following the manual. This rule is active in normal play.
- **2026-12-19, Ultima II death at zero.** Sierra IBM DOS can leave a character alive when a subtraction
  brings food or hit points to exactly zero. OpenSosaria ends the game at zero, following
  the manual. This rule is active in normal play.
- **2026-12-19, Ultima II Pass food.** Sierra IBM DOS charges 0.10 food when the player passes with Space
  and no food when passing with P. OpenSosaria charges 0.10 for either surface Pass key,
  following the manual's equivalent commands. This rule is active in normal play.
- **2026-12-19, Ultima II Negate.** Sierra IBM DOS spends a strange coin and blocks ordinary exterior
  pursuit movement for 20 exterior turns. OpenSosaria follows the manual's distance rule, freezing
  creatures more than one square away, including wandering townsfolk and interior monsters, for 20
  completed area turns. This rule is always active.
- **2026-12-19, Ultima II interior map bounds.** Sierra IBM DOS may access data beyond the interior map
  through certain boundary cells or a physical ladder past floor 15. OpenSosaria refuses moves outside
  the imported floor grid. This correction is always active. Views show such squares as solid, where the PC-9801
  edition draws squares from another row or floor (29 of 76,680 views on the original maps).
- **2026-12-19, Ultima II Steal map bounds.** The Sierra IBM DOS edition's directed counter search
  can read beyond the surface map. OpenSosaria refuses probes outside the map payload, keeping the
  original failure roll and world update. This correction is always active.
- **2026-12-19, Ultima II delayed Steal input.** Sierra IBM DOS derives an extra pursuit-write index
  from the direction poll counter. OpenSosaria preserves writes into actor selectors and movement
  deltas, and skips writes beyond the actor table. This correction is always active.
- **2026-12-19, Ultima II mounted terrain at a map edge.** The Sierra IBM DOS edition can leave the
  player's coordinate outside the map after a mounted swamp or grounded plane forest rejection across
  its edge. OpenSosaria wraps the permitted swamp step normally and retains the original square
  after a forest rejection. This correction is always active.
- **2026-12-14, Ultima II Sierra IBM DOS character creation.** Retail DOS gives Hobbits 10 Wisdom,
  limits names to 12 characters, and asks for sex before race and profession. OpenSosaria gives
  Hobbits 5 Wisdom, accepts 15-character names, and asks for race, profession, sex and name in that
  order. These rules are always active.
- **2026-12-21, Ultima II Fighter Strength option.** Sierra IBM DOS gives a new Fighter 15 Strength, and Sierra's
  manual says 10. OpenSosaria follows the DOS program unless **Manual Strength bonuses** is turned on, which gives
  10. A male Human Fighter with 15 points in each attribute then starts with 30 Strength instead of 35. Open
  **Options** on the main menu with F1, Start on a gamepad or the mouse. The option is off by default and holds
  for the current session.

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
  board line, the countdown, the lift-off line and each event in its flight panel, and uses its own counter
  labels (Shields, Fuel, Experience, Coin). Since 2026-12-10 (importer 1.10.0) it also prints every command and
  event line and the board line ("Board Shuttle") as the original does; the Space Ace panel is drawn over the
  view in the Client's own font and colour, and the high-speed view change's own collision keeps the Client's
  wording after "View". The Vitesse pack prints the same imported lines, as the Apple
  IIGS program holds the same text, and ends its countdown at "1" as that program shows it (its separator after "1" falls past the window's edge). The
  DOS rules' death on a launch with no shields, which the IIGS program lacks, prints the shield-drained line with
  the Vitesse pack and nothing with the DOS pack.
- **2026-12-10, Ultima I Vitesse flight lines.** The Apple IIGS Vitesse remake logs each flight command and
  event in its four-row message window with its own wording. With the Vitesse pack and a module from IIGS
  importer 1.2.0 on, the Client's flight panel is that log, with the lines read from the player's Vitesse
  program file, and shows more rows than the original's four. Commands follow the DOS rules base, so where the
  two programs differ the panel prints the Vitesse wording for the DOS command: Space in the top view passes
  and prints "Pass" (Vitesse refuses it with "Pass?"); M is not a flight command and prints "Huh?" (Vitesse
  toggles the music); R in the front view is refused (Vitesse opens its weapon prompt). When docking, the
  Client checks for a suit before the fee, following DOS. The Vitesse program checks the fee first. The Vitesse Space Ace
  panel is drawn in the Client's own font. Also from the DOS rules: a key that is not a
  flight command steps the flight before its "Huh?" or refusal line, and the idle timeout prints "Pass" or
  "Center" (the Vitesse program has neither). The window shows five rows in the original (four lines and the
  prompt row); the Client's panel shows more. Older modules keep the one-line panel. Top-view Fire with the
  Vitesse pack now plays only the refusal sample, as the program does (before, it also played the shot).

- **2026-12-09, Ultima I prompt timeout and light-speed sounds.** The Apple IIGS Vitesse remake gives up on a
  prompt after five seconds and plays its blocked-move sample. OpenSosaria keeps the DOS rules base's
  own prompt deadline and plays that sample when it passes. In the DOS pack, the jump to light speed clicks its
  frames at the original XT pace (since 2026-12-10) while the Client shows the arrival sector, because the
  Client does not draw the jump animation.
- **2026-12-10, Ultima I Vitesse flight steps.** The Apple IIGS Vitesse edition dispatches a key the moment it
  is read and steps the flight only on its 4-tick (front view) and 6-tick (top view) counters; a top-view move
  steps the ship right after the command, and neither view has an idle timeout. With the Vitesse pack the Client
  keeps the DOS rules base here: a key is taken by the next step and runs that step before its command, the
  1,500-step idle timeout still centres the reticle (after 100 s in the front view, 150 s in the top view), and up
  to 15 keys wait. Loading a sample from the disk the first time it plays (about a second for the light-speed
  sample and a hit in an emulator with fast disk access) is not reproduced: that time depends on the player's drive
  or hard disk, not on the program.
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
  dissolve over 249 timer ticks (about 13.7 seconds, its length on a 4.77 MHz IBM PC with CGA; until
  2026-12-10, 28 ticks), draws the captions in its own monospaced font in
  the same text cells (or with the original glyphs when `--adapter-font` names the player's adapter font
  dump).
- **2026-12-08, Ultima I idle creature flicker.** While waiting for a command, the 1987 DOS retail
  remake flickers outdoor creatures using the game's own random numbers, so later combat and
  encounter rolls depend on how long the player waits. OpenSosaria flickers them with a separate
  copy of the program's random generator (since 2026-12-10; before, an even coin toss) and leaves the
  game's rolls untouched.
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
