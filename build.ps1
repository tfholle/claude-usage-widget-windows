# Builds ClaudeUsage.exe with the C# compiler that ships with Windows
# (.NET Framework 4.8). Nothing is downloaded.
# Run in PowerShell from this folder:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { Write-Error "C# compiler not found at $csc (.NET Framework 4.8 is required)." }

# UI Automation (to see how much room the taskbar buttons leave) is part of
# .NET Framework too, in its WPF folder.
$wpf = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
foreach ($dll in 'UIAutomationClient.dll', 'UIAutomationTypes.dll', 'WindowsBase.dll') {
    if (-not (Test-Path (Join-Path $wpf $dll))) { Write-Error "$dll not found in $wpf (.NET Framework 4.8 is required)." }
}

& $csc /nologo /target:winexe /optimize+ /warn:4 /out:ClaudeUsage.exe `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
    "/r:$wpf\UIAutomationClient.dll" "/r:$wpf\UIAutomationTypes.dll" "/r:$wpf\WindowsBase.dll" `
    ClaudeUsage.cs
if ($LASTEXITCODE -ne 0) { Write-Error "Build failed (exit code $LASTEXITCODE)." }

Write-Host "Built: $PSScriptRoot\ClaudeUsage.exe"
