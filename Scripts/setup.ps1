<# Configures HDRP, player settings, asset library and scene. Safe to repeat. #>
param([string]$ProjectPath, [string]$UnityPath, [string]$ReportDir, [int]$TimeoutSec = 900)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $unity = Resolve-Unity $UnityPath $root; $reports = New-ReportDir $ReportDir $root
Invoke-Editor 'MissileCircus.Editor.Setup.Configure' $root $unity (Join-Path $reports 'setup.log') $TimeoutSec
foreach ($f in 'Assets\MissileCircus\Settings\CircusHDRP.asset', 'Assets\MissileCircus\Settings\CircusAssets.asset', 'Assets\MissileCircus\Scenes\Circus.unity') { if (-not (Test-Path (Join-Path $root $f))) { throw "Missing after setup: $f" } }
Write-Host 'setup finished'
