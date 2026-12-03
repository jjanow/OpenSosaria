# Differences from the original games

This log records implemented departures from each game's selected original edition. Entries give the edition, original
behavior, OpenSosaria behavior, and the setting and default for any optional change. See the [bug-fix log](bug-fixes.md)
for defects corrected in OpenSosaria or in its ports of the originals.

## Implemented differences

- **2026-12-02, Akalabeth castle preview.** The 1980 California Pacific Apple II castle audience
  uses a full-screen text conversation and single-key responses. The Client preview uses its own
  wording, displays the character's name at knighthood and places the assignment above a separate
  reward panel and the response controls. It offers an on-screen name keyboard and clickable responses with gamepad focus,
  alongside the retail keyboard responses. Keyboard navigation and confirmation work at the offer.
  Knighthood shows the suggested difficulty and returns
  to the overworld on acknowledgment.
- **2026-12-02, Akalabeth shop preview.** The 1980 California Pacific Apple II opening and town shops
  use a text screen with a scrolling purchase prompt and a brief farewell. The Client preview uses
  selectable offer rows with separate columns for gold cost, lot size, damage and quantity owned.
  It keeps the visit's responses beneath the offers, with paging controls to read earlier entries.
  Leaving replaces the control hints with a brief Client farewell before the overworld returns.
  Both shops accept item shortcuts, keyboard and gamepad focus, and mouse selection.
- **2026-12-02, Akalabeth statistics preview.** The 1980 California Pacific Apple II program reuses
  the shop text screen and dismisses it with an input line ending in Return. The Client preview
  uses separate attribute and inventory panels above the same item reference and an optional reply
  field above the Return control. The Return control accepts Enter, a click or gamepad confirm. This presentation applies to statistics
  on the overworld and in dungeons.
- **2026-12-03, Akalabeth overworld preview.** The Client uses the 1980 California Pacific Apple II
  terrain and player drawings from a fresh import and places the command buttons below its mixed-mode
  display. It uses a system monospace font in the four command rows and the status strip. Earlier
  imports display labeled terrain tiles and Client HUD text until reimported.
- **2026-12-03, Akalabeth dungeon preview.** The 1980 California Pacific Apple II program shows a
  wireframe dungeon with individual creature drawings and a scrolling keyboard prompt. The Client
  adds a header with the floor, coordinates and facing, uses a system font for the HUD, and summarizes
  combat results in the command history beside the status strip. Choice prompts wrap in the command history.
  Clickable command, combat and acknowledgment controls sit
  beneath it alongside keyboard and gamepad support. Earlier imports use the preview wireframe
  until reimported.
- **2026-12-02, Akalabeth character preview.** The 1980 California Pacific Apple II program
  adds the class prompt below the roll prompt. The Client keeps the attributes together in a panel,
  with labeled options beneath it and the answered roll question during class selection. Y keeps the
  roll, N rerolls, and F or M selects the class. Arrow keys and Enter operate the focused option, Escape closes the
  preview, and the options support mouse and gamepad. These choices apply in the title preview.
- **2026-12-03, Akalabeth restart preview.** The 1980 California Pacific Apple II program uses
  the text rows below the last scene for its memorial and Escape returns to the lucky-number
  prompt. The Client keeps the last scene and puts the cause and character name in the space below it.
  It uses a generic adventurer label for an empty or overlong name and places a restart control below
  the memorial. Escape, Enter, mouse selection and gamepad confirm return
  to the lucky-number prompt in the preview.
- **2026-12-02, Akalabeth outdoor attack.** The 1980 California Pacific Apple II program treats outdoor
  attack as an idle turn and consumes one food. OpenSosaria follows the playbook and makes attack
  unavailable on the surface, including the original Escape alias. The rule is always active.
- **2026-12-02, Akalabeth title preview.** The 1980 California Pacific Apple II title and startup prompts use
  the machine's character generator and keyboard. The Client preview uses a system monospace font and a flashing
  block cursor that becomes visible on field entry, typing and erasing. It adds mouse and gamepad controls,
  including a numeric keypad. Wipe timing uses
  the reference boot's column timing with evenly spaced writes within each column. These choices apply in
  the title preview.
