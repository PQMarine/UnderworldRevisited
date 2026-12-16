using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
	/// <summary>
	/// A GAME ON DISK (cleanup step 2.9, 2026-10-14): Load reads a save game folder - or, without one,
	/// the untouched world of the data folder - into a new UWGameSession; SaveWorld writes the
	/// session's levels, automaps, animation lists and map notes back into LEV.ARK; Save writes a
	/// whole slot (PLAYER.DAT, LEV.ARK, BGLOBALS.DAT, DESC).
	///
	/// Built from the codecs that were there: UWPlayerData for PLAYER.DAT, UWLevArkCodec /
	/// UWLevArkLayout / UWLevelWriter for LEV.ARK and UWConversationGlobals for BGLOBALS.DAT. Until
	/// then the load and the LEV.ARK write were the second half of DataImport (LoadGame,
	/// SaveMapData) and the slot write was UWSavegameStore.Write; both now forward here, so their
	/// callers keep working. Moved verbatim: the round trip of the self-check stays byte-identical.
	/// </summary>
	public static class UWSaveCodec
	{

		// ------------------------------------------------- Loading

		/// <summary>
		/// Everything that belongs to one game: world (LEV.ARK with automaps and map notes),
		/// character (PLAYER.DAT) and conversation memory (BGLOBALS.DAT), in a new session. Null or
		/// an invalid folder (one without LEV.ARK) means the data folder, i.e. a fresh world.
		/// </summary>
		public static UWGameSession Load(UWGameData pOData, string psSavegamePath)
		{
			UWGameSession lOPrevious = UWCombatLog.IsOn ? UWGameSession.Current : null;
			UWGameSession lOSession = fLoad(pOData, psSavegamePath);

			// A RESTORED OR NEW GAME STARTS WITH THE WEAPON PUT AWAY (phase E step E5e): the record's drawn bit is saved as it
			// stood (the original saves player->drawn too), and reset_game's punt_fightmode clears it before play.
			lOSession.PlayerState.PutWeaponAwayOnLoad();

			// The combat log's session begins (Todo 11.11): the save's history, the markers, the working file.
			UWCombatLog.StartSession(lOPrevious, lOSession, lOSession.World.IsSavegame ? lOSession.World.SavegamePath : null,
				fSavedClock(lOSession));

			return lOSession;
		}

		/// <summary>The game clock a loaded session starts from (its PLAYER.DAT's), for the combat log's markers.</summary>
		private static long fSavedClock(UWGameSession pOSession)
		{
			UWPlayerFile lOUw2 = pOSession.PlayerState != null ? pOSession.PlayerState.Record.FileUw2 : null;

			if (lOUw2 != null)
				return UWPlayerRecordUw2.GameClock(lOUw2);

			return pOSession.Player != null ? pOSession.Player.ClockValue : 0;
		}

		private static UWGameSession fLoad(UWGameData pOData, string psSavegamePath)
		{
			UWGameSession lOSession = new UWGameSession(pOData);
			UWSessionWorld lOWorld = lOSession.World;

			lOWorld.SavegamePath = null;

			if (!string.IsNullOrEmpty(psSavegamePath) && Directory.Exists(psSavegamePath)
				&& File.Exists(Path.Combine(psSavegamePath, "LEV.ARK")))
				lOWorld.SavegamePath = psSavegamePath;

			string lsFolder = lOWorld.IsSavegame ? lOWorld.SavegamePath : pOData.DataPath;

			lOSession.ConversationMemory = new UWConversationGlobals(pOData.DataPath, lOWorld.IsSavegame ? lOWorld.SavegamePath : null);

			// The second game's world (UW2 plan phase 2 step 2); its character, PLAYER.DAT's record of
			// 0x37D bytes, is not UWPlayerData's layout and comes with phase 2 step 6 - until then the
			// session has none.
			if (pOData.Profile.Game == UWGame.Uw2)
			{
				fLoadLevels(lOWorld, Path.Combine(lsFolder, "LEV.ARK"), pOData.Textures, pOData.Profile.LevArk, true, null);

				// A save's PLAYER.DAT (step 6); DATA's fits neither game's layout (Underworld Exhumed
				// docs/FORMATS.md "PLAYER.DAT").
				string lsPlayer = Path.Combine(lsFolder, PlayerFileName);

				if (lOWorld.IsSavegame && File.Exists(lsPlayer))
					lOSession.PlayerState.Record.Replace(UWPlayerFile.Read(File.ReadAllBytes(lsPlayer), UWGame.Uw2));

				return lOSession;
			}

			lOSession.Player = new UWPlayerData(lsFolder);
			lOSession.Player.AssignTextures(pOData.Textures);
			fLoadLevels(lOWorld, Path.Combine(lsFolder, "LEV.ARK"), pOData.Textures, pOData.Profile.LevArk, false,
				lOWorld.IsSavegame ? Path.Combine(pOData.DataPath, "LEV.ARK") : null);

			return lOSession;
		}

		/// <summary>
		/// LEV.ARK INTO THE SESSION, both games' through UWArk (the second game's since UW2 plan phase 2 step 2,
		/// 2026-10-29; the first game's since cleanup plan 2 step W13b, 2026-12-03 - until then it was read from the
		/// whole file by the header's offsets), its blocks decoded as they are asked for. The kinds of blocks by the
		/// game's numbers (UWLevArkFile; the reasons for 27 and for ninety-nine note blocks stand there).
		/// THE FIRST GAME: nine levels, each from its map block and its texture block, with its animation list and its
		/// automap from blocks of their own. psDataLevels: the game's own DATA\LEV.ARK for a save, whose dying
		/// creation-trap templates are repaired from it first, in the file's bytes (UWTemplateRepair).
		/// THE SECOND GAME: each of the 80 levels with a map block becomes a UWLevel (with its texture block, its
		/// overlays and timers inside the map block); the shipped file has 42 (Underworld Exhumed docs/FORMATS.md
		/// "LEV.ARK"). Its automaps of levels 74 and 79, which have no map block, stay in the archive only.
		/// A level without a map block stays null. Automaps and notes by the same numbers in both games; the notes are
		/// the first game's records, kept for every page.
		/// RawLevelData keeps the file as read.
		/// </summary>
		private static void fLoadLevels(UWSessionWorld pOWorld, string psLevelFullPath, UWTextures pOTextures, UWLevArkFile pOFile,
			bool pbUw2, string psDataLevels)
		{
			byte[] lyRaw = File.ReadAllBytes(psLevelFullPath);

			if (psDataLevels != null && File.Exists(psDataLevels))
			{
				List<string> lORepaired = UWTemplateRepair.Repair(lyRaw, File.ReadAllBytes(psDataLevels), pOFile);

				if (lORepaired.Count > 0)
					UWLog.Info("[Savegame] dying creation-trap templates restored from the game's data (a save made before 2026-10-11): "
						+ string.Join(", ", lORepaired));
			}

			UWArk lOArk = UWArk.Read(lyRaw, pbUw2 ? UWArk.LayoutEnum.Uw2 : UWArk.LayoutEnum.Uw1);
			List<UWLevel> lOLevels = new List<UWLevel>();

			pOWorld.RawLevelData = lyRaw;
			pOWorld.Ark = lOArk;

			for (int liLevel = 0; liLevel < pOFile.LevelCount; liLevel++)
			{
				byte[] lyBlock = fArkBlock(lOArk, pOFile.MapBlock(liLevel));

				if (lyBlock.Length < pOFile.BlockSize)
				{
					lOLevels.Add(null);

					continue;
				}

				byte[] lyTextures = fArkBlock(lOArk, pOFile.TextureMapBlock(liLevel));
				byte[] lyAutomap = fArkBlock(lOArk, pOFile.AutomapBlock(liLevel));
				UWLevel lOLevel;

				if (pbUw2)
				{
					lOLevel = new UWLevel(liLevel + 1, lyBlock, lyTextures, pOTextures, pOFile);
				}
				else
				{
					lOLevel = new UWLevel(liLevel + 1, lyBlock, lyTextures, pOTextures);

					// The animation list (UWAnimationOverlay), a block of its own.
					lOLevel.LoadAnimations(fArkBlock(lOArk, pOFile.AnimationBlock(liLevel)));

					// The first game takes the 0x1000 bytes an automap block starts with.
					if (lyAutomap.Length > 0x1000)
						System.Array.Resize(ref lyAutomap, 0x1000);
				}

				lOLevel.LoadAutomap(lyAutomap);
				lOLevels.Add(lOLevel);
			}

			pOWorld.Levels = lOLevels;

			for (int liLevel = 0; liLevel < pOFile.MapNoteLevelCount; liLevel++)
				pOWorld.SetMapNotes(liLevel, UWLevel.ParseMapNoteBlock(fArkBlock(lOArk, pOFile.MapNoteBlock(liLevel))));
		}

		public const string PlayerFileName = "PLAYER.DAT";

		/// <summary>The second game's schedules, copied with a save (its rules come in phase 4).</summary>
		public const string ScheduleFileName = "SCD.ARK";

		/// <summary>
		/// A NEW SECOND-GAME CHARACTER IN THE SESSION (UW2 plan phase 3 step 5): its PLAYER.DAT built from
		/// the creation's choices (UWPlayerRecordUw2.NewCharacter). The session must hold a world begun
		/// without a save.
		/// </summary>
		public static void StartNewCharacterUw2(UWGameSession pOSession, UWPlayerData.NewCharacter pOCharacter)
		{
			pOSession.PlayerState.Record.Replace(UWPlayerRecordUw2.NewCharacter(pOCharacter));
		}

		/// <summary>A block of the archive, empty when it is beyond its blocks or absent.</summary>
		private static byte[] fArkBlock(UWArk pOArk, int piBlock)
		{
			return piBlock >= 0 && piBlock < pOArk.BlockCount ? pOArk.ReadBlock(piBlock) : new byte[0];
		}

		// ------------------------------------------------- LEV.ARK

		/// <summary>
		/// Writes map notes, automaps AND the levels themselves (tiles and objects, see
		/// UWLevelWriter) back into LEV.ARK.
		///
		/// THROUGH THE ARCHIVE (UWArk, since cleanup plan 2 step W13b, 2026-12-03; until then the file was assembled
		/// here by hand): every block the model knows is written into it, the others stay as read, and the file
		/// is written whole. A block of the same length stays where it lay; a NEW block and one whose LENGTH
		/// CHANGED (a page of notes with a line more or less) go to the file's end, as the original's put_arc
		/// puts them (Underworld Exhumed uw1 sys/ARC.C:89). Until W13b a block that grew stayed in its place
		/// and the following ones moved - the same blocks, in another order. A save without changes gives the
		/// file back byte for byte.
		///
		/// No backup here since one save codec C3 (2026-12-15; until then LEV.ARK.bak before the first write): a slot's
		/// .bak copies are UWSaveCodec.Save's. A page of notes without lines gets the start zero - that is how the file marks a block that does not exist (UWArk.RemoveBlock).
		/// </summary>
		/// <param name="psTargetFolder">Selects the save game that is written to - empty means the
		/// loaded one. Saving from the options panel (see UWSavegameWriter) selects the folder
		/// and writes location and map into it.</param>
		/// <param name="pyPlayerSlot">The player object for object 1 of level piPlayerLevel
		/// (see UWPlayerData.GetLevelPlayerSlot). Without it, object 1 stays as it was - for
		/// a new character that would be the junk data from DATA\LEV.ARK.</param>
		public static bool SaveWorld(UWGameSession pOSession, string psTargetFolder = null, byte[] pyPlayerSlot = null, int piPlayerLevel = -1)
		{
			UWSessionWorld lOWorld = pOSession != null ? pOSession.World : null;

			if (lOWorld == null || lOWorld.Ark == null || lOWorld.Ark.Layout != UWArk.LayoutEnum.Uw1)
				return false;

			// Without a save game only into an explicitly named folder - that is the case of
			// a newly created character whose world still comes from the data folder.
			if (!lOWorld.IsSavegame && string.IsNullOrEmpty(psTargetFolder))
				return false;

			string lsFolder = string.IsNullOrEmpty(psTargetFolder) ? lOWorld.SavegamePath : psTargetFolder;
			string lsPath = Path.Combine(lsFolder, "LEV.ARK");

			if (!File.Exists(lsPath))
				return false;

			UWArk lOArk = lOWorld.Ark;
			List<UWLevel> lOLevels = lOWorld.Levels;
			UWLevArkFile lOFile = pOSession.Game.LevArk;
			Dictionary<UWObject, int>[] lOIndices = new Dictionary<UWObject, int>[lOFile.LevelCount];

			UWLevelWriter.Warnings.Clear();

			// IN THE ORDER OF THE BLOCKS' NUMBERS: the maps, the animation lists, the automaps, the notes. The order
			// decides only where blocks go that are new or changed their length - those lie at the file's end in the
			// order they were written (UWArk.WriteBlock, put_arc's rule).
			for (int liBlock = 0; liBlock < lOArk.BlockCount; liBlock++)
			{
				// THE LEVELS THEMSELVES - tiles and objects, i.e. the state of the world (since
				// 2026-09-10, see UWLevelWriter). The basis is the block as it last stood in
				// the file; only what the model knows is overwritten.
				int liMapLevel = lOFile.MapLevelOf(liBlock);

				if (lOLevels != null && liMapLevel >= 0 && liMapLevel < lOLevels.Count
					&& lOArk.StoredLength(liBlock) >= lOFile.BlockSize)
				{
					byte[] lyOriginal = lOArk.ReadBlock(liBlock);

					if (lyOriginal.Length != lOFile.BlockSize)
						Array.Resize(ref lyOriginal, lOFile.BlockSize);

					byte[] lyMap = UWLevelWriter.BuildBlock(lOLevels[liMapLevel], lyOriginal);

					lOIndices[liMapLevel] = UWLevelWriter.LastIndices;

					// Object 1 of the level, the player character (UWPlayerData.GetLevelPlayerSlot).
					if (liMapLevel == piPlayerLevel && pyPlayerSlot != null && pyPlayerSlot.Length == UWLevArkLayout.MobileRecordSize)
						Array.Copy(pyPlayerSlot, 0, lyMap, UWLevArkLayout.PlayerSlotOffset, pyPlayerSlot.Length);

					lOArk.WriteBlock(liBlock, lyMap);

					continue;
				}

				// THE ANIMATION LIST follows its level: the entries with the numbers the writer just
				// gave the objects (until 2026-10-11 the block was copied unchanged, so a silver tree
				// planted here stood still in the original).
				int liAnimationLevel = lOFile.AnimationLevelOf(liBlock);

				if (liAnimationLevel >= 0 && lOLevels != null
					&& liAnimationLevel < lOLevels.Count && lOLevels[liAnimationLevel].Animations != null
					&& lOLevels[liAnimationLevel].Animations.IsLoaded)
				{
					Dictionary<UWObject, int> lOMap = lOIndices[liAnimationLevel];

					lOArk.WriteBlock(liBlock, lOLevels[liAnimationLevel].Animations.Serialize(
						pOObject => lOMap != null && lOMap.TryGetValue(pOObject, out int liIndex) ? liIndex : -1));

					continue;
				}

				// THE NOTES OF A PAGE. A page without lines has no block (BuildMapNoteBlock); one whose length
				// changed goes to the file's end.
				int liNoteLevel = lOFile.MapNoteLevelOf(liBlock);

				if (liNoteLevel >= 0)
				{
					byte[] lyNotes = BuildMapNoteBlock(lOWorld.GetMapNotes(liNoteLevel));

					if (lyNotes != null)
						lOArk.WriteBlock(liBlock, lyNotes);
					else if (lOArk.IsPresent(liBlock))
						lOArk.RemoveBlock(liBlock);

					continue;
				}

				// The automap comes from the level itself - that is where walking records which
				// tiles were entered.
				int liAutomapLevel = lOFile.AutomapLevelOf(liBlock);

				if (liAutomapLevel >= 0 && lOLevels != null && liAutomapLevel < lOLevels.Count
					&& lOLevels[liAutomapLevel].AutomapTiles != null)
					lOArk.WriteBlock(liBlock, (byte[])lOLevels[liAutomapLevel].AutomapTiles.Clone());

				// Every other block stays as the archive read it.
			}

			byte[] lyOut = lOArk.ToBytes();

			File.WriteAllBytes(lsPath, lyOut);

			// Our own state follows the file.
			lOWorld.RawLevelData = lyOut;

			return true;
		}

		/// <summary>
		/// A note block: 54 bytes per line, 50 of them text. Without lines the block does not exist.
		///
		/// DEVIATION FROM THE ORIGINAL, deliberate: there the LAST line of a level cannot be
		/// deleted at all - it is back as soon as the map is reopened, without any
		/// save (reproduced per user on levels 46 and 99, 2026-09-03; per user 2026-09-25 only seen on
		/// the note pages beyond level 9, the real levels 1 to 9 delete it). Here it
		/// disappears together with its block.
		/// </summary>
		public static byte[] BuildMapNoteBlock(List<UWLevel.MapNote> pONotes)
		{
			if (pONotes == null || pONotes.Count == 0)
				return null;

			const int liRecordSize = 54;
			const int liTextSize = 50;

			byte[] lyBlock = new byte[pONotes.Count * liRecordSize];

			for (int liNote = 0; liNote < pONotes.Count; liNote++)
			{
				int liAt = liNote * liRecordSize;

				string lsText = pONotes[liNote].Text ?? string.Empty;

				// A note read from the file with its text unchanged goes back byte for byte, the
				// original's leftovers after the text's zero included (UWLevel.MapNote.TextField,
				// 2026-10-23: without them a save the original wrote came back 16 bytes off).
				if (fFieldHolds(pONotes[liNote].TextField, lsText, liTextSize))
					Array.Copy(pONotes[liNote].TextField, 0, lyBlock, liAt, liTextSize);
				else
					for (int liChar = 0; liChar < lsText.Length && liChar < liTextSize - 1; liChar++)
						lyBlock[liAt + liChar] = (byte)lsText[liChar];

				lyBlock[liAt + 0x32] = (byte)(pONotes[liNote].X & 0xFF);
				lyBlock[liAt + 0x33] = (byte)((pONotes[liNote].X >> 8) & 0xFF);
				lyBlock[liAt + 0x34] = (byte)(pONotes[liNote].Y & 0xFF);
				lyBlock[liAt + 0x35] = (byte)((pONotes[liNote].Y >> 8) & 0xFF);
			}

			return lyBlock;
		}

		/// <summary>Whether the raw field still spells the text, up to its zero.</summary>
		private static bool fFieldHolds(byte[] pyField, string psText, int piTextSize)
		{
			if (pyField == null || pyField.Length != piTextSize || psText.Length >= piTextSize)
				return false;

			for (int liChar = 0; liChar < psText.Length; liChar++)
				if (pyField[liChar] != (byte)psText[liChar])
					return false;

			return pyField[psText.Length] == 0;
		}

		// ------------------------------------------------- A whole slot

		/// <summary>The files a save replaces in its slot, backed up once before (D97 (b)): both games' PLAYER.DAT, LEV.ARK and
		/// BGLOBALS.DAT, the second game's SCD.ARK (a first game's slot has none).</summary>
		private static readonly string[] msReplacedFiles = { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT", "SCD.ARK" };

		/// <summary>
		/// ONE SAVE FOR BOTH GAMES (one save codec, step C1, 2026-12-15): a slot written from the session, the game's
		/// part through its codec variant (UWSaveCodecUw1; the second game's from C2). Returns null on success, otherwise
		/// an error message. THE FRAME: the session, the variant's refusal, the slot's folder; the slot prepared; the game's
		/// files (PLAYER.DAT, LEV.ARK and what else the game keeps); BGLOBALS.DAT from the conversation memory; DESC; the
		/// slot adopted as the loaded save; the combat log beside the new PLAYER.DAT (Todo 11.11).
		/// C3 (2026-12-15), ONE RULE WHERE EACH GAME HAD ITS OWN:
		/// - BACKUPS (D97 (b)): every file a save replaces gets a .bak of the one there, once, before the first write into
		///   the slot - until then the first game's alone, in three places (its base copy, SaveWorld,
		///   UWPlayerData.WriteSavedFile), never BGLOBALS.DAT when saving into its own slot, and an empty slot got .bak
		///   copies of the base it had just been filled with (the loaded save's files) - now it gets none.
		/// - BGLOBALS.DAT (D100 (a)) only from a loaded memory, the first game's rule; the second wrote it whenever there
		///   was one. Both games ship BABGLOBS.DAT, so the memory is loaded in every intact install: no save changes.
		/// - ADOPTING (D98 (a)): the saved slot becomes the loaded save in both games, the second game's rule; the first
		///   adopted only a new character's first save and stayed on the loaded save after a save into another slot.
		/// </summary>
		public static string Save(UWGameSession pOSession, string psSlotPath, IUWSaveCodecVariant pOVariant, string psDescription)
		{
			if (pOSession == null || pOSession.Data == null)
				return "No level loaded.";

			string lsRefusal = pOVariant.Refusal(pOSession);

			if (lsRefusal != null)
				return lsRefusal;

			if (string.IsNullOrEmpty(psSlotPath))
				return "No savegame folder found.";

			try
			{
				Directory.CreateDirectory(psSlotPath);

				foreach (string lsFile in msReplacedFiles)
				{
					string lsPath = Path.Combine(psSlotPath, lsFile);

					if (File.Exists(lsPath) && !File.Exists(lsPath + ".bak"))
						File.Copy(lsPath, lsPath + ".bak");
				}

				pOVariant.PrepareSlot(pOSession, psSlotPath);
			}
			catch (Exception lOError)
			{
				return "Could not prepare the slot: " + lOError.Message;
			}

			string lsError = pOVariant.WriteGameFiles(pOSession, psSlotPath);

			if (lsError != null)
				return lsError;

			if (pOSession.ConversationMemory != null && pOSession.ConversationMemory.IsLoaded)
			{
				try
				{
					File.WriteAllBytes(Path.Combine(psSlotPath, "BGLOBALS.DAT"), pOSession.ConversationMemory.Serialize());
				}
				catch (Exception lOError)
				{
					return "Conversation memory not written: " + lOError.Message;
				}
			}

			try
			{
				File.WriteAllBytes(Path.Combine(psSlotPath, "DESC"), UWSavegameStore.EncodeDescription(psDescription));
			}
			catch (Exception lOError)
			{
				return "Name not written: " + lOError.Message;
			}

			AdoptSavegame(pOSession, psSlotPath);

			UWCombatLog.WriteForSave(pOSession, psSlotPath, pOVariant.GameClock(pOSession));

			return null;
		}

		/// <summary>
		/// From now on this folder counts as the loaded save game - after the first save of a newly
		/// created character that ran from the data folder until then. Afterwards everything saves
		/// and loads as if the game had been started from there.
		/// </summary>
		public static void AdoptSavegame(UWGameSession pOSession, string psSavegamePath)
		{
			if (pOSession != null && !string.IsNullOrEmpty(psSavegamePath) && Directory.Exists(psSavegamePath))
				pOSession.World.SavegamePath = psSavegamePath;
		}
	}

	/// <summary>
	/// A GAME'S PART OF A SAVE (one save codec, step C1, 2026-12-15): what UWSaveCodec.Save leaves to the game. Each
	/// save makes its own (the place and the moment it was asked with).
	/// </summary>
	public interface IUWSaveCodecVariant
	{
		/// <summary>Why this session cannot be saved, or null.</summary>
		string Refusal(UWGameSession pOSession);

		/// <summary>The slot's base before the game's files are written (the folder exists); throws on failure.</summary>
		void PrepareSlot(UWGameSession pOSession, string psSlotPath);

		/// <summary>PLAYER.DAT, LEV.ARK and the game's other files. Returns null, or what failed.</summary>
		string WriteGameFiles(UWGameSession pOSession, string psSlotPath);

		/// <summary>The game clock the combat log is written with.</summary>
		int GameClock(UWGameSession pOSession);
	}
}
