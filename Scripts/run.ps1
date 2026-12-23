<# Starts the player with a visible window. Extra --demo-* arguments are passed on, e.g. run.ps1 --demo-time 65 #>
param([string]$ProjectPath, [string]$Player, [string]$ReportDir, [int]$TimeoutSec = 0, [int]$Width = 1920, [int]$Height = 1080, [switch]$Windowed, [Parameter(ValueFromRemainingArguments)][string[]]$DemoArgs)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $exe = Resolve-Player $Player $root; $reports = New-ReportDir $ReportDir $root
$a = @('-screen-width', $Width, '-screen-height', $Height, '-screen-fullscreen', $(if ($Windowed) { 0 } else { 1 })) + @($DemoArgs | Where-Object { $_ })
if ($TimeoutSec -gt 0) { exit (Invoke-Player $exe $a (Join-Path $reports 'player.log') $TimeoutSec $root) }
Start-Process -FilePath $exe -ArgumentList ($a + @('-logFile', "`"$(Join-Path $reports 'player.log')`"")) -WorkingDirectory $root
