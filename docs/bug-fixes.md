# Bug fixes

This log records defects fixed in OpenSosaria and bugs from the original games that OpenSosaria fixes. For a fix to an
original game, record the affected edition, how to encounter the bug, the corrected behavior, and any setting that controls
the fix. See also [differences from the original games](original-game-differences.md).

## Original-game fixes

- **2026-12-23, Ultima V fights.** In Origin's 1988 DOS edition (1.16) a glass sword can break for the wrong member, a sleeping potion can work on the wrong one, a polearm that misses can strike a bystander, a charmed foe
  fights with its target's skill and reaches everywhere, an ambush of a guarded camp can raise a dead Avatar without hit points, shots at empty cells cost nothing, a fleeing foe that is penned in counts as moving, a member who
  comes to sends its foe the wrong way, very long shots can follow an older one, one of the fifteen places of foes at night is never mixed, and a clone without room says nothing. All are corrected. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V fleeing.** In the DOS edition (1.16) a creature or person disappears even when the party flees from it. In OpenSosaria it stays and may attack again. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V turns.** In the DOS edition (1.16) some commands take no turn by mistake: setting and lowering sails, calling a name, attacks outdoors and in dungeons, some refusals. In OpenSosaria every command takes
  its turn. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V people and words.** In the DOS edition (1.16) a guard's password passes by its first four letters, keywords behind a similar beginning are missed, the 17th letter of a long word is lost, the shipwright calls
  women "sir", a tavern keeper asks after the third drink since the program was started and never again, a Shadowlord's hold on a town goes by its fourth person, a person who reaches a ladder stops others for a turn, long ways lead
  people astray, and Blackthorn's prisoners are shown and named wrongly when some are dead. All are corrected. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V outdoors and places.** In the DOS edition (1.16) more creatures appear from midnight although the evening was meant, ruined shrines in the south look whole, trolls pay a party whose leader has a strength over 33,
  lamps light cells at the other side of a map, light is wrong at the edge of the world, In Por can lead backwards there, a sign can show the text of another place, a moonstone under something can be dug up again and again, and
  sleep past midnight lasts an hour too long. All are corrected; the evening begins at eight. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V dungeons.** In the DOS edition (1.16) Doom's first floor leads to Britannia although its entrance is in the Underworld, a party that attacks and leaves by a side stays where it was, Look shows a trapdoor
  below a hole, doorways lack posts to the south and east, a camp ends stopped time, X-it is not refused, and the cell of a dungeon that was left still has effects. All are corrected. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V Codex.** In the DOS edition (1.16) the Codex repeats the passage of the first open task until its shrine is visited, and more than eight urns stand at random places. In OpenSosaria it goes on to the next task
  that it has not spoken for, and up to thirteen urns have places. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V transfers.** In the DOS edition (1.16) whoever is transferred from Ultima IV after an Avatar, without leaving the program, counts as an Avatar too. OpenSosaria looks at each character anew. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V pictures.** One row of the title's logo never shows in any graphics of the DOS edition (1.16), and on a Tandy three tiles behind lava and the brazier gather stray pixels. Both are corrected. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V armour.** In Origin's 1988 DOS edition (1.16) helms, shields, armour and the spell of protection make no difference in a fight: everybody is protected alike, whatever they wear. In OpenSosaria the defence
  values of all that is worn add up, and the spell adds 3. In Doom only mystic armour protects, as the program's unused routine has it. Always active. [Details](differences/ultima5.md#armour-in-fights)
- **2026-12-23, Ultima V attack on a whirlpool.** Origin's 1988 DOS edition (1.16) stops with a division by zero when the party attacks a whirlpool beside it. OpenSosaria answers that there is nothing to attack. No setting.
  [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V clouds without a direction.** In Origin's 1988 DOS edition (1.16), passing with Space when a spell of sleeping, poisonous, burning or deadly wind asks for its
  direction hangs the program. OpenSosaria ends the spell; its mixture and magic points are used up. This rule is always active.
- **2026-12-23, Ultima V Sceptre away from dungeons.** With no wall of force around, the DOS edition (1.16) looks for a dungeon's field even outdoors and in places, and can change unrelated parts of the
  saved game. In OpenSosaria the Sceptre has no effect there. This rule is always active.
- **2026-12-23, Ultima V charmed active player.** The DOS edition (1.16) keeps the active player when the charm spell turns that member against the party, and the fight can then go on for ever without asking for a
  key. It needs a companion whose name has a j as its fifth letter. OpenSosaria ends the active player, as the original does when a foe possesses it. This rule is always active.
- **2026-12-23, Ultima V all asleep in a dungeon.** Origin's 1988 DOS edition (1.16) lets sleepers wake at the end of a turn, but in a dungeon it never comes to one while all who live are asleep: it hangs. OpenSosaria ends
  the turn each time, so that hunger, poison and whoever wanders there go on and somebody wakes in the end. This is always active.
- **2026-12-23, Ultima V chest on a dungeon's first floor.** The DOS edition (1.16) stops with a division by zero when it puts gold into a chest there. OpenSosaria leaves the gold out. Always active.
- **2026-12-23, Ultima V values from nowhere.** In five places the DOS edition (1.16) uses whatever happens to lie in memory: a number that is asked for and answered with Enter alone, the person whose hatred
  hurts the party, who loses a hit point by looking at the sun when nobody is able to, the text of a sign that has none, and the record of a Shadowlord without a person. OpenSosaria takes 0, the person who is talked to, nobody,
  a plain sign, and no record. At night within some steps of the edge of the world the original takes its own messages for the light of lamps, so that walls show up in the dark and lamps light nothing; OpenSosaria finds each
  cell's own light. Always active. [Details](re/ultima5/original-bugs.md)
- **2026-12-23, Ultima V endless fight.** Origin's 1988 DOS edition (1.16) counts who is left only after somebody's turn. When a lone member dies in
  a won fight by other than a blow, as by a chest's trap, nobody has a turn again and the program hangs. OpenSosaria ends the fight as lost.
  This rule is always active.
- **2026-12-22, Ultima IV Amiga music.** Origin's 1988 Amiga edition never tells the sound chip where in memory its instruments are,
  so its songs sound with whatever else is there, or not at all. Parts of the instruments are also overwritten on the
  disk. OpenSosaria plays the disk's own instruments and fills the lost parts from what is left. The options turn the music off.
- **2026-12-22, Ultima IV healer of Serpent's Hold.** In Origin's 1987 DOS edition the healer there never answers, because a table
  names the wrong row of the castle. In OpenSosaria the healer does. All Ultima IV fixes here are always active.
- **2026-12-22, Ultima IV large purchases.** The DOS edition keeps the sum for weapons and armour in 16 bits, so 33 suits of magic plate cost
  far less than they should. OpenSosaria asks the whole sum.
- **2026-12-22, Ultima IV food packs.** The DOS edition takes 128 to 255 packs for none and 300 for 44. OpenSosaria sells the number asked for.
- **2026-12-22, Ultima IV selling.** Offered something the party does not have, the DOS edition's weapon and armour shops may end the
  sale. In OpenSosaria the shop goes on asking.
- **2026-12-22, Ultima IV mixing.** Choosing a reagent that has run out ends the mixing in the DOS edition and loses those already chosen.
  OpenSosaria says that none is left and lets you go on.
- **2026-12-22, Ultima IV Energy in dungeons.** Cast at a ladder, altar or chest, the DOS edition's spell says that it failed and destroys it all the
  same. In OpenSosaria nothing is replaced.
- **2026-12-22, Ultima IV moons of a saved game.** The DOS edition starts both moons anew when a game is continued. In OpenSosaria they go on
  from their saved phases, with the moongate open if it was.
- **2026-12-22, Ultima IV flaming oil.** Thrown at a range of 0, the DOS edition's oil strikes a creature anywhere on the field, or one
  that is not there. In OpenSosaria it burns where it is dropped.
- **2026-12-22, Ultima III chest traps.** The DOS edition combines two random numbers to pick a trap, but after the acid test it looks
  at the first number alone, so poison and gas hardly ever come. OpenSosaria uses the combined number throughout. This
  rule is always active.
- **2026-12-22, Ultima III endless fight.** Origin's 1987 DOS edition looks for survivors only after a blow. When hunger or poison
  takes the last character in a fight, it goes round for ever and has to be restarted. OpenSosaria ends the game with
  the usual message. This rule is always active.
- **2026-12-22, Ultima III turn after the whirlpool.** When the whirlpool takes the party while a command is awaited, Origin's 1987 DOS
  edition asks the wrong service for the time, so the next turn passes by itself at second 13 of a minute, at once or up
  to a minute later. OpenSosaria waits the usual five seconds. This fix is always active.
- **2026-12-22, Ultima III Lord British in a fight.** In the DOS edition Lord British, with no open step towards the party, can
  jump to a place left over from an earlier calculation. In OpenSosaria he stays where he is. This rule is always active.
- **2026-12-22, Ultima III Appar Unem in dungeon fights.** The DOS edition looks for the chest in memory that holds its dungeon
  drawing routine, so the spell can find one that is not there. OpenSosaria answers that there is none. This rule is
  always active.
- **2026-12-22, Ultima III oracle.** In Origin's 1987 DOS edition an offering of 1000 gold or more takes the
  gold and prints whatever text lies behind the table of ten verses. OpenSosaria takes the gold and prints no verse. This
  rule is always active.
- **2026-12-20, Ultima II transport theft.** Sierra IBM DOS omits the transport target listed in the
  manual. Steal at the southeast town horse seller now has a horse reward for an on-foot character,
  using the existing theft and pursuit checks. This rule is always active.
- **2026-12-20, Ultima II combat defence.** Sierra IBM DOS ignores the manual's Stamina defence
  attribute. OpenSosaria applies the original FM Towns interior Stamina threshold and surface
  Agility dodge with their armour checks in normal play.
- **2026-12-19, Ultima II attributes.** Sierra IBM DOS ignores Agility for stealing and Wisdom for
  casting despite the manual's descriptions. OpenSosaria uses the thresholds verified in the Atari ST and
  Macintosh editions for those actions. Both fixes are always active.
- **2026-12-19, Ultima II guard pursuit.** Sierra IBM DOS alerts settlement guards only when an attack
  hits its target. OpenSosaria also alerts them on a resolved miss, as described by the manual.
  This rule is always active.
- **2026-12-19, Ultima II spell casting.** Sierra IBM DOS allows characters to cast spells outside their
  profession's school and can expend a spell outdoors. OpenSosaria enforces the manual's
  profession, school and location restrictions before charging spell stock.
- **2026-12-19, Ultima II mounted swamp travel.** Sierra IBM DOS charges damage and food on a horse or
  grounded plane's rejected swamp step. OpenSosaria permits the step after charging the
  normal costs, in accordance with the manual's swamp rule.
- **2026-12-19, Ultima II time door opening.** Sierra IBM DOS can open a time door beneath the player.
  OpenSosaria skips the scheduled opening on an occupied player square.
- **2026-12-19, Ultima II death at zero.** Sierra IBM DOS can permit a character to live with exactly
  zero food or hit points. OpenSosaria treats depletion to zero as fatal, as the manual states.
- **2026-12-19, Ultima II Pass food.** Sierra IBM DOS lets the player avoid the normal food cost of passing
  a surface turn by pressing P. OpenSosaria charges the same 0.10 food for either Pass key.
- **2026-12-19, Ultima II interior map bounds.** Sierra IBM DOS physical ladders can descend or climb
  beyond the sixteen imported floors, and exceptional boundary cell values can permit a walk outside
  the floor. OpenSosaria rejects coordinates and floor indices outside the interior map. Always active.
- **2026-12-19, Ultima II Steal at a map edge.** Sierra IBM DOS can inspect unrelated data past
  the surface map when the directed counter search goes outside its payload. OpenSosaria treats
  those probes as failed theft attempts. This correction is always active.
- **2026-12-19, Ultima II delayed Steal input.** Sierra IBM DOS can write a pursuit byte beyond the
  actor table after a delayed direction and an unsuccessful theft. OpenSosaria limits the write to
  the actor selectors and saved movement deltas. This correction is always active.
- **2026-12-19, Ultima II mounted terrain at a map edge.** The Sierra IBM DOS edition can leave
  an out-of-range coordinate when a horse or grounded plane attempts to cross a map seam into swamp,
  or a grounded plane attempts to cross into forest. OpenSosaria wraps the permitted swamp step
  normally and keeps the player on the original square after a forest rejection. Some retail Galactic maps have
  these terrains on their outer edges.
- **2026-12-06, Ultima I chamber attributes.** The 1987 DOS retail remake uses Stamina to resolve
  Mondain's melee evasion and Intelligence to check whether player spells succeed. OpenSosaria uses
  Agility for evasion and Wisdom for casting reliability, as described by the IBM card. These rules are
  always active.
- **2026-12-06, Ultima I high-speed view change.** The 1987 DOS retail remake accepts a switch from front
  to top view at any speed when the sector is clear. OpenSosaria triggers the manual's fatal collision
  at speeds seven and eight after checking for enemy ships. This rule is always active.
- **2026-12-05, Ultima I chamber damage at two Strength or Intelligence.** The 1987 DOS retail remake
  can stall when a weapon attack or Magic Missile requests a damage range from two through two.
  OpenSosaria uses the single possible roll of two and applies the ordinary weapon multiplier where relevant.
  This correction is always active.
- **2026-12-05, Ultima I dungeon evasion.** Dungeon creatures in the 1987 DOS retail remake
  check Stamina and armour to determine whether their attacks miss. OpenSosaria uses Agility
  with the retail threshold and armour term, following the IBM reference card. This correction
  is always active.
- **2026-12-04, Ultima I castle Get.** In the 1987 DOS retail remake, pressing Get alongside
  a castle cache gives an empty search. OpenSosaria accepts Get from adjacent tiles as the IBM
  reference card describes, and from the cache tile itself. This correction is always active.
- **2026-12-04, Ultima I spell purchase cost.** The 1987 DOS retail remake charges only gold
  for spells. OpenSosaria follows the manual using the 1986 Apple II remake's additional
  10-experience charge for Kill. This correction is always active.
- **2026-12-04, Ultima I Agility and evasion.** The 1987 DOS retail remake uses Stamina and
  equipped armour when outdoor monsters and settlement guards attack. OpenSosaria uses Agility
  and armour as in the 1981 Apple II release, in keeping with the IBM card's description of
  Agility. This correction is always active.
- **2026-12-04, Ultima I resurrection over open water.** In the 1987 DOS retail remake, death can
  leave the game in an endless search for a nearby patch of grass or woods. OpenSosaria reports
  when the search repeats and returns control to the session caller so it can leave the stalled
  session. This behavior is always active.
- **2026-12-04, Ultima I dismount at the world edge.** In the 1987 DOS retail remake, the X-it
  terrain check can read unrelated data beyond the packed world map near its northern and southern
  edges. The headless check uses terrain inside the map buffer. This behavior is always active.
- **2026-12-03, Akalabeth castle quest credit.** In the 1980 California Pacific Apple II edition, a
  nonlethal hit on the assigned creature earned quest credit. OpenSosaria requires a kill, as Lord
  British instructs. The fix is always active.
- **2026-12-02, Akalabeth outdoor attack.** In the 1980 California Pacific Apple II edition, pressing A
  or its Escape alias outdoors silently spent one food. OpenSosaria makes outdoor attack unavailable,
  so attempting it preserves food and spends no turn. The fix is always active.

## OpenSosaria fixes

- **2026-12-26, Ultima IV and V options.** Pressing an option such as "Colours" or "Pace" with Enter or the gamepad moved the marker back to "Sound", so the
  next press turned the sound off instead. The marker now stays on the option.
- **2026-12-25, Ultima V pauses and moongates with the FM Towns edition.** With its graphics and sound a moongate took 5.4 s from its sound to the song, where Fujitsu's program takes 0.8 s and its disc's time. Pauses, noises and tones of the
  DOS edition's speaker passed in silence elsewhere too, and the ending looked at the king for 40 turns, not 15. All now take the time measured with Fujitsu's edition in an emulator, and the party goes into the gate pair by pair. Without the
  pack's sounds nothing changes. [Details](re/ultima5/fmtowns-audio.md#beside-the-original)
- **2026-12-25, Ultima V silent waits with the FM Towns edition.** With its graphics and sound the game stood still in silence for as long as the PC speaker of the DOS edition would sweep: for over eleven seconds at death before
  "Someone shouts", for another eight while a party of six is brought back, and for two after a victory. In the original, run in an emulator, it goes on at once, and so does OpenSosaria now, so the next song begins that much sooner. The
  DOS edition's graphics and speaker are as before. No setting. [Details](re/ultima5/fmtowns-audio.md)
- **2026-12-24, Ultima V small things with FM Towns graphics.** The certificate's lines, the texts of the transfer from Ultima IV and its refusal stand where Fujitsu's edition has them, no longer where the DOS edition centres them. The
  cursor turns behind the text of the ending's pages. In the show under the title the figures come and go while the scene goes on instead of stopping it, and the flash of the bolt is where the original has it. No setting; the DOS
  graphics are as they were. [Details](re/ultima5/fmtowns-screen.md)
- **2026-12-24, Ultima V beginning of songs with FM Towns music.** The song of a town began before its name was told, that of a ship before the warning about skiffs, and that of a victory more than two seconds late. All begin as in
  Fujitsu's edition now. Keeps no longer have the song of huts: the original starts none there, so Britannia's goes on. Always active. [Details](re/ultima5/fmtowns-audio.md)
- **2026-12-24, Ultima V fights with FM Towns graphics.** Arrows, stones, axes and clouds of magic were drawn with hairlines and dots of a single pixel, and the sight blinked and let the one aimed at show through. They now have
  the original's thicker pens, and the sight stays in view. A summoned creature is there at once instead of dot by dot, and a tremor moves the whole view instead of stripes. In the show under the title, figures appear by pairs
  of pixels as in the original. The DOS graphics are as they were. [Details](re/ultima5/fmtowns-screen.md#fights)
- **2026-12-24, Ultima V transfer with FM Towns graphics.** From the change of the experience on, each message of the transfer from Ultima IV stood among letters of the one before ("TExperience has been converted").
  The line is now emptied first, as in both originals. Always active. [Details](re/ultima5/fmtowns-screen.md)
- **2026-12-24, launcher, Ultima IV and V in two folders.** With the files of the Program and the Player disk in a folder each, the launcher said that the game cannot be used and named an option of the command line. Now it finds
  the two disks and imports them together. A copy with everything in one folder still goes first. Always active.
- **2026-12-24, Ultima V FM Towns fades and harpsichord.** Before another song the last one faded in 0.42 s, and a key of the harpsichord was held for 50 ms, 40 ms in a tune played near by. In the original, run in an emulator, it is
  about 0.59, 0.067 and 0.053 s, and so it is now. Where a song only ends, the fade is 0.93 s instead of 0.68, by the same measure. Always active. [Details](re/ultima5/fmtowns-audio.md)
- **2026-12-24, Ultima V views that change, with FM Towns graphics.** When a dungeon's corridor changed after digging or searching, and at death, the whole screen went black, with the frame and the party's window. Now only the view
  changes, at once, as Fujitsu's edition has nothing that appears dot by dot. It never was in a release. [Details](re/ultima5/fmtowns-screen.md)
- **2026-12-24, Ultima V with FM Towns graphics.** The paper of the ending's certificate had the two pixels of each pair the wrong way round, and the transfer from Ultima IV had dim frames with doubled lines. Both now are as in
  Fujitsu's English edition. No setting. [Details](re/ultima5/fmtowns-screen.md)
- **2026-12-24, Ultima V noise of what appears dot by dot.** OpenSosaria played the title's noise also in play: when a dungeon's corridor changes, at death, in the story and at the ending. It took twice as long as in the DOS
  edition (1.16), and a key cut it. The original is silent there, and so is OpenSosaria now. Always active. [Details](re/ultima5/sound.md)
- **2026-12-23, Ultima V prompts.** The prompts under the picture offered Enter and Esc at questions that take neither, and left out keys that they do
  take. By mouse or pad a shop's first question could not be left, the mix key was missing and the pages of the statistics could not be turned. Each
  question now offers exactly the keys it takes.
- **2026-12-23, Ultima V lists by pad.** The A button pressed "Up" in lists instead of taking the marked line. It now takes the marked line, and lists
  have a line of help of their own.
- **2026-12-23, Ultima V back to the title.** The title was drawn over what was left of the game's screen. It now starts on an empty screen, with the
  tiles' colours as they were before the ending changed them.
- **2026-12-23, Ultima V without the king's box.** When the party stays with the king for ever, the window went on offering a key that did nothing. It
  now says that the journey has ended and where the options are. The game itself is unchanged.
- **2026-12-23, help in the options of Ultima IV and V.** The line of help still described the game's keys while the options were open. It now tells how
  to choose there and how to get back.
- **2026-12-23, Ultima V title show.** The scenes under the title stood half a tile too high and covered the upper edge of their frame. They now stand where the DOS edition (1.16) has them.
- **2026-12-23, Ultima V moongates.** A moongate that takes the party away, and the one in the title's show, stood still and then was gone. It now sinks into the ground, and rises in the show, row by row as in the DOS
  edition (1.16).
- **2026-12-23, Ultima V sweeps, noises and slides.** The sounds of magic, moongates, clocks, harpsichords, shrines, death and the ending were a quarter too short and
  three to four semitones too high; noises were up to a third too short. All now have the pitch and length recorded from Origin's 1988 DOS edition (1.16) on a 10 MHz AT.
- **2026-12-23, Ultima V gaps in sounds.** A sound of several parts could have short silences between them, when a frame came late. It now plays in one piece.
- **2026-12-23, Ultima V burnt words of the title.** The flames moved, and could crackle, half as often as in the DOS edition on an AT. They now do so ten times a second.
- **2026-12-24, Ultima V title and changed views with CGA and Tandy.** The turning logo, the name and the burnt words of the title, and what appears dot by dot in play, took the time of the EGA on all three displays.
  With the CGA and the Tandy's driver the name and the words now appear in about three quarters of it and a view in play in two fifths, as in the DOS edition (1.16); the EGA's logo turns 5% faster.
- **2026-12-23, Ultima II PC-9801 music.** A song began again 38 ms after its end, as on the original's title page. In the game it now takes 107 ms,
  the mean of what the original was measured to take there.
- **2026-12-23, Amiga sound of Ultima III and IV.** The second low-pass filter of the A500 was set to an estimate of 3,275 Hz. It now follows
  the parts on the machine's board: 3,091 Hz, a little flatter below that. Music and effects sound slightly softer.
- **2026-12-23, Ultima IV Amiga doors.** Opening a door was silent with the Amiga presentation. It now has the Amiga edition's sound.
- **2026-12-22, Ultima IV Amiga pages.** With the Amiga presentation the titles of the Ztats pages and of the lists for ready, wear, cast, mix
  and the shops were lost, and their letters were drawn over the right moon. They now stand in the frame as in the Amiga program, with the
  character's number there and the name below. In a fight a character's line stayed marked after such a list; now only
  the mark of the turn comes back. The module has to be imported again from the disks.
- **2026-12-22, Ultima IV brown.** Colour 6 of the EGA was drawn as a dark yellow. It is now the brown that a monitor shows
  in the original's 200-line mode.
- **2026-12-22, Ultima IV title hiss.** The sound while the title dissolves began loud and faded. It now begins with silence and grows, as in
  the DOS edition.
- **2026-12-22, Ultima III Amiga shops, shrines and ending.** With the Amiga presentation the healer's treatment, the shrine's
  blessing and the ending used stand-in sounds and effects. They now follow the Amiga program: its effects in its order, the
  view turned over twenty times at the end, and silence, then the shrines' song. The oracle and the stable have
  their own sound for too little gold, and the weapon and armour shops refuse silently.
- **2026-12-22, Ultima III Amiga status boxes.** With the Amiga presentation a character's box flashed in the wrong colours when it was hit,
  and the view was not drawn again with it. Both now match the original.
- **2026-12-22, Ultima III Amiga pace.** With the Amiga presentation the title, the passes of the view, the fanfares and a walk
  over the map now take the time measured in an emulated Amiga 500. A sinking ship stops the game for 1.7 seconds. While an
  amount, a word or a shop's question is answered, the view stands still and only the text pointer turns. The songs of
  shops and shrines play to their end after the party has left.
- **2026-12-22, Ultima II PC-9801 missing characters on macOS.** When no installed font had a Japanese character, the
  Client could draw the generic symbol of the macOS catch-all font. It now draws its own placeholder box, as on Linux
  and Windows.
- **2026-12-21, Ultima II PC-9801 flight.** With the PC-9801 presentation, pressing a key while the plane was in the air
  could close the Client with an error. Keys now steer without an extra pass of the picture, as in the original.
- **2026-12-21, Ultima II PC-9801 music.** Timers, vibrato at the start of a song and the silencing of an old song now
  follow the sound BIOS more closely, which can move single ticks and vibrato steps by a few milliseconds.
- **2026-12-21, Ultima II surface sounds, messages and pictures.** The Sierra DOS presentation was silent outdoors and in
  settlements for steps, attacks, cannon, hostile magic, Minax, time doors, force fields and refused commands. It now
  plays the original's speaker effects in the original's order, inverts the picture for magic and marks the squares that
  are hit. Control-S, or a button, turns the sound off and on as in the original. Both presentations now also print the
  lines for force fields, paralysed legs, hostile magic and what averts it, Minax's attack and theft. Import the DOS
  files again for the lines and the hit mark.
- **2026-12-21, Ultima II PC-9801 interiors.** The PC-9801 graphics preview drew side doors in towers and
  dungeons outside their wall, and omitted the floor and facing captions and the inverted picture on hits, spells
  and traps. All now follow the original. Import the PC-9801 Program files again to correct the doors.
- **2026-12-20, Ultima II command presentation.** The Sierra DOS Client used a word-wrapped history
  for the command area and omitted some echoes. It now uses the original character cursor, scrolling,
  numeric and directional echo, prompts, and space status columns.
- **2026-12-20, Ultima II presentation timing.** Interior turns previously showed the finished view
  and accepted another command while the speaker cues were still playing. Collapse redraws used a
  fixed interval and imported disk reads and writes appeared immediately. The Client now follows the
  measured interior and collapse redraw costs, cue and response order, settlement flight pacing, and
  representative IBM PC floppy transfer times.
- **2026-12-20, Ultima II interior sound.** The Sierra DOS Client omitted the original attack,
  monster attack, trap and casting speaker cues. It now synthesizes the measured IBM PC routines
  and plays the cues in their original branch order.
- **2026-12-20, Ultima II surface idle timing.** The Sierra DOS Client used a fixed 256-redraw idle
  period. The original starts its redraw counter at C0 hex, allowing 64 redraws, and the redraw
  duration depends on visible animated tiles. The Client now follows the original count and the
  measured IBM PC redraw costs.
- **2026-12-20, Ultima II View and Ztatus presentation.** The Sierra DOS Client placed the full-map
  display 16 pixels too far right, used approximate status columns, and wrapped inventory whole words.
  View now starts at the original CGA coordinate. Ztatus uses the original column and row positions,
  wraps at the original character boundary, and uses the bright white text mode colour.
- **2026-12-20, Ultima II presentation.** The Sierra DOS Client preview omitted the first two title
  cards, displayed a demo scene skipped by the retail program, and replaced wireframe geometry
  with approximate outlines. The Client now uses the imported title text and geometry, the five
  original demo scenes, and the nearest visible monster's packed CGA colour pattern.
- **2026-12-19, Ultima II village theft.** The Sierra DOS session treated the village theft reward as a key.
  Original DOS replays confirm that the reward is 100 food, with the original decimal wrap and unchanged keys.
  Existing imported theft messages continue to work.
- **2026-12-19, Ultima II Player Disk writes.** The Sierra DOS Client preview saved only when creating
  a character or using Quit. It now persists the original automatic Earth writes at location entry and
  exit, time-door travel and rocket launch. Failed writes retain their snapshot for retry.
- **2026-12-19, Ultima II menu keyboard input.** Escape at the title menu now exits the Client, matching
  the mouse and gamepad Exit button.
- **2026-12-19, Ultima II direction prompts.** The headless Sierra IBM DOS session previously reported
  Quit as available during an outdoor direction prompt. Save eligibility now follows the command loop,
  which accepts direction input or expiry before returning to ordinary commands. This applies to the new
  equipment prompts as well.
- **2026-12-12, Ultima I flight deaths (Vitesse pack).** The resurrection panel hid the flight messages
  that immediately preceded the death. With a module that supplies the Apple IIGS flight text, the panel
  now scrolls the death and resurrection notices in after those messages.

- **2026-12-10, Ultima I DOS title and outdoor animation (DOS pack).** The Client dissolved the publisher logo
  in 28 timer ticks, the pace of DOSBox-X at 3,000 cycles; the 1987 DOS remake takes 248.6 ticks on a 4.77 MHz
  IBM PC with CGA, so the Client now takes 249 and the later panels start correspondingly later. It also picked
  the castle pennant frames at random, a third each; it now runs the program's own generator from its starting
  state, so the pennants wave in the original's fixed sequence. Outdoor creatures flickered on an even coin
  toss; they now roll a copy of the program's generator and range rule, showing the second frame 49.5% of the
  time as in the original.
- **2026-12-09, Ultima I Vitesse doorway frame.** Standing in a doorway with the Vitesse pack, the Client drew the
  frame's side edges from the doorway's own side cells. The Apple IIGS program draws the view once per turn and
  takes those edges from where the previous turn's view ended, so one pass in a doorway can drop an edge; the
  Vitesse pack now does the same.
- **2026-12-10, Ultima I Vitesse top-view Fire.** With the Vitesse pack the Client played the shot sample for
  Fire in the top view, where the Apple IIGS program refuses the command with its refusal sample alone. It now
  plays no shot there, and the refusal sample with a module from IIGS importer 1.2.0 on; the front view's shot is
  unchanged.
- **2026-12-10, Ultima I flight pace.** The Client polled both flight views every three timer ticks (164.8 ms)
  and ran each key at once with an extra flight step, so held keys sped the flight up, and it clicked the jump
  to light speed's frames one per poll. It now follows the 1987 DOS retail remake on a 4.77 MHz XT: the top view
  polls every two timer ticks (109.85 ms), the front view every (11 − speed) CGA retrace periods (166.9 ms at
  speed 1, 50.1 ms at 8; one period more while an alien ship is shown), each poll reads one waiting key, and the
  jump and the Space Ace panel hold the flight for their own time. Both packs.
- **2026-12-10, Ultima I Vitesse flight pace.** With the Vitesse pack the Client kept the DOS XT pace, so the front
  view stepped faster at higher speeds (every 167 ms at speed 1, 50 ms at 8) and the jump took 15 to 31 seconds.
  The 1994 Apple IIGS Vitesse edition steps the front view every 4 ticks of its 60 Hz heartbeat and the top view
  every 6, whatever the speed, and its jump runs 653 star steps from speed 1 and 429 from speed 8 (7.0 s and 5.5 s
  in an emulated IIGS at 2.8 MHz). The Vitesse pack now follows that: a waiting key is taken by the next step,
  top-view thrust, retro thrust and turns are taken as they are pressed and restart the 6 ticks, and the jump holds
  the flight for its steps and starts the LightSpeed sample after the speed is lowered. In the Vitesse pack the
  speed now sets only the jump's length. The DOS pack is unchanged.
- **2026-12-10, Ultima I Vitesse command holds.** With the Vitesse pack the Client let every flight command take
  no time, played the "Huh?" sound in the front view, and kept keys typed during a refusal. The 1994 Apple IIGS
  Vitesse edition holds its loop while a command draws and starts its sample (KEGS at 2.8 MHz, sound on: thrust
  and retro thrust 90 ms, turns 28 ms, top-view Fire refused 126 ms, "Huh?" 104 ms, top-view Hyperjump refused
  178 ms, View 94 ms to the front and 99 ms to the top, front-view Fire 62 ms, leaving Ztats 129 ms and the scan
  178 ms), plays no sound for the front view's "Huh?", and empties its key queue after a refusal. The Vitesse pack
  now does the same: the next step waits for the longer of its count and the command's hold, a top-view move's
  step follows its hold, and keys typed during a refusal are dropped. The DOS pack is unchanged.
- **2026-12-10, Ultima I Vitesse jump, hits and pages.** With the Vitesse pack the Client timed the jump with step
  times taken from emulator runs that had the song playing (7.0 s from speed 1, 4.3 s from speed 8), gave a hit no
  more time than a miss, held the dock's View refusal and the sound-off Hyperjump refusal for other commands'
  figures, ignored the music, and showed Ztats and the scan page at once. Timed phase by phase in an emulated
  1994 Apple IIGS Vitesse edition (KEGS, 2.8 MHz), the jump takes 4.0 s from speed 8 and 6.2 s from speed 1 with
  the music off, a hit with its explosion and kill holds the loop 639 ms (455 ms with the sound off), the dock's
  View refusal 177 ms (75 ms), the Hyperjump refusal with the sound off 76 ms, the front view's refusal while enemy
  ships remain 52.5 ms, and Ztats and the scan page take
  269 ms and about 218 ms to appear. The Vitesse pack now uses these figures, and the music-on figures while a
  song plays (the song's interrupts lengthen the holds and the jump). The DOS pack is unchanged.
- **2026-12-10, Ultima I flight lines.** With the DOS pack the Client printed no line for flight commands, used
  its own wording for flight events and printed "Board" for "Board Shuttle". It now prints the 1987 DOS retail
  remake's lines, read from the player's `SPACE.EXE` (importer 1.10.0; older modules keep the Client's wording),
  and names the craft on Board ("Mount" for the horse and cart) with the imported transport name. A non-shuttle
  reentry is now its own event with the heat-shield lines.
- **2026-12-10, Ultima I DOS frame clicks.** The second click of a space frame followed the first after 168,000
  clocks, from an 86Box capture whose delay loops run about 4.5% fast. It now follows after 175,132 clocks, the
  front view's drawing time on the cycle-exact XT model.
- **2026-12-10, Ultima I DOS jump to light speed.** With the DOS pack the Client drew nothing new while the jump
  ran: for 15 to 31 seconds it kept showing the arrival sector's stars, the fuel already spent and the arrival
  sector, kept keys typed during the jump, and drew the reticle three pixels across. It now draws the jump as the
  1987 DOS retail remake does: the speed-up frames, the stars cleared before "Lightspeed!", 201 frames of
  growing streaks, 200 frames of the same paths erasing the streaks, and the slow-down, with the reticle erased
  from the streaks to the end; the fuel counter and the sector keep their values until the jump ends, keys typed
  meanwhile are dropped as `SPACE` empties the XT's keyboard buffer, and the reticle is a cross of two
  five-pixel lines. The Vitesse pack is unchanged.
- **2026-12-10, Ultima I DOS flight command pace.** With the DOS pack each flight key cost one poll, however long
  the 1987 DOS retail remake takes to carry it out, so at speed 8 the Client fired several times faster than an
  XT. The loop now waits, as on a 4.77 MHz XT with CGA, for each poll's speaker cues, the printing and scrolling
  of its message lines, a redrawn fuel counter and Fire's lasers, rounded to the timer ticks or retrace periods
  the program locks to; with Noise off the cues take no time. The jump's set-up before "Lightspeed!" now takes
  72.8 ms instead of 81, and the frame clicks and the jump's streak and warp frames follow the same model with
  a CGA card's wait states (1–7% longer). The Vitesse pack keeps its own pace.
- **2026-12-10, Ultima I DOS front-view pace without an alien ship.** With the DOS pack a front-view poll without
  an alien ship always took (11 - speed) CGA retrace periods, as 86Box showed. On the cycle-exact XT model, which
  runs slower than 86Box, the loop's pass (the star frame, the prompt cursor and DOS's key check) takes 47.9 to
  54.2 ms and often runs past three periods. The Client now times each pass by its star frame (stars erased,
  plotted and replaced; 0.87 ms less with Noise off) and takes one period more when it passes 50.06 ms, so a pass
  that replaces many stars runs (12 - speed) periods. With an alien ship it stays at (12 - speed). The Vitesse pack
  is unchanged.
- **2026-12-10, Ultima I DOS view change, docking and launch pace.** With the DOS pack V, docking and the launch
  held the flight only for their lines, and a key cost nothing to read. The 1987 DOS retail remake redraws the
  whole view after V (129 ms for the front view, 98 to 356 ms for the top view depending on the star, station,
  planet and ships), redraws its counters on docking (44 ms past the line), builds the chart and draws the home
  sector after the countdown (653 ms), and draws the prompt cursor a second time when a key is read (10.5 ms
  with DOS's read). The loop now waits for these as a 4.77 MHz XT with CGA and PC DOS 3.30 does (times from the
  cycle-exact model). The Vitesse pack is unchanged.

- **2026-12-09, Ultima I Vitesse chamber attacks.** With the Vitesse pack a weapon attack in Mondain's chamber
  had no sample. The Apple IIGS program plays its miss sample whenever the attack is aimed along Mondain's row
  or column, before the hit roll; the Vitesse pack now does the same.
- **2026-12-09, Ultima I Vitesse coffin sound.** With the Vitesse pack the coffin sample played when a creature
  sprang out of an opened coffin. The Apple IIGS program plays it when a coffin is searched and plays nothing
  on the ambush; the Vitesse pack now does the same.
- **2026-12-09, Ultima I Vitesse flight lines.** With the Vitesse pack the lift-off and drained-shield messages
  used the Client's own wording, and the countdown ended on "1". They now use the lines imported from the
  player's files, which the Apple IIGS program prints too, and the countdown ends "1.." as in that program.
- **2026-12-09, Ultima I chamber, time machine and ending layout.** The chamber view's frame covered the
  outermost pixels of the art, in both packs; it now sits one pixel outside, as for the outdoor map. With the DOS
  pack, the four time-machine panels, the defeat notice and the victory announcement listed their lines in the
  Client's message panel. They now appear as in the 1987 DOS retail remake: a black box with a blue outline over
  the outdoor map or the chamber, each line light cyan at its original text position, with the coloured gem marks
  under R, G, B and W. The ending now fills a 640 by 400 screen with the picture and the restart line at its
  original position, beside the sidebar instead of under it.
- **2026-12-09, Ultima I flight status with the DOS pack.** Flight showed a one-line readout. It now shows
  shields, fuel, experience and coin as the DOS remake does, shields and fuel in light red below 100. The
  countdown and a lift-off line stay in the message log in both packs, and with the DOS pack the death and
  resurrection notices follow the earlier lines instead of replacing them.

- **2026-12-09, Ultima I DOS lift-off and space death.** With the DOS pack the Client printed its own
  lift-off line and added its own shields-depleted line when a flight ended for lack of shields, and the death
  screen that followed labelled the zeroed counters Hits and Food. The 1987 DOS retail remake prints its own
  lift-off line, says nothing when its launch check finds no shields, prints a shield-drained line before the
  other shield deaths, and keeps its shield and fuel labels until resurrection ends. The DOS pack now does the
  same, with the two lines and the countdown separator read from the player's `SPACE.EXE`. Import the DOS files
  again (importer 1.8.0) to get the original lines; older modules keep the Client's wording. The Vitesse pack is
  unchanged.
- **2026-12-09, Ultima I DOS space frame clicks.** With the DOS pack, the Client sounded the two clicks of
  each front-view frame back to back. The original draws the view between them, about 35 ms on the IBM PC/XT
  (measured in an emulated XT running the 1987 DOS retail `SPACE.EXE`). The second click now follows that
  drawing time. No setting controls it.
- **2026-12-09, Ultima I DOS speaker pace on a real XT.** Importers 1.7.0 and 1.8.0 took the XT pace from
  86Box, which runs the speaker routines' delay loops faster than a real IBM PC/XT: byte loops at 25.5
  clocks per count against 27.69, word loops at 18 against 24, and the final interval before the port
  restore at the 8086 table's 29 or 43 clocks against 58 or 94. Every DOS cue therefore played
  higher and shorter than on the machine: bumps, refusals and failed spells by about a quarter, the
  other cues by about 8%. Importer 1.9.0 times every interval with a cycle-exact model of the 8088 with
  DRAM refresh (MartyPC), which reproduces six Zen timer measurements of a real 4.77 MHz PC within
  0.3%. Import the DOS files again to update older modules. No setting controls it.
- **2026-12-09, Ultima I DOS speaker pace.** The DOS pack timed the speaker routines' byte delay loops
  by the 8086 instruction table. Steps, hits, creature attacks, swings, spells, gunfire and space
  frames therefore played about a quarter shorter and higher than on the IBM PC/XT, the machine whose
  pace the DOS pack follows. Importer 1.7.0 times those loops at 25.5 clocks per count, measured on an
  emulated 4.77 MHz XT running the 1987 DOS retail programs. Refusals, bumps and failed spells were already at XT pace. Import the DOS
  files again to update older modules.
- **2026-12-09, Ultima I sound cues.** The Vitesse pack played its spell-failure sample for refused
  commands and its hit sample for chest traps, and a new sample cut off a hit that should follow the
  one before it. Refusals now use the refusal sample, a chest trap the explosion, and hits wait as in
  the Apple IIGS original. The DOS pack clicked in the top view of space, sounded only the first
  click of each front-view frame and gave the outdoor Magic Missile and Kill no magic cue before the
  shot. Top view is now silent, each frame clicks twice and both spells sound the magic cue first.
  Town people's steps, landed guard blows, alien shots that miss, the light-speed jump's frames,
  coffin ambushes, opened chests and doors, dungeon quest completions and prompt timeouts now sound
  in the packs whose originals play them.
- **2026-12-09, Ultima I DOS overlay presentation.** With the DOS pack, the Client drew the flight
  planet and star in CGA colours, the flight views and chamber on its own dark panel colour, the cockpit
  stars and reticle in its interface colours, and left the map showing when the character died. It now
  uses the colours of the 1987 DOS retail EGA program, a black background, white single-pixel stars and
  a three-pixel reticle, and the original's death skull over a cleared view (the skull needs a new
  import).
- **2026-12-09, Ultima I DOS castle colours.** The Client showed the imported DOS castle picture
  through the default EGA colours, giving a magenta sky and a green and red castle. The 1987 DOS retail
  title loads its own palette for that picture. Modules imported with the title resources now show the
  castle in the original grey, blue and green; older modules need a new import.
- **2026-12-08, Client symbol glyphs.** The Ultima I Client drew arrows and the minus sign in its
  prompts and buttons as empty boxes when the interface font lacked them. It now draws them from a
  system font that has them.
- **2026-12-08, Ultima I DOS speaker cues.** The DOS pack played the wrong speaker routine for four
  cues: refusals and the attribute prompt used a long low buzz, the chest trap used the refusal tone,
  and donations and the chamber Kill spell used the damage sweep. They now use the routines the 1987
  DOS retail programs select: a short tone for refusals, the damage sweep for the trap and the magic
  buzz for donations and Kill. Import the DOS files again to update older modules.
- **2026-12-05, Ultima I spaceflight inventory.** Ztats in flight showed only the flight summary.
  It now opens the character's inventory and attributes alongside the summary, and holds flight
  until all pages are acknowledged.
- **2026-12-05, Ultima I flight view at a berth.** Changing views while docked reported a fuel and
  shield refill without changing either counter. The Client now reports that the ship must leave
  the berth before changing views.
- **2026-12-21, Ultima II PC-9801 sleep.** With the PC-9801 presentation a sleeping player had to press a key for each
  lost turn. The turns now pass by themselves, with the original's letters and five redraws in each.
- **2026-12-05, Ultima I settlement command dispatch.** Shared commands such as Noise and
  Fire now resolve in the active settlement and spend a local turn. Their surface-only dispatch
  previously raised an error when issued in a town or castle.
- **2026-12-05, Ultima I dungeon resurrection.** A fatal dungeon turn now starts the
  resurrection sequence and returns the character to the overworld, matching the retail DOS flow.
- **2026-12-04, Ultima I roster bytes after a kill.** When a killing blow removes the final outdoor
  object, the inactive slot now retains the reduced hit-point word, matching the 1987 DOS retail save.
- **2026-12-03, Akalabeth surface Escape.** Escape at the overworld prompt closed the Client. It now
  follows the same unavailable-attack rule as A and leaves food and turn state intact.
- **2026-12-03, Akalabeth preview prompts.** Full-width messages could scroll the command history
  twice. Each occupied row now scrolls once, and wrapped combat prompts stay inside the command window.
  The keyboard arrows and confirm binding now operate the castle offer and combat choices.
- **2026-12-03, Akalabeth combat choices.** Inventory counts could spill below their weapon
  buttons. Each button now has room for both lines. The pause controls identify the stage
  of combat and display its available inputs.
- **2026-12-03, Akalabeth dungeon redraw.** A killed creature could disappear from the view while
  its attack result was still awaiting acknowledgment. The scene, camera and encounter label now
  hold through the player and monster pauses and refresh when the command prompt returns.
- **2026-12-02, module validation.** Checking a manifest containing invalid UTF-8 could abort with an unhandled
  exception. The module checker now reports invalid module JSON and exits with an error status.
