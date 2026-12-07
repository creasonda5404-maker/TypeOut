# Builds TypeOut.exe with the C# compiler that ships with Windows (.NET Framework 4.8): no SDK, no admin.
#   -RunTests   also run the self-test (checks the text logic; nothing is typed)
#   -OutDir     where TypeOut.exe goes (default .\dist)
param([switch]$RunTests, [string]$OutDir)
$ErrorActionPreference = 'Stop'
try { (Get-Process -Id $PID).PriorityClass = 'BelowNormal' } catch { }
$root = $PSScriptRoot
$fw   = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc  = Join-Path $fw 'csc.exe'
$wpf  = Join-Path $fw 'WPF'
$dist = if ($OutDir) { $OutDir } else { Join-Path $root 'dist' }
New-Item -ItemType Directory -Force $dist | Out-Null
$dist = (Resolve-Path $dist).Path
$exe  = Join-Path $dist 'TypeOut.exe'

if (-not (Test-Path (Join-Path $root 'assets\app.ico'))) { & py -3 (Join-Path $root 'tools\make-icon.py'); if ($LASTEXITCODE -ne 0) { throw 'icon failed' } }

$src   = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object FullName
$fonts = Get-ChildItem (Join-Path $root 'fonts') -Filter *.ttf | ForEach-Object { "/resource:$($_.FullName),TypeOut.fonts.$($_.Name)" }
$a = @('/nologo', '/target:winexe', '/optimize+', '/warn:4', '/platform:anycpu', '/codepage:65001', "/out:$exe",
       "/win32manifest:$(Join-Path $root 'src\app.manifest')", "/win32icon:$(Join-Path $root 'assets\app.ico')",
       "/resource:$(Join-Path $root 'assets\icon.png'),TypeOut.icon.png",
       "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll", "/r:$wpf\WindowsBase.dll",
       '/r:System.Xaml.dll', '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll') + $fonts + $src
& $csc @a | Out-Host
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
Write-Host "built $exe ($([math]::Round((Get-Item $exe).Length / 1KB)) KB)"

if ($RunTests) {
    $out = Join-Path $env:TEMP 'typeout-selftest.txt'
    $p = Start-Process -FilePath $exe -ArgumentList "--selftest=`"$out`"" -Wait -PassThru
    Get-Content $out | Out-Host
    if ($p.ExitCode -ne 0) { throw "self-test failed ($($p.ExitCode))" }
}
