#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// What a creature shoots and casts: the ammunition of its table row, its spells through the one effect path, and the
    /// launch of a missile. A part of UWCreatureActor (Missiles).
    /// </summary>
    public sealed class UWCreatureMissiles
    {
        private readonly UWCreatureActor _actor;

        private readonly ICreatureWorld? _world;

        private readonly UWNpc _npc;

        internal UWCreatureMissiles(UWCreatureActor actor, ICreatureWorld? world)
        {
            _actor = actor;
            _world = world;
            _npc = actor.Npc;
        }

        /// <summary>First ammunition object: the arrow. The critter table counts from here.</summary>
        private const int FirstAmmunitionObjectId = UWObjectMechanics.FirstAmmunitionObjectId;

        /// <summary>The velocities of the ammunition table, entry n for object 0x10 + n (byte 1 of
        /// the 16 x 3 table, UWObjectProperties' ranged speed), 15 each without data - for the
        /// brain's constructor.</summary>
        internal int[] MissileVelocities()
        {
            int[] velocities = new int[UWObjectProperties.RangedObjectCount];
            DataImport? data = _actor.Data();

            for (int ammo = 0; ammo < velocities.Length; ammo++)
            {
                velocities[ammo] = data == null || data.GameData.ObjectProperties == null
                    ? 15
                    : data.GameData.ObjectProperties.GetRangedSpeed(FirstAmmunitionObjectId + ammo);
            }

            return velocities;
        }

        /// <summary>How often this creature has shot or cast - only for the F1 overlay.</summary>
        public int ShotsFired { get; private set; }

        /// <summary>
        /// NPCMissileLaunch at frame 4 of animation 5: the ammunition of the table (object 0x10 +
        /// ammo) from the creature's eye, aimed at its target. The damage is rolled with charge
        /// 0x80 and flank 0 (deviation 46). The original computes the pitch from the height
        /// difference over the missile's velocity; the port aims
        /// straight at the target with the drop of a ballistic missile added - so the brain's
        /// pitch is only traced here (TODO: use it once the projectile flies in the original.s units);
        /// a SPELL missile uses it, see ReleaseSpellMissile.
        /// </summary>
        internal void OnMissileLaunched(int ammoIndex, int pitch)
        {
            _actor.Event("missile {0} launched, pitch {1}", ammoIndex, pitch);

            CritterTarget target = _actor.Host.GetObject(_npc.GTarg);

            if (!target.Exists)
                return;

            LaunchProjectile(FirstAmmunitionObjectId + ammoIndex, UWDamageTypes.Missile, pitch);
        }

        /// <summary>
        /// SpellTrapWandCast at frame 4 of animation 0x0D.
        ///
        /// THROUGH THE ONE EFFECT PATH: critter_ai casts
        /// cast(spells[i], critter, 0) (UnderworldExhumed AI.C), which is do_spell's dispatch for every
        /// caster - here UWSpellCasting.CastSpell with this creature's UWCreatureSpellHost (its record's
        /// spot and heading, and ReleaseSpellMissile as its launcher). Magic missile, lightning, fireball and acid
        /// cover imp, gazer, mage, fire elemental and acid slug. do_spell's refusal holds for all spells
        /// (UWEndgameRules.IsMagicBlocked), while the mind still starts a cast in the Void (it tests the
        /// anti-magic bit alone, as the original's).
        ///
        /// A CREATURE'S AREA SPELL: SpellTrapWandCast_seg038_27 hands the creature's
        /// spell to CastSpells_seg038_3307_78 with the creature as the caster, and class 6 goes to
        /// Class6Spells with it - the area lies four tiles ahead ALONG THE CREATURE'S HEADING, the
        /// hits and the damage are the player's spell's (UWAreaSpellRules.CastAt). Nothing on a
        /// no-magic tile or in the void, as CastSpells refuses there. The other classes a creature
        /// holds - heals of class 4, which CastSpells refuses without a target (SpellTrapWandCast
        /// passes none), and Light and Resist Blows, which it runs for the player only - do
        /// nothing in the original either, nor does class 0xB (Tremor, Local Teleport), which
        /// MajorSpellClassB runs for the player only. Summoning (class 8): SummonMonster.
        ///
        /// A CREATURE SUMMONS (mage 106's third spell): Class8Spells with the creature
        /// as caster - see UWSummonSpellRules.SummonByCreature. The spot lies along the creature's
        /// facing from its body; the new creature is hostile and heads for the player. Nothing on a
        /// no-magic tile or in the void, as CastSpells refuses there.
        /// </summary>
        internal void OnSpellCast(int spellIndex, int pitch)
        {
            _actor.Event("spell {0} cast, pitch {1}", spellIndex, pitch);

            IUWWorld? world = _actor.World;

            if (world == null || world.Level == null || world.Data == null)
                return;

            UWCastContext cast = UWCastContext.Creature(_actor.Index,
                new UWSpot(new UWTilePos(_npc.RecordTileX, _npc.RecordTileY), _npc.FineX, _npc.FineY, _npc.ZPos),
                _npc.FullFacing);

            UWCreatureSpellHost host = new UWCreatureSpellHost(world, cast,
                projectile => ReleaseSpellMissile(projectile, pitch));

            if (!world.Session.SpellCasting.CastSpell(spellIndex, host))
                _actor.Event("spell {0}: did not take (no magic here)", spellIndex);
        }

        /// <summary>A spell missile of the creature (release_missile -> spell_fire): at the target
        /// along its facing at the brain's pitch, its damage type from the projectile table. Only
        /// while the creature has a target.</summary>
        private void ReleaseSpellMissile(int projectile, int pitch)
        {
            CritterTarget target = _actor.Host.GetObject(_npc.GTarg);

            if (!target.Exists)
                return;

            DataImport? data = _actor.Data();

            // spell_fire's sound, the game's (IUWCombatVariant.SpellMissileLaunchSound).
            LaunchProjectile(projectile, UWRunicMagic.GetProjectileDamageType(projectile,
                data != null ? data.GameData.ObjectProperties : null), pitch,
                _actor.Session.Game.Combat.SpellMissileLaunchSound(projectile));
        }

        /// <summary>
        /// Sends a missile at the target along the creature's facing at the brain's pitch
        /// (GetPitchToGTarg): a mobile record on the motion core
        /// (UWMissiles.LaunchFromCreature). It starts radii + 4 eighths ahead at five sixths
        /// of the creature's height plus two per pitch step; NO ROOM there (seg025_B51: a wall, a
        /// step, a creature in melee contact) means no missile, as in the original.
        /// </summary>
        private void LaunchProjectile(int objectId, int damageType, int pitch, int launchSound = UWSoundEffectId.Miss)
        {
            DataImport? data = _actor.Data();

            if (data == null)
                return;

            // The ammunition table's damage through the dice with charge 0x80 and flank 0
            // (MissileAttackHit_seg022_14BF, deviation 46); the target's armour of the part hit
            // and the difficulty are subtracted on impact (UWMissiles.StrikePlayer). The dice are
            // rolled at the hit, as the original's missile_thwack -> do_damage does (UWAttackResolution.Missile); the flight
            // carries the base.
            int baseDamage = data.GameData.ObjectProperties.GetRangedDamage(objectId);

            if (_world == null || !_world.LaunchMissile(_actor, objectId, pitch, baseDamage, damageType, UWRunicMagic.GetProjectileImpactId(objectId), launchSound))
            {
                _actor.Event("missile {0}: no room at the start, none made", objectId);

                return;
            }

            ShotsFired++;
        }
    }
}
