<#
.SYNOPSIS
The session trace of both games (UWSessionTraceRun, cleanup plan 2 phase E step E4b-0): starts the built player once per
game with -trace, waits for it to quit and keeps its trace.

.DESCRIPTION
Each run loads a copy of the game's fixed smoke save (D:\Ultima Underworld\SaveArchive\smoke\UW1 and
D:\Ultima Underworld 2\SaveArchive\smoke\UW2, or -Uw1Save / -Uw2Save; "none" skips a game) and plays the scripted minute
frame by frame. The traces go to -Out (default: %TEMP%\UnderworldRevisitedTrace) as trace-uw1.txt and trace-uw2.txt.
-Twice runs each game twice and says whether the two traces are the same (the run must repeat itself). -Against names a
folder with earlier traces: the first line where each game's trace differs is printed.

THE PICTURES (fewer hand tests T3, 2026-12-16): each run also leaves the screen at fixed seconds of the trace in
trace-<game>-shots\sNN.png (UWSessionTraceRun.ShotSeconds, a 960 x 600 window). With -Twice and -Against they are laid
over the other run's: a pixel counts as changed when one of its colours moved by more than -ShotTolerance, and every
picture with a change gets a diff picture in <Out>\shot-diffs (this run's picture darkened, the changed pixels red).
The earlier pictures are private baselines kept beside the traces (D102), never in the repository.

THE SOUNDS (T4, 2026-12-16): after each second that heard any, a line "sounds NN:" names what the game asked the sound
for (UWAudioService.Heard): e<n> an effect, e<n>+<offset> with an offset to its velocity, e<n>@<volume> at a place with
the volume its distance gave, "water" / "water off", "music <theme>" / "music off"; a repeat as "x<count>". The request,
not what the mixer took, so the lines repeat at the trace's own rate; they are compared with the rest. A music piece
ends on the trace's clock after as long as it plays on the AdLib (UWAudioService.ScriptedPieceEnds, 2026-12-16): the
sound thread ended it in real time, and the director's next theme came a second apart from run to run.

THE MESSAGES (2026-12-16): after the sounds, a line "said NN: ... | ..." with the lines the game wrote into its message
list during that second.

THE TWO SCHEMES (T3): each game is traced in the original control scheme (trace-<game>.txt, the trace compared since E4b)
and in the modern one (trace-<game>-modern.txt, its pictures with the modern screen); the two traces must be the same,
a scheme changes no rule. -Schemes original runs the first alone. The player starts minimized
(-Shown keeps it visible), so keys and clicks made at the computer meanwhile do not reach it. Works in Windows
PowerShell 5.1.

THE SETTINGS (2026-12-16): the player runs on the settings' defaults, only the installations and the save folder
come from the player's settings.json (UWUserSettings.UseDefaultsKeepingPlaces), so what was set at play - the minimap's
zoom, the layout of the game played last, the rules' switches - moves no picture and no line. Two are set apart from
the defaults: the combat log on (the save's COMBAT.GZ) and the recorded music off (no file of the player's music folder
decides when a theme changes). graphics.json is not read either (2026-12-17): the pictures are in the palette mode
of a first start, whatever the player chose last.

THE RUN WITHOUT UNITY (cleanup plan 2 G-f4c-2, 2026-12-20; D178 (a)): -Headless plays the same script once more per game
over the core alone (Tools\UWTraceRun, the game facade) into trace-<game>-headless.txt and compares it with the player's
original-scheme trace: the state lines and the lines said must be the same. Left out (D181 (a)): the frames the world
took to come up, the "sounds NN:" lines, the pictures and UWR.json's hash. The installations are -Uw1Install and
-Uw2Install (default D:\Ultima Underworld and D:\Ultima Underworld 2).

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunTrace.ps1 -Twice

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunTrace.ps1 -Headless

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
    [int]$ShotTolerance = 0,
    [string[]]$Schemes = @("original", "modern"),
    [switch]$Shown,
    [switch]$Headless,
    [string]$Uw1Install = "D:\Ultima Underworld",
    [string]$Uw2Install = "D:\Ultima Underworld 2"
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

function Invoke-Trace([string]$Game, [string]$Save, [string]$Report, [string]$Scheme) {
    if (Test-Path $Report) { Remove-Item $Report -Force }
    $Arguments = @("-trace", $Game, "-smoke-save", "`"$Save`"", "-trace-report", "`"$Report`"", "-trace-scheme", $Scheme)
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

function Compare-Trace([string]$Game, [string]$A, [string]$B, [string]$What, [string]$Mask = "", [string]$Drop = "") {
    $LinesA = Get-TraceBody $A
    $LinesB = Get-TraceBody $B
    if ($Drop -ne "") {
        $LinesA = @($LinesA | Where-Object { $_ -notmatch $Drop })
        $LinesB = @($LinesB | Where-Object { $_ -notmatch $Drop })
    }
    if ($Mask -ne "") {
        $LinesA = @($LinesA | ForEach-Object { $_ -replace $Mask, "" })
        $LinesB = @($LinesB | ForEach-Object { $_ -replace $Mask, "" })
    }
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

# The pictures laid over each other (T3): System.Drawing through a small C# class. Windows PowerShell 5.1 finds it in
# System.Drawing; PowerShell 7 forwards its types to System.Drawing.Common and System.Drawing.Primitives, whose own
# types (.NET 9 on) sit in System.Private.Windows.Core and .GdiPlus - those only where they exist.
$DrawingAssemblies = @("System.Drawing")
if ($PSVersionTable.PSEdition -eq "Core") {
    $DrawingAssemblies = @("System.Drawing.Common", "System.Drawing.Primitives")
    foreach ($Extra in @("System.Private.Windows.Core", "System.Private.Windows.GdiPlus")) {
        try { [void][Reflection.Assembly]::Load($Extra); $DrawingAssemblies += $Extra } catch { }
    }
}
Add-Type -ErrorAction Stop -ReferencedAssemblies $DrawingAssemblies -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class UWShotCompare
{
    // { changed pixels, all pixels }, or { -1, 0 } when the sizes differ. A changed picture leaves psDiff: the second
    // picture at a third of its brightness, the changed pixels red.
    public static long[] Compare(string psA, string psB, string psDiff, int piTolerance)
    {
        using (Bitmap lOA = new Bitmap(psA))
        using (Bitmap lOB = new Bitmap(psB))
        {
            if (lOA.Width != lOB.Width || lOA.Height != lOB.Height)
                return new long[] { -1, 0 };

            byte[] lyA = Read(lOA);
            byte[] lyB = Read(lOB);
            byte[] lyDiff = new byte[lyA.Length];
            long llChanged = 0;

            for (int liAt = 0; liAt < lyA.Length; liAt += 4)
            {
                int liMost = Math.Max(Math.Abs(lyA[liAt] - lyB[liAt]),
                    Math.Max(Math.Abs(lyA[liAt + 1] - lyB[liAt + 1]), Math.Abs(lyA[liAt + 2] - lyB[liAt + 2])));

                if (liMost > piTolerance)
                {
                    llChanged++;
                    lyDiff[liAt] = 0;
                    lyDiff[liAt + 1] = 0;
                    lyDiff[liAt + 2] = 255;
                }
                else
                {
                    lyDiff[liAt] = (byte)(lyB[liAt] / 3);
                    lyDiff[liAt + 1] = (byte)(lyB[liAt + 1] / 3);
                    lyDiff[liAt + 2] = (byte)(lyB[liAt + 2] / 3);
                }

                lyDiff[liAt + 3] = 255;
            }

            if (llChanged > 0)
                Write(lyDiff, lOA.Width, lOA.Height, psDiff);

            return new long[] { llChanged, (long)lOA.Width * lOA.Height };
        }
    }

    private static byte[] Read(Bitmap pOBitmap)
    {
        Rectangle lORect = new Rectangle(0, 0, pOBitmap.Width, pOBitmap.Height);
        BitmapData lOData = pOBitmap.LockBits(lORect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] lyBytes = new byte[pOBitmap.Width * pOBitmap.Height * 4];

        try
        {
            for (int liRow = 0; liRow < pOBitmap.Height; liRow++)
                Marshal.Copy(new IntPtr(lOData.Scan0.ToInt64() + (long)liRow * lOData.Stride), lyBytes, liRow * pOBitmap.Width * 4, pOBitmap.Width * 4);
        }
        finally
        {
            pOBitmap.UnlockBits(lOData);
        }

        return lyBytes;
    }

    private static void Write(byte[] pyBytes, int piWidth, int piHeight, string psFile)
    {
        using (Bitmap lOBitmap = new Bitmap(piWidth, piHeight, PixelFormat.Format32bppArgb))
        {
            BitmapData lOData = lOBitmap.LockBits(new Rectangle(0, 0, piWidth, piHeight), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

            try
            {
                for (int liRow = 0; liRow < piHeight; liRow++)
                    Marshal.Copy(pyBytes, liRow * piWidth * 4, new IntPtr(lOData.Scan0.ToInt64() + (long)liRow * lOData.Stride), piWidth * 4);
            }
            finally
            {
                lOBitmap.UnlockBits(lOData);
            }

            lOBitmap.Save(psFile, ImageFormat.Png);
        }
    }
}
"@

# The pictures of two runs (T3): each of the first run's against the second's; the changed ones named with their share
# and their diff picture.
function Compare-Shots([string]$Game, [string]$DirA, [string]$DirB, [string]$What, [string]$DiffTag) {
    if (-not (Test-Path $DirA)) { Write-Host "${Game}: no pictures at $DirA to compare with."; return $true }
    if (-not (Test-Path $DirB)) { Write-Host "${Game}: no pictures in this run ($DirB)."; return $false }
    $DiffDir = Join-Path $Out "shot-diffs"
    New-Item -ItemType Directory -Force $DiffDir | Out-Null
    $Changed = @()
    $Count = 0
    foreach ($Shot in @(Get-ChildItem $DirA -Filter "s*.png" | Sort-Object Name)) {
        $Count++
        $Other = Join-Path $DirB $Shot.Name
        if (-not (Test-Path $Other)) { $Changed += "  $($Shot.BaseName): not in the second run"; continue }
        $Diff = Join-Path $DiffDir ("$Game-$DiffTag-" + $Shot.BaseName + ".png")
        if (Test-Path $Diff) { Remove-Item $Diff -Force }
        $Result = [UWShotCompare]::Compare($Shot.FullName, $Other, $Diff, $ShotTolerance)
        if ($null -eq $Result -or $Result.Count -ne 2) { throw "The pictures could not be compared ($($Shot.Name))." }
        if ($Result[0] -lt 0) { $Changed += "  $($Shot.BaseName): the sizes differ"; continue }
        if ($Result[0] -gt 0) {
            $Share = [string]::Format([Globalization.CultureInfo]::InvariantCulture, "{0:0.000}", 100.0 * $Result[0] / $Result[1])
            $Changed += "  $($Shot.BaseName): $($Result[0]) pixels changed ($Share %), $Diff"
        }
    }
    if ($Count -eq 0) { Write-Host "${Game}: no pictures at $DirA to compare with."; return $true }
    if ($Changed.Count -eq 0) { Write-Host "${Game}: ${What}: the pictures are the same ($Count)."; return $true }
    Write-Host "${Game}: ${What}: $($Changed.Count) of $Count pictures changed:"
    $Changed | ForEach-Object { Write-Host $_ }
    return $false
}

# A run's pictures folder beside its trace.
function Get-ShotDir([string]$Report) {
    return Join-Path (Split-Path -Parent $Report) ([IO.Path]::GetFileNameWithoutExtension($Report) + "-shots")
}

$AllWell = $true

foreach ($Run in @(@{ Game = "uw1"; Save = $Uw1Save; Install = $Uw1Install }, @{ Game = "uw2"; Save = $Uw2Save; Install = $Uw2Install })) {
    if ($Run.Save -eq "") { Write-Host "$($Run.Game): no save given, skipped."; continue }

    $Reports = @{}

    foreach ($Scheme in $Schemes) {
        $Tag = if ($Scheme -eq "original") { "" } else { "-" + $Scheme }
        $Label = $Run.Game + $Tag
        $Report = Join-Path $Out ("trace-" + $Run.Game + $Tag + ".txt")
        Write-Host "${Label}: tracing..."
        if (-not (Invoke-Trace $Run.Game $Run.Save $Report $Scheme)) { $AllWell = $false; continue }
        $Reports[$Scheme] = $Report
        if ($Scheme -eq "original") { Get-Content $Report | Write-Host }

        if ($Twice) {
            $Second = Join-Path $Out ("trace-" + $Run.Game + $Tag + "-again.txt")
            Write-Host "${Label}: tracing again..."
            if (-not (Invoke-Trace $Run.Game $Run.Save $Second $Scheme)) { $AllWell = $false; continue }
            if (-not (Compare-Trace $Label $Report $Second "the two runs")) { $AllWell = $false }
            if (-not (Compare-Shots $Label (Get-ShotDir $Report) (Get-ShotDir $Second) "the two runs" "twice")) { $AllWell = $false }
        }

        if ($Against -ne "") {
            $Earlier = Join-Path $Against ("trace-" + $Run.Game + $Tag + ".txt")
            if (Test-Path $Earlier) {
                Compare-Trace $Label $Earlier $Report "the earlier trace and this one" | Out-Null
                Compare-Shots $Label (Get-ShotDir $Earlier) (Get-ShotDir $Report) "the earlier run and this one" "against" | Out-Null
            }
            else { Write-Host "${Label}: no earlier trace at $Earlier." }
        }
    }

    if ($Headless -and $Reports.ContainsKey("original")) {
        $Bare = Join-Path $Out ("trace-" + $Run.Game + "-headless.txt")
        if (Test-Path $Bare) { Remove-Item $Bare -Force }
        Write-Host "$($Run.Game)-headless: tracing without Unity..."
        & dotnet run --project (Join-Path $ProjectRoot "Tools\UWTraceRun") -v q -- "$($Run.Install)" $Run.Game "$($Run.Save)" "$Bare" | Out-Null
        if (-not (Test-Path $Bare)) { Write-Host "$($Run.Game)-headless: no trace written."; $AllWell = $false }
        elseif (-not (Compare-Trace $Run.Game $Reports["original"] $Bare "the player's trace and the one without Unity (sounds, world-up frames and UWR.json left out)" "^world up after \d+ frames; | UWR\.json [0-9A-F]+" "^sounds \d+:")) { $AllWell = $false }
    }

    if ($Reports.ContainsKey("original") -and $Reports.ContainsKey("modern")) {
        # UWR.json, the port's own file beside the save, holds the modern action bar, which the modern scheme captures
        # anew when saving: its hash is left out here and told apart (Todo: the classic save wrote an empty bar, 2026-12-16).
        if (-not (Compare-Trace $Run.Game $Reports["original"] $Reports["modern"] "the original and the modern scheme's traces (UWR.json left out)" " UWR\.json [0-9A-F]+")) { $AllWell = $false }
        $JsonA = Select-String -Path $Reports["original"] -Pattern "UWR\.json ([0-9A-F]+)" | ForEach-Object { $_.Matches[0].Groups[1].Value }
        $JsonB = Select-String -Path $Reports["modern"] -Pattern "UWR\.json ([0-9A-F]+)" | ForEach-Object { $_.Matches[0].Groups[1].Value }
        if ("$JsonA" -ne "$JsonB") { Write-Host "$($Run.Game): UWR.json differs between the schemes ($JsonA, $JsonB)." }
    }

    Write-Host ""
}

if ($AllWell) { exit 0 } else { exit 1 }
