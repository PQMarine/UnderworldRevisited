using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S PART OF A SAVE (one save codec, step C2, 2026-12-15; until then UWSaveCodec.SaveUw2, UW2 plan
	/// phase 2 step 6, 2026-10-29), the original's save as Underworld Exhumed docs/FORMATS.md has it: LEV.ARK through UWArk -
	/// every level's block written back from the session by UWLevelWriter (the shared 0x7C08 bytes) with its animation
	/// overlays and timers inside it (Anim_Save zeroes what follows the count, MAP.C:169), each automap and each page's
	/// notes, kept or appended by put_arc's rules and compressed where that is shorter (decision 4); PLAYER.DAT - the
	/// loaded save's, else one without a save (UWPlayerRecordUw2.NewWithoutSave) - with the position, facing and level
	/// written in and the sound and music switches (as save_player_data writes them); SCD.ARK, the schedules in play or
	/// copied from where the world came from. BGLOBALS.DAT, DESC, the .bak copies (since C3, D97), adopting the slot and
	/// the combat log are the frame's (UWSaveCodec.Save).
	/// SINCE C2 a failure names its file ('LEV.ARK not written: ...', D99), until then the bare message.
	/// </summary>
	public sealed class UWSaveCodecUw2 : IUWSaveCodecVariant
	{
		private readonly int miLevelIndex;
		private readonly int miPositionX;
		private readonly int miPositionY;
		private readonly int miZPosition;
		private readonly int miHeading;
		private readonly bool mbSound;
		private readonly bool mbMusic;

		/// <summary>The place as the motion gives it (the record takes the words as they are, UWPlayerRecordUw2.WritePosition;
		/// piLevelIndex counted from 0) and the sound and music switches.</summary>
		public UWSaveCodecUw2(int piLevelIndex, int piPositionX, int piPositionY, int piZPosition, int piHeading, bool pbSound, bool pbMusic)
		{
			miLevelIndex = piLevelIndex;
			miPositionX = piPositionX;
			miPositionY = piPositionY;
			miZPosition = piZPosition;
			miHeading = piHeading;
			mbSound = pbSound;
			mbMusic = pbMusic;
		}

		public string Refusal(UWGameSession pOSession)
		{
			return pOSession.World.Ark == null || pOSession.World.Levels == null ? "No world to save." : null;
		}

		/// <summary>Nothing: every file of the slot is written whole.</summary>
		public void PrepareSlot(UWGameSession pOSession, string psSlotPath)
		{
		}

		public string WriteGameFiles(UWGameSession pOSession, string psSlotPath)
		{
			UWSessionWorld lOWorld = pOSession.World;
			string lsFrom = lOWorld.IsSavegame ? lOWorld.SavegamePath : pOSession.Data.DataPath;
			byte[] lyLevArk;

			try
			{
				lyLevArk = fBuildLevArk(lOWorld);
				File.WriteAllBytes(Path.Combine(psSlotPath, "LEV.ARK"), lyLevArk);
			}
			catch (System.Exception lOError)
			{
				return "LEV.ARK not written: " + lOError.Message;
			}

			try
			{
				UWPlayerFile lOPlayer = pOSession.PlayerState.Record.FileUw2 ?? UWPlayerRecordUw2.NewWithoutSave();

				UWPlayerRecordUw2.WritePosition(lOPlayer, miPositionX, miPositionY, miZPosition, miHeading, miLevelIndex + 1);
				UWPlayerRecordUw2.WriteSoundAndMusic(lOPlayer, mbSound, mbMusic);
				File.WriteAllBytes(Path.Combine(psSlotPath, UWSaveCodec.PlayerFileName), lOPlayer.ToBytes());
				pOSession.PlayerState.Record.Replace(lOPlayer);
			}
			catch (System.Exception lOError)
			{
				return "PLAYER.DAT not written: " + lOError.Message;
			}

			try
			{
				// The schedules in play (G6 part 1) as they stand; never touched, the file they came from.
				string lsSchedule = Path.Combine(lsFrom, UWSaveCodec.ScheduleFileName);

				if (lOWorld.Schedules != null)
					File.WriteAllBytes(Path.Combine(psSlotPath, UWSaveCodec.ScheduleFileName), lOWorld.Schedules.ToBytes());
				else if (File.Exists(lsSchedule) && !string.Equals(Path.GetFullPath(lsFrom), Path.GetFullPath(psSlotPath), System.StringComparison.OrdinalIgnoreCase))
					File.Copy(lsSchedule, Path.Combine(psSlotPath, UWSaveCodec.ScheduleFileName), true);
			}
			catch (System.Exception lOError)
			{
				return "SCD.ARK not written: " + lOError.Message;
			}

			lOWorld.RawLevelData = lyLevArk;

			return null;
		}

		/// <summary>The record's clock, as just written.</summary>
		public int GameClock(UWGameSession pOSession)
		{
			return UWPlayerRecordUw2.GameClock(pOSession.PlayerState.Record.FileUw2);
		}

		/// <summary>The session's levels, automaps and note pages into its archive; the archive's bytes.</summary>
		private static byte[] fBuildLevArk(UWSessionWorld pOWorld)
		{
			UWLevArkFile lOFile = UWLevArkFile.Uw2;

			int liAutomapFlags = fTemplateFlags(pOWorld.Ark, lOFile.AutomapBlock(0), lOFile.LevelCount);
			int liNoteFlags = fTemplateFlags(pOWorld.Ark, lOFile.MapNoteBlock(0), lOFile.MapNoteLevelCount);

			for (int liLevel = 0; liLevel < lOFile.LevelCount; liLevel++)
			{
				UWLevel lOLevel = pOWorld.Levels[liLevel];

				if (lOLevel == null)
					continue;

				byte[] lyBlock = UWLevelWriter.BuildBlock(lOLevel, pOWorld.Ark.ReadBlock(lOFile.MapBlock(liLevel)));
				Dictionary<UWObject, int> lOIndices = UWLevelWriter.LastIndices;

				fWriteOverlaysAndTimers(lyBlock, lOLevel, lOIndices, lOFile);
				pOWorld.Ark.WriteBlock(lOFile.MapBlock(liLevel), lyBlock);

				if (lOLevel.AutomapTiles != null)
					pOWorld.Ark.WriteBlock(lOFile.AutomapBlock(liLevel), (byte[])lOLevel.AutomapTiles.Clone(), liAutomapFlags);
			}

			for (int liPage = 0; liPage < lOFile.MapNoteLevelCount; liPage++)
			{
				List<UWLevel.MapNote> lONotes = pOWorld.GetMapNotes(liPage);
				int liBlock = lOFile.MapNoteBlock(liPage);

				if ((lONotes != null && lONotes.Count > 0) || pOWorld.Ark.StoredLength(liBlock) > 0)
					pOWorld.Ark.WriteBlock(liBlock, UWSaveCodec.BuildMapNoteBlock(lONotes ?? new List<UWLevel.MapNote>()), liNoteFlags);
			}

			return pOWorld.Ark.ToBytes();
		}

		/// <summary>The flags a block of a kind is written with when it is new: those of the first present
		/// block of the kind (the shipped file has automaps and notes of three levels), else compressed with
		/// room (UWArk's flags 1 and 4).</summary>
		private static int fTemplateFlags(UWArk pOArk, int piFirstBlock, int piCount)
		{
			for (int liBlock = piFirstBlock; liBlock < piFirstBlock + piCount && liBlock < pOArk.BlockCount; liBlock++)
			{
				if (pOArk.IsPresent(liBlock))
					return pOArk.FlagsOf(liBlock) & (UWArk.CompressFlag | UWArk.RoomFlag);
			}

			return UWArk.CompressFlag | UWArk.RoomFlag;
		}

		/// <summary>The overlays and the timers into the second game's level block (after the shared part):
		/// the overlays as UWAnimationOverlay serialises them with the writer's object numbers, the timers
		/// up to the count and zero after it (Anim_Save, Underworld Exhumed uw2 map/MAP.C:169).</summary>
		private static void fWriteOverlaysAndTimers(byte[] pyBlock, UWLevel pOLevel, Dictionary<UWObject, int> pOIndices, UWLevArkFile pOFile)
		{
			if (pOLevel.Animations != null && pOLevel.Animations.IsLoaded)
			{
				byte[] lyOverlays = pOLevel.Animations.Serialize(pOObject => pOIndices != null && pOIndices.TryGetValue(pOObject, out int liIndex) ? liIndex : -1);

				System.Array.Copy(lyOverlays, 0, pyBlock, pOFile.OverlayOffset, System.Math.Min(lyOverlays.Length, UWAnimationOverlay.BlockLength));
			}

			for (int liAt = 0; liAt < pOFile.TimerCount; liAt++)
				UWBinary.Write16(pyBlock, pOFile.TimerOffset + (2 * liAt), liAt < pOLevel.Timers.Count ? pOLevel.Timers[liAt] : 0);
		}
	}
}
