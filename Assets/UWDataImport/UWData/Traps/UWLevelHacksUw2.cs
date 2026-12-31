#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S LEVEL HACKS, do_level_hacks (Underworld Exhumed uw2
    /// game/GAMEWRAP.C:443) with its helpers from event/WORLDEV.C (prison_alarm_check, Killorn_just_crashed,
    /// remove_TK_wand, find_TK_wand_check, genocide(0xFF), destroy_floatskull) and gruesome_door_hack (GAMEWRAP.C:412).
    /// Mode 1 is leaving a level (with that level still in hand), mode 0 arriving.
    ///
    /// ALREADY ELSEWHERE: the time passing on leaving (UWLevelExit.LeaveLevel), last_hit cleared on arriving at level 1
    /// (UWPlayerRecordUw2.SetPlayerLastHit), the Void's automap (UWAutomapStateUw2.ChangeLevel). Arriving with player->b60_11
    /// set only runs clearobj in the original - a flag ours never sets. The walking music is the travel's (UWTravelVariantUw2.Arrived); the effects need no reload in ours; Killorn's crash's screen effect (do_sfx(4, 0), a shake of 0,
    /// and fadeout3d) falls into the level change's own fade.
    /// </summary>
    public sealed class UWLevelHacksUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.LevelHacksUw2).</summary>
        public UWLevelHacksUw2(UWGameSession session)
        {
            _session = session;
        }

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

        public static int WorldOf(int level) => (level - 1) / LevelsPerWorld;

        public static int LevelInWorld(int level) => ((level - 1) % LevelsPerWorld) + 1;

        // ------------------------------------------------- The two passes

        /// <summary>
        /// do_level_hacks(level, 1), the level still in hand: the Prison Tower's alarm and its level 2's two triggers,
        /// Killorn's crash, the telekinesis wand put back on level 3 of Killorn or the Academy.
        /// </summary>
        public void Leaving(int level, UWPlayerRecordUw2? file, IUWWorldObjects? objects, IUWTrapHost? traps)
        {
            UWLevel? currentLevel = _session.World.CurrentLevel;

            if (file == null || currentLevel == null)
                return;

            if (ChecksPrisonAlarm(level) && PrisonAlarmCheck(currentLevel, _session.Data?.ObjectClassProperties, file) > 0)
                UWLog.Info("[Session] Leaving the Prison Tower with hostile goblins: the alarm (quest 60).");

            if (FiresPrisonTriggers(level) && traps != null)
                foreach (int[] at in PrisonLevel2Triggers)
                    _session.TrapRulesUw2.FireTriggerAt(at[0], at[1], traps);

            if (KeepCrashes(level, file))
            {
                file.MarkKeepCrashed();
                UWLog.Info("[Session] Killorn Keep crashes (quest 54).");
            }

            if (TakesTelekinesisWand(level))
                TakeTelekinesisWand(currentLevel, _session.PlayerState.Inventory, objects);
        }

        /// <summary>
        /// remove_TK_wand: the telekinesis wand back to tile 31/29 (fine 3/3, height 0x50) of the level left - from the
        /// pointer, else from the inventory, else from wherever it lies on the level. A wand inside a container on the
        /// pointer is not looked for (the original's Obj_Check walks the pointer's contents too).
        /// </summary>
        public bool TakeTelekinesisWand(UWLevel level, UWInventoryModel? inventory, IUWWorldObjects? objects)
        {
            UWObject? wand = null;

            if (inventory != null && IsTelekinesisWand(inventory.CursorItem))
                wand = inventory.TakeCursorItem();
            else if (inventory != null)
            {
                wand = inventory.FindCarried(item => IsTelekinesisWand(item));

                if (wand != null && !inventory.RemoveItem(wand))
                    wand = null;
            }

            if (inventory != null && wand != null)
                inventory.NotifyChanged();

            if (wand == null && objects != null)
            {
                wand = level.Masterlist.Find(obj => obj != null && obj.TileX >= 0 && IsTelekinesisWand(obj));

                if (wand != null && !objects.Remove(wand))
                    wand = null;
            }

            if (wand == null || objects == null)
                return false;

            wand.XPos = WandHomeX8 & 7;
            wand.YPos = WandHomeY8 & 7;
            wand.ZPos = WandHomeZ;
            objects.PutAt(wand, new UWTilePos(WandHomeX8 >> 3, WandHomeY8 >> 3), 3);
            UWLog.Info("[Session] The telekinesis wand goes back to 31/29.");

            return true;
        }

        /// <summary>
        /// gruesome_door_hack (GAMEWRAP.C:412): the door on the square, if there is one, picked with 0x2D and opened. The
        /// arrival on level 1 (do_level_hacks) and the jail (put_player_in_jail, at the cell 0x2A/0x26) call it.
        /// Whether a door was there.
        /// </summary>
        public bool GruesomeDoorHack(IUWDoors? doors, int x, int y)
        {
            if (doors == null)
                return false;

            foreach (UWLevelDoor door in doors.All)
            {
                if (door == null || door.Data == null || door.Data.TileX != x || door.Data.TileY != y)
                    continue;

                _session.LockRules.Unlock(door.LockState, null, null, !door.IsClosed, -DoorHackPickSkill, UWGameProfiles.Uw2.Objects);
                door.Open(UWTrapRules.Setter.Thing);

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
        public void Arriving(int level, int x, int y, UWPlayerRecordUw2 file, IUWWorld? world)
        {
            if (world == null)
                return;

            if (level == 1 && GruesomeDoorHack(world.Doors, x, y))
                UWLog.Info("[Session] Arriving on level 1 at a door: it opens.");

            if (TombsCleansed(level, file))
            {
                int killed = Genocide(world, _session.Data?.ObjectClassProperties, _session.Data?.CommonObjectProperties, out int skulls);

                UWLog.Info("[Session] The Tombs after Loth's death: " + killed + " undead die, " + skulls + " skulls fall.");
            }
        }

        /// <summary>Leaving: the prison alarm in the Prison Tower.</summary>
        public static bool ChecksPrisonAlarm(int level) => WorldOf(level) == PrisonWorld;

        /// <summary>Leaving: the Prison Tower's level 2 fires two triggers.</summary>
        public static bool FiresPrisonTriggers(int level) => WorldOf(level) == PrisonWorld && LevelInWorld(level) == 2;

        /// <summary>Leaving Killorn's level 1 with quest 50 set: the keep crashes (Killorn_just_crashed(1)).</summary>
        public bool KeepCrashes(int level, UWPlayerRecordUw2 file)
        {
            return WorldOf(level) == KillornWorld && LevelInWorld(level) == 1 && file.GetQuest(KeepFallsQuest) != 0;
        }

        /// <summary>Leaving level 3 of Killorn (the case falls through) or of the Academy: the telekinesis wand goes back.</summary>
        public static bool TakesTelekinesisWand(int level)
        {
            return (WorldOf(level) == KillornWorld || WorldOf(level) == AcademyWorld) && LevelInWorld(level) == 3;
        }

        /// <summary>Arriving in the Tombs with Loth dead: genocide(0xFF).</summary>
        public bool TombsCleansed(int level, UWPlayerRecordUw2 file)
        {
            return WorldOf(level) == TombsWorld && file.GetQuest(LothDeadQuest) != 0;
        }

        /// <summary>
        /// prison_alarm_check: unless quest 60 is set already, every hostile non-loner of race 6 among the active creatures
        /// sets it and moves XC_CHANGED on - once for each, as the original's loop does. Returns how many.
        /// </summary>
        public int PrisonAlarmCheck(UWLevel level, UWObjectClassProperties? properties, UWPlayerRecordUw2 file)
        {
            if (file.GetQuest(GoblinAlarmQuest) == 1)
                return 0;

            int found = 0;

            foreach (UWNpc npc in _session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.AllCritters, properties))
            {
                if (npc.Attitude != 0 || UWScheduleRulesUw2.RaceOf(npc, properties) != GoblinRace || npc.AttitudeLocked)
                    continue;

                file.SetQuest(GoblinAlarmQuest, 1);
                file.StepChangedClock();
                found++;
            }

            return found;
        }

        /// <summary>find_TK_wand_check: a wand 0x9B with the door-direction bit whose spell decodes to major -1, effect 0x27.</summary>
        public bool IsTelekinesisWand(UWObject? obj)
        {
            if (obj == null || obj.ID != TelekinesisWandId || !obj.DoorDirection)
                return false;

            return _session.ObjectMechanics.TryDecodeSpell(obj, false, out UWObject? spell, out int major, out int effect, out bool castOnUse)
                && major == -1 && effect == TelekinesisEffect;
        }

        /// <summary>Obj_Check over a chain and the contents below it: the first thing match takes, null without one.</summary>
        public static UWObject? FindIn(IEnumerable<UWObject> things, System.Func<UWObject, bool> match, System.Func<UWObject, IEnumerable<UWObject>> contents)
        {
            if (things == null)
                return null;

            foreach (UWObject obj in things)
            {
                if (obj == null)
                    continue;

                if (match(obj))
                    return obj;

                UWObject? inside = FindIn(contents(obj), match, contents);

                if (inside != null)
                    return inside;
            }

            return null;
        }

        /// <summary>
        /// genocide(0xFF) on the level: every active undead creature dies at once (IUWWorldCreatures.Kill, instant_kill) and
        /// every floating skull falls (destroy_floatskull: it becomes the plain skull 0xC3, quality 0 where can_place does not
        /// take it). The contents the original frees with the skull stay. Returns the creatures killed and the skulls.
        /// </summary>
        public int Genocide(IUWWorld world, UWObjectClassProperties? properties, UWCommonObjectProperties? common, out int skulls)
        {
            skulls = 0;

            UWLevel? level = world.Level;

            if (level == null || level.ActiveMobiles == null)
                return 0;

            int killed = 0;

            foreach (int index in new List<int>(level.ActiveMobiles))
            {
                UWObject? mobile = index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] : null;

                if (mobile == null)
                    continue;

                if (!UWObjectIds.IsCreature(mobile.ID))
                {
                    if (mobile.ID == FloatingSkullId && DestroyFloatSkull(mobile, world.Objects))
                        skulls++;

                    continue;
                }

                if (IsUndead(mobile, common) && world.Creatures.Kill(index))
                    killed++;
            }

            return killed;
        }

        private static bool IsUndead(UWObject creature, UWCommonObjectProperties? common)
        {
            return common != null && common.TryGet(creature.ID, out UWCommonObjectProperties.Entry entry) && UWDamageTypes.IsUndead(entry.Resistances);
        }

        private bool DestroyFloatSkull(UWObject skull, IUWWorldObjects objects)
        {
            skull.ID = FallenSkullId;

            if (!objects.CanPlace(FallenSkullId, (skull.TileX << 3) + skull.XPos, (skull.TileY << 3) + skull.YPos, skull.ZPos, true, 0))
                skull.Quality = 0;

            objects.Redraw(skull);

            return true;
        }
    }
}
