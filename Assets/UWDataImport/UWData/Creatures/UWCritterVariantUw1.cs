#nullable enable


namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S CREATURE STEPS: the steps of UWCritterBrain where the two games part, as the first game has them.
    /// </summary>
    public sealed class UWCritterVariantUw1 : IUWCritterVariant
    {
        /// <summary>Only a hostile creature tries a door it bumped into; any other stands blocked.</summary>
        public bool TriesDoor(int attitude)
        {
            return attitude == UWNpc.AttitudeHostile;
        }

        public bool MayOpenDoorsOn(int dungeonLevel) => true;

        public int FootstepSound(int category, int frame)
        {
            switch (category)
            {
                case 1: return frame == 1 ? 1 : 2;
                case 2: return 0x17;
                case 3: return 5;
                case 4: return 0x0E;
                case 5: return 0x0D;
                default: return -1;
            }
        }

        public bool KeepsPlayingTheme(int requested, int playing, bool swing)
        {
            return requested == UWCritterRules.CombatTheme
                && playing >= UWMusicSelector.FirstCombatTheme && playing <= UWMusicSelector.LastCombatTheme;
        }

        /// <summary>The death sound when the row's byte 8 low three bits are 1.</summary>
        public int DeathCry(UWObjectClassProperties.Critter row)
        {
            return (row.RowByte(8) & 7) == 1 ? UWCritterRules.DeathSound : -1;
        }

        public int BloodObject(int bloodIndex)
        {
            return UWCritterCombat.GetBloodObjectId(bloodIndex);
        }

        public bool CorpseAlways(int dungeonLevel)
        {
            return false;
        }

        public bool HasSpecialDeath(int whoami)
        {
            return UWSpecialDeaths.HasSpecialDeath(whoami);
        }

        /// <summary>SpecialDeathCases: its talks refuse the death, nothing follows them.</summary>
        public bool ApplySpecialDeath(UWGameSession session, UWCreatureRef creature, UWSpecialDeaths.Stage stage, IUWWorld? world, out System.Action? afterTalk)
        {
            afterTalk = null;

            int whoami = creature.Npc != null ? creature.Npc.WhoAmI : 0;

            return session.SpecialDeaths.Apply(whoami, stage, world, creature);
        }

        public int SlotOfRecord(int raw, int castSlot)
        {
            return raw;
        }

        public int RecordOfSlot(int slot)
        {
            return slot;
        }

        /// <summary>This game's UWCritterFacts.</summary>
        public static readonly UWCritterFacts Facts = new UWCritterFacts(
            combatTheme: UWCritterRules.CombatTheme,
            foeHurtTheme: UWCritterRules.HurtCombatTheme,
            countsDownHeldGoal: false,
            timePassKeepsTalkerFacing: false,
            theftClearOwnerLimit: UWCritterRules.TheftOwnerClearLimit,
            theftClearsContents: false,
            knightsForgiveTheft: true,
            resistancesFromCommonTable: true,
            keepsSchedules: false);
    }
}
