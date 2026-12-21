namespace UWDataImport.UWData
{
	public static partial class UWTextEnglish
	{
		/// <summary>The setting rows (cleanup step 8.5, 2026-10-24): label, hint and choices of each
		/// setting a row of the setup bar or the layout editor's inspector shows, by the ids
		/// UWUserSettingsTable gives them ("setting." and the key, ".hint", ".choice." and a short
		/// name). Moved here from UWUserSettingsTable.Rows.cs unchanged.</summary>
		private static void fSettings()
		{
			// The game.
			fAdd("setting.GogInstallPath", "Game folder");
			fAdd("setting.GogInstallPathUw2", "Folder of Ultima Underworld II");
			fAdd("setting.ControlScheme", "Scheme");
			fAdd("setting.ControlScheme.choice.original", "Original");
			fAdd("setting.ControlScheme.choice.modern", "Modern");
			fAdd("setting.ShowOpeningSequence", "Logos and intro at startup");
			fAdd("setting.CutsceneSubtitles", "Subtitles in cutscenes");
			fAdd("setting.CutsceneSubtitles.hint", "The original shows a cutscene's text only where no recording speaks it. On shows it with the recordings too; Auto does when the language translates the cutscene's texts.");
			fAdd("setting.CutsceneSubtitles.choice.auto", "Auto");
			fAdd("setting.CutsceneSubtitles.choice.off", "Off");
			fAdd("setting.CutsceneSubtitles.choice.on", "On");
			fAdd("setting.RunInBackground", "Keep running in the background");
			fAdd("setting.CheckForUpdates", "Check for new versions");
			fAdd("setting.CheckForUpdates.hint", "At most once a day the main menu asks GitHub for the newest release and names a newer one beside the version, with a click to its page. Nothing but that request is sent, and nothing is downloaded.");
			fAdd("setting.ManualAttributes", "Choose attributes at creation");
			fAdd("setting.FixOriginalBugs", "Fix bugs of the original");
			fAdd("setting.FixOriginalBugs.hint", "Fixes bugs of the original game that can cost you the game: Goldthirst's gifts, Judy pushed into the lava, the object a too heavy stack leaves behind in a save, sticking to walls on ice under Levitate or Fly. Off plays them as the original. Docs/DEVIATIONS.md lists them.");
			fAdd("setting.KnowledgeShowAll", "Show every mantra and spell in the help");
			fAdd("setting.KnowledgeShowAll.hint", "Off, the help's Mantras and Spells tabs show those the manual names and those your character has learned in the game, from books, writings, conversations, or by chanting and casting. On, they show all of them at once.");
			fAdd("setting.LizardWords", "Lizard words");
			fAdd("setting.LizardWords.hint", "In the lizardmen's conversations, a word's meaning in brackets behind it. Off shows the words as the original does. Learned does it for the words Murgo has mimed for you and lists them in the help's Mantras tab. All does it for every word.");
			fAdd("setting.LizardWords.choice.off", "Off");
			fAdd("setting.LizardWords.choice.learned", "Learned");
			fAdd("setting.LizardWords.choice.all", "All");
			fAdd("setting.SkillRaises", "Skill raises");
			fAdd("setting.SkillRaises.hint", "Chanting a skill's mantra at a shrine raises it by one to six points, depending on the governing attribute, partly by chance. Off rolls anew each time, as the original does. Highest always gives the most the attribute allows. Fixed rolls once for each chant, so loading again brings the same result. Trainers (UW2) work the same way.");
			fAdd("setting.SkillRaises.choice.off", "Off");
			fAdd("setting.SkillRaises.choice.highest", "Highest");
			fAdd("setting.SkillRaises.choice.fixed", "Fixed");
			fAdd("setting.IceGrip", "Ice grip");
			fAdd("setting.IceGrip.hint", "In Ultima Underworld II you slide on ice and cannot steer at speed, as in the original. Half lets the ice follow your steering with a delay: you drift on for about two seconds, and it still bounces you off walls. Full makes flat ice grip like ground, without sliding or bouncing off walls. Icy slopes always push you down as in the original, since puzzles may need it. For every motion mode, at once.");
			fAdd("setting.PassPeaceful", "Walk through peaceful people in Ultima Underworld II");
			fAdd("setting.PassPeaceful.hint", "You pass through people who are not hostile, on every level, instead of waiting for them to step aside. Someone who turns hostile blocks your way again, and you can still strike anyone. Off, as in the original.");
			fAdd("setting.PassPeacefulUw1", "Walk through peaceful people in Ultima Underworld");
			fAdd("setting.CombatLog", "Combat log");
			fAdd("setting.CombatLog.hint", "Records every attack, hit and miss with its damage and numbers. The modern scheme shows it in a window of its own (from the game menu); the help's Combat tab shows it in both schemes. Saves keep their log. Off: nothing is recorded.");
			fAdd("setting.IceGrip.choice.off", "Off");
			fAdd("setting.IceGrip.choice.half", "Half");
			fAdd("setting.IceGrip.choice.full", "Full");
			fAdd("setting.RemoveExploits", "Remove exploits of the original");
			fAdd("setting.RemoveExploits.hint", "Removes harmless exploits of the original game: the debris of a broken potion or scroll that casts its spell for ever, and in the second game a thing held on the pointer that the dream takes along into the Ethereal Void. Off keeps them as in the original. Docs/DEVIATIONS.md lists them.");
			fAdd("setting.Language", "Language");
			fAdd("setting.Language.hint", "Takes effect at once; lines already in the message scroll stay as they were. A language is two files in the Languages folder beside the game: xx.tsv for Underworld Revisited's texts, xx.strings.tsv for the game's; what a file does not hold stays English.");
			// The language's own name in its own language ("Deutsch"), shown in the Language row
			// instead of the file's code (2026-11-08, after the made-up Japanese xj showed only "xj").
			fAdd("setting.Language.name", "English");
			fAdd("setting.Game", "Game");
			fAdd("setting.Game.hint", "Which of the games in the installation runs; a switch starts it from its main menu, and only the main menu offers it. Ultima Underworld II is in beta: the whole game can be played, and reports of differences to the original are welcome.");
			fAdd("setting.SaveFolder", "Save games");
			fAdd("setting.SaveFolder.hint", "Where the save games of the GOG, Steam or EA app installation are, for both games. Automatic takes the folder the original last played from (its working copy SAVE0), and without one cloud_saves when GOG's DOSBox configuration mounts it. In cloud_saves a slot that is empty there shows the installation's save beneath, as DOSBox shows it, and every save goes to cloud_saves. A DOSBox of your own may write to the installation's folder instead.");
			fAdd("setting.SaveFolder.choice.automatic", "Automatic");
			fAdd("setting.SaveFolder.choice.cloudsaves", "cloud_saves");
			fAdd("setting.SaveFolder.choice.installation", "Installation folder");
			fAdd("setting.Game.choice.uw1", "Ultima Underworld");
			fAdd("setting.Game.choice.uw2", "Ultima Underworld II");

			// The colours.
			fAdd("setting.ColourMode", "Colour help");
			fAdd("setting.ColourMode.choice.off", "Off");
			fAdd("setting.ColourMode.choice.red", "Red (protanopia)");
			fAdd("setting.ColourMode.choice.green", "Green (deuteranopia)");
			fAdd("setting.ColourMode.choice.blue", "Blue (tritanopia)");
			fAdd("setting.ColourStrength", "Strength");
			fAdd("setting.ColourBrightness", "Brightness");
			fAdd("setting.ColourContrast", "Contrast");
			fAdd("setting.MarkPoison", "Hatch the health flask while poisoned");
			fAdd("setting.MarkPoison.hint", "The flask is red normally and green while poisoned - the one pair a red-green deficiency cannot tell apart.");

			// The windows' theme (cleanup phase 8d, 2026-10-25).
			fAdd("setting.WindowTheme", "Window theme");
			fAdd("setting.WindowTheme.hint", "The look of these windows: Plain as before, or Stone in the colours of the game's icon.");
			fAdd("setting.WindowTheme.choice.plain", "Plain");
			fAdd("setting.WindowTheme.choice.stone", "Stone");
			fAdd("setting.WindowBackground", "Background");
			fAdd("setting.WindowBackground.choice.gradient", "Gradient");
			fAdd("setting.WindowBackground.choice.clouds", "Clouds");

			// The controls, keyboard and mouse.
			fAdd("setting.EasyMovementInterval", "Easy movement interval");
			fAdd("setting.MouseLookSpeed", "Mouse look speed (modern)");
			fAdd("setting.MouseInvertY", "Invert looking up and down (modern)");
			fAdd("setting.PointerSpeed", "Pointer speed");
			fAdd("setting.PointerSpeed.hint", "In the game the mouse moves the game's own pointer: at 100 % one step of the mouse is one pixel on the screen, without acceleration. The menus use the system's pointer.");
			fAdd("setting.WalkSlowToggle", "Slow walk key switches on and off instead of being held (modern)");
			fAdd("setting.AutoKey", "Automatically use keys (modern)");
			fAdd("setting.ModernFont", "Game texts in a modern font (key F)");
			fAdd("setting.ModernFont.hint", "The scroll, the conversations and the other texts of the game in a modern font that is easier to read, instead of the original one. The key F switches it in the game as well.");
			fAdd("setting.ModernPointerHold", "Hold the right button to look around (modern)");
			fAdd("setting.ModernPointerHold.hint", "Off, the right button switches between looking around and a free pointer. On, the pointer is free and the view turns only while the right button is held. The gamepad's right stick button always switches, as with this option off.");
			fAdd("setting.AutoKey.hint", "On, using a locked door opens it with the fitting key from your bags, and the crosshair shows the key beside the door. Off, you use the key on the door yourself, as in the original.");
			fAdd("setting.FreeOpensCharacter", "Character panel");
			fAdd("setting.FreeOpensCharacter.hint", "The windows chosen here are there at once, without sliding in, while the pointer is free, and close again when it is locked. The bags open with the containers you had open last. A window you opened yourself stays open, and its key still slides it in as before.");
			fAdd("setting.FreeOpensRunes", "Rune panel");
			fAdd("setting.FreeOpensBags", "Bags");
			fAdd("setting.DebugKeys", "Debug keys on");
			fAdd("setting.DebugKeys.hint", "Keys for testing: noclip, the level keys, the debug display and its tools. Switched on, a debug key whose key is already used above is left empty.");

			// The gamepad.
			fAdd("setting.GamepadButtonStyle", "Button names");
			fAdd("setting.GamepadButtonStyle.choice.xbox", "Xbox");
			fAdd("setting.GamepadButtonStyle.choice.playstation", "PlayStation");
			fAdd("setting.GamepadButtonStyle.choice.nintendo", "Nintendo");
			fAdd("setting.GamepadButtonStyle.choice.steamdeck", "Steam Deck");
			fAdd("setting.StickLookSpeed", "Stick look speed");
			fAdd("setting.GamepadSwapSticks", "Swap the sticks (left-handed)");
			fAdd("setting.StickInvertY", "Invert looking up and down");
			fAdd("setting.GamepadButtonHints", "Button hints in the game (crosshair, action bar)");
			fAdd("setting.LeftStickDeadzone", "Left stick deadzone");
			fAdd("setting.RightStickDeadzone", "Right stick deadzone");

			// The display.
			fAdd("setting.DisplayMode", "Mode");
			fAdd("setting.DisplayMode.choice.window", "Window");
			fAdd("setting.DisplayMode.choice.borderless", "Borderless fullscreen");
			fAdd("setting.VSync", "Vertical sync");
			fAdd("setting.FrameRateLimit", "Frame limit");
			fAdd("setting.FrameRateLimit.hint", "Only without vertical sync: at most so many pictures a second. With vertical sync the game draws as many as the monitor shows, without tearing.");
			fAdd("setting.FrameRateLimit.choice.30", "30");
			fAdd("setting.FrameRateLimit.choice.60", "60");
			fAdd("setting.FrameRateLimit.choice.120", "120");
			fAdd("setting.FrameRateLimit.choice.144", "144");
			fAdd("setting.FrameRateLimit.choice.none", "None");

			// The sound.
			fAdd("setting.MusicEnabled", "Music");
			fAdd("setting.MusicVolume", "Music volume");
			fAdd("setting.SoundEnabled", "Sound effects");
			fAdd("setting.SoundVolume", "Sound volume");
			fAdd("setting.MusicDevice", "Music played by");
			fAdd("setting.MusicDevice.hint", "General MIDI: the game's MT-32 music on a soundfont cut from FluidR3 GM (Frank Wen, MIT), its instruments matched to the MT-32's by name - close, not the original's sound. MT-32: the same music on Munt's emulation of the Roland MT-32, as the game was written for it. Its ROMs belong to Roland and do not come with the game; put your own control and PCM ROM into the folder below.");
			fAdd("setting.MusicDevice.choice.adlib", "AdLib");
			fAdd("setting.MusicDevice.choice.gm", "General MIDI");
			fAdd("setting.MusicDevice.choice.mt32", "MT-32");
			fAdd("setting.MusicRecordings", "Music from recordings");
			fAdd("setting.MusicRecordings.hint", "Your own recordings of the music, one file per piece in the folder below (UW1/Music), play in place of the device above. Name each by the number of the game's piece: 01.ogg for the introduction, 02 to 04 the levels, 05 to 07 combat, 10 Armed, 11 Victory, 12 Death, 13 Fleeing, 15 Maps and Legends (Ogg Vorbis or WAV). A piece without a recording plays on the device.");
			// The second game's pieces (UWMusicSelectorUw2: 1 menu, 2-4 combat, 5 armed, 6 victory, 7 death, 8-15 walking, octal file numbers).
			fAdd("setting.MusicRecordings.hint.uw2", "Your own recordings of the music, one file per piece in the folder below (UW2/Music), play in place of the device above. Name each by the number of the game's piece: 01.ogg for the main menu, 02 to 04 combat, 05 Armed, 06 Victory, 07 Death, 10 to 17 the worlds' walking themes; the cutscenes use further numbers (Ogg Vorbis or WAV). A piece without a recording plays on the device.");

			// The graphics.
			fAdd("setting.ClassicWidescreen", "Classic screen widescreen");
			fAdd("setting.ViewAngle", "View");
			fAdd("setting.ViewGamma", "Gamma");
			fAdd("setting.ViewGamma.hint", "Lifts the dark tones of the 3D view, in both modes; the interface keeps its colours. 1.00 is the picture as drawn.");
			fAdd("setting.TextureLook", "Textures");
			fAdd("setting.TextureLook.hint", "How the world's pictures are drawn in Remastered - walls, floors, ceilings, things, creatures and the weapon alike: the original's pixels, smooth (filtered bilinear, as the project's 2012 version) or xBR (scaled to four times their size by the pixel art scaler). Outlines stay hard. xBR on things and creatures from the next load of a game on.");
			fAdd("setting.TextureLook.choice.pixels", "Pixels");
			fAdd("setting.TextureLook.choice.smooth", "Smooth");
			fAdd("setting.TextureLook.choice.xbr", "xBR");
			fAdd("setting.OriginalWorldResolution", "World at the original's resolution");
			fAdd("setting.OriginalWorldResolutionFactor", "Resolution factor");

			// The palette effects.
			fAdd("setting.PaletteAmbientOcclusion", "Ambient occlusion");
			fAdd("setting.PaletteAmbientOcclusion.hint", "Corners, joints and the floor along the walls get darker.");
			fAdd("setting.PaletteGrime", "Grime along the walls");
			fAdd("setting.PaletteGrime.hint", "Dirt where a wall or a step meets the floor hides the hard edge, in the palette's colour nearest the tone. Grime works in the Remastered mode too.");
			fAdd("setting.PaletteGrimeTone", "Grime colour");
			fAdd("setting.PaletteGrimeTone.choice.none", "No colour");
			fAdd("setting.PaletteGrimeTone.choice.dirt", "Dirt");
			fAdd("setting.PaletteGrimeTone.choice.moss", "Moss");
			fAdd("setting.PaletteGrimeTone.choice.soot", "Soot");
			fAdd("setting.AmbientLight", "Ambient light");
			fAdd("setting.AmbientLight.hint", "How bright the world is without a light of your own, in Remastered and Palette colours. 100 % is as shipped, 0 % dark as in the original.");
			fAdd("setting.IceRelief", "Ice relief (UW2)");
			fAdd("setting.IceRelief.hint", "How deep the relief of the second game's ice is in Remastered and Palette colours, against the walls' relief. 100 % as the walls, 0 % smooth.");
			fAdd("setting.LightTone", "Light colour");
			fAdd("setting.LightTone.hint", "The colour of torches, lanterns, fires and spells in Remastered. Palette colours keeps the original's colours.");
			fAdd("setting.LightTone.choice.warm", "Warm");
			fAdd("setting.LightTone.choice.cool", "Cooler");
			fAdd("setting.LightTone.choice.white", "White");
			fAdd("setting.PaletteDepth", "Depth");
			fAdd("setting.PaletteDepth.hint", "Stones stand out from their joints and shift against them as you move, with their shadow.");
			fAdd("setting.PaletteCavity", "Hollows");
			fAdd("setting.PaletteCavity.hint", "Joints and recesses get darker.");
			fAdd("setting.PaletteDitherCell", "Dither grain");
			fAdd("setting.PaletteDitherCell.hint", "The size of the checker between two shades, in pixels of the picture. Original is one pixel of the 320x200 screen.");
			fAdd("setting.PaletteDitherCell.original", "Original");
			fAdd("setting.PaletteGroundShadows", "Ground shadows");
			fAdd("setting.PaletteGroundShadows.hint", "A dark patch under creatures and things, so they stand on the ground.");
			fAdd("setting.PaletteGlow", "Glow - lava and flames keep their full colour, in the dark too");
			fAdd("setting.PaletteLightSources", "Light sources");
			fAdd("setting.PaletteLightSources.hint", "Torches, candles, lanterns, fires, lava, glowing stones, mushrooms and orbs light their surroundings by the original's own light table, walls cast shadows, fire flickers. The original lights only from you, so lit places beyond your light show here, up to its farthest drawing distance.");

			// The Motion dialog (the explanations the user asked for, 2026-10-06).
			fAdd("setting.MotionSmoothing", "Motion");
			fAdd("setting.MotionSmoothing.hint", "Original: calculates like the original, including its rounding. Smooth: the same rules without the rounding. Smooth moves the same at every frame rate and may be easier on the stomach. Modern: you slide along walls and round corners, the view stays where you look, sideways and backwards are almost as fast as forwards. Jumps, steps and ledges stay as in the original.");
			fAdd("setting.MotionSmoothing.choice.original", "Original");
			fAdd("setting.MotionSmoothing.choice.smooth", "Smooth");
			fAdd("setting.MotionSmoothing.choice.modern", "Modern");
			fAdd("setting.SmoothRampTicks", "Response");
			fAdd("setting.SmoothRampTicks.hint", "How long it takes to get going and to stop in Smooth. 0.6 s is the original on a slow PC, 0.3 s on the PC that DOSBox at 30000 cycles stands for. Shorter feels more direct. Original uses its own frame rate for this.");
			fAdd("setting.SmoothRampTicks.choice.16", "0.6 s");
			fAdd("setting.SmoothRampTicks.choice.8", "0.3 s");
			fAdd("setting.SmoothRampTicks.choice.4", "0.15 s");
			fAdd("setting.SmoothRampTicks.choice.0", "At once");
			fAdd("setting.ModernRampTicks", "Response");
			fAdd("setting.ModernRampTicks.hint", "How long it takes to get going and to stop in Modern, a value of its own beside Smooth's.");
			fAdd("setting.ModernRampTicks.choice.16", "0.6 s");
			fAdd("setting.ModernRampTicks.choice.8", "0.3 s");
			fAdd("setting.ModernRampTicks.choice.4", "0.15 s");
			fAdd("setting.ModernRampTicks.choice.0", "At once");
			fAdd("setting.MotionViewStepped", "Picture");
			fAdd("setting.MotionViewStepped.hint", "Only for Original. Even: the picture moves a little with every screen refresh. Stepped: the picture only moves when the game has calculated, like on an old PC. Smooth is always even.");
			fAdd("setting.MotionViewStepped.choice.even", "Even");
			fAdd("setting.MotionViewStepped.choice.stepped", "Stepped");
			fAdd("setting.OriginalFrameTicks", "Original fps");
			fAdd("setting.OriginalFrameTicks.hint", "How often per second the Original mode calculates. More is not faster. The original rounds down after every calculation, so with 64 you move a bit slower when swimming or walking backwards, and you reach full speed sooner. With 16 it is the other way round. 32 is like the original in DOSBox at 30000 cycles. Smooth does not use this setting.");
			fAdd("setting.OriginalFrameTicks.choice.64", "64");
			fAdd("setting.OriginalFrameTicks.choice.32", "32");
			fAdd("setting.OriginalFrameTicks.choice.21", "21");
			fAdd("setting.OriginalFrameTicks.choice.16", "16");
			fAdd("setting.HeadBobMode", "Head bob");
			fAdd("setting.HeadBobMode.choice.off", "Off");
			fAdd("setting.HeadBobMode.choice.original", "Original");
			fAdd("setting.HeadBobMode.choice.smooth", "Smooth");
			fAdd("setting.HeadBobStrength", "Strength");
			fAdd("setting.WeaponJitterMode", "Weapon");
			fAdd("setting.WeaponJitterMode.choice.off", "Off");
			fAdd("setting.WeaponJitterMode.choice.original", "Original");
			fAdd("setting.WeaponJitterMode.choice.smooth", "Smooth");
			fAdd("setting.WeaponJitterStrength", "Strength");
			fAdd("setting.SwimViewMode", "Swimming");
			fAdd("setting.SwimViewMode.choice.off", "Off");
			fAdd("setting.SwimViewMode.choice.original", "Original");
			fAdd("setting.SwimViewMode.choice.smooth", "Smooth");
			fAdd("setting.SwimViewStrength", "Strength");

			// The layout editor's inspector.
			fAdd("setting.ModernUiPercent", "UI size");
			fAdd("setting.InterfaceFont", "Font of the modern interface");
			fAdd("setting.InterfaceFont.hint", "The windows and parts of the modern scheme in the modern font or in the original's. In the Classic Wide preset the switch above decides, as on the classic screen.");
			fAdd("setting.InterfaceFont.choice.modern", "Modern");
			fAdd("setting.InterfaceFont.choice.original", "Original");
			fAdd("setting.MinimapHidden", "Shown");
			fAdd("setting.MinimapHidden.choice.on", "On");
			fAdd("setting.MinimapHidden.choice.off", "Off");
			fAdd("setting.ActionBarHidden", "Shown");
			fAdd("setting.ActionBarHidden.choice.on", "On");
			fAdd("setting.ActionBarHidden.choice.off", "Off");
			fAdd("setting.MinimapTurns", "North");
			fAdd("setting.MinimapTurns.choice.up", "Up");
			fAdd("setting.MinimapTurns.choice.turns", "Turns");
			fAdd("setting.ModernCompass", "Shown");
			fAdd("setting.ModernCompass.choice.on", "On");
			fAdd("setting.ModernCompass.choice.off", "Off");
			fAdd("setting.ModernCompassDisc", "Look");
			fAdd("setting.ModernCompassDisc.choice.cross", "Cross");
			fAdd("setting.ModernCompassDisc.choice.disc", "Disc");
			fAdd("setting.ModernCompassOutline", "Outline");
			fAdd("setting.ModernCompassOutline.choice.off", "Off");
			fAdd("setting.ModernCompassOutline.choice.on", "On");
			fAdd("setting.ModernGemApart", "Power gem");
			fAdd("setting.ModernGemApart.choice.shelf", "Shelf");
			fAdd("setting.ModernGemApart.choice.apart", "Apart");
			fAdd("setting.ModernGemApart.choice.compass", "In compass");
			fAdd("setting.ModernFlasksApart", "Flasks");
			fAdd("setting.ModernFlasksApart.choice.shelf", "Shelf");
			fAdd("setting.ModernFlasksApart.choice.apart", "Apart");
			fAdd("setting.ModernConversationOriginal", "Look");
			fAdd("setting.ModernConversationOriginal.choice.modern", "Modern");
			fAdd("setting.ModernConversationOriginal.choice.original", "Original");
			fAdd("setting.ModernConversationNoOutline", "Outline");
			fAdd("setting.ModernConversationNoOutline.choice.on", "On");
			fAdd("setting.ModernConversationNoOutline.choice.off", "Off");
			fAdd("setting.ConversationTextPercent", "Text");
			fAdd("setting.ModernCharacterPage", "Shown");
			fAdd("setting.ModernCharacterPage.choice.on", "On");
			fAdd("setting.ModernCharacterPage.choice.off", "Off");
			fAdd("setting.ModernStatsPanel", "Shown");
			fAdd("setting.ModernStatsPanel.choice.on", "On");
			fAdd("setting.ModernStatsPanel.choice.off", "Off");
			fAdd("setting.ModernRuneTablet", "Shown");
			fAdd("setting.ModernRuneTablet.choice.on", "On");
			fAdd("setting.ModernRuneTablet.choice.off", "Off");
			fAdd("setting.ModernRuneHollow", "Shown");
			fAdd("setting.ModernRuneHollow.choice.on", "On");
			fAdd("setting.ModernRuneHollow.choice.off", "Off");
			fAdd("setting.ModernRuneHollowOutline", "Outline");
			fAdd("setting.ModernRuneHollowOutline.choice.off", "Off");
			fAdd("setting.ModernRuneHollowOutline.choice.on", "On");
			fAdd("setting.ModernSpellHollow", "Look");
			fAdd("setting.ModernSpellHollow.choice.row", "Row");
			fAdd("setting.ModernSpellHollow.choice.hollow", "Hollow");
			fAdd("setting.ModernStoneShelf", "Shown");
			fAdd("setting.ModernStoneShelf.choice.on", "On");
			fAdd("setting.ModernStoneShelf.choice.off", "Off");
			fAdd("setting.ModernStoneShelfWidth", "Width");
			fAdd("setting.ModernScroll", "Style");
			fAdd("setting.ModernScroll.choice.modern", "Modern");
			fAdd("setting.ModernScroll.choice.scroll", "Scroll");
			fAdd("setting.ModernScrollLines", "Lines");
			fAdd("setting.ModernScrollWidth", "Width");
			fAdd("setting.ModernMessageLines", "Lines");
			fAdd("setting.ModernMessageFade", "Fade out");

			// The inspector's Preset row (UWLayoutPresets.StartIds, the ids of step 8.4).
			fAdd("layout.preset.custom", "Custom");
			fAdd("layout.preset.modern", "Modern");
			fAdd("layout.preset.classicmodular", "Classic Modular");
		}
	}
}
