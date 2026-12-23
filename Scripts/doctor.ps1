<# Checks tools, GPU and project, and writes Reports/environment.json. Changes nothing. #>
param([string]$ProjectPath, [string]$UnityPath, [string]$ReportDir, [int]$TimeoutSec = 90)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $reports = New-ReportDir $ReportDir $root; $problems = @()
function Try-Get([scriptblock]$b) { try { & $b } catch { $null } }
$cli = Try-Get { (Get-Command unity -ErrorAction Stop) }; $cliVersion = if ($cli) { Try-Get { ((& unity --version) | Out-String).Trim() } }
$doctor = $null; if ($cli) { $doctor = Try-Get { ((& unity doctor) | Out-String) -replace '\x1b\[[0-9;]*m', '' } }
$unity = Try-Get { Resolve-Unity $UnityPath $root }; if (-not $unity) { $problems += "Unity $(Get-ProjectVersion $root) not found" }
$gpu = Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch 'Basic|Remote|Virtual' } | ForEach-Object { [ordered]@{ name = $_.Name; driver = $_.DriverVersion } }
$vram = Try-Get { $o = & nvidia-smi --query-gpu=memory.total '--format=csv,noheader,nounits' 2>$null; if ($LASTEXITCODE -eq 0 -and $o) { [int]($o | Select-Object -First 1) } }
$os = Get-CimInstance Win32_OperatingSystem; $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$manifest = Get-Content (Join-Path $root 'Packages\manifest.json') -Raw | ConvertFrom-Json; $deps = [ordered]@{}; foreach ($p in $manifest.dependencies.PSObject.Properties) { if ($p.Name -notmatch '^com\.unity\.modules\.') { $deps[$p.Name] = $p.Value } }
$module = $unity -and (Test-Path (Join-Path (Split-Path $unity) 'Data\PlaybackEngines\windowsstandalonesupport')); if ($unity -and -not $module) { $problems += 'Windows build support is missing' }
$free = [math]::Round((Get-PSDrive ($root.Substring(0, 1))).Free / 1GB, 1); if ($free -lt 20) { $problems += "only $free GB free on the project drive" }
$info = [ordered]@{
    utc = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss'); os = "$($os.Caption) $($os.Version)"; cpu = $cpu.Name.Trim(); threads = $cpu.NumberOfLogicalProcessors; ram_gb = [math]::Round($os.TotalVisibleMemorySize / 1MB, 1)
    gpus = @($gpu); vram_mb = $vram; unity_cli = $cliVersion; unity_doctor_ok = if ($doctor) { -not ($doctor -match '(?i)\bfail(ed)?\b') } else { $null }; unity_version = Get-ProjectVersion $root; unity_found = [bool]$unity
    windows_support = [bool]$module; hdrp = $deps['com.unity.render-pipelines.high-definition']; packages = $deps; git = Try-Get { (& git --version) }; free_disk_gb = $free; project_locked = Test-ProjectLocked $root; problems = $problems
}
$out = Join-Path $reports 'environment.json'; [IO.File]::WriteAllText($out, (($info | ConvertTo-Json -Depth 5) + "`n"))
Write-Host "Unity $($info.unity_version): $(if ($unity) { 'found' } else { 'missing' })  CLI: $cliVersion  GPU: $(($gpu | ForEach-Object { $_.name }) -join ', ')  VRAM: $(if ($vram) { "$vram MB" } else { 'N/A' })"; Write-Host "Report: $out"
if ($problems.Count) { $problems | ForEach-Object { Write-Host "PROBLEM: $_" }; exit 1 }
