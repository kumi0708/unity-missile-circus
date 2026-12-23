<# EditMode and PlayMode tests through the Test Framework, then the self test inside the built player. Zero executed tests count as a failure. #>
param([ValidateSet('All', 'EditMode', 'PlayMode', 'Player')][string]$Suite = 'All', [string]$ProjectPath, [string]$UnityPath, [string]$Player, [string]$ReportDir, [int]$TimeoutSec = 1800)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $reports = New-ReportDir $ReportDir $root; $failed = @()
foreach ($mode in 'EditMode', 'PlayMode') {
    if ($Suite -ne 'All' -and $Suite -ne $mode) { continue }
    if (Test-ProjectLocked $root) { throw "The project is open in an editor. Close it (Scripts/dev.sh quit for the resident one) before running $mode tests." }
    $unity = Resolve-Unity $UnityPath $root; $xml = Join-Path $reports "tests_$mode.xml"; $log = Join-Path $reports "tests_$mode.log"; $started = Get-Date
    # no -quit: the test runner ends the editor itself. No -nographics: the play mode tests render.
    $code = Invoke-Process $unity @('-batchmode', '-projectPath', $root, '-buildTarget', 'Win64', '-force-d3d12', '-runTests', '-testPlatform', $mode, '-testResults', $xml, '-logFile', $log) $TimeoutSec $root
    if (-not (Test-Path $xml) -or (Get-Item $xml).LastWriteTime -lt $started) { throw "$mode wrote no result (code $code), see $log" }
    $r = ([xml](Get-Content $xml -Raw)).'test-run'; Write-Host "$mode`: $($r.passed)/$($r.total) passed, $($r.failed) failed"
    if ([int]$r.total -eq 0) { $failed += "$mode ran no tests" } elseif ([int]$r.failed -gt 0 -or $code -ne 0) { $failed += "$mode $($r.failed) failed"; ([xml](Get-Content $xml -Raw)).SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Host "  FAILED $($_.fullname)" } }
}
if ($Suite -in 'All', 'Player') {
    $exe = Resolve-Player $Player $root; $log = Join-Path $reports 'tests_Player.log'; $out = Join-Path $root 'selftest.json'; $started = Get-Date
    $code = Invoke-Player $exe @('-screen-width', 1280, '-screen-height', 720, '-screen-fullscreen', 0, '--demo-self-test') $log $TimeoutSec $root
    if (-not (Test-Path $out) -or (Get-Item $out).LastWriteTime -lt $started) { $failed += "Player self test wrote no result (code $code)" }
    else { Move-Item $out (Join-Path $reports 'tests_Player.json') -Force; $r = Get-Content (Join-Path $reports 'tests_Player.json') -Raw | ConvertFrom-Json; Write-Host "Player: $($r.total - $r.failed)/$($r.total) passed"; if ($code -ne 0 -or $r.failed -gt 0 -or $r.total -eq 0) { $failed += "Player $($r.failed) failed"; $r.checks | Where-Object { -not $_.ok } | ForEach-Object { Write-Host "  FAILED $($_.name)  $($_.note)" } } }
}
if ($failed.Count) { $failed | ForEach-Object { Write-Host "FAIL: $_" }; exit 1 }
Write-Host 'All requested tests passed'
