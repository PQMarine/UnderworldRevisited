<#
.SYNOPSIS
The change map (fewer hand tests T5, 2026-12-16): from the files changed since the last confirmed hand test, the few
points a person still has to try - everything else the self-check, the smoke run and the session trace cover.

.DESCRIPTION
The base is the git tag "hand-tested" (moved to the build the user confirmed after each hand test) or -Since <ref>.
Every file changed since then - committed or not - is sorted by the rules below; a file can name several points.

  LOOK    shaders, materials, the render settings, and the scripts named for pictures and screens (render, palette,
          light, texture, font, HUD, screen, view, window, panel, the modern UI ...): look at what they draw. The trace
          compares seven pictures a scheme pixel by pixel (RunTrace.ps1 -Against) - this names what lies outside them.
  LISTEN  the sound and the music (audio, sound, music, AdLib, MT-32, synth, the sound font): listen. The trace names
          every sound the game asks for (T4); how it sounds is the ear's.
  FEEL    the input and the motion (input, pointer, gamepad, mouse, controls, motor, movement, camera, drag): play a
          minute and feel it. The trace holds the scripted motion; the hand's feel is the person's.
  START   the project, the packages, the plugins, the scenes, the build scripts: start the built player once (and on
          Linux or a Mac when the packaging changed).
  READ    the texts (string tables, translations, the text code): read the changed texts where they show.

Not the game's (no point): Tools, Docs, Markdown files, the test runs (UWSmokeRun, UWSessionTraceRun). The rest -
the rules, the data, the core - the self-check, the smoke run and the trace cover.

Decision D103 (a), 2026-12-16: a release needs no hand test beyond what this map names.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\ChangeMap.ps1

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\Smoke\ChangeMap.ps1 -Since 78c811a9
#>
param(
    [string]$Since = "hand-tested",
    [string]$Repo = ""
)

if ($Repo -eq "") { $Repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path }

$Base = git -C $Repo rev-parse --verify --quiet "$Since^{commit}"

if (-not $Base) {
    Write-Output "No base: '$Since' names no commit. Set the tag on the last build confirmed by hand (git tag -f hand-tested <commit>) or give -Since <commit>."
    exit 1
}

# Committed since the base and not yet committed, without deleted files' doubles.
$Files = @(git -C $Repo diff --name-only $Base) | Where-Object { $_ -ne "" } | Sort-Object -Unique

# Not the game's: nothing by hand.
$NotGame = '^(Tools/|Docs/|Core/Rules/)|\.md$|^\.git|(^|/)UWSmokeRun\.cs$|(^|/)UWSessionTraceRun\.cs$|\.meta$'

# The points, each a rule on the path; the first word is shown.
$Rules = [ordered]@{
    "LOOK"   = '^Assets/(UWShaders|Settings)/|\.(shader|hlsl|cginc|shadergraph|mat)$|Render|Palette|Shade|Light|Texture|Sprite|Font|Glyph|Draw|Mesh|Chunk|Hud|Screen|View|Picture|Frame|Canvas|Ui[A-Z.]|UI[A-Z.]|Modern|Flask|Model|Sky|Fade|Billboard|Art[A-Z.]|Colour|Display|Theme|Window|Panel|Bags|Map[A-Z.]|Automap'
    "LISTEN" = 'Audio|Sound|Music|Adlib|AdLib|Mt32|Voc[A-Z.]|Midi|Synth|Instrument|\.sf2$|/MeltySynth/'
    "FEEL"   = 'Input|Pointer|Gamepad|Mouse|Keys|Motor|Movement|Crosshair|ControlScheme|Controls|Look[A-Z.]|Camera|Drag|Gesture|Binding'
    "START"  = '^(ProjectSettings|Packages)/|^Assets/Plugins/|\.asmdef$|\.unity$|^Assets/(Resources|StreamingAssets)/|^Tools/Build'
    "READ"   = '^Assets/UWExportedStrings/|\.tsv$|Text[A-Z.]|Language|Strings|Translat'
}

$What = [ordered]@{
    "LOOK"   = "look at what these draw (the trace's pictures cover its seven moments a scheme)"
    "LISTEN" = "listen to what these play (the trace names the sounds asked for)"
    "FEEL"   = "play a minute and feel the controls these touch"
    "START"  = "start the built player once (Linux or Mac too when the packaging changed)"
    "READ"   = "read the changed texts where they show"
}

$Points = [ordered]@{}
foreach ($Key in $Rules.Keys) { $Points[$Key] = New-Object System.Collections.Generic.List[string] }
$Covered = New-Object System.Collections.Generic.List[string]
$Outside = New-Object System.Collections.Generic.List[string]

foreach ($File in $Files) {
    if ($File -match $NotGame -and $File -notmatch $Rules["START"]) { $Outside.Add($File); continue }

    $Named = $false

    foreach ($Key in $Rules.Keys) {
        if ($File -cmatch $Rules[$Key]) { $Points[$Key].Add($File); $Named = $true }
    }

    if (-not $Named) { $Covered.Add($File) }
}

$Short = git -C $Repo rev-parse --short $Base
Write-Output ("Change map since " + $Since + " (" + $Short + "): " + $Files.Count + " files changed.")
Write-Output ""

$Any = $false

foreach ($Key in $Points.Keys) {
    if ($Points[$Key].Count -eq 0) { continue }

    $Any = $true
    Write-Output ($Key + ": " + $What[$Key] + " - " + $Points[$Key].Count + " file(s)")
    foreach ($File in $Points[$Key]) { Write-Output ("  " + $File) }
    Write-Output ""
}

if (-not $Any) { Write-Output "Nothing by hand: no file names a point." ; Write-Output "" }

Write-Output ("Covered by the self-check, the smoke run and the trace: " + $Covered.Count + " file(s)")
foreach ($File in $Covered) { Write-Output ("  " + $File) }
Write-Output ""
Write-Output ("Not the game's: " + $Outside.Count + " file(s)")
