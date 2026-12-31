using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// DEATHS and what follows them: the bones, the silver tree or the gem; in the second game also those beyond Britannia, the
    /// night in Killorn and the jail.
    /// </summary>
    internal sealed class UWSmokeDeath : UWSmokeFlowStep
    {
        public UWSmokeDeath(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>The second game's other deaths, from the start's level beyond Britannia; then back where the step found the
        /// player, so the end finds the place it knew.</summary>
        internal IEnumerator BeyondBritannia()
        {
            int level = Scene.Level != null ? Scene.LevelIndex : Run.StartLevel;
            UWTilePos back = PlayerTile();

            yield return VoidDeath(Run.StartLevel, Run.StartTile);
            yield return KillornNight(Run.StartLevel, Run.StartTile);
            yield return Jail();
            yield return GoTo(level, back);
        }

        /// <summary>
        /// A DEATH AND WHAT FOLLOWS IT: the player takes a trap's damage beyond his hit points (the damage pipeline, as a
        /// damage trap deals it) and each game's death flow runs, its sequence ended the regular way. The first game: with
        /// a silver tree the return to it - the step plants one when none stands, by the seed's own rule on the level's
        /// first soil that takes it (PlantTree) -, without one the end, which is the main menu (the leave step then finds
        /// it open). The second game: the waking near the blackrock gem (UWDeathRulesUw2), from a level beyond Britannia.
        /// </summary>
        internal IEnumerator Death()
        {
            IUWWorld world = Scene.World != null ? Scene.Session.World.OwnWorld : null;
            UWPlayerVitals vitals = VitalsOfPlayer();

            if (!WorldReady() || world == null || vitals == null)
            {
                Fail("death", "no world to die in");
                yield break;
            }

            int level = Scene.LevelIndex;
            string tree = "";

            Scene.Holds.ReleaseAll();
            yield return Settled();

            if (!IsUw2)
            {
                if (Scene.Session.Story.SilverTreeLevel == 0)
                    tree = PlantTree();

                tree = Scene.Session.Story.SilverTreeLevel != 0 ? "a silver tree on level " + Scene.Session.Story.SilverTreeLevel + tree : "no silver tree";

                yield return Frames();
            }

            // E10-0: what the flow does to the player, recorded before it runs.
            vitals = VitalsOfPlayer();

            int experience = vitals.Skills.Experience;
            UWInventoryModel pack = Scene.Session.PlayerState.Inventory;

            // With a thing on the pointer, which the death puts down; the classic drag takes it up on its next frame.
            for (int slot = 0; pack != null && pack.CursorItem == null && slot < pack.Backpack.Length; slot++)
                pack.BeginDragFromBackpack(slot);

            yield return null;
            yield return null;

            string cursor = CursorText();
            string at = FinePlace();
            HashSet<UWObject> bonesBefore = BonesOnLevel();
            long scheduleFrom = Scene.Session.Schedule.Now;

            world.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));

            yield return null;

            if (VitalsOfPlayer() != null && VitalsOfPlayer().CurrentHP > 0)
            {
                Fail("death", "a trap's damage of 0x7FFF left " + VitalsOfPlayer().CurrentHP + " hit points");
                yield break;
            }

            if (CursorText() != "empty" || (Scene.ItemDrag != null && Scene.ItemDrag.IsDragging))
            {
                Fail("death", "the pointer, " + cursor + " before, is " + CursorText() + " after the death"
                    + (Scene.ItemDrag != null && Scene.ItemDrag.IsDragging ? ", its drag still runs" : ""));
                yield break;
            }

            // The bones are laid as the flow starts, before any move (the first game).
            string bones = IsUw2 ? "" : ", " + NewBones(bonesBefore, at);
            FlowWatch watch = new FlowWatch();

            yield return WatchFlow(watch, 25f, BackOnTheFeet);

            vitals = VitalsOfPlayer();

            bool back = BackOnTheFeet();
            string sequences = watch.Sequences > 0 ? ", " + watch.Sequences + " sequence(s) ended" : "";
            string record = "; experience " + experience + (vitals != null ? " to " + vitals.Skills.Experience : "") + bones
                + ", the cursor " + cursor + (back ? " then " + CursorText() : "") + "; " + watch.Text
                + (back ? ", the schedule " + (Scene.Session.Schedule.Now - scheduleFrom) + " ticks on" : "");

            if (back && WorldReady())
            {
                UWTilePos tile = PlayerTile();
                int now = Scene.LevelIndex + 1;

                // The return's place is the rule's: the tree's level, the gem's level within move_along's reach of the gem.
                if (!IsUw2 && now != Scene.Session.Story.SilverTreeLevel)
                {
                    Fail("death", tree + ", but returned on level " + now + " at " + tile.X + "/" + tile.Y + record);
                    yield break;
                }

                if (IsUw2 && level + 1 > UWDeathRulesUw2.LastBritanniaLevel && (now != UWDeathRulesUw2.GemLevel
                    || Math.Abs(tile.X - UWDeathRulesUw2.GemTileX) > UWDeathRulesUw2.GemDistance + 1
                    || Math.Abs(tile.Y - UWDeathRulesUw2.GemTileY) > UWDeathRulesUw2.GemDistance + 1))
                {
                    Fail("death", "from level " + (level + 1) + " woken on level " + now + " at " + tile.X + "/" + tile.Y
                        + ", not within " + UWDeathRulesUw2.GemDistance + " tiles of the gem on level " + UWDeathRulesUw2.GemLevel + record);
                    yield break;
                }

                Ok("death", (IsUw2 ? "from level " + (level + 1) + " woken" : tree + ", returned") + " on level "
                    + (Scene.LevelIndex + 1) + " at " + tile.X + "/" + tile.Y + " with " + vitals.CurrentHP
                    + " hit points and " + vitals.CurrentMana + " mana" + sequences + record);
            }
            else if (Scene.Screens.IsMainMenuOpen)
                Ok("death", (IsUw2 ? "from level " + (level + 1) : tree) + ": the end, the main menu" + sequences + record);
            else
                Fail("death", "neither back on the feet nor at the main menu after 25 seconds" + sequences + record);
        }

        /// <summary>The player's place to the original's eighth of a tile: level, tile, fine X/Y (0-7).</summary>
        private string FinePlace()
        {
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;

            if (motion == null)
                return "-";

            return motion.TileX + "/" + motion.TileY + " fine " + ((motion.Params.X & 0xFF) >> 5) + "/" + ((motion.Params.Y & 0xFF) >> 5);
        }

        /// <summary>The bones lying on the current level (the first game's death leaves some).</summary>
        private HashSet<UWObject> BonesOnLevel()
        {
            HashSet<UWObject> bones = new HashSet<UWObject>();
            UWLevel level = Scene.Level;

            if (level == null)
                return bones;

            foreach (UWObject obj in level.Masterlist)
            {
                if (obj != null && obj.ID >= UWObjectIds.FirstBones && obj.ID <= UWObjectIds.LastBones)
                    bones.Add(obj);
            }

            return bones;
        }

        /// <summary>The bones the death laid: id, tile, fine place and owner of each, against where the player died.</summary>
        private string NewBones(HashSet<UWObject> before, string playerAt)
        {
            List<string> added = new List<string>();

            foreach (UWObject remains in BonesOnLevel())
            {
                if (!before.Contains(remains))
                    added.Add("0x" + remains.ID.ToString("X") + " at " + remains.TileX + "/" + remains.TileY + " fine " + remains.XPos + "/"
                        + remains.YPos + " owner " + remains.Owner);
            }

            return (added.Count == 0 ? "NO BONES" : "bones " + string.Join(", ", added)) + " (died at " + playerAt + ")";
        }

        /// <summary>
        /// A DEATH IN THE VOID (E10-0, the second game; candidate 8 recorded as it is): the dream plant's night into the Void
        /// (as the step 'dream'), then a trap's damage beyond the hit points there. The flow wakes the player from the Void
        /// (punt_void) and arms the death again; the death comes back where the player lay. The deaths the flow counted, the
        /// moves and their black, the end.
        /// </summary>
        private IEnumerator VoidDeath(int startLevel, UWTilePos start)
        {
            UWPlayerRecordUw2 file = Scene.Session.PlayerState.Record.FileUw2;

            if (file == null || Uw2.WorldView == null || Scene.World == null)
            {
                Skip("void death", "no second game's player");
                yield break;
            }

            yield return GoTo(startLevel, start);

            UWLevelTravel travel = Scene.Session.Travel;

            file.Void.SetSleepBits(2);
            Scene.Session.Sleep.Night(false, false, false);

            if (!Scene.Session.Black.IsNight && !travel.HasPending)
            {
                file.Void.SetSleepBits(0);
                Skip("void death", "the night was refused");
                yield break;
            }

            float until = Time.realtimeSinceStartup + 15f;

            while (Time.realtimeSinceStartup < until && (Scene.LevelIndex + 1 != UWVoidRulesUw2.VoidLevel
                || travel.IsFading || travel.HasPending || Scene.Session.Black.IsNight))
            {
                EndSequence();
                yield return null;
            }

            if (Scene.LevelIndex + 1 != UWVoidRulesUw2.VoidLevel)
            {
                file.Void.Wake();
                Fail("void death", "the night did not reach the Void (level " + (Scene.LevelIndex + 1) + ")");
                yield break;
            }

            yield return Settled();

            int deaths = Run.DeathsLogged;

            Scene.Session.World.LevelWorld.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));

            FlowWatch watch = new FlowWatch();

            yield return WatchFlow(watch, 25f, BackOnTheFeet);

            UWPlayerVitals vitals = VitalsOfPlayer();
            string way = (Run.DeathsLogged - deaths) + " death(s) in the flow; " + watch.Text
                + (watch.Sequences > 0 ? ", " + watch.Sequences + " sequence(s) ended" : "");

            if (BackOnTheFeet())
            {
                UWTilePos tile = PlayerTile();

                Ok("void death", "on the feet on level " + (Scene.LevelIndex + 1) + " at " + tile.X + "/" + tile.Y + " with "
                    + vitals.CurrentHP + " hit points; " + way);
            }
            else if (Scene.Screens.IsMainMenuOpen)
                Fail("void death", "the end, the main menu; " + way);
            else
                Fail("void death", "not on the feet after 25 seconds; " + way);
        }

        /// <summary>
        /// A NIGHT WHILE KILLORN KEEP FALLS (E10-0, the second game; candidate 7 recorded as it is): quest 50 set, 54 clear,
        /// a night on the ground on the start's level. The keep crashes (UWVoidRulesUw2.KeepCrashesInSleep), the player takes
        /// its damage and dies; the death flow wakes him at the gem. What the night did before the crash shows in the hit
        /// points and the lines.
        /// </summary>
        private IEnumerator KillornNight(int startLevel, UWTilePos start)
        {
            UWPlayerRecordUw2 file = Scene.Session.PlayerState.Record.FileUw2;

            if (file == null || Uw2.WorldView == null)
            {
                Skip("killorn night", "no second game's player");
                yield break;
            }

            yield return GoTo(startLevel, start);

            UWPlayerVitals vitals = VitalsOfPlayer();
            int falls = file.GetQuest(UWLevelHacksUw2.KeepFallsQuest);
            int crashed = file.GetQuest(UWLevelHacksUw2.KeepCrashedQuest);
            int hitPoints = vitals != null ? vitals.CurrentHP : -1;
            int deaths = Run.DeathsLogged;

            file.SetQuest(UWLevelHacksUw2.KeepFallsQuest, 1);
            file.SetQuest(UWLevelHacksUw2.KeepCrashedQuest, 0);
            Scene.Holds.ReleaseAll();
            Scene.Session.Sleep.Night(false, false, false);

            // The crash comes right after the first hours D54 and ends the night before its black: a death pending is
            // the night's too.
            if (!Scene.Session.Black.IsNight && Run.DeathsLogged == deaths && !Scene.Session.DeathWatch.IsPending)
            {
                file.SetQuest(UWLevelHacksUw2.KeepFallsQuest, falls);
                file.SetQuest(UWLevelHacksUw2.KeepCrashedQuest, crashed);
                Skip("killorn night", "the night was refused");
                yield break;
            }

            FlowWatch watch = new FlowWatch();

            yield return WatchFlow(watch, 30f, BackOnTheFeet);

            vitals = VitalsOfPlayer();

            string way = "hit points " + hitPoints + ", at least " + watch.LeastHitPoints + " in the flow, "
                + (Run.DeathsLogged - deaths) + " death(s), quest 54 now " + file.GetQuest(UWLevelHacksUw2.KeepCrashedQuest)
                + "; " + watch.Text + (watch.Sequences > 0 ? ", " + watch.Sequences + " sequence(s) ended" : "");

            if (BackOnTheFeet() && Run.DeathsLogged > deaths)
                Ok("killorn night", "the keep crashed in the night, the player died and woke on level " + (Scene.LevelIndex + 1)
                    + " with " + vitals.CurrentHP + " hit points; " + way);
            else
                Fail("killorn night", (Scene.Screens.IsMainMenuOpen ? "the end, the main menu" : Run.DeathsLogged == deaths ? "no death" : "not on the feet after 30 seconds")
                    + "; " + way);
        }

        /// <summary>
        /// KILLED BY THE CASTLE'S PEOPLE (E10-0, the second game; candidate 6 recorded as it is): on level 1, the player
        /// object's last_hit set to a castle person whose blow jails (UWDeathRulesUw2.Decide), a trap's damage beyond the hit
        /// points. put_player_in_jail: the cell, the hit points the strength, a ninth of the experience, the clock on, quest
        /// 112, the move's black and the cursor.
        /// </summary>
        private IEnumerator Jail()
        {
            UWPlayerRecordUw2 file = Scene.Session.PlayerState.Record.FileUw2;

            if (file == null || Scene.World == null)
            {
                Skip("jail", "no second game's player");
                yield break;
            }

            // The door arrival's place, an open one on level 1; arriving on level 1 clears last_hit, so it is set after.
            yield return GoTo(UWDeathRulesUw2.JailLevel - 1, new UWTilePos(37, 40));

            UWLevel level = Scene.Level;
            int killer = -1;

            for (int at = 1; level != null && at < level.Masterlist.Count && killer < 0; at++)
            {
                if (level.Masterlist[at] is UWNpc npc && Scene.Session.DeathRulesUw2.Decide(UWDeathRulesUw2.JailLevel, npc) == UWDeathRulesUw2.OutcomeEnum.Jail)
                    killer = at;
            }

            if (level == null || Scene.LevelIndex + 1 != UWDeathRulesUw2.JailLevel || killer < 0)
            {
                Fail("jail", "no castle person on level 1 to jail the player (level " + (Scene.Level != null ? Scene.LevelIndex + 1 : 0) + ")");
                yield break;
            }

            UWPlayerVitals vitals = VitalsOfPlayer();
            int experience = vitals.Skills.Experience;
            int clock = file.GameClock;
            int deaths = Run.DeathsLogged;
            string cursor = CursorText();

            file.SetPlayerLastHit(killer);
            Scene.Session.World.LevelWorld.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));

            FlowWatch watch = new FlowWatch();

            yield return WatchFlow(watch, 15f, BackOnTheFeet);

            vitals = VitalsOfPlayer();

            UWTilePos tile = PlayerTile();
            bool inCell = Scene.LevelIndex + 1 == UWDeathRulesUw2.JailLevel && tile.Y == UWDeathRulesUw2.JailTileY
                && tile.X >= UWDeathRulesUw2.JailTileX && tile.X <= UWDeathRulesUw2.JailCellLastX;
            string way = "killed by record " + killer + " (whoami " + ((UWNpc)level.Masterlist[killer]).WhoAmI + "); on level "
                + (Scene.LevelIndex + 1) + " at " + tile.X + "/" + tile.Y + ", hit points " + vitals.CurrentHP
                + " (strength " + vitals.Skills.Strength + "), experience " + experience + " to " + vitals.Skills.Experience + ", the clock "
                + (file.GameClock - clock) + " on, quest 112 " + file.GetQuest(UWDeathRulesUw2.JailedQuest)
                + ", the cursor " + cursor + " then " + CursorText() + ", " + (Run.DeathsLogged - deaths) + " death(s); " + watch.Text;

            if (inCell && BackOnTheFeet())
                Ok("jail", way);
            else
                Fail("jail", (inCell ? "in the cell, but not on the feet" : "not in the cell") + ": " + way);
        }

        /// <summary>
        /// A SILVER TREE FOR THE DEATH STEP, by the seed's own rule from its spot on (UWSilverTreeRules.PlantAt, the core's
        /// plant_seed after the spot ahead): the spot is the centre eighth of a soil tile, for the level's first soil tiles
        /// until one takes the tree, each try's line said as the seed says it. Tells where it stands, or nothing when the level
        /// has no soil that takes it.
        /// </summary>
        private string PlantTree()
        {
            const int MaxTries = 8;

            UWLevel level = Scene.Level;
            UWWorldPlacement placement = Scene.Session.World.BuiltPlacement;

            if (level == null || placement == null)
                return "";

            int tries = 0;
            string planted = "";

            for (int y = 0; y < 64 && planted.Length == 0 && tries < MaxTries; y++)
            {
                for (int x = 0; x < 64 && planted.Length == 0 && tries < MaxTries; x++)
                {
                    if (!UWSilverTreeRules.CanTakeRoot(level, new UWTilePos(x, y)))
                        continue;

                    tries++;

                    UWSilverTreeRules.PlantOutcome outcome = Scene.Session.SilverTreeRules.PlantAt(level, placement,
                        new UWTilePos((x << 3) + 4, (y << 3) + 4), Scene.LevelIndex + 1);

                    Scene.Scroll.AddGeneralMessage(UWSilverTreeRules.MessageOf(outcome));

                    if (outcome == UWSilverTreeRules.PlantOutcome.Planted && Scene.Session.Story.SilverTreeLevel != 0)
                        planted = " (planted at " + x + "/" + y + ")";
                }
            }

            return planted;
        }
    }
}
