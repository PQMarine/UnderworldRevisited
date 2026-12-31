#nullable enable


namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CREATURE STEPS (UW2 plan phase 4), from Underworld Exhumed's uw2 critter/AI.C and PATHFIND.C.
    /// The brain is the first game's and writes its animation slots; the second game's record holds a sequence
    /// instead (0 stand, 1 walk, 2 combat stance, 3 to 5 the attacks, 6 cast or shoot, 7 die), so the two are put into
    /// each other at the record.
    /// </summary>
    public sealed class UWCritterVariantUw2 : IUWCritterVariant
    {
        /// <summary>up_crit (uw2 CRITTIME.C:157) leaves a creature that comes to talk facing as it was.</summary>

        private const int FirstBloodObjectId = 0xD9;

        private const int LevelsPerWorld = 8;

        private const int CorpseWorld = 7;

        private const int SequenceStand = 0;

        private const int SequenceWalk = 1;

        private const int SequenceCombat = 2;

        private const int SequenceFirstAttack = 3;

        private const int SequenceCast = 6;

        private const int SequenceDie = 7;

        /// <summary>Any creature tries the door (PATHFIND.C:1282); level 10's exception is MayOpenDoorsOn.</summary>
        public bool TriesDoor(int attitude)
        {
            return true;
        }

        /// <summary>The Prison Tower's second level (10): no creature opens a door (PATHFIND.C:1394).</summary>
        public const int NoDoorsLevel = 10;

        public bool MayOpenDoorsOn(int dungeonLevel) => dungeonLevel != NoDoorsLevel;

        /// <summary>crit_die (AI.C:1437, UW2 plan phase 5 part B): the death kind, the row's byte 8 low three bits - 0
        /// silent, 2, 3 and 4 the effects 0x22, 0x23 and 0x24, 1 and the rest effect 6. The original reads the kind of
        /// the creature last damaged (victim, set in damage_critter), which is the dying one on every blow's path.</summary>
        public int DeathCry(UWObjectClassProperties.Critter row)
        {
            switch (row.DeathSound)
            {
                case 0:
                    return -1;

                case 2:
                    return 0x22;

                case 3:
                    return 0x23;

                case 4:
                    return 0x24;

                default:
                    return UWCritterRules.DeathSound;
            }
        }

        /// <summary>critter_ai's step sound (AI.C:1179). Category 3 plays effect 0x27, which the second game plays on the
        /// AdLib; the first game's table would give category 3 effect 5, a heavy water landing as a sample.</summary>
        public int FootstepSound(int category, int frame)
        {
            switch (category)
            {
                case 1: return frame == 1 ? UWSoundsDat.AliasOfFirst : frame == 3 ? UWSoundsDat.AliasOfSecond : -1;
                case 2: return 0x17;
                case 3: return 0x27;
                case 4: return 0x0E;
                case 5: return 0x0D;
                case 6: return frame == 1 ? 0x2F : frame == 3 ? 0x30 : -1;
                case 7: return frame == 1 || frame == 3 ? 0x1D : -1;
                default: return -1;
            }
        }

        public bool KeepsPlayingTheme(int requested, int playing, bool swing)
        {
            return swing && UWMusicSelectorUw2.IsCombat(playing);
        }

        /// <summary>uw2 critter/PATHFIND.C:151.</summary>
        public int BloodObject(int bloodIndex)
        {
            return bloodIndex <= 0 ? -1 : FirstBloodObjectId + bloodIndex;
        }

        /// <summary>uw2 critter/PATHFIND.C:161, the roll is drawn all the same.</summary>
        public bool CorpseAlways(int dungeonLevel)
        {
            return (dungeonLevel - 1) / LevelsPerWorld == CorpseWorld;
        }

        /// <summary>death_check is asked for every creature (G6 part 2): mode 1 at the end of every death, mode 0 for one
        /// with a whoami (the brain's own test, go_into_dying_sequence).</summary>
        public bool HasSpecialDeath(int whoami)
        {
            return true;
        }

        /// <summary>death_check (UWSpecialDeathsUw2) through the world's schedule host; without one the death goes on.</summary>
        public bool ApplySpecialDeath(UWGameSession session, UWCreatureRef creature, UWSpecialDeaths.Stage stage, IUWWorld? world, out System.Action? afterTalk)
        {
            afterTalk = null;

            return world == null || session.SpecialDeathsUw2.Check(creature, stage == UWSpecialDeaths.Stage.Dead ? 1 : 0, session.SchedulesUw2.Host(), out afterTalk);
        }

        /// <summary>
        /// SEQUENCE 6 IS A SHOT OR A CAST BY OBJ_CAST (AI.C:1136-1144: 0 fires arms[0]'s missile, else casts that
        /// spell slot). The record's slot decides which one the creature does on its next update.
        /// </summary>
        public int SlotOfRecord(int raw, int castSlot)
        {
            switch (raw)
            {
                case SequenceStand:
                    return UWCritterBrain.AnimStanding;
                case SequenceWalk:
                    return UWCritterBrain.AnimWalking;
                case SequenceCombat:
                    return UWCritterBrain.AnimCombatIdle;
                case SequenceCast:
                    return castSlot != 0 ? UWCritterBrain.AnimSpell : UWCritterBrain.AnimMissile;
                case SequenceDie:
                    return UWCritterBrain.AnimDying;
                default:
                    return raw >= SequenceFirstAttack && raw < SequenceCast ? UWCritterBrain.AnimBash + (raw - SequenceFirstAttack) : UWCritterBrain.AnimStanding;
            }
        }

        /// <summary>AI.C case 15: speed 0, the gtarg one less a step, at 0 the goal is let go.</summary>

        public int RecordOfSlot(int slot)
        {
            switch (slot)
            {
                case UWCritterBrain.AnimStanding:
                    return SequenceStand;
                case UWCritterBrain.AnimWalking:
                    return SequenceWalk;
                case UWCritterBrain.AnimCombatIdle:
                case UWCritterBrain.AnimBackOff:
                    return SequenceCombat;
                case UWCritterBrain.AnimMissile:
                case UWCritterBrain.AnimSpell:
                    return SequenceCast;
                case UWCritterBrain.AnimDying:
                    return SequenceDie;
                default:
                    return slot >= UWCritterBrain.AnimBash && slot < UWCritterBrain.AnimMissile
                        ? SequenceFirstAttack + ((slot - UWCritterBrain.AnimBash) % (SequenceCast - SequenceFirstAttack)) : SequenceStand;
            }
        }

        /// <summary>This game's UWCritterFacts.</summary>
        public static readonly UWCritterFacts Facts = new UWCritterFacts(
            combatTheme: UWMusicSelectorUw2.CombatTheme,
            foeHurtTheme: UWMusicSelectorUw2.FoeHurtTheme,
            countsDownHeldGoal: true,
            timePassKeepsTalkerFacing: true,
            theftClearOwnerLimit: UWCritterRules.TheftOwnerClearLimitUw2,
            theftClearsContents: true,
            knightsForgiveTheft: false,
            resistancesFromCommonTable: false,
            keepsSchedules: true);
    }
}
