using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHERE EVERY SHIPPED TELEPORT TRAP LEADS, PINNED (cleanup plan 2 phase E2, E8-0, 2026-12-11; the safety net before
    /// the level travel of both games becomes one): every teleport trap (0x181) of every level that something links to,
    /// with its decoded target (the first game's level, tile; the second game's with the fall, the heading and the automap
    /// bit, UWTeleportUw2.Decode) and what the arrival search answers on the shipped data of the target's level - the
    /// strict pass of find_good_x_and_y (UWArrivalRules.FindGoodXAndY with can_place for the adventurer), which is
    /// do_teleport's own test on the same level and new_player_pos's first pass on another. The clearing pass is not run
    /// (it removes things). A door on the requested square is named: the second game's arrival on level 1 opens it before
    /// the search (do_level_hacks, gruesome_door_hack; E8 candidate 3). Kept in Pins/teleports.txt.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckTeleportPins(CheckContext pOContext)
        {
            Check.Group("Teleports (every shipped teleport trap with its target and the arrival search's answer)");

            if (pOContext.Data == null)
            {
                Check.Fail("teleports: data", "not loaded");

                return;
            }

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            int liFirst = fTeleportsOfGame("uw1", pOContext.Data, false, lONow);

            fExpectBool("teleports: the first game's levels hold teleport traps", liFirst > 0, true);

            if (pOContext.Uw2DataPath != null)
            {
                int liSecond = fTeleportsOfGame("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), true, lONow);

                fExpectBool("teleports: the second game's levels hold teleport traps", liSecond > 0, true);
            }

            fComparePins(pOContext, "teleports.txt", "teleports", lONow, psKey => psKey.Substring(0, 7));
        }

        /// <summary>One game's traps into pONow; returns how many.</summary>
        private static int fTeleportsOfGame(string psGame, DataImport pOData, bool pbUw2, SortedDictionary<string, string> pONow)
        {
            Dictionary<int, UWMotionCore> lOCores = new Dictionary<int, UWMotionCore>();
            int liCount = 0;
            int liSameLevelRefused = 0;
            int liDoorSquares = 0;
            int liTriggerArrivals = 0;
            IUWTrapVariant lITraps = (pbUw2 ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1).Traps;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.Masterlist == null)
                    continue;

                HashSet<int> lOLinked = fLinkedSlots(lOLevel);

                for (int liAt = 1; liAt < lOLevel.Masterlist.Count; liAt++)
                {
                    UWObject lOTrap = lOLevel.Masterlist[liAt];

                    if (lOTrap == null || lOTrap.ID != UWTeleportUw2.TrapId || !lOLinked.Contains(liAt))
                        continue;

                    UWTravelTarget lOTarget = pbUw2
                        ? UWTeleportUw2.Decode(lOTrap)
                        : new UWTravelTarget { Level = lOTrap.ZPos, TileX = lOTrap.Quality, TileY = lOTrap.Owner };
                    int liTo = UWTeleportUw2.LevelOf(lOTarget, liLevel + 1);
                    bool lbSame = liTo == liLevel + 1;
                    string lsText = "to L" + liTo.ToString("00") + " " + lOTarget.TileX + "/" + lOTarget.TileY
                        + (lbSame ? " same level" : string.Empty)
                        + (lOTarget.Falls ? " falls" : string.Empty)
                        + (lOTarget.HasHeading ? " heading 0x" + lOTarget.Heading.ToString("X4") : string.Empty)
                        + (lOTarget.AutomapOff ? " map off" : string.Empty);
                    UWLevel lOThere = liTo >= 1 && liTo <= pOData.Levels.Count ? pOData.Levels[liTo - 1] : null;

                    if (lOThere == null)
                        lsText += " | no such level";
                    else if (lOTarget.TileX == UWArrivalRules.NoSearchCoordinate || lOTarget.TileY == UWArrivalRules.NoSearchCoordinate)
                        lsText += " | no search";
                    else
                    {
                        if (!lOCores.TryGetValue(liTo, out UWMotionCore lOCore))
                        {
                            lOCore = new UWMotionCore(new LevelMotionWorld(lOThere, pOData.Terrain, 1), pOData.CommonObjectProperties);
                            lOCores[liTo] = lOCore;
                        }

                        bool lbFound = UWArrivalRules.FindGoodXAndY(lOTarget.TileX, lOTarget.TileY,
                            (piX, piY) =>
                            {
                                UWTile lOTile = lOThere.GetTile(piX, piY);

                                return lOTile != null ? lOTile.TileType : UWTile.TileTypeEnum.solid;
                            },
                            (piX, piY) => UWArrivalRules.AdventurerFits(lOCore, lOThere.GetTile(piX, piY), piX, piY),
                            null, out int liX, out int liY);

                        lsText += lbFound ? " | strict " + liX + "/" + liY : " | strict none";

                        // A move trigger where the player arrives (E8d candidate 2): the first game's lockout of 192 ticks
                        // kept a way back from firing at once; the original has none.
                        string lsTrigger = lbFound ? fMoveTriggerNear(lOThere, lITraps, liX, liY) : null;

                        if (lsTrigger != null)
                        {
                            lsText += " | " + lsTrigger;
                            liTriggerArrivals++;
                        }

                        if (!lbFound && lbSame)
                            liSameLevelRefused++;

                        string lsDoor = fDoorOn(lOThere, lOTarget.TileX, lOTarget.TileY);

                        if (lsDoor != null)
                        {
                            lsText += " | " + lsDoor;
                            liDoorSquares++;
                        }
                    }

                    pONow[psGame + " L" + (liLevel + 1).ToString("00") + " #" + liAt.ToString("0000")] = lsText;
                    liCount++;
                }
            }

            pONow["~ " + psGame + " teleport traps"] = liCount.ToString();
            pONow["~ " + psGame + " same-level requests the shipped data refuses"] = liSameLevelRefused.ToString();
            pONow["~ " + psGame + " targets on a door's square"] = liDoorSquares.ToString();
            pONow["~ " + psGame + " arrivals with a move trigger on or beside the square"] = liTriggerArrivals.ToString();

            return liCount;
        }

        /// <summary>The slots something in use links to: the next of a chain and the special link of a thing without a
        /// quantity (a trigger's trap, a trap's next). A free static slot's stale record links to nothing.</summary>
        private static HashSet<int> fLinkedSlots(UWLevel pOLevel)
        {
            HashSet<int> lOLinked = new HashSet<int>();

            for (int liAt = 1; liAt < pOLevel.Masterlist.Count; liAt++)
            {
                UWObject lOThing = pOLevel.Masterlist[liAt];

                if (lOThing == null || pOLevel.IsStaticSlotFree(liAt))
                    continue;

                if (lOThing.Link != 0)
                    lOLinked.Add(lOThing.Link);

                // A trigger's and a trap's special link is read raw: their quantity flag is not reliably off in the data
                // (UWTrapRules, the chain's jumps).
                bool lbTrapOrTrigger = lOThing.ID >= 0x180 && lOThing.ID < 0x1C0;

                if ((lbTrapOrTrigger || !lOThing.HasQuantity) && lOThing.Quantity != 0)
                    lOLinked.Add(lOThing.Quantity);
            }

            return lOLinked;
        }

        /// <summary>A move trigger on the arrival square ("move trigger on the square", with its trap's kind) or on one of its
        /// eight neighbours ("move trigger beside"), null without one.</summary>
        private static string fMoveTriggerNear(UWLevel pOLevel, IUWTrapVariant pITraps, int piTileX, int piTileY)
        {
            string lsBeside = null;

            for (int liDy = -1; liDy <= 1; liDy++)
            {
                for (int liDx = -1; liDx <= 1; liDx++)
                {
                    UWTile lOTile = pOLevel.GetTile(piTileX + liDx, piTileY + liDy);

                    if (lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    UWObject lOTrigger = lOTile.ObjectsInTile.FirstOrDefault(pOThing => pOThing != null && pITraps.IsMoveTrigger(pOThing.ID));

                    if (lOTrigger == null)
                        continue;

                    UWObject lOTrap = lOTrigger.Quantity > 0 && lOTrigger.Quantity < pOLevel.Masterlist.Count ? pOLevel.Masterlist[lOTrigger.Quantity] : null;
                    string lsTrap = lOTrap != null ? " to 0x" + lOTrap.ID.ToString("X3") : string.Empty;

                    if (liDx == 0 && liDy == 0)
                        return "move trigger on the square" + lsTrap;

                    lsBeside = lsBeside ?? "move trigger beside" + lsTrap;
                }
            }

            return lsBeside;
        }

        /// <summary>The door on a tile, shut or open, null without one.</summary>
        private static string fDoorOn(UWLevel pOLevel, int piTileX, int piTileY)
        {
            UWTile lOTile = pOLevel.GetTile(piTileX, piTileY);

            if (lOTile == null || lOTile.ObjectsInTile == null)
                return null;

            UWObject lODoor = lOTile.ObjectsInTile.FirstOrDefault(pOThing => pOThing != null && UWObjectIds.IsDoor(pOThing.ID));

            if (lODoor == null)
                return null;

            return UWObjectIds.IsClosedDoor(lODoor.ID) ? "door shut on the square" : "door open on the square";
        }
    }
}
