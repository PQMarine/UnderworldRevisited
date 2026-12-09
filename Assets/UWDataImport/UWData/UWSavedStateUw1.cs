using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT THE FIRST GAME'S SAVE HANDS ITS RECORD (cleanup plan 2 phase E, 2026-12-05): the save's moment - the session's
	/// vitals and inventory and what the scene's components hold (the shelf, the swim counter, the sound options, the
	/// critter clock) - written into the session's PLAYER.DAT record (WriteMoment), which the save then writes
	/// (UWPlayerData.BuildSavedFile over the record). What lives in the record already - quests, variables, story flags,
	/// runes, incense - is not handed in.
	///
	/// HISTORY: E11a-0 moved the gathered save's state (a SavedState from the same objects, UWPlayerData.WritePosition over
	/// the loaded file's bytes) here word for word to pin it; E11a-5a wrote the record beside it and compared the two in
	/// every save; E11a-5b took the gather out.
	/// </summary>
	public static class UWSavedStateUw1
	{
		/// <summary>What the scene's components hold for the save; the session's objects come with the session.</summary>
		public sealed class SceneParts
		{
			/// <summary>The runes on the shelf (the HUD's shelf model); null leaves the file's.</summary>
			public IReadOnlyList<int> Shelf;

			/// <summary>The swim counter (UWPlayerTerrain.SwimCounter); below zero leaves the file's.</summary>
			public int SwimCounter = -1;

			public bool SoundEnabled;

			public bool MusicEnabled;

			/// <summary>The critter clock the kin alarm's age is counted on.</summary>
			public long CritterClock;
		}

		/// <summary>What the first game's save hands the record (phase E step E11a-5): the session's objects and the scene's
		/// parts at the save's moment.</summary>
		public sealed class Moment
		{
			public UWPlayerVitals Vitals;

			/// <summary>Null leaves the record's inventory and load.</summary>
			public UWInventoryModel Inventory;

			public UWCommonObjectProperties Properties;

			public SceneParts Scene;
		}

		/// <summary>
		/// THE SAVE'S MOMENT INTO THE RECORD (phase E step E11a-5, 2026-12-05): what lives in the record already - the quests,
		/// variables and story flags (E11a-3), the runes, incense and limit (E11a-2), the swim counter - stays; the vitals
		/// with their maxima, the attributes and skills, the lore per level, the carried load, the sound switches, the shelf,
		/// the swim counter the scene holds and the kin alarm go in now, as Gather took them for the gathered save. Returns
		/// false without the first game's record.
		/// </summary>
		public static bool WriteMoment(UWGameSession pOSession, Moment pOMoment)
		{
			UWPlayerFile lOFile = pOSession != null ? pOSession.PlayerState.Record.FileUw1 : null;

			if (lOFile == null || pOMoment == null || pOMoment.Vitals == null || pOMoment.Scene == null)
				return false;

			UWPlayerVitals lOVitals = pOMoment.Vitals;
			byte[] lyRecord = lOFile.Record;
			int[] liSkills = new int[UWPlayerData.SkillCount];

			for (int liAt = 0; liAt < liSkills.Length; liAt++)
				liSkills[liAt] = lOVitals.GetSkillByNumber(UWPlayerVitals.FirstNamedSkillNumber + liAt);

			UWPlayerRecordVitals.Write(lOFile, lOVitals);
			UWPlayerRecordVitals.WriteMaxima(lOFile, lOVitals.MaxHP, lOVitals.MaxMana);
			UWPlayerData.WriteAttributesAndSkills(lyRecord, lOVitals.Strength, lOVitals.Dexterity, lOVitals.Intelligence, lOVitals.Attack,
				lOVitals.Defence, liSkills);
			UWPlayerData.WriteLore(lyRecord, lOVitals.LoreByLevel);
			UWPlayerData.WriteCarriedWeight(lyRecord, pOMoment.Inventory != null && pOMoment.Properties != null
				? Math.Max(0, pOMoment.Inventory.GetCarriedTenthStones(pOMoment.Properties)) : -1);
			UWPlayerData.WriteSoundSettings(lyRecord, pOMoment.Scene.SoundEnabled ? 1 : 0, pOMoment.Scene.MusicEnabled ? 1 : 0);
			UWPlayerData.WriteShelf(lyRecord, pOMoment.Scene.Shelf);

			if (pOMoment.Scene.SwimCounter >= 0)
				UWPlayerRecord.SetSwimCount(lOFile, pOMoment.Scene.SwimCounter);

			pOSession.CritterAlarm.WriteInto(lyRecord, pOMoment.Scene.CritterClock, lOVitals.ClockValue);

			return true;
		}
	}
}
