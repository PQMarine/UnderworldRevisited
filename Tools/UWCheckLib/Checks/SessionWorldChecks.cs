using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE WORLD ON THE SESSION (cleanup plan 2, phase G step G-f3c-1, 2026-12-19; D150 (a), D151 (a), D152 (a)): the
    /// session's world made on the first level of each game without Unity - its tile questions, world edit and placement
    /// made once per level from the session, the core world (UWLevelWorld) answering IUWWorld from them; the things put
    /// into the world, taken out again (what the tile list held decides), dropped at a world point, at a creature, at a
    /// player with no motion (nothing); the creatures by index, a blow by index and on no body; the ward rune, the boulder;
    /// the put-down into water asking the seat only; the seat's parts asked through a recording seat, nothing shown without
    /// one. G-f3c-2 (D153 (a), D154 (a), D155 (a)): the creatures' world on the session (UWLevelCreatures) - made once, the
    /// actors built with it, its player before his motion, a static index, a door's contact at the data's point, a record
    /// moved between tile lists, a creature's missile; its seat's blows, talk, music and remote eye; the plates asking the
    /// world's seat for a trap host.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSessionWorld(CheckContext pOContext)
        {
            Check.Group("Session world (G-f3c-1: IUWWorld, the edit and the placement on the session, the scene a seat)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fSessionWorld("uw1", pOContext.Data, UWGame.Uw1);

                if (pOContext.Uw2DataPath != null)
                    fSessionWorld("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2);
                else
                    Check.Pass("session world: uw2", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The seat that writes down what it was asked.</summary>
        private sealed class WorldSceneLog : IUWWorldScene
        {
            public readonly List<string> Log = new List<string>();

            public IUWPresentation Presentation { get; } = UWSilentPresentation.Of(null);

            public IUWPresentation ScrollPresentation => Presentation;

            public IUWTravelScene TravelScene => null;

            public IUWTrapScene TrapScene => null;

            public IUWNightScene NightScene => null;

            public void LeaveFight() => Log.Add("leave fight");

            public void ShowObjectHidden(int piObject, bool pbHidden) => Log.Add("hidden " + piObject + " " + pbHidden);

            public bool RedrawPicture(UWObject pOObject)
            {
                Log.Add("redraw " + pOObject.ID);

                return true;
            }

            public void ShowEffectAt(int piEffectObjectId, UWSpot pOSpot, float pfSeconds) => Log.Add("effect " + piEffectObjectId + " at " + pOSpot.Tile.X + "/" + pOSpot.Tile.Y);

            public void ShowEffectAtPicture(UWObject pOObject, int piEffectObjectId, float pfSeconds) => Log.Add("effect " + piEffectObjectId + " at a picture");

            public void ShowSplash(UWObject pOObject, int piTileX, int piTileY) => Log.Add("splash " + piTileX + "/" + piTileY);

            public void HideCreature(UWNpc pONpc) => Log.Add("hide creature");

            public IUWBlastHost BlastHost => null;

            public object SatelliteShooter => null;

            public IUWMotionWorld PlacementMotion() => UWGameSession.Current.World.MakeMotion(UWGameSession.Current, UWGameSession.Current.World.Data);

            public CreatureSceneLog Creatures;

            public IUWCreatureScene CreatureScene => Creatures;

            public IUWDeathSeat DeathSeat { get; set; }

            public void PlayEnd() => Log.Add("play end");

            public UWEndgameSequence.IHost EndgameCamera()
            {
                Log.Add("endgame camera");

                return null;
            }

            public float MoongateStepSeconds => 0f;
        }

        /// <summary>The creatures' seat that writes down what it was asked (G-f3c-2).</summary>
        private sealed class CreatureSceneLog : IUWCreatureScene
        {
            public readonly List<string> Log = new List<string>();

            public UWTilePos? RemoteEye;

            public bool TryGetRemoteEyeTile(out UWTilePos pOTile)
            {
                pOTile = RemoteEye ?? default;

                return RemoteEye.HasValue;
            }

            public void ShowBlowOnPlayer(in UWAttackOutcome pOOutcome) => Log.Add("blow on player");

            public void ShowBlowOnObject(UWCreatureActor pOAttacker, UWContactPoint pOPoint, int piVolume) => Log.Add("blow on object " + pOPoint.X8 + "/" + pOPoint.Y8);

            public void ShowBlowOnWorld(UWCreatureActor pOAttacker, UWContactPoint pOPoint) => Log.Add("blow on world " + pOPoint.X8 + "/" + pOPoint.Y8);

            public bool CanTalk => true;

            public void Talk(UWNpc pONpc) => Log.Add("talk");

            public int MusicTheme => 7;

            public void MarkCombatMusic() => Log.Add("combat music");
        }

        private static void fSessionWorld(string psGame, DataImport pOData, UWGame peGame)
        {
            UWLevel lOLevel = pOData.Levels != null && pOData.Levels.Count > 0 ? pOData.Levels[0] : null;

            if (lOLevel == null)
                return;

            string lsName = "session world: " + psGame + " ";
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x1234);
            UWSessionWorld lOWorld = lOSession.World;
            UWCommonObjectProperties lOCommon = pOData.CommonObjectProperties;

            UWGameSession.MakeCurrent(lOSession);

            // NO LEVEL, NO WORLD FOR THE RULES; THE LEVEL'S BUILD AS THE LOADER DOES IT.
            bool lbNoneBefore = lOWorld.LevelWorld == null;

            lOWorld.EnterLevel(0, lOLevel, pOData);
            lOWorld.Actors.BuildFrom(lOLevel, pOData.ObjectClassProperties, lOCommon, peGame, lOWorld.Creatures, lOSession);
            lOWorld.Bodies.MakeAllFor(lOLevel, lOCommon);
            lOWorld.IsLevelBuilt = true;
            lOWorld.MakeMotion(lOSession, pOData);

            UWLevelWorld lOCore = lOWorld.OwnWorld;
            IUWWorld lIWorld = lOWorld.LevelWorld;

            fMissileCheck(lsName + "none for the rules before a level; then the core world, made once, the session's level, data and index",
                lbNoneBefore && lOCore != null && lOWorld.OwnWorld == lOCore && lIWorld == lOCore && lOCore.Level == lOLevel
                && lOCore.Data == pOData && lOCore.LevelIndex == 0 && lOCore.LevelCount == pOData.Levels.Count
                && lOCore.Session == lOSession, true);

            fMissileCheck(lsName + "the tile questions, the edit and the placement made once for the level, one on the other",
                lOCore.Tiles != null && lOCore.Tiles == lOWorld.Queries && lOCore.Tiles.Level == lOLevel
                && lOWorld.Edit == lOWorld.Edit && lOWorld.Edit.Queries == lOCore.Tiles
                && lOWorld.Placement == lOWorld.Placement && lOWorld.Placement.Edit == lOWorld.Edit
                && lOWorld.Edit.Bodies == lOWorld.Bodies && lOWorld.Edit.Actors == lOWorld.Actors && lOWorld.Edit.Doors == lOWorld.Doors, true);

            fMissileCheck(lsName + "the edit's player: off the map before his motion (D151 (a)); without a seat a silent presentation, no schedules, no travel",
                lOWorld.PlayerTile().X == -100 && lOWorld.Edit.PlayerTile().X == -100
                && lOCore.Presentation != null && !lOCore.Presentation.ShowsMessages && lOCore.Schedules == null
                && !lOCore.Travel(new UWTravelTarget()), true);

            // THINGS IN AND OUT (an open square in the level's middle, or the second game's start).
            int liOpen = peGame == UWGame.Uw2
                ? UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis)
                : fGoldenMiddleOpenTile(lOLevel);
            UWTilePos lOAt = new UWTilePos(liOpen % UWWorldScale.TilesPerAxis, liOpen / UWWorldScale.TilesPerAxis);
            UWTile lOTile = lOLevel.GetTile(lOAt.X, lOAt.Y);
            int liCountBefore = lOTile.ObjectsInTile.Count;
            int liFloorZ = ((lOTile.FloorHeight >> 4) & 0xF) * 8;

            // A new thing of kind 1 on the square's middle eighth at its floor (put_at starts at the thing's own spot).
            UWObject fNewThing()
            {
                UWObject lONew = UWObjectFactory.Create(1, lOCommon);

                lONew.XPos = 4;
                lONew.YPos = 4;
                lONew.ZPos = (ushort)liFloorZ;

                return lONew;
            }

            UWObject lOThing = fNewThing();
            bool lbPut = lOCore.PutAt(lOThing, lOAt, 2);
            UWTile lOPutTile = lOLevel.GetTile(lOThing.TileX, lOThing.TileY);
            bool lbListed = lOPutTile != null && lOPutTile.ObjectsInTile.Contains(lOThing);
            bool lbRemoved = lOCore.Remove(lOThing);
            bool lbGone = lOPutTile != null && !lOPutTile.ObjectsInTile.Contains(lOThing);
            bool lbAgain = lOCore.Remove(lOThing);

            fMissileCheck(lsName + "a thing put at a square lies in a list; removed it leaves it, a second time it is in none (D150 (a))",
                lbPut && lbListed && lbRemoved && lbGone && !lbAgain, true, lbPut + "/" + lbListed + "/" + lbRemoved + "/" + lbGone + "/" + lbAgain);

            float lfX = UWUnits.SubTileToWorldAxis(lOAt.X, 4);
            float lfZ = UWUnits.SubTileToWorldAxis(lOAt.Y, 4);
            UWObject lODropped = fNewThing();
            bool lbDropped = lOCore.DropObjectAt(lODropped, lfX, lfZ);

            fMissileCheck(lsName + "dropped at a world point: on that square at its eighth, at the head of its list (creat_spell's Obj_Add)",
                lbDropped && lODropped.TileX == lOAt.X && lODropped.TileY == lOAt.Y && lODropped.XPos == 4 && lODropped.YPos == 4
                && lOTile.ObjectsInTile.Count > 0 && lOTile.ObjectsInTile[0] == lODropped, true,
                lODropped.TileX + "/" + lODropped.TileY + " " + lODropped.XPos + "/" + lODropped.YPos);

            lOCore.Remove(lODropped);

            UWObject lOToPlayer = fNewThing();

            lOCore.DropAtPlayer(lOToPlayer);
            lOCore.DropAroundPlayer(lOToPlayer);

            fMissileCheck(lsName + "at a player with no motion nothing is dropped; the gift to the hand with no inventory fails",
                lOTile.ObjectsInTile.Count == liCountBefore
                && (lOSession.PlayerState.Inventory != null || !lOCore.GiveToHand(lOToPlayer, false)), true,
                lOTile.ObjectsInTile.Count + " vs " + liCountBefore + (lOSession.PlayerState.Inventory != null ? ", an inventory" : ""));

            // THE CREATURES BY INDEX.
            UWCreatureActor lOActor = null;

            foreach (UWCreatureActor lOCandidate in lOWorld.Actors.Active)
            {
                if (lOCandidate != null && lOCandidate.Npc != null && lOCandidate.Record != null && lOCandidate.CurrentHitPoints > 10)
                {
                    lOActor = lOCandidate;

                    break;
                }
            }

            if (lOActor == null)
            {
                Check.Pass(lsName + "creatures", "no creature with more than 10 hit points on the first level: skipped");
            }
            else
            {
                int liBefore = lOActor.CurrentHitPoints;
                int liByIndex = lOCore.CreatureHitPoints(lOActor.Index);

                lOCore.Damage(UWDamageTarget.Creature(lOActor.Index, UWLevelWorld.NoBody), UWBlow.PlayerBlow(5));

                int liAfterNoBody = lOActor.CurrentHitPoints;

                lOCore.Damage(UWDamageTarget.Creature(lOActor.Index), UWBlow.PlayerBlow(5));

                int liAfterBlow = lOActor.CurrentHitPoints;

                fMissileCheck(lsName + "a creature by its index: its hit points, none at 0 and 1; a blow on no body falls on nothing, by its index it lands",
                    lOCore.ActorAt(lOActor.Index) == lOActor && lOCore.ActorAt(0) == null && lOCore.ActorAt(1) == null
                    && liByIndex == liBefore && liAfterNoBody == liBefore && liAfterBlow < liBefore, true,
                    "index " + lOActor.Index + ": " + liBefore + " -> " + liAfterNoBody + " -> " + liAfterBlow);

                UWObject lOGift = fNewThing();
                bool lbAtCreature = lOCore.DropAtCreature(lOGift, lOActor.Npc);
                int liAway = Math.Max(Math.Abs(lOGift.TileX - lOActor.Record.TileX), Math.Abs(lOGift.TileY - lOActor.Record.TileY));

                fMissileCheck(lsName + "dropped at a creature: around its record's spot (near_mob_put_at, radius 5 eighths)",
                    !lbAtCreature || liAway <= 1, true, lbAtCreature + ", " + liAway + " squares away");

                if (lbAtCreature)
                    lOCore.Remove(lOGift);
            }

            // THE WARD RUNE AND THE BOULDER.
            bool lbRune = lOCore.SpawnWardRune(lOAt.X, lOAt.Y);
            bool lbBoulder = lOCore.DropBoulder(UWObjectIds.LargeBoulderB, lOAt.X, lOAt.Y);
            int liFlights = lOWorld.Motion.Mobile.FlightCount;

            lOWorld.Motion.EndAllFlights();

            fMissileCheck(lsName + "a ward rune cast on the square; a boulder dropped there flies", lbRune && lbBoulder && liFlights == 1, true,
                lbRune + "/" + lbBoulder + ", " + liFlights + " flights");

            // THE CREATURES' WORLD (G-f3c-2): the session's, made once, from the session alone.
            UWLevelCreatures lOCreatures = lOWorld.Creatures;

            fMissileCheck(lsName + "the creatures' world made once on the session: the core world, the session's motion engines, the body height from the data",
                lOCreatures != null && lOWorld.Creatures == lOCreatures && lOCreatures.World == lIWorld
                && lOCreatures.Motion == lOWorld.Motion.CreatureMotion && lOCreatures.Route == lOWorld.Motion.TileRoute
                && lOCreatures.Traverse == lOWorld.Motion.TileTraverse && lOCreatures.PlayerBodyHeightZ > 0, true,
                "body height " + lOCreatures.PlayerBodyHeightZ);

            fMissileCheck(lsName + "the creatures' player before his motion: none, nothing to see, no defender, the view tile off the map; no seat, no talk, theme 0",
                !lOCreatures.HasPlayer && !lOCreatures.SnapshotPlayer().Exists && !lOCreatures.TryGetPlayerAsDefender(out _, out _, out _)
                && lOCreatures.ViewTile.X == -100 && !lOCreatures.CanTalk && lOCreatures.MusicTheme == 0, true);

            UWObject lOStatic = fNewThing();

            lOCore.PutAt(lOStatic, lOAt, 2);

            int liStaticIndex = lOWorld.Motion.Mobile.StaticIndexOf(lOStatic);
            bool lbStatic = lOCreatures.TryGetStaticObject(liStaticIndex, out UWObject lOStaticSeen);
            bool lbNotStatic = !lOCreatures.TryGetStaticObject(1, out _);

            lOCore.Remove(lOStatic);

            fMissileCheck(lsName + "a lying thing's collision index answered from the session's motion, a creature's refused", lbStatic && lOStaticSeen == lOStatic && lbNotStatic, true,
                "index " + liStaticIndex + ": " + lbStatic + "/" + (lOStaticSeen == lOStatic) + "/" + lbNotStatic);

            UWObject lODoor = null;

            foreach (UWObject lOCandidate in lOLevel.Masterlist)
            {
                if (lOCandidate != null && UWObjectIds.IsDoor(lOCandidate.ID) && lOCandidate.TileX < UWWorldScale.TilesPerAxis
                    && lOWorld.Bodies.Of(lOCandidate, null, lOLevel) != null)
                {
                    lODoor = lOCandidate;

                    break;
                }
            }

            if (lODoor != null)
            {
                UWMeleeContact lODoorContact = lOCreatures.DoorContact(lODoor);
                UWContactPoint lODoorPoint = lODoorContact.Place as UWContactPoint;

                fMissileCheck(lsName + "a door's contact: its body as the target, named by its id, at the data's point (D154 (a)); a thing that is no door none",
                    lODoorContact.Kind == UWMeleeContactKind.Object && lODoorContact.Target.Body != null
                    && lODoorContact.Name == string.Format("object 0x{0:X3}", lODoor.ID) && lODoorPoint != null && lODoorPoint.Object == lODoor
                    && lODoorPoint.X8 == (lODoor.TileX << 3) + lODoor.XPos && lODoorPoint.Y8 == (lODoor.TileY << 3) + lODoor.YPos
                    && lOCreatures.DoorContact(fNewThing()).Kind == UWMeleeContactKind.Nothing, true,
                    lODoorContact.Kind + " " + lODoorContact.Name);
            }
            else
            {
                Check.Pass(lsName + "a door's contact", "no door with a body on the first level: skipped");
            }

            fMissileCheck(lsName + "no attacker, no defender", lOCreatures.FindMeleeDefender(null, 4).Kind == UWMeleeContactKind.Nothing, true);

            if (lOActor != null)
            {
                int liFrom = lOActor.Npc.TileX;
                int liFromY = lOActor.Npc.TileY;

                lOCreatures.MoveObjectData(lOActor.Npc, lOAt.X, lOAt.Y);

                bool lbMoved = lOTile.ObjectsInTile.Contains(lOActor.Npc);

                lOCreatures.MoveObjectData(lOActor.Npc, liFrom, liFromY);

                bool lbBack = !lOTile.ObjectsInTile.Contains(lOActor.Npc) && lOLevel.GetTile(liFrom, liFromY).ObjectsInTile.Contains(lOActor.Npc);
                bool lbLaunched = lOCreatures.LaunchMissile(lOActor, MissileArrow, 0, 1, UWDamageTypes.Physical, 0);
                int liLaunched = lOWorld.Motion.Mobile.FlightCount;

                lOWorld.Motion.EndAllFlights();

                fMissileCheck(lsName + "a creature's record moved between tile lists by the world edit and back; its missile flies",
                    lbMoved && lbBack && lbLaunched && liLaunched == 1, true, lbMoved + "/" + lbBack + "/" + lbLaunched + ", " + liLaunched + " flights");
            }

            // THE SEAT: ASKED FOR THE PICTURES ONLY.
            WorldSceneLog lOScene = new WorldSceneLog();
            UWObject lOShown = fNewThing();

            lOCore.PutAt(lOShown, lOAt, 2);

            int liShown = lOLevel.ObjectIndexOf(lOShown);

            lOWorld.Edit.PutInWater(lOShown, lOAt.X, lOAt.Y);
            lOCore.SetObjectHidden(liShown, true);

            bool lbNoSeat = !lOCore.RedrawObject(liShown);

            lOWorld.Scene = lOScene;
            lOCore.SetObjectHidden(liShown, true);

            bool lbRedrawn = lOCore.RedrawObject(liShown);

            lOCore.ShowEffectAtObject(liShown, UWObjectMechanics.SplashEffectObjectId, 1f);
            lOWorld.Edit.PutInWater(lOShown, lOAt.X, lOAt.Y);
            lOCore.Player.LeaveCombatMode();

            bool lbSplashes = lOSession.Game.Motion.PutDownSplashes;
            string lsLog = string.Join(", ", lOScene.Log);

            fMissileCheck(lsName + "the seat shows what the core world asks: hidden, redrawn, the effect at the thing's spot, "
                + (lbSplashes ? "the put-down's splash" : "no splash in this game") + ", the fight left; nothing without it",
                lbNoSeat && lbRedrawn && lOCore.Presentation == lOScene.Presentation
                && lOScene.Log.Contains("hidden " + liShown + " True") && lOScene.Log.Contains("redraw " + lOShown.ID)
                && lOScene.Log.Contains("effect " + UWObjectMechanics.SplashEffectObjectId + " at " + lOAt.X + "/" + lOAt.Y)
                && lOScene.Log.Contains("splash " + lOAt.X + "/" + lOAt.Y) == lbSplashes && lOScene.Log.Contains("leave fight"), true, lsLog);

            // THE CREATURES' SEAT AND THE PLATES (G-f3c-2): through the world's seat, nothing without the creatures' part.
            UWContactPoint lOPoint = new UWContactPoint(null, (lOAt.X << 3) + 4, (lOAt.Y << 3) + 4, liFloorZ);
            UWMeleeContact lOWall = UWMeleeContact.OfWorld("the wall", lOPoint);

            lOCreatures.ShowBlowOnWorld(lOActor, lOWall);

            bool lbNoCreatureSeat = !lOCreatures.CanTalk && lOCreatures.MusicTheme == 0;
            CreatureSceneLog lOCreatureScene = new CreatureSceneLog { RemoteEye = new UWTilePos(5, 6) };

            lOScene.Creatures = lOCreatureScene;
            lOCreatures.ShowBlowOnWorld(lOActor, lOWall);
            lOCreatures.ShowBlowOnObject(lOActor, UWMeleeContact.OfObject(default, true, "a thing", lOPoint), 5);
            lOCreatures.ShowBlowOnPlayer(default);
            lOCreatures.Talk(null);
            lOCreatures.MarkCombatMusic();

            string lsCreatureLog = string.Join(", ", lOCreatureScene.Log);

            fMissileCheck(lsName + "the creatures' seat shows the blows at the data's point, talks, plays the fight's music, and its remote eye is the view tile",
                lbNoCreatureSeat && lOCreatures.CanTalk && lOCreatures.MusicTheme == 7 && lOCreatures.ViewTile.X == 5 && lOCreatures.ViewTile.Y == 6
                && lOCreatureScene.Log.Count == 5 && lOCreatureScene.Log[0] == "blow on world " + lOPoint.X8 + "/" + lOPoint.Y8
                && lOCreatureScene.Log[1] == "blow on object " + lOPoint.X8 + "/" + lOPoint.Y8, true, lsCreatureLog);

            lOScene.Creatures = null;
            lOScene.Log.Clear();

            IUWTrapHost lIPlateHost = lOWorld.Traps.IntoScroll(UWTrapRules.Setter.Thing);

            lOWorld.Scene = null;

            bool lbPlatesUnseated = lOCore.CheckPlates(lOAt.X, lOAt.Y, liFloorZ, UWTrapRulesUw2.EnterMode, UWTrapRules.Setter.Thing);
            int liFiredUnseated = lOCore.RunRespawn(true);

            lOWorld.Scene = lOScene;

            fMissileCheck(lsName + "the plates' host is the session's by the setter (D155 (a), G-f4b); without a scene the tile "
                + "without a plate fires nothing", lIPlateHost != null && lIPlateHost.Firing.ByThing && !lbPlatesUnseated, true,
                (lIPlateHost != null) + " " + lbPlatesUnseated);

            // The first game's level holds respawn traps (four fire); the second game's checked level none.
            fMissileCheck(lsName + "the night's respawn fires its traps without a scene too (the session's silent host, G-f4c-1)",
                peGame == UWGame.Uw2 || liFiredUnseated > 0, true, liFiredUnseated + " fired");

            lOCore.Remove(lOShown);
            lOWorld.Scene = null;
            lOWorld.DropMotion();
        }
    }
}
