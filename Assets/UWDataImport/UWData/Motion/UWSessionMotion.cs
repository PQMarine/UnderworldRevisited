#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE MOTION: what the session's motion shows - a flight's picture and its step time, the sounds and
    /// effects of a launch, an impact, a landing and a hit, the splash, a talisman's flames, the report of the player's hits -,
    /// and the engine's modern motor. Without a port the flights fly and strike all the same.
    /// </summary>
    public interface IUWMotionPort
    {
        /// <summary>A flight took a step of its motion (its phase changed): the picture's step time.</summary>
        void FlightStepped(UWFlight flight);

        /// <summary>A flight's picture goes (its flight ended or the level's things went).</summary>
        void EndView(UWFlight flight);

        /// <summary>A new flight's picture.</summary>
        void ShowFlight(UWFlight flight);

        void PlayLaunchSound(UWFlight flight, int sound, int volume, bool follows);

        void ShowImpact(UWFlight flight, int effectObjectId, float seconds, bool atRecord);

        void PlaySoundAtFlight(UWFlight flight, int sound, bool atRecord);

        void ShowSmoke(UWMobileRecord record, int effectObjectId, float seconds);

        void PlaySoundAtCreature(UWCreatureActor actor, int sound, int volume);

        void ShowCreatureHit(UWCreatureActor actor, int part, int damage, int missileZ);

        /// <summary>The player's missile hit a creature (the eyes).</summary>
        void ReportCreatureHit(UWFlight flight, UWCreatureActor actor);

        /// <summary>The player's missile hit an object (its flash at the hit's height).</summary>
        void ReportObjectHit(UWFlight flight, UWObject struck, int hitZ);

        void PlaySoundAtObject(UWFlight flight, UWObject struck, int sound, int volume);

        /// <summary>A sound at an eighth of the level, on its floor (the motion's landing and bounce).</summary>
        void PlaySoundAt(int sound, int x8, int y8, int volume);

        /// <summary>A sound at a thing in flight's record.</summary>
        void PlaySoundAtRecord(int sound, UWMobileRecord record, int volume);

        /// <summary>An effect's picture at a record for its length in frames (the homing dart's trail).</summary>
        void ShowEffectAtRecord(int effectObjectId, UWMobileRecord record, int frames);

        /// <summary>The splash's picture where a thing fell into water (the sound is the core's).</summary>
        void ShowSplash(UWMobileRecord record);

        /// <summary>A talisman burnt in the volcano's lava at a record's place, remaining still to go after it: the
        /// flames.</summary>
        void ShowTalismanFlames(UWMobileRecord record, int remaining);

        /// <summary>THE ENGINE'S MODERN MOTOR on a motion world (IUWModernMotor; float by design, every engine keeps its own,
        /// outside the rules).</summary>
        IUWModernMotor NewModernMotor(IUWMotionWorld world, UWCommonObjectProperties properties);
    }

    /// <summary>
    /// THE MOTION CORES ARE THE SESSION'S: the mobile world (the bodies of a tile, the transient indices, the flights' list, the
    /// probes, the queues), the flights' motion, the missiles' rules, the creatures' motion, their route and traverse - made by
    /// the level build once its data is there and kept for the session (a level's build forgets the flights, which stay in
    /// their level's data). Their picture and sound go through the port (IUWMotionPort).
    ///
    /// This class answers the four hosts from the session: the level and its index (UWSessionWorld), the game's data, the
    /// player's motion, vitals and defender (UWSessionPlayer), the creatures' actors and bodies, the critter clock, the
    /// random.
    /// </summary>
    public sealed class UWSessionMotion : IUWMobileWorldHost, IUWMotionWorld, IUWMobileObjectHost, IUWMissileWorldHost
    {
        /// <summary>A creature target with no actor's body (the struck creature is gone).</summary>
        private static readonly object s_noBody = new object();

        private readonly UWGameSession _session;

        private readonly DataImport _data;

        public UWSessionMotion(UWGameSession session, DataImport data)
        {
            _session = session;
            _data = data;
            Mobile = new UWMobileWorld(this, this);
            ObjectMotion = new UWMobileObjectMotion(this, this, data.GameData.CommonObjectProperties);
            Missiles = new UWMissileWorld(this);
            TileRoute = new UWTileRoute();
            TileTraverse = new UWTileTraverse(this, data.GameData.CommonObjectProperties, TileRoute);
            CreatureMotion = new UWCreatureMotion(this, data.GameData.CommonObjectProperties);

            // A peaceful creature in the second game's castle walks through the player (UWCreaturePass).
            CreatureMotion.Core.PassesThrough = PassesThrough;
        }

        /// <summary>The front end's port, null without one.</summary>
        private IUWMotionPort? Port => _session.Ports.Motion;

        /// <summary>The data the motion was made with.</summary>
        public DataImport Data => _data;

        /// <summary>The core's mobile world: bodies, indices, flights, probes, queues.</summary>
        public UWMobileWorld Mobile { get; }

        /// <summary>The flying objects' motion (UWMobileObjectMotion).</summary>
        public UWMobileObjectMotion ObjectMotion { get; }

        /// <summary>The missiles' rules: the launches, the hits, the blast, the walk-in.</summary>
        public UWMissileWorld Missiles { get; }

        /// <summary>The creatures' tile routes (the straight line and the path search of UW.EXE).</summary>
        public UWTileRoute TileRoute { get; }

        public UWTileTraverse TileTraverse { get; }

        /// <summary>The creatures' motion on the same world: UWCreatureMovement.RunMotion steps its record on it.</summary>
        public UWCreatureMotion CreatureMotion { get; }

        /// <summary>The pass test for the cores that move the player and the creatures (UWMobileWorld.PassesThrough).</summary>
        public System.Func<int, UWMotionBody, bool> PassesThrough => Mobile.PassesThrough;

        /// <summary>The engine's modern motor on this world (IUWMotionPort.NewModernMotor); without a port an error, the modern
        /// scheme needs one.</summary>
        public IUWModernMotor CreateModernMotor(UWCommonObjectProperties properties)
        {
            if (Port == null)
                throw new System.InvalidOperationException("The session has no motion port to make the modern motor (UWSessionPorts.Motion).");

            return Port.NewModernMotor(this, properties);
        }

        // ------------------------------------------------- The flights at the frame

        /// <summary>A flight took a step: its picture's step time.</summary>
        public void FlightStepped(UWFlight flight)
        {
            Port?.FlightStepped(flight);
        }

        private void EndFlightView(UWFlight flight)
        {
            Port?.EndView(flight);
        }

        /// <summary>The flight of this record is over: out of the list, its picture gone.</summary>
        public void EndFlight(UWMobileRecord record)
        {
            Mobile.EndFlight(record, false, EndFlightView);
        }

        /// <summary>The level is left or built anew: the flights' records stay in that level's InFlight and fly on when the
        /// player comes back (UWMissileWorld.ResumeFlights); their pictures go with the old level's.</summary>
        public void ForgetFlights()
        {
            Mobile.ForgetFlights();
        }

        /// <summary>The level's things in flight wiped with every object (Armageddon): their pictures go too.</summary>
        public void EndAllFlights()
        {
            Mobile.EndAllFlights(EndFlightView);
        }

        // ------------------------------------------------- IUWMobileWorldHost

        public UWLevel? Level => _session.World.CurrentLevel;

        public UWGameSession Session => _session;

        public UWCommonObjectProperties Properties => _data.GameData.CommonObjectProperties;

        public UWTerrain Terrain => _data.GameData.Terrain;

        private UWPlayerMotion? PlayerMotion => _session.PlayerState.Motion;

        /// <summary>The player's body: his motion's params block says where he is; before it none.</summary>
        public bool TryGetPlayerBody(out int tileX, out int tileY, out UWMotionBody body)
        {
            UWPlayerMotion? motion = PlayerMotion;

            if (motion == null)
            {
                tileX = -1;
                tileY = -1;
                body = default;

                return false;
            }

            tileX = motion.TileX;
            tileY = motion.TileY;
            body = motion.Body;

            return true;
        }

        /// <summary>The player's eighths (his params block's X and Y &gt;&gt; 5) and feet; false before his motion.</summary>
        public bool TryGetPlayerEighths(out int x8, out int y8, out int feetZ)
        {
            UWPlayerMotion? motion = PlayerMotion;

            if (motion == null)
            {
                x8 = 0;
                y8 = 0;
                feetZ = 0;

                return false;
            }

            UWMotionParams p = motion.Params;

            x8 = p.X >> 5;
            y8 = p.Y >> 5;
            feetZ = motion.FeetZPos;

            return true;
        }

        // ------------------------------------------------- IUWMotionWorld

        public bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain)
        {
            return Mobile.TryGetTile(tileX, tileY, out type, out floorNibble, out terrain);
        }

        public void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into)
        {
            Mobile.GetBodiesInTile(tileX, tileY, into);
        }

        /// <summary>The original's rand, 0..0x7FFF, from the session's generator.</summary>
        public int Random()
        {
            return _session.Random.Next(UWOriginalRandom.Range);
        }

        /// <summary>A mover walked into something usable: a flying missile strikes it (UWMissileWorld.WalkedInto, do_objhit
        /// as the original), what is no flight is a rune.</summary>
        public void UseOnMover(int otherIndex, int moverIndex, int hitTileX, int hitTileY)
        {
            if (!Missiles.WalkedInto(otherIndex, moverIndex))
                Mobile.QueueRune(otherIndex, moverIndex);
        }

        /// <summary>A mover's box met a move trigger: queued for after the motion (UWMobileWorld.TriggerMove).</summary>
        public int TriggerMove(int moverIndex, int otherIndex, int hitTileX, int hitTileY)
        {
            return Mobile.TriggerMove(moverIndex, otherIndex);
        }

        /// <summary>A flight struck the player, a creature or a lying object (UWMissileWorld.MissileHits).</summary>
        public bool MissileHits(int moverIndex, int otherIndex, int moverTileX, int moverTileY)
        {
            return Missiles.MissileHits(moverIndex, otherIndex);
        }

        /// <summary>
        /// The momentum transfer (seg029_29EE_3, bounce_obj): a creature's actor takes the heading, the speed and the vertical
        /// speed; a thing in flight takes them into its record (it flies on ahead, from its next step on); a lying object is
        /// KNOCKED LOOSE - a flight again with the transferred motion and no gravity bit, out of the world until it rests.
        /// </summary>
        public void PushObject(int otherIndex, int heading, int speed, int vz, int hitTileX, int hitTileY)
        {
            UWCreatureActor? actor = UWMobileWorld.IsCreatureIndex(otherIndex) ? _session.World.Actors.AtIndex(otherIndex) : null;

            if (actor != null)
            {
                actor.Movement.Push(heading, speed, vz);

                return;
            }

            UWFlight? flight = Mobile.FlightAt(otherIndex);

            if (flight != null)
            {
                // The record turns; the picture follows at the flight's next step - while Freeze Time holds it the arrow
                // stays as it is (as in the original).
                UWMobileObjectMotion.Push(flight.Record, heading, speed, vz);

                return;
            }

            UWObject? staticObject = UWMobileWorld.IsStaticIndex(otherIndex) ? Mobile.StaticObjectAt(otherIndex) : null;

            if (staticObject == null)
                return;

            UWMobileRecord record = new UWMobileRecord
            {
                Object = staticObject,
                Index = Mobile.NewFlightIndex(),
                XPos = staticObject.XPos & 7,
                YPos = staticObject.YPos & 7,
                ZPos = staticObject.ZPos & 0x7F,
                Octant = staticObject.Heading & 7,
                Hp = staticObject.Quality & 0x3F
            };

            ObjectMotion.MakeMobile(record, staticObject.TileX, staticObject.TileY);

            // The write-back of the transferred params (ApplyProjectileMotion on the struck record): heading, speed byte,
            // vertical speed field; a static object's gravity is 0.
            UWMobileObjectMotion.Push(record, heading, speed, vz);
            record.GravityBit = false;
            record.StaticHeading = staticObject.Heading & 7;

            // Out of the world through the session's core world, so without a scene a thing is knocked loose all the same.
            if (!_session.World.OwnWorld.Objects.Remove(staticObject))
                return;

            // The thing comes back to rest as the same object and gets a fresh index then.
            Mobile.ForgetStatic(otherIndex);
            Missiles.KnockLoose(record);
        }

        public void PlaySoundAt(int sound, int x8, int y8, int volume)
        {
            Port?.PlaySoundAt(sound, x8, y8, volume);
        }

        // ------------------------------------------------- IUWMobileObjectHost

        /// <summary>The player's feet on his motion (index 1), or a creature's object by its actor (a creature without a picture
        /// has a spot too).</summary>
        public bool TryGetSourceSpot(int index, out int x8, out int y8, out int z)
        {
            x8 = 0;
            y8 = 0;
            z = 0;

            if (index == UWMobileWorld.PlayerIndex)
            {
                UWPlayerMotion? motion = PlayerMotion;

                if (motion == null)
                    return false;

                x8 = (motion.TileX << 3) + (motion.Body.XPos & 7);
                y8 = (motion.TileY << 3) + (motion.Body.YPos & 7);
                z = motion.Body.ZPos;

                return true;
            }

            UWCreatureActor? actor = UWMobileWorld.IsCreatureIndex(index) ? _session.World.Actors.AtIndex(index) : null;
            UWObject? npc = actor != null && actor.HasOwnData ? actor.Npc : null;

            if (npc == null)
                return false;

            x8 = (npc.TileX << 3) + (npc.XPos & 7);
            y8 = (npc.TileY << 3) + (npc.YPos & 7);
            z = npc.ZPos;

            return true;
        }

        public int DungeonLevel => _session.World.LevelIndex + 1;

        public int ClockPhase => _session.CritterClock.Phase;

        public void MoveToTile(UWMobileRecord record, int oldTileX, int oldTileY, int newTileX, int newTileY)
        {
            // A flight is in no tile list; the scans ask the flights themselves.
        }

        /// <summary>The impact or the lava hurts the thing in flight (UWMissileWorld.DamageSelf).</summary>
        public bool DamageSelf(UWMobileRecord record, int damage, int type)
        {
            return Missiles.DamageSelf(record, damage, type);
        }

        public void PlaySoundAtObject(int sound, UWMobileRecord record, int volume)
        {
            Port?.PlaySoundAtRecord(sound, record, volume);
        }

        /// <summary>The homing dart's trail (UWHomingDartRules): the picture at the record's place for its length.</summary>
        public void ShowEffectAtObject(int effectObjectId, UWMobileRecord record, int frames)
        {
            Port?.ShowEffectAtRecord(effectObjectId, record, frames);
        }

        /// <summary>The splash's picture (the core played the water sound at the impact), then mob_to_static's do_filanium (the
        /// djinn quest's oil in the mud, the second game only).</summary>
        public void Splash(UWMobileRecord record)
        {
            Port?.ShowSplash(record);
            _session.DjinnRulesUw2.OilInWater(record.Object, Level, record.TileX, record.TileY,
                _session.PlayerState.Record.FileUw2, _session.Presentation);
        }

        /// <summary>A talisman in the volcano's lava (UWEndgameRules.TalismanInLava): true when it is destroyed - then it
        /// vanishes like a sinking thing -, with the flames of all but the last.</summary>
        public bool TalismanBurns(UWMobileRecord record, int tileX, int tileY)
        {
            IUWWorld? world = World;

            if (world == null || record.Object == null)
                return false;

            UWEndgameRules.TalismanOutcome outcome = _session.EndgameRules.TalismanInLava(world, record.Object, tileX, tileY,
                out int remaining);

            if (outcome == UWEndgameRules.TalismanOutcome.Flame)
                Port?.ShowTalismanFlames(record, remaining);

            return outcome == UWEndgameRules.TalismanOutcome.Flame || outcome == UWEndgameRules.TalismanOutcome.Last;
        }

        /// <summary>A light source come to rest is put out (UWObjectMechanics.ExtinguishInWorld).</summary>
        public void OnDemoted(UWMobileRecord record)
        {
            _session.ObjectMechanics.ExtinguishInWorld(record.Object, _data.GameData.Textures);
        }

        /// <summary>DetonateProjectile at rest: the blast on the tile and the explosion's picture (UWMissileWorld.Detonate).</summary>
        public int Detonate(UWMobileRecord record, int tileX, int tileY, int owner)
        {
            return Missiles.Detonate(record, tileX, tileY, owner);
        }

        public void Remove(UWMobileRecord record)
        {
            EndFlight(record);
        }

        /// <summary>mob_to_static: the flight ends, the object takes its quality, heading and place and is laid at the head of
        /// its tile's list; in the second game a thing come to rest is an arrival on the plates
        /// (UWTrapFacts.RestingThingPlateMode).</summary>
        public void PlaceAtRest(UWMobileRecord record, int octant, int quality)
        {
            Mobile.EndFlight(record, true, EndFlightView);

            UWObject? resting = record.Object;
            UWSessionWorld world = _session.World;

            if (resting == null)
                return;

            resting.Quality = (ushort)(quality & 0x3F);
            resting.Heading = (ushort)(octant & 7);
            resting.TileX = record.TileX;
            resting.TileY = record.TileY;
            resting.XPos = (ushort)record.XPos;
            resting.YPos = (ushort)record.YPos;
            resting.ZPos = record.ZPos;

            // Laid down through the session's placement once the level is built, so without a scene a thing come to rest
            // still enters the lists.
            if (world.IsLevelBuilt && world.CurrentLevel != null)
                world.Placement.PlaceResting(resting, record.TileX, record.TileY, UWWorldEdit.Arrival.Landed);

            int plateMode = _session.Game.Facts.Traps.RestingThingPlateMode;

            // The plates under it through the core world.
            if (plateMode >= 0 && world.CurrentLevel != null)
                world.OwnWorld.CheckPlates(record.TileX, record.TileY, record.ZPos, plateMode, UWTrapRules.Setter.Thing);
        }

        // ------------------------------------------------- IUWMissileWorldHost

        /// <summary>The session's world for the missiles' rules (UWSessionWorld.LevelWorld, the core world).</summary>
        public IUWWorld? World => _session.World.LevelWorld;

        DataImport IUWMissileWorldHost.Data => _data;

        public UWPlayerVitals? PlayersVitals => _session.PlayerState.Vitals;

        /// <summary>THE SESSION'S PLAYER AS A DEFENDER, one answer for the creature's blow and the flight's hit: his motion with his
        /// vitals, the status refreshed by the game's player host where it runs (in noclip the first game's is off: the status of
        /// the last frame), his defender, his feet and his body's height from COMOBJ.DAT (UWGlowingRockRules.PlayerBodyHeightZ).</summary>
        public bool TryGetPlayerDefender([NotNullWhen(true)] out IUWAttackDefender? defender, out int feetZ, out int bodyHeightZ)
        {
            UWSessionPlayer player = _session.PlayerState;
            UWPlayerMotion? motion = player.Vitals != null ? player.Motion : null;

            defender = null;
            feetZ = 0;
            bodyHeightZ = 0;

            if (motion == null)
                return false;

            player.Host?.RefreshStatus();

            defender = player.Defender;
            feetZ = motion.FeetZPos;
            bodyHeightZ = UWGlowingRockRules.PlayerBodyHeightZ(_data.GameData.CommonObjectProperties);

            return true;
        }

        public void ShowFlight(UWFlight flight)
        {
            Port?.ShowFlight(flight);
        }

        public void EndView(UWFlight flight)
        {
            Port?.EndView(flight);
        }

        public void PlayLaunchSound(UWFlight flight, int sound, int volume, bool follows)
        {
            Port?.PlayLaunchSound(flight, sound, volume, follows);
        }

        public void ShowImpact(UWFlight flight, int effectObjectId, float seconds, bool atRecord)
        {
            Port?.ShowImpact(flight, effectObjectId, seconds, atRecord);
        }

        public void PlaySoundAtFlight(UWFlight flight, int sound, bool atRecord)
        {
            Port?.PlaySoundAtFlight(flight, sound, atRecord);
        }

        public void ShowSmoke(UWMobileRecord record, int effectObjectId, float seconds)
        {
            Port?.ShowSmoke(record, effectObjectId, seconds);
        }

        /// <summary>The actor's own body.</summary>
        public bool CreatureTakesBlows(UWCreatureActor actor)
        {
            return actor.Body != null && actor.Body.TakesBlows;
        }

        public UWDamageTarget CreatureTarget(UWCreatureActor actor)
        {
            return actor.Body != null ? UWDamageTarget.Creature(actor.Index, actor.Body) : UWDamageTarget.Creature(0, s_noBody);
        }

        public void PlaySoundAtCreature(UWCreatureActor actor, int sound, int volume)
        {
            Port?.PlaySoundAtCreature(actor, sound, volume);
        }

        public void ShowCreatureHit(UWCreatureActor actor, int part, int damage, int missileZ)
        {
            Port?.ShowCreatureHit(actor, part, damage, missileZ);
        }

        public void ReportCreatureHit(UWFlight flight, UWCreatureActor actor)
        {
            Port?.ReportCreatureHit(flight, actor);
        }

        /// <summary>A struck thing's body by the data (UWBodies.Of): none for a creature, which is struck as one.</summary>
        public bool TryGetObjectTarget(UWObject struck, out UWDamageTarget target)
        {
            UWBody? body = _session.World.Bodies.Of(struck, null, Level);

            target = body != null ? UWDamageTarget.ObjectOf(null, body) : default;

            return body != null;
        }

        /// <summary>A door by its kind (UWObjectIds.IsDoor).</summary>
        public bool IsShownDoor(UWObject door)
        {
            return UWObjectIds.IsDoor(door.ID);
        }

        public void ReportObjectHit(UWFlight flight, UWObject struck, int hitZ)
        {
            Port?.ReportObjectHit(flight, struck, hitZ);
        }

        public void PlaySoundAtObject(UWFlight flight, UWObject struck, int sound, int volume)
        {
            Port?.PlaySoundAtObject(flight, struck, sound, volume);
        }

        /// <summary>The player's thrown orb rock on the orb (UWTybalOrbRules.SmashOrb), the rock not used up; the first game's
        /// alone, the ids are other things in the second.</summary>
        public bool SmashOrb(UWFlight flight, UWObject orb)
        {
            IUWWorld? world = World;

            if (orb == null || world == null || !flight.PlayersOwn || !_session.Game.Facts.Player.HasOrbLair)
                return false;

            _session.TybalOrbRules.SmashOrb(world, orb);

            return true;
        }

        public UWDjinnRulesUw2.BottleOutcome BottleBroken(int itemId, int tileX, int tileY)
        {
            IUWWorld? world = World;

            return world != null ? _session.ThingDestruction.BreakBottle(world, itemId, new UWTilePos(tileX, tileY))
                : UWDjinnRulesUw2.BottleOutcome.NotTheBottle;
        }
    }
}
