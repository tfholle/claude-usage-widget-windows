# Makes the zip to share: dist\ClaudeUsageWidget-v<version>.zip, with the
# version from ClaudeUsage.cs (AppInfo.Version). The zip holds one folder,
# ClaudeUsageWidget-v<version>, with the source, the scripts and the guides.
# It holds no ready-made program: install.ps1 builds it on the other computer.
# Run in PowerShell from this folder:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\release.ps1
# The steps for a new version are in README.md ("Releasing a new version").
param(
    [switch]$Force   # make the zip again when one with this version exists
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'ClaudeUsage.cs'))
$m = [regex]::Match($src, 'public const string Version = "(\d+\.\d+\.\d+)";')
if (-not $m.Success) { Write-Error 'No version found in ClaudeUsage.cs (AppInfo.Version).' }
$version = $m.Groups[1].Value
$name = "ClaudeUsageWidget-v$version"

# The files in the zip: the list under "Contents of the zip" in EXTENDED_README.txt.
$files = 'Claude_Usage_Widget_Guide.docx', 'Claude_Usage_Widget_Handleiding.docx',
         'EXTENDED_README.txt', 'EXTENDED_README_NL.txt', 'ClaudeUsage.cs', 'build.ps1',
         'install.cmd', 'install.ps1', 'uninstall.cmd', 'uninstall.ps1', 'LICENSE'
foreach ($f in $files) { if (-not (Test-Path $f)) { Write-Error "$f is missing." } }

# Every version needs a section in CHANGELOG.md that says what changed.
if (-not (Select-String -Path CHANGELOG.md -Pattern ('^## ' + [regex]::Escape($version) + '\b') -Quiet)) {
    Write-Error "CHANGELOG.md has no section '## $version'. Add one first."
}

$dist = Join-Path $PSScriptRoot 'dist'
$zip = Join-Path $dist "$name.zip"
if ((Test-Path $zip) -and -not $Force) {
    Write-Error "$zip exists already. Raise the version in ClaudeUsage.cs (AppInfo.Version), or run with -Force to make it again."
}

# Build once from the files that go into the zip, in a temporary folder:
# a zip whose code does not compile is no use to anyone.
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('cuw-release-' + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $tmp $name
New-Item -ItemType Directory -Force $stage | Out-Null
try {
    foreach ($f in $files) { Copy-Item $f $stage }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $stage 'build.ps1') | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error 'The build failed, so no zip was made. Run build.ps1 to see why.' }
    $exe = Join-Path $stage 'ClaudeUsage.exe'
    $built = (Get-Item $exe).VersionInfo.ProductVersion
    if ($built -ne $version) { Write-Error "The built program says version $built instead of $version." }
    Remove-Item $exe -Force

    New-Item -ItemType Directory -Force $dist | Out-Null
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # Each file by hand, with "/" in its path: in Windows PowerShell 5.1,
    # ZipFile.CreateFromDirectory writes "\", which other unzip programs
    # do not read as a folder.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($f in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, (Join-Path $stage $f), "$name/$f", [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally { $archive.Dispose() }
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "Made: $zip"
Write-Host ('SHA-256: ' + (Get-FileHash $zip -Algorithm SHA256).Hash)
Write-Host "Next: commit, tag v$version, push, and attach the zip to a GitHub release (README.md)."
