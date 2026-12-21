using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE TRAVEL, THE TRAPS AND THE SCHEDULES ON THE SESSION (cleanup plan 2, phase G step G-f4b, 2026-12-20): a new
    /// character of the first game changes level at once over the session's travel seat (UWSessionTravelSeat) with no
    /// picture - built, placed on the arrival tile, carrying as many things - and back; a teleport trap of the real level
    /// fired through the session's trap host (UWSessionTraps) asks for a faded move, which the next frame starts and the
    /// view's black, stepped by hand, carries out with the clock held only meanwhile. The second game's schedules run over
    /// the session's host (UWSessionScheduleHost). The scene is the world check's log (WorldSceneLog): no pictures.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSessionTravel(CheckContext pOContext)
        {
            Check.Group("Session travel (G-f4b: the travel seat, the trap hosts and the schedules on the session; G-f4c-1: the "
                + "sequence, the night and the seats without a scene)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                fCheckSequence();

                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fCheckTravelUw1(pOContext.DataPath);
                    fCheckNightUw1(pOContext.DataPath);
                }
                else
                    Check.Pass("session travel: the first game", "no data here: skipped");

                if (pOContext.Uw2DataPath != null)
                    fCheckSchedulesUw2(pOContext.Uw2DataPath);
                else
                    Check.Pass("session travel: the second game's schedules", "no second game here: skipped");
            }
            finally
            {
                UWClockHolds.Release(UWClockHolds.TravelHold);
                UWClockHolds.Release(UWClockHolds.NightHold);
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The session's sequence (G-f4c-1, D180 (a)): playing until ended, its continuation once, the presenter told
        /// first; a sequence asked while one plays takes its place and the one before is forgotten.</summary>
        private static void fCheckSequence()
        {
            UWSessionSequence lOSequence = new UWSessionSequence();
            List<string> lOSeen = new List<string>();

            lOSequence.Ended += piSerial => lOSeen.Add("ended " + piSerial);

            int liFirst = lOSequence.Play(0x102, () => lOSeen.Add("first's then"));

            lOSeen.Add("playing " + lOSequence.IsPlaying + " " + lOSequence.Cutscene);

            int liSecond = lOSequence.Play(0x103, () => lOSeen.Add("second's then"));

            lOSequence.End();
            lOSequence.End();
            lOSeen.Add("playing " + lOSequence.IsPlaying + " serials " + liFirst + "," + liSecond);

            Check.Str("session travel: the session's sequence plays until ended, the presenter told before the continuation, once; "
                + "a second takes the first's place", string.Join(" | ", lOSeen),
                "playing True 258 | ended 2 | second's then | playing False serials 1,2");
        }

        /// <summary>A night on the ground without a scene (G-f4c-1): the session's seat and lines, silent; the night runs.</summary>
        private static void fCheckNightUw1(string psData)
        {
            DataImport lOData = new DataImport(psData, null, null, UWGameProfiles.Uw1);
            UWGameSession lOSession = lOData.Session;

            UWGameSession.MakeCurrent(lOSession);
            lOSession.ReplacePlayer(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter { Name = "Night" })));
            UWSessionStart.StartFirstGame(lOSession, lOData, true, 0, null);

            bool lbSlept = UWSessionSleep.Night(lOSession, null, false, false, false);

            Check.Str("session travel: uw1 a night on the ground without a scene runs on the session's seat",
                (lOSession.World.Scene == null) + " " + (lOSession.World.SleepSeat is UWSessionSleepSeat) + " " + lbSlept, "True True True");
        }

        private static void fCheckTravelUw1(string psData)
        {
            DataImport lOData = new DataImport(psData, null, null, UWGameProfiles.Uw1);
            UWGameSession lOSession = lOData.Session;

            UWGameSession.MakeCurrent(lOSession);
            lOSession.ReplacePlayer(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter { Name = "Travel" })));
            UWSessionStart.StartFirstGame(lOSession, lOData, true, 0, null);
            lOSession.World.Scene = new WorldSceneLog();

            UWTilePos lOStart = fPlayerTile(lOSession);

            // Something to carry: a weapon lying on level 1 handed to him (the backpack).
            UWObject lOWeapon = fFirstLying(lOSession.World.CurrentLevel, piId => piId < 0x40);

            if (lOWeapon != null && lOSession.PlayerState.Inventory != null)
                lOSession.PlayerState.Inventory.GiveToPlayer(lOWeapon, true);

            int liCarried = lOSession.World.CarriedObjectCount();
            int liRoots = lOSession.PlayerState.Inventory != null ? lOSession.PlayerState.Inventory.CarriedRoots().Count : -1;

            // The stairs of level 1 to level 2 (35/20), at once.
            bool lbMoved = lOSession.World.LevelWorld.Travel(UWTravelTarget.Now(2, 35, 20));
            UWTilePos lOThere = fPlayerTile(lOSession);

            Check.Str("session travel: uw1 a move at once to level 2 without a picture: moved, level, built",
                lbMoved + " " + (lOSession.World.LevelIndex + 1) + " " + lOSession.World.IsLevelBuilt, "True 2 True");
            Check.Bool("session travel: uw1 the player stands on the arrival tile (35/20, or the nearest with room) of level 2",
                Math.Abs(lOThere.X - 35) <= 4 && Math.Abs(lOThere.Y - 20) <= 4
                && lOSession.World.CurrentLevel.GetTile(lOThere.X, lOThere.Y).TileType != UWTile.TileTypeEnum.solid, true);
            Check.Str("session travel: uw1 he carries as many things (roots, objects with contents)",
                (lOSession.PlayerState.Inventory != null ? lOSession.PlayerState.Inventory.CarriedRoots().Count : -1) + " "
                + lOSession.World.CarriedObjectCount(), liRoots + " " + liCarried);

            lOSession.World.LevelWorld.Travel(UWTravelTarget.Now(1, lOStart.X, lOStart.Y));

            Check.Str("session travel: uw1 and back to level 1 on his start tile",
                (lOSession.World.LevelIndex + 1) + " " + fPlayerTile(lOSession).X + "/" + fPlayerTile(lOSession).Y,
                "1 " + lOStart.X + "/" + lOStart.Y);

            // A teleport of the real data (the first level that has one behind a move trigger), set off by the player
            // through the session's host on its level.
            UWObject lOTrap = null;
            UWObject lOTrigger = null;
            int liTrapLevel = -1;

            for (int liLevel = 0; liLevel < lOData.Levels.Count && lOTrap == null; liLevel++)
            {
                List<UWObject> lOList = lOData.Levels[liLevel] != null ? lOData.Levels[liLevel].Masterlist : null;

                for (int i = 0; lOList != null && i < lOList.Count && lOTrap == null; i++)
                {
                    UWObject lOObject = lOList[i];
                    UWObject lOLinked = lOObject != null && lOSession.Game.Traps.IsMoveTrigger(lOObject.ID) && lOObject.Link != 0
                        && lOObject.Link < lOList.Count ? lOList[lOObject.Link] : null;

                    if (lOLinked != null && lOLinked.ID == UWTrapRules.TeleportTrapId && fIsLying(lOData.Levels[liLevel], lOObject))
                    {
                        lOTrigger = lOObject;
                        lOTrap = lOLinked;
                        liTrapLevel = liLevel;
                    }
                }
            }

            if (lOTrap == null)
            {
                Check.Pass("session travel: uw1 a teleport trap", "none found: skipped");

                return;
            }

            int liTargetLevel = lOTrap.ZPos == 0 ? liTrapLevel : lOTrap.ZPos - 1;

            if (liTrapLevel != lOSession.World.LevelIndex)
                lOSession.World.LevelWorld.Travel(UWTravelTarget.Now(liTrapLevel + 1, lOTrigger.TileX, lOTrigger.TileY));

            IUWTrapHost lIHost = lOSession.World.Traps.ThroughChannel();
            bool lbFired = lOSession.Game.Traps.FireMoveTrigger(lOTrigger, lIHost);

            Check.Str("session travel: uw1 a teleport trap fired through the session's host asks for a faded move",
                lbFired + " " + lOSession.Travel.HasPending, "True True");

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            bool lbStarted = lOSession.StepNewPlayerPos();
            bool lbHeld = UWClockHolds.IsHeldBy(UWClockHolds.TravelHold);
            int liSteps = 0;

            while ((lOSession.Black.IsBusy || UWClockHolds.IsHeldBy(UWClockHolds.TravelHold)) && liSteps < 400)
            {
                lOSession.Black.Step(0.05);
                liSteps++;
            }

            UWTilePos lOArrived = fPlayerTile(lOSession);

            Check.Str("session travel: uw1 the next frame starts it, the clock held through the black, released at its end",
                lbStarted + " " + lbHeld + " " + UWClockHolds.IsHeldBy(UWClockHolds.TravelHold) + " " + lOSession.Travel.HasPending,
                "True True False False");
            Check.Bool("session travel: uw1 the teleport of level " + (liTrapLevel + 1) + " puts him at the trap's tile ("
                + lOTrap.Quality + "/" + lOTrap.Owner + ", or the nearest with room) on level " + (liTargetLevel + 1) + ": "
                + (lOSession.World.LevelIndex + 1) + " " + lOArrived.X + "/" + lOArrived.Y,
                lOSession.World.LevelIndex == liTargetLevel && Math.Abs(lOArrived.X - lOTrap.Quality) <= 4 && Math.Abs(lOArrived.Y - lOTrap.Owner) <= 4, true);

            lOSession.World.Scene = null;

            int liBefore = lOSession.World.LevelIndex;
            bool lbHosts = lOSession.World.Traps.Hosts != null && lOSession.World.Traps.IntoScroll(UWTrapRules.Setter.Player) != null;
            bool lbMovedUnseated = lOSession.World.LevelWorld.Travel(UWTravelTarget.Now(2, 35, 20));

            Check.Str("session travel: uw1 without a scene the session makes its trap hosts (silent lines) and carries a move "
                + "out (G-f4c-1)", lbHosts + " " + lbMovedUnseated + " level " + (lOSession.World.LevelIndex + 1),
                "True True level 2");

            lOSession.World.LevelWorld.Travel(UWTravelTarget.Now(liBefore + 1, 35, 20));
        }

        private static void fCheckSchedulesUw2(string psData)
        {
            DataImport lOData = new DataImport(psData, null, null, UWGameProfiles.Uw2);
            UWGameSession lOSession = lOData.Session;

            UWGameSession.MakeCurrent(lOSession);
            UWSaveCodec.StartNewCharacterUw2(lOSession, new UWPlayerData.NewCharacter { Name = "Schedules" });
            UWSessionStart.StartSecondGame(lOSession, lOData, null, out bool _);

            UWSessionScheduleHost lOHost = UWSessionScheduleHost.For(lOSession);
            UWScheduleBookUw2 lOBook = UWScheduleBookUw2.Of(lOSession);

            Check.Str("session travel: uw2 the session's schedule host: made, its level, its trap host without a scene too "
                + "(G-f4c-1)", (lOHost != null) + " " + (lOHost != null ? lOHost.LevelNumber : -1) + " " + (lOHost != null && lOHost.Traps != null),
                "True " + (lOSession.World.LevelIndex + 1) + " True");

            if (lOBook == null || lOHost == null)
            {
                Check.Pass("session travel: uw2 the schedules", "no schedule file: skipped");

                return;
            }

            lOSession.World.Scene = new WorldSceneLog();

            Check.Int("session travel: uw2 every schedule runs over the session's host (Sched_SetAllClocks, no error)",
                UWScheduleRulesUw2.SetAllClocks(lOBook, UWSessionScheduleHost.For(lOSession)), 0);
            Check.Bool("session travel: uw2 with a scene the schedules' trap host is the session's, by nobody",
                UWSessionScheduleHost.For(lOSession).Traps is UWSessionTrapHost && UWSessionScheduleHost.For(lOSession).Traps.Firing.ByThing, true);

            lOSession.World.Scene = null;

            Check.Bool("session travel: uw2 no host in the first game", UWSessionScheduleHost.For(new UWGameSession(UWGameProfiles.Uw1, 1)) == null, true);
        }

        /// <summary>The first object lying on a tile of the level whose id passes the test.</summary>
        private static UWObject fFirstLying(UWLevel pOLevel, Func<int, bool> pfId)
        {
            for (int liY = 0; pOLevel != null && liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = pOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject lOObject in lOTile.ObjectsInTile)
                    {
                        if (lOObject != null && pfId(lOObject.ID))
                            return lOObject;
                    }
                }
            }

            return null;
        }

        /// <summary>Whether the object lies in its tile's list (not in a container or a chain).</summary>
        private static bool fIsLying(UWLevel pOLevel, UWObject pOObject)
        {
            UWTile lOTile = pOLevel.GetTile(pOObject.TileX, pOObject.TileY);

            return lOTile != null && lOTile.ObjectsInTile != null && lOTile.ObjectsInTile.Contains(pOObject);
        }

        private static UWTilePos fPlayerTile(UWGameSession pOSession)
        {
            UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

            return lOMotion != null ? new UWTilePos((lOMotion.Params.X >> 8) & 0x3F, (lOMotion.Params.Y >> 8) & 0x3F) : new UWTilePos(-1, -1);
        }
    }
}
