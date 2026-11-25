# Removes the Claude usage widget: the hook from Claude Code, the program
# from %LOCALAPPDATA%\ClaudeUsageWidget, its saved settings, and the folders
# of extra accounts added in its menu (%LOCALAPPDATA%\ClaudeUsageWidget\accounts).
# Claude Code's own login (%USERPROFILE%\.claude) stays.
# Double-click "Uninstall Claude Usage Widget" in %LOCALAPPDATA%\ClaudeUsageWidget
# or uninstall.cmd in the unzipped folder, or run in PowerShell:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1
# A backup of settings.json is made before it is changed.
param(
    [string]$SettingsPath = '',
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'ClaudeUsageWidget'),
    # Set by "Uninstall Claude Usage Widget.cmd": that file deletes itself and
    # the folder after this script, so leave it alone here.
    [switch]$KeepLauncher
)
$ErrorActionPreference = 'Stop'

$configDir = if ($env:CLAUDE_CONFIG_DIR) { $env:CLAUDE_CONFIG_DIR } else { Join-Path $env:USERPROFILE '.claude' }
if (-not $SettingsPath) { $SettingsPath = Join-Path $configDir 'settings.json' }

# Stop a running widget and wait until it has exited, so its exe can be deleted
Get-Process ClaudeUsage -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru |
    Wait-Process -Timeout 10 -ErrorAction SilentlyContinue

# Remove the hook (only the entries that start ClaudeUsage.exe)
$s = $null
if (Test-Path $SettingsPath) {
    try { $s = [IO.File]::ReadAllText($SettingsPath) | ConvertFrom-Json }
    catch { Write-Warning "Cannot read $SettingsPath as JSON, so the hook was not removed. Remove the entry with ClaudeUsage.exe under ""SessionStart"" yourself. ($_)" }
}
if ($s) {
    if ($s.hooks -and ($s.hooks.PSObject.Properties.Name -contains 'SessionStart')) {
        $changed = $false
        $groups = @()
        foreach ($group in @($s.hooks.SessionStart)) {
            $keep = @(@($group.hooks) | Where-Object { "$($_.command)" -notlike '*ClaudeUsage.exe*' })
            if ($keep.Count -ne @($group.hooks).Count) { $changed = $true }
            if ($keep.Count -gt 0) { $group.hooks = $keep; $groups += $group }
        }
        if ($changed) {
            if ($groups.Count -gt 0) { $s.hooks.SessionStart = $groups }
            else { $s.hooks.PSObject.Properties.Remove('SessionStart') }
            $backup = "$SettingsPath.bak-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
            Copy-Item $SettingsPath $backup
            $json = $s | ConvertTo-Json -Depth 100
            $null = $json | ConvertFrom-Json
            [IO.File]::WriteAllText($SettingsPath, $json, (New-Object Text.UTF8Encoding $false))
            Write-Host "Hook removed from $SettingsPath (backup: $backup)"
        } else { Write-Host "No widget hook found in $SettingsPath" }
    }
}

# Remove the program, its log file and the uninstaller that install.ps1 put
# next to it. Only these files: anything else in the folder stays.
$left = 0
$files = @('ClaudeUsage.exe', 'renew.log', 'uninstall.ps1')
if (-not $KeepLauncher) { $files += 'Uninstall Claude Usage Widget.cmd' }
foreach ($f in $files) {
    $p = Join-Path $InstallDir $f
    if (-not (Test-Path $p)) { continue }
    try { Remove-Item $p -Force -ErrorAction Stop }
    catch { Write-Warning "Could not delete $p ($($_.Exception.Message)). Delete it yourself."; $left++ }
}

# Extra accounts added in the widget's menu: each folder holds a login for
# this computer only. The accounts themselves, and their logins on other
# computers, are not affected.
$accounts = Join-Path $env:LOCALAPPDATA 'ClaudeUsageWidget\accounts'
if (Test-Path $accounts) {
    try {
        Remove-Item $accounts -Recurse -Force -ErrorAction Stop
        Write-Host "Extra accounts removed from this computer ($accounts)"
    }
    catch { Write-Warning "Could not delete $accounts ($($_.Exception.Message)). Delete it yourself."; $left++ }
}
Remove-Item 'HKCU:\Software\ClaudeUsageWidget' -Recurse -ErrorAction SilentlyContinue
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name ClaudeUsageWidget -ErrorAction SilentlyContinue
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run' -Name ClaudeUsageWidget -ErrorAction SilentlyContinue

# Remove the folder itself when nothing else is in it
if (-not $KeepLauncher -and (Test-Path $InstallDir) -and -not (Get-ChildItem $InstallDir -Force)) {
    Remove-Item $InstallDir -Force -ErrorAction SilentlyContinue
}
if ($left -eq 0) { Write-Host "Widget removed." }
else { Write-Host "Widget removed, except the file(s) named above." }
if (-not $KeepLauncher -and (Test-Path $InstallDir)) {
    Write-Host "The folder $InstallDir still holds other files; it was left in place."
}
