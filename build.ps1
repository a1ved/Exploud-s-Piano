param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (-not (Test-Path $csc)) { throw '64-bit .NET Framework C# compiler not found. Build on 64-bit Windows with .NET Framework 4.x.' }
$dist = Join-Path $root 'dist'
$testDir = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $dist,$testDir | Out-Null
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$common = @('/nologo','/optimize+','/platform:x64','/reference:System.dll','/reference:System.Core.dll','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll')
$exe = Join-Path $dist 'Explouds-Piano.exe'
$icon = Join-Path $root 'assets\Explouds-Piano.ico'
& $csc @common "/win32icon:$icon" '/target:winexe' "/out:$exe" @sources
if ($LASTEXITCODE -ne 0) { throw "Application compilation failed ($LASTEXITCODE)." }
if ($Test) {
    $testExe = Join-Path $testDir 'Explouds-Piano.Tests.exe'
    & $csc @common '/target:exe' "/out:$testExe" @sources
    if ($LASTEXITCODE -ne 0) { throw "Test compilation failed ($LASTEXITCODE)." }
    & $testExe '--self-test' (Join-Path $root 'examples\Explouds-Progression.mid')
    if ($LASTEXITCODE -ne 0) { throw "Self-tests failed ($LASTEXITCODE)." }
}
Copy-Item -LiteralPath (Join-Path $root 'examples\Explouds-Progression.mid') -Destination $dist -Force
Copy-Item -LiteralPath (Join-Path $root 'docs\User-Guide.txt') -Destination $dist -Force
Write-Host "Build complete: $exe"
