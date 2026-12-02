using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE MOBILE WORLD, THE CORE'S (cleanup plan 2, phase D step W6, 2026-12-02): UWMobileWorld on every level of both
        /// games, with the creatures the level build makes joined in its order (UWLevelActors.PrepareFrom) - per level the
        /// bodies of every tile as the collision scans see them, the closing door's test on every door and the player's blow
        /// probe at every creature, pinned in Pins/mobile-world.txt. Then its rules on the first level: the transient indices,
        /// a flight's mobile slot taken and given back, the bodies of flights and the player, the queues of the move triggers
        /// (the pacer's one firing per clock unit, one entry per mover), the touch at a launch, the second game's plates and
        /// the timers' clock. Re-record with --only MobileWorld --record when a change is meant.
        /// </summary>
        private static void fCheckMobileWorld(CheckContext pOContext)
        {
            Check.Group("Mobile world (bodies of every tile, door and blow probes per level pinned; indices, flights, queues, plates)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fMobileWorldOf("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fMobileWorldRules(pOContext.Data, UWGame.Uw1);
                }

                if (pOContext.Uw2DataPath != null)
                    fMobileWorldOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
                else
                    Check.Pass("mobile world: uw2", "no second game here: skipped");

                fComparePins(pOContext, "mobile-world.txt", "mobile world", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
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

            public MobileFixture(DataImport pOData, UWLevel pOLevel, UWGameSession pOSession, bool pbSecondGame)
            {
                Level = pOLevel;
                Session = pOSession;
                Properties = pOData.CommonObjectProperties;
                Terrain = pOData.Terrain;
                IsSecondGame = pbSecondGame;
                Mobile = new UWMobileWorld(this, this);
            }

            public bool TryGetPlayerBody(out int piTileX, out int piTileY, out UWMotionBody pOBody)
            {
                piTileX = PlayerX8 >> 3;
                piTileY = PlayerY8 >> 3;
                pOBody = new UWMotionBody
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

            public bool TryGetPlayerEighths(out int piX8, out int piY8, out int piFeetZ)
            {
                piX8 = PlayerX8;
                piY8 = PlayerY8;
                piFeetZ = PlayerZ;

                return HasPlayer;
            }

            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties pOProperties) => new UWCharacterMotor(this, pOProperties);

            public bool TryGetTile(int piTileX, int piTileY, out int piType, out int piFloorNibble, out int piTerrain)
                => Mobile.TryGetTile(piTileX, piTileY, out piType, out piFloorNibble, out piTerrain);

            public void GetBodiesInTile(int piTileX, int piTileY, List<UWMotionBody> pOInto) => Mobile.GetBodiesInTile(piTileX, piTileY, pOInto);

            public int Random() => 0;

            public void UseOnMover(int piOtherIndex, int piMoverIndex, int piHitTileX, int piHitTileY)
            {
            }

            public int TriggerMove(int piMoverIndex, int piOtherIndex, int piHitTileX, int piHitTileY) => 2;

            public bool MissileHits(int piMoverIndex, int piOtherIndex, int piMoverTileX, int piMoverTileY) => false;

            public void PushObject(int piOtherIndex, int piHeading, int piSpeed, int piVz, int piHitTileX, int piHitTileY)
            {
            }

            public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume)
            {
            }
        }

        /// <summary>A session made current with the level's creatures joined as the level build makes them; the fixture on it.</summary>
        private static MobileFixture fMobileFixture(DataImport pOData, UWLevel pOLevel, UWGame peGame)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x1234);

            UWGameSession.MakeCurrent(lOSession);

            UWLevelActors lOActors = lOSession.World.Actors;

            // With a world of the level, so every actor has its master-list index, as in the game.
            lOActors.PrepareFrom(pOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, peGame, fActorWorld(pOData, pOLevel),
                lOSession);

            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = pOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject lOObject in lOTile.ObjectsInTile)
                    {
                        UWCreatureActor lOActor = lOActors.TakePrepared(lOObject);

                        if (lOActor != null)
                            lOActors.Join(lOActor);
                    }
                }
            }

            return new MobileFixture(pOData, pOLevel, lOSession, peGame == UWGame.Uw2);
        }

        private static void fMobileWorldOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liBodies = 0;
            int liDoors = 0;
            int liBlows = 0;
            List<UWMotionBody> lOBodies = new List<UWMotionBody>();

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);
                UWMobileWorld lOMobile = lOFixture.Mobile;
                StringBuilder lOText = new StringBuilder();
                int liLevelBodies = 0;
                int liLevelCreatures = 0;
                int liLevelDoors = 0;
                int liBlocked = 0;
                List<UWObject> lODoors = new List<UWObject>();

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        lOBodies.Clear();
                        lOMobile.GetBodiesInTile(liX, liY, lOBodies);

                        if (lOBodies.Count > 0)
                            lOText.Append(liX).Append('/').Append(liY).Append(':');

                        foreach (UWMotionBody lOBody in lOBodies)
                        {
                            liLevelBodies++;

                            if (lOBody.IsCreature)
                                liLevelCreatures++;

                            lOText.Append(lOBody.Index).Append(',').Append(lOBody.ItemId).Append(',').Append(lOBody.XPos).Append(',')
                                .Append(lOBody.YPos).Append(',').Append(lOBody.ZPos).Append(',').Append(lOBody.IsMobile ? 'm' : 's')
                                .Append(lOBody.IsCreature ? 'c' : 'o').Append(lOBody.Direction).Append(';');
                        }

                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile != null && lOTile.ObjectsInTile != null)
                            foreach (UWObject lOObject in lOTile.ObjectsInTile)
                                if (lOObject != null && lOObject.ID >= 0x140 && lOObject.ID <= 0x14F)
                                    lODoors.Add(lOObject);
                    }
                }

                // The closing door's test on every door, as it stands in the level data.
                lOText.Append("|doors:");

                foreach (UWObject lODoor in lODoors)
                {
                    bool lbBlocked = lOMobile.ClosedDoorBlocked(lODoor);

                    liLevelDoors++;

                    if (lbBlocked)
                        liBlocked++;

                    lOText.Append(lODoor.TileX).Append('/').Append(lODoor.TileY).Append(lbBlocked ? 'b' : 'f').Append(';');
                }

                // The player's blow probe at every creature: centred on its record, the player one tile west of it.
                lOText.Append("|blows:");

                int liLevelBlows = 0;
                int liHits = 0;
                UWLevelActors lOActors = lOFixture.Session.World.Actors;

                for (int liAt = 0; liAt < lOActors.Count; liAt++)
                {
                    UWCritterRecord lORecord = lOActors.Active[liAt].Record;
                    int liX8 = (lORecord.TileX << 3) + lORecord.FineX;
                    int liY8 = (lORecord.TileY << 3) + lORecord.FineY;
                    int liFound = lOMobile.FindBlowTarget(liX8, liY8, lORecord.ZPos, 2, 24, liX8 - 8, liY8, out UWObject lOObject,
                        out UWCreatureActor lOHit);

                    liLevelBlows++;

                    if (lOObject != null || lOHit != null)
                        liHits++;

                    lOText.Append(liFound).Append(lOHit != null ? "c" + lOHit.Index : lOObject != null ? "o" + lOObject.ID : "-").Append(';');
                }

                liBodies += liLevelBodies;
                liDoors += liLevelDoors;
                liBlows += liLevelBlows;

                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format(
                    "{0} bodies ({1} creatures), {2} doors ({3} blocked), {4} blows ({5} hit), {6}", liLevelBodies, liLevelCreatures,
                    liLevelDoors, liBlocked, liLevelBlows, liHits, fGoldenHash(lOText.ToString()));
            }

            Check.Pass("mobile world: " + psGame, liBodies + " bodies, " + liDoors + " doors tested, " + liBlows + " blow probes");
        }

        private static void fMobileWorldRules(DataImport pOData, UWGame peGame)
        {
            UWLevel lOLevel = pOData.Levels[0];
            UWLevel lOOther = pOData.Levels.Count > 1 ? pOData.Levels[1] : null;
            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);
            UWMobileWorld lOMobile = lOFixture.Mobile;
            UWObject lOLying = null;
            UWObject lOPlayerTrigger = null;
            UWObject lOThingTrigger = null;
            IUWTrapVariant lITraps = lOFixture.Session.Game.Traps;

            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = lOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject lOObject in lOTile.ObjectsInTile)
                    {
                        if (lOObject == null || lOObject is UWNpc)
                            continue;

                        if (lOLying == null && !lITraps.IsMoveTrigger(lOObject.ID))
                            lOLying = lOObject;

                        if (lOPlayerTrigger == null && lITraps.IsMoveTrigger(lOObject.ID) && lITraps.MaySetOff(lOObject, UWTrapRules.Setter.Player))
                            lOPlayerTrigger = lOObject;

                        if (lOThingTrigger == null && lITraps.IsMoveTrigger(lOObject.ID) && lITraps.MaySetOff(lOObject, UWTrapRules.Setter.Thing))
                            lOThingTrigger = lOObject;
                    }
                }
            }

            // THE TRANSIENT INDICES: the lying things from 4096, the same object the same index, a forgotten one a fresh index,
            // another level afresh; the flights from 1024.
            int liFirst = lOMobile.StaticIndexOf(lOLying);

            Check.Int("mobile world: the first lying thing asked has index 4096", liFirst, UWMobileWorld.FirstStaticIndex);
            Check.Int("mobile world: asked again, the same index", lOMobile.StaticIndexOf(lOLying), liFirst);
            Check.Bool("mobile world: the index answers its object", lOMobile.StaticObjectAt(liFirst) == lOLying, true);
            lOMobile.ForgetStatic(liFirst);
            Check.Bool("mobile world: a forgotten index answers nothing", lOMobile.StaticObjectAt(liFirst) == null, true);
            Check.Int("mobile world: the forgotten thing gets a fresh index", lOMobile.StaticIndexOf(lOLying), liFirst + 1);
            Check.Int("mobile world: the first flight index is 1024", lOMobile.NewFlightIndex(), UWMobileWorld.FirstFlightIndex);
            Check.Int("mobile world: the next one 1025", lOMobile.NewFlightIndex(), UWMobileWorld.FirstFlightIndex + 1);
            Check.Bool("mobile world: creature indices lie between the player and the flights",
                !UWMobileWorld.IsCreatureIndex(1) && UWMobileWorld.IsCreatureIndex(2) && UWMobileWorld.IsCreatureIndex(1023)
                && !UWMobileWorld.IsCreatureIndex(1024) && UWMobileWorld.IsStaticIndex(4096) && !UWMobileWorld.IsStaticIndex(4095), true);

            if (lOOther != null)
            {
                lOFixture.Level = lOOther;
                Check.Int("mobile world: another level starts its indices afresh", lOMobile.StaticIndexOf(lOLying), UWMobileWorld.FirstStaticIndex);
                Check.Bool("mobile world: the old level's index answers nothing there", lOMobile.StaticObjectAt(liFirst + 1) == null, true);
                lOFixture.Level = lOLevel;
            }

            // A FLIGHT holds a mobile slot while it flies and gives it back; at rest its old number is forgotten. Its body is in
            // its tile; a flight no longer shown counts as gone.
            int liFree = lOLevel.FreeMobileSlots.Count;
            UWObject lOArrow = UWObject.Clone(lOLying);
            UWMobileRecord lORecord = new UWMobileRecord { Object = lOArrow, Index = lOMobile.NewFlightIndex(), TileX = lOLying.TileX,
                TileY = lOLying.TileY, XPos = 3, YPos = 4, ZPos = lOLying.ZPos };
            UWFlight lOFlight = new UWFlight(lORecord, 5, UWDamageTypes.Physical, -1, null, null, false);
            List<UWMotionBody> lOBodies = new List<UWMotionBody>();
            List<UWFlight> lOEnded = new List<UWFlight>();

            lOMobile.AddFlight(lOFlight);

            int liSlot = lORecord.Slot;

            Check.Bool("mobile world: a flight takes a mobile slot and is in flight",
                liSlot > 0 && lOLevel.Masterlist[liSlot] == lOArrow && lOLevel.InFlight.Contains(lORecord)
                && lOLevel.FreeMobileSlots.Count == liFree - 1 && UWMobileWorld.HoldsSlot(lOLevel, lORecord), true);
            Check.Bool("mobile world: FlightAt finds it by its index", lOMobile.FlightAt(lORecord.Index) == lOFlight, true);
            lOMobile.GetBodiesInTile(lORecord.TileX, lORecord.TileY, lOBodies);
            Check.Bool("mobile world: its body is among its tile's", lOBodies.Exists(b => b.Index == lORecord.Index), true);
            lOMobile.EndFlight(lORecord, false, pOEnded => lOEnded.Add(pOEnded));
            Check.Bool("mobile world: ended, its slot is free again and its picture told",
                lORecord.Slot == 0 && !lOLevel.InFlight.Contains(lORecord) && lOLevel.FreeMobileSlots.Count == liFree
                && lOEnded.Count == 1 && lOMobile.FlightCount == 0, true);

            lOMobile.AddFlight(lOFlight);
            liSlot = lORecord.Slot;
            lOMobile.EndFlight(lORecord, true, null);
            Check.Bool("mobile world: come to rest, its old mobile number is forgotten", liSlot > 0 && lOLevel.Masterlist[liSlot] == null
                && lORecord.Slot == 0, true);

            lOMobile.AddFlight(lOFlight);
            lOMobile.IsShown = pOFlight => pOFlight != lOFlight;
            lOBodies.Clear();
            lOMobile.GetBodiesInTile(lORecord.TileX, lORecord.TileY, lOBodies);
            Check.Bool("mobile world: a flight no longer shown is not found and has no body",
                lOMobile.FlightAt(lORecord.Index) == null && !lOBodies.Exists(b => b.Index == lORecord.Index), true);
            lOMobile.EndFlight(null, false, null);
            Check.Int("mobile world: the next end takes the gone one off the list", lOMobile.FlightCount, 0);
            lOMobile.IsShown = pOFlight => pOFlight != null;
            lOLevel.InFlight.Remove(lORecord);
            lOLevel.ReleaseMobileSlotAt(lORecord.Slot);

            // THE PLAYER is a body of his tile; his touch of a missile at its launch ends when he is out of its reach.
            lOFixture.HasPlayer = true;
            lOFixture.PlayerX8 = (lORecord.TileX << 3) + 3;
            lOFixture.PlayerY8 = (lORecord.TileY << 3) + 4;
            lOFixture.PlayerZ = lORecord.ZPos;
            lOBodies.Clear();
            lOMobile.GetBodiesInTile(lORecord.TileX, lORecord.TileY, lOBodies);
            Check.Bool("mobile world: the player is a body of his tile", lOBodies.Exists(b => b.Index == UWMobileWorld.PlayerIndex), true);
            lOFlight.TouchingPlayer = lOMobile.InPlayerReach(lORecord);
            lOMobile.UpdatePlayerTouch(lOFlight);
            Check.Bool("mobile world: a missile on the player touches him, and keeps touching while he stays", lOFlight.TouchingPlayer, true);
            lOFixture.PlayerX8 += 24;
            lOMobile.UpdatePlayerTouch(lOFlight);
            Check.Bool("mobile world: three tiles away the touch has ended", lOFlight.TouchingPlayer, false);
            lOFixture.HasPlayer = false;

            // THE MOVE TRIGGERS: queued, fired once per batch and clock unit (the pacer), once per mover and trigger.
            if (lOPlayerTrigger != null)
            {
                List<UWObject> lOFired = new List<UWObject>();
                int liTrigger = lOMobile.StaticIndexOf(lOPlayerTrigger);

                lOMobile.TriggerMove(UWMobileWorld.PlayerIndex, liTrigger);
                lOMobile.TriggerMove(UWMobileWorld.PlayerIndex, liTrigger);
                Check.Bool("mobile world: the player's move trigger waits", lOMobile.HasPendingPlayerTriggers, true);
                lOMobile.FirePlayerTriggers(pOTrigger => lOFired.Add(pOTrigger));
                Check.Int("mobile world: met twice, fired once", lOFired.Count, 1);
                lOMobile.TriggerMove(UWMobileWorld.PlayerIndex, liTrigger);
                lOMobile.FirePlayerTriggers(pOTrigger => lOFired.Add(pOTrigger));
                Check.Int("mobile world: met again in the same clock unit, not fired", lOFired.Count, 1);
                Check.Bool("mobile world: and no longer waiting", lOMobile.HasPendingPlayerTriggers, false);
            }
            else
            {
                Check.Pass("mobile world: the player's move trigger", "none on this level: skipped");
            }

            if (lOThingTrigger != null)
            {
                List<string> lOFired = new List<string>();
                int liTrigger = lOMobile.StaticIndexOf(lOThingTrigger);

                lOMobile.TriggerMove(2000, liTrigger);
                lOMobile.TriggerMove(2000, liTrigger);
                lOMobile.TriggerMove(2001, liTrigger);
                Check.Int("mobile world: two things on one trigger wait once each", lOMobile.PendingOtherTriggers, 2);
                lOMobile.FireOtherTriggers((pOTrigger, pOActor, piThing) => lOFired.Add(piThing + (pOActor != null ? "c" : "")));
                Check.Str("mobile world: fired with each thing as the one struck", string.Join(",", lOFired), "2000,2001");
            }
            else
            {
                Check.Pass("mobile world: a thing's move trigger", "none on this level: skipped");
            }

            Check.Int("mobile world: a lying thing that is no trigger queues nothing", lOMobile.TriggerMove(UWMobileWorld.PlayerIndex,
                lOMobile.StaticIndexOf(lOLying)) + (lOMobile.HasPendingPlayerTriggers ? 100 : 0), 2);

            // THE SECOND GAME'S PLATES: a move of the player's square is reported; after a set-up only the square he left.
            List<string> lOPlates = new List<string>();
            UWSpot lOFrom = new UWSpot(new UWTilePos(10, 10), 3, 3, 16);
            UWSpot lOTo = new UWSpot(new UWTilePos(11, 10), 3, 3, 16);
            Action<UWSpot, UWSpot, UWCreatureActor> lfMoved = (pOWas, pONow, pOActor) =>
            {
                if (pOActor == null)
                    lOPlates.Add("moved " + pOWas.Tile.X + ">" + pONow.Tile.X);
            };
            Action<UWSpot> lfSetUp = pOWas => lOPlates.Add("set up from " + pOWas.Tile.X);

            lOMobile.FollowPlates(lOFrom, lfMoved, lfSetUp);
            lOMobile.FollowPlates(lOFrom, lfMoved, lfSetUp);
            lOMobile.FollowPlates(lOTo, lfMoved, lfSetUp);
            lOMobile.PlayerSetUp();
            lOMobile.FollowPlates(lOFrom, lfMoved, lfSetUp);
            lOMobile.FollowPlates(lOFrom, lfMoved, lfSetUp);
            Check.Str("mobile world: the plates follow the player, a set-up only leaves", string.Join(", ", lOPlates),
                "moved 10>11, set up from 11");

            // THE TIMERS' CLOCK: a step per 0x40 PIT ticks, the rest carried, a clock set back starts afresh.
            Check.Str("mobile world: the timers' steps due", lOMobile.TimerStepsDue(1000) + " " + lOMobile.TimerStepsDue(1000 + 0x40 * 3 + 5)
                + " " + lOMobile.TimerStepsDue(1000 + 0x40 * 4) + " " + lOMobile.TimerStepsDue(500) + " " + lOMobile.TimerStepsDue(500 + 0x40),
                "0 3 1 0 1");
        }
    }
}
