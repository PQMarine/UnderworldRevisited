#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What a blow or a missile strikes - the three branches of frp_check and do_damage
    /// (UnderworldExhumed combat/COMBAT.C): a thing that is no creature, a creature, the player.</summary>
    public enum UWDefenderKind
    {
        /// <summary>A door, a chest, a barrel: no check, no armour (frp_check answers "hit" before
        /// any roll, do_damage subtracts armour only for creatures).</summary>
        Object,

        /// <summary>A creature: the check against its row's defence, the armour of the part from its
        /// row (a strong one's times 5 / 3).</summary>
        Creature,

        /// <summary>The player: the check less his protection of the part (cmbModTH); the armour of
        /// the part and the easy halving are the damage pipeline's (UWDamageRequest).</summary>
        Player
    }

    /// <summary>
    /// THE STRUCK BODY'S SIDE of one blow: what frp_check, do_damage and do_miss
    /// (UnderworldExhumed combat/COMBAT.C) ask of the defender. The creature (UWCritter),
    /// the player (UWPlayerDefender over the session's player) and a thing (UWAttackResolution.ObjectDefender)
    /// answer it; the self-check uses UWFixedDefender. The part is picked (pickloc,
    /// UWArmourProtection.PickBodyPart) before the check, as resolve_attack does it (a creature's
    /// blow in UWAttackResolution.CreatureBlow), and handed in.
    /// </summary>
    public interface IUWAttackDefender
    {
        UWDefenderKind DefenderKind { get; }

        /// <summary>The check value: a creature's row byte 0x12 (frp_check's cr->defence), the
        /// player's DefenceCheck (his row byte 0x12, PlayerStatusUpdate).</summary>
        int Defence { get; }

        /// <summary>cmbModTH[part]: the player's enchantment protection of the part, off the attack
        /// score; asked of the player only (frp_check: hitobj == 1).</summary>
        int ProtectionAt(int part);

        /// <summary>A creature's armour of the part: its row byte (part % 4), a byte of 0xFF falling
        /// back to byte 0, a strong one's times 5 / 3 (UWCritterCombat.GetCreatureArmour). Asked of a
        /// creature only; the player's armour is the damage pipeline's.</summary>
        int ArmourAt(int part);

        /// <summary>do_miss for the player as target: the piece in the slot of the part ((part + 1)
        /// &amp; 3) is there and is no leather. Asked of the player only.</summary>
        bool IsArmourMetalAt(int part);

        /// <summary>frp_check: a critical hit on the player wears the piece of the part
        /// (UWCritterCombat.GetCriticalEquipmentSlot) - between the critical's multiplier and the
        /// dice. Called for the player only.</summary>
        void OnCriticalHit(int part);
    }

    /// <summary>A defender whose answers are fixed: a thing (UWAttackResolution.ObjectDefender), and
    /// the self-check's stand-in for a creature or the player.</summary>
    public sealed class UWFixedDefender : IUWAttackDefender
    {
        private readonly UWDefenderKind _kind;
        private readonly int _defence;
        private readonly int _armour;
        private readonly int _protection;
        private readonly bool _armourMetal;

        /// <summary>How often OnCriticalHit was called, and with which part last.</summary>
        public int CriticalHits;

        public int LastCriticalPart = UWAttackResolution.NoPart;

        public UWFixedDefender(UWDefenderKind kind, int defence = 0, int armour = 0, int protection = 0,
            bool armourMetal = false)
        {
            _kind = kind;
            _defence = defence;
            _armour = armour;
            _protection = protection;
            _armourMetal = armourMetal;
        }

        public UWDefenderKind DefenderKind => _kind;

        public int Defence => _defence;

        public int ProtectionAt(int part) => _protection;

        public int ArmourAt(int part) => _armour;

        public bool IsArmourMetalAt(int part) => _armourMetal;

        public void OnCriticalHit(int part)
        {
            CriticalHits++;
            LastCriticalPart = part;
        }
    }

    /// <summary>
    /// THE ATTACKER'S SIDE of one blow, as the original fills its attack globals before do_attack
    /// (UnderworldExhumed combat/COMBAT.C): askill (Score), damage
    /// (BaseDamage, before the critical and the dice), power (Charge), hitangle (Flank), fromwho
    /// (Index), and for do_miss the kinds of the attacker's own row - its weapon kind and, for a
    /// creature as target, its armour kind (the original's slip, kept). critter_attack's poison byte
    /// rides along for the player as target.
    /// </summary>
    public readonly struct UWAttackerStats
    {
        /// <summary>A creature's index in the master list, or UWCritterBrain.PlayerIndex.</summary>
        public readonly int Index;

        public readonly int Score;

        public readonly int BaseDamage;

        /// <summary>The charge value the dice are scaled by over 128 (a creature's table value, the
        /// player's mapped charge; both within a byte).</summary>
        public readonly int Charge;

        /// <summary>0 face to face to 4 from behind (compute_hitangle), into the check and the damage.</summary>
        public readonly int Flank;

        /// <summary>The attacker's row's weapon kind (1 metal) for a blocked blow's sound.</summary>
        public readonly int WeaponKind;

        /// <summary>The attacker's row's armour kind is metal - do_miss takes it for a creature as
        /// target.</summary>
        public readonly bool RowArmourMetal;

        /// <summary>critter_attack's poison: the row's byte 0x0F; 0 for none and for the player.</summary>
        public readonly int PoisonByte;

        public UWAttackerStats(int index, int score, int baseDamage, int charge, int flank, int weaponKind,
            bool rowArmourMetal, int poisonByte = 0)
        {
            Index = index;
            Score = score;
            BaseDamage = baseDamage;
            Charge = charge;
            Flank = flank;
            WeaponKind = weaponKind;
            RowArmourMetal = rowArmourMetal;
            PoisonByte = poisonByte;
        }

        public bool IsPlayer => Index == UWCritterBrain.PlayerIndex;

        /// <summary>A creature without table data: score 0 and damage 3, as the host had it.</summary>
        public const int NoRowDamage = 3;

        public override string ToString()
        {
            return "attacker " + Index + " score " + Score + " damage " + BaseDamage + " charge " + Charge + " flank " + Flank;
        }
    }

    /// <summary>What became of one blow or missile hit (UWAttackResolution).</summary>
    public readonly struct UWAttackOutcome
    {
        /// <summary>The check: Success for a thing and for a missile, which roll none.</summary>
        public readonly UWSkillCheck.ResultEnum Result;

        public readonly UWDefenderKind DefenderKind;

        /// <summary>The part the caller picked, or UWAttackResolution.NoPart.</summary>
        public readonly int Part;

        /// <summary>The damage after the dice, the charge and the flank - before the armour (ddone at
        /// the hit sound); 0 on a miss.</summary>
        public readonly int Rolled;

        /// <summary>What lands: a creature's after its armour, a thing's as rolled, the player's as
        /// rolled (his armour and the halving are the pipeline's); 0 on a miss.</summary>
        public readonly int Damage;

        /// <summary>do_miss's 7 or 8 for a blocked blow, UWAttackResolution.NoSound otherwise.</summary>
        public readonly int BlockedSound;

        /// <summary>Who struck: a creature's index or UWCritterBrain.PlayerIndex.</summary>
        public readonly int Attacker;

        /// <summary>A missile's hit (missile_thwack), with the missile's damage type.</summary>
        public readonly bool IsMissile;

        public readonly int DamageType;

        /// <summary>For the player as defender: the request the damage pipeline takes - a blow's,
        /// a miss's or a missile's; default for any other defender.</summary>
        public readonly UWDamageRequest PlayerRequest;

        public UWAttackOutcome(UWSkillCheck.ResultEnum result, UWDefenderKind kind, int part, int rolled, int damage,
            int blockedSound, int attacker, bool missile, int damageType, UWDamageRequest request)
        {
            Result = result;
            DefenderKind = kind;
            Part = part;
            Rolled = rolled;
            Damage = damage;
            BlockedSound = blockedSound;
            Attacker = attacker;
            IsMissile = missile;
            DamageType = damageType;
            PlayerRequest = request;
        }

        public bool Hit => UWSkillCheck.IsSuccess(Result);

        public bool Critical => Result == UWSkillCheck.ResultEnum.CriticalSuccess;

        /// <summary>The hit sound's volume: four times the damage BEFORE the armour (do_damage plays
        /// effect 3 or 4 with ddone &lt;&lt; 2 before it subtracts the armour, so an absorbed blow
        /// is still heard).</summary>
        public int HitVolume => UWAttackResolution.HitVolume(Rolled);

        /// <summary>do_damage returns before the blood or the flash, and the player's eyes, when
        /// nothing is left after the armour.</summary>
        public bool LeavesTrace => Damage > 0;

        /// <summary>
        /// THE BLOW AS IT LANDS through IUWWorldBlows.Damage: the player's request whole
        /// (UWBlow.ToPlayer), a missile's hit charged to its launcher (UWBlow.Missile), the player's
        /// blow (UWBlow.PlayerBlow) or a creature's (UWBlow.CreatureBlow) - with 0 on a miss, so the
        /// struck creature still records the attacker (do_attack hands damage_item 0).
        /// </summary>
        public UWBlow Blow
        {
            get
            {
                if (DefenderKind == UWDefenderKind.Player)
                    return UWBlow.ToPlayer(PlayerRequest, Attacker);

                if (IsMissile)
                    return UWBlow.Missile(Damage, DamageType, Attacker);

                return Attacker == UWCritterBrain.PlayerIndex ? UWBlow.PlayerBlow(Damage) : UWBlow.CreatureBlow(Damage, Attacker);
            }
        }

        public override string ToString()
        {
            return Result + " part " + Part + " rolled " + Rolled + " damage " + Damage
                + (BlockedSound != UWAttackResolution.NoSound ? " blocked " + BlockedSound : "");
        }
    }

    /// <summary>
    /// ONE BLOW, WHOEVER STRIKES WHOM: what the original computes in common for a creature's blow
    /// (critter_attack -> do_attack), the player's melee (DoPlayerWeapon -> do_attack) and a missile
    /// on the player (missile_thwack -> do_damage), UnderworldExhumed combat/COMBAT.C:
    ///
    ///   do_attack      the same side is spared (SparesSameSide)
    ///   frp_check      a thing is always hit, without a roll; else the score less the player's
    ///                  protection of the part plus the flank against the defence (Check);
    ///                  a critical multiplies the base 1 or 2 times and wears the player's piece
    ///   do_damage      the dice over max(2, base), times the charge over 128, plus the flank;
    ///                  the hit volume from that; a creature's armour of the part (Land)
    ///   do_miss        a blocked blow sounds 7 for a metal weapon on metal, else 8 (BlockedSound)
    ///   missile_thwack the missile's base through do_damage's dice at the hit, no check (Missile)
    ///   critter_attack the poison after a hit on the player (PoisonNibble)
    ///
    /// THE ORDER OF THE DRAWS follows the original's: the part before the check for every blow
    /// (CreatureBlow; the player's blow picks it before ResolveMelee), the player's weapon worn
    /// between the check and the dice (PlayerBlow).
    ///
    /// WHAT STAYS WITH THE CALLERS: finding the defender and its heights, the sounds, the
    /// pictures, the eyes and the wear of the player's weapon. The player's armour, the easy halving
    /// and the shake stay UWDamagePipeline's (the outcome hands it the request), the landing
    /// IUWWorldBlows.Damage's (UWAttackOutcome.Blow). The numbers themselves stay UWCritterCombat's and
    /// UWCombat's.
    /// </summary>
    public sealed class UWAttackResolution
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.AttackResolution).</summary>
        public UWAttackResolution(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// A creature's blow (critter_attack, COMBAT.C; NPCExecuteAttack labels 1629-1679): the
        /// table's to-hit and damage bytes of attack i, half the signed byte 0x11 and a fifth of byte
        /// 5; a strong individual adds 7 + RNG(6) to the score, then 4 + RNG(12) to the damage (the
        /// two draws in that order). Without a row: score 0, damage 3, no draw.
        /// </summary>
        public UWAttackerStats CreatureAttacker(UWObjectClassProperties.Critter row, bool hasRow, int attack, bool strong,
            int index, int charge, int flank)
        {
            int score = 0;
            int damage = UWAttackerStats.NoRowDamage;

            if (hasRow)
            {
                score = UWCritterCombat.GetAttackScore(row, attack);
                damage = UWCritterCombat.GetAttackDamage(row, attack);

                if (strong)
                {
                    score += _session.CritterCombat.GetStrongScoreBonus();
                    damage += _session.CritterCombat.GetStrongDamageBonus();
                }
            }

            return new UWAttackerStats(index, score, damage, charge, flank, row.WeaponKind,
                row.ArmourKind == UWCritterCombat.MetalKind, hasRow ? row.PoisonDamage : 0);
        }

        /// <summary>No part picked: a thing, or a creature's blow before its part is known.</summary>
        public const int NoPart = UWDamageRequest.NoBodyPart;

        /// <summary>No blocked sound: the blow hit.</summary>
        public const int NoSound = -1;

        /// <summary>Every thing that is no creature: no check, no armour, no wear.</summary>
        public static readonly IUWAttackDefender ObjectDefender = new UWFixedDefender(UWDefenderKind.Object);

        /// <summary>
        /// do_attack: a creature does not strike a creature of its own side - a creature attacker, a
        /// creature defender, the same ally bit. The blow is dropped: no damage_item, no sound. The
        /// player strikes anyone, and anyone strikes the player.
        /// </summary>
        public static bool SparesSameSide(bool attackerIsPlayer, UWDefenderKind defender, bool attackerAlly, bool defenderAlly)
        {
            return !attackerIsPlayer && defender == UWDefenderKind.Creature && attackerAlly == defenderAlly;
        }

        /// <summary>
        /// frp_check's roll: a thing is hit without one; otherwise the score less the player's
        /// protection of the part (cmbModTH, the player as target only) plus the flank against the
        /// defence plus RNG(31), banded by UWSkillCheck (UWCritterCombat.ResolveHit). One draw, none
        /// for a thing. A creature's protection is never asked, so its part may still be NoPart.
        /// </summary>
        public UWSkillCheck.ResultEnum Check(in UWAttackerStats attacker, IUWAttackDefender? defender, int part)
        {
            if (defender == null || defender.DefenderKind == UWDefenderKind.Object)
                return UWSkillCheck.ResultEnum.Success;

            int protection = defender.DefenderKind == UWDefenderKind.Player ? defender.ProtectionAt(part) : 0;
            int defence = defender.Defence;
            UWSkillCheck.ResultEnum result = _session.CritterCombat.ResolveHit(attacker.Score, attacker.Flank, protection, defence,
                out int roll);

            // The combat log keeps the numbers of the check; it reads nothing the check did not.
            _session.CombatLog.Recording?.NoteCheck(roll, attacker.Score + attacker.Flank, defence, protection);

            LastCritical = result == UWSkillCheck.ResultEnum.CriticalSuccess;

            return result;
        }

        /// <summary>
        /// THE ORIGINAL'S CRITICAL FLAG (frp_check's criti, UnderworldExhumed uw2 combat/COMBAT.C:327): every roll against a
        /// creature or the player sets it, by anyone; a blow at a thing has no roll and returns before the reset, so the flag
        /// keeps the last roll's value; a missile's hit clears it (missile_thwack).
        /// The second game's special weapons ask it after a hit (player_attack), so power 5 opens a struck door only when it
        /// happens to be set - no weapon of the shipped game has power 5.
        /// </summary>
        public bool LastCritical
        {
            get => _session.Program.LastCritical;
            private set => _session.Program.LastCritical = value;
        }

        /// <summary>
        /// What follows the check, in its order: a miss gives the blocked sound and nothing else (no
        /// draw); a hit on a critical multiplies the base by GetCriticalMultiplier (one draw) and,
        /// for the player as target, wears the piece of the part (the defender's OnCriticalHit, its
        /// own draws); then the dice (UWCritterCombat.RollDamage, minimum 2) times the charge plus the
        /// flank (ScaleByCharge); then a creature's armour of the part. A thing takes the roll whole,
        /// the player the request of a creature's blow (UWDamagePipeline.CreatureBlow, the red flash on
        /// a critical) or of its miss (CreatureMiss).
        ///
        /// Split from Check for the player's blow, whose weapon wears in frp_check between the two
        /// (PlayerBlow). The creature's blow on another creature picks the part before the check, as
        /// the original does (CreatureBlow).
        /// </summary>
        public UWAttackOutcome Land(in UWAttackerStats attacker, IUWAttackDefender? defender, int part,
            UWSkillCheck.ResultEnum result)
        {
            return LandAndLog(attacker, defender, part, result, -1);
        }

        /// <summary>Land with the struck thing's object id (the player's blow knows it), for the combat log's line: the
        /// outcome as Land's, then the log takes it.</summary>
        private UWAttackOutcome LandAndLog(in UWAttackerStats attacker, IUWAttackDefender? defender, int part,
            UWSkillCheck.ResultEnum result, int targetObjectId)
        {
            UWAttackOutcome outcome = Outcome(attacker, defender, part, result);

            _session.CombatLog.Recording?.Attack(attacker.Index, defender, targetObjectId, outcome);

            return outcome;
        }

        private UWAttackOutcome Outcome(in UWAttackerStats attacker, IUWAttackDefender? defender, int part,
            UWSkillCheck.ResultEnum result)
        {
            UWDefenderKind kind = defender != null ? defender.DefenderKind : UWDefenderKind.Object;

            if (!UWSkillCheck.IsSuccess(result))
                return new UWAttackOutcome(result, kind, part, 0, 0, BlockedSound(attacker, defender, part),
                    attacker.Index, false, UWDamageTypes.Physical,
                    kind == UWDefenderKind.Player ? UWDamageRequest.CreatureMiss() : default);

            int baseDamage = attacker.BaseDamage;
            bool critical = result == UWSkillCheck.ResultEnum.CriticalSuccess;

            // A critical hit multiplies the base value before rolling. The
            // factor is 1 or 2 - (48 + (RNG & 31)) divided by 32 (the critical branch of the
            // attack results), so in half the cases
            // double damage and otherwise no bonus at all.
            //
            // BEFORE THE MINIMUM: do_damage raises the damage to 2 only after the multiplier
            // (UnderworldExhumed COMBAT.C), so a base of 0 or 1 is multiplied as it is.
            if (critical)
            {
                baseDamage *= _session.CritterCombat.GetCriticalMultiplier();

                if (kind == UWDefenderKind.Player)
                    defender?.OnCriticalHit(part);
            }

            // The FLANKING BONUS is added before the armour (AttackerAppliesFinalDamage_seg022_8A5):
            // ExecuteAttack computes it for every melee blow, the player's too; a
            // missile has none.
            int rolled = UWCritterCombat.ScaleByCharge(_session.CritterCombat.RollDamage(baseDamage), attacker.Charge, attacker.Flank);
            int damage = defender != null && kind == UWDefenderKind.Creature
                ? UWCritterCombat.SubtractArmour(rolled, defender.ArmourAt(part))
                : rolled;

            return new UWAttackOutcome(result, kind, part, rolled, damage, NoSound, attacker.Index, false,
                UWDamageTypes.Physical,
                kind == UWDefenderKind.Player ? _session.DamagePipeline.CreatureBlow(rolled, part, critical) : default);
        }

        /// <summary>do_attack after the target and the part are found: frp_check, then do_damage or
        /// do_miss (Check, then Land).</summary>
        public UWAttackOutcome Resolve(in UWAttackerStats attacker, IUWAttackDefender? defender, int part)
        {
            return Land(attacker, defender, part, Check(attacker, defender, part));
        }

        /// <summary>Resolve on a thing whose object id is known (a creature's blow on a door or a barrel), so the combat
        /// log names it; the outcome is Resolve's.</summary>
        public UWAttackOutcome Resolve(in UWAttackerStats attacker, IUWAttackDefender? defender, int part,
            int targetObjectId)
        {
            return LandAndLog(attacker, defender, part, Check(attacker, defender, part), targetObjectId);
        }

        /// <summary>
        /// THE PLAYER'S BLOW with frp_check's wear of his weapon at its place: the check, then the wear
        /// (WearsPlayersWeapon; wearWeapon rolls the dice it is handed and wears the weapon), then
        /// the critical's multiplier and do_damage's dice (Land) - a worn weapon's blow is a door's,
        /// which has no critical, or a bad miss, which has neither. frp_check (UnderworldExhumed
        /// combat/COMBAT.C:282) wears the weapon before do_attack reaches do_damage (COMBAT.C:505).
        /// </summary>
        public UWAttackOutcome PlayerBlow(in UWAttackerStats attacker, IUWAttackDefender? defender, int part,
            int targetObjectId, bool targetWearsWeapon, System.Action<int, int>? wearWeapon)
        {
            UWSkillCheck.ResultEnum result = Check(attacker, defender, part);
            UWDefenderKind kind = defender != null ? defender.DefenderKind : UWDefenderKind.Object;

            if (wearWeapon != null
                && WearsPlayersWeapon(kind, targetObjectId, result, targetWearsWeapon, out int diceCount, out int diceRange))
                wearWeapon(diceCount, diceRange);

            return LandAndLog(attacker, defender, part, result, targetObjectId);
        }

        /// <summary>
        /// frp_check's wear of the player's weapon (UnderworldExhumed combat/COMBAT.C:292 and 316):
        /// a blow at a door wears it on the roll rand() * 12 / 0x8000 below twice the door's id
        /// &amp; 7 (UWEquipmentWear.WearsWeaponOnDoor: one draw for a door, none for another thing),
        /// by 2d4; a bad miss against a creature that does not spare weapons (row byte 0x0A bit 0,
        /// UWEquipmentWear.WearsWeaponOnCriticalFailure) by 2d3.
        /// </summary>
        public bool WearsPlayersWeapon(UWDefenderKind kind, int targetObjectId, UWSkillCheck.ResultEnum result,
            bool creatureWearsIt, out int diceCount, out int diceRange)
        {
            diceCount = 0;
            diceRange = 0;

            if (kind == UWDefenderKind.Object)
            {
                if (!_session.EquipmentWear.WearsWeaponOnDoor(targetObjectId))
                    return false;

                diceCount = UWEquipmentWear.DoorDiceCount;
                diceRange = UWEquipmentWear.DoorDiceRange;

                return true;
            }

            if (kind != UWDefenderKind.Creature || result != UWSkillCheck.ResultEnum.CriticalFailure || !creatureWearsIt)
                return false;

            diceCount = UWEquipmentWear.CriticalFailureDiceCount;
            diceRange = UWEquipmentWear.CriticalFailureDiceRange;

            return true;
        }

        /// <summary>
        /// A CREATURE'S BLOW ON A BODY - the player or another creature - with its draws in the
        /// original's order: the ninth of the attacker's height the blow comes from (rand() % 9, handed to
        /// critter_attack as the swing, UnderworldExhumed critter/AI.C:1155; drawn by the brain and
        /// handed in as ninth - the same ninth places the probe that found the defender), the strong
        /// creature's bonus to the score and the
        /// damage (critter_attack, combat/COMBAT.C:802; CreatureAttacker), the part from the
        /// probe's heights against the defender's (resolve_attack -> pickloc, COMBAT.C:260), and only
        /// then frp_check and do_damage or do_miss (do_attack, COMBAT.C:501-505; Resolve).
        ///
        /// A thing is not struck through here: ours draws neither the
        /// ninth nor a part for it.
        /// </summary>
        /// <param name="ownFeet">The attacker's z and COMOBJ height, for the blow's probe.</param>
        /// <param name="defenderFeet">The defender's z and top (its z plus its height), for pickloc.</param>
        public UWAttackOutcome CreatureBlow(UWObjectClassProperties.Critter row, bool hasRow, int attack,
            bool strong, int index, int charge, int flank, int ownFeet, int ownHeight, int ninth,
            IUWAttackDefender? defender, int defenderFeet, int defenderTop, out UWAttackerStats attacker)
        {
            UWCritterCombat.GetBlowProbe(ownFeet, ownHeight, ninth, UWCritterCombat.CritterBlowReach, out int probeBottom,
                out int probeTop);

            attacker = CreatureAttacker(row, hasRow, attack, strong, index, charge, flank);

            int part = _session.ArmourProtection.PickBodyPart(defenderFeet, defenderTop, probeBottom, probeTop);

            return Resolve(attacker, defender, part);
        }

        /// <summary>
        /// do_miss's blocked blow (UWCritterCombat.GetBlockedSound): the attacker's row's weapon kind
        /// against, for the player as target, the piece he wears on the part, for a creature as target
        /// the ATTACKER's row's armour kind (the original's slip, kept). A thing is never missed.
        /// </summary>
        public int BlockedSound(in UWAttackerStats attacker, IUWAttackDefender? defender, int part)
        {
            UWDefenderKind kind = defender != null ? defender.DefenderKind : UWDefenderKind.Object;

            if (kind == UWDefenderKind.Object)
                return NoSound;

            bool armourMetal = defender != null && kind == UWDefenderKind.Player ? defender.IsArmourMetalAt(part) : attacker.RowArmourMetal;

            return _session.Game.Combat.BlockedSound(attacker.WeaponKind, armourMetal);
        }

        /// <summary>A flight that carries no damage of its own - the quake's boulder, a thing knocked
        /// loose, a throw of what is no missile: its hit lands 0 and rolls no dice.</summary>
        public const int NoMissileDamage = -1;

        /// <summary>
        /// missile_thwack -> do_damage: a missile's hit with no check, its damage ROLLED AT THE HIT
        /// from the base the launch computed (baseDamage: the missile table's damage, the player's
        /// ammunition scaled by his Missile skill) - do_damage's dice with missile_thwack's power 0x80
        /// and no angle (RollMissile). A creature takes it less the armour of the part (the same byte
        /// for the missile's part + 4); the player the missile's request (UWDamageRequest.Missile:
        /// the armour, the halving, the shake (every missile's) and the music by owner, the missile's
        /// last_hit - see UWMissileHitRules.MusicFor); a thing the damage whole.
        /// Every missile's hit goes through here: on the player, on a creature
        /// (UWMissiles.StrikeCreature, whose part - picked once, as missile_thwack picks it at
        /// UnderworldExhumed combat/COMBAT.C:772 - also places the blood) and on a thing. The part
        /// is picked before the dice, as pickloc comes before do_damage (COMBAT.C:772-779).
        /// </summary>
        public UWAttackOutcome Missile(int baseDamage, int damageType, int attacker, IUWAttackDefender? defender,
            int part, int owner, int targetObjectId = -1)
        {
            // missile_thwack clears the critical flag (LastCritical).
            LastCritical = false;

            UWDefenderKind kind = defender != null ? defender.DefenderKind : UWDefenderKind.Object;
            int rolled = RollMissile(baseDamage);
            int damage = defender != null && kind == UWDefenderKind.Creature
                ? UWCritterCombat.SubtractArmour(rolled, defender.ArmourAt(part))
                : rolled;

            UWAttackOutcome outcome = new UWAttackOutcome(UWSkillCheck.ResultEnum.Success, kind, part, rolled, damage,
                NoSound, attacker, true, damageType,
                kind == UWDefenderKind.Player
                    ? UWDamageRequest.Missile(rolled, damageType, part, owner)
                    : default);

            _session.CombatLog.Recording?.Attack(attacker, defender, targetObjectId, outcome);

            return outcome;
        }

        /// <summary>
        /// A MISSILE'S DICE AT ITS HIT: missile_newhit hands missile_thwack the table's damage
        /// (UnderworldExhumed motion/OBJPHYS.C:131), and do_damage rolls it (combat/COMBAT.C:346-356)
        /// with the power 0x80 missile_thwack sets - UWCritterCombat.RollMissileDamage. The launch
        /// (the player's shot, throw and spell, a creature's missile, a
        /// trap's bolt) rolls no damage dice; the flight carries the base (the player's ammunition only draws its
        /// Missile skill check there, UWPlayerAttack.GetMissileBaseDamage). NoMissileDamage rolls no dice and its hit lands 0.
        /// </summary>
        public int RollMissile(int baseDamage)
        {
            return baseDamage < 0 ? 0 : _session.CritterCombat.RollMissileDamage(baseDamage);
        }

        /// <summary>The hit sound's volume from the damage before the armour (do_damage: ddone &lt;&lt; 2).</summary>
        public static int HitVolume(int rolled)
        {
            return rolled << 2;
        }

        /// <summary>
        /// critter_attack's tail: after a HIT on the player (even one the armour swallowed) by an
        /// attacker with a poison byte above his present poison, and unless a Poison Resistance rules
        /// it out (UWCritterCombat.ShouldPoison), his poison becomes the byte's low nibble. -1 for
        /// none. Asked after the damage has landed, as ours always did.
        /// </summary>
        public int PoisonNibble(in UWAttackerStats attacker, in UWAttackOutcome outcome, int currentNibble,
            int damageTypeProof)
        {
            if (!outcome.Hit || outcome.IsMissile || outcome.DefenderKind != UWDefenderKind.Player)
                return -1;

            // Past the armour, as the game has it (IUWCombatVariant; the first game asks no armour).
            if (!_session.Game.Combat.PoisonGetsThrough(_session, attacker, outcome))
                return -1;

            if (!_session.CritterCombat.ShouldPoison(currentNibble, attacker.PoisonByte, damageTypeProof))
                return -1;

            return UWCritterCombat.GetPoisonNibble(attacker.PoisonByte);
        }
    }
}
