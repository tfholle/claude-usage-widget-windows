CLAUDE USAGE WIDGET FOR WINDOWS - EXTENDED GUIDE
================================================
This is the extended guide: background, all messages and what to do when
something goes wrong. For a short illustrated guide, see
Claude_Usage_Widget_Guide.docx. (Nederlands: Claude_Usage_Widget_
Handleiding.docx, en EXTENDED_README_NL.txt voor deze uitgebreide uitleg.)

This widget shows on the taskbar how much of your Claude usage limits you
have used: the 5-hour session limit, the weekly limit and, on plans that
have one, the separate weekly limit for Fable. Click it for a panel with
progress bars and reset times.

It is always there:
  - It starts with Windows and stays on, also while you do not use
    Claude. The limits belong to your account, not to one conversation:
    every Claude Code session, chat and app on any device counts towards
    the same 5-hour and weekly limit.
  - If you closed it (menu "Exit"), it starts again with your next Claude
    Code session.
  - Prefer it only while you use Claude? Switch on "Only while Claude
    runs" in its menu, or switch off "Start with Windows".

The widget uses the Claude account that is logged in to Claude Code on
this computer. You can add more accounts and switch between them with the
arrows in the panel (see "More accounts"). Its settings are in its menu
(right-click the widget, or the gear in its panel).


QUICK START
-----------
If you already use Claude Code (in a terminal or in VS Code) with a paid
Claude subscription:
  1. Unblock and unzip the zip (step 1 below).
  2. Open the unzipped folder in File Explorer and double-click
     install.cmd. A black window shows what happens. When it says
     "Installation finished", press a key to close it.
  3. The widget now appears on the taskbar, next to the icons by the
     clock, and from now on it starts with Windows.
The steps below explain each part; the Word guide walks you through it
with pictures. If something goes wrong, see "If it does not work" further
down.


CONTENTS OF THE ZIP
-------------------
  Claude_Usage_Widget_Guide.docx
                          Short illustrated guide (English).
  Claude_Usage_Widget_Handleiding.docx
                          Short illustrated guide (Dutch).
  EXTENDED_README.txt     This extended guide (English).
  EXTENDED_README_NL.txt  This extended guide in Dutch.
  ClaudeUsage.cs          The source code of the widget (C#).
  build.ps1               Turns the source code into the widget program
                          (ClaudeUsage.exe), with the C# compiler that
                          ships with Windows. Nothing is downloaded.
  install.cmd             Double-click this to install the widget. It
                          runs install.ps1 for you (see step 4).
  install.ps1             Builds and installs the widget and connects it
                          to Claude Code.
  uninstall.cmd           Double-click this to remove the widget again.
                          It runs uninstall.ps1 for you.
  uninstall.ps1           Removes everything again.
  LICENSE                 The license (MIT): what you may do with the
                          widget.

The zip holds no ready-made program on purpose: install.ps1 builds it on
your own computer from the source code, which anyone can read.

The zip is called ClaudeUsageWidget-v<version>.zip, for example
ClaudeUsageWidget-v1.0.0.zip: the number is the version of the widget.
The version you have installed is at the bottom of the widget's menu.


REQUIREMENTS
------------
1. Windows 11, or Windows 10 version 1903 or later.
   (The widget needs .NET Framework 4.8, which those versions include.)

2. A paid Claude subscription. Tested with Pro. Max should also work.
   Ultra, Team and Enterprise have not been tested. An API key or
   Console account has no 5-hour or weekly limit, so there is nothing to
   show.

3. Claude Code, logged in with that subscription: either the terminal
   version (the command-line program "claude") or the Claude Code
   extension for VS Code. Both keep the login in the same file on your
   computer, and the widget reads it from there. The Claude desktop app
   on its own has not been tested.


STEP 1: UNBLOCK AND UNZIP
-------------------------
Where: File Explorer.

1. Right-click the zip and choose "Properties".
2. If "Unblock" is shown at the bottom, tick it and click "OK".
   Why: Windows marks downloaded files. Without this step Windows may
   ask "Do you want to run this file?" when you double-click install.cmd
   (choose "Run"), or show "Windows protected your PC" (choose "More
   info" and then "Run anyway").
3. Right-click the zip, choose "Extract All" and extract to a folder of
   your choice, for example your Downloads folder. It does not matter
   where: the install script copies the widget to a fixed location
   itself (see "Where everything is stored" below).


STEP 2: CLAUDE CODE (IF NOT INSTALLED YET)
------------------------------------------
Do you use Claude in VS Code, and are you logged in there? Then skip
steps 2 and 3: the widget uses the claude.exe that comes with the VS
Code extension.

Otherwise you need the terminal version. Where: PowerShell (Start menu,
type "PowerShell"). First check whether it is already there:

    claude --version

If you see a version number, go to step 3. If you see "not recognized",
install it with Anthropic's official installer:

    irm https://claude.ai/install.ps1 | iex

Then close PowerShell, open a new window and check again with
"claude --version". Source: https://code.claude.com/docs/en/setup

Still "not recognized"? Then Windows does not yet know the folder in
which claude.exe was installed (that list of folders is called PATH).
Follow "Fix your PATH" on
https://code.claude.com/docs/en/troubleshoot-install

Installed Claude Code with npm (npm install -g ...)? Then there is no
claude.exe, only "claude.cmd". The widget will show your usage, but
cannot renew your login by itself (see "Automatic login renewal").
Install the version above, or use Claude in VS Code.

If you are not allowed to install software on this computer (a work
laptop, for example), ask your IT department first.


STEP 3: LOG IN
--------------
Where: PowerShell. (VS Code users who are logged in there can skip this
step.)

    claude auth login

A browser window opens. Log in with the Claude account whose usage you
want to see. Then check:

    claude auth status

You should see "loggedIn": true, with your plan under
"subscriptionType".


STEP 4: INSTALL THE WIDGET
--------------------------
1. Open the folder from step 1 in File Explorer (the folder with
   install.cmd in it).
2. Double-click install.cmd. Windows hides the end of file names, so
   you see two files called "install": take the one of type "Windows
   Command Script" (Dutch Windows: "Windows-opdrachtscript"). The other
   one only opens in Notepad. A black window opens and shows what
   happens. When it says "Installation finished", press a key to close
   it.

Why a .cmd file: double-clicking a PowerShell script (.ps1) only opens
it in Notepad. install.cmd starts install.ps1 with the option
"-ExecutionPolicy Bypass": by default Windows does not run PowerShell
scripts, and this option allows it for this one run only. It does not
change any setting. On a work laptop this may not be allowed; check
with your IT department.

You can also do the same by hand: click in the address bar of the
folder, type powershell, press Enter, and in the PowerShell window run:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1

What the script does:
  1. It builds ClaudeUsage.exe from the source code (build.ps1).
  2. It puts the widget in:
         %LOCALAPPDATA%\ClaudeUsageWidget\ClaudeUsage.exe
  3. It adds a "SessionStart hook" to your Claude Code settings:
         %USERPROFILE%\.claude\settings.json
     That is an entry telling Claude Code: whenever a session starts,
     also start the widget (if it is not running already). The script
     first makes a backup (settings.json.bak-date-time). If the hook is
     already there, it changes nothing.
  4. It puts an uninstaller next to the widget:
         %LOCALAPPDATA%\ClaudeUsageWidget\Uninstall Claude Usage Widget.cmd
     Double-click it whenever you want to remove the widget, also when
     you have deleted the downloaded folder.
  5. It lets the widget start with Windows (a per-user entry; no
     administrator rights needed) and starts it right away.
  6. It says which Claude Code it found, for example
     "Claude Code found: the Claude Code extension for VS Code".

Expected last line: "Done. The widget is on the taskbar and starts with
Windows from now on."

Yellow lines starting with "WARNING" mean: the widget is installed, but
something still needs doing. You do not have to run the script again
afterwards. The possible warnings:
  "Claude Code was not found. ..."
      Do step 2.
  "Claude Code was found as ..., but not as claude.exe. ..."
      Claude Code was installed with npm; see the end of step 2.
  "Claude Code is not logged in on this computer yet. ..."
      Do step 3, or log in to Claude in VS Code.

Red text means the script stopped. Your settings.json has then not been
changed. See "If it does not work".


STEP 5: USE IT
--------------
The widget is on the taskbar, to the left of the icons next to the
clock: "* 14% . W 26%" (5-hour session and week). On plans with a
separate weekly limit for Fable it also shows that one: "* 14% . W 26%
. F 11%".

  - Left click: panel with a bar per limit, the reset times, a refresh
    button and a gear button (options). Close it with Esc or by
    clicking elsewhere. Without an active 5-hour window it says "Starts
    with your next message": the 5-hour window starts with your first
    message. Without a separate Fable limit it says "Fable: no separate
    weekly limit on this plan".
  - Right click on the widget, or the gear in the panel: the menu.
      Refresh now                Fetch the numbers now.
      Accounts >                 See "More accounts" below.
      Start with Windows         On after installing.
      Only while Claude runs     Off by default. On: the widget closes
                                 itself (within about 20 seconds) when
                                 the Claude app, Claude Code and VS Code
                                 are all closed.
      Always compact             Off by default. On: always the small
                                 square (see "Full taskbar" below),
                                 also at a place of your own.
      Position >                 See "Position" below.
      Login renewal >            See "Automatic login renewal".
      Claude Usage Widget x.y.z  Grey: the version of the widget.
      Exit                       Close the widget until the next start
                                 of Windows or Claude Code session.
  - Position: by default the widget sits just left of the "^" button
    (show hidden icons) and follows the system tray (the icons next to
    the clock) when icons appear or disappear, so it never covers the
    "^" button. You can drag it anywhere; that is for now only. To keep
    a place, use the menu Position >
      Next to the clock (default)  Back to the default place.
      Saved position               Go to your saved place (grey when
                                   none is saved yet).
      Save current position        This place becomes the saved place.
    The choice you make here is where the widget appears after a
    restart. Dragging it back close to the "^" button lets it follow
    the tray again for now. If the tray later grows underneath the
    widget, it moves aside.
  - The bar turns orange from 75% and red from 90%.
  - Full taskbar: when the taskbar buttons leave too little room next
    to the tray, the widget becomes a small square, about the size of a
    taskbar button: the Claude star with a ring for each limit around
    it, filled as far as that limit is used. Outside is the 5-hour
    session, then the week, and inside those Fable (when your plan has
    a separate Fable limit). The rings use the same colours as the bars.
    Point at the square to see the percentages, or click it for the
    panel. When there is enough room again, the widget goes back to
    normal. This only happens next to the clock, not at a saved
    position of your own. Prefer the square all the time? Tick "Always
    compact" in the menu.
  - The star turns grey when the last update failed. Open the panel to
    see why. The percentages then still show the last data that did
    arrive (see "Showing data from" under "Messages at the bottom of the
    panel").
  - Full screen: while a program runs in full screen (a video, a
    presentation, a game), the widget hides, just like the taskbar, and
    comes back afterwards.
  - The widget belongs to the taskbar (Windows treats the taskbar as its
    owner), so the taskbar cannot cover it, also not while the Start
    menu or Search is open: Windows then lifts the taskbar above the
    Start menu and takes the widget along. If Windows restarts the
    taskbar (for example after Explorer crashed), the widget stays open,
    links itself to the new taskbar and is back next to the tray within
    a few seconds (measured with an earlier version: 4 seconds, while
    the tray rebuilt itself).
  - The widget refreshes every 5 minutes, and also about 30 seconds
    after a limit resets. After "No connection" it tries again after
    1 minute. This check is not a message to Claude, so it does not use
    any of your limits.
  - It uses little of the computer: about 0.3% of one processor core
    and about 40 MB of its own memory (measured over one minute while
    idle, on a laptop with 24 logical processors).


MORE ACCOUNTS
-------------
Do you use more than one Claude account, for example one for work and
one of your own? The widget can show each of them, one at a time.

  - The main account is the one Claude Code is logged in with on this
    computer (step 3). The widget calls it "Main".
  - To add an account: right-click the widget (or click the gear in the
    panel), choose Accounts > Add account... and type a short name, for
    example C2 or Work. A black window opens with Claude Code's own
    login ("claude auth login"), which opens your browser. Log in there
    with the other account. Is the browser still logged in to claude.ai
    with your main account? Then switch accounts there first. As soon as
    the login is done, the widget shows the new account.
  - To switch: click the arrows < > at the top of the panel, press the
    left or right arrow key while the panel is open, or choose the
    account under Accounts in the menu. The widget remembers which
    account it showed, also after a restart.
  - With more than one account, the widget shows the account's name on
    the taskbar: "C2 * 14% . W 26%". The panel shows its name and e-mail
    address. With one account the panel shows only the e-mail address,
    so you can see which login the widget uses.
  - Accounts > Rename... changes the name the widget shows (also for
    Main). Accounts > Log in again... runs the login for the account
    shown, for example when its login has ended. Accounts > Remove...
    takes an extra account out of the widget (not available for Main).
  - How it works: each extra account gets a Claude Code settings folder
    of its own:
        %LOCALAPPDATA%\ClaudeUsageWidget\accounts\<name>
    Claude Code keeps that account's login there. Claude Code's
    documentation describes this as the way to use several accounts: a
    settings folder per account, chosen with the environment variable
    CLAUDE_CONFIG_DIR (https://code.claude.com/docs/en/authentication).
    The widget never copies a login from one folder to another. Your
    normal Claude Code keeps using the main account.
  - The widget only fetches the usage of the account it shows. Another
    account is fetched as soon as you switch to it. Its login is renewed
    the same way as the main one (see "Automatic login renewal"), but
    only while that account is shown.
  - A login ends after a while; using it does not extend it (Claude
    Code documentation). The panel then says so. Choose Accounts > Log
    in again... for that account.
  - Removing an account deletes its folder, with its login, on this
    computer only. The account itself, and its logins on other
    computers, stay as they are.
  - The Claude desktop app has a login of its own, which the widget does
    not read. Logging in or out in the desktop app does not change what
    the widget shows. Logging in or out in PowerShell ("claude auth
    login", "claude auth logout") changes the main account; the widget
    follows within about 5 seconds.


IF IT DOES NOT WORK
-------------------
The widget is not on the taskbar:
  1. Is a program in full screen (a video, a presentation, a remote
     desktop window)? Then the widget hides on purpose, like the
     taskbar.
  2. Start it by hand: press Windows key + R, paste
         %LOCALAPPDATA%\ClaudeUsageWidget\ClaudeUsage.exe
     and press Enter.
  3. Does it appear now, but not after starting Windows? Right-click it
     and check that "Start with Windows" is ticked. Also check Task
     Manager > Startup apps: "ClaudeUsage" should be "Enabled".
  4. Does it not come back with a new Claude Code session after "Exit"?
     Double-click install.cmd again (step 4). In Claude Code, type
     /hooks to see whether the hook is listed under "SessionStart".
  5. Does Windows block it ("Windows protected your PC", or a message
     from your virus scanner)? Then ask your IT department.

The widget shows a message instead of percentages: see "Messages at the
bottom of the panel" below.

Still stuck? Send the person who gave you the widget a screenshot of the
panel (left-click the widget), the version (bottom of the menu) and the
file
    %LOCALAPPDATA%\ClaudeUsageWidget\renew.log
That file never contains your login token.


WHERE EVERYTHING IS STORED
--------------------------
The widget works in every folder and project in which you use Claude
Code. The hook is stored in your personal Claude Code settings, which
apply to all sessions on this computer, not in a project folder.

  What                     Where                                    Note
  -----------------------  ---------------------------------------  ------------------------------
  Downloaded zip and       Anywhere (for example Downloads)         Not needed after installing.
  unzipped folder
  The widget program       %LOCALAPPDATA%\ClaudeUsageWidget\        Do NOT move or delete: the
                           ClaudeUsage.exe                          hook points to this file.
  The uninstaller          %LOCALAPPDATA%\ClaudeUsageWidget\        Double-click to remove the
                           Uninstall Claude Usage Widget.cmd        widget (with uninstall.ps1).
  Log of login renewals    %LOCALAPPDATA%\ClaudeUsageWidget\
                           renew.log
  Extra accounts           %LOCALAPPDATA%\ClaudeUsageWidget\        A folder per account, with its
                           accounts\<name>                          login. Removed on uninstall.
  The hook                %USERPROFILE%\.claude\settings.json      Applies to every folder.
  Position and settings    Registry (the Windows settings           Saved position, renewal
                           database): HKEY_CURRENT_USER\            model, the account shown,
                           Software\ClaudeUsageWidget               account names and the
                                                                    options of the menu.
  Start with Windows       Registry: HKEY_CURRENT_USER\Software\    Switch off in the menu or in
                           Microsoft\Windows\CurrentVersion\Run     Task Manager > Startup apps.

%LOCALAPPDATA% is usually C:\Users\<your name>\AppData\Local and
%USERPROFILE% is C:\Users\<your name>. To open a folder: type the path,
for example %LOCALAPPDATA%\ClaudeUsageWidget, in the address bar of File
Explorer and press Enter.

Exceptions in which a Claude Code session does not start the widget
(this only matters after "Exit"; normally it starts with Windows):
  - A project that switches off all hooks in its own settings
    ("disableAllHooks" in .claude\settings.json in that project).
  - A work computer where IT only allows hooks from managed settings.
  - If you use the environment variable CLAUDE_CONFIG_DIR, Claude Code
    uses a different settings folder. install.ps1 uses the folder that
    is set while it runs.


AUTOMATIC LOGIN RENEWAL
-----------------------
Claude Code stays logged in with a login token: a key that is valid for
a short time only (8 hours in testing). Claude Code renews it itself
whenever you use it. If the token expires while you are not using
Claude, the widget has it renewed:

  - The widget starts claude.exe invisibly with a minimal message
    ("Reply with the single word ok."), by default using the model
    Claude Haiku 5.5 at effort "low" (the least thinking), without
    tools, plugins or hooks. Claude Code then renews its own token.
  - The model can be changed in the menu, Login renewal >
      Claude Haiku 5.5 (default)
      Newest Haiku (follows new versions)   Claude Code's alias "haiku",
                                            which always points to the
                                            newest Haiku.
      Other model...                        Type a model name, for
                                            example a future cheaper
                                            model. Only letters, digits
                                            and . - _ [ ] are accepted.
    If a model you chose does not renew the login (for example a name
    with a typo), the widget tries once more with Claude Haiku 5.5 at
    the same moment. renew.log then shows "Retrying with
    claude-haiku-5-5".
  - It uses the terminal version of claude.exe if there is one, and
    otherwise the claude.exe that comes with the Claude Code extension
    for VS Code (the newest version installed).
  - This uses a very small part of your usage limit: about 945 tokens
    (units of text) per renewal in testing, taking 3 to 4 seconds. It
    only happens when the token has expired (so about once every 8
    hours) or the server refuses it, and at most once every 30 minutes.
    Because the widget now runs all day, this also happens on days you
    do not use Claude: at most about 3 times a day, so about 2,800
    tokens a day.
  - It also works when your 5-hour or weekly limit is full. Claude
    Code renews the login before it sends the message, so it does not
    matter that the message itself is then refused. renew.log then shows
    two lines: "FAILED ...: You've hit your 5-hour limit" and
    "OK ...: login renewed, although the request itself was refused".
    (Checked in the program code of Claude Code 2.1.326 and tested with
    a stand-in for claude.exe; not yet seen with a real full limit.)
  - After a successful renewal the bottom of the panel shows
    "login renewed hh:mm".
  - Every attempt is logged (without the token) in:
        %LOCALAPPDATA%\ClaudeUsageWidget\renew.log
  - To switch it off: right-click the widget (or click the gear in the
    panel), choose Login renewal and untick "Auto-renew login".


MESSAGES AT THE BOTTOM OF THE PANEL
-----------------------------------
For an extra account (see "More accounts") the messages say "choose
Accounts > Log in again" where they say "run 'claude auth login'" for
the main account. Do that instead of step 3.

"... Showing data from hh:mm."
    Added to any of the messages below when an update failed but an
    earlier one succeeded: the bars and percentages are from hh:mm, not
    from now. The star on the taskbar is grey as long as this lasts.

"Login expired: run 'claude auth login'"
    The token has expired and automatic renewal is switched off. Switch
    it on in the menu, or log in again (step 3) and click the refresh
    button in the panel. The same message appears when the server
    refuses access outright (HTTP 403); then only logging in again
    helps.

"Login expired, auto-renew failed (...)"
    Automatic renewal failed; the reason is between the brackets.
      "OAuth token revoked": your login was withdrawn; log in again
      (step 3).
      "claude.exe not found": do step 2, or install the Claude Code
      extension in VS Code.
      "You've hit your 5-hour limit" (or weekly limit): the login could
      not be renewed while your limit is full. With Claude Code 2.1.326
      this should not happen (see "Automatic login renewal"), but other
      versions may differ. Once the limit has reset, the renewal works.
      "next try hh:mm": the last attempt was less than 30 minutes ago;
      the widget tries again at that time.

"Login expired, auto-renew did not refresh it: ..."
    claude.exe ran without an error, but the token stayed the same. Log
    in again (step 3).

"Login rejected ..."
    The server refused a token that had not expired yet (for example
    after you logged in again on another computer). The widget has
    Claude Code renew it once, as above. If that does not help, log in
    again (step 3).

"Not logged in: run 'claude auth login'"
    Claude Code is not logged in on this computer yet. Do step 3.

"Not logged in: choose Accounts > Log in again"
    An extra account without a login. Choose Accounts > Log in again...
    in the menu while that account is shown.

"Log in in the window that opened. ..."
    You added an account or chose Log in again, and the login is not
    finished yet. Finish it in the black window and the browser. Closed
    that window by mistake? Choose Accounts > Log in again... once more.

"Cannot read the Claude Code login file"
    The file %USERPROFILE%\.claude\.credentials.json is damaged, or
    Claude Code kept it locked for more than about a second. The widget
    tries again at the next refresh. If it stays, log in again (step 3).

"Rate limited (HTTP 429) ..."
    The server refuses temporarily because of too many requests. The
    widget then waits longer by itself (10, 20, 40, then 60 minutes) and
    shows when it will try again. Until then the refresh button does
    nothing; clicking it more often would only make it worse.

"No connection"
    No internet, or a proxy (an intermediate server some companies use)
    or firewall blocks api.anthropic.com. The widget tries again after
    1 minute (for example after the computer wakes from sleep).

"HTTP" followed by a number
    The server gave an answer the widget does not expect. It tries again
    at the next refresh (5 minutes). If it stays, see "If it does not
    work".

"Unexpected response format"
    Anthropic changed the server response. The widget then needs an
    update.

"Unexpected error"
    Something went wrong inside the widget. It tries again at the next
    refresh. If it stays, see "If it does not work".


WHAT THE WIDGET DOES WITH YOUR DATA
-----------------------------------
  - It reads the login token from:
        %USERPROFILE%\.claude\.credentials.json
    (for an extra account: .credentials.json in its folder under
    %LOCALAPPDATA%\ClaudeUsageWidget\accounts) and sends it only to
    api.anthropic.com to request your usage. The token is not stored,
    logged or changed.
  - It reads the e-mail address of each account from Claude Code's own
    file .claude.json, to show it in the panel and the menu. It does not
    send it anywhere.
  - That token gives full access to your Claude account (with a Team or
    Enterprise plan: to your organisation's account). Install the widget
    only from a source you trust. install.ps1 builds the program on your
    computer from ClaudeUsage.cs, which anyone can read, so you can
    check what it does.
  - Only with "Only while Claude runs" switched on: every 10 seconds it
    checks which programs are running, only whether claude.exe,
    Code.exe or "Code - Insiders.exe" runs, and for claude.exe whether
    it is the Claude in Chrome browser bridge. This check stays on this
    computer; nothing about it is sent anywhere.
  - When the token has expired, it starts claude.exe to have the login
    renewed (see "Automatic login renewal"). Claude Code does the
    renewal itself; the widget does not read or write a refresh token.
  - It stores its settings (saved position, the choices in the menu, the
    renewal model, the account shown and the account names) in the
    registry:
        HKEY_CURRENT_USER\Software\ClaudeUsageWidget
    and "Start with Windows" as the value ClaudeUsageWidget in:
        HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
  - install.ps1 adds one hook to
        %USERPROFILE%\.claude\settings.json
    and leaves the content of the rest of that file unchanged.


UNINSTALL
---------
Where: File Explorer.

1. Type %LOCALAPPDATA%\ClaudeUsageWidget in the address bar of File
   Explorer and press Enter.
2. Double-click "Uninstall Claude Usage Widget".
3. A black window explains what will be removed. Press a key to go on,
   or close the window to cancel.

This stops the widget, removes the hook from settings.json (with a
backup), removes the "Start with Windows" entry, deletes the program,
the log file, the folders of extra accounts and the uninstaller itself,
removes the folder and clears the saved settings. Claude Code itself,
and its own login, are not touched.

Still have the downloaded folder? Double-clicking uninstall.cmd in it
does the same. By hand, in PowerShell in that folder:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1


KNOWN LIMITATIONS
-----------------
  - The data comes from https://api.anthropic.com/api/oauth/usage. This
    is not an officially documented Anthropic interface. It can change
    or stop working without notice.
  - Tested with Claude Code 2.1.326. The renewal call uses command
    options of recent versions; with an older version it can fail
    ("auto-renew failed" with the reason). Update the terminal version
    with "claude update"; VS Code updates its extension itself.
  - Automatic renewal was tested with a valid token. Renewal of a token
    that has actually expired had not been tested when this guide was
    written. Check renew.log after the first time. Renewal while a
    limit is full was tested with a stand-in for claude.exe, not with a
    real full limit.
  - If the environment variable ANTHROPIC_API_KEY is set permanently on
    your computer, Claude Code uses that key for the renewal call
    instead of your login ("In non-interactive mode (-p), the key is
    always used when present", https://code.claude.com/docs/en/authentication).
    The call is then billed to that key and does not renew your login.
    Switch automatic renewal off in that case.
  - The Fable meter reads the separate weekly Fable limit from the same
    server answer ("limits", kind "weekly_scoped"). On a Pro plan,
    which has no separate Fable limit, the live answer was checked and
    the panel shows "Fable: no separate weekly limit on this plan". The
    meter itself was tested with a sample answer, not yet with a real
    plan that has a Fable limit. If a plan has other separate weekly
    limits (for example per model), the widget shows those too, with
    the first letter of the model name.
  - Starting through the hook was tested with Claude Code in PowerShell
    and with the Claude panel in VS Code (widget within about 3
    seconds). According to the Claude Code documentation, hooks also
    work in the desktop app; that was not tested separately.
  - Other programs that rewrite settings.json (a plugin, for example)
    can remove the hook. The widget still starts with Windows; only the
    restart after "Exit" then no longer happens. Double-click
    install.cmd again to add the hook back.
  - Staying visible while the Start menu is open relies on how Windows 11
    moves the taskbar and its owned windows above the Start menu. That is
    not documented by Microsoft; it was tested on Windows 11 version 26H2
    (build 26300). If a Windows update changes it, the widget can again
    disappear while the Start menu is open; it comes back when the Start
    menu closes. Restarting the taskbar was not tested again with this
    version.
  - The widget measures the room on the taskbar with UI Automation (the
    accessibility interface of Windows). It looks again when a window
    opens or closes, and otherwise every 20 seconds; after pinning an
    app it can take up to 20 seconds before the widget adapts. If not
    even the small square fits, it still covers part of the last
    taskbar button. Tested on Windows 11 with a centred taskbar.
  - More accounts were tested with stand-ins for claude.exe and for the
    server: adding, the login window, switching, renaming, removing,
    and renewal in the account's own folder. Logging in a real second
    account had not been tested yet when this guide was written. Being
    logged in to the same account on two computers at once (for example
    here and on another computer through remote desktop) is not
    described in Anthropic's documentation.
  - Policies on work computers can block unsigned programs (programs
    without a publisher's digital signature, such as this one).
  - With "Only while Claude runs": if the Claude app keeps running in
    the background after you close its window (among the icons next to
    the clock), the widget stays open. Then quit the app completely via
    its icon next to the clock. The Claude in Chrome browser bridge
    (claude.exe with "--chrome-native-host") deliberately does not
    count: it runs all day while your browser is open.
