#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE CREATURE OF THE GAME, ENGINE-FREE: its record (UWNpc), its table row, its index in
    /// the level's master list, its mind (UWCritterBrain) and its body, with the attitude, the due updates, the damage it
    /// takes, what a blow on it meets and the theft it sees. The rest is its parts': UWCreatureHost (what the mind asks of
    /// the world, the ICritterHost), UWCreatureMovement (the step, the ways, the places, the push), UWCreatureMelee (its
    /// blows), UWCreatureMissiles (its missiles and spells), UWCreatureDeath (the death, one state machine) and
    /// UWCreatureSpellEffects (the spells on it).
    ///
    /// UWCritter keeps the Unity side (ICreatureView: the body and its picture, the animator, the
    /// sounds and effects at the body, the trace) and the registry the driver walks; the world's
    /// part the actor cannot answer from the data is ICreatureWorld (UWLevelCreatures, one per
    /// session). The self-check runs an actor on its fake world and view.
    /// </summary>
    public sealed class UWCreatureActor : IUWAttackDefender, IUWCombatLogged
    {
        // ------------------------------------------------- Constants

        /// <summary>Attitude 0 of the object data.</summary>
        private const int HostileAttitude = UWNpc.AttitudeHostile;

        /// <summary>The player's object index and item id as the brain names them.</summary>
        private const int PlayerIndex = UWCritterBrain.PlayerIndex;

        /// <summary>How many due updates one creature may run in one frame. The clock never
        /// advances more than four slots per frame, so an interval-1 creature needs at most four;
        /// the margin catches a record whose interval loaded as 0.</summary>
        private const int MaxUpdatesPerFrame = 8;

        /// <summary>Radius and height from COMOBJ, in case the table is missing: creatures 2 and
        /// 0x20.</summary>
        private const int FallbackCritterRadius = 2;

        private const int FallbackCritterHeight = 0x20;

        // ------------------------------------------------- What it is made of

        private readonly ICreatureWorld? _world;

        /// <summary>Its picture - attached after the actor is made (AttachView); the core's
        /// view without a picture (UWCreatureNoView) until then and after the picture went.</summary>
        private ICreatureView _view;

        /// <summary>The core's view it falls back to (made once).</summary>
        private UWCreatureNoView _noView;

        private readonly UWGameSession _session;

        /// <summary>The session it lives in: its brain's services and the rules it asks.</summary>
        public UWGameSession Session => _session;

        /// <summary>The hit points' rules of its body (the UWDamageable's UWHealth), reading and
        /// writing the record's byte 8 (KeepHitPointsIn).</summary>
        private readonly UWHealth? _health;

        private readonly UWBody? _body;

        private readonly UWObjectClassProperties.Critter _stats;

        private readonly bool _hasStats;

        private readonly bool _flying;

        private readonly bool _swimming;

        /// <summary>Its record: the level's object, or a scratch one for a creature without data.</summary>
        private readonly UWNpc _npc;

        private readonly UWCritterBrain _brain;

        /// <summary>The object's index in the level's master list (1 is the player); 0 when the
        /// object is not in the list.</summary>
        private readonly int _index;

        /// <summary>What its mind asks of the world.</summary>
        public UWCreatureHost Host { get; }

        /// <summary>Its step, its ways and where it stands.</summary>
        public UWCreatureMovement Movement { get; }

        /// <summary>Its blows.</summary>
        public UWCreatureMelee Melee { get; }

        /// <summary>What it shoots and casts.</summary>
        public UWCreatureMissiles Missiles { get; }

        /// <summary>Its death, one state machine.</summary>
        public UWCreatureDeath Death { get; }

        /// <summary>What spells do to its mind.</summary>
        public UWCreatureSpellEffects SpellEffects { get; }

        // ------------------------------------------------- Setup

        /// <param name="npc">Its object data; null gives a scratch one.</param>
        /// <param name="stats">Its table row.</param>
        /// <param name="hasStats">Whether the row is there.</param>
        /// <param name="world">The level's creature world; null without a level.</param>
        /// <param name="view">Its picture; null when the view comes later (AttachView - the actor is made first by
        /// UWCreatureMaking).</param>
        /// <param name="health">Its body's hit points (they read the record); null for
        /// none.</param>
        /// <param name="session">The session it lives in, whose random source, clock, alarm, path slots and rule set its
        /// brain uses.</param>
        public UWCreatureActor(UWNpc? npc, UWObjectClassProperties.Critter stats, bool hasStats, ICreatureWorld? world,
            ICreatureView? view, UWHealth? health, UWGameSession session)
        {
            _stats = stats;
            _hasStats = hasStats;
            _world = world;
            _noView = new UWCreatureNoView(this);
            _view = view ?? _noView;
            _health = health;
            _session = session;

            // Flier and swimmer come from table byte 0x0A bits 7 and 6 (spec 2, deviation 42),
            // not from the category byte any more.
            _flying = hasStats && stats.IsFlier;
            _swimming = hasStats && stats.IsSwimmer;

            // A creature without data still gets a scratch record so the brain can
            // run; nothing of it is saved.
            _npc = npc ?? new UWNpc((ushort)(hasStats ? UWObjectClassProperties.CritterFirstId : 0));
            HasOwnData = npc != null;

            // clear_paths with every level build (init_level_creature_stuff): no creature holds a
            // stored path - the slots are new (UWGameSession.ResetCritterServices).
            _npc.HasPath = false;

            UWLevel? level = Level();

            _index = level != null && npc != null ? Math.Max(0, level.Masterlist.IndexOf(npc)) : 0;

            // THE BRAIN'S SERVICES AND CONSTANTS AT ITS BIRTH: the
            // session's random source, critter clock, kin alarm and path slots (read anew at every
            // call, so the level build's fresh clock and alarm reach it), this kind's object height and
            // the ammunition table's velocities. The kind and the data do not change while the creature lives.
            GetOwnSize(out int ownRadius, out int ownHeight);

            Host = new UWCreatureHost(this, world);
            Melee = new UWCreatureMelee(this, world);
            Missiles = new UWCreatureMissiles(this, world);
            Death = new UWCreatureDeath(this, world);
            SpellEffects = new UWCreatureSpellEffects(this, world);

            _brain = new UWCritterBrain(_npc, _session.Game.Critter, stats, _index, session, ownHeight, Missiles.MissileVelocities());
            _brain.GoalChanged += OnGoalChanged;

            Movement = new UWCreatureMovement(this, world);

            // THE RECORD'S HIT POINTS ARE THE BRAIN'S. A record holding 0 keeps it. THE ORIGINAL KEEPS THE 0:
            // nothing fills a creature's hit points on loading (UnderworldExhumed has no such step), and a
            // living creature with 0 is one whose death was refused - the golem saved before his script
            // sets 125 - and dies at the next blow. The shipped levels hold 0
            // only in five 0x7D/0x7E records of level 9, whose table value is 0 as well.
            //
            // THE RECORD IS THE BODY'S ONLY STORE: the
            // UWDamageable reads and writes byte 8 (UWHealth.KeepHitPointsIn), so nothing has to keep
            // two counts in step.
            if (_health != null)
                _health.KeepHitPointsIn(_npc);

            // THE BODY IS THE ACTOR'S: the blow reaches its mind through
            // TakeBlow (DamageNPC) and lands while the death machine lets it (TakesBlows).
            if (_health != null)
            {
                _body = new UWBody(_health);
                _body.CreatureTakesBlow = TakeBlow;
                _body.TakesBlowsRule = () => TakesBlows;
            }

            Death.TakeUpRecord();
        }

        // ------------------------------------------------- What the rest of the port reads

        /// <summary>This creature's index in the level's mobile list - who it is to everyone
        /// else's damage attribution.</summary>
        public int Index => _index;

        /// <summary>The creature's record (a scratch one for a creature without data).</summary>
        public UWNpc Npc => _npc;

        /// <summary>The animation slot its record holds (UWNpc.Animation), as the brain counts them.</summary>
        public int Animation
        {
            get { return _npc.Animation(_session.Game.Critter); }
            internal set { _npc.SetAnimation(_session.Game.Critter, value); }
        }

        /// <summary>Its data is its own (the level's object), not the scratch record of a creature without any.</summary>
        public bool HasOwnData { get; }

        /// <summary>
        /// THE CREATURE AS THE SEARCH SEES IT: its object, record, the record's
        /// tile, whether it is dead and its index - what UWWorld.RefOf builds from the view, without the view. A creature
        /// without data of its own asks its view (the tile of its picture).
        /// </summary>
        public UWCreatureRef SearchRef => HasOwnData
            ? new UWCreatureRef(_npc, _npc, new UWTilePos(_npc.RecordTileX, _npc.RecordTileY), IsDead, _index)
            : _view.Ref;

        /// <summary>The brain, for tools that want to look at the record (F1 overlay).</summary>
        public UWCritterBrain Brain => _brain;

        /// <summary>Its picture - the world's melee search and launch start from the body. The core's view without a picture
        /// (UWCreatureNoView) while none is attached - never null.</summary>
        public ICreatureView View => _view;

        /// <summary>A picture shows it (a view other than the core's own).</summary>
        public bool HasPicture => _view != _noView;

        /// <summary>The creature list it is in (UWLevelActors.Join sets it, Leave clears it); null while in none.</summary>
        public UWLevelActors? Joined { get; internal set; }

        /// <summary>Its body's hit points (the record is their store); null for a creature made without.</summary>
        public UWHealth? Health => _health;

        /// <summary>Its body - what a blow lands on; null for a creature made without hit points.</summary>
        public UWBody? Body => _body;

        /// <summary>The hit points now (Smite Undead's liche in the second game).</summary>
        public int CurrentHitPoints => _health != null ? _health.CurrentHealth : 0;

        /// <summary>The picture comes to the actor made before it (UWCreatureMaking); a picture
        /// drawn anew takes the place of the former.</summary>
        public void AttachView(ICreatureView view)
        {
            if (view != null)
                _view = view;
        }

        /// <summary>The picture went (destroyed): the core's view takes its place again, if it was the one shown.
        /// The actor stays in the world.</summary>
        public void DetachView(ICreatureView view)
        {
            if (view != null && _view == view)
                _view = _noView;
        }

        public UWObjectClassProperties.Critter Stats => _stats;

        public bool HasStats => _hasStats;

        public bool IsFlying => _flying;

        /// <summary>Is this a water creature? For UWCritterAnimator, which has to lift its image
        /// back up by exactly what the body was lowered into the water.</summary>
        public bool IsSwimming => _swimming;

        /// <summary>The death went through at frame 3: nothing runs any more.</summary>
        public bool IsRemoved => Death.State == UWCreatureDeathState.Removed;

        /// <summary>
        /// THE ONE RULE FOR BLOWS ON A CREATURE, as the original: it takes every blow - melee, missile, blast, target spell, the player's
        /// and a creature's - until the death machine removes it. A dying creature's record stays in
        /// its tile list until frame 3 (UnderworldExhumed critter/AI.C:1135-1140), every blow finds
        /// it, and damage_critter (AI.C:1458-1513) has no dying test: it adds to the tally, stores the
        /// attacker, writes the kin alarm for the player's blow and plays the combat or foe-hurt
        /// music; only crit_die (AI.C:1436-1447) refuses a second death (the brain's Death, and
        /// UWCreatureDeath.OnDeathStarted's Alive test keeps a second experience out). The world's blow routing
        /// (UWBlowRouting, IUWBlowBodies.CreatureTakesBlows) and the sites before it ask this through
        /// the body (UWDamageable.TakesBlows).
        /// </summary>
        public bool TakesBlows => IsInTileList;

        /// <summary>
        /// ITS RECORD IS IN ITS TILE LIST: alive or dying, until the death machine removes it at frame
        /// 3 (critter_ai's Obj_Rem, UnderworldExhumed critter/AI.C:1135-1140). Everything the
        /// original finds through the tile lists finds the dying body too - the blows (TakesBlows)
        /// and the collision scan ObjectCheck (motion/COLLIDE.C:466-527, no dying test), so the
        /// placement test can_place (COLLIDE.C:578-640) counts it as in the way; Summon Monster asks
        /// that (combat/SPELLS.C:615, IUWWorldObjects.CanPlace on the motion core).
        /// </summary>
        public bool IsInTileList => !IsRemoved;

        /// <summary>Its death is committed - it may still be falling (Dying) or gone (Removed). A
        /// creature whose death was refused lives on with 0 hit points and is not dead.</summary>
        public bool IsDead => Death.State != UWCreatureDeathState.Alive;

        /// <summary>Hostile (attitude 0). A hit makes any creature hostile through the brain's
        /// damage reaction; the trespass trap through Anger.</summary>
        public bool IsAggressive => _npc.Attitude == HostileAttitude;

        /// <summary>The attitude as it belongs in the object data, 0 hostile to 3 friendly.</summary>
        public int Attitude => _npc.Attitude;

        /// <summary>The goal of the object data.</summary>
        public int Goal => _npc.Goal;

        /// <summary>Byte 0x0A bit 7: the attitude is locked. Such a creature minds a theft only
        /// when the owner has bit 5 (UWCritterRules.MindsTheft).</summary>
        public bool IsAttitudeLocked => _npc.AttitudeLocked;

        /// <summary>Is this creature Tybal? For breaking the orb (UWTybalOrbRules.TybalWhoAmI).</summary>
        public bool IsTybal => _npc.WhoAmI == UWTybalOrbRules.TybalWhoAmI;

        /// <summary>Critter table byte 0x1C, upper nibble; 0 without a table row.</summary>
        public int TravelRange => _hasStats ? _stats.TravelRange : 0;

        /// <summary>The ally bit of the mobile record - the player's blow passes over an ally
        /// (the player's melee target search, set_hitobj).</summary>
        public bool IsAlly => _npc.IsAlly;

        /// <summary>The table's average hit points (critter byte 4, avghit) - what the eyes measure
        /// against (UWCombat.GetEyesGroup); 0 without a table row.</summary>
        public int TableVitality => _hasStats ? _stats.Vitality : 0;

        /// <summary>Whether the player's critical failure against this creature wears the weapon
        /// (UWEquipmentWear).</summary>
        public bool WearsWeaponOnCriticalFailure => _hasStats && UWEquipmentWear.WearsWeaponOnCriticalFailure(_stats);

        /// <summary>
        /// Takes one step of goodwill away from the creature, never below zero, which is hostile
        /// (UWCritterRules.LowerAttitudeForTheft, AngerNPCByIllegalAction_ovr104_C37). Used by the
        /// theft notice, a_do trap 5 (trespass) and a conversation. Returns the NEW attitude, which
        /// picks the message - or -1 for a creature that is gone. A creature already hostile stays
        /// so and still returns 0: in the original it says "is angered" again.
        /// </summary>
        public int Anger()
        {
            if (IsDead)
                return -1;

            _npc.Attitude = UWCritterRules.LowerAttitudeForTheft(_npc.Attitude);
            Trace("angered: attitude {0}", _npc.Attitude);

            return _npc.Attitude;
        }

        // ------------------------------------------------- The loop (contract section 1)

        /// <summary>
        /// Called by UWCritterDriver once per frame after the level clock advanced: while the
        /// creature is due, the brain runs one update - the physics of the previous decision
        /// through UWCreatureMovement.RunMotion in the middle of it, then the mind - and the picture takes the
        /// result. The order is the original's (spec 1.4): the body moves with the values the
        /// LAST goal routine left in the record, then the mind runs.
        /// </summary>
        public void RunDueUpdates(UWCritterClock clock)
        {
            if (IsRemoved)
                return;

            for (int guard = 0; guard < MaxUpdatesPerFrame && clock.IsDue(_npc.DueSlot); guard++)
            {
                int slotBefore = _npc.DueSlot;

                UWCritterBrain.Motion motion = _brain.Update(Host);

                if (!motion.Culled && motion.Animation >= 1 && motion.Animation <= 3)
                    Melee.AttackIndex = motion.Animation - 1;

                _view.ShowMotion(motion);

                // Removed: the brain reached frame 3 and the machine ended the death in that update
                // (UWCreatureDeath.OnDeathFinished).
                if (motion.Removed)
                    return;

                // A record whose interval loaded as 0 would stay due for ever; one slot on is
                // the host's guard, not the original's (its interval field is never 0 in play).
                if (_npc.DueSlot == slotBefore && !motion.Culled)
                    _npc.DueSlot = UWCritterClock.NextSlot(slotBefore, 1);
            }
        }

        /// <summary>The brain's GoalChanged.</summary>
        private void OnGoalChanged(int oldGoal, int newGoal, int gTarg)
        {
            Trace("goal {0} -> {1} (gtarg {2})", oldGoal, newGoal, gTarg);
        }

        // ------------------------------------------------- The talk

        /// <summary>The creature's own talk (ICritterHost.OnTalk; the special deaths' talk through
        /// UWWorldCreatures.TalkTo): nothing while a conversation is open.</summary>
        public void Talk()
        {
            if (_world == null || !_world.CanTalk)
                return;

            Event("talks");
            _world.Talk(_npc);
        }

        // ------------------------------------------------- Damage intake

        /// <summary>
        /// Every blow, missile, spell or burn the UWDamageable took, as DamageNPC, with the attacker
        /// the blow names (UWDamageable.CreatureTakesBlow): a creature's
        /// index, the player, or nobody - a miss of the player's blow too, which lands with 0. The
        /// brain updates its bytes 0x11, 0x12 and 8, writes the kin alarm, starts the death and
        /// switches the music; the mind reacts at its next update.
        ///
        /// THE AMOUNT IS THE WHOLE DAMAGE, as the original:
        /// damage_critter (UnderworldExhumed critter/AI.C:1458-1515) adds it whole to the tally of
        /// byte 0x11 (SET_DAMAGE, a byte field that wraps, include/object.h:286; the brain's
        /// OnDamaged wraps it the same way) before it compares the hit points. So a dying creature
        /// (0 hit points) and one whose death was refused tally the damage too, and a killing blow
        /// tallies more than was left. The hit points come out the same: the
        /// brain sets 0 when the damage reaches them.
        /// </summary>
        public void TakeBlow(int damage, int attacker)
        {
            int amount = Math.Max(0, damage);

            Trace("damaged {0} by {1} (hp {2})", amount, attacker == PlayerIndex ? "the player" : attacker.ToString(),
                Math.Max(0, _npc.HitPoints - amount));

            // The combat log takes what reaches the hit points before the brain, which may start the death
            // at once (UWCreatureDeath.OnDeathStarted fills it into the same line): the hit points left as the trace above counts them.
            _session.CombatLog.Recording?.CreatureDamaged(this, amount, attacker, Math.Max(0, _npc.HitPoints - amount));
            _brain.OnDamaged(Host, attacker, amount);
        }

        /// <summary>A blow of this creature or on it, through the world.</summary>
        internal void Damage(UWDamageTarget target, UWBlow blow)
        {
            IUWWorld? world = World;

            if (world != null)
                world.Blows.Damage(target, blow);
        }

        // ------------------------------------------------- IUWAttackDefender

        /// <summary>This creature as the defender of a blow (UWAttackResolution): a creature.</summary>
        UWDefenderKind IUWAttackDefender.DefenderKind => UWDefenderKind.Creature;

        /// <summary>The combat log names the defender by this creature.</summary>
        UWCreatureActor IUWCombatLogged.LoggedActor => this;

        /// <summary>Its row byte 0x12 (frp_check's cr->defence) - the body's Defence without table
        /// data, as the creature's blow read it (the player's blow read the body's, which the spawner
        /// fills from the same byte).</summary>
        int IUWAttackDefender.Defence => _hasStats ? _stats.DefensePower : (_health != null ? _health.Defence : 0);

        /// <summary>A creature has no enchantment protection (frp_check asks the player's only).</summary>
        int IUWAttackDefender.ProtectionAt(int part) => 0;

        /// <summary>GetArmourOfPart. A part that was never picked (the player's blow without a
        /// character to measure the probe from) keeps the body's one value, as that blow did.</summary>
        int IUWAttackDefender.ArmourAt(int part)
        {
            if (part < 0)
                return _health != null ? _health.Armour : 0;

            return GetArmourOfPart(part);
        }

        /// <summary>Never asked: do_miss reads the ATTACKER's row for a creature as target.</summary>
        bool IUWAttackDefender.IsArmourMetalAt(int part) => false;

        /// <summary>Nothing of a creature wears on a critical hit (frp_check: the player only).</summary>
        void IUWAttackDefender.OnCriticalHit(int part)
        {
        }

        /// <summary>The part a blow whose probe spans these heights (zpos) hits on this body -
        /// pickloc (UWArmourProtection.PickBodyPart); the player's blow asks it with its probe.</summary>
        public int PickPartHitBy(int probeBottom, int probeTop)
        {
            return PickPartFromHeights(probeBottom, probeTop);
        }

        /// <summary>PickBodyHitPoint over this body and the attacker's heights in zpos.</summary>
        private int PickPartFromHeights(int attackerFeet, int attackerTop)
        {
            GetOwnSize(out int radius, out int height);

            return _session.ArmourProtection.PickBodyPart(_npc.ZPos, _npc.ZPos + height, attackerFeet, attackerTop);
        }

        /// <summary>The armour of one part of this creature: row[part % 4], a 0xFF byte falling
        /// back to byte 0, times 5 / 3 for a strong individual (AttackerAppliesFinalDamage labels
        /// 990-A02). A creature without table data has none.</summary>
        public int GetArmourOfPart(int part)
        {
            return _hasStats ? _session.CritterCombat.GetCreatureArmour(_stats, part, _npc.IsStrong) : 0;
        }

        /// <summary>
        /// The part a missile from these heights (zpos, the projectile's z and top) strikes on this
        /// body: the part PickBodyHitPoint picks, + 4 for a missile (MissileAttackHit label 158B).
        /// Its armour (GetArmourOfPart, this creature as IUWAttackDefender) replaces the
        /// UWDamageable's single value for projectiles (UWMissiles.StrikeCreature) - deviation 49.
        /// PICKED ONCE for the armour and the effect's place, as missile_thwack picks hitloc once
        /// (UnderworldExhumed combat/COMBAT.C:772), so the blood sits at the part whose armour counted.
        /// </summary>
        public int PickMissilePart(int missileZ, int missileTop)
        {
            return UWCritterCombat.GetMissileBodyPart(PickPartFromHeights(missileZ, missileTop));
        }

        // ------------------------------------------------- Theft notice (spec 4.5)

        /// <summary>
        /// Does this creature SEE a theft on that tile? For UWTheftRules (player_grabbed). The
        /// original checks the distance to the ITEM against its own sight range from the critter
        /// table - not against the player's stealth - and a clear line between the two with the
        /// heights of TestBetweenPoints, which a closed door does not block.
        /// </summary>
        /// <remarks>The point is the object's spot in eighths and its sight height
        /// (UWCritterRules.GetTheftSightZ).</remarks>
        public bool CanSeeTheftAt(int x8, int y8, int z)
        {
            if (Level() == null)
                return false;

            int range = _hasStats ? _stats.SightRange : 8;

            if (!UWCritterRules.IsWithinTheftSight(_npc.EighthsX - x8, _npc.EighthsY - y8, range))
            {
                Trace("theft at {0}/{1} z {2}: out of sight range {3} (from {4}/{5})", x8, y8, z, range, _npc.EighthsX, _npc.EighthsY);
                return false;
            }

            GetOwnSize(out int ownRadius, out int ownHeight);

            bool sees = Host.HasLineOfSight(_npc.EighthsX, _npc.EighthsY, _npc.ZPos + ownHeight, x8, y8, z);

            Trace("theft at {0}/{1} z {2}: {3} (from {4}/{5} z {6})", x8, y8, z,
                sees ? "sees it" : "line blocked", _npc.EighthsX, _npc.EighthsY, _npc.ZPos + ownHeight);

            return sees;
        }

        // ------------------------------------------------- Tiles, size, data

        internal IUWWorld? World => _world != null ? _world.World : null;

        internal DataImport? Data()
        {
            IUWWorld? world = World;

            return world != null ? world.Data : null;
        }

        internal UWLevel? Level()
        {
            IUWWorld? world = World;

            return world != null ? world.Level : null;
        }

        internal UWTile? GetTileAt(int tileX, int tileY)
        {
            UWLevel? level = Level();

            if (level == null)
                return null;

            return level.GetTile(tileX, tileY);
        }

        /// <summary>Radius and height from COMOBJ.DAT, in the original's units - eighths of a tile
        /// and zpos steps.</summary>
        public void GetOwnSize(out int radius, out int height)
        {
            radius = FallbackCritterRadius;
            height = FallbackCritterHeight;

            DataImport? data = Data();
            UWCommonObjectProperties? common = data != null ? data.GameData.CommonObjectProperties : null;

            if (common != null && common.TryGet(_npc.ID, out UWCommonObjectProperties.Entry own))
            {
                radius = own.Radius;
                height = own.Height;
            }
        }

        // ------------------------------------------------- Trace

        internal void Trace(string format, params object[] arguments)
        {
            _view.Trace(format, arguments);
        }

        internal void Event(string format, params object[] arguments)
        {
            _view.Event(format, arguments);
        }
    }
}
