param(
    [Parameter(Mandatory)][string]$UnityPath,
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_][A-Za-z0-9_.-]*$')][string]$RoundName,
    [string]$TestFilter,
    [ValidateSet('EditMode', 'PlayMode')][string]$TestPlatform = 'EditMode',
    # Extra Unity arguments appended at the end (e.g. a UI audit round name). Not quoted: pass plain tokens only.
    [string[]]$ExtraArguments = @(),
    # Windowed mode: drops -batchmode so the editor gets a real Game view. Required for anything that
    # reads the screen (ScreenCapture) or draws IMGUI, which is not rendered into a camera's target texture.
    [switch]$Windowed,
    [ValidateRange(5, 1800)][int]$TimeoutSeconds = 900
)

$ErrorActionPreference = 'Stop'
$unity = (Resolve-Path -LiteralPath $UnityPath).Path
# This script lives in <repo>/Tools/Unity; the Unity project is <repo>/Game.
$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$versionFiles = @(Get-Item -Path (Join-Path $repoRoot 'Game/ProjectSettings/ProjectVersion.txt') -ErrorAction SilentlyContinue)
if ($versionFiles.Count -ne 1) { throw 'Expected Unity project at <repo>/Game.' }
$project = Split-Path (Split-Path $versionFiles[0].FullName -Parent) -Parent
$logs = Join-Path $project "Logs/Unity/$RoundName"
New-Item -ItemType Directory -Path $logs -Force | Out-Null

$lockPath = Join-Path $project 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lockPath) {
    try {
        $handle = [IO.File]::Open($lockPath, 'Open', 'Read', 'None')
        $handle.Dispose()
    } catch [IO.FileNotFoundException] {
        # The editor can release and remove its own lock during this check.
    } catch [IO.IOException] {
        throw 'BorrowedVision is locked. Close its editor or wait for its batch job.'
    }
}

$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff') + "-$PID"
$logFile = Join-Path $logs "test-$stamp.log"
$resultXml = Join-Path $logs "result-$stamp.xml"

# NOTE: -runTests must NOT carry -quit (lesson #13): the test framework exits by itself and writes the XML.
$arguments = @()
if (!$Windowed) { $arguments += '-batchmode' }
$arguments += @('-projectPath', ('"' + $project + '"'), '-runTests',
    '-testPlatform', $TestPlatform, '-testResults', ('"' + $resultXml + '"'),
    '-logFile', ('"' + $logFile + '"'))
if ($TestFilter) { $arguments += @('-testFilter', $TestFilter) }
$arguments += @($ExtraArguments)

$windowStyle = if ($Windowed) { 'Normal' } else { 'Hidden' }
$process = Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle $windowStyle -PassThru
$timedOut = $false
try {
    if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
        $timedOut = $true
        try { $process.Kill() } catch { if (!$process.HasExited) { throw } }
        $null = $process.WaitForExit(10000)
    }
    $exitCode = $process.ExitCode
} finally {
    $process.Dispose()
}

Write-Output "UNITY_EXIT=$exitCode"
Write-Output "XML: $resultXml"
Write-Output "LOG: $logFile"
if ($timedOut) { throw "$TestPlatform tests TIMED OUT after ${TimeoutSeconds}s (process killed). See $logFile" }
if (!(Test-Path -LiteralPath $logFile -PathType Leaf)) { throw "Tests produced no log (exit $exitCode). See $logFile" }
$compileErrors = @(Select-String -LiteralPath $logFile -Pattern 'error CS\d+' | Select-Object -First 3 | ForEach-Object { $_.Line.Trim() })
if ($compileErrors.Count -gt 0) { throw ("COMPILE ERROR:`n" + ($compileErrors -join "`n") + "`nSee $logFile") }
if (!(Test-Path -LiteralPath $resultXml -PathType Leaf)) { throw "Tests produced no XML for this run (exit $exitCode). See $logFile" }

[xml]$result = Get-Content -LiteralPath $resultXml -Raw -Encoding UTF8
$run = $result.'test-run'
if ($null -eq $run) { throw "Expected NUnit test-run in $resultXml" }
foreach ($attribute in @('total', 'passed', 'failed', 'skipped', 'inconclusive')) {
    if ($run.GetAttribute($attribute) -notmatch '^\d+$') { throw "Invalid NUnit $attribute in $resultXml" }
}
Write-Output ("RESULT={0} TOTAL={1} PASSED={2} FAILED={3} SKIPPED={4} INCONCLUSIVE={5}" -f $run.result, $run.total, $run.passed, $run.failed, $run.skipped, $run.inconclusive)
Write-Output ("DURATION={0:N1}s" -f [double]$run.duration)
if ([int]$run.failed -gt 0) {
    . (Join-Path $PSScriptRoot 'TestTriage.ps1')
    Write-TestFailureTriage -Result $result
}

$completed = Select-String -LiteralPath $logFile -Pattern "^Test run completed\. Exiting with code $exitCode\b" -Quiet
if (!$completed) { Write-Output "VERDICT=FAIL"; throw "Test runner did not report completion with Unity exit $exitCode. See $logFile" }
if ($run.result -like 'Failed*' -and [int]$run.failed -gt 0 -and $exitCode -in @(0, 2)) { Write-Output "VERDICT=FAIL"; exit 8 }
# [Ignore] is used for capture-only tests that need a windowed editor. A suite with
# real passes and zero failures is still a successful run; an all-skipped suite is not.
$acceptable = $run.result -eq 'Passed' -or ([int]$run.passed -gt 0 -and [int]$run.failed -eq 0)
if ($exitCode -ne 0 -or !$acceptable -or [int]$run.passed -le 0 -or
    ([int]$run.passed + [int]$run.skipped) -ne [int]$run.total -or
    [int]$run.failed -ne 0 -or [int]$run.inconclusive -ne 0) {
    Write-Output "VERDICT=FAIL"
    throw "No successful test run (exit $exitCode). Check counts and result in $resultXml"
}
Write-Output "VERDICT=PASS"
exit 0
