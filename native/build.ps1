# Builds kaiju_listen.dll into the Unity project, and listen_test.exe beside this
# script. Close Unity first: it keeps the DLL locked once it has been used.
param([string]$Zig = 'C:\claude-dev\tools\zig\zig-x86_64-windows-0.17.1\zig.exe')

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$build = Join-Path $here 'build'
$plugins = Join-Path $here '..\KaijuBeatCity\Assets\Plugins\x86_64'
New-Item -ItemType Directory -Force $build | Out-Null

$flags = @('cc', '-target', 'x86_64-windows-gnu', '-std=c11', '-O2', '-Wall', '-fno-sanitize=undefined')
$libs = @('-lole32', '-lmmdevapi', '-lavrt')

& $Zig @flags -shared -s -o (Join-Path $build 'kaiju_listen.dll') (Join-Path $here 'kaiju_listen.c') @libs
if ($LASTEXITCODE -ne 0) { throw 'kaiju_listen.dll failed to build' }

& $Zig @flags -o (Join-Path $build 'listen_test.exe') (Join-Path $here 'listen_test.c') @libs
if ($LASTEXITCODE -ne 0) { throw 'listen_test.exe failed to build' }

if (Test-Path (Join-Path $here '..\KaijuBeatCity\Assets')) {
    New-Item -ItemType Directory -Force $plugins | Out-Null
    Copy-Item (Join-Path $build 'kaiju_listen.dll') $plugins -Force
    'Copied kaiju_listen.dll into the Unity project.'
}
'Build finished.'
