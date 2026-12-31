#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>Where a blow comes from - one per kind of damage site that goes through
    /// IUWWorldBlows.Damage. It names the site for the log and the checks;
    /// damage to the player is one source, Player, whose request names its site.</summary>
    public enum UWBlowSource
    {
        /// <summary>The player's melee blow.</summary>
        PlayerBlow,

        /// <summary>A creature's blow on another creature, a door or an object in the way.</summary>
        CreatureBlow,

        /// <summary>A missile's hit (UWMissiles): an arrow, a bolt, a stone, a spell missile.</summary>
        Missile,

        /// <summary>Everything on a tile takes a blow of its own (UWTileBlastRules): a fireball's or a
        /// lightning bolt's explosion, Flame Wind, Sheet Lightning.</summary>
        Blast,

        /// <summary>A class 7 spell on a clicked creature (UWTargetSpellRules): Smite Undead, Poison.</summary>
        TargetSpell,

        /// <summary>A damage trap (UWTrapRules) on the player, a creature or a thing in
        /// flight.</summary>
        Trap,

        /// <summary>The player's Rune of Warding on a creature stepping on it.</summary>
        Ward,

        /// <summary>The lava under a creature.</summary>
        Lava,

        /// <summary>Damage to the player described by its UWDamageRequest: UWBlow.ToPlayer.
        /// It strikes the player only.</summary>
        Player
    }

    /// <summary>
    /// ONE BLOW, as every damage site hands it to IUWWorldBlows.Damage.
    ///
    /// THE AMOUNT IS THE SITE'S OWN: every site computes its damage itself - the dice of a
    /// blast, the charge and the flank of a blow - and passes the result. The blow carries only what
    /// the landing needs: the amount, the damage type and the attacker. A blow to the player carries
    /// the site's UWDamageRequest instead (ToPlayer; the armour and the halving are the damage
    /// pipeline's); the creatures' formulas are unified in UWAttackResolution.
    ///
    /// THE ATTACKER TRAVELS WITH THE BLOW. DamageNPC (54563-54802;
    /// damage_critter, UnderworldExhumed AI.C) stores the attacker in byte 0x12 - one for the
    /// player, and FOR A PROJECTILE THE PROJECTILE'S OWN BYTE 0x12, which is its launcher. Only then
    /// can the damage reaction do its work: it ignores a hit that came from neither the player nor
    /// an ally of either side, and it makes the attacker its goal target (see
    /// UWCritterBrain.DamageReaction). The kin alarm, the experience and the combat music follow
    /// from the same attacker. The blow hands it to the struck creature with the damage.
    /// </summary>
    public readonly struct UWBlow
    {
        /// <summary>The attacker of damage nobody dealt: damage_item with no attacker (from 0,
        /// UnderworldExhumed AI.C damage_critter: who = 0).</summary>
        public const int Nobody = 0;

        /// <summary>No attacker given to a blast: nobody's, as Nobody (see Blast).</summary>
        public const int NoBlastAttacker = -1;

        /// <summary>Hit points; for a blow to the player its request's amount.</summary>
        public readonly int Amount;

        /// <summary>A UWDamageTypes value.</summary>
        public readonly int DamageType;

        /// <summary>Whom a struck creature holds responsible (byte 0x12): a creature's index,
        /// UWCritterBrain.PlayerIndex, or Nobody.</summary>
        public readonly int Attacker;

        public readonly UWBlowSource Source;

        /// <summary>What the player's end makes of the blow (UWBlowSource.Player); default for any
        /// other - see ForPlayer.</summary>
        public readonly UWDamageRequest PlayerRequest;

        private UWBlow(int amount, int damageType, int attacker, UWBlowSource source, UWDamageRequest request = default)
        {
            Amount = amount;
            DamageType = damageType;
            Attacker = attacker;
            Source = source;
            PlayerRequest = request;
        }

        /// <summary>The blow strikes the player only (ToPlayer).</summary>
        public bool StrikesPlayerOnly => Source == UWBlowSource.Player;

        /// <summary>
        /// DAMAGE TO THE PLAYER through the world: the site's request
        /// - its type, armour, halving, shake, flash and music - goes
        /// whole to the player's end, which hands it to UWDamagePipeline. Nobody's: a trap, a curse, a backfire.
        /// </summary>
        public static UWBlow ToPlayer(in UWDamageRequest request)
        {
            return new UWBlow(request.Amount, request.Type, Nobody, UWBlowSource.Player, request);
        }

        /// <summary>A creature's blow or missile on the player, with its attacker's mobile index: the player object's
        /// last_hit (IUWBlowBodies.PlayerStruckBy, G6 part 3 - the second game's jail asks who killed him).</summary>
        public static UWBlow ToPlayer(in UWDamageRequest request, int attacker)
        {
            return new UWBlow(request.Amount, request.Type, attacker, UWBlowSource.Player, request);
        }

        /// <summary>The request the player's end hands to the pipeline: the blow's own for
        /// ToPlayer; anything else plain damage of its type.</summary>
        public UWDamageRequest ForPlayer()
        {
            return Source == UWBlowSource.Player ? PlayerRequest : UWDamageRequest.Plain(Amount, DamageType);
        }

        /// <summary>The player's melee blow. The player's own strike is bash damage, just like a
        /// creature's (reference: combat.AttackerAppliesFinalDamage with four), charged to the
        /// player. A miss is this blow with 0: DamageObject with
        /// zero, so the creature still records the player and reacts.</summary>
        public static UWBlow PlayerBlow(int damage)
        {
            return new UWBlow(damage, UWDamageTypes.Physical, UWCritterBrain.PlayerIndex, UWBlowSource.PlayerBlow);
        }

        /// <summary>A creature's blow: DamageObject with type 4, charged to the attacking
        /// creature's index - on a creature, a door it bashes or an object in the way (an object
        /// keeps no attacker).</summary>
        public static UWBlow CreatureBlow(int damage, int attacker)
        {
            return new UWBlow(damage, UWDamageTypes.Physical, attacker, UWBlowSource.CreatureBlow);
        }

        /// <summary>A missile's hit, charged to its launcher (the player for his own and, as
        /// UWMissiles has always done, for a missile without a launching creature).</summary>
        public static UWBlow Missile(int damage, int damageType, int attacker)
        {
            return new UWBlow(damage, damageType, attacker, UWBlowSource.Missile);
        }

        /// <summary>
        /// One thing's blow of a blast, CHARGED TO THE LAUNCHER:
        /// a creature's index, the player's, or nobody (NoBlastAttacker or Nobody - a trap's
        /// fireball). The original hands the blast its launcher all the way down: the detonating
        /// missile's last_hit (land_obj, UnderworldExhumed OBJPHYS.C) or the area spell's caster
        /// (gronk_area's src, SPELLS.C) goes to mts_doanim (EFFECT.C) and damage_square (SPELLS.C),
        /// which calls damage_item with Obj_IntTMem(src) - none for 0 - and damage_critter (AI.C)
        /// stores that creature's own index, even when it is the struck creature itself. So a mage
        /// caught in its own fireball is hit by the mage: no kin alarm, no combat music, no
        /// experience for the player on a kill, and the damage reaction ignores it unless allies
        /// are involved (critter_mv); a blast nobody launched records no attacker at all.
        /// </summary>
        public static UWBlow Blast(int damage, int damageType, int attacker)
        {
            return new UWBlow(damage, damageType, attacker > 0 ? attacker : Nobody, UWBlowSource.Blast);
        }

        /// <summary>A class 7 spell's damage on its target (Smite Undead, Poison), charged to the
        /// player.</summary>
        public static UWBlow TargetSpell(int damage, int damageType)
        {
            return new UWBlow(damage, damageType, UWCritterBrain.PlayerIndex, UWBlowSource.TargetSpell);
        }

        /// <summary>
        /// DAMAGE THAT NOBODY DEALT: damage_item with no attacker (from 0, UnderworldExhumed
        /// AI.C damage_critter: who = 0) - the lava under the creature, a damage trap (whack_thing,
        /// WORLDEV.C) and the player's Rune of Warding (TRAP_WARD, TRIGGER.C, which hands the damage
        /// to whack_thing). The tally grows and the creature may die, but no attacker is recorded,
        /// no kin alarm raised, no experience paid and no combat music started.
        ///
        /// A damage trap's blow: type 4 on a creature or a thing in flight (DamageObject,
        /// as UWTrapRules has it), untyped on the player - the site passes the type.
        /// </summary>
        public static UWBlow Trap(int damage, int damageType)
        {
            return new UWBlow(damage, damageType, Nobody, UWBlowSource.Trap);
        }

        /// <summary>The Rune of Warding on a creature: type 4, nobody's (see Trap).</summary>
        public static UWBlow Ward(int damage)
        {
            return new UWBlow(damage, UWDamageTypes.Physical, Nobody, UWBlowSource.Ward);
        }

        /// <summary>The lava under a creature: plain fire, nobody's (see Trap).</summary>
        public static UWBlow Lava(int damage)
        {
            return new UWBlow(damage, UWDamageTypes.PlainFire, Nobody, UWBlowSource.Lava);
        }

        public override string ToString()
        {
            return Source + " " + Amount + " type " + DamageType + " by " + Attacker;
        }
    }

    /// <summary>What a blow strikes.</summary>
    public enum UWDamageTargetKind
    {
        Player,

        /// <summary>A creature, by its index in the level's master list.</summary>
        Creature,

        /// <summary>A door, a chest, a barrel - an object with hit points of its own.</summary>
        Object,

        /// <summary>A thing in flight, by its flight index (UWMobileWorld): the damage trap's strike
        /// on a thrown object that set it off.</summary>
        ThingInFlight
    }

    /// <summary>
    /// THE TARGET OF A BLOW. Engine-free it is a kind and an index or
    /// an object's data; a site that already holds the struck body hands it along in Body, so the
    /// world need not look it up again (and finds the very body the site found - a frame post
    /// belongs to its door, a creature's collider to its creature). Body is the engine's own and
    /// opaque here: the Unity world puts the UWDamageable there.
    /// </summary>
    public readonly struct UWDamageTarget
    {
        public static readonly UWDamageTarget ThePlayer = new UWDamageTarget(UWDamageTargetKind.Player, UWCritterBrain.PlayerIndex,
            null, null);

        public readonly UWDamageTargetKind Kind;

        /// <summary>A creature's index in the master list, a thing in flight's flight index; the
        /// player's index for the player; 0 for an object.</summary>
        public readonly int Index;

        /// <summary>The struck object's data, when known.</summary>
        public readonly UWObject? Object;

        /// <summary>The engine's own body of the target, when the site holds it; null otherwise.</summary>
        public readonly object? Body;

        private UWDamageTarget(UWDamageTargetKind kind, int index, UWObject? obj, object? body)
        {
            Kind = kind;
            Index = index;
            Object = obj;
            Body = body;
        }

        public static UWDamageTarget Creature(int index, object? body = null)
        {
            return new UWDamageTarget(UWDamageTargetKind.Creature, index, null, body);
        }

        public static UWDamageTarget ObjectOf(UWObject? obj, object? body = null)
        {
            return new UWDamageTarget(UWDamageTargetKind.Object, 0, obj, body);
        }

        public static UWDamageTarget InFlight(int flightIndex)
        {
            return new UWDamageTarget(UWDamageTargetKind.ThingInFlight, flightIndex, null, null);
        }

        public override string ToString()
        {
            return Kind == UWDamageTargetKind.Object ? "object" + (Object != null ? " " + Object.ID : "") : Kind + " " + Index;
        }
    }

    /// <summary>
    /// What a world offers the landing of a blow (UWBlowRouting): the bodies' own operations, each
    /// doing exactly what the sites did before - nothing decides here. The Unity world implements it
    /// over UWDamageable, UWCritter, UWCharacter and UWMissiles; the self-check's FakeWorld logs it.
    /// </summary>
    public interface IUWBlowBodies
    {
        /// <summary>The creature is there and takes blows: alive or dying, not removed by its death
        /// machine (UWCreatureActor.TakesBlows).</summary>
        bool CreatureTakesBlows(UWDamageTarget target);

        /// <summary>The hit points of a creature or an object take the damage (UWBody.ApplyDamage:
        /// resistances, quality class, a door's spike, the events); a creature takes
        /// the attacker with it (byte 0x12), an object keeps none.</summary>
        void DamageBody(UWDamageTarget target, int damage, int damageType, int attacker);

        /// <summary>The player takes the request through UWDamagePipeline.</summary>
        void DamagePlayer(UWDamageRequest request);

        /// <summary>damage_critter on the player (uw2 critter/AI.C:1493, G6 part 3): the blow's attacker, a mobile index,
        /// becomes the player object's last_hit - who put him in jail. Only called with one.</summary>
        void PlayerStruckBy(int attacker);

        /// <summary>The damage trap's strike on a thing in flight (UWMissiles.StrikeThing).</summary>
        void StrikeThingInFlight(int flightIndex, int damage, int damageType);
    }

    /// <summary>
    /// WHERE A BLOW LANDS, the one routine behind IUWWorldBlows.Damage:
    /// the player, a creature with the blow's attacker, an object, a thing in flight.
    /// Engine-free so the self-check runs it in a fake world.
    /// </summary>
    public sealed class UWBlowRouting
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.BlowRouting).</summary>
        public UWBlowRouting(UWGameSession session)
        {
            _session = session;
        }

        public void Land(IUWBlowBodies bodies, UWDamageTarget target, UWBlow blow)
        {
            if (bodies == null)
                return;

            // The combat log hears which blow the intake and the pipeline report while it lands.
            UWCombatLog? log = _session.CombatLog.Recording;

            if (log == null)
            {
                RouteToTarget(bodies, target, blow);

                return;
            }

            bool was = log.BeginLanding(target, blow, out UWDamageTarget previousTarget, out UWBlow previousBlow);

            try
            {
                RouteToTarget(bodies, target, blow);
            }
            finally
            {
                log.EndLanding(was, previousTarget, previousBlow);
            }
        }

        private static void RouteToTarget(IUWBlowBodies bodies, UWDamageTarget target, UWBlow blow)
        {
            switch (target.Kind)
            {
                case UWDamageTargetKind.Player:
                    // A known attacker first, as damage_critter writes last_hit before the hit points (who 0 changes nothing).
                    if (blow.Attacker > 0)
                        bodies.PlayerStruckBy(blow.Attacker);

                    bodies.DamagePlayer(blow.ForPlayer());

                    return;

                case UWDamageTargetKind.Creature:
                    // A request strikes the player only.
                    if (blow.StrikesPlayerOnly || !bodies.CreatureTakesBlows(target))
                        return;

                    bodies.DamageBody(target, blow.Amount, blow.DamageType, blow.Attacker);

                    return;

                case UWDamageTargetKind.Object:
                    if (!blow.StrikesPlayerOnly)
                        bodies.DamageBody(target, blow.Amount, blow.DamageType, blow.Attacker);

                    return;

                case UWDamageTargetKind.ThingInFlight:
                    if (!blow.StrikesPlayerOnly)
                        bodies.StrikeThingInFlight(target.Index, blow.Amount, blow.DamageType);

                    return;
            }
        }
    }
}
