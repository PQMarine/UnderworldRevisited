#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF THE CREATURES' RULES WHERE THE GAMES PART, after Underworld Exhumed's list of
    /// differences ("AI and critters"). The numbers that differ (the path flood of 32 or 40 steps, the owners'
    /// races, the corpse's chance) are rule set entries; what only one game has (UW1's guards of
    /// Tybal, UW2's held goal 15 and its talkers turning guard) comes with that game's variant or
    /// system.
    /// </summary>
    public interface IUWCritterVariant
    {
        /// <summary>Whether a creature that bumped into a closed door and did not give up on the roll
        /// tries to open it (UW1: only a hostile one, PATHFIND.C:1154; UW2: any, except on level 10,
        /// PATHFIND.C:1282 and :1394).</summary>
        bool TriesDoor(int attitude);

        /// <summary>Whether a creature that tries a door may open it on this level (1-based): try_to_open_door returns at
        /// once on UW2's level 10, the Prison Tower's second, where no creature opens a door (uw2 critter/PATHFIND.C:1394).
        /// The creature is then neither blocked nor through: it bumps on.</summary>
        bool MayOpenDoorsOn(int dungeonLevel);

        /// <summary>The sound a dying creature cries, or -1 for none (UW1: effect 6 when the row's byte
        /// 8 says so, AI.C:1441; UW2: one of four by the death kind, AI.C:1437).</summary>
        int DeathCry(UWObjectClassProperties.Critter row);

        /// <summary>A walking creature's footstep on an odd frame (1 or 3) by its row's category, or -1 for none. UW1:
        /// 1 effects 1 and 2, 2 0x17, 3 5, 4 0x0E, 5 0x0D (53431-53500); UW2 (AI.C:1179): 1 0x5A and 0x5B, 2 0x17, 3 0x27,
        /// 4 0x0E, 5 0x0D, 6 0x2F and 0x30, 7 0x1D.</summary>
        int FootstepSound(int category, int frame);

        /// <summary>Whether a combat request leaves the playing theme alone (the combat timer still starts anew). UW1:
        /// theme 6 while 5 to 7 plays (53136-53160); UW2: a swing while 2 to 4 plays (AI.C:1123) - a blow's request
        /// always goes to set_new_music (AI.C:1517-1519).</summary>
        bool KeepsPlayingTheme(int requested, int playing, bool swing);

        /// <summary>The brain's animation slot for what the record holds (UW1: the same number; UW2: a
        /// sequence, AI.C). castSlot is the record's spell slot (OBJ_CAST): the second game's sequence 6 is a
        /// shot when it is 0 and a cast otherwise (AI.C:1137).</summary>
        int SlotOfRecord(int raw, int castSlot);

        /// <summary>Whether a whoami's death has a case of its own (UWSpecialDeaths for the first game; the second
        /// game's numbers are other people, its death_check is still to come).</summary>
        bool HasSpecialDeath(int whoami);

        /// <summary>The special death itself (the first game's SpecialDeathCases, UWSpecialDeaths; the second game's
        /// death_check, UWSpecialDeathsUw2) for the creature behind creature at this stage. False refuses a death while
        /// dying. afterTalk is non-null when a conversation was opened: what follows it once it is over.</summary>
        bool ApplySpecialDeath(UWGameSession session, UWCreatureRef creature, UWSpecialDeaths.Stage stage, IUWWorld? world, out System.Action? afterTalk);

        /// <summary>The blood of a creature's table index, -1 for none (build_corpse: 0xD8 + n in the first game,
        /// 0xD9 + n in the second).</summary>
        int BloodObject(int bloodIndex);

        /// <summary>Whether a corpse stays whatever the roll said (the second game's eighth world).</summary>
        bool CorpseAlways(int dungeonLevel);

        /// <summary>What the record holds for a slot of the brain.</summary>
        int RecordOfSlot(int slot);

    }

    /// <summary>
    /// The creatures' facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWCritterVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWCritterFacts
    {
        public UWCritterFacts(int combatTheme, int foeHurtTheme, bool countsDownHeldGoal, bool timePassKeepsTalkerFacing, int theftClearOwnerLimit, bool theftClearsContents, bool knightsForgiveTheft, bool resistancesFromCommonTable, bool keepsSchedules)
        {
            CombatTheme = combatTheme;
            FoeHurtTheme = foeHurtTheme;
            CountsDownHeldGoal = countsDownHeldGoal;
            TimePassKeepsTalkerFacing = timePassKeepsTalkerFacing;
            TheftClearOwnerLimit = theftClearOwnerLimit;
            TheftClearsContents = theftClearsContents;
            KnightsForgiveTheft = knightsForgiveTheft;
            ResistancesFromCommonTable = resistancesFromCommonTable;
            KeepsSchedules = keepsSchedules;
        }

        /// <summary>The combat theme a creature's swing at the player and a blow by the player ask for (UW1 6, UW2 3,
        /// MUSIC_COMBAT; UW2 plan phase 5 part B).</summary>
        public int CombatTheme { get; }

        /// <summary>The theme of a blow by the player that leaves the creature below a quarter (hp * 64 / (vitality + 1)
        /// under 16): UW1 5, UW2 2 (MUSIC_FOE_HURT, AI.C:1517).</summary>
        public int FoeHurtTheme { get; }

        /// <summary>Whether goal 15 is the held goal that counts its target down and then lets go (UW2 AI.C case 15,
        /// Paralyze's sp_hold); the first game only sets the interval.</summary>
        public bool CountsDownHeldGoal { get; }

        /// <summary>Whether time passing (a level left, a night) leaves a creature that comes to talk (goal 10) facing as it
        /// was (UW2 up_crit, CRITTIME.C:157); the first game turns every creature.</summary>
        public bool TimePassKeepsTalkerFacing { get; }

        /// <summary>player_grabbed's clearing (UWTheftRules): the stolen thing's owner is cleared while
        /// owner &amp; 0x1F is at most this - the first game 0x1B, the second 0x1D (critter/CRITTIME.C player_grabbed).</summary>
        public int TheftClearOwnerLimit { get; }

        /// <summary>Whether player_grabbed also clears the owners of a stolen container's contents (the second game's
        /// clear_owner; the first game leaves them).</summary>
        public bool TheftClearsContents { get; }

        /// <summary>Whether the knights mind no theft of theirs once the player is one of them (the first game's
        /// critter_get_told: owner 0x0D with quest 32 at 3 or more; the second game has no such exception).</summary>
        public bool KnightsForgiveTheft { get; }

        /// <summary>Whether a creature's body takes its resistances from COMOBJ (the first game; the second game's are none,
        /// UWCreatureMaking).</summary>
        public bool ResistancesFromCommonTable { get; }

        /// <summary>The creatures keep the day's schedules of SCD.ARK (the second game).</summary>
        public bool KeepsSchedules { get; }
    }
}
