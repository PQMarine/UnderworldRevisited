using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHERE EVERY SHIPPED TELEPORT TRAP LEADS, PINNED: every teleport trap (0x181) of every level that something links to,
    /// with its decoded target (the first game's level, tile; the second game's with the fall, the heading and the automap
    /// bit, UWTeleportUw2.Decode) and what the arrival search answers on the shipped data of the target's level - the
    /// strict pass of find_good_x_and_y (UWArrivalRules.FindGoodXAndY with can_place for the adventurer), which is
    /// do_teleport's own test on the same level and new_player_pos's first pass on another. The clearing pass is not run
    /// (it removes things). A door on the requested square is named: the second game's arrival on level 1 opens it before
    /// the search (do_level_hacks, gruesome_door_hack). Kept in Pins/teleports.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckTeleportPins(CheckContext context)
        {
            Check.Group("Teleports (every shipped teleport trap with its target and the arrival search's answer)");

            if (context.Data == null)
            {
                Check.Fail("teleports: data", "not loaded");

                return;
            }

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            int first = TeleportsOfGame("uw1", context.Data, false, now);

            ExpectBool("teleports: the first game's levels hold teleport traps", first > 0, true);

            if (context.Uw2DataPath != null)
            {
                int second = TeleportsOfGame("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), true, now);

                ExpectBool("teleports: the second game's levels hold teleport traps", second > 0, true);
            }

            ComparePins(context, "teleports.txt", "teleports", now, key => key.Substring(0, 7));
        }

        /// <summary>One game's traps into now; returns how many.</summary>
        private int TeleportsOfGame(string game, DataImport data, bool isUw2, SortedDictionary<string, string> now)
        {
            Dictionary<int, UWMotionCore> cores = new Dictionary<int, UWMotionCore>();
            int count = 0;
            int sameLevelRefused = 0;
            int doorSquares = 0;
            int triggerArrivals = 0;
            IUWTrapVariant traps = (isUw2 ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1).Traps;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.Masterlist == null)
                    continue;

                HashSet<int> linked = LinkedSlots(level);

                for (int at = 1; at < level.Masterlist.Count; at++)
                {
                    UWObject trap = level.Masterlist[at];

                    if (trap == null || trap.ID != UWTeleportUw2.TrapId || !linked.Contains(at))
                        continue;

                    UWTravelTarget target = isUw2
                        ? UWTeleportUw2.Decode(trap)
                        : new UWTravelTarget { Level = trap.ZPos, TileX = trap.Quality, TileY = trap.Owner };
                    int to = UWTeleportUw2.LevelOf(target, levelIndex + 1);
                    bool same = to == levelIndex + 1;
                    string text = "to L" + to.ToString("00") + " " + target.TileX + "/" + target.TileY
                        + (same ? " same level" : string.Empty)
                        + (target.Falls ? " falls" : string.Empty)
                        + (target.HasHeading ? " heading 0x" + target.Heading.ToString("X4") : string.Empty)
                        + (target.AutomapOff ? " map off" : string.Empty);
                    UWLevel there = to >= 1 && to <= data.Session.World.Levels.Count ? data.Session.World.Levels[to - 1] : null;

                    if (there == null)
                        text += " | no such level";
                    else if (target.TileX == UWArrivalRules.NoSearchCoordinate || target.TileY == UWArrivalRules.NoSearchCoordinate)
                        text += " | no search";
                    else
                    {
                        if (!cores.TryGetValue(to, out UWMotionCore core))
                        {
                            core = new UWMotionCore(new LevelMotionWorld(_context, there, data.GameData.Terrain, 1), data.GameData.CommonObjectProperties);
                            cores[to] = core;
                        }

                        bool found = UWArrivalRules.FindGoodXAndY(target.TileX, target.TileY,
                            (x, y) =>
                            {
                                UWTile tile = there.GetTile(x, y);

                                return tile != null ? tile.TileType : UWTile.TileTypeEnum.solid;
                            },
                            (x, y) => UWArrivalRules.AdventurerFits(core, there.GetTile(x, y), x, y),
                            null, out int foundX, out int foundY);

                        text += found ? " | strict " + foundX + "/" + foundY : " | strict none";

                        // A move trigger where the player arrives (E8d candidate 2): the first game's lockout of 192 ticks
                        // kept a way back from firing at once; the original has none.
                        string trigger = found ? MoveTriggerNear(there, traps, foundX, foundY) : null;

                        if (trigger != null)
                        {
                            text += " | " + trigger;
                            triggerArrivals++;
                        }

                        if (!found && same)
                            sameLevelRefused++;

                        string door = DoorOn(there, target.TileX, target.TileY);

                        if (door != null)
                        {
                            text += " | " + door;
                            doorSquares++;
                        }
                    }

                    now[game + " L" + (levelIndex + 1).ToString("00") + " #" + at.ToString("0000")] = text;
                    count++;
                }
            }

            now["~ " + game + " teleport traps"] = count.ToString();
            now["~ " + game + " same-level requests the shipped data refuses"] = sameLevelRefused.ToString();
            now["~ " + game + " targets on a door's square"] = doorSquares.ToString();
            now["~ " + game + " arrivals with a move trigger on or beside the square"] = triggerArrivals.ToString();

            return count;
        }

        /// <summary>The slots something in use links to: the next of a chain and the special link of a thing without a
        /// quantity (a trigger's trap, a trap's next). A free static slot's stale record links to nothing.</summary>
        private static HashSet<int> LinkedSlots(UWLevel level)
        {
            HashSet<int> linked = new HashSet<int>();

            for (int at = 1; at < level.Masterlist.Count; at++)
            {
                UWObject obj = level.Masterlist[at];

                if (obj == null || level.IsStaticSlotFree(at))
                    continue;

                if (obj.Link != 0)
                    linked.Add(obj.Link);

                // A trigger's and a trap's special link is read raw: their quantity flag is not reliably off in the data
                // (UWTrapRules, the chain's jumps).
                bool trapOrTrigger = obj.ID >= 0x180 && obj.ID < 0x1C0;

                if ((trapOrTrigger || !obj.HasQuantity) && obj.Quantity != 0)
                    linked.Add(obj.Quantity);
            }

            return linked;
        }

        /// <summary>A move trigger on the arrival square ("move trigger on the square", with its trap's kind) or on one of its
        /// eight neighbours ("move trigger beside"), null without one.</summary>
        private static string MoveTriggerNear(UWLevel level, IUWTrapVariant traps, int tileX, int tileY)
        {
            string beside = null;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    UWTile tile = level.GetTile(tileX + dx, tileY + dy);

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    UWObject trigger = tile.ObjectsInTile.FirstOrDefault(obj => obj != null && traps.IsMoveTrigger(obj.ID));

                    if (trigger == null)
                        continue;

                    UWObject trap = trigger.Quantity > 0 && trigger.Quantity < level.Masterlist.Count ? level.Masterlist[trigger.Quantity] : null;
                    string trapText = trap != null ? " to 0x" + trap.ID.ToString("X3") : string.Empty;

                    if (dx == 0 && dy == 0)
                        return "move trigger on the square" + trapText;

                    beside = beside ?? "move trigger beside" + trapText;
                }
            }

            return beside;
        }

        /// <summary>The door on a tile, shut or open, null without one.</summary>
        private static string DoorOn(UWLevel level, int tileX, int tileY)
        {
            UWTile tile = level.GetTile(tileX, tileY);

            if (tile == null || tile.ObjectsInTile == null)
                return null;

            UWObject door = tile.ObjectsInTile.FirstOrDefault(obj => obj != null && UWObjectIds.IsDoor(obj.ID));

            if (door == null)
                return null;

            return UWObjectIds.IsClosedDoor(door.ID) ? "door shut on the square" : "door open on the square";
        }
    }
}
