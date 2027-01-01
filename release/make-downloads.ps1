# Packs the finished Windows build into what players download: the zip and the installer.
# Build the game first, into Builds\KaijuBeatCity. Then run: release\make-downloads.ps1
# The installer needs Inno Setup 7, by default from C:\claude-dev\tools\inno-setup.
param([switch]$InstallerOnly, [string]$InnoSetup = 'C:\claude-dev\tools\inno-setup')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$build = "$root\Builds\KaijuBeatCity"

$settings = Get-Content "$root\KaijuBeatCity\ProjectSettings\ProjectSettings.asset" -Raw
$version = [regex]::Match($settings, 'bundleVersion: (\S+)').Groups[1].Value

# An old build has the old version inside it.
$inside = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$build\KaijuBeatCity_Data\globalgamemanagers"))
if (-not $inside.Contains("$version`0")) { throw "The build in $build is not version $version. Build the game again." }

$out = "$root\Builds\Download"
$folder = "$out\Kaiju Beat City"
$zip = "$out\KaijuBeatCity-$version-Windows.zip"
$installer = "$out\KaijuBeatCity-$version-Setup.exe"
foreach ($old in $(if ($InstallerOnly) { $folder, $installer } else { $out })) { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }
New-Item -ItemType Directory $folder -Force | Out-Null

# Unity puts files for finding faults into a "DontShip" folder. Players don't need them.
Get-ChildItem $build | Where-Object { $_.Name -notlike '*DontShip*' } | Copy-Item -Destination $folder -Recurse
$text = New-Object Text.UTF8Encoding $true
foreach ($paper in @(@("$PSScriptRoot\Read me first.txt", 'Read me first.txt'), @("$root\CREDITS.md", 'Credits.txt'))) {
    $lines = [IO.File]::ReadAllText($paper[0]) -replace "`r?`n", "`r`n"
    [IO.File]::WriteAllText("$folder\$($paper[1])", $lines, $text)
}

if (-not $InstallerOnly) {
    & "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $out 'Kaiju Beat City'
    if ($LASTEXITCODE -ne 0) { throw 'Packing the zip failed.' }
}
& "$InnoSetup\ISCC.exe" /Q "/DVersion=$version" "/DFolder=$folder" "/DOut=$out" "$PSScriptRoot\installer\installer.iss"
if ($LASTEXITCODE -ne 0) { throw 'Making the installer failed.' }
Remove-Item $folder -Recurse -Force

foreach ($file in $(if ($InstallerOnly) { $installer } else { $zip, $installer })) {
    "{0}: {1:0} MB" -f $file, ((Get-Item $file).Length / 1MB)
    "SHA-256: " + (Get-FileHash $file -Algorithm SHA256).Hash.ToLower()
}
