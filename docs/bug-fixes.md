# Bug fixes

This log records defects fixed in OpenSosaria and bugs from the original games that OpenSosaria fixes. For a fix to an
original game, record the affected edition, how to encounter the bug, the corrected behavior, and any setting that controls
the fix. See also [differences from the original games](original-game-differences.md).

## Original-game fixes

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
