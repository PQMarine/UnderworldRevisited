using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE'S DOORS: the leaf's motion (UWDoorMotion) and the door
    /// (UWDoorActor), on the original's door clock (UWDoorActors). Pinned (Pins/doors.txt): the golden door run - a door's and a portcullis' frames step by
    /// step, opened, closed, turned round, blocked at a step, at the first and at the end, turned round before the first,
    /// begun open; the clock at 60 frames a second, when the steps come and the pictures arrive - and every door of both
    /// games as the level build begins it
    /// (open or shut by its id, its lock). The rules with a fake host on level 1: the triggers of a use in both games, the
    /// spike off at an opening from rest, the data following the leaf, the spring-back, the body's blow bursting it open
    /// and the spike taking the blow first. Re-record with --only Doors --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class FakeDoorHost : IUWDoorHost
        {
            public UWLevel Level { get; set; }

            public UWGameSession Session { get; set; }

            public bool Blocked { get; set; }

            public readonly List<string> Log = new List<string>();

            public void CheckDoorTrap(UWObject door, int mode, UWTrapRules.Setter setter)
            {
                Log.Add("trap " + mode + " " + setter);
            }

            public void FireOpenTrigger(UWObject door, UWTrapRules.Setter opener)
            {
                Log.Add("open trigger " + opener);
            }

            public bool ClosedDoorBlocked(UWObject door)
            {
                return Blocked;
            }
        }

        private void CheckDoors(CheckContext context)
        {
            Check.Group("Doors (phase D step W9: the core's doors, the golden door run, every door's begin pinned, the rules)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            DoorRun(now);

            if (context.Data != null && context.Data.Session.World.Levels != null)
            {
                DoorsOf("uw1", context.Data, now);
                CheckDoorActorRules(context.Data);
            }

            if (context.Uw2DataPath != null)
                DoorsOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), now);
            else
                Check.Pass("doors: uw2", "no second game here: skipped");

            ComparePins(context, "doors.txt", "doors", now, key => key.Substring(0, key.IndexOf(' ')));
        }

        // ------------------------------------------------- The golden door run

        /// <summary>Steps the motion until it rests (or maxSteps), and says how it went: the frame after every step, a
        /// shut one marked, the events in order, where it rests.</summary>
        private static string RunDoorMotion(UWDoorMotion motion, List<string> events, Func<int, bool> blocked, int maxSteps)
        {
            StringBuilder frames = new StringBuilder();
            int steps = 0;

            while (motion.IsMoving && steps < maxSteps)
            {
                int at = steps;

                motion.Step(() => blocked != null && blocked(at));
                frames.Append(motion.State).Append(motion.IsMoving ? "" : motion.IsClosed ? "S" : "R").Append(' ');
                steps++;
            }

            string text = steps + " steps [" + frames.ToString().TrimEnd() + "], open "
                + motion.Open.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                + (motion.IsClosed ? ", closed" : "") + (motion.IsMoving ? ", moving " + motion.FramesLeft : "") + "; "
                + string.Join(",", events);

            events.Clear();

            return text;
        }

        private static UWDoorMotion WatchedMotion(UWDoorMotion motion, List<string> events)
        {
            motion.Started += () => events.Add("started");
            motion.Shut += () => events.Add("shut");
            motion.ClosedChanged += () => events.Add(motion.IsClosed ? "closed" : "open");

            return motion;
        }

        private static void DoorRun(SortedDictionary<string, string> now)
        {
            foreach (bool portcullis in new[] { false, true })
            {
                string kind = portcullis ? "motion portcullis " : "motion door ";
                List<string> events = new List<string>();
                UWDoorMotion motion = WatchedMotion(portcullis ? new UWDoorMotion(1.8f, UWDoorMotion.PortcullisFrames) : UWDoorMotion.Door(), events);
                int frames = motion.Frames;

                motion.Begin(false);
                now[kind + "1 begun shut"] = RunDoorMotion(motion, events, null, 100);

                motion.Use();
                now[kind + "2 opened from rest"] = RunDoorMotion(motion, events, null, 100);

                motion.Use();
                now[kind + "3 closed"] = RunDoorMotion(motion, events, null, 100);

                // Opened, turned round after 2 steps (changeDoor: the frames it has done), shut.
                motion.Use();
                RunDoorMotion(motion, events, null, 2);
                motion.Use();
                now[kind + "4 turned round while opening"] = RunDoorMotion(motion, events, null, 100);

                // Fully open, closing onto something from its 2nd step on: check_door turns it round there.
                motion.Use();
                RunDoorMotion(motion, events, null, 100);
                motion.Use();
                now[kind + "5 blocked at the 2nd step"] = RunDoorMotion(motion, events, step => step >= 1, 100);

                // Blocked at its first step: turned round at once.
                motion.Use();
                now[kind + "6 blocked at the first step"] = RunDoorMotion(motion, events, step => step == 0, 100);

                // Blocked only at its end (toast_animobj's test): turned round with all its frames.
                motion.Use();
                now[kind + "7 blocked at the end"] = RunDoorMotion(motion, events, step => step == frames, 100);

                // Closed for good, then opened and turned round before its first step: shut at the next step.
                motion.Use();
                RunDoorMotion(motion, events, null, 100);
                motion.Use();
                motion.Use();
                now[kind + "8 turned round before its first step"] = RunDoorMotion(motion, events, null, 100);

                UWDoorMotion open = WatchedMotion(portcullis ? new UWDoorMotion(1.8f, UWDoorMotion.PortcullisFrames) : UWDoorMotion.Door(), events);

                open.Begin(true);
                now[kind + "9 begun open"] = RunDoorMotion(open, events, null, 100);
            }

            DoorClockRun(now);

            Check.Pass("doors: golden run", "door and portcullis step by step, the clock at 60 frames a second");
        }

        /// <summary>The door clock at 60 frames a second: a door and a portcullis used at the clock's start, the frame
        /// numbers of their steps and of their rest, the picture gliding; the steps run at once; a held clock.</summary>
        private static void DoorClockRun(SortedDictionary<string, string> now)
        {
            UWDoorActors doors = new UWDoorActors();
            FakeDoorHost host = new FakeDoorHost { Session = new UWGameSession(UWGameProfiles.Uw1, 1) };
            UWDoorActor door = new UWDoorActor(null, UWDoorMotion.Door(), null, host);
            UWDoorActor grate = new UWDoorActor(null, new UWDoorMotion(1.8f, UWDoorMotion.PortcullisFrames), null, host);

            doors.Add(door);
            doors.Add(grate);

            foreach (bool opening in new[] { true, false })
            {
                door.Motion.Use();
                grate.Motion.Use();

                StringBuilder text = new StringBuilder();
                string doorBefore = door.Motion.State + "";
                string grateBefore = grate.Motion.State + "";

                for (int frame = 1; frame <= 120; frame++)
                {
                    // A 60th of a second in fine ticks (65536 a second) without a rounding: frame n ends at n * 65536 / 60.
                    doors.Advance((int)((frame * 65536L / 60) - ((frame - 1) * 65536L / 60)));

                    string doorNow = door.Motion.State + (door.Motion.IsMoving ? "" : "R");
                    string grateNow = grate.Motion.State + (grate.Motion.IsMoving ? "" : "R");

                    if (doorNow != doorBefore)
                        text.Append("d").Append(frame).Append('=').Append(doorNow).Append(' ');

                    if (grateNow != grateBefore)
                        text.Append("p").Append(frame).Append('=').Append(grateNow).Append(' ');

                    doorBefore = doorNow;
                    grateBefore = grateNow;

                    if (frame == 22 || frame == 60)
                        text.Append("shown@").Append(frame).Append('=')
                            .Append(door.Motion.Shown.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('/')
                            .Append(grate.Motion.Shown.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
                }

                now["clock " + (opening ? "1 opening" : "2 closing")] = text.ToString().TrimEnd()
                    + (door.Motion.Shown == door.Motion.Open && grate.Motion.Shown == grate.Motion.Open ? "; pictures arrived" : "; pictures behind");
            }

            ExpectBool("door clock: the door shut and the portcullis down at rest", door.IsClosed && grate.IsClosed, true);

            // A held clock passes no time.
            double phase = doors.Phase;

            door.Motion.Use();
            doors.Advance(0);
            ExpectBool("door clock: a held clock (no time) steps nothing", doors.Phase == phase && door.Motion.State == 0
                && door.Motion.FramesLeft == UWDoorMotion.DoorFrames, true);

            // Run at once (the night, the second game's conversation end): the door opened rests open, the picture there.
            doors.RunFrames(8);
            ExpectBool("door clock: eight steps at once rest the opened door open, the picture at its frame",
                !door.Motion.IsMoving && door.Motion.State == UWDoorMotion.DoorFrames && door.Motion.Shown == door.Motion.Full, true);

            door.Motion.Use();
            doors.RunFrames(8);
            ExpectBool("door clock: eight steps at once shut a door just closed", door.IsClosed && door.Motion.Shown == 0f, true);

            doors.Quiet = true;
            ExpectBool("door clock: quick_time reaches the doors", door.IsQuiet && grate.IsQuiet, true);
            doors.Clear();
            ExpectBool("door clock: the level build empties the registry and quick_time", doors.All.Count == 0 && !doors.Quiet
                && !door.IsQuiet, true);
        }

        // ------------------------------------------------- Every door as the level build begins it

        private static bool IsDoorObject(UWObject obj)
        {
            return obj != null && obj.ID >= UWObjectIds.FirstClosedDoor && obj.ID <= UWObjectIds.LastOpenDoor;
        }

        private static void DoorsOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int doorCount = 0;
            int wrongBegin = 0;
            int dataChanged = 0;
            int buildWrong = 0;
            UWGameSession session = new UWGameSession(game == "uw2" ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1, 1);

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                FakeDoorHost host = new FakeDoorHost { Level = level, Session = session };
                UWDoorActors doors = new UWDoorActors();
                StringBuilder text = new StringBuilder();
                int levelDoors = 0;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid || tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (!IsDoorObject(obj))
                                continue;

                            string before = DoorWords(obj);
                            bool openById = UWObjectIds.IsOpenDoor(obj.ID);
                            UWDoorMotion motion = UWObjectIds.IsPortcullis(obj.ID)
                                ? UWDoorMotion.Portcullis() : UWDoorMotion.Door();
                            UWDoorActor door = new UWDoorActor(obj, motion, null, host);

                            doors.Add(door);

                            if (door.IsClosed == openById || door.IsMoving || doors.Find(obj) != door)
                                wrongBegin++;

                            text.Append(x).Append('/').Append(y).Append(" 0x").Append(obj.ID.ToString("X"))
                                .Append(door.IsClosed ? " shut" : " open").Append(" lock ").Append(door.HasLock ? door.LockId.ToString() : "-")
                                .Append(door.IsLocked ? " locked" : "").Append(door.IsSpiked ? " spiked" : "").Append(';');

                            if (DoorWords(obj) != before)
                                dataChanged++;

                            doorCount++;
                            levelDoors++;
                        }
                    }
                }

                // THE LEVEL BUILD MAKES THEM (UWDoorActors.BuildFrom): the same doors in the same order, each
                // found by its object, a portcullis counting its lift in parts of it.
                UWDoorActors built = new UWDoorActors();

                if (built.BuildFrom(level, null, host) != doors.All.Count)
                    buildWrong++;
                else
                    for (int at = 0; at < built.All.Count; at++)
                    {
                        UWDoorActor made = built.ActorOf(doors.All[at].Data);

                        if (built.All[at].Data != doors.All[at].Data || made != built.All[at]
                            || made.Motion.Full != (UWObjectIds.IsPortcullis(made.Data.ID) ? 1f : UWDoorMotion.DoorOpenAngle)
                            || built.Arrive(made.Data, level) != made)
                            buildWrong++;
                    }

                if (text.Length > 0)
                    now[string.Format("{0} level {1:00}", game, levelIndex + 1)] = levelDoors + " doors, " + GoldenHash(text.ToString());
            }

            Check.Int("doors: " + game + " doors the level build makes otherwise than the walk", buildWrong, 0);
            Check.Int("doors: " + game + " doors begun against their id, moving or not found again", wrongBegin, 0);
            Check.Int("doors: " + game + " doors whose data the begin changed", dataChanged, 0);
            Check.Pass("doors: " + game, doorCount + " doors begun by the data");
        }

        private static string DoorWords(UWObject door)
        {
            return door.ID + "," + door.Flags + "," + door.ZPos + "," + door.Quality + "," + door.Owner + ","
                + door.Link;
        }

        // ------------------------------------------------- The rules with a fake host

        private static void StepDoorToRest(UWDoorActor door)
        {
            for (int step = 0; step < 100 && door.Motion.IsMoving; step++)
                door.Step();
        }

        private void CheckDoorActorRules(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            UWObject plain = null;
            UWObject locked = null;

            foreach (UWObject doorObject in level.Masterlist)
            {
                if (doorObject == null || doorObject.ID < 0x140 || doorObject.ID > 0x145 || doorObject.TileX <= 0)
                    continue;

                UWBody candidate = Session.World.Bodies.Make(doorObject, data.GameData.CommonObjectProperties);

                if (candidate.Health.IsIndestructible || doorObject.Quality < 2)
                    continue;

                UWLockState lockState = new UWLockState();

                lockState.EnsureResolved(doorObject);

                if (plain == null && !lockState.HasLock)
                    plain = doorObject;

                if (locked == null && lockState.HasLock)
                    locked = doorObject;
            }

            if (plain == null || locked == null)
            {
                Fail("doors", "level 1 has no breakable shut door without a lock, or none with one");

                return;
            }

            // The first game: the use, the an_open trigger, the spike off, the data following the leaf.
            FakeDoorHost host = new FakeDoorHost { Level = level, Session = new UWGameSession(UWGameProfiles.Uw1, 1) };
            int shutZ = plain.ZPos;
            int shutId = plain.ID;

            plain.Owner = (ushort)(plain.Owner | 1);

            UWDoorActor door = new UWDoorActor(plain, UWDoorMotion.Door(), Session.World.Bodies.Make(plain, data.GameData.CommonObjectProperties), host);

            door.Toggle(UWTrapRules.Setter.Player);
            ExpectBool("door: uw1 opened from rest - the an_open trigger by the opener, no door trap, the spike off",
                string.Join("|", host.Log) == "open trigger Player" && !door.IsSpiked && !door.IsClosed && door.IsMoving, true);
            ExpectBool("door: the data opens with the first step of the swing (id + 8, 24 higher)",
                plain.ID == shutId + 8 && plain.ZPos == shutZ + 24, true);

            StepDoorToRest(door);
            host.Log.Clear();
            door.Close();
            ExpectBool("door: uw1 closing sets off nothing", host.Log.Count == 0 && door.IsHeadingClosed && !door.IsClosed, true);

            host.Blocked = true;
            StepDoorToRest(door);
            ExpectBool("door: something in the doorway sends the closing leaf back open, the data stays open",
                !door.IsClosed && !door.IsMoving && door.Motion.Open == door.Motion.Full && plain.ID == shutId + 8, true);

            host.Blocked = false;
            door.Close();
            StepDoorToRest(door);
            ExpectBool("door: shut, the data shut again (its id, its height)",
                door.IsClosed && plain.ID == shutId && plain.ZPos == shutZ, true);

            host.Log.Clear();
            door.Close();
            ExpectBool("door: CloseDoor on a shut door does nothing", host.Log.Count == 0 && !door.IsMoving, true);

            // The second game: the door trap by the way the leaf goes, a turn-round by a thing, no an_open trigger.
            FakeDoorHost host2 = new FakeDoorHost { Level = level, Session = new UWGameSession(UWGameProfiles.Uw2, 1) };
            UWDoorActor door2 = new UWDoorActor(plain, UWDoorMotion.Door(), null, host2);

            door2.Toggle(UWTrapRules.Setter.Player);
            door2.Toggle(UWTrapRules.Setter.Player);
            ExpectBool("door: uw2 opening sets off mode 8 by the opener, turned round mode 9 by a thing",
                string.Join("|", host2.Log) == "trap 8 Player|trap 9 Thing", true);
            StepDoorToRest(door2);

            // The spike takes the blow first.
            UWBody body = Session.World.Bodies.Make(plain, data.GameData.CommonObjectProperties);
            UWDoorActor spiked = new UWDoorActor(plain, UWDoorMotion.Door(), body, host);

            plain.Owner = 63;

            int health = body.Health.CurrentHealth;

            body.ApplyDamage(8, UWDamageTypes.Physical, 7);
            ExpectBool("door: a blow on a spiked shut door wears the spike, the door keeps its hit points",
                spiked.IsSpiked && UWObjectMechanics.GetDoorSpikeStrength(plain) < 31 && body.Health.CurrentHealth == health, true);

            // The body broken: a shut door bursts open, the lock goes.
            UWBody lockedBody = Session.World.Bodies.Make(locked, data.GameData.CommonObjectProperties);
            UWDoorActor broken = new UWDoorActor(locked, UWDoorMotion.Door(), lockedBody, host);
            bool wasShut = broken.IsClosed;

            locked.Owner = (ushort)(locked.Owner & 0xFFFE);
            lockedBody.ApplyDamage(500, UWDamageTypes.Physical, 7);
            ExpectBool("door: broken, a shut door bursts open and loses its lock, a broken door still takes blows",
                wasShut && !broken.IsClosed && !broken.HasLock && lockedBody.TakesBlows, true);
        }
    }
}
