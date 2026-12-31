# Packs the finished Windows build into the zip that players download.
# Build the game first, into Builds\KaijuBeatCity. Then run: release\make-zip.ps1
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
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $folder | Out-Null

# Unity puts files for finding faults into a "DontShip" folder. Players don't need them.
Get-ChildItem $build | Where-Object { $_.Name -notlike '*DontShip*' } | Copy-Item -Destination $folder -Recurse
$text = New-Object Text.UTF8Encoding $true
foreach ($paper in @(@("$PSScriptRoot\Read me first.txt", 'Read me first.txt'), @("$root\CREDITS.md", 'Credits.txt'))) {
    $lines = [IO.File]::ReadAllText($paper[0]) -replace "`r?`n", "`r`n"
    [IO.File]::WriteAllText("$folder\$($paper[1])", $lines, $text)
}

& "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $out 'Kaiju Beat City'
if ($LASTEXITCODE -ne 0) { throw 'Packing the zip failed.' }
Remove-Item $folder -Recurse -Force

"{0}: {1:0} MB" -f $zip, ((Get-Item $zip).Length / 1MB)
"SHA-256: " + (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
