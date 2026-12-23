<# Exports the whole film as an MP4 file. The player draws every frame (Library/MCFilm), then the encoder of the Unity Editor joins pictures and sound. #>
param([string]$Quality = 'High', [string]$Style = 'cinematic', [int]$Width = 1920, [int]$Height = 1080, [int]$Fps = 60, [double]$Start = 0, [double]$Duration = 180, [double]$Megabits = 14, [string]$Output, [string]$ProjectPath, [string]$UnityPath, [string]$ReportDir, [string]$Player, [int]$TimeoutSec = 5400, [switch]$KeepFrames)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $unity = Resolve-Unity $UnityPath $root; $reports = New-ReportDir $ReportDir $root; $exe = Resolve-Player $Player $root; $inv = [Globalization.CultureInfo]::InvariantCulture
$frames = Join-Path $root "Library\MCFilm\${Style}_${Width}x${Height}_$Fps"; if (-not $Output) { $Output = Join-Path $root "Builds\Film\MissileCircus_${Style}_${Height}p$Fps.mp4" }
New-Item -ItemType Directory -Force $frames | Out-Null; $need = $Width * $Height * $Fps * $Duration * 0.35 / 1GB; $free = (Get-Item $frames).PSDrive.Free / 1GB; if ($free -lt $need + 5) { throw ("Not enough disk space: {0:N0} GB free, about {1:N0} GB needed" -f $free, $need) }
$code = Invoke-Player $exe @('-screen-width', 1280, '-screen-height', 720, '-screen-fullscreen', 0, '--demo-quality', $Quality, '--demo-style', $Style, '--demo-ui', 'film', '--demo-camera', 'director', '--demo-time', $Start.ToString($inv), '--demo-duration', $Duration.ToString($inv), '--demo-sequence', $frames, '--demo-size', "${Width}x$Height", '--demo-fps', $Fps, '--demo-mute') (Join-Path $reports 'film.log') $TimeoutSec $root
if ($code -ne 0) { throw "The player ended with code $code, see $(Join-Path $reports 'film.log')" }
Invoke-Editor 'MissileCircus.Editor.Film.EncodeFilm' $root $unity (Join-Path $reports 'film_encode.log') $TimeoutSec "$frames|$Output|$($Megabits.ToString($inv))"
if (-not (Test-Path $Output)) { throw 'No film was written' }; Write-Host ("{0}  {1:N1} MB" -f $Output, ((Get-Item $Output).Length / 1MB))
if (-not $KeepFrames) { Get-ChildItem $frames -File | Where-Object { $_.Name -match '^f\d{5}\.jpg$|^film\.(wav|json)$' } | Remove-Item }
