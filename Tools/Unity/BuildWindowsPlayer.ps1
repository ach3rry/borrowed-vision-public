# BuildWindowsPlayer.ps1 - build the Windows player via Tools build entry (#6).
# Hardened per PR #49 review, following the proven RebuildScene.ps1/RunEditTests.ps1 patterns:
# space-safe quoted args, unique log name (timestamp+PID), explicit -buildTarget,
# batch completion + build success markers, this-run artifact freshness check.
# ASCII only (PowerShell 5.1 reads non-BOM UTF-8 as GBK). Run from repo root.
param(
  [string]$UnityPath = "D:\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe",
  [ValidatePattern('^[A-Za-z0-9_][A-Za-z0-9_.-]*$')][string]$RoundName = "build",
  [ValidateRange(5, 7200)][int]$TimeoutSeconds = 2400
)
$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $UnityPath)) { throw "Unity not found: $UnityPath" }
if (-not (Test-Path -LiteralPath "Game/ProjectSettings")) { throw "Run from repo root (Game/ProjectSettings missing)." }

$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff') + "-$PID"
$logDir = "Game/Logs/Unity/$RoundName"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$logFile = Join-Path $logDir "build-$stamp.log"

$lockPath = "Game/Temp/UnityLockfile"
if (Test-Path -LiteralPath $lockPath) {
  try {
    $lock = [IO.File]::Open($lockPath, 'Open', 'Read', 'None')
    $lock.Dispose()
  } catch [IO.IOException] {
    if (Test-Path -LiteralPath $lockPath) { throw "BorrowedVision is locked. Close its editor or wait for its batch job." }
  }
}

Write-Output "LOG: $logFile"
# Quote path-carrying args the RebuildScene.ps1 way: Start-Process joins the array with
# spaces, so embedded quotes are what protects paths containing spaces.
$unityArgs = @(
  "-batchmode", "-nographics", "-quit",
  "-buildTarget", "Win64",
  "-projectPath", ('"' + (Resolve-Path "Game").Path + '"'),
  "-executeMethod", "Group9.MVD.Editor.BuildEntry.BuildWindows",
  "-logFile", ('"' + $logFile + '"')
)
$runStart = Get-Date
$process = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -PassThru -NoNewWindow
$timedOut = $false
try {
  if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    $timedOut = $true
    try { $process.Kill() } catch { if (-not $process.HasExited) { throw } }
    $null = $process.WaitForExit(10000)
  }
  $exitCode = $process.ExitCode
} finally {
  $process.Dispose()
}
if ($null -eq $exitCode) { $exitCode = 1 }   # rare launch race: treat unknown exit as failure, rerun
Write-Output "UNITY_EXIT=$exitCode"
if ($timedOut) { throw "Build TIMED OUT after ${TimeoutSeconds}s (process killed). See $logFile" }

if (-not (Test-Path -LiteralPath $logFile -PathType Leaf)) { throw "Unity produced no log at $logFile" }
$completed = Select-String -LiteralPath $logFile -SimpleMatch "Exiting batchmode successfully now!" -Quiet
$successMarker = Select-String -LiteralPath $logFile -SimpleMatch "[BuildEntry] BUILD_SUCCEEDED" -Quiet
$verifiedMarker = Select-String -LiteralPath $logFile -SimpleMatch "[BuildEntry] BUILD_VERIFIED" -Quiet
$failureLines = @(Select-String -LiteralPath $logFile -Pattern "Build Finished, Result: Failure|error CS|BuildFailedException|Construction failed" |
  Select-Object -First 6 | ForEach-Object { $_.Line })
if ($exitCode -ne 0) {
  # Unity 6000.6 sometimes crashes during editor shutdown after a completed build
  # (Curl error 42 / mono abort threads) and returns 1. Accept only a fully verified
  # success: completion + success marker + artifact verification + no failure lines.
  if ($completed -and $successMarker -and $verifiedMarker -and $failureLines.Count -eq 0) {
    Write-Warning "Unity exited $exitCode after a verified successful build (known shutdown crash); artifact checked below."
  } else {
    if ($failureLines.Count -gt 0) { throw ("BUILD FAILED:`n" + ($failureLines -join "`n") + "`nSee $logFile") }
    throw "Build failed (exit $exitCode). See $logFile"
  }
} else {
  # An executeMethod can log an exception and still exit 0: gate on all success markers.
  if (-not $completed) { throw "Unity did not report completion of batch mode. See $logFile" }
  if (-not $successMarker) { throw "BuildEntry did not log its success marker although exit was 0. See $logFile" }
  if (-not $verifiedMarker) { throw "BuildEntry did not verify the artifact although exit was 0. See $logFile" }
}

# Freshness check: a leftover exe from an earlier build must not pass as this run's artifact.
$exe = "Game/Builds/Windows/BorrowedVision.exe"
if (-not (Test-Path -LiteralPath $exe)) { throw "Build claimed success, but $exe missing. See $logFile" }
$exeItem = Get-Item -LiteralPath $exe
$dataDir = "Game/Builds/Windows/BorrowedVision_Data"
# Unity may leave the player stub exe untouched on an incremental build; the data
# files are what get rewritten. Accept the newest write time of exe + data as freshness.
$newest = $exeItem.LastWriteTime
if (Test-Path -LiteralPath $dataDir) {
  $dataNewest = Get-ChildItem -Recurse -File -LiteralPath $dataDir |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if ($dataNewest -and $dataNewest.LastWriteTime -gt $newest) { $newest = $dataNewest.LastWriteTime }
}
if ($newest -lt $runStart) {
  throw ("Stale artifact: newest exe/data written " + $newest.ToString("s") +
    ", before this run started " + $runStart.ToString("s") + ". See $logFile")
}
$sizeMb = [math]::Round((Get-ChildItem -Recurse -File -LiteralPath $dataDir | Measure-Object -Property Length -Sum).Sum / 1MB, 1)
Write-Output ("ARTIFACT={0} SIZE_BYTES={1}" -f $exeItem.FullName, $exeItem.Length)
Write-Output "BUILD_DATA_MB=$sizeMb"
Write-Output "LOG: $logFile"
exit 0
