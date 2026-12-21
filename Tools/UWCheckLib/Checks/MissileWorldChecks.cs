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
        /// THE MISSILES, THE CORE'S (cleanup plan 2, phase D step W7, 2026-12-02): UWMissileWorld on every level of both games,
        /// over the core's mobile world with the creatures the level build makes - every creature shoots an arrow along its
        /// facing, every fourth one a fireball too, and each flies on the clock until it ends; what the missiles asked of the
        /// view and the world (the picture, the sounds, the impacts and flames, the blows, the blast) is pinned per level in
        /// Pins/missile-world.txt. Then the rules on the first level of each game: the player's launch from the spot handed in,
        /// the boulder's record, a damage trap's strike turning a thing in flight into debris (a bag left alone), the hits on a
        /// creature, the player and an object, the blast's attacker, the walk-in's touch and rate, and the second game's own
        /// satellite. Re-record with --only MissileWorld --record when a change is meant.
        /// </summary>
        private static void fCheckMissileWorld(CheckContext pOContext)
        {
            Check.Group("Missile world (creatures' arrows and fireballs per level pinned; launches, debris, hits, blast, walk-in)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fMissileWorldOf("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fMissileWorldRules("uw1", pOContext.Data, UWGame.Uw1);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    fMissileWorldOf("uw2", lOUw2, UWGame.Uw2, lONow);
                    fMissileWorldRules("uw2", lOUw2, UWGame.Uw2);
                }
                else
                {
                    Check.Pass("missile world: uw2", "no second game here: skipped");
                }

                fComparePins(pOContext, "missile-world.txt", "missile world", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>
        /// FLIGHTS WITHOUT PICTURES (cleanup plan 2, phase G step G-a2, 2026-12-17): a flight is the core's. With a view that
        /// makes no picture a flight is launched, found, flown to its end, forgotten at a level change and resumed, and ended
        /// with the rest; a new one is refused in a solid tile and in a level without a free mobile slot (after one tidying,
        /// Obj_GarbageCollect(3, 5)) and made again once a slot is free.
        /// </summary>
        private static void fCheckFlightsWithoutPictures(CheckContext pOContext)
        {
            Check.Group("Flights without pictures (G-a2: a flight is the core's; the room for a new one)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fFlightsWithoutPictures("uw1", pOContext.Data, UWGame.Uw1);

                if (pOContext.Uw2DataPath != null)
                    fFlightsWithoutPictures("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2);
                else
                    Check.Pass("flights without pictures: uw2", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static void fFlightsWithoutPictures(string psGame, DataImport pOData, UWGame peGame)
        {
            UWLevel lOLevel = pOData.Levels != null && pOData.Levels.Count > 0 ? pOData.Levels[0] : null;

            if (lOLevel == null)
                return;

            int liTileX = peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileX : fGoldenMiddleOpenTile(lOLevel) % UWWorldScale.TilesPerAxis;
            int liTileY = peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileY : fGoldenMiddleOpenTile(lOLevel) / UWWorldScale.TilesPerAxis;
            UWTile lOStart = lOLevel.GetTile(liTileX, liTileY);
            int liFloorZ = lOStart != null ? ((lOStart.FloorHeight >> 4) & 0xF) * 8 : 0;
            int liSpeed = pOData.ObjectProperties.GetRangedSpeed(MissileArrow);
            string lsName = "flights without pictures: " + psGame + " ";
            MissileFixture lOFixture = fMissileFixture(pOData, lOLevel, peGame);
            UWCritterClock lOClock = new UWCritterClock();
            UWMobileWorld lOMobile = lOFixture.MobileWorld;

            lOFixture.NoPictures = true;

            UWFlight fLaunch(int piTileX, int piTileY)
            {
                return lOFixture.Missiles.LaunchFromSpot(MissileArrow, piTileX, piTileY, 4, 4, liFloorZ + 8, 0x40, 0, liSpeed, 5,
                    UWDamageTypes.Missile, -1);
            }

            // LAUNCHED AND FLOWN TO ITS END without a picture.
            UWFlight lOArrow = fLaunch(liTileX, liTileY);

            fMissileCheck(lsName + "a trap's arrow flies with no picture: on the list, in the level's flights, in its slot",
                lOArrow != null && lOArrow.View == null && lOMobile.FlightAt(lOArrow.Record.Index) == lOArrow
                && lOLevel.InFlight.Contains(lOArrow.Record) && UWMobileWorld.HoldsSlot(lOLevel, lOArrow.Record), true);

            if (lOArrow != null)
            {
                int liFrames = fMissileFly(lOFixture, lOClock);

                fMissileCheck(lsName + "it flies to its end: off the list and the level's flights, its end told",
                    lOMobile.FlightCount == 0 && !lOLevel.InFlight.Contains(lOArrow.Record)
                    && lOFixture.Log.Contains("end " + lOArrow.Record.Index), true, liFrames + " frames");
            }

            // A LEVEL CHANGE: forgotten, kept in the level's data, resumed without a picture, ended with the rest.
            UWFlight lOKept = fLaunch(liTileX, liTileY);

            if (lOKept != null)
            {
                UWMobileRecord lOKeptRecord = lOKept.Record;

                lOMobile.ForgetFlights();

                bool lbForgotten = lOMobile.FlightCount == 0 && lOLevel.InFlight.Contains(lOKeptRecord);

                lOFixture.Missiles.ResumeFlights(lOLevel);

                bool lbResumed = lOMobile.FlightCount == 1 && lOMobile.FlightAt(lOKeptRecord.Index) != null
                    && lOMobile.FlightAt(lOKeptRecord.Index).View == null;

                lOFixture.Log.Clear();
                lOMobile.EndAllFlights(lOFixture.EndView);

                fMissileCheck(lsName + "a level change forgets it, the level keeps it, it resumes and ends with the rest",
                    lbForgotten && lbResumed && lOMobile.FlightCount == 0 && lOFixture.Log.Contains("end " + lOKeptRecord.Index), true);

                lOLevel.InFlight.Remove(lOKeptRecord);
                lOLevel.ReleaseMobileSlotAt(lOKeptRecord.Slot);
                lOKeptRecord.Slot = 0;
            }

            // NO ROOM IN A SOLID TILE.
            int liSolid = -1;

            for (int liAt = 0; liAt < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && liSolid < 0; liAt++)
            {
                UWTile lOTile = lOLevel.GetTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);

                if (lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.solid)
                    liSolid = liAt;
            }

            lOFixture.Log.Clear();

            fMissileCheck(lsName + "no flight starts in a solid tile", liSolid >= 0
                && fLaunch(liSolid % UWWorldScale.TilesPerAxis, liSolid / UWWorldScale.TilesPerAxis) == null
                && !lOFixture.Log.Exists(s => s.StartsWith("show ", StringComparison.Ordinal)), true);

            // NO ROOM IN A LEVEL WITHOUT A FREE MOBILE SLOT: one tidying (range 3, five at most), refused; a slot freed, made.
            List<int> lOTaken = new List<int>();

            while (lOLevel.FreeMobileSlots != null && lOLevel.FreeMobileSlots.Count > 0 && lOTaken.Count < UWLevArkLayout.MobileCount)
            {
                if (lOLevel.TryPlaceInFreeMobileSlot(new UWObject(MissileArrow), out int liSlot))
                    lOTaken.Add(liSlot);
            }

            lOFixture.Log.Clear();

            UWFlight lOInFull = fLaunch(liTileX, liTileY);
            bool lbTidied = lOFixture.Log.Contains("cull " + UWObjectLimitRules.CullRange + "/" + UWObjectLimitRules.MobileCullLimit);

            fMissileCheck(lsName + "a full level: tidied once, then the missile is refused",
                lOTaken.Count > 0 && lOInFull == null && lbTidied && !lOFixture.Log.Exists(s => s.StartsWith("show ", StringComparison.Ordinal)),
                true, lOTaken.Count + " slots taken");

            if (lOTaken.Count > 0)
            {
                lOLevel.ReleaseMobileSlotAt(lOTaken[lOTaken.Count - 1]);
                lOTaken.RemoveAt(lOTaken.Count - 1);
                lOFixture.Log.Clear();

                UWFlight lOOneFree = fLaunch(liTileX, liTileY);

                fMissileCheck(lsName + "one slot free: the missile is made in it, nothing tidied",
                    lOOneFree != null && UWMobileWorld.HoldsSlot(lOLevel, lOOneFree.Record)
                    && !lOFixture.Log.Exists(s => s.StartsWith("cull ", StringComparison.Ordinal)), true);

                if (lOOneFree != null)
                    lOMobile.EndFlight(lOOneFree.Record, false, null);
            }

            foreach (int liSlot in lOTaken)
                lOLevel.ReleaseMobileSlotAt(liSlot);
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

            private readonly DataImport mOData;

            private UWOriginalRandom mORandom = new UWOriginalRandom(0x1234);

            public bool HasPlayer;

            /// <summary>The view makes no picture (G-a2's group): the flights must live without one.</summary>
            public bool NoPictures;

            public int PlayerX8;

            public int PlayerY8;

            public int PlayerZ;

            public int Phase;

            public object Shooter;

            public readonly HashSet<int> NoBlows = new HashSet<int>();

            public UWDjinnRulesUw2.BottleOutcome Bottle = UWDjinnRulesUw2.BottleOutcome.NotTheBottle;

            public MissileFixture(DataImport pOData, UWLevel pOLevel, UWGameSession pOSession, bool pbSecondGame)
            {
                mOData = pOData;
                Level = pOLevel;
                Session = pOSession;
                Properties = pOData.CommonObjectProperties;
                Terrain = pOData.Terrain;
                IsSecondGame = pbSecondGame;
                MobileWorld = new UWMobileWorld(this, this);
                Motion = new UWMobileObjectMotion(this, this, pOData.CommonObjectProperties);
                Missiles = new UWMissileWorld(this);
                Fake = new FakeWorld(Log) { Data = pOData, Level = pOLevel, SessionOf = pOSession };
            }

            // ------------------------------------------------- IUWMobileWorldHost

            public UWLevel Level { get; }

            public UWGameSession Session { get; }

            public UWCommonObjectProperties Properties { get; }

            public UWTerrain Terrain { get; }

            public bool IsSecondGame { get; }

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

            // ------------------------------------------------- IUWMotionWorld

            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties pOProperties) => new UWCharacterMotor(this, pOProperties);

            public bool TryGetTile(int piTileX, int piTileY, out int piType, out int piFloorNibble, out int piTerrain)
                => MobileWorld.TryGetTile(piTileX, piTileY, out piType, out piFloorNibble, out piTerrain);

            public void GetBodiesInTile(int piTileX, int piTileY, List<UWMotionBody> pOInto) => MobileWorld.GetBodiesInTile(piTileX, piTileY, pOInto);

            public int Random() => mORandom.Next();

            public void UseOnMover(int piOtherIndex, int piMoverIndex, int piHitTileX, int piHitTileY)
            {
                if (!Missiles.WalkedInto(piOtherIndex, piMoverIndex))
                    Log.Add("rune " + piOtherIndex + " by " + piMoverIndex);
            }

            public int TriggerMove(int piMoverIndex, int piOtherIndex, int piHitTileX, int piHitTileY) => 2;

            public bool MissileHits(int piMoverIndex, int piOtherIndex, int piMoverTileX, int piMoverTileY)
                => Missiles.MissileHits(piMoverIndex, piOtherIndex);

            public void PushObject(int piOtherIndex, int piHeading, int piSpeed, int piVz, int piHitTileX, int piHitTileY)
            {
                Log.Add("push " + piOtherIndex + " heading " + piHeading + " speed " + piSpeed + " vz " + piVz);

                UWFlight lOFlight = MobileWorld.FlightAt(piOtherIndex);

                if (lOFlight != null)
                    UWMobileObjectMotion.Push(lOFlight.Record, piHeading, piSpeed, piVz);
            }

            public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume)
            {
                Log.Add("sound " + piSound + " at " + piX8 + "/" + piY8 + " volume " + piVolume);
            }

            // ------------------------------------------------- IUWMobileObjectHost

            public int DungeonLevel => 1;

            public int ClockPhase => Phase;

            public void MoveToTile(UWMobileRecord pORecord, int piOldTileX, int piOldTileY, int piNewTileX, int piNewTileY)
            {
            }

            public bool DamageSelf(UWMobileRecord pORecord, int piDamage, int piType) => Missiles.DamageSelf(pORecord, piDamage, piType);

            public void PlaySoundAtObject(int piSound, UWMobileRecord pORecord, int piVolume)
            {
                Log.Add("sound " + piSound + " at flight " + pORecord.Index + " volume " + piVolume);
            }

            public void Splash(UWMobileRecord pORecord)
            {
                Log.Add("splash " + pORecord.Index);
            }

            public bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY) => false;

            public void OnDemoted(UWMobileRecord pORecord)
            {
                Log.Add("demoted " + pORecord.Index);
            }

            public int Detonate(UWMobileRecord pORecord, int piTileX, int piTileY, int piOwner) => Missiles.Detonate(pORecord, piTileX, piTileY, piOwner);

            public void Remove(UWMobileRecord pORecord)
            {
                Log.Add("removed " + pORecord.Index);
                MobileWorld.EndFlight(pORecord, false, EndView);
            }

            public void PlaceAtRest(UWMobileRecord pORecord, int piOctant, int piQuality)
            {
                Log.Add("rest " + pORecord.Index + " 0x" + pORecord.ItemId.ToString("X") + " at " + pORecord.TileX + "/" + pORecord.TileY
                    + " eighth " + pORecord.XPos + "/" + pORecord.YPos + " z" + pORecord.ZPos + " octant " + piOctant + " quality " + piQuality);
                MobileWorld.EndFlight(pORecord, true, EndView);
            }

            public void ShowEffectAtObject(int piEffectObjectId, UWMobileRecord pORecord, int piFrames)
            {
                Log.Add("trail " + piEffectObjectId + " frames " + piFrames);
            }

            public bool TryGetSourceSpot(int piIndex, out int piX8, out int piY8, out int piZ)
            {
                piX8 = 0;
                piY8 = 0;
                piZ = 0;

                if (piIndex == UWMobileWorld.PlayerIndex)
                {
                    piX8 = PlayerX8;
                    piY8 = PlayerY8;
                    piZ = PlayerZ;

                    return HasPlayer;
                }

                UWCreatureActor lOActor = MobileWorld.ActorAt(piIndex);

                if (lOActor == null || lOActor.Record == null)
                    return false;

                piX8 = (lOActor.Record.TileX << 3) + lOActor.Record.FineX;
                piY8 = (lOActor.Record.TileY << 3) + lOActor.Record.FineY;
                piZ = lOActor.Record.ZPos;

                return true;
            }

            // ------------------------------------------------- IUWMissileWorldHost

            public IUWWorld World => Fake;

            public DataImport Data => mOData;

            public UWMobileWorld Mobile => MobileWorld;

            public UWMobileObjectMotion ObjectMotion => Motion;

            public object PlayersShooter => Shooter;

            public UWPlayerVitals PlayersVitals => null;

            public bool TryGetPlayerDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ)
            {
                pIDefender = new UWFixedDefender(UWDefenderKind.Player);
                piFeetZ = PlayerZ;
                piBodyHeightZ = 24;

                return HasPlayer;
            }

            public void ShowFlight(UWFlight pOFlight)
            {
                UWMobileRecord lORecord = pOFlight.Record;

                if (!NoPictures)
                    pOFlight.View = pOFlight;

                Log.Add("show " + lORecord.Index + " 0x" + lORecord.ItemId.ToString("X") + " at " + lORecord.TileX + "/" + lORecord.TileY
                    + " eighth " + lORecord.XPos + "/" + lORecord.YPos + " z" + lORecord.ZPos + " heading " + lORecord.HeadingByte
                    + " speed " + lORecord.SpeedByte + " hp " + lORecord.Hp + " owner " + lORecord.Owner);
            }

            public void EndView(UWFlight pOFlight)
            {
                Log.Add("end " + pOFlight.Record.Index);
                pOFlight.View = null;
            }

            public void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows)
            {
                Log.Add("launch sound " + piSound + " volume " + piVolume + (pbFollows ? " follows" : string.Empty));
            }

            public void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord)
            {
                Log.Add("impact " + piEffectObjectId + " of " + pOFlight.Record.Index + (pbAtRecord ? " at record" : " at picture"));
            }

            public void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord)
            {
                Log.Add("sound " + piSound + " at " + pOFlight.Record.Index + (pbAtRecord ? " record" : " picture"));
            }

            public void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds)
            {
                Log.Add("smoke " + piEffectObjectId + " at " + pORecord.Index);
            }

            public bool CreatureTakesBlows(UWCreatureActor pOActor) => !NoBlows.Contains(pOActor.Index);

            public UWDamageTarget CreatureTarget(UWCreatureActor pOActor) => UWDamageTarget.Creature(pOActor.Index);

            public void PlaySoundAtCreature(UWCreatureActor pOActor, int piSound, int piVolume)
            {
                Log.Add("sound " + piSound + " at creature " + pOActor.Index + " volume " + piVolume);
            }

            public void ShowCreatureHit(UWCreatureActor pOActor, int piPart, int piDamage, int piMissileZ)
            {
                Log.Add("trace on " + pOActor.Index + " part " + piPart + " damage " + piDamage + " z" + piMissileZ);
            }

            public void ReportCreatureHit(UWFlight pOFlight, UWCreatureActor pOActor)
            {
                Log.Add("report creature " + pOActor.Index);
            }

            public bool TryGetObjectTarget(UWObject pOObject, out UWDamageTarget pOTarget)
            {
                bool lbBody = UWObjectIds.IsDoor(pOObject.ID);

                pOTarget = lbBody ? UWDamageTarget.ObjectOf(pOObject) : default;

                return lbBody;
            }

            public bool IsShownDoor(UWObject pOObject) => UWObjectIds.IsDoor(pOObject.ID);

            public void ReportObjectHit(UWFlight pOFlight, UWObject pOObject, int piHitZ)
            {
                Log.Add("report object 0x" + pOObject.ID.ToString("X") + " z" + piHitZ);
            }

            public void PlaySoundAtObject(UWFlight pOFlight, UWObject pOObject, int piSound, int piVolume)
            {
                Log.Add("sound " + piSound + " at object 0x" + pOObject.ID.ToString("X") + " volume " + piVolume);
            }

            public bool SmashOrb(UWFlight pOFlight, UWObject pOOrb)
            {
                Log.Add("orb smashed");

                return true;
            }

            public UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY) => Bottle;
        }

        /// <summary>A session made current with the level's creatures joined as the level build makes them; the fixture on it.</summary>
        private static MissileFixture fMissileFixture(DataImport pOData, UWLevel pOLevel, UWGame peGame)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x1234);

            UWGameSession.MakeCurrent(lOSession);

            UWLevelActors lOActors = lOSession.World.Actors;

            // The level build joins them in its walk (UWLevelActors.BuildFrom, phase G step G-f1a).
            lOActors.BuildFrom(pOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, peGame, fActorWorld(pOData, pOLevel),
                lOSession);

            return new MissileFixture(pOData, pOLevel, lOSession, peGame == UWGame.Uw2);
        }

        /// <summary>Runs the clock (two units a frame) until no flight is left, at most 30 seconds; the frames it took.</summary>
        private static int fMissileFly(MissileFixture pOFixture, UWCritterClock pOClock)
        {
            int liFrame = 0;

            while (pOFixture.MobileWorld.FlightCount > 0 && liFrame < 30 * 32)
            {
                pOClock.Advance(UWCritterRules.SlotPitTicks * 2, false);
                pOFixture.Phase = pOClock.Phase;
                pOFixture.MobileWorld.RunDue(pOFixture.Motion, pOClock, null);
                liFrame++;
            }

            return liFrame;
        }

        /// <summary>A check with its detail in the line either way.</summary>
        private static void fMissileCheck(string psName, bool pbActual, bool pbExpected, string psDetail = "")
        {
            if (pbActual == pbExpected)
                Check.Pass(psName, psDetail);
            else
                Check.Fail(psName, "expected " + pbExpected + ", got " + pbActual + (psDetail.Length > 0 ? ": " + psDetail : string.Empty));
        }

        /// <summary>The game's debris of the thrown thing 0x20 struck by type 4: UW1 rolls 0xD5 or 0xD6, UW2's is fixed.</summary>
        private static bool fIsDebris(MissileFixture pOFixture, int piId, DataImport pOData)
        {
            return pOFixture.IsSecondGame ? piId == pOFixture.Session.Game.Combat.DebrisOf(0x20, 4, pOData) : piId == 0xD5 || piId == 0xD6;
        }

        private const int MissileArrow = 0x12;

        private const int MissileFireball = 0x14;

        private static void fMissileWorldOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liLaunched = 0;
            int liBlows = 0;
            int liHits = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MissileFixture lOFixture = fMissileFixture(pOData, lOLevel, peGame);
                UWCritterClock lOClock = new UWCritterClock();
                List<UWCreatureActor> lOShooters = new List<UWCreatureActor>(lOFixture.Session.World.Actors.Active);
                int liLevelLaunched = 0;
                int liFrames = 0;
                int liFireballBase = pOData.ObjectProperties.GetRangedDamage(MissileFireball);
                int liFireballType = UWRunicMagic.GetProjectileDamageType(MissileFireball, pOData.ObjectProperties);

                for (int liAt = 0; liAt < lOShooters.Count; liAt++)
                {
                    UWCreatureActor lOShooter = lOShooters[liAt];

                    if (lOFixture.Missiles.LaunchFromCreature(lOShooter, MissileArrow, 0, 6, UWDamageTypes.Missile, -1) != null)
                        liLevelLaunched++;

                    liFrames += fMissileFly(lOFixture, lOClock);

                    if (liAt % 4 != 0)
                        continue;

                    if (lOFixture.Missiles.LaunchFromCreature(lOShooter, MissileFireball, 0, liFireballBase, liFireballType,
                        UWRunicMagic.GetProjectileImpactId(MissileFireball)) != null)
                        liLevelLaunched++;

                    liFrames += fMissileFly(lOFixture, lOClock);
                }

                int liLevelHits = lOFixture.Log.FindAll(s => s.StartsWith("sound 4 at creature", StringComparison.Ordinal)).Count;

                liLaunched += liLevelLaunched;
                liBlows += lOFixture.Fake.Blows.Count;
                liHits += liLevelHits;

                pONow[string.Format("{0} level {1:D2}", psGame, liLevel + 1)] = string.Format(
                    "{0} creatures, {1} launched, {2} frames, {3} calls {4}, {5} blows {6}", lOShooters.Count, liLevelLaunched, liFrames,
                    lOFixture.Log.Count, fGoldenHash(string.Join("|", lOFixture.Log)), lOFixture.Fake.Blows.Count,
                    fGoldenHash(string.Join("|", lOFixture.Fake.Blows)));
            }

            fMissileCheck(string.Format("missile world: {0} creatures' missiles fly and strike", psGame), liLaunched > 0 && liBlows > 0, true,
                liLaunched + " launched, " + liBlows + " blows, " + liHits + " creature hits");
        }

        /// <summary>The rules on the first level of a game.</summary>
        private static void fMissileWorldRules(string psGame, DataImport pOData, UWGame peGame)
        {
            UWLevel lOLevel = pOData.Levels != null && pOData.Levels.Count > 0 ? pOData.Levels[0] : null;

            if (lOLevel == null)
                return;

            int liTileX = peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileX : fGoldenMiddleOpenTile(lOLevel) % UWWorldScale.TilesPerAxis;
            int liTileY = peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileY : fGoldenMiddleOpenTile(lOLevel) / UWWorldScale.TilesPerAxis;
            UWTile lOStart = lOLevel.GetTile(liTileX, liTileY);
            int liFloorZ = lOStart != null ? ((lOStart.FloorHeight >> 4) & 0xF) * 8 : 0;
            string lsName = "missile world: " + psGame + " ";

            // THE PLAYER'S LAUNCH from the spot handed in: the record the motion core's launch makes from that spot (the golden
            // trace's launcher), the contact at the start, the launch sound following the picture, in the level's flights.
            MissileFixture lOFixture = fMissileFixture(pOData, lOLevel, peGame);
            object lOShooter = new object();

            lOFixture.HasPlayer = true;
            lOFixture.PlayerX8 = (liTileX << 3) + 4;
            lOFixture.PlayerY8 = (liTileY << 3) + 4;
            lOFixture.PlayerZ = liFloorZ;
            lOFixture.Shooter = lOShooter;

            UWFlight lOArrow = lOFixture.Missiles.LaunchFromPlayer(null, MissileArrow, UWSpot.FromEighths(lOFixture.PlayerX8, lOFixture.PlayerY8,
                liFloorZ), 0, 0x40, 0, pOData.ObjectProperties.GetRangedSpeed(MissileArrow), 5, UWDamageTypes.Missile, -1, lOShooter, 0x28);

            UWCommonObjectProperties.Entry lOPlayer;

            pOData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out lOPlayer);

            UWMobileRecord lOExpected = new UWMobileRecord { Object = UWObjectFactory.Create(MissileArrow, pOData.CommonObjectProperties), Index = 1024 };
            bool lbLaunched = new UWMobileObjectMotion(lOFixture, lOFixture, pOData.CommonObjectProperties).TryLaunch(lOExpected,
                new UWMobileObjectMotion.Launcher
                {
                    Index = 1, IsCreature = true, IsPlayer = true, TileX = liTileX, TileY = liTileY, XPos = 4, YPos = 4, ZPos = liFloorZ,
                    Octant = 2, FineHeadingBits = 0, Height = lOPlayer.Height, Radius = lOPlayer.Radius
                }, true, 0, 0, pOData.ObjectProperties.GetRangedSpeed(MissileArrow));

            fMissileCheck(lsName + "the player's arrow is launched from the spot handed in, as the core's launch makes it",
                lOArrow != null && lbLaunched && lOArrow.Record.TileX == lOExpected.TileX && lOArrow.Record.TileY == lOExpected.TileY
                && lOArrow.Record.FineX == lOExpected.FineX && lOArrow.Record.FineY == lOExpected.FineY
                && lOArrow.Record.FineZ == lOExpected.FineZ && lOArrow.Record.HeadingByte == lOExpected.HeadingByte
                && lOArrow.Record.Owner == UWMissileHitRules.PlayerOwner && lOArrow.Record.Hp == 0x28
                && lOArrow.Record.StaticHeading == lOArrow.Record.Octant, true);
            fMissileCheck(lsName + "the launch is the player's own, in the level's flights, its launch sound follows the picture",
                lOArrow != null && lOArrow.PlayersOwn && lOArrow.Shooter == lOShooter && lOLevel.InFlight.Contains(lOArrow.Record)
                && lOFixture.Log.Exists(s => s.StartsWith("launch sound " + UWSoundEffectId.Miss + " ", StringComparison.Ordinal)
                    && s.EndsWith(" follows", StringComparison.Ordinal)), true);
            fMissileCheck(lsName + "the player's arrow starts out of his reach (no contact at the launch)",
                lOArrow != null && !lOArrow.TouchingPlayer, true);

            // A missile launched where the player stands touches him; that contact does not strike.
            UWFlight lOAtFeet = lOFixture.Missiles.LaunchFromSpot(MissileArrow, liTileX, liTileY, 4, 4, liFloorZ + 8, 0x40, 0,
                pOData.ObjectProperties.GetRangedSpeed(MissileArrow), 5, UWDamageTypes.Missile, -1);

            fMissileCheck(lsName + "a missile launched where the player stands touches him", lOAtFeet != null && lOAtFeet.TouchingPlayer, true);

            // THE WALK-IN: no hit while the launch's contact lasts; then one, none again within the interval, one after it.
            lOFixture.Log.Clear();
            lOFixture.Fake.Blows.Clear();
            lOFixture.Missiles.HitPlayerWalkingIn(lOAtFeet);

            int liAfterTouch = lOFixture.Fake.Blows.Count;

            lOAtFeet.TouchingPlayer = false;
            lOFixture.Missiles.HitPlayerWalkingIn(lOAtFeet);

            int liAfterFirst = lOFixture.Fake.Blows.Count;

            lOFixture.Missiles.HitPlayerWalkingIn(lOAtFeet);

            int liAfterSecond = lOFixture.Fake.Blows.Count;

            lOFixture.Session.Schedule.Advance(UWMissileHitRules.WalkInHitIntervalTicks, true);
            lOFixture.Missiles.HitPlayerWalkingIn(lOAtFeet);

            fMissileCheck(lsName + "walk-in: not while touching at the launch, then once per interval",
                liAfterTouch == 0 && liAfterFirst > 0 && liAfterSecond == liAfterFirst && lOFixture.Fake.Blows.Count > liAfterSecond, true,
                liAfterTouch + "/" + liAfterFirst + "/" + liAfterSecond + "/" + lOFixture.Fake.Blows.Count);

            // THE STRIKE ON THE PLAYER: his blow, missile_thwack's and do_damage's sounds, the loner bit, the hit's tick.
            lOFixture.Log.Clear();
            lOFixture.Fake.Blows.Clear();
            lOArrow.Record.Loner = false;

            bool lbGone = lOFixture.Missiles.StrikePlayer(lOArrow);

            fMissileCheck(lsName + "a missile strikes the player: his blow, two hit sounds, loner, the tick",
                !lbGone && lOFixture.Fake.Blows.Exists(s => s.StartsWith("player takes", StringComparison.Ordinal))
                && lOFixture.Log.FindAll(s => s.StartsWith("sound " + UWSoundEffectId.HitPlayer, StringComparison.Ordinal)).Count == 2
                && lOArrow.Record.Loner && lOArrow.LastPlayerHitTick == lOFixture.Session.Schedule.Now, true,
                string.Join("; ", lOFixture.Fake.Blows));

            // THE STRIKE ON A CREATURE: charged to the player (owner 1), two sounds in the first game and one in the second,
            // reported to his shooter when it leaves a trace; a body that takes no blows is passed over.
            UWCreatureActor lOTarget = lOFixture.Session.World.Actors.Count > 0 ? lOFixture.Session.World.Actors.Active[0] : null;

            if (lOTarget != null)
            {
                lOFixture.Log.Clear();
                lOFixture.Fake.Blows.Clear();
                lOArrow.Record.ZPos = lOTarget.Record.ZPos;
                lOFixture.Missiles.StrikeCreature(lOArrow, lOTarget);

                int liSounds = lOFixture.Log.FindAll(s => s.StartsWith("sound " + UWSoundEffectId.HitCritter + " at creature", StringComparison.Ordinal)).Count;
                bool lbTrace = lOFixture.Log.Exists(s => s.StartsWith("trace on " + lOTarget.Index, StringComparison.Ordinal));
                bool lbReport = lOFixture.Log.Exists(s => s == "report creature " + lOTarget.Index);

                fMissileCheck(lsName + "a missile strikes a creature: its blow by the player, the hit sounds, the report with the trace",
                    lOFixture.Fake.Blows.Count == 1 && lOFixture.Fake.Blows[0].EndsWith(" by 1", StringComparison.Ordinal)
                    && liSounds == (lOFixture.Session.Game.Combat.MissileDamageSounds ? 2 : 1) && lbReport == lbTrace && lOArrow.Record.Loner, true,
                    string.Join("; ", lOFixture.Fake.Blows) + ", " + liSounds + " sounds, trace " + lbTrace);

                lOFixture.Fake.Blows.Clear();
                lOFixture.NoBlows.Add(lOTarget.Index);
                lOFixture.Missiles.StrikeCreature(lOArrow, lOTarget);
                lOFixture.NoBlows.Clear();

                Check.Int(lsName + "a body that takes no blows is passed over", lOFixture.Fake.Blows.Count, 0);
            }

            // THE STRIKE ON AN OBJECT: a door's blow, its flash at the missile's height, the impact at the picture; the orb rock
            // smashes the orb only.
            UWObject lODoor = new UWObject(UWObjectIds.FirstDoor) { ZPos = liFloorZ };

            lOFixture.Log.Clear();
            lOFixture.Fake.Blows.Clear();
            lOFixture.Missiles.StrikeObject(lOArrow, lODoor);

            fMissileCheck(lsName + "a missile strikes a door: its blow, the report of the flash",
                lOFixture.Fake.Blows.Count == 1 && lOFixture.Log.Exists(s => s.StartsWith("report object 0x140", StringComparison.Ordinal)), true,
                string.Join("; ", lOFixture.Log));

            UWFlight lORock = lOFixture.Missiles.LaunchFromSpot(UWObjectMechanics.OrbRockObjectId, liTileX, liTileY, 4, 4, liFloorZ + 8, 0, 0, 4,
                0, UWDamageTypes.Physical, -1);

            if (lORock != null)
            {
                lOFixture.Log.Clear();

                bool lbOther = lOFixture.Missiles.StrikeObject(lORock, lODoor);
                bool lbOrb = lOFixture.Missiles.StrikeObject(lORock, new UWObject(UWObjectMechanics.TyballOrbObjectId));

                fMissileCheck(lsName + "the orb rock smashes the orb, nothing else", !lbOther && lbOrb
                    && lOFixture.Log.FindAll(s => s == "orb smashed").Count == 1, true);
            }

            // THE BLAST: the tile struck with the fireball's dice, charged by the owner byte (1 the player, a creature's index, 0
            // nobody), the impact at the record, the flames, the player's own impact sound.
            UWFlight lOFireball = lOFixture.Missiles.LaunchFromSpot(MissileFireball, liTileX, liTileY, 4, 4, liFloorZ + 8, 0, 0, 4,
                pOData.ObjectProperties.GetRangedDamage(MissileFireball), UWDamageTypes.Fire, UWRunicMagic.GetProjectileImpactId(MissileFireball));

            if (lOFireball != null)
            {
                string fBlastBy(int piOwner)
                {
                    lOFixture.Log.Clear();
                    lOFixture.Missiles.ApplyBlast(lOFireball, liTileX, liTileY, piOwner);

                    string lsStrike = lOFixture.Log.Find(s => s.StartsWith("strike ", StringComparison.Ordinal));

                    return lsStrike != null ? lsStrike.Substring(lsStrike.LastIndexOf(" by ", StringComparison.Ordinal) + 4) : "none";
                }

                string lsByPlayer = fBlastBy(1);
                bool lbImpact = lOFixture.Log.Exists(s => s.StartsWith("impact ", StringComparison.Ordinal) && s.EndsWith(" at record", StringComparison.Ordinal));
                int liFlames = lOFixture.Log.FindAll(s => s.StartsWith("effect ", StringComparison.Ordinal)).Count;
                string lsByCreature = fBlastBy(7);
                string lsByNobody = fBlastBy(0);

                fMissileCheck(lsName + "the fireball's blast: the attacker by the owner byte, the impact at the record, three to five flames",
                    lsByPlayer == UWCritterBrain.PlayerIndex.ToString() && lsByCreature == "7" && lsByNobody == UWBlow.NoBlastAttacker.ToString()
                    && lbImpact && liFlames >= 3 && liFlames <= 5, true,
                    lsByPlayer + "/" + lsByCreature + "/" + lsByNobody + ", impact " + lbImpact + ", " + liFlames + " flames");
            }

            // A DAMAGE TRAP'S STRIKE on a thing in flight: destroyed, it becomes the game's debris and flies on as the same
            // record (the second game's at remove_object's 0x28); a bag is left alone.
            UWObject lOThing = UWObjectFactory.Create(0x20, pOData.CommonObjectProperties);
            UWFlight lOThrown = lOFixture.Missiles.LaunchFromPlayer(lOThing, lOThing.ID, UWSpot.FromEighths(lOFixture.PlayerX8, lOFixture.PlayerY8,
                liFloorZ), 0, 0x40, 2, 0x0F, UWAttackResolution.NoMissileDamage, UWDamageTypes.Missile, -1, lOShooter, 1);

            if (lOThrown != null)
            {
                int liIndex = lOThrown.Record.Index;

                lOFixture.Log.Clear();
                lOFixture.Missiles.StrikeThing(liIndex, 255, 4);

                UWFlight lOAfter = lOFixture.MobileWorld.FlightAt(liIndex);
                bool lbEndedOld = lOFixture.Log.Contains("end " + liIndex);

                fMissileCheck(lsName + "a damage trap destroys a thing in flight: the debris flies on as the same record",
                    lbEndedOld && (lOAfter == null || (lOAfter.Record == lOThrown.Record && fIsDebris(lOFixture, lOAfter.Record.Object.ID, pOData)
                        && (lOFixture.Session.Game.Motion.ImpactWearUndone || lOAfter.Record.Hp == lOFixture.Session.Game.Combat.DebrisQuality))),
                    true, lOAfter != null ? "0x" + lOAfter.Record.Object.ID.ToString("X") + " hp " + lOAfter.Record.Hp : "gone");
            }

            UWObject lOBag = UWObjectFactory.Create(0x80, pOData.CommonObjectProperties);
            UWFlight lOBagFlight = lOFixture.Missiles.LaunchFromPlayer(lOBag, lOBag.ID, UWSpot.FromEighths(lOFixture.PlayerX8, lOFixture.PlayerY8,
                liFloorZ), 0, 0xC0, 2, 0x0F, UWAttackResolution.NoMissileDamage, UWDamageTypes.Missile, -1, lOShooter, 1);

            if (lOBagFlight != null)
            {
                lOFixture.Missiles.StrikeThing(lOBagFlight.Record.Index, 255, 4);

                fMissileCheck(lsName + "a bag in flight is left alone by the damage trap", lOBagFlight.Record.Object.ID == 0x80
                    && lOFixture.MobileWorld.FlightAt(lOBagFlight.Record.Index) == lOBagFlight, true);
            }

            // THE QUAKE'S BOULDER: the record the golden trace builds by hand, with the same generator.
            MissileFixture lOOther = fMissileFixture(pOData, lOLevel, peGame);
            UWFlight lOBoulder = lOOther.Missiles.DropBoulder(UWObjectIds.MediumBoulder, liTileX, liTileY);
            UWOriginalRandom lORandom = new UWOriginalRandom(0x1234);
            int liHeading = lORandom.Next() & 0xFF;
            int liSpeed = (lORandom.Next() & 3) + 2;
            int liPeriod = (lORandom.Next() % 3) + 1;
            int liPhase = lORandom.Next() & 3;

            fMissileCheck(lsName + "the quake's boulder: below the ceiling at 3/3, its heading, speed, period and phase from the generator",
                lOBoulder != null && lOBoulder.Record.ZPos == UWMissileWorld.BoulderSpawnZPos && lOBoulder.Record.XPos == 3
                && lOBoulder.Record.YPos == 3 && lOBoulder.Record.HeadingByte == liHeading && lOBoulder.Record.SpeedByte == liSpeed
                && lOBoulder.Record.Period == liPeriod && lOBoulder.Record.Phase == liPhase && lOBoulder.Record.Hp == 0x3F, true);

            // THE SECOND GAME'S SATELLITE meets its own source: no hit, its collided bit cleared.
            if (peGame == UWGame.Uw2)
            {
                UWCreatureActor lOCaster = lOTarget;
                UWFlight lOSatellite = lOCaster != null ? lOOther.Missiles.LaunchSatellite((lOCaster.Record.TileX << 3) + 4,
                    (lOCaster.Record.TileY << 3) + 4, lOCaster.Record.ZPos + 8, 0, 4, lOCaster.Index, null) : null;

                if (lOSatellite != null)
                {
                    lOOther.Fake.Blows.Clear();
                    lOSatellite.Record.CollidedWithMobile = true;

                    bool lbHit = lOOther.Missiles.MissileHits(lOSatellite.Record.Index, lOCaster.Index);

                    fMissileCheck(lsName + "the magic satellite strikes not its own caster", !lbHit && !lOSatellite.Record.CollidedWithMobile
                        && lOOther.Fake.Blows.Count == 0, true);
                }
                else
                {
                    Check.Pass(lsName + "the magic satellite", "no caster or no room on level 1: skipped");
                }
            }
        }
    }
}
