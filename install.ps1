# Installs the Claude usage widget:
#   1. builds ClaudeUsage.exe with the C# compiler that ships with Windows,
#   2. puts it in %LOCALAPPDATA%\ClaudeUsageWidget,
#   3. adds a SessionStart hook to Claude Code that starts the widget when a
#      Claude Code session begins (terminal, VS Code or the desktop app).
#   4. puts uninstall.ps1 and "Uninstall Claude Usage Widget.cmd" next to the
#      widget, so it can be removed with a double-click at any time,
#   5. lets the widget start with Windows and starts it now.
#      (-NoStart skips step 5; the tests use that.)
# Double-click install.cmd, or run in PowerShell from the unzipped folder:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
# A backup of settings.json is made before it is changed.
param(
    [string]$SettingsPath = '',
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'ClaudeUsageWidget'),
    [switch]$NoBuild,
    [switch]$NoStart
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

# Claude Code's configuration folder (CLAUDE_CONFIG_DIR, else %USERPROFILE%\.claude)
$configDir = if ($env:CLAUDE_CONFIG_DIR) { $env:CLAUDE_CONFIG_DIR } else { Join-Path $env:USERPROFILE '.claude' }
if (-not $SettingsPath) { $SettingsPath = Join-Path $configDir 'settings.json' }

# A running widget locks its exe; stop it before building or copying
Get-Process ClaudeUsage -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru |
    Wait-Process -Timeout 10 -ErrorAction SilentlyContinue

# 1. Build
if (-not $NoBuild) { & (Join-Path $PSScriptRoot 'build.ps1') }
$built = Join-Path $PSScriptRoot 'ClaudeUsage.exe'
if (-not (Test-Path $built)) { Write-Error "ClaudeUsage.exe not found in $PSScriptRoot" }

# 2. Copy to a fixed location (stop a running widget first)
New-Item -ItemType Directory -Force $InstallDir | Out-Null
$exe = Join-Path $InstallDir 'ClaudeUsage.exe'
if ((Resolve-Path $built).Path -ne [IO.Path]::GetFullPath($exe)) {
    Copy-Item $built $exe -Force
}
$version = (Get-Item $exe).VersionInfo.ProductVersion
Write-Host "Widget $version installed at: $exe"

# 2b. Put an uninstaller next to the widget, so it can always be removed with
#     a double-click, also after the downloaded folder has been deleted.
$uninstallPs1 = Join-Path $InstallDir 'uninstall.ps1'
if ((Resolve-Path (Join-Path $PSScriptRoot 'uninstall.ps1')).Path -ne [IO.Path]::GetFullPath($uninstallPs1)) {
    Copy-Item (Join-Path $PSScriptRoot 'uninstall.ps1') $uninstallPs1 -Force
}
$launcher = Join-Path $InstallDir 'Uninstall Claude Usage Widget.cmd'
$cmdText = @(
    '@echo off'
    'rem Double-click this file to remove the Claude usage widget. Made by install.ps1.'
    'rem It runs uninstall.ps1 with PowerShell. "-ExecutionPolicy Bypass" lets this'
    'rem one script run; it does not change any Windows setting.'
    'setlocal'
    'set "HERE=%~dp0"'
    'set "HEREDIR=%~dp0"'
    'set "HEREDIR=%HEREDIR:~0,-1%"'
    'echo This removes the Claude usage widget: the program, its log, its settings,'
    'echo the extra accounts added in it and the hook in your Claude Code settings.'
    'echo Claude Code itself and its own login stay.'
    'echo.'
    'echo Press any key to remove it, or close this window to cancel.'
    'if not defined CUW_NOPAUSE pause >nul'
    'echo.'
    'cd /d "%TEMP%"'
    'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%HERE%uninstall.ps1" -InstallDir "%HEREDIR%" -KeepLauncher'
    'set "RC=%ERRORLEVEL%"'
    'echo.'
    'if not "%RC%"=="0" goto failed'
    'echo The Claude usage widget has been removed. This file and its folder are'
    'echo removed when you close this window.'
    'if not defined CUW_NOPAUSE pause'
    'rem Delete this file and the folder, if it is empty now.'
    '(goto) 2>nul & del /q "%~f0" & rmdir "%HERE%" 2>nul'
    ':failed'
    'echo Removing did NOT finish, exit code %RC%. Read the text above.'
    'if not defined CUW_NOPAUSE pause'
    'exit /b %RC%'
) -join "`r`n"
[IO.File]::WriteAllText($launcher, $cmdText + "`r`n", [Text.Encoding]::ASCII)
Write-Host "To remove the widget later: double-click ""Uninstall Claude Usage Widget"" in $InstallDir"

# 3. Add the SessionStart hook to Claude Code
if (Test-Path $SettingsPath) {
    $raw = [IO.File]::ReadAllText($SettingsPath)
    try { $s = $raw | ConvertFrom-Json } catch { Write-Error "Cannot read $SettingsPath as JSON; nothing was changed. ($_)" }
} else {
    New-Item -ItemType Directory -Force (Split-Path $SettingsPath) | Out-Null
    $raw = $null
    $s = [pscustomobject]@{}
}
if ($null -eq $s) { $s = [pscustomobject]@{} }

if (-not ($s.PSObject.Properties.Name -contains 'hooks')) { $s | Add-Member -NotePropertyName hooks -NotePropertyValue ([pscustomobject]@{}) }
if (-not ($s.hooks.PSObject.Properties.Name -contains 'SessionStart')) { $s.hooks | Add-Member -NotePropertyName SessionStart -NotePropertyValue @() }

$present = $false
$stale = @()
foreach ($group in @($s.hooks.SessionStart)) {
    foreach ($h in @($group.hooks)) {
        if ("$($h.command)" -like '*ClaudeUsage.exe*') {
            if ("$($h.command)" -eq $exe) { $present = $true } else { $stale += $h }
        }
    }
}
if ($stale.Count -gt 0) {
    # A hook from an earlier install points to another place: point it here.
    foreach ($h in $stale) { $h.command = $exe; $h.args = @('--launch'); $h.async = $true }
    if ($present) {
        # Both an old and a correct entry: drop the old ones.
        foreach ($group in @($s.hooks.SessionStart)) {
            $group.hooks = @(@($group.hooks) | Where-Object { -not ($stale -contains $_) })
        }
        $s.hooks.SessionStart = @(@($s.hooks.SessionStart) | Where-Object { @($_.hooks).Count -gt 0 })
    }
    $present = $true
    if ($raw) {
        $backup = "$SettingsPath.bak-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
        Copy-Item $SettingsPath $backup
        Write-Host "Backup: $backup"
    }
    $json = $s | ConvertTo-Json -Depth 100
    $null = $json | ConvertFrom-Json
    [IO.File]::WriteAllText($SettingsPath, $json, (New-Object Text.UTF8Encoding $false))
    Write-Host "Hook updated to point to $exe"
} elseif ($present) {
    Write-Host "The hook is already in $SettingsPath; nothing changed."
}
if (-not $present) {
    $hook = [pscustomobject]@{
        type    = 'command'
        command = $exe
        args    = @('--launch')
        async   = $true
        timeout = 15
    }
    $s.hooks.SessionStart = @(@($s.hooks.SessionStart) + [pscustomobject]@{ hooks = @($hook) })
    if ($raw) {
        $backup = "$SettingsPath.bak-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
        Copy-Item $SettingsPath $backup
        Write-Host "Backup: $backup"
    }
    $json = $s | ConvertTo-Json -Depth 100
    $null = $json | ConvertFrom-Json   # check: is the result valid JSON?
    [IO.File]::WriteAllText($SettingsPath, $json, (New-Object Text.UTF8Encoding $false))
    Write-Host "Hook added to $SettingsPath"
}

# 5. Start with Windows (a per-user entry, no administrator rights needed;
#    it can be switched off in the widget's menu or in Task Manager), and
#    start the widget now.
if (-not $NoStart) {
    $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    if (-not (Test-Path $run)) { New-Item $run -Force | Out-Null }
    Set-ItemProperty $run -Name ClaudeUsageWidget -Value ('"' + $exe + '"')
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run' -Name ClaudeUsageWidget -ErrorAction SilentlyContinue
    Start-Process $exe -ArgumentList '--launch'
    Write-Host "The widget starts with Windows and is running now."
}

# Checks that help on a new computer (warnings only). The widget renews the
# login with claude.exe, which it looks for in the same order as here: the
# terminal version, claude.exe on PATH, the Claude Code extension for VS Code.
$found = $null
$local = Join-Path $env:USERPROFILE '.local\bin\claude.exe'
if (Test-Path $local) { $found = $local }
if (-not $found) {
    $c = Get-Command claude.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($c) { $found = $c.Source }
}
if (-not $found) {
    foreach ($root in '.vscode', '.vscode-insiders') {
        $ext = Get-ChildItem (Join-Path $env:USERPROFILE "$root\extensions") -Directory -Filter 'anthropic.claude-code-*' -ErrorAction SilentlyContinue |
            Where-Object { Test-Path (Join-Path $_.FullName 'resources\native-binary\claude.exe') }
        if ($ext) { $found = 'the Claude Code extension for VS Code'; break }
    }
}
$other = Get-Command claude -ErrorAction SilentlyContinue | Select-Object -First 1
if ($found) {
    Write-Host "Claude Code found: $found"
} elseif ($other) {
    Write-Warning "Claude Code was found as $($other.Source), but not as claude.exe. The widget will show your usage, but cannot renew your login by itself. See the end of step 2 in EXTENDED_README.txt (einde van stap 2 in EXTENDED_README_NL.txt)."
} else {
    Write-Warning "Claude Code was not found. Install it first: see step 2 in EXTENDED_README.txt (stap 2 in EXTENDED_README_NL.txt)."
}
if (-not (Test-Path (Join-Path $configDir '.credentials.json'))) {
    Write-Warning "Claude Code is not logged in on this computer yet. Run: claude auth login (or log in to Claude in VS Code). See step 3 in EXTENDED_README.txt (stap 3 in EXTENDED_README_NL.txt)."
}

Write-Host ""
if ($NoStart) { Write-Host "Done. The widget starts when you begin a Claude Code session." }
else { Write-Host "Done. The widget is on the taskbar and starts with Windows from now on." }
