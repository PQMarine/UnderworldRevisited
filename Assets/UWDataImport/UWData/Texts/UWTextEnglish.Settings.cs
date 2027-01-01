#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The setting rows: label, hint and choices of each
        /// setting a row of the setup bar or the layout editor's inspector shows, by the ids
        /// UWUserSettingsTable gives them ("setting." and the key, ".hint", ".choice." and a short
        /// name).</summary>
        private static void Settings()
        {
            // The game.
            Add("setting.GogInstallPath", "Game folder");
            Add("setting.GogInstallPathUw2", "Folder of Ultima Underworld II");
            Add("setting.ControlScheme", "Scheme");
            Add("setting.ControlScheme.choice.original", "Original");
            Add("setting.ControlScheme.choice.modern", "Modern");
            Add("setting.ShowOpeningSequence", "Logos and intro at startup");
            Add("setting.CutsceneSubtitles", "Subtitles in cutscenes");
            Add("setting.CutsceneSubtitles.hint", "The original shows a cutscene's text only where no recording speaks it. On shows it with the recordings too; Auto does when the language translates the cutscene's texts.");
            Add("setting.CutsceneSubtitles.choice.auto", "Auto");
            Add("setting.CutsceneSubtitles.choice.off", "Off");
            Add("setting.CutsceneSubtitles.choice.on", "On");
            Add("setting.RunInBackground", "Keep running in the background");
            Add("setting.CheckForUpdates", "Check for new versions");
            Add("setting.CheckForUpdates.hint", "At most once a day the main menu asks GitHub for the newest release and names a newer one beside the version, with a click to its page. Nothing but that request is sent, and nothing is downloaded.");
            Add("setting.ManualAttributes", "Choose attributes at creation");
            Add("setting.FixOriginalBugs", "Fix bugs of the original");
            Add("setting.FixOriginalBugs.hint", "Fixes bugs of the original game that can cost you the game: Goldthirst's gifts, Judy pushed into the lava, the object a too heavy stack leaves behind in a save, sticking to walls on ice under Levitate or Fly. Off plays them as the original. Docs/DEVIATIONS.md lists them.");
            Add("setting.KnowledgeShowAll", "Show every mantra and spell in the help");
            Add("setting.KnowledgeShowAll.hint", "Off, the help's Mantras and Spells tabs show those the manual names and those your character has learned in the game, from books, writings, conversations, or by chanting and casting. On, they show all of them at once.");
            Add("setting.QuestLog", "Quest log in the help");
            Add("setting.QuestLog.hint", "Adds a Quests tab to the help. Having a quest log at all is a spoiler: the original has none, and it shows what is a task. A task appears once a conversation, a book, a writing or a dream has told you of it, with the lines that did. You can write a note to it, and tick some off yourself. In an older save, tasks the game knows are done are listed too, mostly without the lines.");
            Add("setting.LizardWords", "Lizard words");
            Add("setting.LizardWords.hint", "In the lizardmen's conversations, a word's meaning in brackets behind it. Off shows the words as the original does. Learned does it for the words Murgo has mimed for you and lists them in the help's Mantras tab. All does it for every word.");
            Add("setting.LizardWords.choice.off", "Off");
            Add("setting.LizardWords.choice.learned", "Learned");
            Add("setting.LizardWords.choice.all", "All");
            Add("setting.SkillRaises", "Skill raises");
            Add("setting.SkillRaises.hint", "Chanting a skill's mantra at a shrine raises it by one to six points, depending on the governing attribute, partly by chance. Off rolls anew each time, as the original does. Highest always gives the most the attribute allows. Fixed rolls once for each chant, so loading again brings the same result. Trainers (UW2) work the same way.");
            Add("setting.SkillRaises.choice.off", "Off");
            Add("setting.SkillRaises.choice.highest", "Highest");
            Add("setting.SkillRaises.choice.fixed", "Fixed");
            Add("setting.IceGrip", "Ice grip");
            Add("setting.IceGrip.hint", "In Ultima Underworld II you slide on ice and cannot steer at speed, as in the original. Half lets the ice follow your steering with a delay: you drift on for about two seconds, and it still bounces you off walls. Full makes flat ice grip like ground, without sliding or bouncing off walls. Icy slopes always push you down as in the original, since puzzles may need it. For every motion mode, at once.");
            Add("setting.PassPeaceful", "Walk through peaceful people in Ultima Underworld II");
            Add("setting.PassPeaceful.hint", "You pass through people who are not hostile, on every level, instead of waiting for them to step aside. Someone who turns hostile blocks your way again, and you can still strike anyone. Off, as in the original.");
            Add("setting.PassPeacefulUw1", "Walk through peaceful people in Ultima Underworld");
            Add("setting.CombatLog", "Combat log");
            Add("setting.CombatLog.hint", "Records every attack, hit and miss with its damage and numbers. The modern scheme shows it in a window of its own (from the game menu); the help's Combat tab shows it in both schemes. Saves keep their log. Off: nothing is recorded.");
            Add("setting.IceGrip.choice.off", "Off");
            Add("setting.IceGrip.choice.half", "Half");
            Add("setting.IceGrip.choice.full", "Full");
            Add("setting.RemoveExploits", "Remove exploits of the original");
            Add("setting.RemoveExploits.hint", "Removes harmless exploits of the original game: the debris of a broken potion or scroll that casts its spell for ever, and in the second game a thing held on the pointer that the dream takes along into the Ethereal Void. Off keeps them as in the original. Docs/DEVIATIONS.md lists them.");
            Add("setting.Language", "Language");
            Add("setting.Language.hint", "Takes effect at once; lines already in the message scroll stay as they were. A language is two files in the Languages folder beside the game: xx.tsv for Underworld Revisited's texts, xx.strings.tsv for the game's; what a file does not hold stays English.");
            // The language's own name in its own language ("Deutsch"), shown in the Language row
            // instead of the file's code.
            Add("setting.Language.name", "English");
            Add("setting.Game", "Game");
            Add("setting.Game.hint", "Which of the games in the installation runs; a switch starts it from its main menu, and only the main menu offers it. Ultima Underworld II is in beta: the whole game can be played, and reports of differences to the original are welcome.");
            Add("setting.SaveFolder", "Save games");
            Add("setting.SaveFolder.hint", "Where the save games of the GOG, Steam or EA app installation are, for both games. Automatic takes the folder the original last played from (its working copy SAVE0), and without one cloud_saves when GOG's DOSBox configuration mounts it. In cloud_saves a slot that is empty there shows the installation's save beneath, as DOSBox shows it, and every save goes to cloud_saves. A DOSBox of your own may write to the installation's folder instead.");
            Add("setting.SaveFolder.choice.automatic", "Automatic");
            Add("setting.SaveFolder.choice.cloudsaves", "cloud_saves");
            Add("setting.SaveFolder.choice.installation", "Installation folder");
            Add("setting.Game.choice.uw1", "Ultima Underworld");
            Add("setting.Game.choice.uw2", "Ultima Underworld II");

            // The colours.
            Add("setting.ColourMode", "Colour help");
            Add("setting.ColourMode.choice.off", "Off");
            Add("setting.ColourMode.choice.red", "Red (protanopia)");
            Add("setting.ColourMode.choice.green", "Green (deuteranopia)");
            Add("setting.ColourMode.choice.blue", "Blue (tritanopia)");
            Add("setting.ColourStrength", "Strength");
            Add("setting.ColourBrightness", "Brightness");
            Add("setting.ColourContrast", "Contrast");
            Add("setting.MarkPoison", "Hatch the health flask while poisoned");
            Add("setting.MarkPoison.hint", "The flask is red normally and green while poisoned - the one pair a red-green deficiency cannot tell apart.");

            // The windows' theme.
            Add("setting.WindowTheme", "Window theme");
            Add("setting.WindowTheme.hint", "The look of these windows: Plain as before, or Stone in the colours of the game's icon.");
            Add("setting.WindowTheme.choice.plain", "Plain");
            Add("setting.WindowTheme.choice.stone", "Stone");
            Add("setting.WindowBackground", "Background");
            Add("setting.WindowBackground.choice.gradient", "Gradient");
            Add("setting.WindowBackground.choice.clouds", "Clouds");

            // The controls, keyboard and mouse.
            Add("setting.EasyMovementInterval", "Easy movement interval");
            Add("setting.MouseLookSpeed", "Mouse look speed (modern)");
            Add("setting.MouseInvertY", "Invert looking up and down (modern)");
            Add("setting.PointerSpeed", "Pointer speed");
            Add("setting.PointerSpeed.hint", "In the game the mouse moves the game's own pointer: at 100 % one step of the mouse is one pixel on the screen, without acceleration. The menus use the system's pointer.");
            Add("setting.WalkSlowToggle", "Slow walk key switches on and off instead of being held (modern)");
            Add("setting.AutoKey", "Automatically use keys (modern)");
            Add("setting.ModernFont", "Game texts in a modern font (key F)");
            Add("setting.ModernFont.hint", "The scroll, the conversations and the other texts of the game in a modern font that is easier to read, instead of the original one. The key F switches it in the game as well.");
            Add("setting.ModernPointerHold", "Hold the right button to look around (modern)");
            Add("setting.ModernPointerHold.hint", "Off, the right button switches between looking around and a free pointer. On, the pointer is free and the view turns only while the right button is held. The gamepad's right stick button always switches, as with this option off.");
            Add("setting.AutoKey.hint", "On, using a locked door opens it with the fitting key from your bags, and the crosshair shows the key beside the door. Off, you use the key on the door yourself, as in the original.");
            Add("setting.ShowWardRunes", "Show laid Runes of Warding (modern)");
            Add("setting.ShowWardRunes.hint", "On, a Rune of Warding you have laid in Ultima Underworld glows on the floor until a creature sets it off. Off, it is invisible, as in the original.");
            Add("setting.FreeOpensCharacter", "Character panel");
            Add("setting.FreeOpensCharacter.hint", "The windows chosen here are there at once, without sliding in, while the pointer is free, and close again when it is locked. The bags open with the containers you had open last. A window you opened yourself stays open, and its key still slides it in as before.");
            Add("setting.FreeOpensRunes", "Rune panel");
            Add("setting.FreeOpensBags", "Bags");
            Add("setting.DebugKeys", "Debug keys on");
            Add("setting.DebugKeys.hint", "Keys for testing: noclip, the level keys, the debug display and its tools. Switched on, a debug key whose key is already used above is left empty.");

            // The gamepad.
            Add("setting.GamepadButtonStyle", "Button names");
            Add("setting.GamepadButtonStyle.choice.xbox", "Xbox");
            Add("setting.GamepadButtonStyle.choice.playstation", "PlayStation");
            Add("setting.GamepadButtonStyle.choice.nintendo", "Nintendo");
            Add("setting.GamepadButtonStyle.choice.steamdeck", "Steam Deck");
            Add("setting.StickLookSpeed", "Stick look speed");
            Add("setting.GamepadSwapSticks", "Swap the sticks (left-handed)");
            Add("setting.StickInvertY", "Invert looking up and down");
            Add("setting.GamepadButtonHints", "Button hints in the game (crosshair, action bar)");
            Add("setting.LeftStickDeadzone", "Left stick deadzone");
            Add("setting.RightStickDeadzone", "Right stick deadzone");

            // The display.
            Add("setting.DisplayMode", "Mode");
            Add("setting.DisplayMode.choice.window", "Window");
            Add("setting.DisplayMode.choice.borderless", "Borderless fullscreen");
            Add("setting.VSync", "Vertical sync");
            Add("setting.FrameRateLimit", "Frame limit");
            Add("setting.FrameRateLimit.hint", "Only without vertical sync: at most so many pictures a second. With vertical sync the game draws as many as the monitor shows, without tearing.");
            Add("setting.FrameRateLimit.choice.30", "30");
            Add("setting.FrameRateLimit.choice.60", "60");
            Add("setting.FrameRateLimit.choice.120", "120");
            Add("setting.FrameRateLimit.choice.144", "144");
            Add("setting.FrameRateLimit.choice.none", "None");

            // The sound.
            Add("setting.MusicEnabled", "Music");
            Add("setting.MusicVolume", "Music volume");
            Add("setting.SoundEnabled", "Sound effects");
            Add("setting.SoundVolume", "Sound volume");
            Add("setting.MusicDevice", "Music played by");
            Add("setting.MusicDevice.hint", "General MIDI: the game's MT-32 music on a soundfont cut from FluidR3 GM (Frank Wen, MIT), its instruments matched to the MT-32's by name - close, not the original's sound. MT-32: the same music on Munt's emulation of the Roland MT-32, as the game was written for it. Its ROMs belong to Roland and do not come with the game; put your own control and PCM ROM into the folder below.");
            Add("setting.MusicDevice.choice.adlib", "AdLib");
            Add("setting.MusicDevice.choice.gm", "General MIDI");
            Add("setting.MusicDevice.choice.mt32", "MT-32");
            Add("setting.MusicRecordings", "Music from recordings");
            Add("setting.MusicRecordings.hint", "Your own recordings of the music, one file per piece in the folder below (UW1/Music), play in place of the device above. Name each by the number of the game's piece: 01.ogg for the introduction, 02 to 04 the levels, 05 to 07 combat, 10 Armed, 11 Victory, 12 Death, 13 Fleeing, 15 Maps and Legends (Ogg Vorbis or WAV). A piece without a recording plays on the device.");
            // The second game's pieces (UWMusicSelectorUw2: 1 menu, 2-4 combat, 5 armed, 6 victory, 7 death, 8-15 walking, octal file numbers).
            Add("setting.MusicRecordings.hint.uw2", "Your own recordings of the music, one file per piece in the folder below (UW2/Music), play in place of the device above. Name each by the number of the game's piece: 01.ogg for the main menu, 02 to 04 combat, 05 Armed, 06 Victory, 07 Death, 10 to 17 the worlds' walking themes; the cutscenes use further numbers (Ogg Vorbis or WAV). A piece without a recording plays on the device.");

            // The graphics.
            Add("setting.ClassicWidescreen", "Classic screen widescreen");
            Add("setting.ViewAngle", "View");
            Add("setting.ViewGamma", "Gamma");
            Add("setting.ViewGamma.hint", "Lifts the dark tones of the 3D view, in both modes; the interface keeps its colours. 1.00 is the picture as drawn.");
            Add("setting.TextureLook", "Textures");
            Add("setting.TextureLook.hint", "How the world's pictures are drawn in Remastered - walls, floors, ceilings, things, creatures and the weapon alike: the original's pixels, smooth (filtered bilinear, as the project's 2012 version) or xBR (scaled to four times their size by the pixel art scaler). Outlines stay hard. xBR on things and creatures from the next load of a game on.");
            Add("setting.TextureLook.choice.pixels", "Pixels");
            Add("setting.TextureLook.choice.smooth", "Smooth");
            Add("setting.TextureLook.choice.xbr", "xBR");
            Add("setting.OriginalWorldResolution", "World at the original's resolution");
            Add("setting.OriginalWorldResolutionFactor", "Resolution factor");

            // The palette effects.
            Add("setting.PaletteAmbientOcclusion", "Ambient occlusion");
            Add("setting.PaletteAmbientOcclusion.hint", "Corners, joints and the floor along the walls get darker.");
            Add("setting.PaletteGrime", "Grime along the walls");
            Add("setting.PaletteGrime.hint", "Dirt where a wall or a step meets the floor hides the hard edge, in the palette's colour nearest the tone. Grime works in the Remastered mode too.");
            Add("setting.PaletteGrimeTone", "Grime colour");
            Add("setting.PaletteGrimeTone.choice.none", "No colour");
            Add("setting.PaletteGrimeTone.choice.dirt", "Dirt");
            Add("setting.PaletteGrimeTone.choice.moss", "Moss");
            Add("setting.PaletteGrimeTone.choice.soot", "Soot");
            Add("setting.AmbientLight", "Ambient light");
            Add("setting.AmbientLight.hint", "How bright the world is without a light of your own, in Remastered and Palette colours. 100 % is as shipped, 0 % dark as in the original.");
            Add("setting.IceRelief", "Ice relief (UW2)");
            Add("setting.IceRelief.hint", "How deep the relief of the second game's ice is in Remastered and Palette colours, against the walls' relief. 100 % as the walls, 0 % smooth.");
            Add("setting.LightTone", "Light colour");
            Add("setting.LightTone.hint", "The colour of torches, lanterns, fires and spells in Remastered. Palette colours keeps the original's colours.");
            Add("setting.LightTone.choice.warm", "Warm");
            Add("setting.LightTone.choice.cool", "Cooler");
            Add("setting.LightTone.choice.white", "White");
            Add("setting.PaletteDepth", "Depth");
            Add("setting.PaletteDepth.hint", "Stones stand out from their joints and shift against them as you move, with their shadow.");
            Add("setting.PaletteCavity", "Hollows");
            Add("setting.PaletteCavity.hint", "Joints and recesses get darker.");
            Add("setting.PaletteDitherCell", "Dither grain");
            Add("setting.PaletteDitherCell.hint", "The size of the checker between two shades, in pixels of the picture. Original is one pixel of the 320x200 screen.");
            Add("setting.PaletteDitherCell.original", "Original");
            Add("setting.PaletteGroundShadows", "Ground shadows");
            Add("setting.PaletteGroundShadows.hint", "A dark patch under creatures and things, so they stand on the ground.");
            Add("setting.PaletteGlow", "Glow - lava and flames keep their full colour, in the dark too");
            Add("setting.PaletteLightSources", "Light sources");
            Add("setting.PaletteLightSources.hint", "Torches, candles, lanterns, fires, lava, glowing stones, mushrooms and orbs light their surroundings by the original's own light table, walls cast shadows, fire flickers. The original lights only from you, so lit places beyond your light show here, up to its farthest drawing distance.");

            // The Motion dialog (the explanations of each motion setting).
            Add("setting.MotionSmoothing", "Motion");
            Add("setting.MotionSmoothing.hint", "Original: calculates like the original, including its rounding. Smooth: the same rules without the rounding. Smooth moves the same at every frame rate and may be easier on the stomach. Modern: you slide along walls and round corners, the view stays where you look, sideways and backwards are almost as fast as forwards. Jumps, steps and ledges stay as in the original.");
            Add("setting.MotionSmoothing.choice.original", "Original");
            Add("setting.MotionSmoothing.choice.smooth", "Smooth");
            Add("setting.MotionSmoothing.choice.modern", "Modern");
            Add("setting.SmoothRampTicks", "Response");
            Add("setting.SmoothRampTicks.hint", "How long it takes to get going and to stop in Smooth. 0.6 s is the original on a slow PC, 0.3 s on the PC that DOSBox at 30000 cycles stands for. Shorter feels more direct. Original uses its own frame rate for this.");
            Add("setting.SmoothRampTicks.choice.16", "0.6 s");
            Add("setting.SmoothRampTicks.choice.8", "0.3 s");
            Add("setting.SmoothRampTicks.choice.4", "0.15 s");
            Add("setting.SmoothRampTicks.choice.0", "At once");
            Add("setting.ModernRampTicks", "Response");
            Add("setting.ModernRampTicks.hint", "How long it takes to get going and to stop in Modern, a value of its own beside Smooth's.");
            Add("setting.ModernRampTicks.choice.16", "0.6 s");
            Add("setting.ModernRampTicks.choice.8", "0.3 s");
            Add("setting.ModernRampTicks.choice.4", "0.15 s");
            Add("setting.ModernRampTicks.choice.0", "At once");
            Add("setting.MotionViewStepped", "Picture");
            Add("setting.MotionViewStepped.hint", "Only for Original. Even: the picture moves a little with every screen refresh. Stepped: the picture only moves when the game has calculated, like on an old PC. Smooth is always even.");
            Add("setting.MotionViewStepped.choice.even", "Even");
            Add("setting.MotionViewStepped.choice.stepped", "Stepped");
            Add("setting.OriginalFrameTicks", "Original fps");
            Add("setting.OriginalFrameTicks.hint", "How often per second the Original mode calculates. More is not faster. The original rounds down after every calculation, so with 64 you move a bit slower when swimming or walking backwards, and you reach full speed sooner. With 16 it is the other way round. 32 is like the original in DOSBox at 30000 cycles. Smooth does not use this setting.");
            Add("setting.OriginalFrameTicks.choice.64", "64");
            Add("setting.OriginalFrameTicks.choice.32", "32");
            Add("setting.OriginalFrameTicks.choice.21", "21");
            Add("setting.OriginalFrameTicks.choice.16", "16");
            Add("setting.HeadBobMode", "Head bob");
            Add("setting.HeadBobMode.choice.off", "Off");
            Add("setting.HeadBobMode.choice.original", "Original");
            Add("setting.HeadBobMode.choice.smooth", "Smooth");
            Add("setting.HeadBobStrength", "Strength");
            Add("setting.WeaponJitterMode", "Weapon");
            Add("setting.WeaponJitterMode.choice.off", "Off");
            Add("setting.WeaponJitterMode.choice.original", "Original");
            Add("setting.WeaponJitterMode.choice.smooth", "Smooth");
            Add("setting.WeaponJitterStrength", "Strength");
            Add("setting.SwimViewMode", "Swimming");
            Add("setting.SwimViewMode.choice.off", "Off");
            Add("setting.SwimViewMode.choice.original", "Original");
            Add("setting.SwimViewMode.choice.smooth", "Smooth");
            Add("setting.SwimViewStrength", "Strength");

            // The layout editor's inspector.
            Add("setting.ModernUiPercent", "UI size");
            Add("setting.InterfaceFont", "Font of the modern interface");
            Add("setting.InterfaceFont.hint", "The windows and parts of the modern scheme in the modern font or in the original's. In the Classic Wide preset the switch above decides, as on the classic screen.");
            Add("setting.InterfaceFont.choice.modern", "Modern");
            Add("setting.InterfaceFont.choice.original", "Original");
            Add("setting.MinimapHidden", "Shown");
            Add("setting.MinimapHidden.choice.on", "On");
            Add("setting.MinimapHidden.choice.off", "Off");
            Add("setting.ActionBarHidden", "Shown");
            Add("setting.ActionBarHidden.choice.on", "On");
            Add("setting.ActionBarHidden.choice.off", "Off");
            Add("setting.MinimapTurns", "North");
            Add("setting.MinimapTurns.choice.up", "Up");
            Add("setting.MinimapTurns.choice.turns", "Turns");
            Add("setting.ModernCompass", "Shown");
            Add("setting.ModernCompass.choice.on", "On");
            Add("setting.ModernCompass.choice.off", "Off");
            Add("setting.ModernCompassDisc", "Look");
            Add("setting.ModernCompassDisc.choice.cross", "Cross");
            Add("setting.ModernCompassDisc.choice.disc", "Disc");
            Add("setting.ModernCompassOutline", "Outline");
            Add("setting.ModernCompassOutline.choice.off", "Off");
            Add("setting.ModernCompassOutline.choice.on", "On");
            Add("setting.ModernGemApart", "Power gem");
            Add("setting.ModernGemApart.choice.shelf", "Shelf");
            Add("setting.ModernGemApart.choice.apart", "Apart");
            Add("setting.ModernGemApart.choice.compass", "In compass");
            Add("setting.ModernFlasksApart", "Flasks");
            Add("setting.ModernFlasksApart.choice.shelf", "Shelf");
            Add("setting.ModernFlasksApart.choice.apart", "Apart");
            Add("setting.ModernConversationOriginal", "Look");
            Add("setting.ModernConversationOriginal.choice.modern", "Modern");
            Add("setting.ModernConversationOriginal.choice.original", "Original");
            Add("setting.ModernConversationNoOutline", "Outline");
            Add("setting.ModernConversationNoOutline.choice.on", "On");
            Add("setting.ModernConversationNoOutline.choice.off", "Off");
            Add("setting.ConversationTextPercent", "Text");
            Add("setting.ModernCharacterPage", "Shown");
            Add("setting.ModernCharacterPage.choice.on", "On");
            Add("setting.ModernCharacterPage.choice.off", "Off");
            Add("setting.ModernStatsPanel", "Shown");
            Add("setting.ModernStatsPanel.choice.on", "On");
            Add("setting.ModernStatsPanel.choice.off", "Off");
            Add("setting.ModernRuneTablet", "Shown");
            Add("setting.ModernRuneTablet.choice.on", "On");
            Add("setting.ModernRuneTablet.choice.off", "Off");
            Add("setting.ModernRuneHollow", "Shown");
            Add("setting.ModernRuneHollow.choice.on", "On");
            Add("setting.ModernRuneHollow.choice.off", "Off");
            Add("setting.ModernRuneHollowOutline", "Outline");
            Add("setting.ModernRuneHollowOutline.choice.off", "Off");
            Add("setting.ModernRuneHollowOutline.choice.on", "On");
            Add("setting.ModernSpellHollow", "Look");
            Add("setting.ModernSpellHollow.choice.row", "Row");
            Add("setting.ModernSpellHollow.choice.hollow", "Hollow");
            Add("setting.ModernStoneShelf", "Shown");
            Add("setting.ModernStoneShelf.choice.on", "On");
            Add("setting.ModernStoneShelf.choice.off", "Off");
            Add("setting.ModernStoneShelfWidth", "Width");
            Add("setting.ModernScroll", "Style");
            Add("setting.ModernScroll.choice.modern", "Modern");
            Add("setting.ModernScroll.choice.scroll", "Scroll");
            Add("setting.ModernScrollLines", "Lines");
            Add("setting.ModernScrollWidth", "Width");
            Add("setting.ModernMessageLines", "Lines");
            Add("setting.ModernMessageFade", "Fade out");

            // The inspector's Preset row (UWLayoutPresets.StartIds).
            Add("layout.preset.custom", "Custom");
            Add("layout.preset.modern", "Modern");
            Add("layout.preset.classicmodular", "Classic Modular");
        }
    }
}
