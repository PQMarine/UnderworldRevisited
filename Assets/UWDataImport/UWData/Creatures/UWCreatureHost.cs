#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A CREATURE'S MIND ASKS OF THE WORLD (ICritterHost), a small adapter: the level, the other objects, the doors, the
    /// talk, the sounds and the music are answered here; the step, the blows, the missiles and the death are the actor's
    /// parts' (UWCreatureActor.Movement, Melee, Missiles, Death).
    ///
    /// The random source, the clock and the kin alarm are the session's (ICritterServices, handed
    /// to the brain in its constructor): the session's generator
    /// is one sequence for the brain, combat, loot and the motion core,
    /// as the original has one rand.
    /// </summary>
    public sealed class UWCreatureHost : ICritterHost
    {
        private readonly UWCreatureActor _actor;

        private readonly ICreatureWorld? _world;

        internal UWCreatureHost(UWCreatureActor actor, ICreatureWorld? world)
        {
            _actor = actor;
            _world = world;
        }

        // ------------------------------------------------- The level

        public int FloorLevelAt(int tileX, int tileY)
        {
            UWTile? tile = _actor.GetTileAt(tileX, tileY);

            return tile != null ? tile.FloorHeight >> 4 : 0;
        }

        /// <summary>The mind's question before a cast: the anti-magic bit alone, the Void left to the
        /// cast's refusal (UWEndgameRules.IsAntiMagicTile).</summary>
        public bool IsMagicBlockedAt(int tileX, int tileY)
        {
            IUWWorld? world = _actor.World;

            return world != null && UWEndgameRules.IsAntiMagicTile(world.Level, new UWTilePos(tileX, tileY));
        }

        /// <summary>Tybal's rule: his lair, level 7, while the orb stands (UWTybalOrbRules, the bit
        /// PLAYER.DAT 0x60 bit 5).</summary>
        public int DungeonLevel => _actor.World != null ? _actor.World.LevelIndex + 1 : 0;

        public bool TybalOrbStands => _actor.World != null && _actor.World.Session.TybalOrbRules.OrbStands(_actor.World.LevelIndex);

        // ------------------------------------------------- Other objects

        /// <summary>The player, or any other object of the master list, as the mind sees it.</summary>
        public CritterTarget GetObject(int index)
        {
            if (index == UWCritterBrain.PlayerIndex)
                return _world != null ? _world.SnapshotPlayer() : new CritterTarget();

            return SnapshotObject(index);
        }

        /// <summary>The remote camera's tile while it shows (camera trap, Roaming Sight), else the
        /// player's - see ICritterHost.ViewTile.</summary>
        public UWTilePos ViewTile => _world != null ? _world.ViewTile : new UWTilePos(-100, -100);

        /// <summary>Any other object of the master list by index: a creature from its actor's
        /// record and table row, a door or item from its data.</summary>
        private CritterTarget SnapshotObject(int index)
        {
            CritterTarget target = new CritterTarget();
            UWObject? obj = ObjectAt(index);

            if (obj == null)
                return target;

            UWCreatureActor? other = _world?.ActorOf(obj);

            if (other != null)
            {
                UWNpc npc = other.Npc;

                target.Exists = !other.IsRemoved;
                target.Index = index;
                target.IsCreature = true;
                target.ItemId = npc.ItemId;
                target.X = npc.EighthsX;
                target.Y = npc.EighthsY;
                target.ZPos = npc.ZPos;
                target.TileX = npc.RecordTileX;
                target.TileY = npc.RecordTileY;
                target.FacingEighth = npc.FacingEighth;
                target.HitPoints = other.IsDead ? 0 : npc.HitPoints;
                target.Goal = npc.Goal;
                target.IsAlly = npc.IsAlly;

                other.GetOwnSize(out int radius, out int height);
                target.ObjectHeight = height;

                if (other.HasStats)
                {
                    target.Loudness = other.Stats.LoudnessAsTarget;
                    target.Visibility = other.Stats.VisibilityAsTarget;
                    target.Kind = other.Stats.GeneralType;
                }

                return target;
            }

            target.Exists = true;
            target.Index = index;
            target.ItemId = obj.ID & 0x1FF;
            target.IsCreature = UWObjectIds.IsCreature(obj.ID);
            target.TileX = obj.TileX;
            target.TileY = obj.TileY;
            target.X = (obj.TileX << 3) + (obj.XPos & 7);
            target.Y = (obj.TileY << 3) + (obj.YPos & 7);
            target.ZPos = obj.ZPos & 0x7F;
            target.FacingEighth = obj.Heading & 7;
            target.HitPoints = 0;

            return target;
        }

        private UWObject? ObjectAt(int index)
        {
            UWLevel? level = _actor.Level();

            if (level == null || index <= 0)
                return null;

            List<UWObject?> list = level.Masterlist;

            return index < list.Count ? list[index] : null;
        }

        /// <summary>
        /// TestBetweenPoints (spec 3.1) over the tile map - the rule is engine-free in
        /// UWTilePath.TestBetweenPoints, with the heights and the closed sides of
        /// every tile the line passes, the diagonals included (deviation 23). Doors are
        /// objects and do not block - that is how the goblin in front of the storage room notices a
        /// theft through a closed door.
        /// </summary>
        public bool HasLineOfSight(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            UWLevel? level = _actor.Level();

            if (level == null)
                return false;

            return UWTilePath.TestBetweenPoints(level.TileData, x0, y0, z0, x1, y1, z1);
        }

        // ------------------------------------------------- Movement (UWCreatureMovement)

        public bool IsStraightLineClear(int toTileX, int toTileY) => _actor.Movement.IsStraightLineClear(toTileX, toTileY);

        public bool TryFindPath(int fromX, int fromY, int fromHeight, int toTileX, int toTileY, int toHeight, int rangeBudget,
            List<UWTilePos> squares, List<bool> jumps)
        {
            return _actor.Movement.TryFindPath(fromX, fromY, fromHeight, toTileX, toTileY, toHeight, rangeBudget, squares, jumps);
        }

        public StepResult RunMotion() => _actor.Movement.RunMotion();

        public bool Teleport(int tileX, int tileY) => _actor.Movement.Teleport(tileX, tileY);

        // ------------------------------------------------- Doors (spec 7.5)

        /// <summary>The door of a door object in the master list, through the world's doors.</summary>
        private UWLevelDoor? DoorAt(int doorIndex)
        {
            UWObject? doorData = ObjectAt(doorIndex);
            IUWDoors? doors = _actor.World != null ? _actor.World.Doors : null;

            return doorData != null && doors != null ? doors.Find(doorData) : null;
        }

        /// <summary>ObjectUse on the door: opens it unless it is locked or spiked (UWLevelDoor.AnswerUse
        /// with the creature as the user - UseRect refuses a creature the spiked door, the player
        /// not). True when it is open afterwards.</summary>
        public bool UseDoor(int doorIndex)
        {
            UWLevelDoor? door = DoorAt(doorIndex);

            if (door == null)
                return false;

            if (!door.IsClosed)
                return true;

            if (door.AnswerUse(false, false) != UWLevelDoor.UseOutcome.Toggle)
                return false;

            door.Toggle(UWTrapRules.Setter.Creature);
            _actor.Trace("opened door {0}", doorIndex);

            return !door.IsClosed;
        }

        /// <summary>
        /// UnlockDoor_seg040_352B_1D3B with minus the skill: a lockpick attempt by the creature,
        /// UWLockRules.Unlock with the pick path: the skill against three times
        /// the lock difficulty, and a lock without its keep bit is gone afterwards.
        /// A SUCCESS ONLY UNLOCKS (try_to_open_door and checkLock, UnderworldExhumed PATHFIND.C and
        /// USEITEMS.C): no sound, and the door stays shut until the creature's next bump uses it.
        /// checkLock's door trap (checkTrap with trigger type 6, an unlock trigger)
        /// has nothing to fire: no level of the game holds one.
        /// </summary>
        public void PickDoor(int doorIndex, int skill)
        {
            UWLevelDoor? door = DoorAt(doorIndex);

            if (door == null || !door.LockState.IsLocked)
                return;

            bool unlocked = _actor.Session.LockRules.Unlock(door.LockState, null, null, !door.IsClosed, -skill)
                == UWLockRules.Outcome.Unlocked;

            _actor.Trace("picks door {0}: {1}", doorIndex, unlocked ? "unlocked" : "failed");
        }

        /// <summary>DamageObject type 4 on the door, WITHOUT A SOUND: try_to_open_door's
        /// damage_item plays nothing in either game (uw1 PATHFIND.C:1248-1261, uw2 :1392-1406, DAMAGE.C damage_item). Its
        /// UWDamageable takes the bash - the spike of
        /// a spiked door first (UWDoorActor.TryDamageSpike through UWDamageable.TakesBlowFirst) - and
        /// UWDoor bursts it open at zero.</summary>
        public void BashDoor(int doorIndex, int damage)
        {
            UWObject? doorData = ObjectAt(doorIndex);

            if (doorData == null || _world == null)
                return;

            UWMeleeContact door = _world.DoorContact(doorData);

            if (door.Kind == UWMeleeContactKind.Nothing)
                return;

            _actor.Trace("bashes door {0} for {1}", doorIndex, damage);
            _actor.Damage(door.Target, UWBlow.CreatureBlow(damage, _actor.Index));
        }

        // ------------------------------------------------- Blows (UWCreatureMelee), missiles and spells (UWCreatureMissiles)

        public void OnSwingStarted(int attack) => _actor.Melee.OnSwingStarted(attack);

        public void OnBlow(int targetIndex, int attack, int charge, int swingType, int flank)
        {
            _actor.Melee.OnBlow(attack, charge, swingType, flank);
        }

        public void OnMissileLaunched(int ammoIndex, int pitch) => _actor.Missiles.OnMissileLaunched(ammoIndex, pitch);

        public void OnSpellCast(int spellIndex, int pitch) => _actor.Missiles.OnSpellCast(spellIndex, pitch);

        // ------------------------------------------------- Talk, sound, music

        /// <summary>
        /// Goal 10: the player looked back within reach - TalkTo, with the goal untouched (crit_talk,
        /// UnderworldExhumed AI.C): the script imports npc_goal 10 and the write-back keeps whatever it
        /// leaves (CONVVARS.C), so a script that sets no goal leaves the creature
        /// waiting to talk, and it starts again when the player faces it within reach.
        /// </summary>
        public void OnTalk()
        {
            _actor.Talk();
        }

        /// <summary>LoadSoundAtCoordinate at the creature: the numbers are the original's, which
        /// UWAudioService plays directly (footsteps 1, 2, 5, 0x0D, 0x0E, 0x17; death 6).</summary>
        public void PlaySound(int sound)
        {
            _actor.View.PlaySound(sound);
        }

        /// <summary>ChangeThemeMusic with the game's theme numbers (UWCritterFacts.CombatTheme and FoeHurtTheme),
        /// and the combat music timer reset. Where the variant keeps the playing theme (the first game: 6 while a combat
        /// theme plays, 53136-53160; the second: a swing while one plays, AI.C:1123) only the timer is reset.</summary>
        public void PlayMusic(int theme, bool swing)
        {
            if (_world == null)
                return;

            IUWCritterVariant variant = _actor.Session.Game.Critter;

            if (!variant.KeepsPlayingTheme(theme, _world.MusicTheme, swing) && _actor.World != null)
                _actor.World.Presentation.ChangeMusicTheme(theme);

            _world.MarkCombatMusic();
        }

        // ------------------------------------------------- Death (UWCreatureDeath)

        public void OnDrowned() => _actor.Death.OnDrowned();

        public void OnDeathStarted(bool byPlayer) => _actor.Death.OnDeathStarted(byPlayer);

        public bool VetoDeath() => _actor.Death.VetoDeath();

        public void OnDeathFinished() => _actor.Death.OnDeathFinished();
    }
}
