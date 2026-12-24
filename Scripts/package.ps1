<# Packs Builds/Release into a versioned ZIP, writes its SHA256, then unpacks it to a temporary folder and starts it from there. #>
param([string]$ProjectPath, [string]$ReportDir, [string]$OutputDir, [switch]$SkipLaunch, [int]$TimeoutSec = 300)
. "$PSScriptRoot\common.ps1"
$root = Resolve-Project $ProjectPath; $reports = New-ReportDir $ReportDir $root; $exe = Resolve-Player '' $root; $src = Split-Path $exe; $b = Get-Content (Join-Path $src 'BuildInfo.json') -Raw | ConvertFrom-Json
if ($b.configuration -ne 'Release') { throw "Not a Release build: $($b.configuration)" }; if ($b.commit -match '\+local|N/A') { throw "The build does not match a commit: $($b.commit)" }
if (-not $OutputDir) { $OutputDir = Join-Path $root 'Builds\Package' }; if (-not (Test-Path $OutputDir)) { New-Item -ItemType Directory $OutputDir | Out-Null }
$name = "MissileCircus-$($b.version)-win-x64"; $stage = Join-Path ([IO.Path]::GetTempPath()) ("mc_" + [guid]::NewGuid().ToString('N')); $dst = Join-Path $stage $name; New-Item -ItemType Directory $dst | Out-Null
try {
    # debug leftovers that must not ship
    Get-ChildItem $src | Where-Object { $_.Name -notmatch 'DoNotShip|BackUpThisFolder|\.pdb$|\.log$|\.json$' -or $_.Name -eq 'BuildInfo.json' } | Copy-Item -Destination $dst -Recurse
    Get-ChildItem $dst -Recurse -File -Include *.log, *.pdb, *.png | Remove-Item
    foreach ($f in 'README.md', 'README.en.md') { $text = Join-Path $root "Scripts\package\$f"; if (Test-Path $text) { Copy-Item $text $dst } }
    Copy-Item (Join-Path $root 'LICENSE') (Join-Path $dst 'LICENSE.txt')
    $zip = Join-Path $OutputDir "$name.zip"; if (Test-Path $zip) { Remove-Item $zip }
    Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant(); [IO.File]::WriteAllText("$zip.sha256", "$hash  $name.zip`n")
    if (-not $SkipLaunch) {
        $test = Join-Path $stage 'unpacked'; [IO.Compression.ZipFile]::ExtractToDirectory($zip, $test); $app = Join-Path $test "$name\MissileCircus.exe"
        $code = Invoke-Process $app @('-screen-width', 1280, '-screen-height', 720, '-screen-fullscreen', 0, '--demo-time', 66, '--demo-paused', '--demo-capture', 'package_check.png', '--demo-size', '1280x720', '--demo-auto-exit', '--demo-mute', '-logFile', (Join-Path $reports 'package_check.log')) $TimeoutSec (Split-Path $app)
        if ($code -ne 0 -or -not (Test-Path (Join-Path (Split-Path $app) 'package_check.png'))) { throw "The unpacked player failed with code $code" }
        Copy-Item (Join-Path (Split-Path $app) 'package_check.png') (Join-Path $reports 'package_check.png') -Force; Write-Host 'Unpacked copy started, rendered and closed normally'
    }
    Write-Host ("{0}  {1:N1} MB  SHA256 {2}" -f "$name.zip", ((Get-Item $zip).Length / 1MB), $hash)
}
finally { if ($stage -and (Split-Path $stage -Leaf) -match '^mc_[0-9a-f]{32}$' -and (Test-Path $stage)) { Remove-Item $stage -Recurse -Force } }
