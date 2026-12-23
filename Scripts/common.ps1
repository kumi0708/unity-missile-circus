# Shared helpers. Dot-source this file; every script accepts -ProjectPath, -UnityPath, -ReportDir and -TimeoutSec.
$ErrorActionPreference = 'Stop'

function Resolve-Project([string]$ProjectPath) {
    if (-not $ProjectPath) { $ProjectPath = Join-Path $PSScriptRoot '..' }
    $p = (Resolve-Path $ProjectPath).Path.TrimEnd('\')
    if (-not (Test-Path (Join-Path $p 'ProjectSettings\ProjectVersion.txt'))) { throw "Not a Unity project: $p" }
    $p
}
function Get-ProjectVersion([string]$Project) {
    ((Get-Content (Join-Path $Project 'ProjectSettings\ProjectVersion.txt') | Select-String '^m_EditorVersion:\s*(\S+)').Matches[0].Groups[1].Value)
}
# -UnityPath, then UNITY_EDITOR, then the hub's folders, then the Unity CLI's list of editors.
function Resolve-Unity([string]$UnityPath, [string]$Project) {
    if ($UnityPath) { if (Test-Path $UnityPath) { return (Resolve-Path $UnityPath).Path }; throw "Unity not found: $UnityPath" }
    if ($env:UNITY_EDITOR -and (Test-Path $env:UNITY_EDITOR)) { return $env:UNITY_EDITOR }
    $v = Get-ProjectVersion $Project
    $roots = @("$env:ProgramFiles\Unity\Hub\Editor", "$env:SystemDrive\Unity\Hub\Editor")
    $extra = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path $extra) { $s = (Get-Content $extra -Raw).Trim().Trim('"') -replace '\\\\', '\'; if ($s) { $roots += $s } }
    foreach ($r in $roots) { $e = Join-Path $r "$v\Editor\Unity.exe"; if (Test-Path $e) { return $e } }
    throw "Unity $v is not installed. Install it with the Unity Hub or 'unity install $v', or pass -UnityPath."
}
function New-ReportDir([string]$ReportDir, [string]$Project) {
    if (-not $ReportDir) { $ReportDir = Join-Path $Project 'Reports' }
    if (-not (Test-Path $ReportDir)) { New-Item -ItemType Directory -Path $ReportDir | Out-Null }
    (Resolve-Path $ReportDir).Path
}
function Test-ProjectLocked([string]$Project) {
    $f = Join-Path $Project 'Temp\UnityLockfile'
    if (-not (Test-Path $f)) { return $false }
    try { $s = [IO.File]::Open($f, 'Open', 'ReadWrite', 'None'); $s.Close(); $false } catch { $true }
}
# Runs a program, waits, enforces the time limit. Only the process started here is ever stopped.
function Invoke-Process([string]$File, [string[]]$Arguments, [int]$TimeoutSec, [string]$WorkDir) {
    $quoted = $Arguments | ForEach-Object { if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ } }
    $p = Start-Process -FilePath $File -ArgumentList $quoted -PassThru -WorkingDirectory $WorkDir
    $null = $p.Handle
    if (-not $p.WaitForExit($TimeoutSec * 1000)) { try { $p.Kill() } catch { }; throw "Timeout after $TimeoutSec s: $(Split-Path $File -Leaf)" }
    $p.WaitForExit(); $p.ExitCode
}
# Calls a static editor method. If the resident development editor (Scripts/dev.sh) holds the project, it does the work;
# if any other editor holds it, we stop with a message instead of touching that editor.
function Invoke-Editor([string]$Method, [string]$Project, [string]$Unity, [string]$Log, [int]$TimeoutSec, [string]$Argument = '', [string[]]$Extra = @()) {
    if (Test-ProjectLocked $Project) {
        $dev = Join-Path $Project 'Library\MCDev'
        if (-not (Test-Path (Join-Path $dev 'ready'))) { throw 'The project is open in another Unity editor. Close it and run the script again.' }
        $id = [DateTime]::Now.Ticks.ToString(); $name = $Method -replace '^MissileCircus\.Editor\.', ''
        $json = @{ id = $id; op = 'call'; arg = "$name|$Argument" } | ConvertTo-Json -Compress
        [IO.File]::WriteAllText((Join-Path $dev "$id.t"), $json); Move-Item (Join-Path $dev "$id.t") (Join-Path $dev "$id.cmd")
        $res = Join-Path $dev "$id.res"; $sw = [Diagnostics.Stopwatch]::StartNew()
        while (-not (Test-Path $res)) { if ($sw.Elapsed.TotalSeconds -gt $TimeoutSec) { throw "Timeout after $TimeoutSec s: $Method" }; Start-Sleep -Milliseconds 250 }
        $text = Get-Content $res -Raw; Set-Content $Log $text -Encoding utf8
        if (-not $text.StartsWith('OK')) { throw "$Method failed: $text" }
        return
    }
    $a = @('-batchmode', '-projectPath', $Project, '-buildTarget', 'Win64', '-force-d3d12', '-executeMethod', $Method, '-logFile', $Log) + $(if ($Argument) { @('-mcArg', $Argument) } else { @() }) + $Extra + @('-quit')
    $code = Invoke-Process $Unity $a $TimeoutSec $Project
    if ($code -ne 0) { if (Test-Path $Log) { Select-String -Path $Log -Pattern 'error CS|Exception|\[Build\]|\[Validation\]|Aborting' | Select-Object -Last 15 | ForEach-Object { Write-Host $_.Line } }; throw "$Method ended with code $code, see $Log" }
}
function Resolve-Player([string]$Player, [string]$Project) {
    if (-not $Player) { $Player = Join-Path $Project 'Builds\Release\MissileCircus.exe' }
    if (-not (Test-Path $Player)) { throw "Player not found: $Player  (run Scripts/build.ps1)" }
    (Resolve-Path $Player).Path
}
# Runs the player with a visible window and returns its exit code. The working directory is the project, so relative report paths work.
function Invoke-Player([string]$Player, [string[]]$Arguments, [string]$Log, [int]$TimeoutSec, [string]$Project) { Invoke-Process $Player ($Arguments + @('-logFile', $Log)) $TimeoutSec $Project }
