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
        /// THE MOBILE WORLD, THE CORE'S: UWMobileWorld on every level of both
        /// games, with the creatures the level build makes joined in its order (UWLevelActors.BuildFrom) - per level the
        /// bodies of every tile as the collision scans see them, the closing door's test on every door and the player's blow
        /// probe at every creature, pinned in Pins/mobile-world.txt. Then its rules on the first level: the transient indices,
        /// a flight's mobile slot taken and given back, the bodies of flights and the player, the queues of the move triggers
        /// (the pacer's one firing per clock unit, one entry per mover), the touch at a launch, the second game's plates and
        /// the timers' clock. Re-record with --only MobileWorld --record when a change is meant.
        /// </summary>
        private void CheckMobileWorld(CheckContext context)
        {
            Check.Group("Mobile world (bodies of every tile, door and blow probes per level pinned; indices, flights, queues, plates)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    MobileWorldOf("uw1", context.Data, UWGame.Uw1, now);
                    MobileWorldRules(context.Data, UWGame.Uw1);
                }

                if (context.Uw2DataPath != null)
                    MobileWorldOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
                else
                    Check.Pass("mobile world: uw2", "no second game here: skipped");

                ComparePins(context, "mobile-world.txt", "mobile world", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The engine's side of a mobile world for the checks: the level, the data, a player put where a check
        /// wants him, and the motion world the probes' cores ask (its tiles and bodies the mobile world's).</summary>
        private sealed class MobileFixture : IUWMobileWorldHost, IUWMotionWorld
        {
            public UWMobileWorld Mobile;

            public UWLevel Level { get; set; }

            public UWGameSession Session { get; set; }

            public UWCommonObjectProperties Properties { get; set; }

            public UWTerrain Terrain { get; set; }

            public bool IsSecondGame { get; set; }

            /// <summary>The player, when HasPlayer: his spot in eighths and his feet's zpos.</summary>
            public bool HasPlayer;

            public int PlayerX8;

            public int PlayerY8;

            public int PlayerZ;

            public MobileFixture(DataImport data, UWLevel level, UWGameSession session, bool isUw2)
            {
                Level = level;
                Session = session;
                Properties = data.GameData.CommonObjectProperties;
                Terrain = data.GameData.Terrain;
                IsSecondGame = isUw2;
                Mobile = new UWMobileWorld(this, this);
            }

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

            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties properties) => new UWCharacterMotor(this, properties);

            public bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain)
                => Mobile.TryGetTile(tileX, tileY, out type, out floorNibble, out terrain);

            public void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into) => Mobile.GetBodiesInTile(tileX, tileY, into);

            public int Random() => 0;

            public void UseOnMover(int otherIndex, int moverIndex, int hitTileX, int hitTileY)
            {
            }

            public int TriggerMove(int moverIndex, int otherIndex, int hitTileX, int hitTileY) => 2;

            public bool MissileHits(int moverIndex, int otherIndex, int moverTileX, int moverTileY) => false;

            public void PushObject(int otherIndex, int heading, int speed, int vz, int hitTileX, int hitTileY)
            {
            }

            public void PlaySoundAt(int sound, int x8, int y8, int volume)
            {
            }
        }

        /// <summary>A session made current with the level's creatures joined as the level build makes them; the fixture on it.</summary>
        private MobileFixture MakeMobileFixture(DataImport data, UWLevel level, UWGame game)
        {
            UWGameSession session = new UWGameSession(data.GameData, 0x1234);

            Session = session;

            UWLevelActors actors = session.World.Actors;

            // With a world of the level, so every actor has its master-list index, as in the game.
            // The level build joins them in its walk (UWLevelActors.BuildFrom).
            actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, game, ActorWorld(data, level),
                session);

            return new MobileFixture(data, level, session, game == UWGame.Uw2);
        }

        private void MobileWorldOf(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int bodyCount = 0;
            int doorCount = 0;
            int blows = 0;
            List<UWMotionBody> bodies = new List<UWMotionBody>();

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MobileFixture fixture = MakeMobileFixture(data, level, game);
                UWMobileWorld mobile = fixture.Mobile;
                StringBuilder text = new StringBuilder();
                int levelBodies = 0;
                int levelCreatures = 0;
                int levelDoors = 0;
                int blockedCount = 0;
                List<UWObject> doors = new List<UWObject>();

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        bodies.Clear();
                        mobile.GetBodiesInTile(x, y, bodies);

                        if (bodies.Count > 0)
                            text.Append(x).Append('/').Append(y).Append(':');

                        foreach (UWMotionBody body in bodies)
                        {
                            levelBodies++;

                            if (body.IsCreature)
                                levelCreatures++;

                            text.Append(body.Index).Append(',').Append(body.ItemId).Append(',').Append(body.XPos).Append(',')
                                .Append(body.YPos).Append(',').Append(body.ZPos).Append(',').Append(body.IsMobile ? 'm' : 's')
                                .Append(body.IsCreature ? 'c' : 'o').Append(body.Direction).Append(';');
                        }

                        UWTile tile = level.GetTile(x, y);

                        if (tile != null && tile.ObjectsInTile != null)
                            foreach (UWObject obj in tile.ObjectsInTile)
                                if (obj != null && obj.ID >= 0x140 && obj.ID <= 0x14F)
                                    doors.Add(obj);
                    }
                }

                // The closing door's test on every door, as it stands in the level data.
                text.Append("|doors:");

                foreach (UWObject door in doors)
                {
                    bool blocked = mobile.ClosedDoorBlocked(door);

                    levelDoors++;

                    if (blocked)
                        blockedCount++;

                    text.Append(door.TileX).Append('/').Append(door.TileY).Append(blocked ? 'b' : 'f').Append(';');
                }

                // The player's blow probe at every creature: centred on its record, the player one tile west of it.
                text.Append("|blows:");

                int levelBlows = 0;
                int hits = 0;
                UWLevelActors actors = fixture.Session.World.Actors;

                for (int at = 0; at < actors.Count; at++)
                {
                    UWNpc npc = actors.Active[at].Npc;
                    int x8 = (npc.RecordTileX << 3) + npc.FineX;
                    int y8 = (npc.RecordTileY << 3) + npc.FineY;
                    int found = mobile.FindBlowTarget(x8, y8, npc.ZPos, 2, 24, x8 - 8, y8, out UWObject thingHit,
                        out UWCreatureActor hit);

                    levelBlows++;

                    if (thingHit != null || hit != null)
                        hits++;

                    text.Append(found).Append(hit != null ? "c" + hit.Index : thingHit != null ? "o" + thingHit.ID : "-").Append(';');
                }

                bodyCount += levelBodies;
                doorCount += levelDoors;
                blows += levelBlows;

                now[string.Format("{0} level {1:00}", gameName, levelIndex + 1)] = string.Format(
                    "{0} bodies ({1} creatures), {2} doors ({3} blocked), {4} blows ({5} hit), {6}", levelBodies, levelCreatures,
                    levelDoors, blockedCount, levelBlows, hits, GoldenHash(text.ToString()));
            }

            Check.Pass("mobile world: " + gameName, bodyCount + " bodies, " + doorCount + " doors tested, " + blows + " blow probes");
        }

        private void MobileWorldRules(DataImport data, UWGame game)
        {
            UWLevel level = data.Session.World.Levels[0];
            UWLevel other = data.Session.World.Levels.Count > 1 ? data.Session.World.Levels[1] : null;
            MobileFixture fixture = MakeMobileFixture(data, level, game);
            UWMobileWorld mobile = fixture.Mobile;
            UWObject lying = null;
            UWObject playerTrigger = null;
            UWObject thingTrigger = null;
            IUWTrapVariant traps = fixture.Session.Game.Traps;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null || obj is UWNpc)
                            continue;

                        if (lying == null && !traps.IsMoveTrigger(obj.ID))
                            lying = obj;

                        if (playerTrigger == null && traps.IsMoveTrigger(obj.ID) && traps.MaySetOff(obj, UWTrapRules.Setter.Player))
                            playerTrigger = obj;

                        if (thingTrigger == null && traps.IsMoveTrigger(obj.ID) && traps.MaySetOff(obj, UWTrapRules.Setter.Thing))
                            thingTrigger = obj;
                    }
                }
            }

            // THE TRANSIENT INDICES: the lying things from 4096, the same object the same index, a forgotten one a fresh index,
            // another level afresh; the flights from 1024.
            int first = mobile.StaticIndexOf(lying);

            Check.Int("mobile world: the first lying thing asked has index 4096", first, UWMobileWorld.FirstStaticIndex);
            Check.Int("mobile world: asked again, the same index", mobile.StaticIndexOf(lying), first);
            Check.Bool("mobile world: the index answers its object", mobile.StaticObjectAt(first) == lying, true);
            mobile.ForgetStatic(first);
            Check.Bool("mobile world: a forgotten index answers nothing", mobile.StaticObjectAt(first) == null, true);
            Check.Int("mobile world: the forgotten thing gets a fresh index", mobile.StaticIndexOf(lying), first + 1);
            Check.Int("mobile world: the first flight index is 1024", mobile.NewFlightIndex(), UWMobileWorld.FirstFlightIndex);
            Check.Int("mobile world: the next one 1025", mobile.NewFlightIndex(), UWMobileWorld.FirstFlightIndex + 1);
            Check.Bool("mobile world: creature indices lie between the player and the flights",
                !UWMobileWorld.IsCreatureIndex(1) && UWMobileWorld.IsCreatureIndex(2) && UWMobileWorld.IsCreatureIndex(1023)
                && !UWMobileWorld.IsCreatureIndex(1024) && UWMobileWorld.IsStaticIndex(4096) && !UWMobileWorld.IsStaticIndex(4095), true);

            if (other != null)
            {
                fixture.Level = other;
                Check.Int("mobile world: another level starts its indices afresh", mobile.StaticIndexOf(lying), UWMobileWorld.FirstStaticIndex);
                Check.Bool("mobile world: the old level's index answers nothing there", mobile.StaticObjectAt(first + 1) == null, true);
                fixture.Level = level;
            }

            // A FLIGHT holds a mobile slot while it flies and gives it back; at rest its old number is forgotten. Its body is in
            // its tile.
            int free = level.FreeMobileSlots.Count;
            UWObject arrow = UWObject.Clone(lying);
            UWMobileRecord record = new UWMobileRecord { Object = arrow, Index = mobile.NewFlightIndex(), TileX = lying.TileX,
                TileY = lying.TileY, XPos = 3, YPos = 4, ZPos = lying.ZPos };
            UWFlight flight = new UWFlight(record, 5, UWDamageTypes.Physical, -1, false, null, false);
            List<UWMotionBody> bodies = new List<UWMotionBody>();
            List<UWFlight> endedFlights = new List<UWFlight>();

            mobile.AddFlight(flight);

            int slot = record.Slot;

            Check.Bool("mobile world: a flight takes a mobile slot and is in flight",
                slot > 0 && level.Masterlist[slot] == arrow && level.InFlight.Contains(record)
                && level.FreeMobileSlots.Count == free - 1 && UWMobileWorld.HoldsSlot(level, record), true);
            Check.Bool("mobile world: FlightAt finds it by its index", mobile.FlightAt(record.Index) == flight, true);
            mobile.GetBodiesInTile(record.TileX, record.TileY, bodies);
            Check.Bool("mobile world: its body is among its tile's", bodies.Exists(b => b.Index == record.Index), true);
            mobile.EndFlight(record, false, ended => endedFlights.Add(ended));
            Check.Bool("mobile world: ended, its slot is free again and its picture told",
                record.Slot == 0 && !level.InFlight.Contains(record) && level.FreeMobileSlots.Count == free
                && endedFlights.Count == 1 && mobile.FlightCount == 0, true);

            mobile.AddFlight(flight);
            slot = record.Slot;
            mobile.EndFlight(record, true, null);
            Check.Bool("mobile world: come to rest, its old mobile number is forgotten", slot > 0 && level.Masterlist[slot] == null
                && record.Slot == 0, true);

            // A flight is the core's - without a picture it is still found and has its body, and only its
            // own end takes it off the list.
            mobile.AddFlight(flight);
            flight.View = null;
            bodies.Clear();
            mobile.GetBodiesInTile(record.TileX, record.TileY, bodies);
            Check.Bool("mobile world: a flight without a picture is found and has its body",
                mobile.FlightAt(record.Index) == flight && bodies.Exists(b => b.Index == record.Index), true);
            mobile.EndFlight(null, false, null);
            Check.Int("mobile world: another end leaves it on the list", mobile.FlightCount, 1);
            mobile.EndFlight(record, false, null);
            Check.Bool("mobile world: its own end takes it off", mobile.FlightCount == 0 && record.Slot == 0, true);

            // THE PLAYER is a body of his tile; his touch of a missile at its launch ends when he is out of its reach.
            fixture.HasPlayer = true;
            fixture.PlayerX8 = (record.TileX << 3) + 3;
            fixture.PlayerY8 = (record.TileY << 3) + 4;
            fixture.PlayerZ = record.ZPos;
            bodies.Clear();
            mobile.GetBodiesInTile(record.TileX, record.TileY, bodies);
            Check.Bool("mobile world: the player is a body of his tile", bodies.Exists(b => b.Index == UWMobileWorld.PlayerIndex), true);
            flight.TouchingPlayer = mobile.InPlayerReach(record);
            mobile.UpdatePlayerTouch(flight);
            Check.Bool("mobile world: a missile on the player touches him, and keeps touching while he stays", flight.TouchingPlayer, true);
            fixture.PlayerX8 += 24;
            mobile.UpdatePlayerTouch(flight);
            Check.Bool("mobile world: three tiles away the touch has ended", flight.TouchingPlayer, false);
            fixture.HasPlayer = false;

            // THE MOVE TRIGGERS: queued, fired once per batch and clock unit (the pacer), once per mover and trigger.
            if (playerTrigger != null)
            {
                List<UWObject> fired = new List<UWObject>();
                int triggerIndex = mobile.StaticIndexOf(playerTrigger);

                mobile.TriggerMove(UWMobileWorld.PlayerIndex, triggerIndex);
                mobile.TriggerMove(UWMobileWorld.PlayerIndex, triggerIndex);
                Check.Bool("mobile world: the player's move trigger waits", mobile.HasPendingPlayerTriggers, true);
                mobile.FirePlayerTriggers(trigger => fired.Add(trigger));
                Check.Int("mobile world: met twice, fired once", fired.Count, 1);
                mobile.TriggerMove(UWMobileWorld.PlayerIndex, triggerIndex);
                mobile.FirePlayerTriggers(trigger => fired.Add(trigger));
                Check.Int("mobile world: met again in the same clock unit, not fired", fired.Count, 1);
                Check.Bool("mobile world: and no longer waiting", mobile.HasPendingPlayerTriggers, false);
            }
            else
            {
                Check.Pass("mobile world: the player's move trigger", "none on this level: skipped");
            }

            if (thingTrigger != null)
            {
                List<string> fired = new List<string>();
                int triggerIndex = mobile.StaticIndexOf(thingTrigger);

                mobile.TriggerMove(2000, triggerIndex);
                mobile.TriggerMove(2000, triggerIndex);
                mobile.TriggerMove(2001, triggerIndex);
                Check.Int("mobile world: two things on one trigger wait once each", mobile.PendingOtherTriggers, 2);
                mobile.FireOtherTriggers((trigger, actor, thing) => fired.Add(thing + (actor != null ? "c" : "")));
                Check.Str("mobile world: fired with each thing as the one struck", string.Join(",", fired), "2000,2001");
            }
            else
            {
                Check.Pass("mobile world: a thing's move trigger", "none on this level: skipped");
            }

            Check.Int("mobile world: a lying thing that is no trigger queues nothing", mobile.TriggerMove(UWMobileWorld.PlayerIndex,
                mobile.StaticIndexOf(lying)) + (mobile.HasPendingPlayerTriggers ? 100 : 0), 2);

            // THE SECOND GAME'S PLATES: a move of the player's square is reported; after a set-up only the square he left.
            List<string> plates = new List<string>();
            UWSpot from = new UWSpot(new UWTilePos(10, 10), 3, 3, 16);
            UWSpot to = new UWSpot(new UWTilePos(11, 10), 3, 3, 16);
            Action<UWSpot, UWSpot, UWCreatureActor> moved = (was, now, actor) =>
            {
                if (actor == null)
                    plates.Add("moved " + was.Tile.X + ">" + now.Tile.X);
            };
            Action<UWSpot> setUp = was => plates.Add("set up from " + was.Tile.X);

            mobile.FollowPlates(from, moved, setUp);
            mobile.FollowPlates(from, moved, setUp);
            mobile.FollowPlates(to, moved, setUp);
            mobile.PlayerSetUp();
            mobile.FollowPlates(from, moved, setUp);
            mobile.FollowPlates(from, moved, setUp);
            Check.Str("mobile world: the plates follow the player, a set-up only leaves", string.Join(", ", plates),
                "moved 10>11, set up from 11");

            // THE TIMERS' CLOCK: a step per 0x40 PIT ticks, the rest carried, a clock set back starts afresh.
            Check.Str("mobile world: the timers' steps due", mobile.TimerStepsDue(1000) + " " + mobile.TimerStepsDue(1000 + 0x40 * 3 + 5)
                + " " + mobile.TimerStepsDue(1000 + 0x40 * 4) + " " + mobile.TimerStepsDue(500) + " " + mobile.TimerStepsDue(500 + 0x40),
                "0 3 1 0 1");
        }
    }
}
