using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MOTION CORES ON THE SESSION (cleanup plan 2, phase G step G-f3b, 2026-12-19; D147 (a), D148 (a)): the session's motion
    /// made on the first level of each game without Unity - made once per data and dropped with the scene, its probes from
    /// the session (the dungeon level, the clock's phase, no player before his motion, no modern motor without the engine's
    /// maker); a trap's arrow flown to its end with no picture and no scene and again with a recording picture (shown, stepped,
    /// ended); a thing dropped from high coming to rest - laid down on its tile's list with a scene and without (G-f3c-1; the
    /// plates the core world's since G-f3c-2); a lying thing knocked loose out of its tile's list with no scene.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSessionMotion(CheckContext pOContext)
        {
            Check.Group("Session motion (G-f3b: the motion cores on the session's world, the picture and the scene optional)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fSessionMotion("uw1", pOContext.Data, UWGame.Uw1);

                if (pOContext.Uw2DataPath != null)
                    fSessionMotion("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2);
                else
                    Check.Pass("session motion: uw2", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The picture that writes down what it was asked.</summary>
        private sealed class MotionPictureLog : IUWMotionPresentation
        {
            public readonly List<string> Log = new List<string>();

            public int Steps;

            public void FlightStepped(UWFlight pOFlight) => Steps++;

            public void EndView(UWFlight pOFlight) => Log.Add("end " + pOFlight.Record.Index);

            public void ShowFlight(UWFlight pOFlight) => Log.Add("show " + pOFlight.Record.Index);

            public void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows) => Log.Add("launch sound");

            public void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord) => Log.Add("impact");

            public void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord) => Log.Add("flight sound");

            public void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds) => Log.Add("smoke");

            public void PlaySoundAtCreature(UWCreatureActor pOActor, int piSound, int piVolume) => Log.Add("creature sound");

            public void ShowCreatureHit(UWCreatureActor pOActor, int piPart, int piDamage, int piMissileZ) => Log.Add("creature hit");

            public void ReportCreatureHit(UWFlight pOFlight, UWCreatureActor pOActor) => Log.Add("report creature");

            public void ReportObjectHit(UWFlight pOFlight, UWObject pOObject, int piHitZ) => Log.Add("report object");

            public void PlaySoundAtObject(UWFlight pOFlight, UWObject pOObject, int piSound, int piVolume) => Log.Add("object sound");

            public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume) => Log.Add("sound at");

            public void PlaySoundAtRecord(int piSound, UWMobileRecord pORecord, int piVolume) => Log.Add("record sound");

            public void ShowEffectAtRecord(int piEffectObjectId, UWMobileRecord pORecord, int piFrames) => Log.Add("effect");

            public void ShowSplash(UWMobileRecord pORecord) => Log.Add("splash");
        }

        /// <summary>The scene that writes down what it was asked.</summary>
        private sealed class MotionSceneLog : IUWMotionScene
        {
            public readonly List<string> Log = new List<string>();

            public object PlayersShooter => null;

            public UWPlayerVitals PlayersVitals => null;

            public bool SmashOrb(UWFlight pOFlight, UWObject pOOrb)
            {
                Log.Add("orb");

                return false;
            }

            public UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY)
            {
                return UWDjinnRulesUw2.BottleOutcome.NotTheBottle;
            }

            public void OilInWater(UWObject pOObject, int piTileX, int piTileY) => Log.Add("oil");

            public bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY) => false;
        }

        private static void fSessionMotion(string psGame, DataImport pOData, UWGame peGame)
        {
            UWLevel lOLevel = pOData.Levels != null && pOData.Levels.Count > 0 ? pOData.Levels[0] : null;

            if (lOLevel == null)
                return;

            string lsName = "session motion: " + psGame + " ";
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x1234);

            UWGameSession.MakeCurrent(lOSession);
            lOSession.World.Actors.BuildFrom(lOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, peGame,
                fActorWorld(pOData, lOLevel), lOSession);
            lOSession.World.EnterLevel(0, lOLevel, pOData);

            // MADE ONCE PER DATA, DROPPED WITH THE SCENE.
            UWSessionMotion lOMotion = lOSession.World.MakeMotion(lOSession, pOData);

            fMissileCheck(lsName + "made once for its data, the same again; the level's, its flights none",
                lOMotion != null && lOSession.World.MakeMotion(lOSession, pOData) == lOMotion && lOSession.World.Motion == lOMotion
                && lOMotion.Level == lOLevel && lOMotion.Mobile.FlightCount == 0, true);

            // THE PROBES FROM THE SESSION.
            bool lbMotorRefused = false;

            try
            {
                lOMotion.CreateModernMotor(pOData.CommonObjectProperties);
            }
            catch (InvalidOperationException)
            {
                lbMotorRefused = true;
            }

            lOSession.CritterClock.Advance(UWCritterRules.SlotPitTicks * 3, false);

            fMissileCheck(lsName + "the dungeon level, the clock's phase; no player body, spot or defender before his motion; no modern motor without the engine's maker",
                lOMotion.DungeonLevel == 1 && lOMotion.ClockPhase == lOSession.CritterClock.Phase
                && !lOMotion.TryGetPlayerBody(out int _, out int _, out UWMotionBody _)
                && !lOMotion.TryGetSourceSpot(UWMobileWorld.PlayerIndex, out int _, out int _, out int _)
                && !lOMotion.TryGetPlayerDefender(out IUWAttackDefender _, out int _, out int _) && lbMotorRefused, true);

            int liOpen = peGame == UWGame.Uw2
                ? UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis)
                : fGoldenMiddleOpenTile(lOLevel);
            int liTileX = liOpen % UWWorldScale.TilesPerAxis;
            int liTileY = liOpen / UWWorldScale.TilesPerAxis;
            UWTile lOStart = lOLevel.GetTile(liTileX, liTileY);
            int liFloorZ = lOStart != null ? ((lOStart.FloorHeight >> 4) & 0xF) * 8 : 0;
            int liSpeed = pOData.ObjectProperties.GetRangedSpeed(MissileArrow);
            UWCritterClock lOClock = new UWCritterClock();

            int fFly()
            {
                int liFrame = 0;

                while (lOMotion.Mobile.FlightCount > 0 && liFrame < 30 * 32)
                {
                    lOClock.Advance(UWCritterRules.SlotPitTicks * 2, false);
                    lOMotion.Mobile.RunDue(lOMotion.ObjectMotion, lOClock, lOMotion.FlightStepped);
                    liFrame++;
                }

                return liFrame;
            }

            UWFlight fArrow()
            {
                return lOMotion.Missiles.LaunchFromSpot(MissileArrow, liTileX, liTileY, 4, 4, liFloorZ + 8, 0x40, 0, liSpeed, 5,
                    UWDamageTypes.Missile, -1);
            }

            // AN ARROW WITH NO PICTURE AND NO SCENE.
            UWFlight lOBare = fArrow();
            int liBareFrames = lOBare != null ? fFly() : -1;

            fMissileCheck(lsName + "a trap's arrow with no picture and no scene: launched, flown to its end",
                lOBare != null && lOBare.View == null && lOMotion.Mobile.FlightCount == 0, true, liBareFrames + " frames");

            // THE SAME WITH A PICTURE THAT WRITES DOWN.
            MotionPictureLog lOPicture = new MotionPictureLog();
            MotionSceneLog lOScene = new MotionSceneLog();

            lOMotion.Presentation = lOPicture;
            lOMotion.Scene = lOScene;

            UWFlight lOShown = fArrow();
            int liShownFrames = lOShown != null ? fFly() : -1;

            fMissileCheck(lsName + "with a picture: shown once, stepped, its picture ended once",
                lOShown != null && lOPicture.Log.FindAll(s => s == "show " + lOShown.Record.Index).Count == 1 && lOPicture.Steps > 0
                && lOPicture.Log.FindAll(s => s == "end " + lOShown.Record.Index).Count == 1, true,
                liShownFrames + " frames, " + lOPicture.Steps + " steps");

            // A LYING THING ON AN OPEN SQUARE (the first with room for a flight): pushed below, its kind dropped first.
            int liStatic = -1;
            List<UWMotionBody> lOBodies = new List<UWMotionBody>();

            for (int liAt = 0; liAt < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && liStatic < 0; liAt++)
            {
                UWTile lOTile = lOLevel.GetTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);

                if (lOTile == null || lOTile.TileType != UWTile.TileTypeEnum.open)
                    continue;

                lOBodies.Clear();
                lOMotion.GetBodiesInTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis, lOBodies);

                foreach (UWMotionBody lOBody in lOBodies)
                {
                    if (UWMobileWorld.IsStaticIndex(lOBody.Index) && lOMotion.Mobile.StaticObjectAt(lOBody.Index) != null)
                    {
                        liStatic = lOBody.Index;
                        break;
                    }
                }
            }

            int liLyingId = liStatic >= 0 ? lOMotion.Mobile.StaticObjectAt(liStatic).ID : MissileArrow;

            // A THING DROPPED FROM HIGH COMES TO REST (one of that lying thing's kind; an arrow may break): laid down at the head
            // of its tile's list by the session's placement, with a scene or without (phase G step G-f3c-1; through the
            // scene only until then); the plates are the core world's since G-f3c-2 (the SessionWorld group asks them).
            lOSession.World.IsLevelBuilt = true;

            UWTile lODropTile = lOLevel.GetTile(liTileX, liTileY);

            int fDrop(bool pbScene, out UWObject pOThing)
            {
                lOMotion.Scene = pbScene ? lOScene : null;
                lOScene.Log.Clear();
                lOPicture.Log.Clear();

                pOThing = new UWObject((ushort)liLyingId) { TileX = liTileX, TileY = liTileY, XPos = 4, YPos = 4, ZPos = (ushort)(liFloorZ + 40) };

                UWFlight lODropped = lOMotion.Missiles.DropThing(pOThing, liTileX, liTileY);

                return lODropped != null ? fFly() : -1;
            }

            int liUnseated = fDrop(false, out UWObject lOUnseated);
            bool lbUnseated = liUnseated >= 0 && lOMotion.Mobile.FlightCount == 0 && lOScene.Log.Count == 0
                && lODropTile != null && lODropTile.ObjectsInTile.Contains(lOUnseated);
            int liSeated = fDrop(true, out UWObject lOSeated);

            fMissileCheck(lsName + "a thing dropped from high rests: laid down on its tile's list with a scene and without",
                lbUnseated && liSeated >= 0 && lOMotion.Mobile.FlightCount == 0
                && lODropTile.ObjectsInTile.FindAll(o => o == lOSeated).Count == 1, true,
                liUnseated + "/" + liSeated + " frames: " + string.Join(", ", lOScene.Log));

            // A LYING THING KNOCKED LOOSE: out of its tile's list through the session's core world, a flight again - with no
            // scene too (phase G step G-f3c-1; only what the scene took out flew until then).
            UWObject lOLying = liStatic >= 0 ? lOMotion.Mobile.StaticObjectAt(liStatic) : null;
            UWTile lOLyingTile = lOLying != null ? lOLevel.GetTile(lOLying.TileX, lOLying.TileY) : null;

            lOMotion.Scene = null;
            lOMotion.PushObject(liStatic, 0x40, 0x20, 0, 0, 0);

            bool lbLoose = lOMotion.Mobile.FlightCount == 1 && lOLyingTile != null && !lOLyingTile.ObjectsInTile.Contains(lOLying);

            lOMotion.EndAllFlights();

            fMissileCheck(lsName + "a lying thing pushed: out of its tile's list and flying, with no scene",
                liStatic >= 0 && lbLoose && lOMotion.Mobile.FlightCount == 0, true,
                "static index " + liStatic + (lOLying != null ? " id " + lOLying.ID : ""));

            // DROPPED WITH THE SCENE.
            lOSession.World.DropMotion();

            fMissileCheck(lsName + "dropped with the scene, made afresh after", lOSession.World.Motion == null
                && lOSession.World.MakeMotion(lOSession, pOData) != lOMotion, true);
        }
    }
}
