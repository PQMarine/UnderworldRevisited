<#
.SYNOPSIS
The session trace of both games (UWSessionTraceRun, cleanup plan 2 phase E step E4b-0): starts the built player once per
game with -trace, waits for it to quit and keeps its trace.

.DESCRIPTION
Each run loads a copy of the game's fixed smoke save (D:\Ultima Underworld\SaveArchive\smoke\UW1 and
D:\Ultima Underworld 2\SaveArchive\smoke\UW2, or -Uw1Save / -Uw2Save; "none" skips a game) and plays the scripted minute
frame by frame. The traces go to -Out (default: %TEMP%\UnderworldRevisitedTrace) as trace-uw1.txt and trace-uw2.txt.
-Twice runs each game twice and says whether the two traces are the same (the run must repeat itself). -Against names a
folder with earlier traces: the first line where each game's trace differs is printed. The player starts minimized
(-Shown keeps it visible), so keys and clicks made at the computer meanwhile do not reach it. Works in Windows
PowerShell 5.1.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunTrace.ps1 -Twice

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunTrace.ps1 -Out C:\Temp\after -Against C:\Temp\before
#>
param(
    [string]$Uw1Save = "",
    [string]$Uw2Save = "",
    [string]$Player = "",
    [string]$Out = "",
    [string]$Against = "",
    [switch]$Twice,
    [int]$TimeoutSeconds = 300,
    [switch]$Shown
)

$ProjectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

if ($Uw1Save -eq "") { $Uw1Save = "D:\Ultima Underworld\SaveArchive\smoke\UW1" }
if ($Uw2Save -eq "") { $Uw2Save = "D:\Ultima Underworld 2\SaveArchive\smoke\UW2" }
if ($Uw1Save -eq "none") { $Uw1Save = "" }
if ($Uw2Save -eq "none") { $Uw2Save = "" }
if ($Player -eq "") { $Player = Join-Path $ProjectRoot "Build\UR.exe" }
if ($Out -eq "") { $Out = Join-Path $env:TEMP "UnderworldRevisitedTrace" }

if (-not (Test-Path $Player)) { throw "No player at $Player - build it first." }
if (Get-Process -Name "UR" -ErrorAction SilentlyContinue) { throw "UR.exe is running - close it first." }

New-Item -ItemType Directory -Force $Out | Out-Null

function Invoke-Trace([string]$Game, [string]$Save, [string]$Report) {
    if (Test-Path $Report) { Remove-Item $Report -Force }
    $Arguments = @("-trace", $Game, "-smoke-save", "`"$Save`"", "-trace-report", "`"$Report`"")
    # Minimized (2026-12-07): without the focus no key or click of whoever works meanwhile reaches the run. -Shown
    # keeps it visible.
    if ($Shown) {
        $Process = Start-Process -FilePath $Player -ArgumentList $Arguments -PassThru
    } else {
        $Process = Start-Process -FilePath $Player -ArgumentList $Arguments -PassThru -WindowStyle Minimized
    }
    if (-not $Process.WaitForExit($TimeoutSeconds * 1000)) {
        $Process.Kill()
        Write-Host "${Game}: did not finish within $TimeoutSeconds s, stopped."
        return $false
    }
    if (-not (Test-Path $Report)) {
        Write-Host "${Game}: no trace written (exit code $($Process.ExitCode))."
        return $false
    }
    return $true
}

# The trace's lines without the header (its version and save), for comparing.
function Get-TraceBody([string]$File) {
    return @(Get-Content $File | Select-Object -Skip 2)
}

function Compare-Trace([string]$Game, [string]$A, [string]$B, [string]$What) {
    $LinesA = Get-TraceBody $A
    $LinesB = Get-TraceBody $B
    $Count = [Math]::Max($LinesA.Count, $LinesB.Count)
    for ($At = 0; $At -lt $Count; $At++) {
        $LineA = if ($At -lt $LinesA.Count) { $LinesA[$At] } else { "(none)" }
        $LineB = if ($At -lt $LinesB.Count) { $LinesB[$At] } else { "(none)" }
        if ($LineA -ne $LineB) {
            Write-Host "${Game}: ${What} differ from line $($At + 3):"
            Write-Host "  $LineA"
            Write-Host "  $LineB"
            return $false
        }
    }
    Write-Host "${Game}: ${What} are the same ($Count lines)."
    return $true
}

$AllWell = $true

foreach ($Run in @(@{ Game = "uw1"; Save = $Uw1Save }, @{ Game = "uw2"; Save = $Uw2Save })) {
    if ($Run.Save -eq "") { Write-Host "$($Run.Game): no save given, skipped."; continue }

    $Report = Join-Path $Out ("trace-" + $Run.Game + ".txt")
    Write-Host "$($Run.Game): tracing..."
    if (-not (Invoke-Trace $Run.Game $Run.Save $Report)) { $AllWell = $false; continue }
    Get-Content $Report | Write-Host

    if ($Twice) {
        $Second = Join-Path $Out ("trace-" + $Run.Game + "-again.txt")
        Write-Host "$($Run.Game): tracing again..."
        if (-not (Invoke-Trace $Run.Game $Run.Save $Second)) { $AllWell = $false; continue }
        if (-not (Compare-Trace $Run.Game $Report $Second "the two runs")) { $AllWell = $false }
    }

    if ($Against -ne "") {
        $Earlier = Join-Path $Against ("trace-" + $Run.Game + ".txt")
        if (Test-Path $Earlier) { Compare-Trace $Run.Game $Earlier $Report "the earlier trace and this one" | Out-Null }
        else { Write-Host "$($Run.Game): no earlier trace at $Earlier." }
    }

    Write-Host ""
}

if ($AllWell) { exit 0 } else { exit 1 }
