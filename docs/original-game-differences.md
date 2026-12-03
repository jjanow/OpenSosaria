# Differences from the original games

This log records implemented departures from each game's selected original edition. Entries give the edition, original
behavior, OpenSosaria behavior, and the setting and default for any optional change. See the [bug-fix log](bug-fixes.md)
for defects corrected in OpenSosaria or in its ports of the originals.

## Implemented differences

- **2026-12-02, Akalabeth castle preview.** The 1980 California Pacific Apple II castle audience
  uses a full-screen text conversation and single-key responses. The Client preview uses its own
  wording and keeps the name and current assignment above a separate reward panel and the response
  controls. It offers an on-screen name keyboard and clickable responses with gamepad focus,
  alongside the retail keyboard responses. Knighthood shows the suggested difficulty and returns
  to the overworld on acknowledgment.
- **2026-12-02, Akalabeth shop preview.** The 1980 California Pacific Apple II opening and town shops
  use a text screen with a scrolling purchase prompt and a brief farewell. The Client preview uses
  selectable offer rows with separate columns for gold cost, lot size, damage and quantity owned.
  It shows the latest result beneath the offers and returns directly to the overworld on leaving.
  Both shops accept item shortcuts, keyboard and gamepad focus, and mouse selection.
- **2026-12-02, Akalabeth statistics preview.** The 1980 California Pacific Apple II program reuses
  the shop text screen and dismisses it with an input line ending in Return. The Client preview
  uses separate attribute and inventory panels above the same item reference. A single Return
  control accepts Enter, a click or gamepad confirm. This presentation applies to statistics
  on the overworld and in dungeons.
- **2026-12-02, Akalabeth overworld preview.** The 1980 California Pacific Apple II program draws sparse
  line symbols and keeps recent command text beside the status strip. The Client preview uses labeled
  terrain tiles, a highlighted player tile, clickable commands and a panel for the latest command result.
  The strip stays blank until the first status update and shows food, hit points and gold in order.
- **2026-12-02, Akalabeth dungeon preview.** The 1980 California Pacific Apple II program shows a
  wireframe dungeon with individual creature drawings and a scrolling keyboard prompt. The Client
  preview uses colored wireframe geometry, geometric creature markers with the nearest encounter
  labeled, and a panel for the latest command and monster feedback. It shows the current scene
  beside clickable commands, combat choices and pause acknowledgments. The original refreshes its
  scene after the monster turn. The preview also accepts keyboard and gamepad commands and keeps
  attack results visible at the next command prompt. These choices apply in the title preview.
- **2026-12-02, Akalabeth character preview.** The 1980 California Pacific Apple II program
  adds the class prompt below the roll prompt. The Client keeps the attributes together in a panel,
  with labeled options for the current prompt beneath it. Y keeps the roll, N rerolls, and
  F or M selects the class. Arrow keys and Enter operate the focused option, Escape closes the
  preview, and the options support mouse and gamepad. These choices apply in the title preview.
- **2026-12-02, Akalabeth outdoor attack.** The 1980 California Pacific Apple II program treats outdoor
  attack as an idle turn and consumes one food. OpenSosaria follows the playbook and makes attack
  unavailable on the surface, including the original Escape alias. The rule is always active.
- **2026-12-02, Akalabeth title preview.** The 1980 California Pacific Apple II title and startup prompts use
  the machine's character generator and keyboard. The Client preview uses a system monospace font in
  the same text grid and adds mouse and gamepad controls, including a numeric keypad. Wipe timing uses
  the reference boot's column timing with evenly spaced writes within each column. These choices apply in
  the title preview.
