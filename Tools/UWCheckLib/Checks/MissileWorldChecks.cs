using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE MISSILES, THE CORE'S: UWMissileWorld on every level of both games,
        /// over the core's mobile world with the creatures the level build makes - every creature shoots an arrow along its
        /// facing, every fourth one a fireball too, and each flies on the clock until it ends; what the missiles asked of the
        /// view and the world (the picture, the sounds, the impacts and flames, the blows, the blast) is pinned per level in
        /// Pins/missile-world.txt. Then the rules on the first level of each game: the player's launch from the spot handed in,
        /// the boulder's record, a damage trap's strike turning a thing in flight into debris (a bag left alone), the hits on a
        /// creature, the player and an object, the blast's attacker, the walk-in's touch and rate, and the second game's own
        /// satellite. Re-record with --only MissileWorld --record when a change is meant.
        /// </summary>
        private void CheckMissileWorld(CheckContext context)
        {
            Check.Group("Missile world (creatures' arrows and fireballs per level pinned; launches, debris, hits, blast, walk-in)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    MissileWorldOf("uw1", context.Data, UWGame.Uw1, now);
                    MissileWorldRules("uw1", context.Data, UWGame.Uw1);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    MissileWorldOf("uw2", uw2, UWGame.Uw2, now);
                    MissileWorldRules("uw2", uw2, UWGame.Uw2);
                }
                else
                {
                    Check.Pass("missile world: uw2", "no second game here: skipped");
                }

                ComparePins(context, "missile-world.txt", "missile world", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>
        /// FLIGHTS WITHOUT PICTURES: a flight is the core's. With a view that
        /// makes no picture a flight is launched, found, flown to its end, forgotten at a level change and resumed, and ended
        /// with the rest; a new one is refused in a solid tile and in a level without a free mobile slot (after one tidying,
        /// Obj_GarbageCollect(3, 5)) and made again once a slot is free.
        /// </summary>
        private void CheckFlightsWithoutPictures(CheckContext context)
        {
            Check.Group("Flights without pictures (G-a2: a flight is the core's; the room for a new one)");

            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                    FlightsWithoutPictures("uw1", context.Data, UWGame.Uw1);

                if (context.Uw2DataPath != null)
                    FlightsWithoutPictures("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2);
                else
                    Check.Pass("flights without pictures: uw2", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        private void FlightsWithoutPictures(string gameName, DataImport data, UWGame game)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
                return;

            int startX = game == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileX : GoldenMiddleOpenTile(level) % UWWorldScale.TilesPerAxis;
            int startY = game == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileY : GoldenMiddleOpenTile(level) / UWWorldScale.TilesPerAxis;
            UWTile start = level.GetTile(startX, startY);
            int floorZ = start != null ? ((start.FloorHeight >> 4) & 0xF) * 8 : 0;
            int speed = data.GameData.ObjectProperties.GetRangedSpeed(MissileArrow);
            string name = "flights without pictures: " + gameName + " ";
            MissileFixture fixture = BuildMissileFixture(data, level, game);
            UWCritterClock clock = new UWCritterClock();
            UWMobileWorld mobile = fixture.MobileWorld;

            fixture.NoPictures = true;

            UWFlight Launch(int tileX, int tileY)
            {
                return fixture.Missiles.LaunchFromSpot(MissileArrow, tileX, tileY, 4, 4, floorZ + 8, 0x40, 0, speed, 5,
                    UWDamageTypes.Missile, -1);
            }

            // LAUNCHED AND FLOWN TO ITS END without a picture.
            UWFlight arrow = Launch(startX, startY);

            MissileCheck(name + "a trap's arrow flies with no picture: on the list, in the level's flights, in its slot",
                arrow != null && arrow.View == null && mobile.FlightAt(arrow.Record.Index) == arrow
                && level.InFlight.Contains(arrow.Record) && UWMobileWorld.HoldsSlot(level, arrow.Record), true);

            if (arrow != null)
            {
                int frames = MissileFly(fixture, clock);

                MissileCheck(name + "it flies to its end: off the list and the level's flights, its end told",
                    mobile.FlightCount == 0 && !level.InFlight.Contains(arrow.Record)
                    && fixture.Log.Contains("end " + arrow.Record.Index), true, frames + " frames");
            }

            // A LEVEL CHANGE: forgotten, kept in the level's data, resumed without a picture, ended with the rest.
            UWFlight kept = Launch(startX, startY);

            if (kept != null)
            {
                UWMobileRecord keptRecord = kept.Record;

                mobile.ForgetFlights();

                bool forgotten = mobile.FlightCount == 0 && level.InFlight.Contains(keptRecord);

                fixture.Missiles.ResumeFlights(level);

                bool resumed = mobile.FlightCount == 1 && mobile.FlightAt(keptRecord.Index) != null
                    && mobile.FlightAt(keptRecord.Index).View == null;

                fixture.Log.Clear();
                mobile.EndAllFlights(fixture.EndView);

                MissileCheck(name + "a level change forgets it, the level keeps it, it resumes and ends with the rest",
                    forgotten && resumed && mobile.FlightCount == 0 && fixture.Log.Contains("end " + keptRecord.Index), true);

                level.InFlight.Remove(keptRecord);
                level.ReleaseMobileSlotAt(keptRecord.Slot);
                keptRecord.Slot = 0;
            }

            // NO ROOM IN A SOLID TILE.
            int solid = -1;

            for (int at = 0; at < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && solid < 0; at++)
            {
                UWTile tile = level.GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                if (tile != null && tile.TileType == UWTile.TileTypeEnum.solid)
                    solid = at;
            }

            fixture.Log.Clear();

            MissileCheck(name + "no flight starts in a solid tile", solid >= 0
                && Launch(solid % UWWorldScale.TilesPerAxis, solid / UWWorldScale.TilesPerAxis) == null
                && !fixture.Log.Exists(s => s.StartsWith("show ", StringComparison.Ordinal)), true);

            // NO ROOM IN A LEVEL WITHOUT A FREE MOBILE SLOT: one tidying (range 3, five at most), refused; a slot freed, made.
            List<int> taken = new List<int>();

            while (level.FreeMobileSlots != null && level.FreeMobileSlots.Count > 0 && taken.Count < UWLevArkLayout.MobileCount)
            {
                if (level.TryPlaceInFreeMobileSlot(new UWObject(MissileArrow), out int slot))
                    taken.Add(slot);
            }

            fixture.Log.Clear();

            UWFlight inFull = Launch(startX, startY);
            bool tidied = fixture.Log.Contains("cull " + UWObjectLimitRules.CullRange + "/" + UWObjectLimitRules.MobileCullLimit);

            MissileCheck(name + "a full level: tidied once, then the missile is refused",
                taken.Count > 0 && inFull == null && tidied && !fixture.Log.Exists(s => s.StartsWith("show ", StringComparison.Ordinal)),
                true, taken.Count + " slots taken");

            if (taken.Count > 0)
            {
                level.ReleaseMobileSlotAt(taken[taken.Count - 1]);
                taken.RemoveAt(taken.Count - 1);
                fixture.Log.Clear();

                UWFlight oneFree = Launch(startX, startY);

                MissileCheck(name + "one slot free: the missile is made in it, nothing tidied",
                    oneFree != null && UWMobileWorld.HoldsSlot(level, oneFree.Record)
                    && !fixture.Log.Exists(s => s.StartsWith("cull ", StringComparison.Ordinal)), true);

                if (oneFree != null)
                    mobile.EndFlight(oneFree.Record, false, null);
            }

            foreach (int slot in taken)
                level.ReleaseMobileSlotAt(slot);
        }

        /// <summary>The engine's side of the missiles for the checks: a level with its creatures joined, the mobile world and
        /// the object motion on it, a FakeWorld for the blows and the presentation, and a view that writes every call down
        /// (one log with the presentation's). A flight's picture is a marker; an ended one has none.</summary>
        private sealed class MissileFixture : IUWMobileWorldHost, IUWMotionWorld, IUWMobileObjectHost, IUWMissileWorldHost
        {
            public readonly UWMobileWorld MobileWorld;

            public readonly UWMobileObjectMotion Motion;

            public readonly UWMissileWorld Missiles;

            public readonly FakeWorld Fake;

            public readonly List<string> Log = new List<string>();

            private readonly DataImport _data;

            private UWOriginalRandom _random = new UWOriginalRandom(0x1234);

            public bool HasPlayer;

            /// <summary>The view makes no picture (G-a2's group): the flights must live without one.</summary>
            public bool NoPictures;

            public int PlayerX8;

            public int PlayerY8;

            public int PlayerZ;

            public int Phase;

            public readonly HashSet<int> NoBlows = new HashSet<int>();

            public UWDjinnRulesUw2.BottleOutcome Bottle = UWDjinnRulesUw2.BottleOutcome.NotTheBottle;

            public MissileFixture(CheckContext context, DataImport data, UWLevel level, UWGameSession session, bool isUw2)
            {
                _data = data;
                Level = level;
                Session = session;
                Properties = data.GameData.CommonObjectProperties;
                Terrain = data.GameData.Terrain;
                IsSecondGame = isUw2;
                MobileWorld = new UWMobileWorld(this, this);
                Motion = new UWMobileObjectMotion(this, this, data.GameData.CommonObjectProperties);
                Missiles = new UWMissileWorld(this);
                Fake = new FakeWorld(context, Log) { Data = data, Level = level, SessionOf = session };
            }

            // ------------------------------------------------- IUWMobileWorldHost

            public UWLevel Level { get; }

            public UWGameSession Session { get; }

            public UWCommonObjectProperties Properties { get; }

            public UWTerrain Terrain { get; }

            public bool IsSecondGame { get; }

            public bool TryGetPlayerBody(out int tileX, out int tileY, out UWMotionBody body)
            {
                tileX = PlayerX8 >> 3;
                tileY = PlayerY8 >> 3;
                body = new UWMotionBody
                {
                    Index = UWMobileWorld.PlayerIndex,
                    ItemId = UWObjectMechanics.AdventurerObjectId,
                    XPos = PlayerX8 & 7,
                    YPos = PlayerY8 & 7,
                    ZPos = PlayerZ,
                    IsMobile = true,
                    IsCreature = true
                };

                return HasPlayer;
            }

            public bool TryGetPlayerEighths(out int x8, out int y8, out int feetZ)
            {
                x8 = PlayerX8;
                y8 = PlayerY8;
                feetZ = PlayerZ;

                return HasPlayer;
            }

            // ------------------------------------------------- IUWMotionWorld

            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties properties) => new UWCharacterMotor(this, properties);

            public bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain)
                => MobileWorld.TryGetTile(tileX, tileY, out type, out floorNibble, out terrain);

            public void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into) => MobileWorld.GetBodiesInTile(tileX, tileY, into);

            public int Random() => _random.Next();

            public void UseOnMover(int otherIndex, int moverIndex, int hitTileX, int hitTileY)
            {
                if (!Missiles.WalkedInto(otherIndex, moverIndex))
                    Log.Add("rune " + otherIndex + " by " + moverIndex);
            }

            public int TriggerMove(int moverIndex, int otherIndex, int hitTileX, int hitTileY) => 2;

            public bool MissileHits(int moverIndex, int otherIndex, int moverTileX, int moverTileY)
                => Missiles.MissileHits(moverIndex, otherIndex);

            public void PushObject(int otherIndex, int heading, int speed, int vz, int hitTileX, int hitTileY)
            {
                Log.Add("push " + otherIndex + " heading " + heading + " speed " + speed + " vz " + vz);

                UWFlight flight = MobileWorld.FlightAt(otherIndex);

                if (flight != null)
                    UWMobileObjectMotion.Push(flight.Record, heading, speed, vz);
            }

            public void PlaySoundAt(int sound, int x8, int y8, int volume)
            {
                Log.Add("sound " + sound + " at " + x8 + "/" + y8 + " volume " + volume);
            }

            // ------------------------------------------------- IUWMobileObjectHost

            public int DungeonLevel => 1;

            public int ClockPhase => Phase;

            public void MoveToTile(UWMobileRecord record, int oldTileX, int oldTileY, int newTileX, int newTileY)
            {
            }

            public bool DamageSelf(UWMobileRecord record, int damage, int type) => Missiles.DamageSelf(record, damage, type);

            public void PlaySoundAtObject(int sound, UWMobileRecord record, int volume)
            {
                Log.Add("sound " + sound + " at flight " + record.Index + " volume " + volume);
            }

            public void Splash(UWMobileRecord record)
            {
                Log.Add("splash " + record.Index);
            }

            public bool TalismanBurns(UWMobileRecord record, int tileX, int tileY) => false;

            public void OnDemoted(UWMobileRecord record)
            {
                Log.Add("demoted " + record.Index);
            }

            public int Detonate(UWMobileRecord record, int tileX, int tileY, int owner) => Missiles.Detonate(record, tileX, tileY, owner);

            public void Remove(UWMobileRecord record)
            {
                Log.Add("removed " + record.Index);
                MobileWorld.EndFlight(record, false, EndView);
            }

            public void PlaceAtRest(UWMobileRecord record, int octant, int quality)
            {
                Log.Add("rest " + record.Index + " 0x" + record.ItemId.ToString("X") + " at " + record.TileX + "/" + record.TileY
                    + " eighth " + record.XPos + "/" + record.YPos + " z" + record.ZPos + " octant " + octant + " quality " + quality);
                MobileWorld.EndFlight(record, true, EndView);
            }

            public void ShowEffectAtObject(int effectObjectId, UWMobileRecord record, int frames)
            {
                Log.Add("trail " + effectObjectId + " frames " + frames);
            }

            public bool TryGetSourceSpot(int index, out int x8, out int y8, out int z)
            {
                x8 = 0;
                y8 = 0;
                z = 0;

                if (index == UWMobileWorld.PlayerIndex)
                {
                    x8 = PlayerX8;
                    y8 = PlayerY8;
                    z = PlayerZ;

                    return HasPlayer;
                }

                UWCreatureActor actor = MobileWorld.ActorAt(index);

                if (actor == null || actor.Npc == null)
                    return false;

                x8 = (actor.Npc.RecordTileX << 3) + actor.Npc.FineX;
                y8 = (actor.Npc.RecordTileY << 3) + actor.Npc.FineY;
                z = actor.Npc.ZPos;

                return true;
            }

            // ------------------------------------------------- IUWMissileWorldHost

            public IUWWorld World => Fake;

            public DataImport Data => _data;

            public UWMobileWorld Mobile => MobileWorld;

            public UWMobileObjectMotion ObjectMotion => Motion;

            public UWPlayerVitals PlayersVitals => null;

            public bool TryGetPlayerDefender(out IUWAttackDefender defender, out int feetZ, out int bodyHeightZ)
            {
                defender = new UWFixedDefender(UWDefenderKind.Player);
                feetZ = PlayerZ;
                bodyHeightZ = 24;

                return HasPlayer;
            }

            public void ShowFlight(UWFlight flight)
            {
                UWMobileRecord record = flight.Record;

                if (!NoPictures)
                    flight.View = flight;

                Log.Add("show " + record.Index + " 0x" + record.ItemId.ToString("X") + " at " + record.TileX + "/" + record.TileY
                    + " eighth " + record.XPos + "/" + record.YPos + " z" + record.ZPos + " heading " + record.HeadingByte
                    + " speed " + record.SpeedByte + " hp " + record.Hp + " owner " + record.Owner);
            }

            public void EndView(UWFlight flight)
            {
                Log.Add("end " + flight.Record.Index);
                flight.View = null;
            }

            public void PlayLaunchSound(UWFlight flight, int sound, int volume, bool follows)
            {
                Log.Add("launch sound " + sound + " volume " + volume + (follows ? " follows" : string.Empty));
            }

            public void ShowImpact(UWFlight flight, int effectObjectId, float seconds, bool atRecord)
            {
                Log.Add("impact " + effectObjectId + " of " + flight.Record.Index + (atRecord ? " at record" : " at picture"));
            }

            public void PlaySoundAtFlight(UWFlight flight, int sound, bool atRecord)
            {
                Log.Add("sound " + sound + " at " + flight.Record.Index + (atRecord ? " record" : " picture"));
            }

            public void ShowSmoke(UWMobileRecord record, int effectObjectId, float seconds)
            {
                Log.Add("smoke " + effectObjectId + " at " + record.Index);
            }

            public bool CreatureTakesBlows(UWCreatureActor actor) => !NoBlows.Contains(actor.Index);

            public UWDamageTarget CreatureTarget(UWCreatureActor actor) => UWDamageTarget.Creature(actor.Index);

            public void PlaySoundAtCreature(UWCreatureActor actor, int sound, int volume)
            {
                Log.Add("sound " + sound + " at creature " + actor.Index + " volume " + volume);
            }

            public void ShowCreatureHit(UWCreatureActor actor, int part, int damage, int missileZ)
            {
                Log.Add("trace on " + actor.Index + " part " + part + " damage " + damage + " z" + missileZ);
            }

            public void ReportCreatureHit(UWFlight flight, UWCreatureActor actor)
            {
                Log.Add("report creature " + actor.Index);
            }

            public bool TryGetObjectTarget(UWObject obj, out UWDamageTarget target)
            {
                bool body = UWObjectIds.IsDoor(obj.ID);

                target = body ? UWDamageTarget.ObjectOf(obj) : default;

                return body;
            }

            public bool IsShownDoor(UWObject obj) => UWObjectIds.IsDoor(obj.ID);

            public void ReportObjectHit(UWFlight flight, UWObject obj, int hitZ)
            {
                Log.Add("report object 0x" + obj.ID.ToString("X") + " z" + hitZ);
            }

            public void PlaySoundAtObject(UWFlight flight, UWObject obj, int sound, int volume)
            {
                Log.Add("sound " + sound + " at object 0x" + obj.ID.ToString("X") + " volume " + volume);
            }

            public bool SmashOrb(UWFlight flight, UWObject orb)
            {
                Log.Add("orb smashed");

                return true;
            }

            public UWDjinnRulesUw2.BottleOutcome BottleBroken(int itemId, int tileX, int tileY) => Bottle;
        }

        /// <summary>A session made current with the level's creatures joined as the level build makes them; the fixture on it.</summary>
        private MissileFixture BuildMissileFixture(DataImport data, UWLevel level, UWGame game)
        {
            UWGameSession session = new UWGameSession(data.GameData, 0x1234);

            Session = session;

            UWLevelActors actors = session.World.Actors;

            // The level build joins them in its walk (UWLevelActors.BuildFrom).
            actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, game, ActorWorld(data, level),
                session);

            return new MissileFixture(_context, data, level, session, game == UWGame.Uw2);
        }

        /// <summary>Runs the clock (two units a frame) until no flight is left, at most 30 seconds; the frames it took.</summary>
        private static int MissileFly(MissileFixture fixture, UWCritterClock clock)
        {
            int frame = 0;

            while (fixture.MobileWorld.FlightCount > 0 && frame < 30 * 32)
            {
                clock.Advance(UWCritterRules.SlotPitTicks * 2, false);
                fixture.Phase = clock.Phase;
                fixture.MobileWorld.RunDue(fixture.Motion, clock, null);
                frame++;
            }

            return frame;
        }

        /// <summary>A check with its detail in the line either way.</summary>
        private static void MissileCheck(string name, bool actual, bool expected, string detail = "")
        {
            if (actual == expected)
                Check.Pass(name, detail);
            else
                Check.Fail(name, "expected " + expected + ", got " + actual + (detail.Length > 0 ? ": " + detail : string.Empty));
        }

        /// <summary>The game's debris of the thrown thing 0x20 struck by type 4: UW1 rolls 0xD5 or 0xD6, UW2's is fixed.</summary>
        private static bool IsDebris(MissileFixture fixture, int id, DataImport data)
        {
            return fixture.IsSecondGame ? id == fixture.Session.Game.Combat.DebrisOf(fixture.Session, 0x20, 4, data) : id == 0xD5 || id == 0xD6;
        }

        private const int MissileArrow = 0x12;

        private const int MissileFireball = 0x14;

        private void MissileWorldOf(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int launched = 0;
            int blows = 0;
            int hits = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MissileFixture fixture = BuildMissileFixture(data, level, game);
                UWCritterClock clock = new UWCritterClock();
                List<UWCreatureActor> shooters = new List<UWCreatureActor>(fixture.Session.World.Actors.Active);
                int levelLaunched = 0;
                int frames = 0;
                int fireballBase = data.GameData.ObjectProperties.GetRangedDamage(MissileFireball);
                int fireballType = UWRunicMagic.GetProjectileDamageType(MissileFireball, data.GameData.ObjectProperties);

                for (int at = 0; at < shooters.Count; at++)
                {
                    UWCreatureActor shooter = shooters[at];

                    if (fixture.Missiles.LaunchFromCreature(shooter, MissileArrow, 0, 6, UWDamageTypes.Missile, -1) != null)
                        levelLaunched++;

                    frames += MissileFly(fixture, clock);

                    if (at % 4 != 0)
                        continue;

                    if (fixture.Missiles.LaunchFromCreature(shooter, MissileFireball, 0, fireballBase, fireballType,
                        UWRunicMagic.GetProjectileImpactId(MissileFireball)) != null)
                        levelLaunched++;

                    frames += MissileFly(fixture, clock);
                }

                int levelHits = fixture.Log.FindAll(s => s.StartsWith("sound 4 at creature", StringComparison.Ordinal)).Count;

                launched += levelLaunched;
                blows += fixture.Fake.BlowLines.Count;
                hits += levelHits;

                now[string.Format("{0} level {1:D2}", gameName, levelIndex + 1)] = string.Format(
                    "{0} creatures, {1} launched, {2} frames, {3} calls {4}, {5} blows {6}", shooters.Count, levelLaunched, frames,
                    fixture.Log.Count, GoldenHash(string.Join("|", fixture.Log)), fixture.Fake.BlowLines.Count,
                    GoldenHash(string.Join("|", fixture.Fake.BlowLines)));
            }

            MissileCheck(string.Format("missile world: {0} creatures' missiles fly and strike", gameName), launched > 0 && blows > 0, true,
                launched + " launched, " + blows + " blows, " + hits + " creature hits");
        }

        /// <summary>The rules on the first level of a game.</summary>
        private void MissileWorldRules(string gameName, DataImport data, UWGame game)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
                return;

            int tileX = game == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileX : GoldenMiddleOpenTile(level) % UWWorldScale.TilesPerAxis;
            int tileY = game == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileY : GoldenMiddleOpenTile(level) / UWWorldScale.TilesPerAxis;
            UWTile start = level.GetTile(tileX, tileY);
            int floorZ = start != null ? ((start.FloorHeight >> 4) & 0xF) * 8 : 0;
            string name = "missile world: " + gameName + " ";

            // THE PLAYER'S LAUNCH from the spot handed in: the record the motion core's launch makes from that spot (the golden
            // trace's launcher), the contact at the start, the launch sound following the picture, in the level's flights.
            MissileFixture fixture = BuildMissileFixture(data, level, game);

            fixture.HasPlayer = true;
            fixture.PlayerX8 = (tileX << 3) + 4;
            fixture.PlayerY8 = (tileY << 3) + 4;
            fixture.PlayerZ = floorZ;

            UWFlight arrow = fixture.Missiles.LaunchFromPlayer(null, MissileArrow, UWSpot.FromEighths(fixture.PlayerX8, fixture.PlayerY8,
                floorZ), 0, 0x40, 0, data.GameData.ObjectProperties.GetRangedSpeed(MissileArrow), 5, UWDamageTypes.Missile, -1, 0x28);

            UWCommonObjectProperties.Entry player;

            data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out player);

            UWMobileRecord expected = new UWMobileRecord { Object = data.GameData.ObjectFactory.Create(MissileArrow), Index = 1024 };
            bool launched = new UWMobileObjectMotion(fixture, fixture, data.GameData.CommonObjectProperties).TryLaunch(expected,
                new UWMobileObjectMotion.Launcher
                {
                    Index = 1, IsCreature = true, IsPlayer = true, TileX = tileX, TileY = tileY, XPos = 4, YPos = 4, ZPos = floorZ,
                    Octant = 2, FineHeadingBits = 0, Height = player.Height, Radius = player.Radius
                }, true, 0, 0, data.GameData.ObjectProperties.GetRangedSpeed(MissileArrow));

            MissileCheck(name + "the player's arrow is launched from the spot handed in, as the core's launch makes it",
                arrow != null && launched && arrow.Record.TileX == expected.TileX && arrow.Record.TileY == expected.TileY
                && arrow.Record.FineX == expected.FineX && arrow.Record.FineY == expected.FineY
                && arrow.Record.FineZ == expected.FineZ && arrow.Record.HeadingByte == expected.HeadingByte
                && arrow.Record.Owner == UWMissileHitRules.PlayerOwner && arrow.Record.Hp == 0x28
                && arrow.Record.StaticHeading == arrow.Record.Octant, true);
            MissileCheck(name + "the launch is the player's own, in the level's flights, its launch sound follows the picture",
                arrow != null && arrow.PlayersOwn && arrow.ReportsHits && level.InFlight.Contains(arrow.Record)
                && fixture.Log.Exists(s => s.StartsWith("launch sound " + UWSoundEffectId.Miss + " ", StringComparison.Ordinal)
                    && s.EndsWith(" follows", StringComparison.Ordinal)), true);
            MissileCheck(name + "the player's arrow starts out of his reach (no contact at the launch)",
                arrow != null && !arrow.TouchingPlayer, true);

            // A missile launched where the player stands touches him; that contact does not strike.
            UWFlight atFeet = fixture.Missiles.LaunchFromSpot(MissileArrow, tileX, tileY, 4, 4, floorZ + 8, 0x40, 0,
                data.GameData.ObjectProperties.GetRangedSpeed(MissileArrow), 5, UWDamageTypes.Missile, -1);

            MissileCheck(name + "a missile launched where the player stands touches him", atFeet != null && atFeet.TouchingPlayer, true);

            // THE WALK-IN: no hit while the launch's contact lasts; then one, none again within the interval, one after it.
            fixture.Log.Clear();
            fixture.Fake.BlowLines.Clear();
            fixture.Missiles.HitPlayerWalkingIn(atFeet);

            int afterTouch = fixture.Fake.BlowLines.Count;

            atFeet.TouchingPlayer = false;
            fixture.Missiles.HitPlayerWalkingIn(atFeet);

            int afterFirst = fixture.Fake.BlowLines.Count;

            fixture.Missiles.HitPlayerWalkingIn(atFeet);

            int afterSecond = fixture.Fake.BlowLines.Count;

            fixture.Session.Schedule.Advance(UWMissileHitRules.WalkInHitIntervalTicks, true);
            fixture.Missiles.HitPlayerWalkingIn(atFeet);

            MissileCheck(name + "walk-in: not while touching at the launch, then once per interval",
                afterTouch == 0 && afterFirst > 0 && afterSecond == afterFirst && fixture.Fake.BlowLines.Count > afterSecond, true,
                afterTouch + "/" + afterFirst + "/" + afterSecond + "/" + fixture.Fake.BlowLines.Count);

            // THE STRIKE ON THE PLAYER: his blow, missile_thwack's and do_damage's sounds, the loner bit, the hit's tick.
            fixture.Log.Clear();
            fixture.Fake.BlowLines.Clear();
            arrow.Record.Loner = false;

            bool gone = fixture.Missiles.StrikePlayer(arrow);

            MissileCheck(name + "a missile strikes the player: his blow, two hit sounds, loner, the tick",
                !gone && fixture.Fake.BlowLines.Exists(s => s.StartsWith("player takes", StringComparison.Ordinal))
                && fixture.Log.FindAll(s => s.StartsWith("sound " + UWSoundEffectId.HitPlayer, StringComparison.Ordinal)).Count == 2
                && arrow.Record.Loner && arrow.LastPlayerHitTick == fixture.Session.Schedule.Now, true,
                string.Join("; ", fixture.Fake.BlowLines));

            // THE STRIKE ON A CREATURE: charged to the player (owner 1), two sounds in the first game and one in the second,
            // reported to his shooter when it leaves a trace; a body that takes no blows is passed over.
            UWCreatureActor target = fixture.Session.World.Actors.Count > 0 ? fixture.Session.World.Actors.Active[0] : null;

            if (target != null)
            {
                fixture.Log.Clear();
                fixture.Fake.BlowLines.Clear();
                arrow.Record.ZPos = target.Npc.ZPos;
                fixture.Missiles.StrikeCreature(arrow, target);

                int sounds = fixture.Log.FindAll(s => s.StartsWith("sound " + UWSoundEffectId.HitCritter + " at creature", StringComparison.Ordinal)).Count;
                bool trace = fixture.Log.Exists(s => s.StartsWith("trace on " + target.Index, StringComparison.Ordinal));
                bool report = fixture.Log.Exists(s => s == "report creature " + target.Index);

                MissileCheck(name + "a missile strikes a creature: its blow by the player, the hit sounds, the report with the trace",
                    fixture.Fake.BlowLines.Count == 1 && fixture.Fake.BlowLines[0].EndsWith(" by 1", StringComparison.Ordinal)
                    && sounds == (fixture.Session.Game.Facts.Combat.MissileDamageSounds ? 2 : 1) && report == trace && arrow.Record.Loner, true,
                    string.Join("; ", fixture.Fake.BlowLines) + ", " + sounds + " sounds, trace " + trace);

                fixture.Fake.BlowLines.Clear();
                fixture.NoBlows.Add(target.Index);
                fixture.Missiles.StrikeCreature(arrow, target);
                fixture.NoBlows.Clear();

                Check.Int(name + "a body that takes no blows is passed over", fixture.Fake.BlowLines.Count, 0);
            }

            // THE STRIKE ON AN OBJECT: a door's blow, its flash at the missile's height, the impact at the picture; the orb rock
            // smashes the orb only.
            UWObject door = new UWObject(UWObjectIds.FirstDoor) { ZPos = floorZ };

            fixture.Log.Clear();
            fixture.Fake.BlowLines.Clear();
            fixture.Missiles.StrikeObject(arrow, door);

            MissileCheck(name + "a missile strikes a door: its blow, the report of the flash",
                fixture.Fake.BlowLines.Count == 1 && fixture.Log.Exists(s => s.StartsWith("report object 0x140", StringComparison.Ordinal)), true,
                string.Join("; ", fixture.Log));

            UWFlight rock = fixture.Missiles.LaunchFromSpot(UWObjectMechanics.OrbRockObjectId, tileX, tileY, 4, 4, floorZ + 8, 0, 0, 4,
                0, UWDamageTypes.Physical, -1);

            if (rock != null)
            {
                fixture.Log.Clear();

                bool struckOther = fixture.Missiles.StrikeObject(rock, door);
                bool orb = fixture.Missiles.StrikeObject(rock, new UWObject(UWObjectMechanics.TyballOrbObjectId));

                MissileCheck(name + "the orb rock smashes the orb, nothing else", !struckOther && orb
                    && fixture.Log.FindAll(s => s == "orb smashed").Count == 1, true);
            }

            // THE BLAST: the tile struck with the fireball's dice, charged by the owner byte (1 the player, a creature's index, 0
            // nobody), the impact at the record, the flames, the player's own impact sound.
            UWFlight fireball = fixture.Missiles.LaunchFromSpot(MissileFireball, tileX, tileY, 4, 4, floorZ + 8, 0, 0, 4,
                data.GameData.ObjectProperties.GetRangedDamage(MissileFireball), UWDamageTypes.Fire, UWRunicMagic.GetProjectileImpactId(MissileFireball));

            if (fireball != null)
            {
                string BlastBy(int owner)
                {
                    fixture.Log.Clear();
                    fixture.Missiles.ApplyBlast(fireball, tileX, tileY, owner);

                    string strike = fixture.Log.Find(s => s.StartsWith("strike ", StringComparison.Ordinal));

                    return strike != null ? strike.Substring(strike.LastIndexOf(" by ", StringComparison.Ordinal) + 4) : "none";
                }

                string byPlayer = BlastBy(1);
                bool impact = fixture.Log.Exists(s => s.StartsWith("impact ", StringComparison.Ordinal) && s.EndsWith(" at record", StringComparison.Ordinal));
                int flames = fixture.Log.FindAll(s => s.StartsWith("effect ", StringComparison.Ordinal)).Count;
                string byCreature = BlastBy(7);
                string byNobody = BlastBy(0);

                MissileCheck(name + "the fireball's blast: the attacker by the owner byte, the impact at the record, three to five flames",
                    byPlayer == UWCritterBrain.PlayerIndex.ToString() && byCreature == "7" && byNobody == UWBlow.NoBlastAttacker.ToString()
                    && impact && flames >= 3 && flames <= 5, true,
                    byPlayer + "/" + byCreature + "/" + byNobody + ", impact " + impact + ", " + flames + " flames");
            }

            // A DAMAGE TRAP'S STRIKE on a thing in flight: destroyed, it becomes the game's debris and flies on as the same
            // record (the second game's at remove_object's 0x28); a bag is left alone.
            UWObject obj = data.GameData.ObjectFactory.Create(0x20);
            UWFlight thrown = fixture.Missiles.LaunchFromPlayer(obj, obj.ID, UWSpot.FromEighths(fixture.PlayerX8, fixture.PlayerY8,
                floorZ), 0, 0x40, 2, 0x0F, UWAttackResolution.NoMissileDamage, UWDamageTypes.Missile, -1, 1);

            if (thrown != null)
            {
                int index = thrown.Record.Index;

                fixture.Log.Clear();
                fixture.Missiles.StrikeThing(index, 255, 4);

                UWFlight after = fixture.MobileWorld.FlightAt(index);
                bool endedOld = fixture.Log.Contains("end " + index);

                MissileCheck(name + "a damage trap destroys a thing in flight: the debris flies on as the same record",
                    endedOld && (after == null || (after.Record == thrown.Record && IsDebris(fixture, after.Record.Object.ID, data)
                        && (fixture.Session.Game.Facts.Motion.ImpactWearUndone || after.Record.Hp == fixture.Session.Game.Facts.Combat.DebrisQuality))),
                    true, after != null ? "0x" + after.Record.Object.ID.ToString("X") + " hp " + after.Record.Hp : "gone");
            }

            UWObject bag = data.GameData.ObjectFactory.Create(0x80);
            UWFlight bagFlight = fixture.Missiles.LaunchFromPlayer(bag, bag.ID, UWSpot.FromEighths(fixture.PlayerX8, fixture.PlayerY8,
                floorZ), 0, 0xC0, 2, 0x0F, UWAttackResolution.NoMissileDamage, UWDamageTypes.Missile, -1, 1);

            if (bagFlight != null)
            {
                fixture.Missiles.StrikeThing(bagFlight.Record.Index, 255, 4);

                MissileCheck(name + "a bag in flight is left alone by the damage trap", bagFlight.Record.Object.ID == 0x80
                    && fixture.MobileWorld.FlightAt(bagFlight.Record.Index) == bagFlight, true);
            }

            // THE QUAKE'S BOULDER: the record the golden trace builds by hand, with the same generator.
            MissileFixture other = BuildMissileFixture(data, level, game);
            UWFlight boulder = other.Missiles.DropBoulder(UWObjectIds.MediumBoulder, tileX, tileY);
            UWOriginalRandom random = new UWOriginalRandom(0x1234);
            int heading = random.Next() & 0xFF;
            int speed = (random.Next() & 3) + 2;
            int period = (random.Next() % 3) + 1;
            int phase = random.Next() & 3;

            MissileCheck(name + "the quake's boulder: below the ceiling at 3/3, its heading, speed, period and phase from the generator",
                boulder != null && boulder.Record.ZPos == UWMissileWorld.BoulderSpawnZPos && boulder.Record.XPos == 3
                && boulder.Record.YPos == 3 && boulder.Record.HeadingByte == heading && boulder.Record.SpeedByte == speed
                && boulder.Record.Period == period && boulder.Record.Phase == phase && boulder.Record.Hp == 0x3F, true);

            // THE SECOND GAME'S SATELLITE meets its own source: no hit, its collided bit cleared.
            if (game == UWGame.Uw2)
            {
                UWCreatureActor caster = target;
                UWFlight satellite = caster != null ? other.Missiles.LaunchSatellite((caster.Npc.RecordTileX << 3) + 4,
                    (caster.Npc.RecordTileY << 3) + 4, caster.Npc.ZPos + 8, 0, 4, caster.Index) : null;

                if (satellite != null)
                {
                    other.Fake.BlowLines.Clear();
                    satellite.Record.CollidedWithMobile = true;

                    bool hit = other.Missiles.MissileHits(satellite.Record.Index, caster.Index);

                    MissileCheck(name + "the magic satellite strikes not its own caster", !hit && !satellite.Record.CollidedWithMobile
                        && other.Fake.BlowLines.Count == 0, true);
                }
                else
                {
                    Check.Pass(name + "the magic satellite", "no caster or no room on level 1: skipped");
                }
            }
        }
    }
}
