using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S PART OF A SAVE (one save codec, step C1, 2026-12-15; until then the body of UWSaveCodec.Save):
	/// a loaded save or a newly created character; the slot prepared from the loaded save (or from DATA's LEV.ARK and
	/// the creation's PLAYER.DAT); PLAYER.DAT from the record with the save's moment,
	/// then LEV.ARK through UWSaveCodec.SaveWorld with object 1 of the player's level taken from the record just
	/// written; the vitals' clock. Moved as it was in C1, the slot's files byte for byte the same. SINCE C3 the frame
	/// makes the .bak copies, writes BGLOBALS.DAT by one rule and adopts every saved slot (until then only a new
	/// character's).
	/// </summary>
	public sealed class UWSaveCodecUw1 : IUWSaveCodecVariant
	{
		/// <summary>The files a slot is prepared with.</summary>
		private static readonly string[] msBaseFiles = { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT" };

		private readonly UWSavegameStore.Snapshot mOSnapshot;

		/// <summary>pOSnapshot: the place and the save's moment (UWSavegameStore.Snapshot).</summary>
		public UWSaveCodecUw1(UWSavegameStore.Snapshot pOSnapshot)
		{
			mOSnapshot = pOSnapshot;
		}

		public string Refusal(UWGameSession pOSession)
		{
			UWPlayerData lOPlayer = pOSession.Player;

			if (!pOSession.World.IsSavegame && (lOPlayer == null || !lOPlayer.IsNewCharacter))
				return "Saving only works from a loaded savegame or with a newly created character.";

			return null;
		}

		/// <summary>INTO AN EMPTY SLOT the loaded savegame is copied first and then overwritten - the same base as when
		/// saving into its own slot. A NEWLY CREATED CHARACTER has no savegame: then LEV.ARK from the data folder and the
		/// PLAYER.DAT from character creation are the base. BACKUPS: the first write into a slot creates .bak copies.</summary>
		public void PrepareSlot(UWGameSession pOSession, string psSlotPath)
		{
			if (!pOSession.World.IsSavegame)
				fPrepareNewGame(pOSession, psSlotPath);
			else
				fCopyBase(pOSession.World.SavegamePath, psSlotPath);
		}

		public string WriteGameFiles(UWGameSession pOSession, string psSlotPath)
		{
			UWSavegameStore.Snapshot lOSnapshot = mOSnapshot;
			UWSessionWorld lOWorld = pOSession.World;
			UWPlayerData lOPlayer = pOSession.Player;

			UWLevel lOLevel = lOSnapshot.LevelIndex >= 0 && lOWorld.Levels != null && lOSnapshot.LevelIndex < lOWorld.Levels.Count
				? lOWorld.Levels[lOSnapshot.LevelIndex] : null;

			UWPlayerFile lORecord = pOSession.PlayerState.Record.FileUw1;
			string lsError = lORecord != null
				? fWriteFromRecord(pOSession, lORecord, psSlotPath, lOSnapshot, lOLevel, lOPlayer)
				: "No record of the first game to save.";

			if (lsError != null)
				return lsError;

			// Object 1 of the level is the character itself, a second time - from the record, which holds the PLAYER.DAT just
			// written (phase E step E11a-5; read back from the file until then), which is how the original keeps the two identical.
			if (!UWSaveCodec.SaveWorld(pOSession, psSlotPath, UWPlayerData.GetLevelPlayerSlot(lORecord), lOSnapshot.LevelIndex))
				return "Character saved, but not the map.";

			return null;
		}

		public int GameClock(UWGameSession pOSession)
		{
			UWPlayerVitals lOVitals = pOSession.PlayerState != null ? pOSession.PlayerState.Vitals : null;

			return lOVitals != null ? lOVitals.ClockValue : 0;
		}

		/// <summary>
		/// THE FIRST GAME'S PLAYER.DAT FROM ITS RECORD (phase E step E11a-5): the save's moment into the session's record, the
		/// place, the inventory and the player object over it, the file written, and the record holds what was written - as
		/// the original writes its player record from memory. Until E11a-5b the old gathered path (a SavedState over the
		/// slot's base file) was built beside it and compared; it gave the same bytes in every save and smoke run.
		/// </summary>
		private static string fWriteFromRecord(UWGameSession pOSession, UWPlayerFile pORecord, string psSlotPath, UWSavegameStore.Snapshot pOSnapshot,
			UWLevel pOLevel, UWPlayerData pOPlayer)
		{
			string lsFile = Path.Combine(psSlotPath, "PLAYER.DAT");
			List<UWObject> lOWorldObjects = pOLevel != null ? pOLevel.Masterlist : null;
			List<UWObject> lOLoadedRecords = pOPlayer != null ? pOPlayer.InventoryRecords : null;

			// Without a moment (a tool's or a check's save of the place alone) the record goes as it stands, its player object's
			// hit points and inventory with it.
			if (pOSnapshot.Moment != null && !UWSavedStateUw1.WriteMoment(pOSession, pOSnapshot.Moment))
				return "The save's moment found no record of the first game.";

			UWInventoryModel lOInventory = pOSnapshot.Moment != null ? pOSnapshot.Moment.Inventory : null;
			int liHitPoints = pOSnapshot.Moment != null ? pOSnapshot.Moment.Vitals.CurrentHP
				: pORecord.Workspace.Length > UWPlayerRecordUw1.WorkspaceHitPointsOffset ? pORecord.Workspace[UWPlayerRecordUw1.WorkspaceHitPointsOffset]
				: pORecord.Record[UWPlayerRecordLayout.Vitality];
			string lsError = UWPlayerData.BuildSavedFile(pORecord, pOSnapshot.LevelIndex + 1, pOSnapshot.PositionX, pOSnapshot.PositionY,
				pOSnapshot.PositionZ, pOSnapshot.Heading, liHitPoints,
				lOInventory != null ? lOInventory.GetSavegameEquipment() : null,
				lOInventory != null ? (UWObject[])lOInventory.Backpack.Clone() : null,
				lOWorldObjects, lOLoadedRecords, out byte[] lyFile);

			if (lsError != null)
				return lsError;

			try
			{
				UWPlayerData.WriteSavedFile(lsFile, lyFile);
			}
			catch (Exception lOError)
			{
				return "PLAYER.DAT not written: " + lOError.Message;
			}

			pORecord.TakeFrom(UWPlayerFile.Read(lyFile, UWGame.Uw1));

			return null;
		}

		/// <summary>
		/// The first state of a new character: LEV.ARK from the data folder (the levels are written
		/// over it right afterwards) and the PLAYER.DAT from the creation block, encrypted like a
		/// savegame. Whatever was in the slot the frame has backed up (UWSaveCodec.Save).
		/// </summary>
		private static void fPrepareNewGame(UWGameSession pOSession, string psTarget)
		{
			File.Copy(Path.Combine(pOSession.Data.DataPath, "LEV.ARK"), Path.Combine(psTarget, "LEV.ARK"), true);

			File.WriteAllBytes(Path.Combine(psTarget, "PLAYER.DAT"),
				UWPlayerData.Encrypt(pOSession.Player.PlainBytes, UWPlayerData.KeyFor(pOSession.Player.PlainBytes)));
		}

		/// <summary>Brings the base into the target slot if it is not itself the loaded one. An
		/// existing state there is replaced - it gets overwritten anyway. Since C3 (D98) the loaded one is the last
		/// saved slot.</summary>
		private static void fCopyBase(string psSource, string psTarget)
		{
			if (string.Equals(Path.GetFullPath(psSource).TrimEnd('\\', '/'),
				Path.GetFullPath(psTarget).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
				return;

			foreach (string lsFile in msBaseFiles)
			{
				string lsFrom = Path.Combine(psSource, lsFile);

				if (!File.Exists(lsFrom))
					continue;

				// Backed up before by the frame (UWSaveCodec.Save, one save codec C3).
				File.Copy(lsFrom, Path.Combine(psTarget, lsFile), true);
			}
		}
	}
}
