#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>Where damage to the player comes from - one per site that lowers his hit points.</summary>
    public enum UWDamageSource
    {
        /// <summary>A creature's blow (UWCreatureMelee.StrikePlayer), or its miss.</summary>
        CreatureBlow,

        /// <summary>A missile striking the player (UWMissiles): a creature's, a trap's or his
        /// own rebounding one.</summary>
        Missile,

        /// <summary>A blast on his tile (UWTileBlastRules): a fireball, Flame Wind, Sheet Lightning.</summary>
        Blast,

        /// <summary>Standing on lava (UWPlayerTerrain).</summary>
        Lava,

        /// <summary>Sinking while swimming (the swim check on the player tick).</summary>
        Drowning,

        /// <summary>A hard landing (the motion core's impact).</summary>
        Fall,

        /// <summary>A damage trap (UWTrapRules, whack_thing).</summary>
        Trap,

        /// <summary>Water or lava under whoever passed out drunk (UWSleepRules).</summary>
        SleepSurface,

        /// <summary>The damage trap in a poisoned potion's chain (UWItemUse).</summary>
        PotionTrap,

        /// <summary>The leeches' bite (UWItemUse).</summary>
        Leeches,

        /// <summary>The whole poison at once in a night (UWSleepRules).</summary>
        SleepPoison,

        /// <summary>A night on an empty stomach (UWSleepRules).</summary>
        Starvation,

        /// <summary>The poison's bout on the minute tick (UWPlayerVitals).</summary>
        PoisonTick,

        /// <summary>A worn cursed item on the status pass, Bronus' book, the cursed item taken
        /// into the hand (class 9).</summary>
        Curse,

        /// <summary>A backfired spell.</summary>
        Backfire,

        /// <summary>The Ethereal Void's drain (UWVoidRules).</summary>
        VoidDrain,

        /// <summary>A level change that finds no room anywhere.</summary>
        ArrivalNowhere,

        /// <summary>A blow of IUWWorldBlows.Damage that came without a request (UWBlowRouting): plain
        /// typed damage, as the player end took every such blow before.</summary>
        Other
    }

    /// <summary>Who the combat music hears a damage from (damage_critter, UnderworldExhumed
    /// critter/AI.C:1458-1515, with who the attacker's index or a missile's last_hit): nobody (who
    /// 0, a trap's missile), a creature (who above 1: MUSIC_DANGER or MUSIC_COMBAT for the player)
    /// or the player himself (who 1: MUSIC_FOE_HURT or MUSIC_COMBAT; his own missile).</summary>
    public enum UWDamageMusic
    {
        None,

        Creature,

        Player
    }

    /// <summary>How a request takes the hit points: damage_item's hit, the backfire, the drain of the Void,
    /// and the miss that only tells the music.</summary>
    public enum UWDamageRule
    {
        /// <summary>damage_item (UnderworldExhumed combat/DAMAGE.C): the resistance of the type
        /// (check_res against the player's proof), recorded for F1 and counted for the dragons, and
        /// it can kill.</summary>
        Hit,

        /// <summary>backfire (SPELLS.C): the amount is a number of eight-sided dice; at three hit
        /// points or fewer nothing happens, otherwise at least three remain. No resistance;
        /// recorded, not counted.</summary>
        Backfire,

        /// <summary>The Void sets the hit points directly: no resistance, not recorded, not
        /// counted, never below zero.</summary>
        Drain,

        /// <summary>Nothing lands - a creature's miss, which still tells the combat music (do_attack
        /// hands the player damage_item with 0, COMBAT.C).</summary>
        Miss
    }

    /// <summary>
    /// ONE DAMAGE TO THE PLAYER, as a site hands it to UWDamagePipeline. The factories below ARE the table of the
    /// sites: each site's type, armour, halving, resistance, flash and music in one place; only the sounds
    /// stay with the sites (they come before the armour, from the site's own numbers).
    ///
    /// Formulas that differ stay different: the blow and the missile take the
    /// armour and the halving, the curse and the leeches roll dice with their floor, the Void
    /// drains, everything else is plain damage of its type.
    /// </summary>
    public readonly struct UWDamageRequest
    {
        /// <summary>No flash.</summary>
        public const int NoFlash = -1;

        /// <summary>No body part: no armour to subtract.</summary>
        public const int NoBodyPart = -1;

        /// <summary>The proof the vitals' host reports at the moment of the damage.</summary>
        public const int HostProof = -1;

        /// <summary>The red flash of a creature's critical hit (UWCritterCombat.CriticalFlashColour,
        /// label A3D) and its length, as short as the curse's.</summary>
        public const int CriticalFlashColour = UWCritterCombat.CriticalFlashColour;

        public const float CriticalFlashSeconds = 0.1f;

        /// <summary>The flash of a backfire for the player (fill_FB(0xA8), SPELLS.C backfire); the
        /// reference uses 0x30 for uw2.</summary>
        public const int CurseFlashColour = 0xA8;

        public const float CurseFlashSeconds = 0.1f;

        /// <summary>Colour of the flash when the leeches bite - 0xA8 in uw1 (the reference:
        /// leech.use), the backfire's; a little longer than the curse's.</summary>
        public const float LeechFlashSeconds = 0.2f;

        /// <summary>Drowning flashes blue (fill_FB(0xC6), PLAYTIME.C sink_sink_sink).</summary>
        public const int DrownFlashColour = 0xC6;

        public const float DrownFlashSeconds = 0.1f;

        /// <summary>backfire(ThePlayer, 2): the leeches bite with two eight-sided dice (USEITEMS.C
        /// UseMagic).</summary>
        public const int LeechDice = 2;

        /// <summary>Hit points, or under UWDamageRule.Backfire the number of dice; for a blow or a
        /// missile the damage BEFORE the armour.</summary>
        public readonly int Amount;

        /// <summary>A UWDamageTypes value: what the player's proof is tested against.</summary>
        public readonly int Type;

        public readonly UWDamageSource Source;

        public readonly UWDamageRule Rule;

        /// <summary>The body part hit (UWArmourProtection.PickBodyPart), NoBodyPart without one.</summary>
        public readonly int BodyPart;

        /// <summary>The armour of BodyPart comes off first (do_damage, COMBAT.C).</summary>
        public readonly bool SubtractArmour;

        /// <summary>The easy difficulty halves what the armour left (do_damage: player->easy).</summary>
        public readonly bool HalveOnEasy;

        /// <summary>The view shakes, from the damage after the armour and before the halving
        /// (do_damage's set_effect).</summary>
        public readonly bool Shakes;

        /// <summary>Who the combat music hears it from (damage_critter, critter/AI.C) - hit or not:
        /// nobody, a creature (MUSIC_DANGER or MUSIC_COMBAT) or the player himself (MUSIC_FOE_HURT or
        /// MUSIC_COMBAT; his own missile).</summary>
        public readonly UWDamageMusic Music;

        /// <summary>The combat music hears of it at all.</summary>
        public bool TellsMusic => Music != UWDamageMusic.None;

        /// <summary>The palette colour the view window flashes when the damage lands, or NoFlash.</summary>
        public readonly int FlashColour;

        public readonly float FlashSeconds;

        /// <summary>The proof to test the type against, or HostProof for the host's at the moment.</summary>
        public readonly int Proof;

        internal UWDamageRequest(int amount, int type, UWDamageSource source, UWDamageRule rule,
            int bodyPart = NoBodyPart, bool subtractArmour = false, bool halveOnEasy = false, bool shakes = false,
            UWDamageMusic music = UWDamageMusic.None, int flashColour = NoFlash, float flashSeconds = 0f, int proof = HostProof)
        {
            Amount = amount;
            Type = type;
            Source = source;
            Rule = rule;
            BodyPart = bodyPart;
            SubtractArmour = subtractArmour;
            HalveOnEasy = halveOnEasy;
            Shakes = shakes;
            Music = music;
            FlashColour = flashColour;
            FlashSeconds = flashSeconds;
            Proof = proof;
        }

        /// <summary>The same request tested against proof instead of the host's.</summary>
        public UWDamageRequest WithProof(int proof)
        {
            return new UWDamageRequest(Amount, Type, Source, Rule, BodyPart, SubtractArmour, HalveOnEasy, Shakes,
                Music, FlashColour, FlashSeconds, proof);
        }

        // ------------------------------------------------- The sites

        /// <summary>A creature's blow that missed: nothing lands, the combat music still hears of
        /// it (do_attack hands the player damage_item with 0, COMBAT.C).</summary>
        public static UWDamageRequest CreatureMiss()
        {
            return new UWDamageRequest(0, UWDamageTypes.Physical, UWDamageSource.CreatureBlow, UWDamageRule.Miss,
                music: UWDamageMusic.Creature);
        }

        /// <summary>
        /// EVERY MISSILE HIT ON THE PLAYER goes missile_newhit -> missile_thwack -> do_damage
        /// (UnderworldExhumed motion/OBJPHYS.C, combat/COMBAT.C): the armour of the part hit comes
        /// off (the player is Creature[63] there) and the easy difficulty halves what is left,
        /// whoever fired it and whatever its type - a mage's fireball or lightning bolt hits an easy player
        /// halved, and the player's own rebounding missile takes armour and halving too. The shake's level is
        /// taken before the easy halving. damage is the missile's damage before the armour.
        /// The combat music hears of it by the missile's owner, owner (its last_hit byte:
        /// UWMissileHitRules.MusicFor - a creature's, the player's own, or none for a trap's). The two hit
        /// sounds stay at the site.
        /// EVERY MISSILE SHAKES THE VIEW: missile_thwack sets fromwho to the missile's
        /// last_hit - 0 for a trap's, never -1 (UnderworldExhumed combat/COMBAT.C:761-780) - and
        /// do_damage skips the shake only for fromwho -1 (COMBAT.C:382-389; -1 is clear_fight_state's,
        /// COMBAT.C:627-637), so a trap's missile shakes as a creature's and the player's own do.
        /// </summary>
        public static UWDamageRequest Missile(int damage, int type, int bodyPart, int owner)
        {
            return new UWDamageRequest(damage, type, UWDamageSource.Missile, UWDamageRule.Hit, bodyPart, true, true,
                true, UWMissileHitRules.MusicFor(owner));
        }

        /// <summary>A blast on the player's tile: its dice already rolled, its type; no armour, no
        /// halving, no shake (UWTileBlastRules).</summary>
        public static UWDamageRequest Blast(int damage, int type)
        {
            return new UWDamageRequest(damage, type, UWDamageSource.Blast, UWDamageRule.Hit);
        }

        /// <summary>Lava under the feet: plain fire (damage_item(ThePlayer, ..., 1, DMG_FIRE),
        /// PLAYMOVE.C parse_effect), so Flameproof wards it off; the dragon skin boots keep the
        /// roll from coming at all (UWPlayerTerrainRules).</summary>
        public static UWDamageRequest Lava(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.PlainFire, UWDamageSource.Lava, UWDamageRule.Hit);
        }

        /// <summary>Drowning: untyped, with the blue flash (PLAYTIME.C sink_sink_sink: fill_FB(0xC6),
        /// then damage_item with type 0).</summary>
        public static UWDamageRequest Drowning(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.None, UWDamageSource.Drowning, UWDamageRule.Hit,
                flashColour: DrownFlashColour, flashSeconds: DrownFlashSeconds);
        }

        /// <summary>
        /// A hard landing: the value after the Acrobat check (the impact block of ApplyPlayerMotion).
        /// Typed as a blow, as ours always had it; the original hands damage_item type 0 there
        /// (PHYSICS.C), which is the same for the player - his proof never has the blow's bit 4
        /// (PLAYDATA.C damage_protection_flags).
        /// </summary>
        public static UWDamageRequest Fall(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.Physical, UWDamageSource.Fall, UWDamageRule.Hit);
        }

        /// <summary>
        /// A damage trap: type 4 on the player as on everything else (WORLDEV.C whack_thing hands
        /// damage_item the type 4 whoever the target is); the same for the player, whose proof never has bit 4.
        /// </summary>
        public static UWDamageRequest Trap(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.Physical, UWDamageSource.Trap, UWDamageRule.Hit);
        }

        /// <summary>
        /// Water or lava under whoever passed out drunk: untyped (SKILLS.C drop_drunk_player hands
        /// damage_item 0xFF with type 0), so neither Flameproof nor the dragon skin boots help.
        /// </summary>
        public static UWDamageRequest SleepSurface(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.None, UWDamageSource.SleepSurface, UWDamageRule.Hit);
        }

        /// <summary>The damage trap in a poisoned potion's chain: untyped (UWItemUse).</summary>
        public static UWDamageRequest PotionTrap(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.None, UWDamageSource.PotionTrap, UWDamageRule.Hit);
        }

        /// <summary>The leeches bite as a backfire of two dice and flash when they bit (USEITEMS.C
        /// UseMagic).</summary>
        public static UWDamageRequest Leeches()
        {
            return new UWDamageRequest(LeechDice, UWDamageTypes.None, UWDamageSource.Leeches, UWDamageRule.Backfire,
                flashColour: CurseFlashColour, flashSeconds: LeechFlashSeconds);
        }

        /// <summary>
        /// The whole poison at once in a night: poison damage, against the proof of proof
        /// (SKILLS.C player_sleep: damage_item(..., DMG_POISON), and damage_item runs check_res -
        /// so Poison Resistance wards it off, as on the awake tick). The proof is the one from before
        /// the night: player_sleep clears the active spells but the resist byte keeps them until
        /// its FixPlayerEquips at the end.
        /// </summary>
        public static UWDamageRequest SleepPoison(int damage, int proof)
        {
            return new UWDamageRequest(damage, UWDamageTypes.Poison, UWDamageSource.SleepPoison, UWDamageRule.Hit,
                proof: proof);
        }

        /// <summary>A night on an empty stomach: two untyped points (SKILLS.C player_sleep).</summary>
        public static UWDamageRequest Starvation(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.None, UWDamageSource.Starvation, UWDamageRule.Hit);
        }

        /// <summary>The poison's bout on the minute tick: poison damage (PLAYTIME.C duration_check),
        /// against the proof the tick was handed.</summary>
        public static UWDamageRequest PoisonTick(int damage, int proof)
        {
            return new UWDamageRequest(damage, UWDamageTypes.Poison, UWDamageSource.PoisonTick, UWDamageRule.Hit,
                proof: proof);
        }

        /// <summary>A class 9 curse of dice dice: a backfire (PLAYDATA.C player_affected_by), with
        /// its flash; no dice, nothing at all.</summary>
        public static UWDamageRequest Curse(int dice)
        {
            return new UWDamageRequest(dice, UWDamageTypes.None, UWDamageSource.Curse, UWDamageRule.Backfire,
                flashColour: CurseFlashColour, flashSeconds: CurseFlashSeconds);
        }

        /// <summary>A backfired spell of dice dice, with its flash (SPELLS.C backfire).</summary>
        public static UWDamageRequest Backfire(int dice)
        {
            return new UWDamageRequest(dice, UWDamageTypes.None, UWDamageSource.Backfire, UWDamageRule.Backfire,
                flashColour: CurseFlashColour, flashSeconds: CurseFlashSeconds);
        }

        /// <summary>The Void takes amount hit points (UWVoidRules); its flash belongs to the
        /// effect, not to the drain.</summary>
        public static UWDamageRequest VoidDrain(int amount)
        {
            return new UWDamageRequest(amount, UWDamageTypes.None, UWDamageSource.VoidDrain, UWDamageRule.Drain);
        }

        /// <summary>No room anywhere after a level change: death (new_player_pos, UWArrivalRules).</summary>
        public static UWDamageRequest ArrivalNowhere(int damage)
        {
            return new UWDamageRequest(damage, UWDamageTypes.None, UWDamageSource.ArrivalNowhere, UWDamageRule.Hit);
        }

        /// <summary>Plain damage of a type, nothing else - a blow without a request (UWBlowRouting).</summary>
        public static UWDamageRequest Plain(int damage, int type)
        {
            return new UWDamageRequest(damage, type, UWDamageSource.Other, UWDamageRule.Hit);
        }

        public override string ToString()
        {
            return Source + " " + Amount + " type " + Type + " (" + Rule + ")";
        }
    }

    /// <summary>What became of a request, for the host and the checks.</summary>
    public readonly struct UWDamageOutcome
    {
        /// <summary>The request's amount (the dice under UWDamageRule.Backfire).</summary>
        public readonly int Requested;

        /// <summary>After the armour of the part (the amount without armour).</summary>
        public readonly int AfterArmour;

        /// <summary>After the easy halving (AfterArmour without halving).</summary>
        public readonly int AfterEasy;

        /// <summary>What came off the hit points (a backfire: what its dice rolled).</summary>
        public readonly int Applied;

        /// <summary>It landed: a hit always (even one the proof wards off - the flash and the music
        /// do not ask), a backfire when it struck, a drain when it took anything, a miss never.</summary>
        public readonly bool Landed;

        /// <summary>The proof warded it off whole (check_res is all or nothing).</summary>
        public readonly bool Resisted;

        /// <summary>The hit points crossed to zero with it.</summary>
        public readonly bool Died;

        /// <summary>The combat shake's level (0 to 3), -1 when it did not shake.</summary>
        public readonly int ShakeLevel;

        public UWDamageOutcome(int requested, int afterArmour, int afterEasy, int applied, bool landed,
            bool resisted, bool died, int shakeLevel)
        {
            Requested = requested;
            AfterArmour = afterArmour;
            AfterEasy = afterEasy;
            Applied = applied;
            Landed = landed;
            Resisted = resisted;
            Died = died;
            ShakeLevel = shakeLevel;
        }

        public override string ToString()
        {
            return "requested " + Requested + ", armour " + AfterArmour + ", easy " + AfterEasy + ", applied " + Applied
                + (Landed ? ", landed" : "") + (Resisted ? ", resisted" : "") + (Died ? ", died" : "")
                + (ShakeLevel >= 0 ? ", shake " + ShakeLevel : "");
        }
    }

    /// <summary>
    /// THE ONE ROAD OF DAMAGE TO THE PLAYER: every site that lowers
    /// his hit points hands a UWDamageRequest here - through IUWWorldBlows.Damage (UWBlowRouting) where
    /// the site has a world, straight from the vitals' own tick and the item use otherwise. The
    /// armour and the proof come from the vitals' host (IUWVitalsHost.GetArmourAt,
    /// DamageTypeProof); what the player sees and hears of it is told once afterwards, by
    /// UWPlayerVitals.Damaged (the flash, the music), besides the combat shake (CombatShakeDue).
    ///
    /// THE ORDER OF THE RANDOM DRAWS is the sites' own: the armour and the halving draw nothing,
    /// the proof draws only for a magic type the proof has a magic bit for (UWDamageTypes.Scale),
    /// a backfire rolls its dice before it looks at the hit points.
    /// </summary>
    public sealed class UWDamagePipeline
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.DamagePipeline).</summary>
        public UWDamagePipeline(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// A creature's blow that hit (UWCreatureMelee.StrikePlayer; COMBAT.C do_damage with type 4):
        /// rolled is the damage after the charge and the flank, before the armour. The armour of
        /// the part, the easy halving, the shake, the combat music; the game's red flash on a critical.
        /// The hit sound stays at the site, from rolled.
        /// </summary>
        public UWDamageRequest CreatureBlow(int rolled, int bodyPart, bool critical)
        {
            return new UWDamageRequest(rolled, UWDamageTypes.Physical, UWDamageSource.CreatureBlow, UWDamageRule.Hit,
                bodyPart, true, true, true, UWDamageMusic.Creature,
                critical ? _session.Game.Facts.Combat.CriticalFlashColour : UWDamageRequest.NoFlash, critical ? UWDamageRequest.CriticalFlashSeconds : 0f);
        }

        /// <summary>The combat shake's level is the damage divided by four, capped at three
        /// (COMBAT.C do_damage).</summary>
        private const int ShakeDivisor = 4;

        private const int MaxShakeLevel = 3;

        /// <summary>A backfire brings nobody below this, and at or below it does nothing (SPELLS.C).</summary>
        public const int BackfireFloor = 3;

        /// <summary>The backfire rolls eight-sided dice (rollem(sub, 8)).</summary>
        internal const int BackfireDieSides = 8;

        public UWDamageOutcome Apply(UWPlayerVitals vitals, in UWDamageRequest request)
        {
            if (vitals == null)
                return default;

            UWDamageOutcome outcome;

            switch (request.Rule)
            {
                case UWDamageRule.Backfire:
                    outcome = Backfire(vitals, request);
                    break;

                case UWDamageRule.Drain:
                    outcome = Drain(vitals, request);
                    break;

                case UWDamageRule.Miss:
                    outcome = new UWDamageOutcome(0, 0, 0, 0, false, false, false, -1);
                    break;

                default:
                    outcome = Hit(vitals, request);
                    break;
            }

            vitals.TellDamaged(request, outcome);

            // The combat log takes what the player took, with its source.
            _session.CombatLog.Recording?.PlayerDamaged(request, outcome, vitals.CurrentHP);

            return outcome;
        }

        /// <summary>
        /// damage_item on the player: the armour of the part and the easy halving for a blow or a
        /// missile (do_damage), then the proof - ALL OR NOTHING, uw1 knows no reduction (check_res;
        /// the player has no row of his own in the resistance table, what he wards off is his
        /// class 3 spells and enchantments, Flameproof against lava and fireballs, Poison Resistance
        /// against the poison, magic protection by dice). Untyped damage passes whole.
        ///
        /// A BLOW OR A MISSILE WITH NOTHING LEFT after the armour and the halving stops there: the
        /// missile site never called the damage then, and the blow's type 4 draws nothing - so the
        /// draws stay as they were.
        /// </summary>
        private UWDamageOutcome Hit(UWPlayerVitals vitals, in UWDamageRequest request)
        {
            IUWVitalsHost host = vitals.Host;
            int afterArmour = request.Amount;

            if (request.SubtractArmour)
                afterArmour = UWCritterCombat.SubtractArmour(request.Amount,
                    host != null ? host.GetArmourAt(request.BodyPart) : 0);

            int afterEasy = request.HalveOnEasy
                ? _session.CritterCombat.HalveOnEasy(afterArmour, vitals.IsEasyDifficulty)
                : afterArmour;

            int applied = 0;
            bool resisted = false;
            bool died = false;

            if (!request.SubtractArmour || afterEasy > 0)
            {
                int proof = request.Proof != UWDamageRequest.HostProof ? request.Proof
                    : (host != null ? host.DamageTypeProof : 0);

                applied = _session.DamageTypes.Scale(proof, afterEasy, request.Type);
                resisted = afterEasy > 0 && applied <= 0;

                if (applied > 0)
                    died = vitals.TakeHit(applied, request.Type);
            }

            int shakeLevel = -1;

            // THE SHAKE after the damage, from the value before the halving; only when the halving
            // left something - whether the proof then swallowed it does not matter.
            if (request.Shakes && afterEasy > 0)
            {
                shakeLevel = Math.Min(Math.Max(0, afterArmour) / ShakeDivisor, MaxShakeLevel);
                vitals.TellCombatShake(shakeLevel);
            }

            return new UWDamageOutcome(request.Amount, afterArmour, afterEasy, applied, true, resisted, died,
                shakeLevel);
        }

        /// <summary>
        /// SPELLS.C backfire, which the curse (PLAYDATA.C player_affected_by, class 9), Bronus'
        /// book, the leeches and a failed spell all call: rollem(dice, 8) - the dice plus that many
        /// rolls of 0 to 7 - BEFORE the hit points are looked at, so the draws keep their order
        /// when nothing happens; at three or fewer nothing, otherwise at least three left. It cannot
        /// kill. A curse without dice does not even roll.
        /// </summary>
        private UWDamageOutcome Backfire(UWPlayerVitals vitals, in UWDamageRequest request)
        {
            if (request.Source == UWDamageSource.Curse && request.Amount <= 0)
                return new UWDamageOutcome(request.Amount, 0, 0, 0, false, false, false, -1);

            // The die and the floor are the rule set's (magic.backfire.*).
            UWRulesMagic.BackfireRules rules = _session.Rules.Magic.Backfire;
            int damage = Math.Max(0, _session.Random.RollDice(request.Amount, rules.DieSides));

            if (vitals.CurrentHP <= rules.Floor)
                return new UWDamageOutcome(request.Amount, damage, damage, 0, false, false, false, -1);

            vitals.TakeBackfire(damage, rules.Floor);

            return new UWDamageOutcome(request.Amount, damage, damage, damage, true, false, false, -1);
        }

        /// <summary>The Void's drain: straight off the hit points, never below zero, no record
        /// (UW.EXE sets the points directly there).</summary>
        private UWDamageOutcome Drain(UWPlayerVitals vitals, in UWDamageRequest request)
        {
            if (request.Amount <= 0)
                return new UWDamageOutcome(request.Amount, 0, 0, 0, false, false, false, -1);

            bool died = vitals.TakeDrain(request.Amount);

            return new UWDamageOutcome(request.Amount, request.Amount, request.Amount, request.Amount, true, false,
                died, -1);
        }
    }
}
