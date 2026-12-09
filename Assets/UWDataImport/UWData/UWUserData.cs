using System;
using System.Collections.Generic;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT settings.json HOLDS (cleanup step 8.3, 2026-10-24; until then the private class
	/// UWUserSettings.Data): the player's own settings, written and read by JsonUtility on the Unity
	/// side (UWUserSettings, the static facade every caller uses).
	///
	/// THIS CLASS IS THE FILE FORMAT. JsonUtility maps a key to the field of the same name, writes
	/// the fields in their order here, and keeps the initializer of every field a file lacks - so a
	/// field is never renamed or removed (a retired one stays, as DisplayAs4By3 does), and the
	/// initializers are the defaults a fresh start and an older file read. Moving a field or adding
	/// one changes the bytes written from then on: record the fixtures again (Tools/Fixtures/settings,
	/// UWSettingsFixtureCheck) and add its entry to UWUserSettingsTable, in the same place.
	///
	/// Plain fields only, nothing else public: what the game makes of a stored value - the clamps,
	/// the legacy quirks of older files, "not chosen yet" - is the table's (UWUserSettingsTable), not
	/// this class's.
	/// </summary>
	[Serializable]
	public sealed class UWUserData
	{
		public string GogInstallPath = string.Empty;

		/// <summary>Changed keys, one line per binding: "map|action|index|path" (see
		/// UWKeyBindings).</summary>
		public List<string> KeyBindings = new List<string>();

		/// <summary>Colour help (see UWColourVision): mode, strength, brightness, contrast.</summary>
		public int ColourMode;

		public float ColourStrength = 1f;

		public float ColourBrightness = 1f;

		public float ColourContrast = 1f;

		/// <summary>Hatch the health flask while poisoned, so it is not only the colour that
		/// tells (see UWFlasks).</summary>
		public bool MarkPoison;

		/// <summary>The player deals the class's bonus points at character creation himself
		/// instead of the dice (UWCharacterGeneration.ManualAttributes). Off by default.</summary>
		public bool ManualAttributes;

		/// <summary>The fixes of the original's bugs that can cost the game (UWRulesDeviations.SetOriginalBugFixes):
		/// Goldthirst's gifts, Judy at the lava. On by default, takes effect at the next start or load.</summary>
		public bool FixOriginalBugs = true;

		/// <summary>The removal of the original's harmless exploits (UWRulesDeviations.SetExploitFixes): the debris
		/// that keeps a potion's spell. Off by default (per user, 2026-11-07), takes effect at the next start or load.</summary>
		public bool RemoveExploits;

		/// <summary>The help's Mantras and Spells tabs show every mantra and spell, the ones the manual does not
		/// name too; off (the default) they show those the character has learned in the game (UWKnowledge,
		/// GitHub issue 19, 2026-11-08).</summary>
		public bool KnowledgeShowAll;

		/// <summary>The lizardmen's words with their meanings (GitHub issue 20, 2026-11-08): 0 Off as the original,
		/// 1 the words Murgo has mimed, 2 all (UWLizardWordsEnum).</summary>
		public int LizardWords;

		/// <summary>The classic texts in the modern font (the key F, UWTextLabel.UseModernFont) - in Unity's
		/// PlayerPrefs (the registry on Windows) until 2026-11-09, moved here for the portable folder.</summary>
		public bool ModernFont;

		/// <summary>The language that last switched the font to modern by its rule (UWTextLabel.FollowLanguage).</summary>
		public string ModernFontLanguage;

		/// <summary>A skill raise's chance point (per user, 2026-11-08): 0 Off rolled as the original, 1 Highest
		/// always, 2 Fixed rolled once per raise, the same after loading (UWSkillRaiseEnum).</summary>
		public int SkillRaises;

		/// <summary>The second game's ice under the feet (per user, 2026-11-14): 0 Off as the original, 1 Half,
		/// 2 Full like ground (UWIceGripEnum), for every motion mode.</summary>
		public int IceGrip;

		/// <summary>The second game: the player walks through peaceful people (UWCreaturePass, per user 2026-11-19 in the
		/// castle, on every level since 2026-12-01), for both schemes and every motion mode. Off by default, as the original.</summary>
		public bool PassPeaceful;

		/// <summary>The same aid for the first game (per user 2026-12-01), on every level. Off by default.</summary>
		public bool PassPeacefulUw1;

		/// <summary>THE COMBAT LOG (Todo 11.11, step L2): recorded and shown, off by default (off records nothing and shows
		/// neither the modern window nor the help's Combat tab); the views' filters (UWCombatFilter, all four at first); the
		/// modern window's place and size ("x y w h" in UWGuiTheme's layout units, empty: its default place); the window's
		/// ground in percent of the theme's (0 to 100, hand test 353) and whether its settings (filters, ground) are unfolded.</summary>
		public bool CombatLog;

		public int CombatLogFilter = 15;

		public string CombatLogWindow = "";

		public int CombatLogOpacity = 100;

		public bool CombatLogSettingsOpen;

		/// <summary>The help window as the player left it (per user, 2026-10-01): open or not,
		/// the tab (UWHelpTabId as a number, 3 = Spells) and how many tiles the map
		/// tab shows across.</summary>
		public bool HelpOpen;

		public int HelpTab = 3;

		/// <summary>The cluebook was opened once in the help's Manual tab after its warning (per user,
		/// 2026-11-05: warn once): it opens without asking since.</summary>
		public bool CluebookConfirmed;

		public int HelpMapSpan = 20;

		/// <summary>The modern scheme's minimap (UWModernMinimap, per user 2026-10-03): its zoom
		/// as screen pixels per map pixel at the default HUD scale (0 = not chosen yet), and
		/// whether it turns with the view - north up by default.</summary>
		public int MinimapZoom;

		public bool MinimapTurns;

		/// <summary>The modern UI's size chosen in the game menu, in percent of the automatic
		/// one, 0 = 100 (UWModernUi.PixelScale).</summary>
		public int ModernUiPercent;

		/// <summary>The modern conversation's text size in percent, 0 = 100 (UWModernConversation,
		/// its + and - in the history's corner).</summary>
		public int ConversationTextPercent;

		/// <summary>The modern HUD's own layout (UWModernLayout): the moved and sized parts - the
		/// Custom preset's, kept while another preset is chosen.</summary>
		public string ModernLayout;

		/// <summary>The modern scheme's interface preset (UWModernLayout.PresetEnum); -1 = not
		/// chosen yet: Custom when an own layout exists, else Modern.</summary>
		public int InterfacePreset = -1;

		/// <summary>
		/// THE LAYOUT PER GAME (UW2 plan part U4e step 3, decided per user 2026-11-23): the game the layout's settings above
		/// and the preset belong to now (UWGame; 0, a file from before, is the first game's), and the other game's as a
		/// settings record in JSON - only its layout entries and its preset are minded. UWUserSettings.UseLayoutOf swaps the
		/// two when the other game starts.
		/// </summary>
		public int LayoutGame;

		public string OtherGameLayout;

		/// <summary>The Classic preset's frame at 4:3 in the screen's middle instead of widened to it
		/// (UWModernClassicFrame.OffsetX; per user, 2026-11-05, from a forum post: a player set the
		/// desktop to 4:3 for it). Chosen with the preset's "Wide" and "4:3" in the game menu; off,
		/// the frame wide as before.</summary>
		public bool ClassicWide4By3;

		/// <summary>The modern minimap switched off (the layout editor's Minimap button).</summary>
		public bool MinimapHidden;

		/// <summary>The action bar switched off, its keys with it (the layout editor; per user,
		/// 2026-10-10).</summary>
		public bool ActionBarHidden;

		/// <summary>The original's compass in the own layout (the layout editor's Compass button,
		/// UWModernCompass).</summary>
		public bool ModernCompass;

		/// <summary>The compass on its stone disc (UWModernLayout.IsCompassDisc), and its black outline.</summary>
		public bool ModernCompassDisc;

		public bool ModernCompassOutline;

		/// <summary>The original's message scroll in the own layout (the layout editor's Scroll
		/// button, UWModernScroll), and its lines (0 = the original's four; Shift+wheel).</summary>
		public bool ModernScroll;

		/// <summary>The parts' generated backs (UWModernBacks).</summary>
		public string ModernBacks;

		public int ModernScrollLines;

		/// <summary>The modern scroll's paper wider than the original's by this many of its pixels, 0 the original's
		/// (GitHub issue 29).</summary>
		public int ModernScrollWidth;

		/// <summary>The modern message box's lines (0 = five; Interaction.ModernMessageCount).</summary>
		public int ModernMessageLines;

		/// <summary>Seconds after which a line of the modern message box fades out, 0 = never (GitHub issue 18,
		/// 2026-11-07; UWMessageLogModel.LineAlpha). The second game's modern lines take it too.</summary>
		public int ModernMessageFade;

		/// <summary>The modern interface's font: 0 modern, 1 the original's (UWUiFonts).</summary>
		public int InterfaceFont;

		/// <summary>The power gem on a stand of its own (UWModernLayout.IsGemApart).</summary>
		public bool ModernGemApart;

		/// <summary>The stone shelf deco panel shown, and its width in its own pixels (0 = default).</summary>
		public bool ModernStoneShelf;

		public int ModernStoneShelfWidth;

		/// <summary>The flasks freed, each on its own (UWModernLayout.IsFlasksApart).</summary>
		public bool ModernFlasksApart;

		/// <summary>The rune hollow as an element (UWModernLayout.IsRuneHollowShown), and its black outline.</summary>
		public bool ModernRuneHollow;

		public bool ModernRuneHollowOutline;

		/// <summary>The active spells in the second game's hollow instead of a row (UWModernLayout.IsSpellHollowShown).</summary>
		public bool ModernSpellHollow;

		/// <summary>The original's rune tablet in the rune panel's place (UWModernLayout.IsRuneTabletShown).</summary>
		public bool ModernRuneTablet;

		/// <summary>The original's stats panel as an element (UWModernLayout.IsStatsPanelShown).</summary>
		public bool ModernStatsPanel;

		/// <summary>The original's character panel as an element (UWModernLayout.IsCharacterPageShown).</summary>
		public bool ModernCharacterPage;

		/// <summary>The conversation in the original's look (UWModernLayout.IsConversationOriginal).</summary>
		public bool ModernConversationOriginal;

		/// <summary>The original look's pieces WITHOUT their black outline (on by default, per user
		/// 2026-10-10: "with the outline it looks better").</summary>
		public bool ModernConversationNoOutline;

		/// <summary>The modern pointer is free and the view turns only while the right button is
		/// held, instead of the button toggling (UWModernPointer; toggling by default, per user
		/// 2026-10-03).</summary>
		public bool ModernPointerHold;

		/// <summary>The mouse look's speed in the modern scheme as a factor on the tuned
		/// default, 0.05 to 2 (per user, 2026-10-06: "Die Maussteuerung ist schon sehr
		/// direkt", so adjustable). The stick keeps its own rate.</summary>
		public float MouseLookSpeed = 0.5f;

		/// <summary>The mouse look's up and down reversed in the modern scheme, as StickInvertY
		/// for the stick (UWPlayerLook.ReadLookMouse; pull request 3 by krispit-dev, 2026-10-13).</summary>
		public bool MouseInvertY;

		/// <summary>The slow-walk key switches the slow walk on and off instead of being held
		/// (UWPlayerInput.fIsWalkingSlow; issue 4, 2026-10-21).</summary>
		public bool WalkSlowToggle;

		/// <summary>The modern scheme opens a locked door with the fitting key from the bags by the use itself and shows
		/// the key beside the door's name at the crosshair (UWUiSchemePolicy.KeyUsedAutomatically, issue 30). Off, the key
		/// is used by hand as in the original. On by default (2026-11-19, a wish from a forum post).</summary>
		public bool AutoKey = true;

		/// <summary>Freeing the modern pointer (the right button) opens the character panel, the rune panel, the bags -
		/// each its own switch - and locking it closes again what it opened (UWModernPointer). Off by default (2026-11-19,
		/// a wish from a forum post).</summary>
		public bool FreeOpensCharacter;

		public bool FreeOpensRunes;

		public bool FreeOpensBags;

		/// <summary>The debug keys work (noclip, the level keys, the debug display and tools; the
		/// Controls window's last section, per user 2026-11-05): off by default, so a player's own key
		/// on N or Page Down does not also fly the camera.</summary>
		public bool DebugKeys;

		/// <summary>The gamepad's button names, as UWGamepad.ButtonStyleEnum: 0 Xbox, 1 PlayStation,
		/// 2 Nintendo, 3 Steam Deck (since 2026-10-27) - chosen, never detected (per user, 2026-10-07: a PlayStation controller
		/// often reports as an Xbox one).</summary>
		public int GamepadButtonStyle;

		/// <summary>The right stick's look speed as a factor on its 180 degrees per second, 0.25 to
		/// 2 (the gamepad tab of the Controls dialog, per user 2026-10-07).</summary>
		public float StickLookSpeed = 1f;

		/// <summary>The sticks swapped - the left one looks, the right one walks (per user,
		/// 2026-10-07: wanted above all by left-handed players; UWKeyBindings.ApplyTo).</summary>
		public bool GamepadSwapSticks;

		/// <summary>The look stick's up and down reversed (UWPlayerLook.ReadLookStick).</summary>
		public bool StickInvertY;

		/// <summary>The deadzone of the physical left and right stick, 0 to 0.5 of the deflection
		/// (per user, 2026-10-08: "sooner or later every controller drifts"; the Input System's own
		/// 0.125 as the default - UWKeyBindings.fApplyStickSwap).</summary>
		public float LeftStickDeadzone = 0.125f;

		/// <summary>The gamepad's button hints in the modern interface - at the crosshair and the
		/// action bar - while the pad is in use (per user, 2026-10-08).</summary>
		public bool GamepadButtonHints = true;

		public float RightStickDeadzone = 0.125f;

		/// <summary>The modern character panel stays out on its Character tab without freeing the
		/// pointer, the minimap in its head (UWModernPanel, per user 2026-10-03).</summary>
		public bool ModernPanelPinned;

		/// <summary>The modern rune panel stays out (UWModernRunePanel, per user 2026-10-04).</summary>
		public bool ModernRunesPinned;

		/// <summary>The control scheme last chosen (Shift+F2), as UWControlScheme.SchemeEnum; -1 =
		/// not chosen yet, the scene's default (per user, 2026-10-04: kept over loading and noclip).</summary>
		public int ControlScheme = -1;

		/// <summary>Seconds between two steps while an easy movement key or arrow is held
		/// down - see UWEasyMovement.DefaultRepeatSeconds.</summary>
		public float EasyMovementInterval = UWEasyMovement.DefaultRepeatSeconds;

		/// <summary>The two company logos, the animated title and the intro at startup. Off
		/// goes straight to the main menu, which is what one wants while testing
		/// (per user, 2026-09-22).</summary>
		public bool ShowOpeningSequence = true;

		/// <summary>Subtitles in the cutscenes while their recordings speak (per user, 2026-11-08): 0 Auto -
		/// when the language translates the cutscene's texts -, 1 Off as the original, 2 On
		/// (UWCutsceneSubtitlesEnum).</summary>
		public int CutsceneSubtitles;

		/// <summary>The game keeps running while another window has the focus (per user,
		/// 2026-09-28: wanted for idle tests beside the original, "everyone should decide for
		/// themselves"). Off by default, as Unity has it.</summary>
		public bool RunInBackground;

		/// <summary>The main menu asks GitHub at most once a day for a newer release (GitHub issue 36, per user
		/// 2026-11-11: opt-in, the option only). Off by default.</summary>
		public bool CheckForUpdates;

		/// <summary>The classic screen at 4:3 - always on since 2026-10-10 (UWDisplayAspect).
		/// KEPT FOR THE FILE ONLY: settings.json fields are never removed, so a file written by an
		/// older version still reads; nothing reads the value any more.</summary>
		public bool DisplayAs4By3 = true;

		/// <summary>The classic scheme's frame widened to the window (UWClassicWide; per user,
		/// 2026-10-10: the former 4:3 checkbox, the classic screen always at 4:3 now).</summary>
		public bool ClassicWidescreen;

		/// <summary>The 3D view's horizontal angle in degrees, 0 for each scheme's own (UWViewAngle).</summary>
		public float ViewAngle;

		/// <summary>The 3D view's gamma, 1 for the picture as drawn (UWViewGamma; issue 9, 2026-10-30).</summary>
		public float ViewGamma = 1f;

		/// <summary>The world drawn at the original's resolution - see UWWorldResolution. Off by
		/// default: the full screen resolution, as before.</summary>
		public bool OriginalWorldResolution;

		/// <summary>Retired 2026-11-25 (UWTextureLook): walls, floors and ceilings scaled by xBR (0.23.0). Kept for the file:
		/// a file with it on and no TextureLook reads xBR.</summary>
		public bool XbrTextures;

		/// <summary>Retired 2026-11-25 (UWTextureLook): creatures, things and the weapon scaled by xBR (0.23.0), as XbrTextures.</summary>
		public bool XbrSprites;

		/// <summary>The textures' look in Remastered, UWTextureLookEnum as a number (per user 2026-11-25: one choice for
		/// everything); -1 = not chosen yet, which reads from the two xBR switches above.</summary>
		public int TextureLook = -1;

		/// <summary>Its multiple of the original's resolution, 1 to 4 (UWWorldResolution.Factor).</summary>
		public int OriginalWorldResolutionFactor = 1;

		/// <summary>The palette renderer's ambient occlusion in shade steps, 0 = off
		/// (UWPaletteEffects).</summary>
		public float PaletteAmbientOcclusion;

		/// <summary>The palette renderer's light sources (UWPaletteEffects); off by default.</summary>
		public bool PaletteLightSources;

		/// <summary>The palette renderer's glow (lava, the light sources' flames); off by default.</summary>
		public bool PaletteGlow;

		/// <summary>The palette renderer's grime along the walls in shade steps, 0 = off.</summary>
		public float PaletteGrime;

		/// <summary>The grime's colour (UWGrimeTint.ToneEnum): 0 none, 1 dirt, 2 moss, 3 soot.</summary>
		public int PaletteGrimeTone = 1;

		/// <summary>The world's base brightness without a light in Remastered and Palette colours, a factor
		/// on the shipped one (1 = as shipped, 0 = dark; per user 2026-11-04, a Reddit suggestion).</summary>
		public float AmbientLight = 1f;

		/// <summary>How deep the second game's ice textures' relief is in Remastered and Palette colours, a factor on the
		/// walls', 0 to 1 (1 = as the walls, 0 = flat; per user 2026-11-22, after several other ways to make the ice look smooth were reverted: "just
		/// a slider with which one sets the depth separately"). UWHeightMap.IceTexturesUw2.</summary>
		public float IceRelief = 1f;

		/// <summary>The lights' colour in Remastered: 0 warm (each light its item's own colour), 1 cooler,
		/// 2 white (per user 2026-11-04). Palette colours takes its colours from the original's table.</summary>
		public int LightTone;

		/// <summary>The palette renderer's ground shadows in shade steps, 0 = off.</summary>
		public float PaletteGroundShadows;

		/// <summary>The palette renderer's hollows (joints darker) in shade steps, 0 = off.</summary>
		public float PaletteCavity;

		/// <summary>The palette renderer's depth (parallax and self shadow), 0 = off.</summary>
		public float PaletteDepth;

		/// <summary>One cell of the dither pattern in pixels of the picture, 0 = one pixel of the original's
		/// screen (UWShadePalette.GetDitherCell; asked for on Reddit, 2026-10-29).</summary>
		public float PaletteDitherCell;


		/// <summary>Window or borderless fullscreen (UWDisplayMode.ModeEnum): 0 window, 1 borderless
		/// fullscreen; -1 not chosen yet, then a build starts borderless at the desktop's size.</summary>
		public int DisplayMode = -1;

		/// <summary>The resolution the game renders at; 0 = the desktop's.</summary>
		public int ResolutionWidth;

		public int ResolutionHeight;

		/// <summary>Vertical sync: as many pictures as the monitor shows (UWFrameRateRules); on, as it always was.</summary>
		public bool VSync = true;

		/// <summary>Pictures a second without vertical sync, 0 = no limit (UWFrameRateRules.Limits).</summary>
		public int FrameRateLimit = UWFrameRateRules.DefaultLimit;

		/// <summary>The head bob while walking and the weapon's jitter with it - see UWHeadBobRules:
		/// 0 off, 1 the original's steps, 2 smoothed (per user, 2026-09-23, first a plain on/off
		/// switch). Original by default; off for players who get sick from it.</summary>
		public int HeadBobMode = 1;

		/// <summary>How strong the Smooth head bob is, 0.1 to 1 of the original's amplitude (per
		/// user, 2026-09-23: a slider beside Smooth, none for Off and Original).</summary>
		public float HeadBobStrength = 1f;

		/// <summary>The weapon's jitter, its own three-way switch since 2026-09-23 (per user: "Original
		/// is too tiring for me, but without it something is missing"): 0 off, 1 the original's
		/// jumps, 2 smoothed. Until then the head bob switch turned it off with the bob.</summary>
		public int WeaponJitterMode = 1;

		/// <summary>How strong the Smooth weapon jitter is, 0.1 to 1 of the original's range.</summary>
		public float WeaponJitterStrength = 1f;

		/// <summary>The swimmer's view, a three-way switch like the head bob's (per user,
		/// 2026-10-15: "like the original, but with a switch like the head bob, off as well"):
		/// 0 calm, 1 the original's jitter (UWSwimViewRules), 2 our gentle sway. Original by
		/// default.</summary>
		public int SwimViewMode = 1;

		/// <summary>How strong the Smooth swimming sway is, 0.1 to 1.</summary>
		public float SwimViewStrength = 1f;

		/// <summary>The player's motion (2026-10-06, per user: "per Schalter einstellbar, wer es nah
		/// am Original haben moechte kann das waehlen"): 0 Original - the core at the original's
		/// frame length, whole units, as UW.EXE runs it; 1 Smooth - the core's precision mode, one
		/// frame per rendered frame; 2 Modern - the character motor (Docs/MOTOR-PLAN.md, 2026-10-28).
		/// Another number reads as Smooth, as any non-zero did when this was a switch. Smooth by
		/// default.</summary>
		public int MotionSmoothing = 1;

		/// <summary>The picture of the motion (2026-10-06, per user: "soll jeder selbst einstellen"):
		/// 0 even - the view drawn between the simulation steps at the monitor's rate; 1 stepped
		/// - the view set once per step, the 15-20 pictures a second of the original on DOSBox at
		/// fixed cycles. Even by default.</summary>
		public int MotionViewStepped;

		/// <summary>The frame length of the Original motion in PIT ticks - how often UW.EXE ran
		/// its motion frame on the machine one measures against (2026-10-06, per user: DOSBox at
		/// 30000 cycles looks smoother than our 16): 4, 8, 12 or 16 ticks = 64, 32, 21 or 16
		/// frames a second. 8 by default - the user matched 32 fps against his DOSBox by eye.</summary>
		public int OriginalFrameTicks = 8;

		/// <summary>The Smooth motion's ramp (2026-10-06, per user: a long start and stop work
		/// against a sensitive stomach): the speed changes by the original's step per this many
		/// ticks - 16 = 0.56 s to the run (the original at 16 fps), 8 = 0.31 s (at 32 fps, the
		/// user's DOSBox), 4 = 0.16 s, 0 = at once. 8 by default.</summary>
		public int SmoothRampTicks = 8;

		/// <summary>Modern's ramp, the same choices as SmoothRampTicks with a value of its own
		/// (decision 4 of the motor plan, per user 2026-10-27): at once (0) by default.</summary>
		public int ModernRampTicks;

		/// <summary>Music and sound, on or off and how loud - see UWSoundOptions. The values
		/// here are the ones the settings asset starts with, so a file written before this
		/// entry existed reads as the old behaviour.</summary>
		public bool MusicEnabled = true;

		public float MusicVolume = 0.6f;

		public bool SoundEnabled = true;

		public float SoundVolume = 0.8f;

		/// <summary>What plays the music (UWMusicDeviceId): 0 the AdLib, 1 General
		/// MIDI, 2 the MT-32. 0 by default, the sound of the original as most heard it.</summary>
		public int MusicDevice;

		/// <summary>The folder with the player's own MT-32 ROMs; empty = the MT32 folder beside
		/// settings.json.</summary>
		public string Mt32RomPath = "";

		/// <summary>The player's recordings of the music, from UW1/Music beside settings.json,
		/// in place of the device for the pieces that have one (UWMusicRecordings, 2026-10-27). On by
		/// default: without files it changes nothing.</summary>
		public bool MusicRecordings = true;

		/// <summary>The debug panel's folded sections (UWDebugPanel, cleanup 8c, 2026-10-25): their ids,
		/// comma-separated (UWDebugFolds); empty folds nothing, as every older file reads.</summary>
		public string DebugFolded = "";

		/// <summary>The pointer's speed in the running game, where the mouse moves the game's own
		/// pointer by its counts (UWPointer, cleanup step 7.7B, 2026-10-25): screen pixels per mouse
		/// count, 0.25 to 4, no acceleration. 1, one count per pixel, is what Windows gives at its
		/// default speed without "enhance pointer precision" - and what every older file reads.</summary>
		public float PointerSpeed = 1f;

		/// <summary>The look of the game's own windows (UWWindowThemes, cleanup phase 8d, 2026-10-25): 0
		/// Plain, the look they always had, or 1 Stone, the application icon's (UWWindowThemeEnum).
		/// STONE BY DEFAULT since 2026-10-26 (per user: a pity if nobody sees it for not knowing it
		/// can be switched) - also what a file without the key reads; a file that holds 0 keeps
		/// Plain.</summary>
		public int WindowTheme = (int)UWWindowThemeEnum.Stone;

		/// <summary>What the Stone theme lays under a window (UWWindowBackgroundEnum, cleanup phase 8d):
		/// 0 the stone's gradient, the default, or 1 its clouds (UWThemeGround). Plain ignores it.</summary>
		public int WindowBackground;

		/// <summary>The language chosen in the Game window (translation wave 1, 2026-10-26): a code with
		/// files in Languages beside the game (UWLanguage), empty for English - also what a file without
		/// the key reads. Takes effect at the next start; the command line and UR_LANGUAGE come first.</summary>
		public string Language = string.Empty;

		/// <summary>The game chosen last in the Game window (UW2 plan phase 0 step 5, 2026-10-28): the
		/// game's id (UWGame, "Uw1", "Uw2"), empty for the first - also what a file without the key
		/// reads. The player's, like the rest of this file: which game runs is not a game's setting.
		/// Read at every start (UWGameSwitch.Chosen); a game the installation does not hold reads as
		/// the first.</summary>
		public string Game = string.Empty;

		/// <summary>Where the save games of a GOG installation are (per user, 2026-10-29): empty for
		/// automatic - the folder of the newest save, else GOG's cloud_saves when its DOSBox configuration
		/// mounts the overlay -, "CloudSaves" or "Installation" (UWGogInstall.SaveFolderModeEnum). Both
		/// games; a DATA folder given by hand keeps its own.</summary>
		public string SaveFolder = string.Empty;

		/// <summary>The second game's own installation when it lies elsewhere (UWSettings); empty: found
		/// from the first's.</summary>
		public string GogInstallPathUw2 = string.Empty;

		/// <summary>The installation folder the common folders' search found last (issue 49 follow-up,
		/// 2026-12-05), empty when none was found yet: looked at first at the next start, so the search
		/// over every drive runs only when it is gone. Not a choice - GogInstallPath is the player's.</summary>
		public string FoundInstallPath = string.Empty;
	}
}
