using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE INSTALLATION'S DATA (cleanup step 2.7, 2026-10-14): everything read from the data
	/// folder that no game changes - palettes, textures, strings, the object and creature tables,
	/// conversations, terrain, fonts, sound, shades and the small misc files. One instance per data
	/// folder, shared by every game started from it; the changeable part of a game lives in
	/// UWGameSession.
	///
	/// Until then this was the first half of DataImport (its fLoadStaticData), mixed with the game
	/// state in one class. DataImport keeps forwarding every member, so the callers that take a
	/// DataImport keep working while they move over one by one.
	///
	/// Immutable after construction, except for the cutscene cache, which only remembers what was
	/// read from the CUTS folder, and the strings' language, which UseGameText changes in place
	/// (translation step 3R).
	/// </summary>
	public sealed class UWGameData
	{
		/// <summary>The game this data belongs to (Docs/UW2-PLAN.md section 4.1).</summary>
		public IUWGameProfile Profile { get; }

		/// <summary>Folder with the game data (DATA), needed for files outside of it - see
		/// GetCutscene.</summary>
		public string DataPath { get; }

		/// <summary>Raw 256-colour palettes (PALS.DAT/ALLPALS.DAT) - needed where a real palette
		/// colour is required instead of one taken from a graphic, e.g. for the single-colour
		/// faces of the baked-in 3D models (see UW3DModelImport).</summary>
		public UWPalettes Palettes { get; }

		/// <summary>Brightness level lookup tables (LIGHT.DAT) - see UWLightLevels.</summary>
		public UWLightLevels LightLevels { get; }

		public UWTextures Textures { get; }

		public UWStrings Strings { get; }

		public UWWeaponAnimations WeaponAnimations { get; }

		public UWWearables Wearables { get; }

		public UWCursors Cursors { get; }

		public UWPowerGem PowerGem { get; }

		public UWFlasks Flasks { get; }

		/// <summary>Properties of whole object ranges from OBJECTS.DAT, e.g. light sources.</summary>
		public UWObjectProperties ObjectProperties { get; }

		/// <summary>Properties every object has (COMOBJ.DAT) - height, radius, mass, value,
		/// pickupability. See UWCommonObjectProperties.</summary>
		public UWCommonObjectProperties CommonObjectProperties { get; }

		/// <summary>Class-specific tables from OBJECTS.DAT - weapons, armour, creatures. See
		/// UWObjectClassProperties.</summary>
		public UWObjectClassProperties ObjectClassProperties { get; }

		/// <summary>Creature animations from the "crit" folder - see UWCritterAnimations (the first
		/// game's; not loaded for the second).</summary>
		public UWCritterAnimations CritterAnimations { get; }

		/// <summary>The second game's creature art - see UWCritterArtUw2; null for the first game.</summary>
		public UWCritterArtUw2 CritterArtUw2 { get; }

		/// <summary>Conversation programs from CNV.ARK - see UWConversations.</summary>
		public UWConversations Conversations { get; }

		/// <summary>Terrain properties of the textures (TERRAIN.DAT) - water, lava, windows,
		/// stairs. See UWTerrain.</summary>
		public UWTerrain Terrain { get; }

		/// <summary>The six original fonts (FONT*.SYS) - see UWFonts.</summary>
		public UWFonts Fonts { get; }

		/// <summary>Combination rules for items (CMB.DAT) - see UWObjectCombining.</summary>
		public UWObjectCombining ObjectCombining { get; }

		/// <summary>Colour lookup tables for transparency (XFER.DAT) - see
		/// UWTransparencyTables.</summary>
		public UWTransparencyTables TransparencyTables { get; }

		/// <summary>Lighting and view distance (SHADES.DAT) - see UWShades.</summary>
		public UWShades Shades { get; }

		/// <summary>The small remaining files: MONO.DAT, WEAPONS.CM, SKILLS.DAT as well as the
		/// undocumented LIGHTS.DAT and CHRGEN.DAT as raw bytes.</summary>
		public UWMiscDataFiles MiscDataFiles { get; }

		/// <summary>GRAVE.DAT: one byte per grave number, its picture in CS401.N01 plus one (UWEndgameRules.GetGraveFrame);
		/// empty where the folder has none. Read on first use, once per data folder (cleanup plan 2 G-e3, D134 (a): a static
		/// of UWEndgameRules until then, read from the first data folder asked and kept for good - another installation
		/// still showed the first one's pictures).</summary>
		public byte[] Graves
		{
			get
			{
				if (myGraves == null)
				{
					string lsPath = Path.Combine(DataPath, "GRAVE.DAT");

					myGraves = File.Exists(lsPath) ? File.ReadAllBytes(lsPath) : new byte[0];
				}

				return myGraves;
			}
		}

		private byte[] myGraves;

		private int miStartX = -1;

		private int miStartY = -1;

		private bool mbStartRead;

		/// <summary>The height a new character stands at on a square of the first level, as player_setup puts it on the
		/// floor (UWStartSquare.HeightOnTile), from the data's own LEV.ARK - not a loaded save's; false where it cannot
		/// be read.</summary>
		public bool TryGetStartHeight(int piX, int piY, out int piZ)
		{
			return TryReadStartHeight(DataPath, Profile, piX, piY, out piZ);
		}

		/// <summary>TryGetStartHeight for any DATA folder (the character creation's, of the mods as they stand when it opens).</summary>
		public static bool TryReadStartHeight(string psDataPath, IUWGameProfile pOProfile, int piX, int piY, out int piZ)
		{
			piZ = 0;

			string lsLevels = string.IsNullOrEmpty(psDataPath) ? null : Path.Combine(psDataPath, "LEV.ARK");

			if (pOProfile == null || pOProfile.Game != UWGame.Uw1 || lsLevels == null || !File.Exists(lsLevels)
				|| !UWStartSquare.TryReadFirstLevelTile(File.ReadAllBytes(lsLevels), piX, piY, out int liHeight, out int liType))
				return false;

			piZ = UWStartSquare.HeightOnTile(liHeight, liType);

			return true;
		}

		/// <summary>The new-game square the first game's program holds (UWStartSquare), read once from the
		/// program beside DATA; false for the second game, a missing program or no clear call.</summary>
		public bool TryGetStartSquare(out int piX, out int piY)
		{
			if (!mbStartRead)
			{
				mbStartRead = true;

				if (TryReadStartSquare(DataPath, Profile, out int liX, out int liY))
				{
					miStartX = liX;
					miStartY = liY;
				}
			}

			piX = miStartX;
			piY = miStartY;

			return miStartX >= 0;
		}

		/// <summary>TryGetStartSquare for any DATA folder, read anew - the program beside it.</summary>
		public static bool TryReadStartSquare(string psDataPath, IUWGameProfile pOProfile, out int piX, out int piY)
		{
			piX = -1;
			piY = -1;

			if (pOProfile == null || pOProfile.Game != UWGame.Uw1 || string.IsNullOrEmpty(psDataPath))
				return false;

			string lsRoot = Path.GetDirectoryName(psDataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			string lsProgram = lsRoot != null ? Path.Combine(lsRoot, pOProfile.Executable) : null;

			return lsProgram != null && File.Exists(lsProgram) && UWStartSquare.TryRead(File.ReadAllBytes(lsProgram), out piX, out piY);
		}

		/// <summary>The game-text pack laid over the English strings (translation wave 1, 2026-10-26):
		/// null without one, or when its file could not be read - the strings are the player's English
		/// then. See UWGameTextPack.</summary>
		public UWGameTextPack GameText { get; private set; }

		/// <summary>The pack's file as asked for (null: none), so a cache of the data knows the language.</summary>
		public string GameTextFile { get; private set; }

		/// <summary>The grammar the strings' names are written for (translation wave 2, 2026-10-26): the
		/// pack's language's (UWGrammar.For with the code of its file name, Languages/de.strings.tsv the
		/// German), English without a pack or when it could not be read.</summary>
		public IUWGrammar Grammar { get; private set; } = UWGrammar.English;

		private readonly Dictionary<string, UWCutscene> mOCutscenes = new Dictionary<string, UWCutscene>();

		/// <summary>Reads every file of the data folder that does not depend on a save game; with a
		/// game-text pack (psGameTextFile, Languages/&lt;code&gt;.strings.tsv) its texts are laid over the
		/// English strings at once, before anything reads them.</summary>
		/// <summary>
		/// The data of a data folder for the game of pOProfile, which must be named (phase B step 2, 2026-11-28: until then
		/// null read as the first game's, and an overload without it took the first game silently).
		///
		/// THE SECOND GAME'S (UW2 plan phase 2 step 1, 2026-10-29): the readers whose files differ take
		/// the game - the textures (T64.TR, its .GR names, the BYT.ARK screens), the weapon pictures
		/// (WEAP.DAT, WEAP.GR), the conversations (CNV.ARK through UWArk), the terrain (a word per
		/// texture), the sound (SOUNDS.DAT's eight-byte entries, the VOC effects, UWR/UWA music), the
		/// weapon palettes (WEAP.CM) - and its creature art is CritterArtUw2. The rest reads the same
		/// layouts in both games; what their contents mean for the second game's rules is held to them
		/// in the later phases.
		/// </summary>
		public UWGameData(string psPath, string psGameTextFile, IUWGameProfile pOProfile)
		{
			Profile = pOProfile ?? throw new System.ArgumentNullException(nameof(pOProfile), "name the game whose data this is");
			DataPath = psPath;
			GameTextFile = psGameTextFile;

			UWGame leGame = Profile.Game;

			Palettes = new UWPalettes(psPath);
			LightLevels = new UWLightLevels(psPath);
			Textures = new UWTextures(psPath, Palettes, leGame);
			PowerGem = new UWPowerGem(Textures);
			Flasks = new UWFlasks(Textures);
			WeaponAnimations = new UWWeaponAnimations(psPath, Textures.GetTexturesByType(UWTexture.TextureTypes.WEAPONS), leGame);
			Wearables = new UWWearables(Textures, WeaponAnimations.Black);
			Cursors = new UWCursors(Textures.GetTexturesByType(UWTexture.TextureTypes.CURSORS));
			ObjectProperties = new UWObjectProperties(psPath);
			CommonObjectProperties = new UWCommonObjectProperties(psPath);
			ObjectClassProperties = new UWObjectClassProperties(psPath);
			CritterAnimations = new UWCritterAnimations(psPath);
			CritterArtUw2 = leGame == UWGame.Uw2 ? new UWCritterArtUw2(psPath) : null;
			Conversations = new UWConversations(psPath, leGame);
			Terrain = new UWTerrain(psPath, leGame);
			Fonts = new UWFonts(psPath);
			Textures.Words = new UWPictureWords(Fonts, leGame);
			ObjectCombining = new UWObjectCombining(psPath);
			TransparencyTables = new UWTransparencyTables(psPath, leGame);
			Shades = new UWShades(psPath);
			MiscDataFiles = new UWMiscDataFiles(psPath, leGame);
			Strings = new UWStrings(File.ReadAllBytes(Path.Combine(psPath, "STRINGS.PAK")));

			if (!string.IsNullOrEmpty(psGameTextFile))
				GameText = UWGameTextPack.Load(psGameTextFile, Strings);

			if (GameText != null)
				Grammar = UWGrammar.For(UWGrammar.CodeOfPackFile(psGameTextFile));
		}

		/// <summary>
		/// ANOTHER LANGUAGE WHILE THE GAME RUNS (translation step 3R, 2026-10-26): the player's English
		/// strings read anew from STRINGS.PAK, the pack (psGameTextFile, null for none) laid over them,
		/// the grammar chosen again - exactly what a fresh load with that pack gives (the self-check
		/// GameTextSwitch compares it). The strings change IN PLACE: the same UWStrings and the same
		/// block lists, refilled, so whoever holds them (a conversation's string block, a character
		/// creation, the spawner) reads the new language from then on. Returns the pack laid over
		/// (null without one, or when its file could not be read: English then); false and nothing
		/// changed when STRINGS.PAK itself cannot be read.
		/// </summary>
		public bool UseGameText(string psGameTextFile, out UWGameTextPack pOPack)
		{
			pOPack = null;

			UWStrings lOFresh;

			try
			{
				lOFresh = new UWStrings(File.ReadAllBytes(Path.Combine(DataPath, "STRINGS.PAK")));
			}
			catch (System.Exception)
			{
				return false;
			}

			if (!string.IsNullOrEmpty(psGameTextFile))
				pOPack = UWGameTextPack.Load(psGameTextFile, lOFresh);

			foreach (KeyValuePair<int, UWStringBlock> lOPair in lOFresh.Blocks)
			{
				if (Strings.Blocks.TryGetValue(lOPair.Key, out UWStringBlock lOBlock) && lOBlock != null && lOBlock.Strings != null)
				{
					lOBlock.Strings.Clear();
					lOBlock.Strings.AddRange(lOPair.Value.Strings);
				}
				else
				{
					Strings.Blocks[lOPair.Key] = lOPair.Value;
				}
			}

			GameTextFile = psGameTextFile;
			GameText = pOPack;
			Grammar = pOPack != null ? UWGrammar.For(UWGrammar.CodeOfPackFile(psGameTextFile)) : UWGrammar.English;

			return true;
		}

		public string GetTextureDescription(int piTextureIndex)
		{
			return Strings.Blocks[10].Strings[piTextureIndex];
		}

		public string GetObjectDescription(int pObjectId)
		{
			return Strings.Blocks[4].Strings[pObjectId];
		}

		public string GetObjectLookAndQualityDescription(int pObjectId)
		{
			return Strings.Blocks[5].Strings[pObjectId];
		}

		public string GetWallTextBookDescription(int pObjectId)
		{
			return Strings.Blocks[3].Strings[pObjectId];
		}

		/// <summary>Readable inscriptions (block 8): wall writings, plaques, signs, runes, shrine
		/// texts - and from index 370 on the matching introductions ("The writing reads: ", "The
		/// plaque reads: ", ...). See UWObjectMechanics.GetWritingTextIndex/GetWritingPrefixIndex.
		/// </summary>
		public string GetReadableText(int piIndex)
		{
			return Strings.Blocks[8].Strings[piIndex];
		}

		/// <summary>The text of a book or scroll (block 3) - for the index see
		/// UWObjectMechanics.GetBookStringIndex. Empty means: not a text but a picture.</summary>
		public string GetBookText(int piIndex)
		{
			if (piIndex < 0 || Strings == null || !Strings.Blocks.ContainsKey(3))
				return string.Empty;

			var lOStrings = Strings.Blocks[3].Strings;

			return piIndex < lOStrings.Count ? lOStrings[piIndex] : string.Empty;
		}

		/// <summary>General game messages (block 1) - the feedback messages not tied to a level,
		/// e.g. "The cauldron is empty." or the fountain texts. Index is the ALREADY PARSED index,
		/// i.e. the one from the string export; the project's usual +1 only applies when starting
		/// from an object id.</summary>
		public string GetGeneralMessage(int piIndex)
		{
			return Strings.Blocks[1].Strings[piIndex];
		}

		/// <summary>Level-related event messages (block 9), e.g. the texts of the a_text string
		/// traps - see UWObjectMechanics.GetTextTrapStringIndex for how the index is formed. Block
		/// 9 also contains global texts (intro sequence, special messages like "The doors are
		/// securely locked.") in the lower 64 entries, which do NOT belong to a level.</summary>
		public string GetLevelMessage(int piIndex)
		{
			return Strings.Blocks[9].Strings[piIndex];
		}

		/// <summary>Cutscene animation from the "cuts" folder, which lies NEXT TO "data" (i.e.
		/// C:\UW\CUTS alongside C:\UW\DATA). The result is cached because a file is needed several
		/// times (e.g. CS400.N01 for the windows of every level). If the folder is missing (with an
		/// incomplete copy of the game data it is often only in the CD image), null is returned
		/// instead of an exception.</summary>
		public UWCutscene GetCutscene(string psFileName)
		{
			UWCutscene lOResult;

			if (mOCutscenes.TryGetValue(psFileName, out lOResult))
				return lOResult;

			string lsRoot = Path.GetDirectoryName(DataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			string lsPath = Path.Combine(Path.Combine(lsRoot, "CUTS"), psFileName);
			lOResult = File.Exists(lsPath) ? new UWCutscene(lsPath) : null;
			mOCutscenes[psFileName] = lOResult;

			return lOResult;
		}
	}
}
