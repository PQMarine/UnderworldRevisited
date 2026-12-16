using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S LEVEL HACKS (UW2 plan G6 part 5, 2026-11-17), do_level_hacks (Underworld Exhumed uw2
	/// game/GAMEWRAP.C:443) with its helpers from event/WORLDEV.C (prison_alarm_check, Killorn_just_crashed,
	/// remove_TK_wand, find_TK_wand_check, genocide(0xFF), destroy_floatskull) and gruesome_door_hack (GAMEWRAP.C:412).
	/// Mode 1 is leaving a level (with that level still in hand), mode 0 arriving.
	///
	/// ALREADY ELSEWHERE: the time passing on leaving (UWLevelExit.LeaveLevel), last_hit cleared on arriving at level 1
	/// (UWDeathRulesUw2.SetPlayerLastHit), the Void's automap (UWAutomapStateUw2.ChangeLevel). Arriving with player->b60_11
	/// set only runs clearobj in the original - a flag ours never sets. The walking music is the travel's (UWTravelVariantUw2.Arrived, phase 5 part A); the effects need no reload in ours; Killorn's crash's screen effect (do_sfx(4, 0), a shake of 0,
	/// and fadeout3d) falls into the level change's own fade.
	/// </summary>
	public static class UWLevelHacksUw2
	{
		public const int LevelsPerWorld = 8;

		public const int PrisonWorld = 1;

		public const int KillornWorld = 2;

		public const int AcademyWorld = 5;

		public const int TombsWorld = 6;

		/// <summary>quests[12] bit 2: the keep is about to crash; 54: it has.</summary>
		public const int KeepFallsQuest = 50;

		public const int KeepCrashedQuest = 54;

		/// <summary>quests[1] bit 3: Praecor Loth is dead.</summary>
		public const int LothDeadQuest = 7;

		/// <summary>prison_alarm_check: race 6 hostile sets quest 60.</summary>
		public const int GoblinRace = 6;

		public const int GoblinAlarmQuest = 60;

		/// <summary>Leaving the Prison Tower's second level fires these two squares' triggers.</summary>
		public static readonly int[][] PrisonLevel2Triggers = { new[] { 0x1F, 0x24 }, new[] { 0x23, 0x22 } };

		/// <summary>The telekinesis wand: ITEM_WAND_9B with the door-direction bit, spell major -1 effect 0x27; put back at
		/// fine 0xFB/0xEB (tile 31/29, 3/3), height 0x50, on the level left.</summary>
		public const int TelekinesisWandId = 0x9B;

		public const int TelekinesisEffect = 0x27;

		public const int WandHomeX8 = 0xFB;

		public const int WandHomeY8 = 0xEB;

		public const int WandHomeZ = 0x50;

		/// <summary>The castle door hack's lock pick (checkLock(0, door, -0x2D)).</summary>
		public const int DoorHackPickSkill = 0x2D;

		public const int FloatingSkullId = 0x13;

		public const int FallenSkullId = 0xC3;

		/// <summary>is_my_race's 0xFF: every undead.</summary>
		public const int UndeadRace = 0xFF;

		public static int WorldOf(int piLevel) => (piLevel - 1) / LevelsPerWorld;

		public static int LevelInWorld(int piLevel) => ((piLevel - 1) % LevelsPerWorld) + 1;

		// ------------------------------------------------- The two passes (in the level loader until E8b)

		/// <summary>
		/// do_level_hacks(level, 1), the level still in hand: the Prison Tower's alarm and its level 2's two triggers,
		/// Killorn's crash, the telekinesis wand put back on level 3 of Killorn or the Academy.
		/// </summary>
		public static void Leaving(UWGameSession pOSession, int piLevel, UWPlayerFile pOFile, IUWWorld pIWorld, IUWTrapHost pITraps)
		{
			UWLevel lOLevel = pOSession != null ? pOSession.World.CurrentLevel : null;

			if (pOFile == null || lOLevel == null)
				return;

			if (ChecksPrisonAlarm(piLevel) && PrisonAlarmCheck(lOLevel, pOSession.Data.ObjectClassProperties, pOFile) > 0)
				UWLog.Info("[Session] Leaving the Prison Tower with hostile goblins: the alarm (quest 60).");

			if (FiresPrisonTriggers(piLevel) && pITraps != null)
				foreach (int[] liAt in PrisonLevel2Triggers)
					UWTrapRulesUw2.FireTriggerAt(liAt[0], liAt[1], pITraps);

			if (KeepCrashes(piLevel, pOFile))
			{
				KeepCrashed(pOFile);
				UWLog.Info("[Session] Killorn Keep crashes (quest 54).");
			}

			if (TakesTelekinesisWand(piLevel))
				TakeTelekinesisWand(lOLevel, pOSession.PlayerState.Inventory, pIWorld);
		}

		/// <summary>
		/// remove_TK_wand: the telekinesis wand back to tile 31/29 (fine 3/3, height 0x50) of the level left - from the
		/// pointer, else from the inventory, else from wherever it lies on the level. A wand inside a container on the
		/// pointer is not looked for (the original's Obj_Check walks the pointer's contents too).
		/// </summary>
		public static bool TakeTelekinesisWand(UWLevel pOLevel, UWInventoryModel pOInventory, IUWWorld pIWorld)
		{
			UWObject lOWand = null;

			if (pOInventory != null && IsTelekinesisWand(pOInventory.CursorItem, null))
				lOWand = pOInventory.TakeCursorItem();
			else if (pOInventory != null)
			{
				lOWand = pOInventory.FindCarried(pOItem => IsTelekinesisWand(pOItem, null));

				if (lOWand != null && !pOInventory.RemoveItem(lOWand))
					lOWand = null;
			}

			if (pOInventory != null && lOWand != null)
				pOInventory.NotifyChanged();

			if (lOWand == null && pIWorld != null && pOLevel != null)
			{
				lOWand = pOLevel.Masterlist.Find(pOThing => pOThing != null && pOThing.TileX >= 0 && IsTelekinesisWand(pOThing, pOLevel.Masterlist));

				if (lOWand != null && !pIWorld.Remove(lOWand))
					lOWand = null;
			}

			if (lOWand == null || pIWorld == null)
				return false;

			lOWand.XPos = WandHomeX8 & 7;
			lOWand.YPos = WandHomeY8 & 7;
			lOWand.ZPos = WandHomeZ;
			pIWorld.PutAt(lOWand, new UWTilePos(WandHomeX8 >> 3, WandHomeY8 >> 3), 3);
			UWLog.Info("[Session] The telekinesis wand goes back to 31/29.");

			return true;
		}

		/// <summary>
		/// gruesome_door_hack (GAMEWRAP.C:412): the door on the square, if there is one, picked with 0x2D and opened. The
		/// arrival on level 1 (do_level_hacks) and the jail (put_player_in_jail, at the cell 0x2A/0x26; E10f D61) call it.
		/// Whether a door was there.
		/// </summary>
		public static bool GruesomeDoorHack(IUWWorld pIWorld, int piX, int piY)
		{
			if (pIWorld == null)
				return false;

			foreach (IUWDoor lODoor in pIWorld.Doors.All)
			{
				if (lODoor == null || lODoor.Data == null || lODoor.Data.TileX != piX || lODoor.Data.TileY != piY)
					continue;

				UWLockRules.Unlock(lODoor.LockState, null, null, !lODoor.IsClosed, -DoorHackPickSkill, UWGameProfiles.Uw2.Objects);
				lODoor.Open(UWTrapRules.Setter.Thing);

				return true;
			}

			return false;
		}

		/// <summary>
		/// do_level_hacks(level, 0), from ChangeLevel before the arrival's search: on level 1 the door on the asked square
		/// (NewPlayerX/Y) picked with 0x2D and opened
		/// (gruesome_door_hack; the original finishes its swing at once, ours lets it swing), in the Tombs after Loth's
		/// death every undead dies and the floating skulls fall (genocide(0xFF)).
		/// </summary>
		public static void Arriving(UWGameSession pOSession, int piLevel, int piX, int piY, UWPlayerFile pOFile, IUWWorld pIWorld)
		{
			if (pOFile == null || pIWorld == null)
				return;

			if (piLevel == 1 && GruesomeDoorHack(pIWorld, piX, piY))
				UWLog.Info("[Session] Arriving on level 1 at a door: it opens.");

			if (TombsCleansed(piLevel, pOFile))
			{
				int liKilled = Genocide(pIWorld, pOSession.Data.ObjectClassProperties, pOSession.Data.CommonObjectProperties, out int liSkulls);

				UWLog.Info("[Session] The Tombs after Loth's death: " + liKilled + " undead die, " + liSkulls + " skulls fall.");
			}
		}

		/// <summary>Leaving: the prison alarm in the Prison Tower.</summary>
		public static bool ChecksPrisonAlarm(int piLevel) => WorldOf(piLevel) == PrisonWorld;

		/// <summary>Leaving: the Prison Tower's level 2 fires two triggers.</summary>
		public static bool FiresPrisonTriggers(int piLevel) => WorldOf(piLevel) == PrisonWorld && LevelInWorld(piLevel) == 2;

		/// <summary>Leaving Killorn's level 1 with quest 50 set: the keep crashes (Killorn_just_crashed(1)).</summary>
		public static bool KeepCrashes(int piLevel, UWPlayerFile pOFile)
		{
			return WorldOf(piLevel) == KillornWorld && LevelInWorld(piLevel) == 1 && UWPlayerRecordUw2.GetQuest(pOFile, KeepFallsQuest) != 0;
		}

		/// <summary>Leaving level 3 of Killorn (the case falls through) or of the Academy: the telekinesis wand goes back.</summary>
		public static bool TakesTelekinesisWand(int piLevel)
		{
			return (WorldOf(piLevel) == KillornWorld || WorldOf(piLevel) == AcademyWorld) && LevelInWorld(piLevel) == 3;
		}

		/// <summary>Arriving in the Tombs with Loth dead: genocide(0xFF).</summary>
		public static bool TombsCleansed(int piLevel, UWPlayerFile pOFile)
		{
			return WorldOf(piLevel) == TombsWorld && UWPlayerRecordUw2.GetQuest(pOFile, LothDeadQuest) != 0;
		}

		/// <summary>
		/// prison_alarm_check: unless quest 60 is set already, every hostile non-loner of race 6 among the active creatures
		/// sets it and moves XC_CHANGED on - once for each, as the original's loop does. Returns how many.
		/// </summary>
		public static int PrisonAlarmCheck(UWLevel pOLevel, UWObjectClassProperties pOProperties, UWPlayerFile pOFile)
		{
			if (pOFile == null || UWPlayerRecordUw2.GetQuest(pOFile, GoblinAlarmQuest) == 1)
				return 0;

			int liFound = 0;

			foreach (UWNpc lONpc in UWScheduleRulesUw2.Select(pOLevel, UWScheduleRulesUw2.AllCritters, pOProperties))
			{
				UWCritterRecord lORecord = new UWCritterRecord(lONpc);

				if (lORecord.Attitude != 0 || UWScheduleRulesUw2.RaceOf(lONpc, pOProperties) != GoblinRace || lORecord.AttitudeLocked)
					continue;

				UWPlayerRecordUw2.SetQuest(pOFile, GoblinAlarmQuest, 1);
				UWPlayerRecordUw2.SetXClock(pOFile, UWScheduleRulesUw2.ChangedClock, UWPlayerRecordUw2.XClock(pOFile, UWScheduleRulesUw2.ChangedClock) + 1);
				liFound++;
			}

			return liFound;
		}

		/// <summary>Killorn_just_crashed(1): quest 54 and XC_CHANGED on (no Sched_SetAllClocks while entering).</summary>
		public static void KeepCrashed(UWPlayerFile pOFile)
		{
			UWPlayerRecordUw2.SetQuest(pOFile, KeepCrashedQuest, 1);
			UWPlayerRecordUw2.SetXClock(pOFile, UWScheduleRulesUw2.ChangedClock, UWPlayerRecordUw2.XClock(pOFile, UWScheduleRulesUw2.ChangedClock) + 1);
		}

		/// <summary>find_TK_wand_check: a wand 0x9B with the door-direction bit whose spell decodes to major -1, effect 0x27.</summary>
		public static bool IsTelekinesisWand(UWObject pOThing, IList<UWObject> pORecords)
		{
			if (pOThing == null || pOThing.ID != TelekinesisWandId || !pOThing.DoorDirection)
				return false;

			return UWObjectMechanics.TryDecodeSpell(pOThing, pORecords, false, out UWObject lOSpell, out int liMajor, out int liEffect, out bool lbCastOnUse)
				&& liMajor == -1 && liEffect == TelekinesisEffect;
		}

		/// <summary>Obj_Check over a chain and the contents below it: the first thing pfMatch takes, null without one.</summary>
		public static UWObject FindIn(IEnumerable<UWObject> pOThings, System.Func<UWObject, bool> pfMatch, System.Func<UWObject, IEnumerable<UWObject>> pfContents)
		{
			if (pOThings == null)
				return null;

			foreach (UWObject lOThing in pOThings)
			{
				if (lOThing == null)
					continue;

				if (pfMatch(lOThing))
					return lOThing;

				UWObject lOInside = FindIn(pfContents(lOThing), pfMatch, pfContents);

				if (lOInside != null)
					return lOInside;
			}

			return null;
		}

		/// <summary>
		/// genocide(0xFF) on the level: every active undead creature dies at once (IUWWorld.KillCreature, instant_kill) and
		/// every floating skull falls (destroy_floatskull: it becomes the plain skull 0xC3, quality 0 where can_place does not
		/// take it). The contents the original frees with the skull stay. Returns the creatures killed and the skulls.
		/// </summary>
		public static int Genocide(IUWWorld pIWorld, UWObjectClassProperties pOProperties, UWCommonObjectProperties pOCommon, out int piSkulls)
		{
			piSkulls = 0;

			UWLevel lOLevel = pIWorld != null ? pIWorld.Level : null;

			if (lOLevel == null || lOLevel.ActiveMobiles == null)
				return 0;

			int liKilled = 0;

			foreach (int liIndex in new List<int>(lOLevel.ActiveMobiles))
			{
				UWObject lOObject = liIndex > 0 && liIndex < lOLevel.Masterlist.Count ? lOLevel.Masterlist[liIndex] : null;

				if (lOObject == null)
					continue;

				if (!UWObjectIds.IsCreature(lOObject.ID))
				{
					if (lOObject.ID == FloatingSkullId && fDestroyFloatSkull(lOObject, pIWorld))
						piSkulls++;

					continue;
				}

				if (fIsUndead(lOObject, pOCommon) && pIWorld.KillCreature(liIndex))
					liKilled++;
			}

			return liKilled;
		}

		private static bool fIsUndead(UWObject pOObject, UWCommonObjectProperties pOCommon)
		{
			return pOCommon != null && pOCommon.TryGet(pOObject.ID, out UWCommonObjectProperties.Entry lOEntry) && UWDamageTypes.IsUndead(lOEntry.Resistances);
		}

		private static bool fDestroyFloatSkull(UWObject pOSkull, IUWWorld pIWorld)
		{
			pOSkull.ID = FallenSkullId;

			if (!pIWorld.CanPlace(FallenSkullId, (pOSkull.TileX << 3) + pOSkull.XPos, (pOSkull.TileY << 3) + pOSkull.YPos, pOSkull.ZPos, true, 0))
				pOSkull.Quality = 0;

			UWWorldObjects.Redraw(pIWorld, pOSkull);

			return true;
		}
	}
}
