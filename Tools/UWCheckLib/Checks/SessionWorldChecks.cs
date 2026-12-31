using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE WORLD ON THE SESSION: the
    /// session's world made on the first level of each game without Unity - its tile questions, world edit and placement
    /// made once per level from the session, the core world (UWLevelWorld) answering IUWWorld from them; the things put
    /// into the world, taken out again (what the tile list held decides), dropped at a world point, at a creature, at a
    /// player with no motion (nothing); the creatures by index, a blow by index and on no body; the ward rune, the boulder;
    /// the put-down into water asking the port only; the pictures asked through a recording port, nothing shown without
    /// one; the fight left by the core. The creatures' world on the session (UWLevelCreatures) - made once, the
    /// actors built with it, its player before his motion, a static index, a door's contact at the data's point, a record
    /// moved between tile lists, a creature's missile; its port's blows, music and remote eye, its talk through the talk's port; the
    /// plates' trap host.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionWorld(CheckContext context)
        {
            Check.Group("Session world (G-f3c-1: IUWWorld, the edit and the placement on the session, the pictures a port)");

            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                    SessionWorld("uw1", context.Data, UWGame.Uw1);

                if (context.Uw2DataPath != null)
                    SessionWorld("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2);
                else
                    Check.Pass("session world: uw2", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The world's port that writes down what it was asked.</summary>
        private sealed class WorldPortLog : IUWWorldPort
        {
            private readonly List<string> _log;

            public WorldPortLog(List<string> log)
            {
                _log = log;
            }

            public void ShowHidden(UWObject obj, bool hidden) => _log.Add("hidden " + obj.ID + " " + hidden);

            public bool Redraw(UWObject obj)
            {
                _log.Add("redraw " + obj.ID);

                return true;
            }

            public void ShowEffectAtPicture(UWObject obj, int effectObjectId, float seconds) => _log.Add("effect " + effectObjectId + " at a picture");

            public void ShowSplash(UWObject obj, int tileX, int tileY) => _log.Add("splash " + tileX + "/" + tileY);

            public void PlayDoorBurst(UWObject door, UWTilePos tile) => _log.Add("door sound 0x" + door.ID.ToString("X"));

            public void ShowSmoke(UWObject obj, UWTilePos tile, float seconds)
            {
                _log.Add("smoke 0x" + obj.ID.ToString("X") + " " + seconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }

            public void DropPicture(UWObject obj) => _log.Add("drop picture 0x" + obj.ID.ToString("X"));
        }

        /// <summary>The creatures' port that writes down what it was asked.</summary>
        private sealed class CreaturePortLog : IUWCreaturePort
        {
            public readonly List<string> Log = new List<string>();

            public UWTilePos? RemoteEye;

            public bool TryGetRemoteEyeTile(out UWTilePos tile)
            {
                tile = RemoteEye ?? default;

                return RemoteEye.HasValue;
            }

            public void ShowBlowOnPlayer(in UWAttackOutcome outcome) => Log.Add("blow on player");

            public void ShowBlowOnObject(UWCreatureActor attacker, UWContactPoint point, int volume) => Log.Add("blow on object " + point.X8 + "/" + point.Y8);

            public void ShowBlowOnWorld(UWCreatureActor attacker, UWContactPoint point) => Log.Add("blow on world " + point.X8 + "/" + point.Y8);

            public int MusicTheme => 7;

            public void MarkCombatMusic() => Log.Add("combat music");
        }

        private void SessionWorld(string gameName, DataImport data, UWGame game)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
                return;

            string name = "session world: " + gameName + " ";
            UWGameSession session = new UWGameSession(data.GameData, 0x1234);
            UWSessionWorld world = session.World;
            UWCommonObjectProperties common = data.GameData.CommonObjectProperties;

            Session = session;

            // NO LEVEL, NO WORLD FOR THE RULES; THE LEVEL'S BUILD AS UWLevelBuild DOES IT.
            bool noneBefore = world.LevelWorld == null;

            world.EnterLevel(0, level, data);
            world.Actors.BuildFrom(level, data.GameData.ObjectClassProperties, common, game, world.Creatures, session);
            world.Bodies.MakeAllFor(level, common);
            world.IsLevelBuilt = true;
            world.MakeMotion(data);

            UWLevelWorld core = world.OwnWorld;
            IUWWorld levelWorld = world.LevelWorld;

            MissileCheck(name + "none for the rules before a level; then the core world, made once, the session's level, data and index",
                noneBefore && core != null && world.OwnWorld == core && levelWorld == core && core.Level == level
                && core.Data == data && core.LevelIndex == 0 && core.LevelCount == data.Session.World.Levels.Count
                && core.Session == session, true);

            MissileCheck(name + "the tile questions, the edit and the placement made once for the level, one on the other",
                core.Tiles != null && core.Tiles == world.Queries && core.Tiles.Level == level
                && world.Edit == world.Edit && world.Edit.Queries == core.Tiles
                && world.Placement == world.Placement && world.Placement.Edit == world.Edit
                && world.Edit.Bodies == world.Bodies && world.Edit.Actors == world.Actors && world.Edit.Doors == world.Doors, true);

            MissileCheck(name + "the edit's player: off the map before his motion (D151 (a)); without a seat a silent presentation, no schedules, no travel",
                world.PlayerTile().X == -100 && world.Edit.PlayerTile().X == -100
                && core.Presentation != null && !core.Presentation.ShowsMessages && session.SchedulesUw2.Host() == null
                && !core.Travel(new UWTravelTarget()), true);

            // THINGS IN AND OUT (an open square in the level's middle, or the second game's start).
            int open = game == UWGame.Uw2
                ? UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis)
                : GoldenMiddleOpenTile(level);
            UWTilePos at = new UWTilePos(open % UWWorldScale.TilesPerAxis, open / UWWorldScale.TilesPerAxis);
            UWTile tile = level.GetTile(at.X, at.Y);
            int countBefore = tile.ObjectsInTile.Count;
            int floorZ = ((tile.FloorHeight >> 4) & 0xF) * 8;

            // A new thing of kind 1 on the square's middle eighth at its floor (put_at starts at the thing's own spot).
            UWObject NewThing()
            {
                UWObject created = new UWObjectFactory(common, null).Create(1);

                created.XPos = 4;
                created.YPos = 4;
                created.ZPos = (ushort)floorZ;

                return created;
            }

            UWObject obj = NewThing();
            bool put = core.Objects.PutAt(obj, at, 2);
            UWTile putTile = level.GetTile(obj.TileX, obj.TileY);
            bool listed = putTile != null && putTile.ObjectsInTile.Contains(obj);
            bool removed = core.Objects.Remove(obj);
            bool gone = putTile != null && !putTile.ObjectsInTile.Contains(obj);
            bool again = core.Objects.Remove(obj);

            MissileCheck(name + "a thing put at a square lies in a list; removed it leaves it, a second time it is in none (D150 (a))",
                put && listed && removed && gone && !again, true, put + "/" + listed + "/" + removed + "/" + gone + "/" + again);

            float x = UWUnits.SubTileToWorldAxis(at.X, 4);
            float z = UWUnits.SubTileToWorldAxis(at.Y, 4);
            UWObject dropped = NewThing();
            bool wasDropped = core.Objects.DropAt(dropped, x, z);

            MissileCheck(name + "dropped at a world point: on that square at its eighth, at the head of its list (creat_spell's Obj_Add)",
                wasDropped && dropped.TileX == at.X && dropped.TileY == at.Y && dropped.XPos == 4 && dropped.YPos == 4
                && tile.ObjectsInTile.Count > 0 && tile.ObjectsInTile[0] == dropped, true,
                dropped.TileX + "/" + dropped.TileY + " " + dropped.XPos + "/" + dropped.YPos);

            core.Objects.Remove(dropped);

            UWObject toPlayer = NewThing();

            core.Objects.DropAtPlayer(toPlayer);
            core.Objects.DropAroundPlayer(toPlayer);

            MissileCheck(name + "at a player with no motion nothing is dropped; the gift to the hand with no inventory fails",
                tile.ObjectsInTile.Count == countBefore
                && (session.PlayerState.Inventory != null || !core.Objects.GiveToHand(toPlayer, false)), true,
                tile.ObjectsInTile.Count + " vs " + countBefore + (session.PlayerState.Inventory != null ? ", an inventory" : ""));

            // THE CREATURES BY INDEX.
            UWCreatureActor actor = null;

            foreach (UWCreatureActor candidate in world.Actors.Active)
            {
                if (candidate != null && candidate.Npc != null && candidate.Npc != null && candidate.CurrentHitPoints > 10)
                {
                    actor = candidate;

                    break;
                }
            }

            if (actor == null)
            {
                Check.Pass(name + "creatures", "no creature with more than 10 hit points on the first level: skipped");
            }
            else
            {
                int before = actor.CurrentHitPoints;
                int byIndex = core.Creatures.HitPointsOf(actor.Index);

                core.Blows.Damage(UWDamageTarget.Creature(actor.Index, UWLevelWorld.NoBody), UWBlow.PlayerBlow(5));

                int afterNoBody = actor.CurrentHitPoints;

                core.Blows.Damage(UWDamageTarget.Creature(actor.Index), UWBlow.PlayerBlow(5));

                int afterBlow = actor.CurrentHitPoints;

                MissileCheck(name + "a creature by its index: its hit points, none at 0 and 1; a blow on no body falls on nothing, by its index it lands",
                    core.Creatures.ActorAt(actor.Index) == actor && core.Creatures.ActorAt(0) == null && core.Creatures.ActorAt(1) == null
                    && byIndex == before && afterNoBody == before && afterBlow < before, true,
                    "index " + actor.Index + ": " + before + " -> " + afterNoBody + " -> " + afterBlow);

                UWObject gift = NewThing();
                bool atCreature = core.Objects.DropAtCreature(gift, actor.Npc);
                int away = Math.Max(Math.Abs(gift.TileX - actor.Npc.RecordTileX), Math.Abs(gift.TileY - actor.Npc.RecordTileY));

                MissileCheck(name + "dropped at a creature: around its record's spot (near_mob_put_at, radius 5 eighths)",
                    !atCreature || away <= 1, true, atCreature + ", " + away + " squares away");

                if (atCreature)
                    core.Objects.Remove(gift);
            }

            // THE WARD RUNE AND THE BOULDER.
            bool rune = core.Objects.SpawnWardRune(at.X, at.Y);
            bool boulder = core.Objects.DropBoulder(UWObjectIds.LargeBoulderB, at.X, at.Y);
            int flights = world.Motion.Mobile.FlightCount;

            world.Motion.EndAllFlights();

            MissileCheck(name + "a ward rune cast on the square; a boulder dropped there flies", rune && boulder && flights == 1, true,
                rune + "/" + boulder + ", " + flights + " flights");

            // THE CREATURES' WORLD: the session's, made once, from the session alone.
            UWLevelCreatures creatures = world.Creatures;

            MissileCheck(name + "the creatures' world made once on the session: the core world, the session's motion engines, the body height from the data",
                creatures != null && world.Creatures == creatures && creatures.World == levelWorld
                && creatures.Motion == world.Motion.CreatureMotion && creatures.Route == world.Motion.TileRoute
                && creatures.Traverse == world.Motion.TileTraverse && creatures.PlayerBodyHeightZ > 0, true,
                "body height " + creatures.PlayerBodyHeightZ);

            MissileCheck(name + "the creatures' player before his motion: none, nothing to see, no defender, the view tile off the map; no port, no talk, theme 0",
                !creatures.HasPlayer && !creatures.SnapshotPlayer().Exists && !creatures.TryGetPlayerAsDefender(out _, out _, out _)
                && creatures.ViewTile.X == -100 && !creatures.CanTalk && creatures.MusicTheme == 0, true);

            UWObject staticObject = NewThing();

            core.Objects.PutAt(staticObject, at, 2);

            int staticIndex = world.Motion.Mobile.StaticIndexOf(staticObject);
            bool hasStatic = creatures.TryGetStaticObject(staticIndex, out UWObject staticSeen);
            bool notStatic = !creatures.TryGetStaticObject(1, out _);

            core.Objects.Remove(staticObject);

            MissileCheck(name + "a lying thing's collision index answered from the session's motion, a creature's refused", hasStatic && staticSeen == staticObject && notStatic, true,
                "index " + staticIndex + ": " + hasStatic + "/" + (staticSeen == staticObject) + "/" + notStatic);

            UWObject door = null;

            foreach (UWObject candidate in level.Masterlist)
            {
                if (candidate != null && UWObjectIds.IsDoor(candidate.ID) && candidate.TileX < UWWorldScale.TilesPerAxis
                    && world.Bodies.Of(candidate, null, level) != null)
                {
                    door = candidate;

                    break;
                }
            }

            if (door != null)
            {
                UWMeleeContact doorContact = creatures.DoorContact(door);
                UWContactPoint doorPoint = doorContact.Place as UWContactPoint;

                MissileCheck(name + "a door's contact: its body as the target, named by its id, at the data's point (D154 (a)); a thing that is no door none",
                    doorContact.Kind == UWMeleeContactKind.Object && doorContact.Target.Body != null
                    && doorContact.Name == string.Format("object 0x{0:X3}", door.ID) && doorPoint != null && doorPoint.Object == door
                    && doorPoint.X8 == (door.TileX << 3) + door.XPos && doorPoint.Y8 == (door.TileY << 3) + door.YPos
                    && creatures.DoorContact(NewThing()).Kind == UWMeleeContactKind.Nothing, true,
                    doorContact.Kind + " " + doorContact.Name);
            }
            else
            {
                Check.Pass(name + "a door's contact", "no door with a body on the first level: skipped");
            }

            MissileCheck(name + "no attacker, no defender", creatures.FindMeleeDefender(null, 4).Kind == UWMeleeContactKind.Nothing, true);

            if (actor != null)
            {
                int from = actor.Npc.TileX;
                int fromY = actor.Npc.TileY;

                creatures.MoveObjectData(actor.Npc, at.X, at.Y);

                bool moved = tile.ObjectsInTile.Contains(actor.Npc);

                creatures.MoveObjectData(actor.Npc, from, fromY);

                bool back = !tile.ObjectsInTile.Contains(actor.Npc) && level.GetTile(from, fromY).ObjectsInTile.Contains(actor.Npc);
                bool launched = creatures.LaunchMissile(actor, MissileArrow, 0, 1, UWDamageTypes.Physical, 0);
                int flightCount = world.Motion.Mobile.FlightCount;

                world.Motion.EndAllFlights();

                MissileCheck(name + "a creature's record moved between tile lists by the world edit and back; its missile flies",
                    moved && back && launched && flightCount == 1, true, moved + "/" + back + "/" + launched + ", " + flightCount + " flights");
            }

            // THE PORT: ASKED FOR THE PICTURES ONLY.
            List<string> shownLog = new List<string>();
            UWObject shown = NewThing();

            core.Objects.PutAt(shown, at, 2);

            world.Edit.PutInWater(shown, at.X, at.Y);
            core.Objects.SetHidden(shown, true);

            bool noPort = !core.Objects.Redraw(shown);

            session.Ports.World = new WorldPortLog(shownLog);
            session.Ports.Presentation = new LoggingPresentation(shownLog);
            core.Objects.SetHidden(shown, true);

            bool redrawn = core.Objects.Redraw(shown);

            core.Objects.ShowEffectAt(shown, UWObjectMechanics.SplashEffectObjectId, 1f);
            world.Edit.PutInWater(shown, at.X, at.Y);

            bool splashes = session.Game.Facts.Motion.PutDownSplashes;
            string log = string.Join(", ", shownLog);

            MissileCheck(name + "the port shows what the core world asks: hidden, redrawn, the effect at the thing's spot, "
                + (splashes ? "the put-down's splash" : "no splash in this game") + "; nothing without it",
                noPort && redrawn && ReferenceEquals(core.Presentation, session.Presentation)
                && shownLog.Contains("hidden " + shown.ID + " True") && shownLog.Contains("redraw " + shown.ID)
                && shownLog.Exists(line => line.StartsWith("effect")) && shownLog.Contains("splash " + at.X + "/" + at.Y) == splashes, true, log);

            // THE CREATURES' PORT, THE TALK'S AND THE PLATES.
            UWContactPoint point = new UWContactPoint(null, (at.X << 3) + 4, (at.Y << 3) + 4, floorZ);
            UWMeleeContact wall = UWMeleeContact.OfWorld("the wall", point);

            creatures.ShowBlowOnWorld(actor, wall);

            bool noCreaturePort = !creatures.CanTalk && creatures.MusicTheme == 0;
            CreaturePortLog creaturePort = new CreaturePortLog { RemoteEye = new UWTilePos(5, 6) };

            session.Ports.Creatures = creaturePort;
            session.Ports.Talk = new RecordingUsePort();
            creatures.ShowBlowOnWorld(actor, wall);
            creatures.ShowBlowOnObject(actor, UWMeleeContact.OfObject(default, true, "a thing", point), 5);
            creatures.ShowBlowOnPlayer(default);
            creatures.MarkCombatMusic();

            string creatureLog = string.Join(", ", creaturePort.Log);

            MissileCheck(name + "the creatures' port shows the blows at the data's point, plays the fight's music, and its remote eye is the view tile; a talk can open through the talk's port",
                noCreaturePort && creatures.CanTalk && creatures.MusicTheme == 7 && creatures.ViewTile.X == 5 && creatures.ViewTile.Y == 6
                && creaturePort.Log.Count == 4 && creaturePort.Log[0] == "blow on world " + point.X8 + "/" + point.Y8
                && creaturePort.Log[1] == "blow on object " + point.X8 + "/" + point.Y8, true, creatureLog);

            // THE FIGHT LEFT BY A RULE: the core's, the music through the port; nothing without a drawn weapon.
            FightMusicPort music = new FightMusicPort();

            session.Ports.Presentation = music;
            core.Player.LeaveCombatMode();

            bool sheathedBefore = music.Changes.Count == 0;

            session.Start.NewCharacter(new UWNewCharacter(session.Rules) { Name = "Sheath" });
            session.PlayerState.DrawWeapon(true);

            bool drawn = session.Command.IsFight;

            core.Player.LeaveCombatMode();

            UWFightChange wanted = game == UWGame.Uw2 ? UWFightChange.PutAway : UWFightChange.Sheathed;

            MissileCheck(name + "the avatar leaves the fight by the core: the weapon put away, the music told, nothing with none drawn",
                sheathedBefore && drawn && !session.Command.IsFight && music.Changes.Count == 1 && music.Changes[0] == wanted, true,
                sheathedBefore + " " + drawn + " " + session.Command.IsFight + " " + string.Join(", ", music.Changes));

            session.Ports.World = null;
            session.Ports.Presentation = null;
            session.Ports.Creatures = null;
            session.Ports.Talk = null;

            IUWTrapHost plateHost = world.Traps.IntoScroll(UWTrapRules.Setter.Thing);

            bool platesUnseated = core.CheckPlates(at.X, at.Y, floorZ, UWTrapRulesUw2.EnterMode, UWTrapRules.Setter.Thing);
            int firedUnseated = core.Creatures.Respawn(true);

            MissileCheck(name + "the plates' host is the session's by the setter (D155 (a), G-f4b); without a port the tile "
                + "without a plate fires nothing", plateHost != null && plateHost.Firing.ByThing && !platesUnseated, true,
                (plateHost != null) + " " + platesUnseated);

            // The first game's level holds respawn traps (four fire); the second game's checked level none.
            MissileCheck(name + "the night's respawn fires its traps without a port too (the session's silent host, G-f4c-1)",
                game == UWGame.Uw2 || firedUnseated > 0, true, firedUnseated + " fired");

            core.Objects.Remove(shown);
            world.DropMotion();
        }
    }
}
