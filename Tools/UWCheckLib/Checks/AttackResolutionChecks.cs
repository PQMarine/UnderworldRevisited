using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWAttackResolution, the one do_attack / do_damage / do_miss
    /// (UnderworldExhumed combat/COMBAT.C) behind the creature's blow, the player's melee and a
    /// missile on the player. Pinned two ways: against the chains written out by hand, seed by seed,
    /// so the numbers and the order of the draws are the same, in the original's order (a creature's part before its
    /// check, the player's weapon worn before the dice); and over the rule itself - the draws in their order, a thing
    /// never missed, the protection for the
    /// player only, the wear between the critical and the dice, the blocked sounds, the same side
    /// spared, the blow each outcome lands as, the missile's request and the poison.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckAttackResolution()
        {
            Check.Group("Attack resolution (UWAttackResolution: do_attack, frp_check, do_damage, do_miss)");

            CheckAttackAgainstOldChains();
            CheckAttackDraws();
            CheckAttackSounds();
            CheckAttackBlows();
            CheckAttackMissile();
            CheckAttackPoison();
        }

        /// <summary>Seed by seed, the outcome equals the chain written out by hand, in the original's
        /// order.</summary>
        private void CheckAttackAgainstOldChains()
        {
            const int Score = 12;
            const int Base = 9;
            const int Charge = 200;
            const int Flank = 2;
            const int Defence = 14;
            const int Armour = 3;
            const int Protection = 4;
            const int Part = UWArmourProtection.PartLegs;

            UWAttackerStats player = new UWAttackerStats(UWCritterBrain.PlayerIndex, Score, Base, Charge, Flank, 0, false);
            UWObjectClassProperties.Critter row = ChainRow();
            int otherParts = 0;
            int creatureDiffers = 0;
            int playerDefenderDiffers = 0;
            int meleeDiffers = 0;
            int objectDiffers = 0;
            int criticals = 0;
            int misses = 0;
            int badMisses = 0;
            int doorWears = 0;

            for (int seed = 1; seed <= 400; seed++)
            {
                // THE CREATURE'S BLOW IN THE ORIGINAL'S ORDER: the ninth (AI.C:1155), the strong bonus (critter_attack),
                // pickloc (resolve_attack), frp_check, do_damage - written out by hand, a strong and a plain
                // creature in turn, on a creature and on the player.
                bool strong = (seed & 1) == 0;

                Session.Random.Reseed(seed);

                OriginalCreatureBlow(row, strong, Charge, Flank, ChainOwnFeet, ChainOwnHeight, ChainDefenderFeet,
                    ChainDefenderTop, 0, Defence, Armour, out UWSkillCheck.ResultEnum old, out int oldPart,
                    out int oldRolled, out int oldDamage);

                int oldNext = Session.Random.Next(1000);

                Session.Random.Reseed(seed);

                UWAttackOutcome newOutcome = Session.AttackResolution.CreatureBlow(row, true, 0, strong, 5, Charge, Flank,
                    ChainOwnFeet, ChainOwnHeight, Session.Random.Next(0, UWCritterCombat.CritterBlowNinths), new UWFixedDefender(UWDefenderKind.Creature, Defence, Armour, Protection),
                    ChainDefenderFeet, ChainDefenderTop, out UWAttackerStats _);

                if (newOutcome.Result != old || newOutcome.Part != oldPart || newOutcome.Rolled != oldRolled
                    || newOutcome.Damage != oldDamage || Session.Random.Next(1000) != oldNext)
                    creatureDiffers++;

                if (newOutcome.Critical)
                    criticals++;

                if (!newOutcome.Hit)
                    misses++;

                if (newOutcome.Part != Part)
                    otherParts++;

                // The creature on the player: his protection off the score, the rolled damage to the
                // pipeline.
                Session.Random.Reseed(seed);

                OriginalCreatureBlow(row, strong, Charge, Flank, ChainOwnFeet, ChainOwnHeight, ChainDefenderFeet,
                    ChainDefenderTop, Protection, Defence, 0, out old, out oldPart, out oldRolled, out oldDamage);

                oldNext = Session.Random.Next(1000);

                Session.Random.Reseed(seed);

                newOutcome = Session.AttackResolution.CreatureBlow(row, true, 0, strong, 5, Charge, Flank, ChainOwnFeet,
                    ChainOwnHeight, Session.Random.Next(0, UWCritterCombat.CritterBlowNinths), new UWFixedDefender(UWDefenderKind.Player, Defence, Armour, Protection),
                    ChainDefenderFeet, ChainDefenderTop, out UWAttackerStats _);

                if (newOutcome.Result != old || newOutcome.Part != oldPart || newOutcome.Rolled != oldRolled
                    || newOutcome.Damage != oldRolled || Session.Random.Next(1000) != oldNext)
                    playerDefenderDiffers++;

                // THE PLAYER'S MELEE ON A CREATURE (UWPlayerAttack.ResolveMelee): Check(score + flank,
                // defence); a bad miss against a creature that does not spare weapons wears his weapon
                // by 2d3 there, in frp_check (COMBAT.C:316); a hit's critical on the raw base, the
                // minimum, the dice, the charge, the flank, the armour. The wear between the check and
                // the dice follows the original.
                Session.Random.Reseed(seed);

                old = Session.SkillCheck.Check(Score + Flank, Defence);
                oldRolled = 0;
                oldDamage = 0;

                if (old == UWSkillCheck.ResultEnum.CriticalFailure)
                    Session.Random.RollDice(UWEquipmentWear.CriticalFailureDiceCount, UWEquipmentWear.CriticalFailureDiceRange);

                if (UWSkillCheck.IsSuccess(old))
                {
                    int baseDamage = Base;

                    if (old == UWSkillCheck.ResultEnum.CriticalSuccess)
                        baseDamage *= (48 + Session.Random.Next(0, 32)) >> 5;

                    if (baseDamage < UWCombat.MinimumBaseDamage)
                        baseDamage = UWCombat.MinimumBaseDamage;

                    oldRolled = ((Session.Combat.RollDamage(baseDamage) * Charge) >> 7) + Flank;
                    oldDamage = oldRolled <= Armour ? 0 : oldRolled - Armour;
                }

                oldNext = Session.Random.Next(1000);

                Session.Random.Reseed(seed);

                newOutcome = Session.AttackResolution.PlayerBlow(player, new UWFixedDefender(UWDefenderKind.Creature, Defence, Armour), Part,
                    -1, true, ChainWear);

                if (newOutcome.Result != old || newOutcome.Rolled != oldRolled || newOutcome.Damage != oldDamage
                    || Session.Random.Next(1000) != oldNext)
                    meleeDiffers++;

                if (old == UWSkillCheck.ResultEnum.CriticalFailure)
                    badMisses++;

                // THE PLAYER'S MELEE ON A DOOR: no check, no critical, no armour; the door's roll and,
                // on it, the wear by 2d4 in frp_check (COMBAT.C:292) before do_damage's dice.
                Session.Random.Reseed(seed);

                bool worn = UWEquipmentWear.WearsWeaponOnDoor(ChainDoorId, Session.Random.Next(0, 0x8000));

                if (worn)
                    Session.Random.RollDice(UWEquipmentWear.DoorDiceCount, UWEquipmentWear.DoorDiceRange);

                oldRolled = ((Session.Combat.RollDamage(Base) * Charge) >> 7) + Flank;
                oldNext = Session.Random.Next(1000);

                Session.Random.Reseed(seed);

                newOutcome = Session.AttackResolution.PlayerBlow(player, UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart,
                    ChainDoorId, false, ChainWear);

                if (newOutcome.Result != UWSkillCheck.ResultEnum.Success || newOutcome.Rolled != oldRolled
                    || newOutcome.Damage != oldRolled || Session.Random.Next(1000) != oldNext)
                    objectDiffers++;

                if (worn)
                    doorWears++;
            }

            ExpectInt("creature on creature: 400 seeds in the original's order (ninth, strong, pickloc, check, dice)",
                creatureDiffers, 0);
            ExpectInt("creature on the player: 400 seeds in the original's order, the armour left to the pipeline",
                playerDefenderDiffers, 0);
            ExpectBool("creature's blow: the seeds strike more than one part", otherParts > 0, true);
            ExpectInt("player's melee on a creature: 400 seeds, a bad miss's wear between the check and the dice",
                meleeDiffers, 0);
            ExpectInt("player's melee on a door: 400 seeds, always hit, the door's wear before the dice, no armour",
                objectDiffers, 0);
            ExpectBool("the seeds cover bad misses and doors that wear the weapon, and doors that do not",
                badMisses > 0 && doorWears > 0 && doorWears < 400, true);
            ExpectBool("the seeds cover criticals and misses", criticals > 0 && misses > 0, true);

            // The base before the minimum: a critical doubles 1 to 2, not the raised 2 to 4 (do_damage
            // raises it only after the multiplier). Score 40 is a critical at any roll; roll 16 doubles.
            UWAttackerStats weak = new UWAttackerStats(UWCritterBrain.PlayerIndex, 40, 1, UWCombat.NeutralCharge, 0, 0, false);
            RecordingRandom random = new RecordingRandom(0, 16, 5);

            Session.Random.Use(random);

            try
            {
                UWAttackOutcome weakHit = Session.AttackResolution.Resolve(weak, new UWFixedDefender(UWDefenderKind.Creature), 0);

                ExpectBool("critical: base 1 doubled is 2, one die of 2 sides", weakHit.Critical && weakHit.Rolled == 2, true);
                Check.Str("critical: the draws - the check, the multiplier, one die of 2", string.Join(" ", random.Ranges),
                    "31 32 1..3");
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>The attacker's z and height and the defender's z and top for the chains: the probe
        /// of the three ninths has its middle at 10, 20 and 30 against a defender of 0 to 24, so
        /// pickloc is drawn for two of them and certain (the head) for the third.</summary>
        private const int ChainOwnFeet = 0;

        private const int ChainOwnHeight = 30;

        private const int ChainDefenderFeet = 0;

        private const int ChainDefenderTop = 24;

        /// <summary>A door whose id &amp; 7 is 3: it wears the weapon when the roll * 12 / 0x8000 is
        /// below 6, half the time.</summary>
        private const int ChainDoorId = UWObjectIds.FirstDoor + 3;

        /// <summary>The player's weapon worn in the chains: the dice drawn, nothing worn.</summary>
        private void ChainWear(int diceCount, int diceRange)
        {
            Session.Random.RollDice(diceCount, diceRange);
        }

        /// <summary>A creature row for the chains: attack 0 to-hit 5 and damage 4, the signed byte
        /// 0x11 -3 and strength 12 - a score of 3 and a damage of 6 before the strong bonus.</summary>
        private static UWObjectClassProperties.Critter ChainRow()
        {
            byte[] row = new byte[48];

            row[5] = 12;
            row[0x11] = 0xFD;
            row[0x13] = 5;
            row[0x14] = 4;

            return new UWObjectClassProperties.Critter { Row = row };
        }

        /// <summary>
        /// A creature's blow written out in the original's order, draw by draw: the ninth, rand() % 9
        /// (UnderworldExhumed critter/AI.C:1155), the probe from
        /// it; the strong creature's 7 + rand() % 6 to the score, then 4 + rand() % 12 to the damage
        /// (critter_attack, combat/COMBAT.C:802); pickloc of the defender against the probe
        /// (resolve_attack, COMBAT.C:260); frp_check's roll with the player's protection, its
        /// critical multiplier; do_damage's dice, the charge, the flank, a creature's armour.
        /// </summary>
        private void OriginalCreatureBlow(UWObjectClassProperties.Critter row, bool strong, int charge, int flank,
            int ownFeet, int ownHeight, int defenderFeet, int defenderTop, int protection, int defence, int armour,
            out UWSkillCheck.ResultEnum result, out int part, out int rolled, out int damage)
        {
            int ninth = Session.Random.Next(0, UWCritterCombat.CritterBlowNinths);

            UWCritterCombat.GetBlowProbe(ownFeet, ownHeight, ninth, UWCritterCombat.CritterBlowReach,
                out int probeBottom, out int probeTop);

            int score = UWCritterCombat.GetAttackScore(row, 0);
            int baseDamage = UWCritterCombat.GetAttackDamage(row, 0);

            if (strong)
            {
                score += Session.CritterCombat.GetStrongScoreBonus();
                baseDamage += Session.CritterCombat.GetStrongDamageBonus();
            }

            part = Session.ArmourProtection.PickBodyPart(defenderFeet, defenderTop, probeBottom, probeTop);
            result = Session.CritterCombat.ResolveHit(score, flank, protection, defence);
            rolled = 0;
            damage = 0;

            if (!UWSkillCheck.IsSuccess(result))
                return;

            if (result == UWSkillCheck.ResultEnum.CriticalSuccess)
                baseDamage *= Session.CritterCombat.GetCriticalMultiplier();

            rolled = UWCritterCombat.ScaleByCharge(Session.CritterCombat.RollDamage(baseDamage), charge, flank);
            damage = UWCritterCombat.SubtractArmour(rolled, armour);
        }

        /// <summary>The draws and their order: the check, the critical, the player's wear, the dice.</summary>
        private void CheckAttackDraws()
        {
            UWAttackerStats attacker = new UWAttackerStats(5, 30, 7, UWCombat.NeutralCharge, 0, 0, false);

            // A critical on the player: the check (31), the multiplier (32), the wear (asked between),
            // then the dice of 7: one six and one of 1.
            RecordingRandom random = new RecordingRandom(0, 16, 0, 0);
            WearRecordingDefender player = new WearRecordingDefender(random);

            Session.Random.Use(random);

            try
            {
                UWAttackOutcome outcome = Session.AttackResolution.Resolve(attacker, player, UWArmourProtection.PartHead);

                ExpectBool("player: a critical", outcome.Critical, true);
                Check.Str("player: the draws - check, multiplier, dice of 14", string.Join(" ", random.Ranges),
                    "31 32 1..7 1..7 1..3");
                ExpectInt("player: the piece wears once, after the check and the multiplier, before the dice",
                    player.DrawsBeforeWear, 2);
                ExpectInt("player: ... the piece of the part struck", player.WornPart, UWArmourProtection.PartHead);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // The same critical on a creature: nothing wears.
            random = new RecordingRandom(0, 16, 0, 0);

            UWFixedDefender creature = new UWFixedDefender(UWDefenderKind.Creature);

            Session.Random.Use(random);

            try
            {
                Session.AttackResolution.Resolve(attacker, creature, UWArmourProtection.PartHead);
                ExpectInt("creature: a critical wears nothing", creature.CriticalHits, 0);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // A thing: the dice only - no check, no critical.
            random = new RecordingRandom();
            Session.Random.Use(random);

            try
            {
                Session.AttackResolution.Resolve(attacker, UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart);
                Check.Str("thing: the dice alone", string.Join(" ", random.Ranges), "1..7 1..2");
            }
            finally
            {
                Session.Random.Use(null);
            }

            // A miss draws the check alone.
            random = new RecordingRandom(0);
            Session.Random.Use(random);

            try
            {
                UWAttackOutcome miss = Session.AttackResolution.Resolve(new UWAttackerStats(5, 0, 7, 128, 0, 0, false),
                    new UWFixedDefender(UWDefenderKind.Creature, 20), 0);

                ExpectBool("miss: nothing rolled, nothing lands", !miss.Hit && miss.Rolled == 0 && miss.Damage == 0, true);
                Check.Str("miss: the check alone", string.Join(" ", random.Ranges), "31");
            }
            finally
            {
                Session.Random.Use(null);
            }

            // The protection: the player's only (cmbModTH). Score 16 + roll 0 against defence 0 is a
            // hit; protection 1 makes it a miss for the player, not for a creature.
            UWAttackerStats edge = new UWAttackerStats(5, 16, 7, 128, 0, 0, false);

            Session.Random.Use(new RecordingRandom(0));

            try
            {
                ExpectBool("protection: comes off the score against the player",
                    Session.AttackResolution.Check(edge, new UWFixedDefender(UWDefenderKind.Player, 0, 0, 1), 0)
                        == UWSkillCheck.ResultEnum.Failure, true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            Session.Random.Use(new RecordingRandom(0));

            try
            {
                ExpectBool("protection: a creature has none",
                    Session.AttackResolution.Check(edge, new UWFixedDefender(UWDefenderKind.Creature, 0, 0, 1), 0)
                        == UWSkillCheck.ResultEnum.Success, true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // A strong creature's blow in the original's order: the
            // ninth 3 (the probe's middle at 20 against a body of 0 to 24 - pickloc draws a third),
            // the strong score's six, the strong damage's twelve, pickloc, then the check alone (a
            // miss against defence 30).
            random = new RecordingRandom(3, 0, 0, 0, 0);
            Session.Random.Use(random);

            try
            {
                UWAttackOutcome blow = Session.AttackResolution.CreatureBlow(ChainRow(), true, 0, true, 5, 128, 0, ChainOwnFeet,
                    ChainOwnHeight, Session.Random.Next(0, UWCritterCombat.CritterBlowNinths), new UWFixedDefender(UWDefenderKind.Player, 30), ChainDefenderFeet, ChainDefenderTop,
                    out UWAttackerStats strongAttacker);

                Check.Str("creature's blow: the draws - ninth, strong score, strong damage, pickloc, check",
                    string.Join(" ", random.Ranges), "0..9 6 12 0..3 31");
                ExpectBool("creature's blow: the head struck, the strong score and damage in the attacker",
                    blow.Part == UWArmourProtection.PartHead && strongAttacker.Score == 10 && strongAttacker.BaseDamage == 10
                        && !blow.Hit, true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // The player's weapon: a thing that is no door neither draws nor wears; a creature that
            // spares weapons does not wear it on a bad miss, nor does a plain miss.
            random = new RecordingRandom();
            Session.Random.Use(random);

            try
            {
                ExpectBool("player's weapon: a thing that is no door neither draws nor wears",
                    !Session.AttackResolution.WearsPlayersWeapon(UWDefenderKind.Object, UWObjectIds.FirstDoor - 1,
                        UWSkillCheck.ResultEnum.Success, false, out int _, out int _) && random.Ranges.Count == 0, true);
                ExpectBool("player's weapon: a creature that spares it, or a plain miss, does not wear it",
                    !Session.AttackResolution.WearsPlayersWeapon(UWDefenderKind.Creature, -1, UWSkillCheck.ResultEnum.CriticalFailure,
                        false, out int _, out int _)
                    && !Session.AttackResolution.WearsPlayersWeapon(UWDefenderKind.Creature, -1, UWSkillCheck.ResultEnum.Failure,
                        true, out int _, out int _), true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // Check, then Land, is Resolve.
            int splitDiffers = 0;

            for (int seed = 1; seed <= 100; seed++)
            {
                UWFixedDefender defender = new UWFixedDefender(UWDefenderKind.Creature, 10, 2);

                Session.Random.Reseed(seed);

                UWAttackOutcome whole = Session.AttackResolution.Resolve(attacker, defender, 1);

                Session.Random.Reseed(seed);

                UWAttackOutcome split = Session.AttackResolution.Land(attacker, defender, 1,
                    Session.AttackResolution.Check(attacker, defender, UWAttackResolution.NoPart));

                if (whole.Result != split.Result || whole.Rolled != split.Rolled || whole.Damage != split.Damage)
                    splitDiffers++;
            }

            ExpectInt("Check then Land: 100 seeds equal to Resolve", splitDiffers, 0);

            // The creature's own numbers: no row, 0 and 3 and no draw; a strong one draws 6, then 12.
            RecordingRandom strong = new RecordingRandom(5, 11);

            Session.Random.Use(strong);

            try
            {
                UWAttackerStats noRow = Session.AttackResolution.CreatureAttacker(default, false, 0, true, 7, 128, 0);

                ExpectBool("creature without a row: score 0, damage 3, no draw",
                    noRow.Score == 0 && noRow.BaseDamage == UWAttackerStats.NoRowDamage && strong.Ranges.Count == 0, true);

                byte[] row = new byte[48];

                row[5] = 12;
                row[0x11] = 0xFD;
                row[0x13] = 5;
                row[0x14] = 4;

                UWAttackerStats rowed = Session.AttackResolution.CreatureAttacker(new UWObjectClassProperties.Critter { Row = row }, true, 0, true,
                    7, 128, 0);

                ExpectBool("strong creature: score 3 + 12, damage 6 + 15",
                    rowed.Score == 15 && rowed.BaseDamage == 21, true);
                Check.Str("strong creature: the score's roll, then the damage's", string.Join(" ", strong.Ranges), "6 12");
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>do_miss: 7 for a metal weapon on metal, else 8; the player's piece, a creature
        /// as target the attacker's own row (the original's slip).</summary>
        private void CheckAttackSounds()
        {
            UWAttackerStats metal = new UWAttackerStats(5, 0, 7, 128, 0, UWCritterCombat.MetalKind, true);
            UWAttackerStats metalLeather = new UWAttackerStats(5, 0, 7, 128, 0, UWCritterCombat.MetalKind, false);
            UWAttackerStats claw = new UWAttackerStats(5, 0, 7, 128, 0, 0, true);

            ExpectInt("blocked: metal weapon on the player's metal piece is 7",
                Session.AttackResolution.BlockedSound(metal, new UWFixedDefender(UWDefenderKind.Player, 0, 0, 0, true), 0),
                UWCritterCombat.BlockedMetalSound);
            ExpectInt("blocked: ... on his leather or nothing is 8",
                Session.AttackResolution.BlockedSound(metal, new UWFixedDefender(UWDefenderKind.Player, 0, 0, 0, false), 0),
                UWCritterCombat.BlockedSound);
            ExpectInt("blocked: a creature as target takes the ATTACKER's armour kind (metal: 7)",
                Session.AttackResolution.BlockedSound(metal, new UWFixedDefender(UWDefenderKind.Creature, 0, 0, 0, false), 0),
                UWCritterCombat.BlockedMetalSound);
            ExpectInt("blocked: ... the attacker's leather gives 8 whatever the target wears",
                Session.AttackResolution.BlockedSound(metalLeather, new UWFixedDefender(UWDefenderKind.Creature, 0, 0, 0, true), 0),
                UWCritterCombat.BlockedSound);
            ExpectInt("blocked: a weapon that is no metal is 8",
                Session.AttackResolution.BlockedSound(claw, new UWFixedDefender(UWDefenderKind.Player, 0, 0, 0, true), 0),
                UWCritterCombat.BlockedSound);
            ExpectInt("blocked: a thing is never missed", Session.AttackResolution.BlockedSound(metal,
                UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart), UWAttackResolution.NoSound);

            Session.Random.Use(new RecordingRandom(0));

            try
            {
                UWAttackOutcome miss = Session.AttackResolution.Resolve(metal, new UWFixedDefender(UWDefenderKind.Player, 30, 0, 0, true), 0);

                ExpectInt("miss: the outcome carries the blocked sound", miss.BlockedSound, UWCritterCombat.BlockedMetalSound);
            }
            finally
            {
                Session.Random.Use(null);
            }

            Session.Random.Reseed(4);

            UWAttackOutcome hit = Session.AttackResolution.Resolve(metal, UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart);

            ExpectBool("hit: no blocked sound, the volume four times the damage before the armour",
                hit.BlockedSound == UWAttackResolution.NoSound && hit.HitVolume == hit.Rolled << 2, true);

            ExpectBool("same side: a creature spares a creature of its side",
                UWAttackResolution.SparesSameSide(false, UWDefenderKind.Creature, true, true), true);
            ExpectBool("same side: ... and strikes the other side",
                UWAttackResolution.SparesSameSide(false, UWDefenderKind.Creature, false, true), false);
            ExpectBool("same side: the player spares nobody",
                UWAttackResolution.SparesSameSide(true, UWDefenderKind.Creature, true, true), false);
            ExpectBool("same side: nobody spares the player",
                UWAttackResolution.SparesSameSide(false, UWDefenderKind.Player, true, true), false);
        }

        /// <summary>How each outcome lands through IUWWorldBlows.Damage.</summary>
        private void CheckAttackBlows()
        {
            UWAttackerStats creature = new UWAttackerStats(9, 40, 7, 128, 0, 0, false);
            UWAttackerStats player = new UWAttackerStats(UWCritterBrain.PlayerIndex, 40, 7, 128, 0, 0, false);

            Session.Random.Reseed(11);

            UWAttackOutcome onCreature = Session.AttackResolution.Resolve(creature, new UWFixedDefender(UWDefenderKind.Creature, 0, 2), 0);
            UWBlow blow = onCreature.Blow;

            ExpectBool("creature's blow: CreatureBlow with the damage after the armour, charged to it",
                blow.Source == UWBlowSource.CreatureBlow && blow.Amount == onCreature.Damage && blow.Attacker == 9
                    && onCreature.Damage == UWCritterCombat.SubtractArmour(onCreature.Rolled, 2), true);

            UWAttackOutcome onThing = Session.AttackResolution.Resolve(player, UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart);

            blow = onThing.Blow;
            ExpectBool("player's blow on a thing: PlayerBlow, the roll whole",
                blow.Source == UWBlowSource.PlayerBlow && blow.Amount == onThing.Rolled
                    && blow.Attacker == UWCritterBrain.PlayerIndex, true);

            Session.Random.Use(new RecordingRandom(0));

            try
            {
                UWAttackOutcome miss = Session.AttackResolution.Resolve(new UWAttackerStats(UWCritterBrain.PlayerIndex, 0, 7, 128, 0, 0,
                    false), new UWFixedDefender(UWDefenderKind.Creature, 30), 0);

                ExpectBool("player's miss: PlayerBlow with 0, so the creature records him",
                    miss.Blow.Source == UWBlowSource.PlayerBlow && miss.Blow.Amount == 0, true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // Critical on the player: score 40 at roll 0 is 40, a critical.
            Session.Random.Use(new RecordingRandom(0, 16, 0, 0));

            try
            {
                UWAttackOutcome onPlayer = Session.AttackResolution.Resolve(creature,
                    new UWFixedDefender(UWDefenderKind.Player, 0, 5), UWArmourProtection.PartBody);
                UWDamageRequest request = onPlayer.Blow.PlayerRequest;

                ExpectBool("blow on the player: his request whole, the armour left to the pipeline",
                    onPlayer.Blow.Source == UWBlowSource.Player && request.Source == UWDamageSource.CreatureBlow
                        && request.Rule == UWDamageRule.Hit && request.Amount == onPlayer.Rolled
                        && onPlayer.Damage == onPlayer.Rolled && request.SubtractArmour && request.HalveOnEasy
                        && request.BodyPart == UWArmourProtection.PartBody, true);
                ExpectInt("blow on the player: a critical flashes red", request.FlashColour, UWDamageRequest.CriticalFlashColour);
            }
            finally
            {
                Session.Random.Use(null);
            }

            Session.Random.Use(new RecordingRandom(0));

            try
            {
                UWAttackOutcome missPlayer = Session.AttackResolution.Resolve(new UWAttackerStats(9, 0, 7, 128, 0, 0, false),
                    new UWFixedDefender(UWDefenderKind.Player, 30), UWArmourProtection.PartBody);

                ExpectBool("miss on the player: the miss's request, which tells the music",
                    missPlayer.Blow.PlayerRequest.Rule == UWDamageRule.Miss && missPlayer.Blow.PlayerRequest.TellsMusic, true);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>missile_thwack: no check; do_damage's dice over the base at the hit; the player's request, a creature's
        /// armour, a thing's whole.</summary>
        private void CheckAttackMissile()
        {
            // Base 9 is 1d6 + 1d3: the values 5 and 2 roll 6 and 3, nine in all.
            RecordingRandom random = new RecordingRandom(5, 2);

            Session.Random.Use(random);

            try
            {
                UWAttackOutcome onPlayer = Session.AttackResolution.Missile(9, UWDamageTypes.Missile, 6,
                    new UWFixedDefender(UWDefenderKind.Player, 0, 2), UWArmourProtection.PartLegs, 6);
                UWDamageRequest request = onPlayer.Blow.PlayerRequest;

                Check.Str("missile: the dice of base 9 at the hit, nothing else", string.Join(" ", random.Ranges),
                    "1..7 1..4");
                ExpectBool("missile on the player: the missile's request with the part, the volume from 9",
                    onPlayer.Blow.Source == UWBlowSource.Player && request.Source == UWDamageSource.Missile
                        && request.Amount == 9 && request.BodyPart == UWArmourProtection.PartLegs
                        && request.Type == UWDamageTypes.Missile && request.TellsMusic && request.Shakes
                        && onPlayer.HitVolume == 36, true);

                FakeVitalsHost armoured = new FakeVitalsHost();

                armoured.Armour[UWArmourProtection.PartLegs] = 2;

                UWDamageOutcome landed = Session.DamagePipeline.Apply(PipelineVitals(armoured, null), request);

                ExpectInt("missile on the player: the pipeline takes the armour off", landed.Applied, 7);

                Session.Random.Use(new RecordingRandom(3));

                UWAttackOutcome own = Session.AttackResolution.Missile(4, UWDamageTypes.Missile, UWCritterBrain.PlayerIndex,
                    new UWFixedDefender(UWDefenderKind.Player), UWArmourProtection.PartBody, UWMissileHitRules.PlayerOwner);

                // damage_critter's who 1 (critter/AI.C:1502-1508): his own missile tells the music
                // as the player's.
                ExpectBool("own missile: shakes, the music hears it as his own",
                    own.Blow.PlayerRequest.Shakes && own.Blow.PlayerRequest.Music == UWDamageMusic.Player, true);

                Session.Random.Use(new RecordingRandom(5, 2));

                UWAttackOutcome onCreature = Session.AttackResolution.Missile(9, UWDamageTypes.Missile, 6,
                    new UWFixedDefender(UWDefenderKind.Creature, 0, 4), UWArmourProtection.PartLegs, 6);

                ExpectBool("missile on a creature: less its armour, charged to the launcher",
                    onCreature.Damage == 5 && onCreature.Blow.Source == UWBlowSource.Missile
                        && onCreature.Blow.Attacker == 6 && onCreature.Blow.Amount == 5, true);

                Session.Random.Use(new RecordingRandom(5, 2));

                UWAttackOutcome onThing = Session.AttackResolution.Missile(9, UWDamageTypes.Missile, 6,
                    UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart, 6);

                ExpectInt("missile on a thing: whole", onThing.Damage, 9);

                // A flight without damage of its own (the boulder, a thing knocked loose, a throw of
                // what is no missile): no dice, 0.
                random = new RecordingRandom();
                Session.Random.Use(random);

                UWAttackOutcome none = Session.AttackResolution.Missile(UWAttackResolution.NoMissileDamage, UWDamageTypes.Missile, 6,
                    new UWFixedDefender(UWDefenderKind.Creature), UWArmourProtection.PartLegs, 6);

                ExpectBool("missile without damage: no dice, nothing rolled, nothing lands",
                    random.Ranges.Count == 0 && none.Rolled == 0 && none.Damage == 0, true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // THE DICE: seed by seed the hit's roll equals what the launches roll
            // - UWCombat.ComputeDamage with charge 128 for the player's shot,
            // throw and spell and a trap's bolt, UWCritterCombat.RollMissileDamage for a creature's -
            // over bases 0 (the minimum 2) to 39.
            int differs = 0;

            for (int seed = 1; seed <= 400; seed++)
            {
                int baseDamage = seed % 40;

                Session.Random.Reseed(seed);

                int launch = Session.Combat.ComputeDamage(baseDamage, false, 0, 0, UWCombat.NeutralCharge, 0);
                int launchNext = Session.Random.Next(1000);

                Session.Random.Reseed(seed);

                int creature = Session.CritterCombat.RollMissileDamage(baseDamage);

                Session.Random.Reseed(seed);

                UWAttackOutcome hit = Session.AttackResolution.Missile(baseDamage, UWDamageTypes.Missile, 6,
                    UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart, 6);

                if (hit.Rolled != launch || hit.Rolled != creature || Session.Random.Next(1000) != launchNext)
                    differs++;
            }

            ExpectInt("missile: 400 seeds, the hit's dice as the launches rolled them", differs, 0);
        }

        /// <summary>critter_attack's poison after a hit on the player.</summary>
        private void CheckAttackPoison()
        {
            UWAttackerStats poisoner = new UWAttackerStats(5, 40, 7, 128, 0, 0, false, 0x14);
            UWAttackOutcome hit = new UWAttackOutcome(UWSkillCheck.ResultEnum.Success, UWDefenderKind.Player, 0, 3, 3,
                UWAttackResolution.NoSound, 5, false, UWDamageTypes.Physical, Session.DamagePipeline.CreatureBlow(3, 0, false));
            UWAttackOutcome swallowed = new UWAttackOutcome(UWSkillCheck.ResultEnum.Success, UWDefenderKind.Player, 0, 0, 0,
                UWAttackResolution.NoSound, 5, false, UWDamageTypes.Physical, Session.DamagePipeline.CreatureBlow(0, 0, false));
            UWAttackOutcome miss = new UWAttackOutcome(UWSkillCheck.ResultEnum.Failure, UWDefenderKind.Player, 0, 0, 0, 8, 5,
                false, UWDamageTypes.Physical, UWDamageRequest.CreatureMiss());
            UWAttackOutcome onCreature = new UWAttackOutcome(UWSkillCheck.ResultEnum.Success, UWDefenderKind.Creature, 0, 3, 3,
                UWAttackResolution.NoSound, 5, false, UWDamageTypes.Physical, default);

            ExpectInt("poison: a hit poisons with byte 0x14 & 0xF", Session.AttackResolution.PoisonNibble(poisoner, hit, 0, 0), 4);
            ExpectInt("poison: ... even one the armour swallowed", Session.AttackResolution.PoisonNibble(poisoner, swallowed, 0, 0), 4);
            ExpectInt("poison: a miss does not", Session.AttackResolution.PoisonNibble(poisoner, miss, 0, 0), -1);
            ExpectInt("poison: not at or above the byte", Session.AttackResolution.PoisonNibble(poisoner, hit, 0x14, 0), -1);
            ExpectInt("poison: Poison Resistance rules it out",
                Session.AttackResolution.PoisonNibble(poisoner, hit, 0, UWDamageTypes.Poison), -1);
            ExpectInt("poison: a creature as target is never poisoned",
                Session.AttackResolution.PoisonNibble(poisoner, onCreature, 0, 0), -1);
            ExpectInt("poison: an attacker without a byte does not",
                Session.AttackResolution.PoisonNibble(new UWAttackerStats(5, 40, 7, 128, 0, 0, false), hit, 0, 0), -1);
        }
    }
}
