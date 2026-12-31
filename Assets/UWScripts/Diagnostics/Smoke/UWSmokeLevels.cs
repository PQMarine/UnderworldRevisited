using System;
using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// FROM LEVEL TO LEVEL: down and back with what is carried, a teleport, the first game's stairs, the second game's doors.
    /// </summary>
    internal sealed class UWSmokeLevels : UWSmokeStep
    {
        public UWSmokeLevels(UWSmokeRun run) : base(run)
        {
        }

        internal IEnumerator LevelChange(int startLevel, UWTilePos start)
        {
            int levels = IsUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;
            int next = startLevel + 1 < levels && (IsUw2 || startLevel + 1 < 8) ? startLevel + 1 : startLevel - 1;

            // On a running clock.
            Scene.Holds.ReleaseAll();
            yield return Settled();

            // THE CARRIED THINGS OVER THE CHANGE: as many after as before, and which of them hold a number of the level they are
            // on (UWCarriedSlots): after each change every one of them, in both games. Before the first change a thing the
            // smoke made is unnumbered.
            string carriedBeforeText = CarriedReport(out int carriedBefore);

            // THE USE-ON MODE ENDS WITH THE LEVEL (ChangeLevel: GameInputMode 2 with a thing at the pointer is left; E8d
            // candidate 4): a lockpick waits for its target when the level changes.
            UWInventoryModel model = IsUw2
                ? (Scene.Session.PlayerState.Inventory)
                : (Scene.Inventory != null ? Scene.Inventory.Model : null);
            UWObject pick = new UWObject((ushort)UWObjectMechanics.LockpickObjectId);
            bool picked = model != null && model.TryAddToBackpack(pick);
            bool waitedBefore = false;

            if (picked)
            {
                SmokeUseCarried(pick);
                yield return Frames();
                waitedBefore = SmokeUseOnWaits();
            }

            // THE SECOND GAME'S CHANGE OF LEVEL CAPS THE MANA (restore_mana(ThePlayer, 0)): a conversation's value above the
            // maximum stays until then (CONVVARS.C), the change brings it down to the maximum. Not on the Academy's levels; the
            // smoke's levels are outside them. The first game has no such call.
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;
            int manaBefore = vitals != null ? vitals.CurrentMana : -1;

            if (IsUw2 && vitals != null)
                vitals.ApplyConversationValues(vitals.Needs.Hunger, vitals.CurrentHP, vitals.MaxMana + 5, vitals.Poison);

            int manaRaised = vitals != null ? vitals.CurrentMana : -1;

            Travel(next, 32, 32);
            yield return Arrived(next);

            int manaAfter = vitals != null ? vitals.CurrentMana : -1;
            bool manaCapped = vitals != null && manaAfter == vitals.MaxMana;
            string mana = !IsUw2 || vitals == null ? string.Empty
                : "; mana raised to " + manaRaised + " of " + vitals.MaxMana + ", after the change " + manaAfter;

            if (IsUw2 && vitals != null)
                vitals.ApplyConversationValues(vitals.Needs.Hunger, vitals.CurrentHP, Mathf.Min(manaBefore, vitals.MaxMana), vitals.Poison);

            bool waitsAfter = SmokeUseOnWaits();
            string useOn = !picked ? "; no room for the lockpick, the use-on mode not tried"
                : "; the lockpick's use-on mode " + (waitedBefore ? "waited" : "DID NOT WAIT") + " and " + (waitsAfter ? "STILL WAITS" : "ended")
                    + " with the level";

            if (waitsAfter)
                SmokeLetUseOnGo();

            if (picked)
                model.RemoveItem(pick);

            int there = Scene.LevelIndex;
            string carriedThereText = CarriedReport(out int carriedThere, out bool allThere);

            Travel(startLevel, start.X, start.Y);
            yield return Arrived(startLevel);

            string carriedBackText = CarriedReport(out int carriedBack, out bool allBack);
            string carried = "; carried " + carriedBeforeText + ", there " + carriedThereText + ", back " + carriedBackText;

            if (carriedThere != carriedBefore || carriedBack != carriedBefore)
                Fail("level change", "the carried things changed over the level change" + carried);
            else if (!allThere || !allBack)
                Fail("level change", "a carried thing holds no number of the level it is on" + carried);
            else if (picked && (!waitedBefore || waitsAfter))
                Fail("level change", "the use-on mode is not ended by the level change" + useOn);
            else if (IsUw2 && vitals != null && !manaCapped)
                Fail("level change", "the mana above the maximum is not capped by the level change" + mana);
            else if (there == next && Scene.LevelIndex == startLevel)
                Ok("level change", "to level " + (next + 1) + " and back to " + (startLevel + 1) + carried + useOn + mana);
            else
                Fail("level change", "wanted " + (next + 1) + " and back to " + (startLevel + 1) + ", was on " + (there + 1)
                    + " and then " + (Scene.LevelIndex + 1));

            Plan.Things.CheckWear("wear after the level change");
        }

        /// <summary>What the player carries, counted with the contents (UWObjectLimitRules.CountObjects), and of the things
        /// carried themselves how many have a number and how many of those numbers the level they are on now still has
        /// on its free list.</summary>
        private string CarriedReport(out int count)
        {
            return CarriedReport(out count, out bool _);
        }

        /// <summary>CarriedReport, and whether every thing carried holds a number this level has taken (E8e: both games'
        /// carried things take their numbers on every change of level).</summary>
        private string CarriedReport(out int count, out bool allHere)
        {
            allHere = false;

            UWInventoryModel model = Scene.Session.PlayerState.Inventory;
            UWLevel level = Scene.Level;

            count = 0;

            if (model == null)
                return "no inventory";

            List<UWObject> roots = new List<UWObject>();

            roots.AddRange(model.EquipSlots);
            roots.AddRange(model.Backpack);
            roots.Add(model.CursorItem);

            int numbered = 0;
            int others = 0;
            int things = 0;

            foreach (UWObject obj in roots)
            {
                if (obj != null)
                    things++;

                if (obj == null || obj.SlotIndex <= 0)
                    continue;

                numbered++;

                // A number still on the level's free list was not taken there (a thing carried in from another level).
                if (level != null && level.IsStaticSlotFree(obj.SlotIndex))
                    others++;
            }

            count = UWObjectLimitRules.CountObjects(roots);
            allHere = numbered == things && others == 0;

            return count + " (" + numbered + " numbered, " + others + " of them a number this level has free)";
        }

        /// <summary>To the main menu: the game's session ends, the menu stands with none of the game's world behind it
        /// (UWGameStart.LeaveToMainMenu).</summary>
        // ------------------------------------------------- Teleport, sleep, death, the loops' order

        /// <summary>
        /// A TELEPORT ON THE LEVEL THROUGH THE WORLD'S ENTRY, the way a teleport trap and a spell take (IUWWorld.Travel with a
        /// faded target; the second game's with its blink) - the level change step calls the travel
        /// directly. From the start tile, where the level change left the player, to the tile the walk step had reached.
        /// </summary>
        internal IEnumerator Teleport(int level, UWTilePos target)
        {
            IUWWorld world = Scene.World != null ? Scene.Session.World.OwnWorld : null;
            UWTilePos from = PlayerTile();

            if (world == null || Scene.LevelIndex != level)
            {
                Skip("teleport", "not on the start level");
                yield break;
            }

            if (Math.Abs(target.X - from.X) + Math.Abs(target.Y - from.Y) == 0)
            {
                Skip("teleport", "the walk step reached no second tile");
                yield break;
            }

            // On a running clock.
            Scene.Holds.ReleaseAll();
            yield return Settled();

            // A trap's teleport is RECORDED and made at the next frame's start (new_player_pos; the second game's too): right
            // after the call the player still stands where he was, with the move pending.
            string deferred = "";
            bool deferredWrong = false;

            // HOW OFTEN THE LEVEL IS BUILT FOR A MOVE WITHIN IT: the original loads nothing there; the first game's path builds
            // the level anew, told here as it stands.
            int builtBefore = Scene.LevelPicture.GeometryRevision;

            UWTilePos before = PlayerTile();

            world.Travel(UWTravelTarget.Faded(level + 1, target.X, target.Y));

            UWTilePos atCall = PlayerTile();

            deferredWrong = !Scene.Session.Travel.HasPending || atCall.X != before.X || atCall.Y != before.Y;
            deferred = "; at the call " + (Scene.Session.Travel.HasPending ? "pending" : "NOT pending") + ", still at "
                + atCall.X + "/" + atCall.Y + (atCall.X == before.X && atCall.Y == before.Y ? "" : " (MOVED AT ONCE from "
                + before.X + "/" + before.Y + ")");

            // THE MOVE'S BLACK: both games' move is made at the next tick's start between a fade out and a fade in, the clock
            // held from the one to the other.
            UWLevelTravel travel = Scene.Session.Travel;
            float waitStart = Time.realtimeSinceStartup;
            float blackFrom = -1f;
            float black = 0f;
            int blackFrames = 0;
            bool heldThroughout = true;
            bool movedInBlack = false;

            // Until the black has been and is over, two seconds at most.
            while (Time.realtimeSinceStartup - waitStart < 2f && (blackFrames == 0 || IsTravelling))
            {
                if (travel.IsFading)
                {
                    if (blackFrom < 0f)
                        blackFrom = Time.realtimeSinceStartup;

                    blackFrames++;
                    heldThroughout &= Scene.Holds.IsHeldBy(UWClockHolds.TravelHold);
                    black = Time.realtimeSinceStartup - blackFrom;

                    UWTilePos tileNow = PlayerTile();

                    movedInBlack |= tileNow.X != before.X || tileNow.Y != before.Y;
                }

                yield return null;
            }

            yield return Settled();

            bool blackWrong = blackFrames == 0 || !heldThroughout || !movedInBlack || Scene.Holds.IsHeldBy(UWClockHolds.TravelHold);

            deferred += "; the black " + black.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s over " + blackFrames
                + " frames, the clock " + (heldThroughout ? "held" : "NOT HELD") + " in it and "
                + (Scene.Holds.IsHeldBy(UWClockHolds.TravelHold) ? "STILL HELD" : "free") + " after, the move "
                + (movedInBlack ? "inside it" : "NOT INSIDE IT");

            UWTilePos now = PlayerTile();

            // A move within the level builds nothing (new_player_pos changes the level only when it differs; E8d candidate 1).
            int built = Scene.LevelPicture.GeometryRevision - builtBefore;

            deferred += "; the level built " + built + " times for it";

            if (built != 0)
                Fail("teleport", "a move within the level built it anew" + deferred);
            else if (!deferredWrong && !blackWrong && !Scene.Session.Travel.HasPending
                && Scene.LevelIndex == level && Math.Abs(now.X - target.X) <= 1 && Math.Abs(now.Y - target.Y) <= 1)
                Ok("teleport", "on level " + (level + 1) + " from " + from.X + "/" + from.Y + " to " + now.X + "/" + now.Y
                    + " (asked " + target.X + "/" + target.Y + ")" + deferred);
            else if (deferredWrong)
                Fail("teleport", "the trap's move was not recorded for the next frame" + deferred);
            else if (blackWrong)
                Fail("teleport", "the move's black is not as it should be" + deferred);
            else
                Fail("teleport", "asked " + target.X + "/" + target.Y + " on level " + (level + 1) + ", stands at " + now.X + "/" + now.Y
                    + " on level " + (Scene.LevelIndex + 1));
        }

        /// <summary>
        /// A REAL STAIR AND ITS WAY BACK (the first game): the stair of level 1 to level 2 at 35/20 (trap #0985, pinned in
        /// Pins/teleports.txt), whose square lies beside the move trigger of the way back. Right on arrival the player turns to
        /// that trigger and steps onto it: it must fire and take him back to level 1. Arrived there, he stands still for a
        /// second beside level 1's trigger: no move may come by itself. Then back to where the step began.
        /// </summary>
        internal IEnumerator Stairs(int startLevel, UWTilePos start)
        {
            const int Upper = 1;
            const int Lower = 2;
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;
            UWLevelTravel travel = Scene.Session.Travel;

            if (movement == null || travel == null || startLevel != Upper - 1)
            {
                Skip("stairs", "not on level 1 with a player");
                yield break;
            }

            Scene.Holds.ReleaseAll();
            Scene.Session.World.LevelWorld.Travel(UWTravelTarget.Faded(Lower, 35, 20));

            float until = Time.realtimeSinceStartup + 5f;

            while (Time.realtimeSinceStartup < until && (Scene.LevelIndex != Lower - 1 || travel.IsFading || travel.HasPending))
                yield return null;

            if (Scene.LevelIndex != Lower - 1)
            {
                Fail("stairs", "the stair did not reach level 2");
                yield break;
            }

            UWTilePos arrived = PlayerTile();

            if (!WayBackBeside(arrived, Upper, out UWTilePos trigger))
            {
                Fail("stairs", "on level 2 at " + arrived.X + "/" + arrived.Y + ", but no trigger of the way back beside the square");
                yield break;
            }

            // Turned to the trigger's square (0 north = +Y, clockwise), steps until a move is asked or two seconds pass.
            float arrivedAt = Time.realtimeSinceStartup;
            double angle = Math.Atan2(trigger.X - arrived.X, trigger.Y - arrived.Y);

            movement.SetHeading((int)Math.Round(angle * 65536.0 / (2.0 * Math.PI)) & 0xFFFF);
            until = Time.realtimeSinceStartup + 2f;

            while (Time.realtimeSinceStartup < until && !travel.HasPending && !travel.IsFading && Scene.LevelIndex == Lower - 1)
            {
                movement.TryEasyMovement(UWEasyMovement.CommandStepForward);
                yield return null;
            }

            float asked = Time.realtimeSinceStartup - arrivedAt;

            until = Time.realtimeSinceStartup + 3f;

            while (Time.realtimeSinceStartup < until && (travel.HasPending || travel.IsFading))
                yield return null;

            string back = "on level 2 at " + arrived.X + "/" + arrived.Y + ", the way back's trigger at " + trigger.X + "/" + trigger.Y;

            if (Scene.LevelIndex != Upper - 1)
            {
                Fail("stairs", back + ": stepped onto it right after the arrival, but not taken back to level 1 (still on "
                    + (Scene.LevelIndex + 1) + ")");
                Travel(startLevel, start.X, start.Y);
                yield return Arrived(startLevel);
                yield break;
            }

            back += ", taken back " + asked.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s after the arrival";

            // Still for a second beside level 1's trigger: nothing may move him.
            UWTilePos up = PlayerTile();
            int count = travel.Count;

            yield return Stay(1f, "no move by itself");

            bool still = travel.Count == count && !travel.HasPending && Scene.LevelIndex == Upper - 1;
            string stillText = "; on level 1 at " + up.X + "/" + up.Y + " a second without a move " + (still ? "asked" : "- A MOVE CAME BY ITSELF");

            Travel(startLevel, start.X, start.Y);
            yield return Arrived(startLevel);

            if (still)
                Ok("stairs", back + stillText);
            else
                Fail("stairs", back + stillText);
        }

        /// <summary>
        /// A TELEPORT ONTO A SHUT DOOR OF LEVEL 1 (the second game): the trap L02 #1010 asks for 37/40 of level 1, where a shut
        /// door stands (Pins/teleports.txt). do_level_hacks(1, 0) opens it inside ChangeLevel, before the arrival's search, so
        /// the player arrives ON the door's square and the door is open. Then back to where the step began.
        /// The schedules catch up after the hacks and before the search, as the original's ChangeLevel; when a due row closed
        /// the doors on this change (3 in 10 each, the opened one too), a shut door with the player beside it is the original's
        /// outcome as well - then only level 1 is asked for.
        /// </summary>
        internal IEnumerator DoorArrival(int startLevel, UWTilePos start)
        {
            const int X = 37;
            const int Y = 40;
            UWLevelTravel travel = Scene.Session.Travel;

            if (travel == null || Scene.World == null)
            {
                Skip("door arrival", "no world");
                yield break;
            }

            // The last step's move fully done first: a request while a move's black runs is not taken (UWLevelTravel.Request).
            float until = Time.realtimeSinceStartup + 3f;

            while (Time.realtimeSinceStartup < until && (travel.IsFading || travel.HasPending))
                yield return null;

            Scene.Holds.ReleaseAll();

            int closingsBefore = Scene.Session.Diagnostics.ClosingDoorsRuns;

            if (!Scene.Session.World.LevelWorld.Travel(UWTravelTarget.Faded(1, X, Y)))
            {
                Fail("door arrival", "the request to level 1 " + X + "/" + Y + " was not taken");
                yield break;
            }

            until = Time.realtimeSinceStartup + 5f;

            while (Time.realtimeSinceStartup < until && (Scene.LevelIndex != 0 || travel.IsFading || travel.HasPending))
                yield return null;

            UWTilePos at = PlayerTile();
            UWLevelDoor door = null;

            if (Scene.LevelIndex == 0)
            {
                foreach (UWLevelDoor one in Scene.Session.World.Doors.All)
                {
                    if (one != null && one.Data != null && one.Data.TileX == X && one.Data.TileY == Y)
                        door = one;
                }
            }

            bool closingRan = Scene.Session.Diagnostics.ClosingDoorsRuns != closingsBefore;
            string way = "to level 1 " + X + "/" + Y + ": on level " + (Scene.LevelIndex + 1) + " at " + at.X + "/" + at.Y
                + ", the door there " + (door == null ? "NOT FOUND" : door.IsClosed ? "SHUT" : "open")
                + (closingRan ? "; a schedule's closing doors ran on the change (the door may be shut again, as the original's)" : string.Empty);
            bool onOpenDoor = at.X == X && at.Y == Y && door != null && !door.IsClosed;
            bool right = Scene.LevelIndex == 0 && (onOpenDoor || (closingRan && door != null));

            Travel(startLevel, start.X, start.Y);
            yield return Arrived(startLevel);

            if (right)
                Ok("door arrival", way);
            else
                Fail("door arrival", "not on the door's square with the door open: " + way);
        }

        /// <summary>A move trigger on one of the four squares beside at (else the diagonals) whose trap is a teleport to
        /// level.</summary>
        private bool WayBackBeside(UWTilePos at, int level, out UWTilePos trigger)
        {
            UWLevel currentLevel = Scene.Session.World.CurrentLevel;
            IUWTrapVariant traps = Scene.Session.Game.Traps;
            int[,] around = { { 0, 1 }, { 1, 0 }, { 0, -1 }, { -1, 0 }, { 1, 1 }, { 1, -1 }, { -1, -1 }, { -1, 1 } };

            for (int direction = 0; direction < around.GetLength(0); direction++)
            {
                int x = at.X + around[direction, 0];
                int y = at.Y + around[direction, 1];
                UWTile tile = currentLevel != null ? currentLevel.GetTile(x, y) : null;

                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj == null || !traps.IsMoveTrigger(obj.ID))
                        continue;

                    UWObject trap = UWObjectMechanics.GetLinkedObject(obj, currentLevel.Masterlist);

                    if (trap != null && trap.ID == UWTeleportUw2.TrapId && trap.ZPos == level)
                    {
                        trigger = new UWTilePos(x, y);

                        return true;
                    }
                }
            }

            trigger = at;

            return false;
        }
    }
}
