# Changelog

All versions of the Claude Usage Widget, newest at the top. Version numbers
are major.minor.patch: patch for a fix, minor for a new feature, major for a
change that breaks how it was used.

## 1.0.0 (2026-11-25)

First version with a version number.

- Shows on the taskbar, next to the clock, how much of the Claude usage
  limits is used: the 5-hour session, the week and, on plans that have one,
  the separate weekly limit for Fable. A click opens a panel with bars and
  reset times.
- More accounts: menu Accounts (add, log in again, rename, remove), arrows
  in the panel to switch, and the account's name on the taskbar when there
  is more than one. Each extra account has a Claude Code folder of its own
  under %LOCALAPPDATA%\ClaudeUsageWidget\accounts.
- Follows a new login or logout of the main account within about 5 seconds.
- Compact form (the Claude star with a ring per limit) when the taskbar is
  full, or always with "Always compact".
- Stays visible while the Start menu is open, and hides while a program runs
  in full screen.
- Renews an expired login with claude.exe (Claude Haiku 5.5 by default; the
  model can be chosen in the menu).
- Starts with Windows; a Claude Code SessionStart hook starts it again after
  "Exit".
- The version is shown at the bottom of the menu, in the file properties of
  ClaudeUsage.exe and in the name of the zip.
