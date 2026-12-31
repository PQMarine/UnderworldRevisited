using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MOTION CORES ON THE SESSION: the session's motion
    /// made on the first level of each game without Unity - made once per data and dropped with the scene, its probes from
    /// the session (the dungeon level, the clock's phase, no player before his motion, no modern motor without a port); a trap's arrow flown to its end with no port and again with a recording one (shown, stepped,
    /// ended); a thing dropped from high coming to rest - laid down on its tile's list with a port and without; the
    /// plates are the core world's; a lying thing knocked loose out of its tile's list; the thrown orb rock, the talismans in
    /// the volcano's lava and the djinn's bottle by the core, the flames through the port.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionMotion(CheckContext context)
        {
            Check.Group("Session motion (G-f3b: the motion cores on the session's world, the port optional)");

            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                    SessionMotion("uw1", context.Data, UWGame.Uw1);

                if (context.Uw2DataPath != null)
                    SessionMotion("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2);
                else
                    Check.Pass("session motion: uw2", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The motion's port that writes down what it was asked.</summary>
        private sealed class MotionPortLog : IUWMotionPort
        {
            public readonly List<string> Log = new List<string>();

            public int Steps;

            public void FlightStepped(UWFlight flight) => Steps++;

            public void EndView(UWFlight flight) => Log.Add("end " + flight.Record.Index);

            public void ShowFlight(UWFlight flight) => Log.Add("show " + flight.Record.Index);

            public void PlayLaunchSound(UWFlight flight, int sound, int volume, bool follows) => Log.Add("launch sound");

            public void ShowImpact(UWFlight flight, int effectObjectId, float seconds, bool atRecord) => Log.Add("impact");

            public void PlaySoundAtFlight(UWFlight flight, int sound, bool atRecord) => Log.Add("flight sound");

            public void ShowSmoke(UWMobileRecord record, int effectObjectId, float seconds) => Log.Add("smoke");

            public void PlaySoundAtCreature(UWCreatureActor actor, int sound, int volume) => Log.Add("creature sound");

            public void ShowCreatureHit(UWCreatureActor actor, int part, int damage, int missileZ) => Log.Add("creature hit");

            public void ReportCreatureHit(UWFlight flight, UWCreatureActor actor) => Log.Add("report creature");

            public void ReportObjectHit(UWFlight flight, UWObject obj, int hitZ) => Log.Add("report object");

            public void PlaySoundAtObject(UWFlight flight, UWObject obj, int sound, int volume) => Log.Add("object sound");

            public void PlaySoundAt(int sound, int x8, int y8, int volume) => Log.Add("sound at");

            public void PlaySoundAtRecord(int sound, UWMobileRecord record, int volume) => Log.Add("record sound");

            public void ShowEffectAtRecord(int effectObjectId, UWMobileRecord record, int frames) => Log.Add("effect");

            public void ShowSplash(UWMobileRecord record) => Log.Add("splash");

            public void ShowTalismanFlames(UWMobileRecord record, int remaining) => Log.Add("flames " + remaining);

            public IUWModernMotor NewModernMotor(IUWMotionWorld world, UWCommonObjectProperties properties)
            {
                return new UWCharacterMotor(world, properties);
            }
        }

        private void SessionMotion(string gameName, DataImport data, UWGame game)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
                return;

            string name = "session motion: " + gameName + " ";
            UWGameSession session = new UWGameSession(data.GameData, 0x1234);

            Session = session;
            session.World.Actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, game,
                ActorWorld(data, level), session);
            session.World.EnterLevel(0, level, data);

            // MADE ONCE PER DATA, DROPPED WITH THE SCENE.
            UWSessionMotion motion = session.World.MakeMotion(data);

            MissileCheck(name + "made once for its data, the same again; the level's, its flights none",
                motion != null && session.World.MakeMotion(data) == motion && session.World.Motion == motion
                && motion.Level == level && motion.Mobile.FlightCount == 0, true);

            // THE PROBES FROM THE SESSION.
            bool motorRefused = false;

            try
            {
                motion.CreateModernMotor(data.GameData.CommonObjectProperties);
            }
            catch (InvalidOperationException)
            {
                motorRefused = true;
            }

            session.CritterClock.Advance(UWCritterRules.SlotPitTicks * 3, false);

            MissileCheck(name + "the dungeon level, the clock's phase; no player body, spot or defender before his motion; no modern motor without a port",
                motion.DungeonLevel == 1 && motion.ClockPhase == session.CritterClock.Phase
                && !motion.TryGetPlayerBody(out int _, out int _, out UWMotionBody _)
                && !motion.TryGetSourceSpot(UWMobileWorld.PlayerIndex, out int _, out int _, out int _)
                && !motion.TryGetPlayerDefender(out IUWAttackDefender _, out int _, out int _) && motorRefused, true);

            int open = game == UWGame.Uw2
                ? UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis)
                : GoldenMiddleOpenTile(level);
            int tileX = open % UWWorldScale.TilesPerAxis;
            int tileY = open / UWWorldScale.TilesPerAxis;
            UWTile start = level.GetTile(tileX, tileY);
            int floorZ = start != null ? ((start.FloorHeight >> 4) & 0xF) * 8 : 0;
            int speed = data.GameData.ObjectProperties.GetRangedSpeed(MissileArrow);
            UWCritterClock clock = new UWCritterClock();

            int Fly()
            {
                int frame = 0;

                while (motion.Mobile.FlightCount > 0 && frame < 30 * 32)
                {
                    clock.Advance(UWCritterRules.SlotPitTicks * 2, false);
                    motion.Mobile.RunDue(motion.ObjectMotion, clock, motion.FlightStepped);
                    frame++;
                }

                return frame;
            }

            UWFlight Arrow()
            {
                return motion.Missiles.LaunchFromSpot(MissileArrow, tileX, tileY, 4, 4, floorZ + 8, 0x40, 0, speed, 5,
                    UWDamageTypes.Missile, -1);
            }

            // AN ARROW WITH NO PORT.
            UWFlight bare = Arrow();
            int bareFrames = bare != null ? Fly() : -1;

            MissileCheck(name + "a trap's arrow with no port: launched, flown to its end",
                bare != null && bare.View == null && motion.Mobile.FlightCount == 0, true, bareFrames + " frames");

            // THE SAME WITH A PORT THAT WRITES DOWN.
            MotionPortLog picture = new MotionPortLog();

            session.Ports.Motion = picture;

            UWFlight shown = Arrow();
            int shownFrames = shown != null ? Fly() : -1;

            MissileCheck(name + "with a port: shown once, stepped, its picture ended once",
                shown != null && picture.Log.FindAll(s => s == "show " + shown.Record.Index).Count == 1 && picture.Steps > 0
                && picture.Log.FindAll(s => s == "end " + shown.Record.Index).Count == 1, true,
                shownFrames + " frames, " + picture.Steps + " steps");

            // A LYING THING ON AN OPEN SQUARE (the first with room for a flight): pushed below, its kind dropped first.
            int staticIndex = -1;
            List<UWMotionBody> bodies = new List<UWMotionBody>();

            for (int at = 0; at < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && staticIndex < 0; at++)
            {
                UWTile tile = level.GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                if (tile == null || tile.TileType != UWTile.TileTypeEnum.open)
                    continue;

                bodies.Clear();
                motion.GetBodiesInTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis, bodies);

                foreach (UWMotionBody body in bodies)
                {
                    if (UWMobileWorld.IsStaticIndex(body.Index) && motion.Mobile.StaticObjectAt(body.Index) != null)
                    {
                        staticIndex = body.Index;
                        break;
                    }
                }
            }

            int lyingId = staticIndex >= 0 ? motion.Mobile.StaticObjectAt(staticIndex).ID : MissileArrow;

            // A THING DROPPED FROM HIGH COMES TO REST (one of that lying thing's kind; an arrow may break): laid down at the head
            // of its tile's list by the session's placement, with a port or without; the plates are the core world's (the
            // SessionWorld group asks them).
            session.World.IsLevelBuilt = true;

            UWTile dropTile = level.GetTile(tileX, tileY);

            int Drop(bool withPort, out UWObject obj)
            {
                session.Ports.Motion = withPort ? picture : null;
                picture.Log.Clear();

                obj = new UWObject((ushort)lyingId) { TileX = tileX, TileY = tileY, XPos = 4, YPos = 4, ZPos = (ushort)(floorZ + 40) };

                UWFlight dropped = motion.Missiles.DropThing(obj, tileX, tileY);

                return dropped != null ? Fly() : -1;
            }

            int unseatedFrames = Drop(false, out UWObject unseatedThing);
            bool unseated = unseatedFrames >= 0 && motion.Mobile.FlightCount == 0 && picture.Log.Count == 0
                && dropTile != null && dropTile.ObjectsInTile.Contains(unseatedThing);
            int seatedFrames = Drop(true, out UWObject seated);

            MissileCheck(name + "a thing dropped from high rests: laid down on its tile's list with a port and without",
                unseated && seatedFrames >= 0 && motion.Mobile.FlightCount == 0
                && dropTile.ObjectsInTile.FindAll(o => o == seated).Count == 1, true,
                unseatedFrames + "/" + seatedFrames + " frames: " + string.Join(", ", picture.Log));

            // A LYING THING KNOCKED LOOSE: out of its tile's list through the session's core world, a flight again - with no
            // port too.
            UWObject lying = staticIndex >= 0 ? motion.Mobile.StaticObjectAt(staticIndex) : null;
            UWTile lyingTile = lying != null ? level.GetTile(lying.TileX, lying.TileY) : null;

            session.Ports.Motion = null;
            motion.PushObject(staticIndex, 0x40, 0x20, 0, 0, 0);

            bool loose = motion.Mobile.FlightCount == 1 && lyingTile != null && !lyingTile.ObjectsInTile.Contains(lying);

            motion.EndAllFlights();

            MissileCheck(name + "a lying thing pushed: out of its tile's list and flying, with no port",
                staticIndex >= 0 && loose && motion.Mobile.FlightCount == 0, true,
                "static index " + staticIndex + (lying != null ? " id " + lying.ID : ""));

            if (game == UWGame.Uw1)
                BonesOfTheDead(name, data, session, motion, tileX, tileY, floorZ, Fly);

            MotionRules(name, data, session, motion, picture);
            session.Ports.Motion = null;

            // DROPPED WITH THE SCENE.
            session.World.DropMotion();

            MissileCheck(name + "dropped with the scene, made afresh after", session.World.Motion == null
                && session.World.MakeMotion(data) != motion, true);
        }

        /// <summary>The bones a death leaves (UWSessionDeathSeat.LeaveBones): at the feet of a player who stood, at once; of one
        /// who died in a jump they fall to the floor, the owner kept. obj_deal's allowance is the thing's radius.</summary>
        private static void BonesOfTheDead(string name, DataImport data, UWGameSession session, UWSessionMotion motion, int tileX, int tileY,
            int floorZ, Func<int> fly)
        {
            session.PlayerState.MakeMotion(motion, data.GameData.CommonObjectProperties);

            UWMotionParams place = session.PlayerState.Motion.Params;
            UWLevel level = session.World.CurrentLevel;

            place.X = (tileX << 8) + 0x80;
            place.Y = (tileY << 8) + 0x80;

            string Die(int height)
            {
                HashSet<UWObject> before = new HashSet<UWObject>();

                foreach (UWTile tile in level.TileData)
                {
                    if (tile != null)
                        before.UnionWith(tile.ObjectsInTile);
                }

                place.Z = (floorZ + height) << 3;
                session.World.DeathSeat.LeaveBones(UWObjectIds.FirstBones);

                int flights = motion.Mobile.FlightCount;

                fly();

                List<string> found = new List<string>();

                for (int at = 0; at < level.TileData.Length; at++)
                {
                    if (level.TileData[at] == null)
                        continue;

                    foreach (UWObject obj in level.TileData[at].ObjectsInTile)
                    {
                        if (!before.Contains(obj) && obj.ID == UWObjectIds.FirstBones && obj.Owner == UWEndgameRules.BonesOwner)
                            found.Add((obj.ZPos - (level.TileData[at].FloorHeight >> 1)) + " above its floor");
                    }
                }

                return flights + " falling, " + string.Join(", ", found);
            }

            Check.Str(name + "the bones of a player who stood lie at once, of one who died in the air fall to the floor",
                Die(0) + "; " + Die(20), "0 falling, 0 above its floor; 1 falling, 0 above its floor");

            // Feet a little above the floor's middle, as on a slope: up to the bones' radius they stay.
            int radius = data.GameData.CommonObjectProperties.TryGet(UWObjectIds.FirstBones, out UWCommonObjectProperties.Entry entry)
                ? entry.Radius & 7 : 0;

            Check.Str(name + "bones within their radius above the floor stay there, one higher they fall",
                Die(radius) + "; " + Die(radius + 1), "0 falling, " + radius + " above its floor; 1 falling, 0 above its floor");
        }

        /// <summary>What a flight's end asks of the rules, by the core alone: Tybal's orb under the player's rock (the first
        /// game's alone), a talisman in the volcano's lava before the burial (it stays) and after it (the flames through the
        /// port with how many are left, the last without them), the bottle no djinn is in.</summary>
        private static void MotionRules(string name, DataImport data, UWGameSession session, UWSessionMotion motion, MotionPortLog port)
        {
            bool isFirst = session.Game.Game == UWGame.Uw1;
            UWMobileRecord rock = new UWMobileRecord { Owner = UWMissileHitRules.PlayerOwner };
            UWFlight own = new UWFlight(rock, 0, UWDamageTypes.Physical, -1, false, null, false);
            UWFlight trap = new UWFlight(new UWMobileRecord(), 0, UWDamageTypes.Physical, -1, false, null, false);
            UWObject barrel = new UWObject(0x15A);

            MissileCheck(name + "the player's orb rock is the first game's rule alone, a trap's missile none",
                motion.SmashOrb(own, barrel) == isFirst && !motion.SmashOrb(trap, barrel), true);

            List<string> said = new List<string>();

            session.Ports.Presentation = new LoggingPresentation(said);
            session.Start.NewCharacter(new UWNewCharacter(session.Rules) { Name = "Rules" });

            UWDjinnRulesUw2.BottleOutcome bottle = motion.BottleBroken(UWDjinnRulesUw2.BottleId, 1, 1);

            MissileCheck(name + "the djinn's bottle breaks by the core: the second game's daemon rends with its line, no bottle in the first",
                bottle == (isFirst ? UWDjinnRulesUw2.BottleOutcome.NotTheBottle : UWDjinnRulesUw2.BottleOutcome.Rends)
                && said.Count > 0 != isFirst, true, bottle + " [" + string.Join("; ", said) + "]");
            session.Ports.Presentation = null;

            if (!isFirst)
                return;

            int volcano = session.Rules.Levels.Volcano;
            int centre = session.Rules.Story.Volcano.Centre;
            UWObject talisman = null;

            for (int id = 0; id < 0x200 && talisman == null; id++)
            {
                if (session.Talismans.IsTalisman(id))
                    talisman = new UWObject((ushort)id);
            }

            session.World.EnterLevel(volcano, data.Session.World.Levels[volcano], data);
            session.Ports.Motion = port;
            port.Log.Clear();

            UWMobileRecord sinking = new UWMobileRecord { Object = talisman };

            session.Story.TalismansDestroyable = false;

            string burns = motion.TalismanBurns(sinking, centre, centre) + " [" + string.Join(", ", port.Log) + "]";

            session.Story.TalismansDestroyable = true;
            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);
            burns += " " + motion.TalismanBurns(sinking, centre, centre) + " [" + string.Join(", ", port.Log) + "]";
            port.Log.Clear();
            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 1);
            burns += " " + motion.TalismanBurns(sinking, centre, centre) + " [" + string.Join(", ", port.Log) + "]";

            Check.Str(name + "a talisman in the volcano's lava stays before the burial, burns after it with its flames, the last without",
                burns, "False [] True [flames 7] True []");
        }
    }
}
