<# Stills from the real player: one shot by parameters, or a whole plan (Scripts/capture-*.json). #>
param([double]$Time = 8, [string]$Camera = 'director', [string]$Style = 'cinematic', [string]$Quality = 'High', [string]$Ui = 'hidden', [string]$Output, [string]$Plan, [int]$Width = 1920, [int]$Height = 1080, [string]$Pose, [string]$ProjectPath, [string]$Player, [string]$ReportDir, [int]$TimeoutSec = 900)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $exe = Resolve-Player $Player $root; $reports = New-ReportDir $ReportDir $root; $inv = [Globalization.CultureInfo]::InvariantCulture
$a = @('-screen-width', 1280, '-screen-height', 720, '-screen-fullscreen', 0, '--demo-auto-exit', '--demo-mute')
if ($Plan) { $Plan = (Resolve-Path $Plan).Path; $a += @('--demo-capture-plan', $Plan); $p = Get-Content $Plan -Raw | ConvertFrom-Json; $expected = $p.shots | ForEach-Object { [IO.Path]::Combine($root, $p.dir, $_.file) } }
else { if (-not $Output) { $Output = Join-Path $reports ("Captures\t{0}_{1}_{2}.png" -f $Time.ToString('000.0', $inv), $Camera, $Style) }; $a += @('--demo-time', $Time.ToString($inv), '--demo-camera', $Camera, '--demo-style', $Style, '--demo-quality', $Quality, '--demo-ui', $Ui, '--demo-paused', '--demo-size', "${Width}x$Height", '--demo-capture', $Output); if ($Pose) { $a += @('--demo-pose', $Pose) }; $expected = @([IO.Path]::Combine($root, $Output)) }
$started = Get-Date; $log = Join-Path $reports 'screenshot.log'; $code = Invoke-Player $exe $a $log $TimeoutSec $root
if ($code -ne 0) { Select-String -Path $log -Pattern '\[Capture\]|\[Args\]|Exception' | Select-Object -Last 12 | ForEach-Object { Write-Host $_.Line }; throw "Capture ended with code $code" }
foreach ($f in $expected) { if (-not (Test-Path $f) -or (Get-Item $f).LastWriteTime -lt $started) { throw "Not written: $f" } }
Write-Host "$(@($expected).Count) image(s) written"
