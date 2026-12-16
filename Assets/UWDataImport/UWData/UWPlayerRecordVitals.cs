namespace UWDataImport.UWData
{
	/// <summary>
	/// ONE VITALS WRITER, ONE TAKE (cleanup plan 2 phase E step E11a-4, 2026-12-05, decision D25): the vitals' running
	/// numbers into the session's PLAYER.DAT record over the game's layout, and what a rule wrote into the record back into
	/// the vitals. Until this step the second game's UWVitalsUw2 wrote and took its record itself and the first game's
	/// numbers reached its file only through the save's gather; now both go through here, the first game's at the second
	/// game's named moments (every VitalsChanged, the experience, after the ticks - UWSessionPlayer), so its record holds
	/// what the save will write.
	///
	/// What is written: hunger, hit points (the record's and the workspace's player object's), mana, poison, fatigue, the
	/// meal's heal counter, the counter of 0x3C, the game clock, the drink and the mushrooms, the active spells, the
	/// experience, the level and the skill points. The maxima only where a level gives them (WriteMaxima).
	/// </summary>
	public static class UWPlayerRecordVitals
	{
		/// <summary>The numbers as they stand into the record. Nothing without both.</summary>
		public static void Write(UWPlayerFile pOFile, UWPlayerVitals pOVitals)
		{
			if (pOFile == null || pOVitals == null)
				return;

			if (pOFile.Game == UWGame.Uw2)
			{
				UWPlayerRecordUw2.WriteVitals(pOFile, pOVitals.Hunger, pOVitals.CurrentHP, pOVitals.CurrentMana, pOVitals.Poison, pOVitals.Fatigue,
					pOVitals.MealHealCounter, pOVitals.Counter3C, pOVitals.ClockValue);
				UWPlayerRecordUw2.WriteDrink(pOFile, pOVitals.Intoxication, pOVitals.Hallucination);
				UWPlayerRecordUw2.WriteActiveSpells(pOFile, pOVitals.ActiveSpells);
				UWPlayerRecordUw2.WriteExperience(pOFile, pOVitals.Experience, pOVitals.Level, pOVitals.SkillPoints, pOVitals.SkillPointsTotal);

				return;
			}

			fWriteFirstGame(pOFile, pOVitals);
		}

		/// <summary>The first game's places, as its save writer writes them (UWPlayerData.fWriteState and the character's
		/// part of WritePosition).</summary>
		private static void fWriteFirstGame(UWPlayerFile pOFile, UWPlayerVitals pOVitals)
		{
			byte[] lyRecord = pOFile.Record;

			lyRecord[UWPlayerRecordUw1.HungerOffset] = (byte)(pOVitals.Hunger & 0xFF);
			lyRecord[UWPlayerRecordUw1.FatigueOffset] = (byte)(pOVitals.Fatigue & 0xFF);

			if (pOVitals.MealHealCounter >= 0)
				lyRecord[UWPlayerRecordUw1.MealHealOffset] = (byte)(pOVitals.MealHealCounter & 0xFF);

			if (pOVitals.Counter3C >= 0)
				lyRecord[UWPlayerRecordUw1.Counter3COffset] = (byte)(pOVitals.Counter3C & 0xFF);

			lyRecord[UWPlayerRecordLayout.Vitality] = (byte)(pOVitals.CurrentHP & 0xFF);

			if (pOFile.Workspace != null && pOFile.Workspace.Length > UWPlayerRecordUw1.WorkspaceHitPointsOffset)
				pOFile.Workspace[UWPlayerRecordUw1.WorkspaceHitPointsOffset] = (byte)(pOVitals.CurrentHP & 0xFF);

			lyRecord[UWPlayerRecordLayout.Mana] = (byte)(pOVitals.CurrentMana & 0xFF);
			UWBinary.Write32(lyRecord, UWPlayerRecordUw1.ClockOffset, pOVitals.ClockValue);
			UWPlayerRecordUw1.WritePoison(lyRecord, pOVitals.Poison);
			UWPlayerRecordUw1.WriteDrink(lyRecord, pOVitals.Intoxication, pOVitals.Hallucination);

			int liCount = 0;

			for (int liAt = 0; liAt < UWPlayerRecordUw1.ActiveSpellSlots; liAt++)
			{
				if (liAt >= pOVitals.ActiveSpells.Count)
				{
					UWPlayerRecordUw1.ClearActiveSpell(lyRecord, liAt);

					continue;
				}

				UWActiveSpellEffect lOSpell = pOVitals.ActiveSpells[liAt];

				UWPlayerRecordUw1.WriteActiveSpell(lyRecord, liAt, lOSpell.MajorClass, lOSpell.MinorClass, lOSpell.Stability);
				liCount++;
			}

			UWPlayerRecordUw1.WriteActiveSpellCount(lyRecord, liCount);

			lyRecord[UWPlayerRecordLayout.CharacterLevel] = (byte)(pOVitals.Level & 0xFF);
			UWBinary.Write32(lyRecord, UWPlayerRecordLayout.Experience, pOVitals.Experience);
			lyRecord[UWPlayerRecordLayout.SkillPoints] = (byte)(pOVitals.SkillPoints & 0xFF);
			lyRecord[UWPlayerRecordLayout.SkillPoints + 1] = (byte)(pOVitals.SkillPointsTotal & 0xFF);
		}

		/// <summary>The maxima a new level gives (player_compute) - the same places in both games.</summary>
		public static void WriteMaxima(UWPlayerFile pOFile, int piVitality, int piMana)
		{
			if (pOFile == null)
				return;

			pOFile.Record[UWPlayerRecordLayout.MaxVitality] = (byte)piVitality;
			pOFile.Record[UWPlayerRecordLayout.MaxMana] = (byte)piMana;
		}

		/// <summary>
		/// THE RECORD'S VITALS AND CLOCK INTO THE VITALS (the second game's TakeFromRecord, step E3d): hunger, hit points,
		/// mana and poison as a conversation hands them back, and the clock. Returns whether the record held anything the
		/// vitals did not have, and what (psTaken, null for nothing).
		/// </summary>
		public static bool Take(UWPlayerFile pOFile, UWPlayerVitals pOVitals, out string psTaken)
		{
			psTaken = null;

			if (pOFile == null || pOVitals == null)
				return false;

			fRead(pOFile, out int liHunger, out int liHp, out int liMana, out int liPoison, out int liClock);

			psTaken = fDifference(pOVitals, liHunger, liHp, liMana, liPoison, liClock);

			if (liHunger != pOVitals.Hunger || liHp != pOVitals.CurrentHP || liMana != pOVitals.CurrentMana || liPoison != pOVitals.Poison)
				pOVitals.ApplyConversationValues(liHunger, liHp, liMana, liPoison);

			if (liClock != pOVitals.ClockValue)
				pOVitals.TakeClock(liClock);

			return psTaken != null;
		}

		/// <summary>What the record holds that the vitals do not, READ ONLY (cleanup plan 2 E12a, D65: the smoke's 'record at
		/// named moments' asks it every frame where the second game's guard took it until then); null when they agree.</summary>
		public static string Difference(UWPlayerFile pOFile, UWPlayerVitals pOVitals)
		{
			if (pOFile == null || pOVitals == null)
				return null;

			fRead(pOFile, out int liHunger, out int liHp, out int liMana, out int liPoison, out int liClock);

			return fDifference(pOVitals, liHunger, liHp, liMana, liPoison, liClock);
		}

		private static void fRead(UWPlayerFile pOFile, out int piHunger, out int piHp, out int piMana, out int piPoison, out int piClock)
		{
			bool lbSecond = pOFile.Game == UWGame.Uw2;
			byte[] lyRecord = pOFile.Record;

			piHunger = lyRecord[lbSecond ? UWPlayerRecordUw2.HungerOffset : UWPlayerRecordUw1.HungerOffset];
			piHp = lbSecond ? UWPlayerRecordUw2.Vitality(pOFile) : fFirstGameVitality(pOFile);
			piMana = lyRecord[UWPlayerRecordLayout.Mana];
			piPoison = lbSecond ? UWPlayerRecordUw2.Poison(pOFile) : UWPlayerRecordUw1.Poison(lyRecord);
			piClock = lbSecond ? UWPlayerRecordUw2.GameClock(pOFile) : UWPlayerRecordUw1.Clock(lyRecord);
		}

		private static string fDifference(UWPlayerVitals pOVitals, int piHunger, int piHp, int piMana, int piPoison, int piClock)
		{
			string lsDifference = null;

			if (piHunger != pOVitals.Hunger || piHp != pOVitals.CurrentHP || piMana != pOVitals.CurrentMana || piPoison != pOVitals.Poison)
				lsDifference = "hunger " + pOVitals.Hunger + " to " + piHunger + ", hit points " + pOVitals.CurrentHP + " to " + piHp + ", mana "
					+ pOVitals.CurrentMana + " to " + piMana + ", poison " + pOVitals.Poison + " to " + piPoison;

			if (piClock != pOVitals.ClockValue)
				lsDifference = (lsDifference != null ? lsDifference + ", " : "") + "the clock " + pOVitals.ClockValue + " to " + piClock;

			return lsDifference;
		}

		/// <summary>The first game's hit points: the workspace's player object's, else the record's (as the second game's).</summary>
		private static int fFirstGameVitality(UWPlayerFile pOFile) => pOFile.Workspace != null && pOFile.Workspace.Length > UWPlayerRecordUw1.WorkspaceHitPointsOffset
			? pOFile.Workspace[UWPlayerRecordUw1.WorkspaceHitPointsOffset] : pOFile.Record[UWPlayerRecordLayout.Vitality];
	}
}
