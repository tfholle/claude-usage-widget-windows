<p align="center">
  <img src="docs/images/social-preview.png" alt="Claude Usage Widget for Windows: the panel with the 5-hour and weekly limits, and the widget on the taskbar" width="820">
</p>

<p align="center">
  <a href="https://github.com/tfholle/claude-usage-widget-windows/releases/latest"><img src="https://img.shields.io/github/v/release/tfholle/claude-usage-widget-windows?label=download" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 and 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green" alt="MIT license"></a>
</p>

# Claude Usage Widget for Windows

A small widget on the Windows taskbar that shows how much of your Claude
usage limits you have used: the 5-hour session, the week and, on plans that
have one, the separate weekly limit for Fable. Click it for bars and reset
times.

**[Download the latest version](https://github.com/tfholle/claude-usage-widget-windows/releases/latest)**

![The widget on the taskbar, with its panel open](docs/images/widget-panel.png)

## Features

- **Always in view.** It sits on the taskbar next to the clock, for example
  `0% · W 23%`. It stays visible while the Start menu is open and hides
  while a program runs in full screen.
- **Details on a click.** The panel shows a bar per limit, when each limit
  resets, your plan and the e-mail address of the account.
- **Fable limit.** On plans with a separate weekly limit for Fable, the
  widget shows that one too.
- **More accounts.** Add accounts in the menu and switch between them with
  the arrows in the panel, for example a work and a personal account.
- **Compact form.** When the taskbar is full, it shrinks to the Claude star
  with a ring per limit.
- **Keeps your login fresh.** When the Claude Code login has expired, the
  widget has Claude Code renew it. This costs a very small part of your
  limit, and you can switch it off.
- **Starts by itself.** With Windows, and again with your next Claude Code
  session if you closed it.
- **No ready-made program.** The zip holds the source code. The installer
  builds the widget on your own computer with the C# compiler that comes
  with Windows, and downloads nothing.

## Requirements

- Windows 11, or Windows 10 version 1903 or later (both include .NET
  Framework 4.8).
- A paid Claude subscription. Tested with Pro; Max should also work.
- Claude Code, logged in with that subscription: the terminal version or
  the Claude Code extension for VS Code.

## Install

1. Open the [latest release](https://github.com/tfholle/claude-usage-widget-windows/releases/latest)
   and download `ClaudeUsageWidget-v<version>.zip` under **Assets**. Skip
   "Source code": that is a copy of this repository, not the installer.
2. Right-click the zip and choose **Properties**. If you see **Unblock**,
   tick it and click **OK**. Then right-click the zip again and choose
   **Extract All**.
3. Double-click `install.cmd` in the extracted folder. A window shows what
   happens. When it says "Installation finished", press a key.

The widget now appears on the taskbar. It installs for your Windows user
only, in `%LOCALAPPDATA%\ClaudeUsageWidget`, and needs no administrator
rights.

The zip also contains short guides with pictures, in English and Dutch
(`Claude_Usage_Widget_Guide.docx` and `Claude_Usage_Widget_Handleiding.docx`).
Every message of the widget and what to do about it is in the extended
guide: [EXTENDED_README.txt](EXTENDED_README.txt) (Dutch:
[EXTENDED_README_NL.txt](EXTENDED_README_NL.txt)).

## Use

- **Left-click** the widget to open the panel with bars and reset times.
- **Right-click** the widget, or click the gear in the panel, for the menu:
  refresh, accounts, compact form, start with Windows and more. The grey
  line at the bottom of the menu shows the version.
- **Drag** the widget to move it. Use the menu **Position** to keep a place.

## Your data

The widget reads the login that Claude Code keeps on your computer
(`%USERPROFILE%\.claude\.credentials.json`) and sends it only to
`api.anthropic.com`, to ask for your usage. It does not store, log or
change that login. Its own settings are in the registry, under
`HKEY_CURRENT_USER\Software\ClaudeUsageWidget`. The full list is under
"What the widget does with your data" in [EXTENDED_README.txt](EXTENDED_README.txt).

## Uninstall

Type `%LOCALAPPDATA%\ClaudeUsageWidget` in the address bar of File Explorer,
press Enter and double-click **Uninstall Claude Usage Widget**. Claude Code
and its own login stay as they are.

## Good to know

- This is an unofficial project. It is not made or endorsed by Anthropic.
  Claude is a trademark of Anthropic.
- The numbers come from `https://api.anthropic.com/api/oauth/usage`, which
  Anthropic does not document. It can change or stop working without
  notice.
- The widget uses your own Claude Code login, on your own computer, only to
  read your own usage. Anthropic's rules for subscription logins are on
  [Legal and compliance](https://code.claude.com/docs/en/legal-and-compliance);
  check that they fit how you use it.

## Feedback

Found a bug or have an idea? [Open an issue](https://github.com/tfholle/claude-usage-widget-windows/issues).
Mention the version (bottom of the menu) and the message in the panel.
Never paste the contents of `.credentials.json` or any token: that is your
login.

This repository does not accept pull requests. Under the license you are
free to change your own copy.

## Releasing a new version

For the maintainer.

1. Make the change and test it.
2. Raise the version in `ClaudeUsage.cs` (`AppInfo.Version`): 1.0.1 for a
   fix, 1.1.0 for a new feature, 2.0.0 for a change that breaks how it was
   used.
3. Add a section for that version at the top of `CHANGELOG.md`.
4. Make the zip. In PowerShell, in this folder:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\release.ps1
   ```

   It builds once to check the code and writes
   `dist\ClaudeUsageWidget-v<version>.zip`.
5. Commit, tag and push (replace 1.1.0 with the new version):

   ```powershell
   git add -A
   git commit -m "Version 1.1.0"
   git tag v1.1.0
   git push origin main --tags
   ```

6. On GitHub: Releases > Draft a new release, choose the tag, paste the
   section from `CHANGELOG.md`, attach the zip from `dist`, and click
   Publish release.

## Files

| File | What it is |
| --- | --- |
| `ClaudeUsage.cs` | The source code of the widget (C#). |
| `build.ps1` | Builds `ClaudeUsage.exe` with the compiler that ships with Windows. |
| `install.cmd`, `install.ps1` | Install the widget and connect it to Claude Code. |
| `uninstall.cmd`, `uninstall.ps1` | Remove it again. |
| `release.ps1` | Makes the zip to share, with the version in its name. |
| `CHANGELOG.md` | What changed in each version. |
| `LICENSE` | The MIT license. |
| `*.docx`, `EXTENDED_README*.txt` | The guides (English and Dutch). |
| `docs/images` | The pictures on this page. |

`ClaudeUsage.exe` and the `dist` folder are not kept in git: `build.ps1` and
`release.ps1` make them.

## License

[MIT](LICENSE) © 2026 tfholle
