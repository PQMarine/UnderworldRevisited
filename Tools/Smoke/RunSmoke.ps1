<#
.SYNOPSIS
The smoke run of both games (UWSmokeRun): starts the built player once per game with
-smoke, waits for it to quit and prints its report.

.DESCRIPTION
The player starts minimized (-Shown keeps it visible; screenshots always show it), so keys and clicks made at the
computer meanwhile do not reach it. Each run copies the given save into a scratch folder of the player's cache, so the save slots are never touched,
and the settings are not written while it runs. Without a save the game's FIXED SMOKE SAVE is taken
(so the run does not change with the test slots): D:\Ultima Underworld\SaveArchive\smoke\UW1 and
D:\Ultima Underworld 2\SaveArchive\smoke\UW2; -Uw1Save none or -Uw2Save none skips a game. Exit code 0 when every
run passed. Works in Windows PowerShell 5.1.

-Only runs single parts, for work on them: talk, classic, modern, traps, saves ... (UWSmokePlan; a wrong name lists
them all). The start and the load are always run. What counts before a merge is the whole run.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunSmoke.ps1

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunSmoke.ps1 -Uw1Save "D:\Ultima Underworld\UNDEROM1\SAVE4" -Uw2Save none

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunSmoke.ps1 -Only "talk,traps"

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunSmoke.ps1 -Shots "C:\Temp\shots"
(screenshots of the classic screen, the map, the conversation, the modern scheme and Classic Wide per game)
#>
param(
    [string]$Uw1Save = "",
    [string]$Uw2Save = "",
    [string]$Player = "",
    [string]$Shots = "",
    [string]$Only = "",
    [int]$TimeoutSeconds = 300,
    [switch]$Shown
)

$ProjectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

if ($Uw1Save -eq "") { $Uw1Save = "D:\Ultima Underworld\SaveArchive\smoke\UW1" }
if ($Uw2Save -eq "") { $Uw2Save = "D:\Ultima Underworld 2\SaveArchive\smoke\UW2" }
if ($Uw1Save -eq "none") { $Uw1Save = "" }
if ($Uw2Save -eq "none") { $Uw2Save = "" }

if ($Player -eq "") { $Player = Join-Path $ProjectRoot "Build\UR.exe" }

if (-not (Test-Path $Player)) { throw "No player at $Player - build it first." }

if (Get-Process -Name "UR" -ErrorAction SilentlyContinue) { throw "UR.exe is running - close it first." }

$ReportFolder = Join-Path $env:TEMP "UnderworldRevisitedSmoke"
New-Item -ItemType Directory -Force $ReportFolder | Out-Null

$AllPassed = $true

foreach ($Run in @(@{ Game = "uw1"; Save = $Uw1Save }, @{ Game = "uw2"; Save = $Uw2Save })) {
    if ($Run.Save -eq "") {
        Write-Host "$($Run.Game): no save given, skipped."
        continue
    }

    $Report = Join-Path $ReportFolder ("smoke-" + $Run.Game + ".txt")

    if (Test-Path $Report) { Remove-Item $Report -Force }

    Write-Host "$($Run.Game): running..."
    $Arguments = @("-smoke", $Run.Game, "-smoke-save", "`"$($Run.Save)`"", "-smoke-report", "`"$Report`"")
    if ($Shots -ne "") { $Arguments += @("-smoke-shots", "`"$Shots`"") }
    if ($Only -ne "") { $Arguments += @("-smoke-only", "`"$Only`"") }
    # Minimized: without the focus no key or click of whoever works meanwhile reaches the run (the smoke
    # keeps running in the background itself). Shown with -Shown, and always for screenshots.
    if ($Shown -or $Shots -ne "") {
        $Process = Start-Process -FilePath $Player -ArgumentList $Arguments -PassThru
    } else {
        $Process = Start-Process -FilePath $Player -ArgumentList $Arguments -PassThru -WindowStyle Minimized
    }

    if (-not $Process.WaitForExit($TimeoutSeconds * 1000)) {
        $Process.Kill()
        Write-Host "$($Run.Game): did not finish within $TimeoutSeconds s, stopped."
        $AllPassed = $false
        continue
    }

    if (Test-Path $Report) {
        Get-Content $Report | Write-Host
        if ($Process.ExitCode -ne 0) { $AllPassed = $false }
    } else {
        Write-Host "$($Run.Game): no report written (exit code $($Process.ExitCode))."
        $AllPassed = $false
    }

    Write-Host ""
}

if ($AllPassed) { Write-Host "Smoke: PASSED"; exit 0 } else { Write-Host "Smoke: FAILED"; exit 1 }
