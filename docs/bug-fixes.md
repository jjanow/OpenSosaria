# Bug fixes

This log records defects fixed in OpenSosaria and bugs from the original games that OpenSosaria fixes. For a fix to an
original game, record the affected edition, how to encounter the bug, the corrected behavior, and any setting that controls
the fix. See also [differences from the original games](original-game-differences.md).

## Original-game fixes

None recorded yet.

## OpenSosaria fixes

- **2026-12-02, module validation.** Checking a manifest containing invalid UTF-8 could abort with an unhandled
  exception. The module checker now reports invalid module JSON and exits with an error status.
