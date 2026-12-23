<# Regenerates every derived asset (scene, HDRP asset, library, build info) and validates the result. #>
param([string]$ProjectPath, [string]$UnityPath, [string]$ReportDir, [int]$TimeoutSec = 1200)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $unity = Resolve-Unity $UnityPath $root; $reports = New-ReportDir $ReportDir $root
Invoke-Editor 'MissileCircus.Editor.Generation.GenerateAll' $root $unity (Join-Path $reports 'generate.log') $TimeoutSec
foreach ($f in 'Assets\MissileCircus\Settings\CircusHDRP.asset', 'Assets\MissileCircus\Settings\CircusAssets.asset', 'Assets\MissileCircus\Scenes\Circus.unity') { if (-not (Test-Path (Join-Path $root $f))) { throw "Missing after generate: $f" } }
Write-Host 'generate finished'
