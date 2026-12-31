#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the missiles' rules ask of the engine: the world (the data, the session, the blows, the blast), the mobile
    /// world and its motion, and the view - the flight's picture, the sounds and pictures of a hit, and the bodies a hit
    /// lands on. Positions stay the host's: the core names the flight, the creature or the object, the host knows where its
    /// picture is.
    /// </summary>
    public interface IUWMissileWorldHost
    {
        /// <summary>The running world: the data, the blows (Damage), the blast (StrikeTile), the presentation. Null without a
        /// level.</summary>
        IUWWorld? World { get; }

        /// <summary>The running game (_host.Session).</summary>
        UWGameSession Session { get; }

        /// <summary>The loaded installation; null before it is loaded.</summary>
        DataImport Data { get; }

        /// <summary>The mobile world: the flights' list, the indices, the bodies.</summary>
        UWMobileWorld Mobile { get; }

        /// <summary>The flying objects' motion; null before the level's data is there.</summary>
        UWMobileObjectMotion ObjectMotion { get; }

        /// <summary>The original's rand, 0..0x7FFF.</summary>
        int Random();

        /// <summary>The creatures' clock phase (0..15), 0 without a clock.</summary>
        int ClockPhase { get; }

        // ------------------------------------------------- The player

        /// <summary>The player's skills (the Missile skill of a flight read from the level data), null without them.</summary>
        UWPlayerVitals? PlayersVitals { get; }

        /// <summary>The player as the defender of a missile, his feet's zpos and his body's height; false without a player.</summary>
        bool TryGetPlayerDefender([NotNullWhen(true)] out IUWAttackDefender? defender, out int feetZ, out int bodyHeightZ);

        // ------------------------------------------------- The flight's picture

        /// <summary>The picture of a new flight at its record (View set where it has one). A notice: the flight exists in the
        /// core whether a picture comes or not (UWMobileWorld.HasRoomForFlight decides).</summary>
        void ShowFlight(UWFlight flight);

        /// <summary>A shown flight's picture goes.</summary>
        void EndView(UWFlight flight);

        /// <summary>The launch sound at the flight's start; follows: it follows the picture while it plays.</summary>
        void PlayLaunchSound(UWFlight flight, int sound, int volume, bool follows);

        /// <summary>The impact picture of a flight for its length, two units above the place: the picture's place (a strike)
        /// or the record's (the blast, atRecord).</summary>
        void ShowImpact(UWFlight flight, int effectObjectId, float seconds, bool atRecord);

        /// <summary>A sound at the same place as ShowImpact's.</summary>
        void PlaySoundAtFlight(UWFlight flight, int sound, bool atRecord);

        /// <summary>put_effect's smoke over a thing in flight destroyed, at its record, raised as an animated picture is.</summary>
        void ShowSmoke(UWMobileRecord record, int effectObjectId, float seconds);

        // ------------------------------------------------- A creature struck

        /// <summary>The creature's body takes blows (a dying one too, a destroyed one not); false without a body.</summary>
        bool CreatureTakesBlows(UWCreatureActor actor);

        /// <summary>The creature with its body as the target of a blow.</summary>
        UWDamageTarget CreatureTarget(UWCreatureActor actor);

        /// <summary>A sound at the creature's body.</summary>
        void PlaySoundAtCreature(UWCreatureActor actor, int sound, int volume);

        /// <summary>The creature's blood or flash at the part struck (its hitz the missile's middle).</summary>
        void ShowCreatureHit(UWCreatureActor actor, int part, int damage, int missileZ);

        /// <summary>The player's hit on a creature reported (the eyes).</summary>
        void ReportCreatureHit(UWFlight flight, UWCreatureActor actor);

        // ------------------------------------------------- An object struck

        /// <summary>The object's body as the target of a blow; false when it has none.</summary>
        bool TryGetObjectTarget(UWObject obj, out UWDamageTarget target);

        /// <summary>The object is shown as a door.</summary>
        bool IsShownDoor(UWObject obj);

        /// <summary>The hit on an object reported, its flash at hitZ.</summary>
        void ReportObjectHit(UWFlight flight, UWObject obj, int hitZ);

        /// <summary>A sound at the struck object (at the flight's picture when the object has none).</summary>
        void PlaySoundAtObject(UWFlight flight, UWObject obj, int sound, int volume);

        /// <summary>The orb rock thrown at Tybal's orb by the player: true when the orb is smashed.</summary>
        bool SmashOrb(UWFlight flight, UWObject orb);

        /// <summary>The second game's djinn bottle broken (remove_object's own branch) in this tile.</summary>
        UWDjinnRulesUw2.BottleOutcome BottleBroken(int itemId, int tileX, int tileY);
    }

    /// <summary>
    /// THE MISSILES, THE CORE'S. The launches - the player's shot, throw and spell, a creature's missile, a trap's bolt,
    /// the magic satellite, the quake's boulder, a thing dealt from above - and a thing knocked loose; the things in flight of
    /// the level data flying on; a damage trap's strike on a thing in flight and the debris flying on; the hits on a creature,
    /// the player and an object (MissileAttackHit_seg022_14BF, missile_thwack -> do_damage), the detonation's blast and the
    /// impact; a creature or the player walking into a missile; and what the motion core hands its host about a flight (a
    /// meeting, a hit, its own wear, the detonation). The motion is UWMobileObjectMotion's on the records of UWMobileWorld; the
    /// numbers of a hit are UWMissileHitRules'; the one place a missile's damage lands is ApplyMissileDamage. The pictures,
    /// sounds and bodies are the host's (IUWMissileWorldHost), and the aim and the launch spot are passed in.
    /// </summary>
    public sealed class UWMissileWorld
    {
        /// <summary>The boulder of the quake: on sub-position 3/3 of its tile, just below the ceiling
        /// (QuakeSpell_seg038_3307_1211).</summary>
        public const int BoulderSpawnZPos = 0x6E;

        public const int BoulderSubTile = 3;

        /// <summary>How long a missile's impact picture stays: mts_doanim starts the explosion and the lightning's splash with
        /// the length 4, which lasts five ticks (UWExplosionRules.LengthToSeconds) - 1.25 s.</summary>
        public static readonly float ImpactSeconds = UWExplosionRules.LengthToSeconds(UWExplosionRules.ExplosionLengthTicks);

        private readonly IUWMissileWorldHost _host;

        public UWMissileWorld(IUWMissileWorldHost host)
        {
            _host = host;
        }

        private UWMobileWorld Mobile => _host.Mobile;

        private UWCommonObjectProperties.Entry EntryOf(int itemId) => _host.Mobile.Entry(itemId);

        // ------------------------------------------------- The launches

        /// <summary>
        /// The player's missile: a shot, a throw (item is the thrown thing itself) or a spell projectile, from his feet
        /// (feet: the eighths and zpos the host measured), at an absolute heading and a pitch (UWPlayerThrow.GetMissileAim),
        /// with the speed byte of the ammunition table (0x0F for a throw). Null when there is no room in front of the player.
        /// hp is the item's quality for a thrown thing or an arrow, 0x3F for a spell; swimCounter the player's.
        /// </summary>
        public UWFlight? LaunchFromPlayer(UWObject? item, int itemId, UWSpot feet, int swimCounter, int heading, int pitch,
            int speedByte, int baseDamage, int damageType, int impactId, int hp,
            int launchSound = UWSoundEffectId.Miss)
        {
            if (_host.ObjectMotion == null)
                return null;

            UWCommonObjectProperties.Entry player = EntryOf(UWObjectMechanics.AdventurerObjectId);

            UWMobileObjectMotion.Launcher launcher = new UWMobileObjectMotion.Launcher
            {
                Index = 1,
                IsCreature = true,
                IsPlayer = true,
                TileX = feet.Tile.X,
                TileY = feet.Tile.Y,
                XPos = feet.FineX,
                YPos = feet.FineY,
                ZPos = feet.ZPos,
                Octant = (heading >> 5) & 7,
                FineHeadingBits = heading & 0x1F,
                Height = player.Height,
                Radius = player.Radius,
                SwimCounter = swimCounter
            };

            return Launch(item, itemId, launcher, 0, pitch, speedByte, baseDamage, damageType, impactId,
                true, null, hp, launchSound);
        }

        /// <summary>
        /// The session player's missile (shot, throw, spell projectile): LaunchFromPlayer from the feet of the player's motion
        /// core and the session's swim counter - the player object's own place, as the original's launches read it (the main
        /// camera's body is drawn between two motion ticks, so it is not used). Null without a session player.
        /// </summary>
        public UWFlight? LaunchFromSessionPlayer(UWObject? item, int itemId, int heading, int pitch, int speedByte,
            int baseDamage, int damageType, int impactId, int hp, int launchSound = UWSoundEffectId.Miss)
        {
            UWSessionPlayer player = _host.Session.PlayerState;
            UWPlayerMotion? motion = player != null ? player.Motion : null;

            if (motion == null)
                return null;

            UWSessionTerrain terrain = _host.Session.Terrain;

            return LaunchFromPlayer(item, itemId, FeetOf(motion), terrain != null ? terrain.SwimCounter : 0, heading,
                pitch, speedByte, baseDamage, damageType, impactId, hp, launchSound);
        }

        /// <summary>The player's feet as a spot: the motion's fine position (256 to a tile) in eighths and its coarse height
        /// (UWPlayerMotion.FeetZPos, what phys_affect_player writes into the player object).</summary>
        public static UWSpot FeetOf(UWPlayerMotion motion)
        {
            return UWSpot.FromEighths(motion.Params.X >> 5, motion.Params.Y >> 5, motion.FeetZPos);
        }

        /// <summary>A creature's missile or spell projectile along its facing, at the pitch of its aim (GetPitchToGTarg). Null
        /// when the start has no room - the original makes no missile then.</summary>
        public UWFlight? LaunchFromCreature(UWCreatureActor actor, int itemId, int pitch, int baseDamage, int damageType,
            int impactId, int launchSound = UWSoundEffectId.Miss)
        {
            if (actor == null || actor.Npc == null || _host.ObjectMotion == null)
                return null;

            UWNpc npc = actor.Npc;
            UWCommonObjectProperties.Entry own = EntryOf(npc.ItemId);

            UWMobileObjectMotion.Launcher launcher = new UWMobileObjectMotion.Launcher
            {
                Index = actor.Index,
                IsCreature = true,
                TileX = npc.RecordTileX,
                TileY = npc.RecordTileY,
                XPos = npc.FineX,
                YPos = npc.FineY,
                ZPos = npc.ZPos,
                Octant = npc.FacingEighth & 7,
                FineHeadingBits = npc.FullFacing & 0x1F,
                Height = own.Height,
                Radius = own.Radius
            };

            return Launch(null, itemId, launcher, 0, pitch, SpeedByte(itemId), baseDamage, damageType, impactId,
                false, actor, 0x3F, launchSound);
        }

        /// <summary>A missile from a spot without a body of its own - the arrow trap, the spell trap: launched at the spot
        /// itself, no height offset, no placement test (a launcher of height 0).
        /// NOBODY'S: missile_fire gives a missile from a source that is no creature the owner 0 (UnderworldExhumed
        /// combat/MISSILE.C:245-300), so its hit is charged to nobody - no experience, no kin alarm, no music for a creature it
        /// strikes, no report to the eyes, no impact sound of the player's.</summary>
        public UWFlight? LaunchFromSpot(int itemId, int tileX, int tileY, int xPos, int yPos, int zPos, int heading,
            int pitch, int speedByte, int baseDamage, int damageType, int impactId)
        {
            if (_host.ObjectMotion == null)
                return null;

            UWMobileObjectMotion.Launcher launcher = new UWMobileObjectMotion.Launcher
            {
                Index = 0,
                TileX = tileX,
                TileY = tileY,
                XPos = xPos,
                YPos = yPos,
                ZPos = zPos,
                Octant = (heading >> 5) & 7,
                FineHeadingBits = heading & 0x1F,
                Height = 0,
                Radius = 0
            };

            return Launch(null, itemId, launcher, 0, pitch, speedByte, baseDamage, damageType, impactId, false, null,
                0x3F);
        }

        /// <summary>
        /// THE MAGIC SATELLITE (creat_spell's case 6): made at the spot (eighths, zpos) with its heading, speed, 63 hit
        /// points, level, and its caster as the source (Owner, last_hit) - no launch placement and no launch sound, as CreateObj
        /// and mob_init make it. Its hit is the ammunition table's, charged to the caster (the player's reported as his). Null when
        /// it could not be made.
        /// </summary>
        public UWFlight? LaunchSatellite(int x8, int y8, int z, int heading, int speedByte, int owner)
        {
            DataImport data = _host.Data;

            if (_host.ObjectMotion == null)
                return null;

            UWMobileObjectMotion.Launcher launcher = new UWMobileObjectMotion.Launcher
            {
                Index = owner,
                IsCreature = true,
                TileX = (x8 >> 3) & 0x3F,
                TileY = (y8 >> 3) & 0x3F,
                XPos = x8 & 7,
                YPos = y8 & 7,
                ZPos = z & 0x7F,
                Octant = (heading >> 5) & 7,
                FineHeadingBits = heading & 0x1F,
                Height = 0,
                Radius = 0
            };

            int item = UWSatelliteRulesUw2.ItemId;
            UWMobileRecord record = new UWMobileRecord
            {
                Object = NewObject(item),
                Index = Mobile.NewFlightIndex()
            };

            if (!_host.ObjectMotion.TryLaunch(record, launcher, true, 0, 0, speedByte))
                return null;

            record.Hp = 0x3F;
            record.Period = 2;
            record.StaticHeading = record.Octant;

            return SpawnFlight(record, data.GameData.ObjectProperties.GetRangedDamage(item),
                UWRunicMagic.GetProjectileDamageType(item, data.GameData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(item),
                owner == UWMissileHitRules.PlayerOwner, null, false);
        }

        /// <summary>The ammunition table's speed byte of a missile.</summary>
        private int SpeedByte(int itemId)
        {
            DataImport data = _host.Data;

            return data.GameData.ObjectProperties.GetRangedSpeed(itemId);
        }

        /// <summary>A missile made for the flight (an arrow shot, a spell, a trap's bolt): CreateObj's fresh object
        /// (UWObjectFactory: the stack rule, quality 40) with its picture - the spawner bails out silently for one without, and
        /// a shot arrow would vanish where it fell.</summary>
        private UWObject NewObject(int itemId)
        {
            DataImport data = _host.Data;
            UWObject created = data.GameData.ObjectFactory.Create(itemId);

            UWObjectAppearance.Apply(created, data.GameData.Textures, null);

            return created;
        }

        private UWFlight? Launch(UWObject? item, int itemId, UWMobileObjectMotion.Launcher launcher, int missileHeading,
            int pitch, int speedByte, int baseDamage, int damageType, int impactId, bool reportsHits,
            UWCreatureActor? launchingActor, int hp, int launchSound = UWSoundEffectId.Miss)
        {
            UWMobileRecord record = new UWMobileRecord
            {
                Object = item ?? NewObject(itemId),
                Index = Mobile.NewFlightIndex()
            };

            if (!_host.ObjectMotion.TryLaunch(record, launcher, true, missileHeading, pitch, speedByte))
                return null;

            record.Hp = hp;

            // The thing lies in its launch direction when it comes to rest (arrows and bolts lie in the facing).
            record.StaticHeading = record.Octant;

            return SpawnFlight(record, baseDamage, damageType, impactId, reportsHits, launchingActor,
                launchSound: launchSound);
        }

        /// <summary>The quake's boulder: a piece of debris with a random small speed and schedule
        /// (QuakeSpell_seg038_3307_1211), falling from just below the ceiling.</summary>
        public UWFlight? DropBoulder(int itemId, int tileX, int tileY)
        {
            if (_host.ObjectMotion == null)
                return null;

            UWMobileRecord record = new UWMobileRecord
            {
                Object = NewObject(itemId),
                Index = Mobile.NewFlightIndex(),
                TileX = tileX,
                TileY = tileY,
                XPos = BoulderSubTile,
                YPos = BoulderSubTile,
                ZPos = BoulderSpawnZPos,
                FineX = (tileX << 8) + (BoulderSubTile << 5) + 0xF,
                FineY = (tileY << 8) + (BoulderSubTile << 5) + 0xF,
                FineZ = BoulderSpawnZPos << 3,
                HeadingByte = _host.Random() & 0xFF,
                SpeedByte = (_host.Random() & 3) + 2,
                GravityBit = !EntryOf(itemId).IsWeightless,
                VzField = 16,
                Period = (_host.Random() % 3) + 1,
                Phase = (_host.ClockPhase + (_host.Random() & 3)) & 0xF,
                Hp = 0x3F
            };

            record.Octant = record.HeadingByte >> 5;
            record.StaticHeading = record.Octant;

            return SpawnFlight(record, UWAttackResolution.NoMissileDamage, UWDamageTypes.Physical, -1, false, null);
        }

        /// <summary>
        /// obj_deal of a thing put high in a square (uw2 motion/OBJPHYS.C:504; the vending machine's sale: in the original it
        /// falls from above): the object as given, at its own fine position and zpos, becomes mobile without speed and falls on
        /// the motion core, as the boulder from the ceiling does. pushed (obj_deal's how, uw1 motion/OBJPHYS.C:585): a small
        /// random speed and pitch along.
        /// </summary>
        public UWFlight? DropThing(UWObject obj, int tileX, int tileY, bool pushed = false)
        {
            if (_host.ObjectMotion == null)
                return null;

            DataImport data = _host.Data;

            UWObjectAppearance.Apply(obj, data.GameData.Textures, null);

            UWMobileRecord record = new UWMobileRecord
            {
                Object = obj,
                Index = Mobile.NewFlightIndex(),
                TileX = tileX,
                TileY = tileY,
                XPos = obj.XPos,
                YPos = obj.YPos,
                ZPos = obj.ZPos,
                FineX = (tileX << 8) + (obj.XPos << 5) + 0xF,
                FineY = (tileY << 8) + (obj.YPos << 5) + 0xF,
                FineZ = obj.ZPos << 3,
                HeadingByte = 0,
                SpeedByte = pushed ? (_host.Random() & 3) + 1 : 0,
                GravityBit = !EntryOf(obj.ID).IsWeightless,
                VzField = pushed ? (_host.Random() & 3) + 0xE : 16,
                Period = 1,
                Phase = _host.ClockPhase & 0xF,
                Hp = 0x3F
            };

            record.Octant = 0;
            record.StaticHeading = 0;

            return SpawnFlight(record, UWAttackResolution.NoMissileDamage, UWDamageTypes.Physical, -1, false, null, false);
        }

        /// <summary>A lying object knocked loose by a collision (PushObject): its record, already made mobile, flies as a thrown
        /// thing does - no damage, no launch sound.</summary>
        public UWFlight? KnockLoose(UWMobileRecord record)
        {
            return SpawnFlight(record, UWAttackResolution.NoMissileDamage, UWDamageTypes.Physical, -1, false, null, false);
        }

        /// <summary>
        /// THE THINGS IN FLIGHT OF THE LEVEL DATA FLY ON: on building a level - a loaded save, a level entered again - every
        /// record of UWLevel.InFlight becomes a flight of the motion core from the record as it stands, as move_mobile steps the
        /// original's mobile non-creatures after a load like any other (UnderworldExhumed critter/AI.C:1539-1567,
        /// PATHFIND.C:174-198, OBJPHYS.C:211-360; see UWMobileRecordCodec). No launch: no sound, no placement test. Its hit
        /// takes the base, the type and the attacker from the item and the owner byte (BaseDamage), so a loaded arrow of the
        /// player's is still his (experience, alarm, the music). Freeze Time holds it as any flight (the clock drops the units),
        /// and it flies on when the freeze ends.
        /// </summary>
        public void ResumeFlights(UWLevel level)
        {
            if (level.InFlight.Count == 0 || _host.ObjectMotion == null)
                return;

            DataImport data = _host.Data;

            foreach (UWMobileRecord record in new List<UWMobileRecord>(level.InFlight))
            {
                if (record == null || record.Object == null)
                    continue;

                int itemId = record.ItemId;
                bool players = record.Owner == UWMissileHitRules.PlayerOwner;
                int type = UWMissileHitRules.HurtsWhatItHits(itemId)
                    ? _host.Session.PlayerAttack.GetMissileDamageType(itemId)
                    : UWDamageTypes.Physical;

                record.Index = Mobile.NewFlightIndex();

                SpawnFlight(record, UWAttackResolution.NoMissileDamage, type, UWRunicMagic.GetProjectileImpactId(itemId),
                    players,
                    record.Owner > UWMissileHitRules.PlayerOwner ? Mobile.ActorAt(record.Owner) : null,
                    false, true);
            }
        }

        private UWFlight? SpawnFlight(UWMobileRecord record, int baseDamage, int damageType, int impactId, bool reportsHits,
            UWCreatureActor? launchingActor, bool playLaunchSound = true, bool fromLevelData = false,
            int launchSound = UWSoundEffectId.Miss)
        {
            // A new flight needs room (a tile that is not solid, a mobile slot); one read from the level data flies on as it is.
            if (!fromLevelData && !Mobile.HasRoomForFlight(record, CollectGarbage))
                return null;

            UWFlight flight = new UWFlight(record, baseDamage, damageType, impactId, reportsHits, launchingActor,
                fromLevelData);

            _host.ShowFlight(flight);
            Mobile.AddFlight(flight);

            // A contact at the start does not strike (HitPlayerWalkingIn).
            flight.TouchingPlayer = Mobile.InPlayerReach(record);

            // The launch sound of every missile (PrepareProjectileObject, effect 0x0A; the second game's throw has its own); a
            // thing knocked loose makes none. The second game's launch 0x0A follows the missile while it plays
            // (play_effect_on_mobile_src, uw2 MISSILE.C:145); its spell's 0x28 and the throw's 0x1C stay where they began
            // (play_effect_on_mobile).
            if (playLaunchSound)
                _host.PlayLaunchSound(flight, launchSound, _host.Session.Game.Combat.MissileLaunchVolume(launchSound, record.ItemId),
                    launchSound == UWSoundEffectId.Miss);

            return flight;
        }

        /// <summary>Obj_GarbageCollect for a flight's slot: the world's tidying of far things (UWWorldEdit.CollectGarbage);
        /// none without a world.</summary>
        private int CollectGarbage(int range, int limit)
        {
            IUWWorld? world = _host.World;

            return world != null ? world.Objects.CollectGarbage(range, limit) : 0;
        }

        /// <summary>The flight of this record is over: out of the list, its picture gone.</summary>
        private void EndFlight(UWMobileRecord record)
        {
            Mobile.EndFlight(record, false, _host.EndView);
        }

        // ------------------------------------------------- What the motion core hands its host about a flight

        /// <summary>A magic satellite meets its own source: missile_newhit clears its collided bit and strikes nothing
        /// (UWSatelliteRulesUw2).</summary>
        private bool IsOwnSatellite(UWFlight flight, int otherIndex)
        {
            if (flight.Record.ItemId != UWSatelliteRulesUw2.ItemId || !_host.Session.Game.Facts.Combat.HasSatellites || flight.Record.Owner != otherIndex)
                return false;

            flight.Record.CollidedWithMobile = false;

            return true;
        }

        /// <summary>
        /// IUWMotionWorld.MissileHits: the flight moverIndex struck the player, a creature or a lying object - true when what
        /// it struck is gone (the orb).
        /// </summary>
        public bool MissileHits(int moverIndex, int otherIndex)
        {
            UWFlight? flight = Mobile.FlightAt(moverIndex);

            if (flight == null || IsOwnSatellite(flight, otherIndex))
                return false;

            if (otherIndex == UWMobileWorld.PlayerIndex)
                return StrikePlayer(flight);

            UWCreatureActor? actor = Mobile.ActorAt(otherIndex);

            if (actor != null)
                return StrikeCreature(flight, actor);

            UWObject? obj = Mobile.StaticObjectAt(otherIndex);

            if (obj != null)
                return StrikeObject(flight, obj);

            return false;
        }

        /// <summary>
        /// IUWMotionWorld.UseOnMover for a flight: A CREATURE OR THE PLAYER WALKING INTO A FLYING MISSILE is struck by it, as in
        /// the original: do_objhit uses the usable missile on the mover, UseObj runs missile_newhit with the mover as what it hit
        /// (UnderworldExhumed motion/OBJPHYS.C:141-200, obj/USEITEMS.C:90-92), charged to the missile's owner. Then the core
        /// hands the mover's momentum to a missile with mass (bounce_obj, OBJPHYS.C:69-95, speed 0xEB; the host's PushObject), so
        /// it flies on ahead and does not strike the same creature on every step. False when otherIndex is no flight - then it is
        /// the host's (a rune).
        /// </summary>
        public bool WalkedInto(int otherIndex, int moverIndex)
        {
            UWFlight? flight = Mobile.FlightAt(otherIndex);

            if (flight == null)
                return false;

            if (IsOwnSatellite(flight, moverIndex))
                return true;

            if (moverIndex == UWMobileWorld.PlayerIndex)
            {
                HitPlayerWalkingIn(flight);

                return true;
            }

            UWCreatureActor? actor = Mobile.ActorAt(moverIndex);

            if (actor != null)
                HitCreatureWalkingIn(flight, actor);

            return true;
        }

        /// <summary>
        /// IUWMobileObjectHost.DamageSelf: the impact or the lava hurts the thing in flight (damage_item, OBJPHYS.C:305-321):
        /// the resistances, the protection of word 0 bit 13 (damage_object's OBJ_DOORDIR test), the quality class. Destroyed, it
        /// becomes debris that flies on, or is gone (BecomeDebrisInFlight). The core writes the hp of before the step back
        /// afterwards.
        /// </summary>
        public bool DamageSelf(UWMobileRecord record, int damage, int type)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            int damageType = type == 8 ? UWDamageTypes.PlainFire : UWDamageTypes.None;
            int scaled = _host.Session.DamageTypes.Scale(entry.Resistances, damage, damageType);
            bool isProtected = record.Object != null && record.Object.DoorDirection;

            if (!_host.Session.ObjectDamageRules.Wear(record.Hp, scaled, entry.QualityClass, isProtected, out int newHp))
            {
                record.Hp = newHp;

                return false;
            }

            record.Hp = 0;

            UWFlight? flight = Mobile.FlightAt(record.Index);

            if (flight == null)
            {
                EndFlight(record);

                return true;
            }

            return BecomeDebrisInFlight(flight, damageType);
        }

        /// <summary>IUWMobileObjectHost.Detonate - DetonateProjectile at rest: the blast on the tile and the explosion's
        /// picture.</summary>
        public int Detonate(UWMobileRecord record, int tileX, int tileY, int owner)
        {
            UWFlight? flight = Mobile.FlightAt(record.Index);

            if (flight != null)
                ApplyBlast(flight, tileX, tileY, owner);

            return 0;
        }

        // ------------------------------------------------- A damage trap strikes a thing in flight

        /// <summary>
        /// A damage trap struck a thing in flight that set it off (DamageTrap_ovr107_CB2 -> DamageObject, type 4). In the
        /// original the damage comes off the flying record's byte 8 inside the motion step, and ApplyProjectileMotion writes the
        /// hp it loaded before the step back over it at the end - so the wear is undone (a wand thrown ten times over the level 3
        /// needles keeps its quality 40). Only a hit that DESTROYS has an effect, as DamageObjectAndDoors then hands it to
        /// DamageObject_Debris: the thing becomes a pile of debris. So here: word 0 bit 13 protects, the resistances of COMOBJ
        /// byte 8 scale it, the quality class halves it (UWObjectDamageRules.Wear) - and only when that reaches 0 the thing
        /// becomes debris that flies on. A container is left alone (the original spills it, EmptyContainer; a thrown bag with its
        /// things is not destroyed here), and so is a thing that came to rest in the same frame. The type is the damage trap's 4,
        /// handed in by the blow (IUWWorldBlows.Damage on UWDamageTarget.InFlight).
        /// </summary>
        public void StrikeThing(int index, int damage, int damageType)
        {
            UWFlight? flight = Mobile.FlightAt(index);

            if (flight == null || damage <= 0)
                return;

            UWMobileRecord record = flight.Record;

            if (UWObjectDamageRules.SpillsWhenDestroyed(record.ItemId))
                return;

            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            int scaled = _host.Session.DamageTypes.Scale(entry.Resistances, damage, damageType);
            bool isProtected = record.Object != null && record.Object.DoorDirection;

            if (!_host.Session.ObjectDamageRules.Wear(record.Hp, scaled, entry.QualityClass, isProtected, out int _))
                return;

            BecomeDebrisInFlight(flight, damageType);
        }

        /// <summary>
        /// A THING IN FLIGHT DESTROYED - by a damage trap (StrikeThing) or by its own impact on a wall or the floor, or the lava
        /// under it (DamageSelf; OBJPHYS.C:305-321 hands both to damage_item, and remove_object takes a mobile record like any
        /// other). Returns true when it is gone, false when it flies on as debris.
        ///
        /// THE DEBRIS FLIES ON with the same momentum. DamageObject_Debris_seg023_D6, for a thing that is no door, chest, barrel
        /// or container: unless word 0 bit 15 (a quantity) is set, the chain behind its link - contents, enchantment - is cleared
        /// (ClearObjectChain); then the id bits 0-8 become the debris, its flags and every other field stay; only a STATIC
        /// object goes through PlacedObjectCollison, a flying one moves on as it was, and the routine answers "not gone". So
        /// the same object gets the new id, the record keeps its place, heading, speed, vertical speed and hp (its quality at
        /// rest), and the picture is made anew. FIRE (the lava) takes a pile of debris away and puts up the smoke one time in
        /// four over anything else (UWObjectDamageRules.DecideRemains). A potion or scroll keeps its spell in the pile - the
        /// exploit of UWObjectDamageRules.DebrisLosesSpellApplied, dropped under that deviation.
        ///
        /// A bag, box or pouch is left alone, as StrikeThing does (the original spills it or the culling test spares it,
        /// UWObjectDamageRules.DestroyedBagIsSpared; neither is built for a thing in flight), and so is a chest or a barrel
        /// (spilled by UseCont in the original). A thing its own impact destroyed leaves the pile, contents and all, as the
        /// original does: a thrown potion does not vanish.
        /// </summary>
        public bool BecomeDebrisInFlight(UWFlight flight, int damageType)
        {
            UWMobileRecord record = flight.Record;

            if (UWObjectDamageRules.SpillsWhenDestroyed(record.ItemId) || UWObjectDamageRules.IsUsedWhenDestroyed(record.ItemId))
                return false;

            // The second game's djinn bottle (remove_object's own branch): absorbed it is gone, otherwise plain debris.
            UWDjinnRulesUw2.BottleOutcome bottle = _host.BottleBroken(record.ItemId, record.TileX, record.TileY);
            UWObjectDamageRules.Remains remains = bottle == UWDjinnRulesUw2.BottleOutcome.Absorbed ? UWObjectDamageRules.Remains.Gone
                : bottle != UWDjinnRulesUw2.BottleOutcome.NotTheBottle ? UWObjectDamageRules.Remains.Debris
                : _host.Session.ObjectDamageRules.DecideRemains(record.ItemId, damageType);

            EndFlight(record);

            DataImport data = _host.Data;

            if (remains == UWObjectDamageRules.Remains.Gone)
                return true;

            // put_effect(obj, 8, ...): the smoke where the thing is, placed like the blast's (UWThingDestruction.Destroy).
            if (remains == UWObjectDamageRules.Remains.DebrisWithSmoke)
                _host.ShowSmoke(record, UWObjectDamageRules.SmokeObjectId, _host.Session.ObjectDamageRules.RollSmokeSeconds());

            // The game's debris (UW1: 0xD5 or 0xD6; UW2: debris_type by the thing and the damage type).
            int debris = _host.Session.Game.Combat.DebrisOf(_host.Session, record.ItemId, damageType, data);
            UWObject? obj = record.Object;

            if (obj == null)
                record.Object = NewObject(debris);
            else
            {
                if (!obj.HasQuantity)
                {
                    obj.Link = 0;
                    obj.Contents.Clear();
                }

                obj.ID = (ushort)debris;

                _host.Session.ObjectDamageRules.DropCarriedSpell(obj, data.GameData.CommonObjectProperties);
                UWObjectAppearance.Apply(obj, data.GameData.Textures, null);
            }

            // The debris's hit points: the first game writes the hp of before the step back (the motion core does it after the
            // impact), the second keeps remove_object's 0x28 (DAMAGE.C:178-180).
            if (!_host.Session.Game.Facts.Motion.ImpactWearUndone)
                record.Hp = _host.Session.Game.Facts.Combat.DebrisQuality;

            SpawnFlight(record, flight.BaseDamage, flight.DamageType, flight.ImpactId, flight.ReportsHits, flight.Launcher,
                false, flight.FromLevelData);

            return false;
        }

        // ------------------------------------------------- The hits (MissileAttackHit_seg022_14BF)

        /// <summary>Who the hit is charged to: the owner byte, as damage_critter takes it from last_hit
        /// (UWMissileHitRules.AttackerOf): 1 the player, a creature's index, 0 nobody - a trap's. This holds for every flight,
        /// also one read from the level data: the launch writes the launching creature or the player into the byte.</summary>
        private static int AttackerIndex(UWFlight flight)
        {
            return UWMissileHitRules.AttackerOf(flight.Record.Owner);
        }

        /// <summary>The base the hit rolls: the launch's, or for a flight read from the level data the record's
        /// (UWPlayerAttack.GetMissileHitBaseDamage, missile_newhit at the hit, with the player's Missile skill for his own).</summary>
        private int BaseDamage(UWFlight flight)
        {
            if (!flight.FromLevelData)
                return flight.BaseDamage;

            UWPlayerVitals? vitals = _host.PlayersVitals;

            return _host.Session.PlayerAttack.GetMissileHitBaseDamage(flight.Record.ItemId, flight.Record.Owner,
                vitals != null ? vitals.Skills.GetSkill(UWSkill.Missile) : 0);
        }

        /// <summary>The missile's COMOBJ height, the top of its box over its z.</summary>
        private int Height(UWFlight flight)
        {
            return EntryOf(flight.Record.ItemId).Height;
        }

        /// <summary>
        /// THE MISSILE'S DAMAGE ON ITS TARGET: the one place a missile hurts what it struck - a creature's or an object's body,
        /// or the player. The armour is already off (UWAttackResolution.Missile; the player's and the easy halving are the damage
        /// pipeline's); the callers keep their order around it. World.Damage with a missile's blow charges the launcher to a
        /// struck creature with the damage. The outcome's blow is UWAttackOutcome.Blow.
        /// </summary>
        private void ApplyMissileDamage(UWDamageTarget target, in UWAttackOutcome outcome)
        {
            IUWWorld? world = _host.World;

            if (world != null)
                world.Blows.Damage(target, outcome.Blow);
        }

        /// <summary>The missile's hit on a defender as a blow's (missile_thwack -> do_damage): UWAttackResolution.Missile with the
        /// flight's base, type and launcher - the dice ROLLED HERE, at the hit, after the part was picked, as do_damage rolls
        /// them.</summary>
        private UWAttackOutcome ResolveHit(UWFlight flight, IUWAttackDefender defender, int part, int targetObjectId = -1)
        {
            return _host.Session.AttackResolution.Missile(BaseDamage(flight), flight.DamageType, AttackerIndex(flight), defender, part,
                flight.Record.Owner, targetObjectId);
        }

        /// <summary>The missile strikes a creature: the target's armour of the part hit, the hit effect, the eyes for the
        /// player's own. The creature stays (false).</summary>
        public bool StrikeCreature(UWFlight flight, UWCreatureActor actor)
        {
            if (!UWMissileHitRules.HurtsWhatItHits(flight.Record.ItemId) || !DamageCreature(flight, actor))
                return false;

            // missile_newhit's loner bit after a creature: a homing dart ends with its next step (UWHomingDartRules).
            flight.Record.Loner = true;

            if (!UWMissileHitRules.Detonates(flight.Record.ItemId))
                ShowImpact(flight, false);

            return false;
        }

        /// <summary>
        /// A CREATURE WALKS INTO A MISSILE: its own motion step meets a flying or hanging missile, and do_objhit uses the usable
        /// missile on the creature as the mover - UseObj runs missile_newhit with the creature as what it hit (UnderworldExhumed
        /// motion/OBJPHYS.C:141-200, obj/USEITEMS.C:90-92, OBJPHYS.C:102-132), the same hit as the missile's own (missile_thwack
        /// -> do_damage): the part, the dice of the base, the armour, the two sounds, the trace, charged to the missile's owner
        /// byte (AttackerOf - the player's arrow gives him the experience of a kill and sets off the kin alarm). On every step
        /// that meets it, as the core's marking allows - a creature is not stopped by the mobile mark
        /// (UWMotionCore.CollideObjects). The missile flies on (bounce_obj, the host's PushObject), so no impact picture here, as
        /// for the player walking into one (HitPlayerWalkingIn).
        /// </summary>
        public void HitCreatureWalkingIn(UWFlight flight, UWCreatureActor actor)
        {
            if (!UWMissileHitRules.HurtsWhoWalksIntoIt(flight.Record.ItemId, EntryOf(flight.Record.ItemId).UsedWhenThrown))
                return;

            DamageCreature(flight, actor);
        }

        /// <summary>The missile's hit on a creature without the impact picture - StrikeCreature's and HitCreatureWalkingIn's.
        /// False when nothing was struck (a body that takes no blows).</summary>
        private bool DamageCreature(UWFlight flight, UWCreatureActor actor)
        {
            // A DYING CREATURE IS STRUCK TOO: the missile's collision finds it in its tile list until frame 3 and missile_thwack has
            // no dying test (UnderworldExhumed combat/COMBAT.C:756-779, critter/AI.C:1135-1140) - the sounds, the damage and the
            // trace as on a living one. The body's one rule is UWDamageable.TakesBlows.
            if (!_host.CreatureTakesBlows(actor))
                return false;

            int bottom = flight.Record.ZPos;
            int top = flight.Record.ZPos + Height(flight);

            // THE PART PICKED ONCE (missile_thwack, UnderworldExhumed combat/COMBAT.C:772): its armour (the creature as the
            // defender of UWAttackResolution.Missile) and the blood's height both take it.
            int part = actor.PickMissilePart(bottom, top);
            UWAttackOutcome outcome = ResolveHit(flight, actor, part);

            // TWO HIT SOUNDS: missile_thwack plays effect 4 on the struck mobile, then do_damage plays it again louder by the damage
            // before the armour (UnderworldExhumed combat/COMBAT.C).
            _host.PlaySoundAtCreature(actor, UWSoundEffectId.HitCritter, 0);

            if (_host.Session.Game.Facts.Combat.MissileDamageSounds)
                _host.PlaySoundAtCreature(actor, UWSoundEffectId.HitCritter, outcome.HitVolume);

            ApplyMissileDamage(_host.CreatureTarget(actor), outcome);

            // NO TRACE WHEN THE ARMOUR SWALLOWS IT: do_damage (COMBAT.C) returns before the blood or the flash when the damage
            // after the armour is 0, as the blows already do here. A resistance does not count: it is asked later, in
            // damage_item, so a ghost struck by acid still flashes. (UWAttackOutcome.LeavesTrace, the rule of
            // UWMissileHitRules.LeavesTrace.)
            if (outcome.LeavesTrace)
                _host.ShowCreatureHit(actor, part, outcome.Damage, (bottom + top) / 2);

            if (flight.PlayersOwn && flight.ReportsHits && outcome.LeavesTrace)
                _host.ReportCreatureHit(flight, actor);

            return true;
        }

        /// <summary>The missile strikes the player: less the armour of the part hit and halved on the easy difficulty, whoever
        /// fired it (see DamagePlayer).</summary>
        public bool StrikePlayer(UWFlight flight)
        {
            if (!UWMissileHitRules.HurtsWhatItHits(flight.Record.ItemId))
                return false;

            DamagePlayer(flight);
            flight.LastPlayerHitTick = _host.Session.Schedule.Now;

            // The player is a creature too (missile_newhit's loner bit).
            flight.Record.Loner = true;

            if (!UWMissileHitRules.Detonates(flight.Record.ItemId))
                ShowImpact(flight, false);

            return false;
        }

        private void DamagePlayer(UWFlight flight)
        {
            if (!_host.TryGetPlayerDefender(out IUWAttackDefender? defender, out int feetZ, out int bodyHeightZ))
                return;

            // EVERY MISSILE HIT ON THE PLAYER goes missile_newhit -> missile_thwack -> do_damage (UnderworldExhumed
            // motion/OBJPHYS.C, combat/COMBAT.C): the armour of the part hit comes off (the player is Creature[63] there) and the
            // easy difficulty halves what is left, whoever fired it and whatever its type.
            int part = _host.Session.MissileHitRules.PickPlayerBodyPart(feetZ, bodyHeightZ, flight.Record.ZPos, Height(flight));

            // THE HIT AS A BLOW'S (missile_thwack -> do_damage): UWAttackResolution.Missile with the player as the defender - no
            // check; the dice of the flight's base rolled here, after the part; the volume from the damage before the armour.
            UWAttackOutcome outcome = ResolveHit(flight, defender, part);

            // Effect 3 twice: missile_thwack's, then do_damage's louder by the damage before the armour (COMBAT.C).
            IUWPresentation? presentation = _host.World != null ? _host.World.Presentation : null;

            if (presentation != null)
            {
                presentation.PlaySoundAtPlayer(UWSoundEffectId.HitPlayer);
                presentation.PlaySoundAtPlayer(UWSoundEffectId.HitPlayer, outcome.HitVolume);
            }

            // THE REST IS THE DAMAGE PIPELINE'S (the request is UWDamageRequest.Missile): the armour of the part and the easy
            // halving (nothing left, nothing further); A CREATURE'S MISSILE starts the combat music like its blow - damage_critter
            // (critter/AI.C) finds the shooter in the missile's last_hit and picks MUSIC_DANGER or MUSIC_COMBAT for the player,
            // damage or not; THE PLAYER'S OWN (last_hit 1) gets MUSIC_FOE_HURT or MUSIC_COMBAT, a trap's (last_hit 0) none - by the
            // record's owner byte, UWMissileHitRules.MusicFor; every missile shakes the view (COMBAT.C missile_thwack -> do_damage,
            // a trap's too - its fromwho is its last_hit 0, not -1), the shake's level taken before the easy halving. (The outcome's
            // blow carries UWDamageRequest.Missile.)
            ApplyMissileDamage(UWDamageTarget.ThePlayer, outcome);
        }

        /// <summary>The missile strikes a lying or standing object - a door, a chest: its damage whole, the flash and the sound
        /// every struck object gets. The orb rock smashes Tybal's orb; true then, the orb is gone. THE HIT AS A BLOW'S on a thing
        /// (UWAttackResolution.Missile, UWAttackResolution.ObjectDefender): no part, no armour - do_damage subtracts armour for
        /// creatures only, and the body of a thing holds 0.</summary>
        public bool StrikeObject(UWFlight flight, UWObject obj)
        {
            if (_host.World == null)
                return false;

            if (UWMissileHitRules.IsOrbRock(flight.Record.ItemId))
                return UWMissileHitRules.SmashesOrb(flight.Record.ItemId, obj.ID) && _host.SmashOrb(flight, obj);

            if (!UWMissileHitRules.HurtsWhatItHits(flight.Record.ItemId))
                return false;

            UWAttackOutcome outcome = ResolveHit(flight, UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart, obj.ID);

            if (_host.TryGetObjectTarget(obj, out UWDamageTarget target))
                ApplyMissileDamage(target, outcome);

            // A struck object always flashes and sounds (effect 4 at the object), armour or not.
            // THE FLASH AT THE MISSILE'S HEIGHT: missile_thwack sets hitz to the missile's z plus half its height and do_damage
            // puts the flash there - for a door no lower than its own z + 2 (COMBAT.C).
            int hitZ = UWMissileHitRules.ObjectFlashZ(flight.Record.ZPos, Height(flight), _host.IsShownDoor(obj),
                obj.ZPos);

            if (flight.ReportsHits)
                _host.ReportObjectHit(flight, obj, hitZ);

            // Only do_damage's sound for a static object (missile_thwack plays its own for the player and a mobile), louder by the
            // damage before the armour.
            if (_host.Session.Game.Facts.Combat.MissileDamageSounds)
                _host.PlaySoundAtObject(flight, obj, UWSoundEffectId.HitCritter, outcome.HitVolume);

            if (!UWMissileHitRules.Detonates(flight.Record.ItemId))
                ShowImpact(flight, false);

            return false;
        }

        // ------------------------------------------------- The blast and the impact

        /// <summary>DetonateProjectile at rest: the blast of a detonating missile on the tile, its picture and its sound.</summary>
        public void ApplyBlast(UWFlight flight, int tileX, int tileY, int owner)
        {
            IUWWorld? world = _host.World;

            if (world == null)
                return;

            if (UWObjectDamageRules.TryGetBlast(flight.Record.ItemId, out int count, out int range, out int type))
            {
                int attacker = owner == 1 ? UWCritterBrain.PlayerIndex : owner > 1 ? owner : UWBlow.NoBlastAttacker;

                world.Blows.StrikeTile(new UWTilePos(tileX, tileY), count, range, type, attacker);
            }

            ShowImpact(flight, true);
        }

        /// <summary>The impact picture of a missile that has one - at the flight's picture after a strike, at its record after
        /// the blast - and the player's own impact sound (SpawnImpactAnimo_seg022_2D2 plays effect 7 only for the player's).</summary>
        private void ShowImpact(UWFlight flight, bool atRecord)
        {
            if (_host.World == null || flight.ImpactId < 0)
                return;

            _host.ShowImpact(flight, flight.ImpactId, ImpactSeconds, atRecord);

            // THE FIREBALL'S FLAMES: mts_doanim turns the fireball into the explosion and adds fireball_effect's three to five
            // flames around it, in the struck tile: the impact is several animated parts.
            if (flight.ImpactId == UWExplosionRules.ExplosionObjectId)
            {
                UWMobileRecord record = flight.Record;
                IUWPresentation presentation = _host.World.Presentation;

                foreach (UWExplosionRules.Flame flame in _host.Session.ExplosionRules.ScatterFlames(flight.ImpactId,
                    record.XPos & 7, record.YPos & 7, record.ZPos))
                {
                    if (presentation != null)
                        presentation.ShowEffect(flame.ObjectId, new UWSpot(new UWTilePos(record.TileX, record.TileY),
                            flame.FineX, flame.FineY, flame.ZPos), UWExplosionRules.LengthToSeconds(flame.LengthTicks),
                            flame.StartFrame);
                }
            }

            // The game's own (UWCombatFacts.OwnMissileImpactSound): the first game's effect 7, the second none.
            int sound = _host.Session.Game.Facts.Combat.OwnMissileImpactSound;

            if (flight.PlayersOwn && sound != UWAttackResolution.NoSound)
                _host.PlaySoundAtFlight(flight, sound, atRecord);
        }

        // ------------------------------------------------- The player walking into a missile

        /// <summary>
        /// The player can walk into his own missile from behind: damage, and it flies on. THE CORE'S MEETING STRIKES, as in the
        /// original: his motion step meets the missile, do_objhit uses it on him (WalkedInto, here) and bounce_obj pushes it on
        /// in his heading at the speed 0xEB, with no vertical speed - his record's mass is 0 (PN.mass is never set;
        /// UnderworldExhumed motion/OBJPHYS.C:69-95, PLAYMOVE.C:391-397) - so it flies on ahead of him (the host's PushObject). A
        /// missile of no mass (fireball, lightning, acid, magic missile) is not pushed.
        ///
        /// What counts is the TOUCH: EVERY MEETING STRIKES, at the fixed rate UWMissileHitRules.WalkInHitIntervalTicks
        /// (do_objhit runs on every motion step, so pressing against a frozen arrow hurts again and again, and fast). Without the
        /// freeze the push sends the missile off after the first hit, so it strikes once per touch. The bounce is the core's: the
        /// collision stops or deflects him. The touch begins with the core's meeting and ends when he is out of reach
        /// (UWMobileWorld.UpdatePlayerTouch, UWMissileHitRules.InTouchReach).
        ///
        /// ALSO WHILE IT HANGS IN FREEZE TIME: walking into his own arrow shot during Freeze Time hurts him (UnderworldExhumed
        /// motion/OBJPHYS.C:139-200 -> obj/USEITEMS.C:90-92 missile_newhit), however far it has flown. What keeps the launch
        /// itself from counting is the contact at the start (TouchingPlayer, set when the flight begins): only a touch that
        /// begins later strikes.
        ///
        /// ANY MISSILE, NOT ONLY HIS OWN: do_objhit uses every usable missile (COMOBJ byte 6 bit 1, 0x10-0x17) the player's
        /// motion meets on him, whoever fired it (UWMissileHitRules.HurtsWhoWalksIntoIt). The hit is charged to its owner
        /// (UWMissileHitRules.AttackerOf), and the music follows the owner byte (UWMissileHitRules.MusicFor).
        /// </summary>
        public void HitPlayerWalkingIn(UWFlight flight)
        {
            if (flight == null
                || !UWMissileHitRules.HurtsWhoWalksIntoIt(flight.Record.ItemId, EntryOf(flight.Record.ItemId).UsedWhenThrown))
                return;

            // The contact at the launch does not strike; every later meeting does, at the fixed rate.
            if (flight.TouchingPlayer)
                return;

            long now = _host.Session.Schedule.Now;

            if (!UWMissileHitRules.WalkInHitDue(now, flight.LastPlayerHitTick))
                return;

            DamagePlayer(flight);
            flight.LastPlayerHitTick = now;
        }
    }
}
