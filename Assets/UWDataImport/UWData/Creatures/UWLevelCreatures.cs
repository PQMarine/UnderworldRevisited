#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE CREATURES: what of the creatures' world (UWLevelCreatures) is a picture's or a sound's - their blows as
    /// they are seen and heard, the eye of a remote camera, the fight's music. Without a port nothing is shown and the theme
    /// is 0. Their talk opens through the talk's port (UWSessionTalk).
    /// </summary>
    public interface IUWCreaturePort
    {
        /// <summary>The tile under a remote camera's eye (the crystal ball, a trap's vision) while one looks; false without.</summary>
        bool TryGetRemoteEyeTile(out UWTilePos tile);

        /// <summary>A creature's blow on the player: the hit's sound, or the miss at his feet.</summary>
        void ShowBlowOnPlayer(in UWAttackOutcome outcome);

        /// <summary>A creature's blow on a thing with hit points: the flash at the point (moved onto the thing's picture)
        /// and the hit sound.</summary>
        void ShowBlowOnObject(UWCreatureActor attacker, UWContactPoint point, int volume);

        /// <summary>A creature's blow on the world - a wall, a thing without hit points: the flash, no sound of its own.</summary>
        void ShowBlowOnWorld(UWCreatureActor attacker, UWContactPoint point);

        /// <summary>The music theme playing now.</summary>
        int MusicTheme { get; }

        /// <summary>A fight is on: the combat music's mark.</summary>
        void MarkCombatMusic();
    }

    /// <summary>
    /// WHERE A CREATURE'S BLOW MET SOMETHING: the data's point - absolute eighths and the height - and
    /// the thing struck, null for a wall. The port moves a thing's point onto its picture's bounds;
    /// the wall's spark is find_wall_coll's eighth and height.
    /// </summary>
    public sealed class UWContactPoint
    {
        /// <summary>The thing struck, null for a wall.</summary>
        public readonly UWObject? Object;

        /// <summary>The point in absolute eighths (tile * 8 + the eighth).</summary>
        public readonly int X8;

        /// <summary>The point in absolute eighths (tile * 8 + the eighth).</summary>
        public readonly int Y8;

        /// <summary>The point's height in z units.</summary>
        public readonly int ZPos;

        public UWContactPoint(UWObject? obj, int x8, int y8, int zPos)
        {
            Object = obj;
            X8 = x8;
            Y8 = y8;
            ZPos = zPos;
        }

        /// <summary>A thing's own spot.</summary>
        public static UWContactPoint Of(UWObject obj)
        {
            return new UWContactPoint(obj, (obj.TileX << 3) + obj.XPos, (obj.TileY << 3) + obj.YPos, obj.ZPos);
        }
    }

    /// <summary>
    /// THE CORE CREATURES' WORLD: ICreatureWorld from the
    /// session alone - its motion, its world edit, its actors, bodies and missiles, its player - made once on the session's
    /// world (UWSessionWorld.Creatures) and handed to every actor at the level build. The melee probe and the bodies are
    /// the core's; the contact's point and name come from the data, the pictures and the music go
    /// through the port (IUWCreaturePort), the talk through the session's (UWSessionTalk).
    /// </summary>
    public sealed class UWLevelCreatures : ICreatureWorld
    {
        private readonly UWGameSession _session;

        private readonly UWSessionWorld _world;

        public UWLevelCreatures(UWGameSession session, UWSessionWorld world)
        {
            _session = session;
            _world = world;
        }

        /// <summary>The front end's port, null without one.</summary>
        private IUWCreaturePort? Port => _session.Ports.Creatures;

        public IUWWorld? World => _world.LevelWorld;

        // ------------------------------------------------- The motion engines

        public UWCreatureMotion? Motion => _world.Motion != null ? _world.Motion.CreatureMotion : null;

        public UWTileRoute? Route => _world.Motion != null ? _world.Motion.TileRoute : null;

        public UWTileTraverse? Traverse => _world.Motion != null ? _world.Motion.TileTraverse : null;

        public bool TryGetStaticObject(int index, out UWObject? obj)
        {
            obj = null;

            if (!UWMobileWorld.IsStaticIndex(index))
                return false;

            obj = _world.Motion != null ? _world.Motion.Mobile.StaticObjectAt(index) : null;

            return true;
        }

        /// <summary>The creature's record into the tile it walked on (UWWorldEdit.Move).</summary>
        public void MoveObjectData(UWNpc npc, int tileX, int tileY)
        {
            if (_world.CurrentLevel != null)
                _world.Edit.Move(npc, tileX, tileY);
        }

        // ------------------------------------------------- The other creatures

        public UWCreatureActor? ActorOf(UWObject obj) => _world.Actors.ActorOf(obj);

        // ------------------------------------------------- The player

        private UWPlayerMotion? PlayerMotion
        {
            get
            {
                UWSessionPlayer? player = _session.PlayerState;

                return player != null && player.Vitals != null ? player.Motion : null;
            }
        }

        public bool HasPlayer => PlayerMotion != null;

        /// <summary>The player's body height in z units for the creatures' sight and reach (UWGlowingRockRules), from the
        /// session's data.</summary>
        public int PlayerBodyHeightZ => UWGlowingRockRules.PlayerBodyHeightZ(_world.Data != null ? _world.Data.GameData.CommonObjectProperties : null);

        public CritterTarget SnapshotPlayer()
        {
            CritterTarget target = new CritterTarget();
            UWPlayerMotion? motion = PlayerMotion;

            UWSessionPlayer player = _session.PlayerState;
            UWPlayerVitals? vitals = player.Vitals;

            if (motion == null || vitals == null)
                return target;

            target.Exists = true;
            target.Index = UWCritterBrain.PlayerIndex;
            target.IsPlayer = true;
            target.IsCreature = true;
            target.ItemId = UWCritterBrain.PlayerItemId;
            target.X = (motion.TileX << 3) | ((motion.Params.X >> 5) & 7);
            target.Y = (motion.TileY << 3) | ((motion.Params.Y >> 5) & 7);
            target.ZPos = motion.FeetZPos;
            target.TileX = motion.TileX;
            target.TileY = motion.TileY;
            target.ObjectHeight = PlayerBodyHeightZ;
            target.FacingEighth = motion.Body.Direction;
            target.Loudness = vitals.Noise.Quietness;
            target.Visibility = vitals.Noise.Visibility;
            target.HitPoints = vitals.CurrentHP;
            target.Goal = 0;
            target.IsAlly = false;
            target.Kind = 0;
            // The session player's drawn weapon, both games (the creatures turn to an armed player, UWCritterBrain).
            target.WeaponDrawn = player.IsWeaponDrawn;

            return target;
        }

        /// <summary>The tile the creatures are seen from: a remote camera's eye while one looks (the port's), else the
        /// player's, else off the map.</summary>
        public UWTilePos ViewTile
        {
            get
            {
                IUWCreaturePort? port = Port;

                if (port != null && port.TryGetRemoteEyeTile(out UWTilePos eye))
                    return eye;

                UWPlayerMotion? motion = PlayerMotion;

                return motion != null ? new UWTilePos(motion.TileX, motion.TileY) : new UWTilePos(-100, -100);
            }
        }

        public bool TryGetPlayerAsDefender([NotNullWhen(true)] out IUWAttackDefender? defender, out int feetZ, out int bodyHeightZ)
        {
            // The session's motion answers it for the flights too; its player's motion is made on it.
            if (_world.Motion != null)
                return _world.Motion.TryGetPlayerDefender(out defender, out feetZ, out bodyHeightZ);

            defender = null;
            feetZ = 0;
            bodyHeightZ = 0;

            return false;
        }

        // ------------------------------------------------- Melee

        /// <summary>A thing's name in the log: its id.</summary>
        private static string ThingName(UWObject obj) => string.Format("object 0x{0:X3}", obj.ID);

        private UWBody? ThingBody(UWObject obj) => _world.Bodies.Of(obj, null, _world.CurrentLevel);

        /// <summary>
        /// The defender of a creature's blow (CheckForAttackHit): the core's probe (resolve_attack,
        /// UWMobileWorld.FindCreatureBlowTarget) at the ninth of the body - the player, a creature, a wall, or a thing in the
        /// way. AN OBJECT IN THE WAY IS THE DEFENDER (a goblin striking at the player through an open
        /// door knocks the door from quality 40 to 33 in the original). CalculateAttackResults rolls
        /// no check against an object that is not a creature, and AttackerAppliesFinalDamage subtracts armour only for
        /// creatures - the rolled damage, charge and flank go into DamageObject with type 4. One without hit points shows the
        /// impact on it and the miss, as the world does. Its body is the data's (UWBodies).
        /// </summary>
        public UWMeleeContact FindMeleeDefender(UWCreatureActor attacker, int ninth)
        {
            UWSessionMotion? motion = _world.CurrentLevel != null ? _world.Motion : null;

            if (attacker == null || motion == null)
                return UWMeleeContact.Nothing;

            motion.Mobile.FindCreatureBlowTarget(attacker, ninth, out UWObject? obj, out UWCreatureActor? defender,
                out bool player, out bool wall, out int sparkX8, out int sparkY8, out int sparkZ);

            if (player)
                return UWMeleeContact.Player();

            if (defender != null)
                return UWMeleeContact.OfCreature(defender);

            if (wall)
                return UWMeleeContact.OfWorld(string.Format("the wall at eighths {0}/{1}", sparkX8, sparkY8),
                    new UWContactPoint(null, sparkX8, sparkY8, sparkZ));

            if (obj == null)
                return UWMeleeContact.Nothing;

            UWBody? body = ThingBody(obj);
            UWContactPoint point = UWContactPoint.Of(obj);

            if (body != null && body.TakesBlows)
                return UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(null, body), true, ThingName(obj), point);

            return UWMeleeContact.OfWorld(string.Format("object 0x{0:X3} at {1}/{2}", obj.ID, obj.TileX, obj.TileY), point);
        }

        /// <summary>A door a creature bashes: its body as the defender (the door's spike first).</summary>
        public UWMeleeContact DoorContact(UWObject doorData)
        {
            if (_world.CurrentLevel == null || !UWObjectIds.IsDoor(doorData.ID))
                return UWMeleeContact.Nothing;

            UWBody? body = ThingBody(doorData);

            if (body == null)
                return UWMeleeContact.Nothing;

            return UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(null, body), body.TakesBlows, ThingName(doorData),
                UWContactPoint.Of(doorData));
        }

        public void ShowBlowOnPlayer(in UWAttackOutcome outcome)
        {
            Port?.ShowBlowOnPlayer(outcome);
        }

        public void ShowBlowOnObject(UWCreatureActor attacker, in UWMeleeContact contact, int volume)
        {
            if (contact.Place is UWContactPoint point)
                Port?.ShowBlowOnObject(attacker, point, volume);
        }

        public void ShowBlowOnWorld(UWCreatureActor attacker, in UWMeleeContact contact)
        {
            if (contact.Place is UWContactPoint point)
                Port?.ShowBlowOnWorld(attacker, point);
        }

        // ------------------------------------------------- Missiles

        /// <summary>A creature's missile from the session's missiles (UWMissileWorld.LaunchFromCreature).</summary>
        public bool LaunchMissile(UWCreatureActor launcher, int objectId, int pitch, int baseDamage, int damageType,
            int impactId, int launchSound = UWSoundEffectId.Miss)
        {
            UWMissileWorld? missiles = _world.CurrentLevel != null && _world.Motion != null ? _world.Motion.Missiles : null;

            return missiles != null && missiles.LaunchFromCreature(launcher, objectId, pitch,
                baseDamage, damageType, impactId, launchSound) != null;
        }

        // ------------------------------------------------- Talk and music

        public bool CanTalk => _session.Talk.CanOpen;

        public void Talk(UWNpc npc)
        {
            _session.Talk.TryTalkTo(npc);
        }

        public int MusicTheme => Port != null ? Port.MusicTheme : 0;

        public void MarkCombatMusic()
        {
            Port?.MarkCombatMusic();
        }
    }
}
