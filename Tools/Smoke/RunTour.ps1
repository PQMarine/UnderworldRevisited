<#
.SYNOPSIS
The tour of the built game through every level of both games (UWSmokeTour): once in the palette picture, once in Remastered.

.DESCRIPTION
Starts the player once per game with the smoke run's part "tour", from the game's fixed smoke save. On every level it stands
on squares spread over the level and looks to the four sides. A level fails when the log gets an error there, when a view
shows no world or a missing shader, or when the scene no longer shows what the core keeps. The settings and graphics are the
defaults, so nothing depends on what the player set, and nothing is written into the player's files.

The pictures go to -Out (default: %TEMP%\UnderworldRevisitedTour): the fullest view of every level and the places of
tour-places.txt, each in both looks at the same moment, and index.html to leaf through them. They show the game's art: for
the one who owns the games, not to be published. The reports are smoke-tour-uw1.txt and smoke-tour-uw2.txt there.

-Games uw1 or uw2 runs one game. The player starts minimized (-Shown keeps it visible). Exit code 0 when every level passed.
Works in Windows PowerShell 5.1.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\RunTour.ps1 -Out "D:\Tour"
#>
param(
    [string[]]$Games = @("uw1", "uw2"),
    [string]$Uw1Save = "D:\Ultima Underworld\SaveArchive\smoke\UW1",
    [string]$Uw2Save = "D:\Ultima Underworld 2\SaveArchive\smoke\UW2",
    [string]$Player = "",
    [string]$Out = "",
    [string]$Places = "",
    [int]$TimeoutSeconds = 1600,
    [switch]$Shown
)

$ProjectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

if ($Player -eq "") { $Player = Join-Path $ProjectRoot "Build\UR.exe" }
if ($Out -eq "") { $Out = Join-Path $env:TEMP "UnderworldRevisitedTour" }
if ($Places -eq "") { $Places = Join-Path $PSScriptRoot "tour-places.txt" }

if (-not (Test-Path $Player)) { throw "No player at $Player - build it first." }
if (Get-Process -Name "UR" -ErrorAction SilentlyContinue) { throw "UR.exe is running - close it first." }

New-Item -ItemType Directory -Force $Out | Out-Null

$Titles = @{ uw1 = "Ultima Underworld"; uw2 = "Ultima Underworld II" }
$Saves = @{ uw1 = $Uw1Save; uw2 = $Uw2Save }
$AllPassed = $true

foreach ($Game in $Games) {
    $Report = Join-Path $Out "smoke-tour-$Game.txt"

    # The pictures of a tour before are not this one's.
    Get-ChildItem $Out -Filter "$Game-*.jpg" | Remove-Item
    foreach ($Old in @($Report, (Join-Path $Out "tour-$Game.txt"))) { if (Test-Path $Old) { Remove-Item $Old } }

    $Arguments = @("-smoke", $Game, "-smoke-save", "`"$($Saves[$Game])`"", "-smoke-report", "`"$Report`"",
        "-smoke-only", "tour", "-smoke-tour-places", "`"$Places`"", "-smoke-shots", "`"$Out`"")

    $Style = if ($Shown) { "Normal" } else { "Minimized" }
    $Process = Start-Process -FilePath $Player -ArgumentList $Arguments -PassThru -WindowStyle $Style

    if (-not $Process.WaitForExit($TimeoutSeconds * 1000)) {
        $Process.Kill()
        Write-Host "${Game}: did not finish within $TimeoutSeconds s, stopped."
        $AllPassed = $false
        continue
    }

    if (-not (Test-Path $Report)) {
        Write-Host "${Game}: no report written (exit code $($Process.ExitCode))."
        $AllPassed = $false
        continue
    }

    if ($Process.ExitCode -ne 0) { $AllPassed = $false }

    Write-Host "${Game}:"
    Get-Content $Report | Where-Object { $_ -match "^(Result|FAIL|LATE)|^  \S" } | Write-Host
}

# ------------------------------------------------- The page

function Get-Pair([string]$File, [string]$Name) {
    $Safe = [System.Net.WebUtility]::HtmlEncode($Name)
    return "<figure><figcaption>$Safe</figcaption><div class=pair>" +
        "<img loading=lazy src=`"$File-palette.jpg`" alt=`"$Safe, Palette`">" +
        "<img loading=lazy src=`"$File-remastered.jpg`" alt=`"$Safe, Remastered`"></div></figure>"
}

$Page = New-Object System.Collections.Generic.List[string]
$Page.Add("<!DOCTYPE html><html lang=en><meta charset=utf-8><meta name=viewport content=`"width=device-width`"><title>Tour</title><style>")
$Page.Add("body{margin:0 auto;max-width:1500px;padding:16px;background:#15130f;color:#e6dcc6;font:16px/1.4 system-ui}")
$Page.Add("h1{font-size:26px}h2{font-size:19px;margin-top:36px;color:#c9a961}figure{margin:0 0 26px}figcaption{margin-bottom:6px}")
$Page.Add(".pair{display:grid;grid-template-columns:1fr 1fr;gap:8px}img{width:100%;aspect-ratio:8/5;background:#000;cursor:zoom-in}")
$Page.Add("nav a{color:#c9a961;margin-right:18px}#big{position:fixed;inset:0;background:#000d;display:none;place-items:center;cursor:zoom-out}")
$Page.Add("#big.on{display:grid}#big img{width:auto;max-width:100vw;max-height:94vh;aspect-ratio:auto;cursor:inherit}#big p{margin:0}</style>")
$Page.Add("<h1>The tour</h1><p>Left the palette picture, right Remastered, the same moment. A click enlarges, the arrow keys leaf on.</p><nav>")

$Body = New-Object System.Collections.Generic.List[string]

foreach ($Game in @("uw1", "uw2")) {
    $List = Join-Path $Out "tour-$Game.txt"
    if (-not (Test-Path $List)) { continue }

    $Rows = Get-Content $List -Encoding UTF8 | ForEach-Object { $Parts = $_.Split("|"); [pscustomobject]@{ Kind = $Parts[0]; Level = $Parts[1]; File = $Parts[2]; Name = $Parts[3] } }

    foreach ($Kind in @(@("place", "the places"), @("level", "every level"))) {
        $Id = "$Game-$($Kind[0])"
        $Page.Add("<a href=`"#$Id`">$($Titles[$Game]): $($Kind[1])</a>")
        $Body.Add("<h2 id=`"$Id`">$($Titles[$Game]): $($Kind[1])</h2>")
        foreach ($Row in ($Rows | Where-Object { $_.Kind -eq $Kind[0] })) {
            $Name = if ($Row.Kind -eq "place") { "$($Row.Name) (level $($Row.Level))" } else { $Row.Name }
            $Body.Add((Get-Pair $Row.File $Name))
        }
    }
}

$Page.Add("</nav>")
$Page.AddRange($Body)
$Page.Add("<div id=big><p></p><img alt=`"`"></div><script>")
$Page.Add("const all=[...document.querySelectorAll('.pair img')],big=document.getElementById('big'),pic=big.querySelector('img'),text=big.querySelector('p');let at=0;")
$Page.Add("function show(i){at=(i+all.length)%all.length;pic.src=all[at].src;text.textContent=all[at].alt;big.classList.add('on')}")
$Page.Add("all.forEach((img,i)=>img.onclick=()=>show(i));big.onclick=()=>big.classList.remove('on');")
$Page.Add("onkeydown=e=>{if(!big.classList.contains('on'))return;if(e.key=='ArrowRight')show(at+1);else if(e.key=='ArrowLeft')show(at-1);else if(e.key=='Escape')big.onclick();else return;e.preventDefault()}</script></html>")

$Index = Join-Path $Out "index.html"
[System.IO.File]::WriteAllLines($Index, $Page, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "The pictures: $Index"
if ($AllPassed) { Write-Host "Tour: PASSED"; exit 0 } else { Write-Host "Tour: FAILED"; exit 1 }
