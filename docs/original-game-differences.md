# Differences from the original games

This log records implemented departures from each game's selected original edition. Entries give the edition, original
behavior, OpenSosaria behavior, and the setting and default for any optional change. See the [bug-fix log](bug-fixes.md)
for defects corrected in OpenSosaria or in its ports of the originals.

## Implemented differences

- **2026-12-02, Akalabeth outdoor attack.** The 1980 California Pacific Apple II program treats outdoor
  attack as an idle turn and consumes one food. OpenSosaria follows the playbook and makes attack
  unavailable on the surface, including the original Escape alias. The rule is always active.
