<# Builds the Windows x64 player into Builds/<Configuration>. #>
param([ValidateSet('Release', 'Development')][string]$Configuration = 'Release', [string]$ProjectPath, [string]$UnityPath, [string]$ReportDir, [int]$TimeoutSec = 3600)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $unity = Resolve-Unity $UnityPath $root; $reports = New-ReportDir $ReportDir $root; $started = Get-Date
Invoke-Editor 'MissileCircus.Editor.Build.BuildWindows' $root $unity (Join-Path $reports "build_$Configuration.log") $TimeoutSec $Configuration
$dir = Join-Path $root "Builds\$Configuration"; $exe = Join-Path $dir 'MissileCircus.exe'; $info = Join-Path $dir 'BuildInfo.json'
foreach ($f in $exe, $info, (Join-Path $dir 'UnityPlayer.dll'), (Join-Path $dir 'MissileCircus_Data\globalgamemanagers')) { if (-not (Test-Path $f)) { throw "Build output is missing: $f" } }
if ((Get-Item $info).LastWriteTime -lt $started) { throw 'The build did not write a new BuildInfo.json' }
$b = Get-Content $info -Raw | ConvertFrom-Json; $size = (Get-ChildItem $dir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Built {0} {1} commit {2}, {3:N0} MB, {4:N0} s" -f $Configuration, $b.version, $b.commit, $size, ((Get-Date) - $started).TotalSeconds)
