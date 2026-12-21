using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE'S DOORS (cleanup plan 2, phase D step W9, 2026-12-02): the leaf's motion (UWDoorMotion) and the door
    /// (UWDoorActor), moved out of DoorMover, PortcullisMover and the Unity component UWDoor, on the original's door clock
    /// since W9b (UWDoorActors). Pinned (Pins/doors.txt): the golden door run - a door's and a portcullis' frames step by
    /// step, opened, closed, turned round, blocked at a step, at the first and at the end, turned round before the first,
    /// begun open; the clock at 60 frames a second, when the steps come and the pictures arrive - and every door of both
    /// games as the level build begins it
    /// (open or shut by its id, its lock). The rules with a fake host on level 1: the triggers of a use in both games, the
    /// spike off at an opening from rest, the data following the leaf, the spring-back, the body's blow bursting it open
    /// and the spike taking the blow first. Re-record with --only Doors --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private sealed class FakeDoorHost : IUWDoorHost
        {
            public UWLevel Level { get; set; }

            public UWGameSession Session { get; set; }

            public bool Blocked { get; set; }

            public readonly List<string> Log = new List<string>();

            public void CheckDoorTrap(UWObject pODoor, int piMode, UWTrapRules.Setter peSetter)
            {
                Log.Add("trap " + piMode + " " + peSetter);
            }

            public void FireOpenTrigger(UWObject pODoor, UWTrapRules.Setter peOpener)
            {
                Log.Add("open trigger " + peOpener);
            }

            public bool ClosedDoorBlocked(UWObject pODoor)
            {
                return Blocked;
            }
        }

        private static void fCheckDoors(CheckContext pOContext)
        {
            Check.Group("Doors (phase D step W9: the core's doors, the golden door run, every door's begin pinned, the rules)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            fDoorRun(lONow);

            if (pOContext.Data != null && pOContext.Data.Levels != null)
            {
                fDoorsOf("uw1", pOContext.Data, lONow);
                fCheckDoorActorRules(pOContext.Data);
            }

            if (pOContext.Uw2DataPath != null)
                fDoorsOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lONow);
            else
                Check.Pass("doors: uw2", "no second game here: skipped");

            fComparePins(pOContext, "doors.txt", "doors", lONow, psKey => psKey.Substring(0, psKey.IndexOf(' ')));
        }

        // ------------------------------------------------- The golden door run

        /// <summary>Steps the motion until it rests (or piMaxSteps), and says how it went: the frame after every step, a
        /// shut one marked, the events in order, where it rests.</summary>
        private static string fRunDoorMotion(UWDoorMotion pOMotion, List<string> pOEvents, Func<int, bool> pfBlocked, int piMaxSteps)
        {
            StringBuilder lOFrames = new StringBuilder();
            int liSteps = 0;

            while (pOMotion.IsMoving && liSteps < piMaxSteps)
            {
                int liAt = liSteps;

                pOMotion.Step(() => pfBlocked != null && pfBlocked(liAt));
                lOFrames.Append(pOMotion.State).Append(pOMotion.IsMoving ? "" : pOMotion.IsClosed ? "S" : "R").Append(' ');
                liSteps++;
            }

            string lsText = liSteps + " steps [" + lOFrames.ToString().TrimEnd() + "], open "
                + pOMotion.Open.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                + (pOMotion.IsClosed ? ", closed" : "") + (pOMotion.IsMoving ? ", moving " + pOMotion.FramesLeft : "") + "; "
                + string.Join(",", pOEvents);

            pOEvents.Clear();

            return lsText;
        }

        private static UWDoorMotion fWatchedMotion(UWDoorMotion pOMotion, List<string> pOEvents)
        {
            pOMotion.Started += () => pOEvents.Add("started");
            pOMotion.Shut += () => pOEvents.Add("shut");
            pOMotion.ClosedChanged += () => pOEvents.Add(pOMotion.IsClosed ? "closed" : "open");

            return pOMotion;
        }

        private static void fDoorRun(SortedDictionary<string, string> pONow)
        {
            foreach (bool lbPortcullis in new[] { false, true })
            {
                string lsKind = lbPortcullis ? "motion portcullis " : "motion door ";
                List<string> lOEvents = new List<string>();
                UWDoorMotion lOMotion = fWatchedMotion(lbPortcullis ? new UWDoorMotion(1.8f, UWDoorMotion.PortcullisFrames) : UWDoorMotion.Door(), lOEvents);
                int liFrames = lOMotion.Frames;

                lOMotion.Begin(false);
                pONow[lsKind + "1 begun shut"] = fRunDoorMotion(lOMotion, lOEvents, null, 100);

                lOMotion.Use();
                pONow[lsKind + "2 opened from rest"] = fRunDoorMotion(lOMotion, lOEvents, null, 100);

                lOMotion.Use();
                pONow[lsKind + "3 closed"] = fRunDoorMotion(lOMotion, lOEvents, null, 100);

                // Opened, turned round after 2 steps (changeDoor: the frames it has done), shut.
                lOMotion.Use();
                fRunDoorMotion(lOMotion, lOEvents, null, 2);
                lOMotion.Use();
                pONow[lsKind + "4 turned round while opening"] = fRunDoorMotion(lOMotion, lOEvents, null, 100);

                // Fully open, closing onto something from its 2nd step on: check_door turns it round there.
                lOMotion.Use();
                fRunDoorMotion(lOMotion, lOEvents, null, 100);
                lOMotion.Use();
                pONow[lsKind + "5 blocked at the 2nd step"] = fRunDoorMotion(lOMotion, lOEvents, piStep => piStep >= 1, 100);

                // Blocked at its first step: turned round at once.
                lOMotion.Use();
                pONow[lsKind + "6 blocked at the first step"] = fRunDoorMotion(lOMotion, lOEvents, piStep => piStep == 0, 100);

                // Blocked only at its end (toast_animobj's test): turned round with all its frames.
                lOMotion.Use();
                pONow[lsKind + "7 blocked at the end"] = fRunDoorMotion(lOMotion, lOEvents, piStep => piStep == liFrames, 100);

                // Closed for good, then opened and turned round before its first step: shut at the next step.
                lOMotion.Use();
                fRunDoorMotion(lOMotion, lOEvents, null, 100);
                lOMotion.Use();
                lOMotion.Use();
                pONow[lsKind + "8 turned round before its first step"] = fRunDoorMotion(lOMotion, lOEvents, null, 100);

                UWDoorMotion lOOpen = fWatchedMotion(lbPortcullis ? new UWDoorMotion(1.8f, UWDoorMotion.PortcullisFrames) : UWDoorMotion.Door(), lOEvents);

                lOOpen.Begin(true);
                pONow[lsKind + "9 begun open"] = fRunDoorMotion(lOOpen, lOEvents, null, 100);
            }

            fDoorClockRun(pONow);

            Check.Pass("doors: golden run", "door and portcullis step by step, the clock at 60 frames a second");
        }

        /// <summary>The door clock at 60 frames a second: a door and a portcullis used at the clock's start, the frame
        /// numbers of their steps and of their rest, the picture gliding; the steps run at once; a held clock.</summary>
        private static void fDoorClockRun(SortedDictionary<string, string> pONow)
        {
            UWDoorActors lODoors = new UWDoorActors();
            FakeDoorHost lOHost = new FakeDoorHost { Session = new UWGameSession(UWGameProfiles.Uw1, 1) };
            UWDoorActor lODoor = new UWDoorActor(null, UWDoorMotion.Door(), null, lOHost);
            UWDoorActor lOGrate = new UWDoorActor(null, new UWDoorMotion(1.8f, UWDoorMotion.PortcullisFrames), null, lOHost);

            lODoors.Add(lODoor);
            lODoors.Add(lOGrate);

            foreach (bool lbOpening in new[] { true, false })
            {
                lODoor.Motion.Use();
                lOGrate.Motion.Use();

                StringBuilder lOText = new StringBuilder();
                string lsDoor = lODoor.Motion.State + "";
                string lsGrate = lOGrate.Motion.State + "";

                for (int liFrame = 1; liFrame <= 120; liFrame++)
                {
                    // A 60th of a second in fine ticks (65536 a second) without a rounding: frame n ends at n * 65536 / 60.
                    lODoors.Advance((int)((liFrame * 65536L / 60) - ((liFrame - 1) * 65536L / 60)));

                    string lsDoorNow = lODoor.Motion.State + (lODoor.Motion.IsMoving ? "" : "R");
                    string lsGrateNow = lOGrate.Motion.State + (lOGrate.Motion.IsMoving ? "" : "R");

                    if (lsDoorNow != lsDoor)
                        lOText.Append("d").Append(liFrame).Append('=').Append(lsDoorNow).Append(' ');

                    if (lsGrateNow != lsGrate)
                        lOText.Append("p").Append(liFrame).Append('=').Append(lsGrateNow).Append(' ');

                    lsDoor = lsDoorNow;
                    lsGrate = lsGrateNow;

                    if (liFrame == 22 || liFrame == 60)
                        lOText.Append("shown@").Append(liFrame).Append('=')
                            .Append(lODoor.Motion.Shown.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('/')
                            .Append(lOGrate.Motion.Shown.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
                }

                pONow["clock " + (lbOpening ? "1 opening" : "2 closing")] = lOText.ToString().TrimEnd()
                    + (lODoor.Motion.Shown == lODoor.Motion.Open && lOGrate.Motion.Shown == lOGrate.Motion.Open ? "; pictures arrived" : "; pictures behind");
            }

            fExpectBool("door clock: the door shut and the portcullis down at rest", lODoor.IsClosed && lOGrate.IsClosed, true);

            // A held clock passes no time.
            double ldPhase = lODoors.Phase;

            lODoor.Motion.Use();
            lODoors.Advance(0);
            fExpectBool("door clock: a held clock (no time) steps nothing", lODoors.Phase == ldPhase && lODoor.Motion.State == 0
                && lODoor.Motion.FramesLeft == UWDoorMotion.DoorFrames, true);

            // Run at once (the night, the second game's conversation end): the door opened rests open, the picture there.
            lODoors.RunFrames(8);
            fExpectBool("door clock: eight steps at once rest the opened door open, the picture at its frame",
                !lODoor.Motion.IsMoving && lODoor.Motion.State == UWDoorMotion.DoorFrames && lODoor.Motion.Shown == lODoor.Motion.Full, true);

            lODoor.Motion.Use();
            lODoors.RunFrames(8);
            fExpectBool("door clock: eight steps at once shut a door just closed", lODoor.IsClosed && lODoor.Motion.Shown == 0f, true);

            lODoors.Quiet = true;
            fExpectBool("door clock: quick_time reaches the doors", lODoor.IsQuiet && lOGrate.IsQuiet, true);
            lODoors.Clear();
            fExpectBool("door clock: the level build empties the registry and quick_time", lODoors.All.Count == 0 && !lODoors.Quiet
                && !lODoor.IsQuiet, true);
        }

        // ------------------------------------------------- Every door as the level build begins it

        private static bool fIsDoorObject(UWObject pOObject)
        {
            return pOObject != null && pOObject.ID >= UWWorldCapture.FirstClosedDoorId && pOObject.ID <= UWWorldCapture.LastOpenDoorId;
        }

        private static void fDoorsOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liDoors = 0;
            int liWrongBegin = 0;
            int liDataChanged = 0;
            int liBuildWrong = 0;
            UWGameSession lOSession = new UWGameSession(psGame == "uw2" ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1, 1);

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                FakeDoorHost lOHost = new FakeDoorHost { Level = lOLevel, Session = lOSession };
                UWDoorActors lODoors = new UWDoorActors();
                StringBuilder lOText = new StringBuilder();
                int liLevelDoors = 0;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid || lOTile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (!fIsDoorObject(lOObject))
                                continue;

                            string lsBefore = fDoorWords(lOObject);
                            bool lbOpenById = UWObjectIds.IsOpenDoor(lOObject.ID);
                            UWDoorMotion lOMotion = UWObjectIds.IsPortcullis(lOObject.ID)
                                ? UWDoorMotion.Portcullis() : UWDoorMotion.Door();
                            UWDoorActor lODoor = new UWDoorActor(lOObject, lOMotion, null, lOHost);

                            lODoors.Add(lODoor);

                            if (lODoor.IsClosed == lbOpenById || lODoor.IsMoving || lODoors.Find(lOObject) != lODoor)
                                liWrongBegin++;

                            lOText.Append(liX).Append('/').Append(liY).Append(" 0x").Append(lOObject.ID.ToString("X"))
                                .Append(lODoor.IsClosed ? " shut" : " open").Append(" lock ").Append(lODoor.HasLock ? lODoor.LockId.ToString() : "-")
                                .Append(lODoor.IsLocked ? " locked" : "").Append(lODoor.IsSpiked ? " spiked" : "").Append(';');

                            if (fDoorWords(lOObject) != lsBefore)
                                liDataChanged++;

                            liDoors++;
                            liLevelDoors++;
                        }
                    }
                }

                // THE LEVEL BUILD MAKES THEM (UWDoorActors.BuildFrom, phase G step G-f1c): the same doors in the same order, each
                // found by its object, a portcullis counting its lift in parts of it.
                UWDoorActors lOBuilt = new UWDoorActors();

                if (lOBuilt.BuildFrom(lOLevel, null, lOHost) != lODoors.All.Count)
                    liBuildWrong++;
                else
                    for (int liAt = 0; liAt < lOBuilt.All.Count; liAt++)
                    {
                        UWDoorActor lOMade = lOBuilt.ActorOf(lODoors.All[liAt].Data);

                        if (lOBuilt.All[liAt].Data != lODoors.All[liAt].Data || lOMade != lOBuilt.All[liAt]
                            || lOMade.Motion.Full != (UWObjectIds.IsPortcullis(lOMade.Data.ID) ? 1f : UWDoorMotion.DoorOpenAngle)
                            || lOBuilt.Arrive(lOMade.Data, lOLevel) != lOMade)
                            liBuildWrong++;
                    }

                if (lOText.Length > 0)
                    pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = liLevelDoors + " doors, " + fGoldenHash(lOText.ToString());
            }

            Check.Int("doors: " + psGame + " doors the level build makes otherwise than the walk", liBuildWrong, 0);
            Check.Int("doors: " + psGame + " doors begun against their id, moving or not found again", liWrongBegin, 0);
            Check.Int("doors: " + psGame + " doors whose data the begin changed", liDataChanged, 0);
            Check.Pass("doors: " + psGame, liDoors + " doors begun by the data");
        }

        private static string fDoorWords(UWObject pOObject)
        {
            return pOObject.ID + "," + pOObject.Flags + "," + pOObject.ZPos + "," + pOObject.Quality + "," + pOObject.Owner + ","
                + pOObject.Link;
        }

        // ------------------------------------------------- The rules with a fake host

        private static void fStepDoorToRest(UWDoorActor pODoor)
        {
            for (int liStep = 0; liStep < 100 && pODoor.Motion.IsMoving; liStep++)
                pODoor.Step();
        }

        private static void fCheckDoorActorRules(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels[0];
            UWObject lOPlain = null;
            UWObject lOLocked = null;

            foreach (UWObject lOObject in lOLevel.Masterlist)
            {
                if (lOObject == null || lOObject.ID < 0x140 || lOObject.ID > 0x145 || lOObject.TileX <= 0)
                    continue;

                UWBody lOCandidate = UWBodies.Make(lOObject, pOData.CommonObjectProperties);

                if (lOCandidate.Health.IsIndestructible || lOObject.Quality < 2)
                    continue;

                UWLockState lOLock = new UWLockState();

                lOLock.EnsureResolved(lOObject, lOLevel.Masterlist);

                if (lOPlain == null && !lOLock.HasLock)
                    lOPlain = lOObject;

                if (lOLocked == null && lOLock.HasLock)
                    lOLocked = lOObject;
            }

            if (lOPlain == null || lOLocked == null)
            {
                fFail("doors", "level 1 has no breakable shut door without a lock, or none with one");

                return;
            }

            // The first game: the use, the an_open trigger, the spike off, the data following the leaf.
            FakeDoorHost lOHost = new FakeDoorHost { Level = lOLevel, Session = new UWGameSession(UWGameProfiles.Uw1, 1) };
            int liShutZ = lOPlain.ZPos;
            int liShutId = lOPlain.ID;

            lOPlain.Owner = (ushort)(lOPlain.Owner | 1);

            UWDoorActor lODoor = new UWDoorActor(lOPlain, UWDoorMotion.Door(), UWBodies.Make(lOPlain, pOData.CommonObjectProperties), lOHost);

            lODoor.Toggle(UWTrapRules.Setter.Player);
            fExpectBool("door: uw1 opened from rest - the an_open trigger by the opener, no door trap, the spike off",
                string.Join("|", lOHost.Log) == "open trigger Player" && !lODoor.IsSpiked && !lODoor.IsClosed && lODoor.IsMoving, true);
            fExpectBool("door: the data opens with the first step of the swing (id + 8, 24 higher)",
                lOPlain.ID == liShutId + 8 && lOPlain.ZPos == liShutZ + 24, true);

            fStepDoorToRest(lODoor);
            lOHost.Log.Clear();
            lODoor.Close();
            fExpectBool("door: uw1 closing sets off nothing", lOHost.Log.Count == 0 && lODoor.IsHeadingClosed && !lODoor.IsClosed, true);

            lOHost.Blocked = true;
            fStepDoorToRest(lODoor);
            fExpectBool("door: something in the doorway sends the closing leaf back open, the data stays open",
                !lODoor.IsClosed && !lODoor.IsMoving && lODoor.Motion.Open == lODoor.Motion.Full && lOPlain.ID == liShutId + 8, true);

            lOHost.Blocked = false;
            lODoor.Close();
            fStepDoorToRest(lODoor);
            fExpectBool("door: shut, the data shut again (its id, its height)",
                lODoor.IsClosed && lOPlain.ID == liShutId && lOPlain.ZPos == liShutZ, true);

            lOHost.Log.Clear();
            lODoor.Close();
            fExpectBool("door: CloseDoor on a shut door does nothing", lOHost.Log.Count == 0 && !lODoor.IsMoving, true);

            // The second game: the door trap by the way the leaf goes, a turn-round by a thing, no an_open trigger.
            FakeDoorHost lOHost2 = new FakeDoorHost { Level = lOLevel, Session = new UWGameSession(UWGameProfiles.Uw2, 1) };
            UWDoorActor lODoor2 = new UWDoorActor(lOPlain, UWDoorMotion.Door(), null, lOHost2);

            lODoor2.Toggle(UWTrapRules.Setter.Player);
            lODoor2.Toggle(UWTrapRules.Setter.Player);
            fExpectBool("door: uw2 opening sets off mode 8 by the opener, turned round mode 9 by a thing",
                string.Join("|", lOHost2.Log) == "trap 8 Player|trap 9 Thing", true);
            fStepDoorToRest(lODoor2);

            // The spike takes the blow first.
            UWBody lOBody = UWBodies.Make(lOPlain, pOData.CommonObjectProperties);
            UWDoorActor lOSpiked = new UWDoorActor(lOPlain, UWDoorMotion.Door(), lOBody, lOHost);

            lOPlain.Owner = 63;

            int liHealth = lOBody.Health.CurrentHealth;

            lOBody.ApplyDamage(8, UWDamageTypes.Physical, 7);
            fExpectBool("door: a blow on a spiked shut door wears the spike, the door keeps its hit points",
                lOSpiked.IsSpiked && UWObjectMechanics.GetDoorSpikeStrength(lOPlain) < 31 && lOBody.Health.CurrentHealth == liHealth, true);

            // The body broken: a shut door bursts open, the lock goes.
            UWBody lOLockedBody = UWBodies.Make(lOLocked, pOData.CommonObjectProperties);
            UWDoorActor lOBroken = new UWDoorActor(lOLocked, UWDoorMotion.Door(), lOLockedBody, lOHost);
            bool lbWasShut = lOBroken.IsClosed;

            lOLocked.Owner = (ushort)(lOLocked.Owner & 0xFFFE);
            lOLockedBody.ApplyDamage(500, UWDamageTypes.Physical, 7);
            fExpectBool("door: broken, a shut door bursts open and loses its lock, a broken door still takes blows",
                lbWasShut && !lOBroken.IsClosed && !lOBroken.HasLock && lOLockedBody.TakesBlows, true);
        }
    }
}
