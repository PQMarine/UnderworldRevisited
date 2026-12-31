#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE PLAYER'S HOST RUNS, ONCE FOR BOTH GAMES: the pieces of
    /// the two hosts' sequences (the first game's and the second game's) that are the same in both.
    /// </summary>
    public sealed class UWPlayerHostRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.PlayerHostRules).</summary>
        public UWPlayerHostRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// THE LEVEL'S SHARE OF THE FIVE-MINUTE BLOCK (the vitals' FiveMinuteBlockDue; duration_check, uw1 every 24th
        /// player tick, uw2 PLAYTIME.C:139 every 30th), in duration_check's order: the wandering monsters' one-in-four
        /// roll (DoWanderingMonsters(1), the respawner with its distance test), then the creatures' checkup
        /// (UWLevelExit.YearlyCheckup, yearly_checkup). Nothing without a level - no roll is drawn then.
        /// </summary>
        public void FiveMinuteBlock(IUWWorld? world)
        {
            if (world == null || world.Level == null)
                return;

            if (_session.RespawnRules.RollOpportunity())
                world.Creatures.Respawn(false);

            _session.LevelExit.YearlyCheckup(world.Tiles);
        }

        /// <summary>
        /// THE STATUS ANEW (FixPlayerEquips' numbers): armour, protection, magic light, the motion's abilities,
        /// the immunities and the curse's dice from what is worn and what is cast (UWArmourProtection.Compute), and
        /// the stealth of the worn things onto the vitals at once, as the original's status pass lowers its two bytes
        /// (ApplyDefenceStealthBonuses_ovr133_65D). Where the light and the motion's abilities go is the caller's -
        /// the scene's lighting and movement, in the first game the maze navigation too.
        ///
        /// The objects are handed in, not taken from the session's player: the first game's first refresh runs while
        /// its character is being set up, before its inventory is the session's.
        /// </summary>
        public void ComputeStatus(UWPlayerVitals? vitals, UWInventoryModel? inventory, DataImport data,
            UWArmourProtection.Status status)
        {
            if (vitals == null)
                return;

            _session.ArmourProtection.Compute(inventory, data, vitals.Spells.ActiveSpells, status);
            vitals.Noise.StealthBonus = status.StealthBonus;
        }

        /// <summary>
        /// THE CURSE STRIKES ON THE ORIGINAL'S STATUS PASS (FixPlayerEquips to player_affected_by class 9 to backfire,
        /// uw1 PLAYDATA.C and SPELLS.C, the same in uw2): the worn curses' summed dice through the damage pipeline,
        /// after the status was made anew. Without a curse the request asks for no dice and the pipeline does nothing
        /// (UWDamageRule.Backfire).
        /// </summary>
        public void StrikeWornCurse(UWPlayerVitals? vitals, UWArmourProtection.Status status)
        {
            if (vitals == null || status == null)
                return;

            _session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(status.CurseDice));
        }

        /// <summary>
        /// THE PLAYER TICKS THAT CAME DUE: each runs the vitals' tick (UWPlayerVitals.RunGameTick, with the
        /// immunities as the status has them at that tick - a tick may end a spell and the status be made anew before
        /// the next) and then the carried lights burn on the same tick and its counter (duration_check, uw1
        /// PlayerUpdates_seg028_2985_13D, uw2 PLAYTIME.C:88).
        /// </summary>
        public void RunPlayerTicks(int ticks, UWPlayerVitals? vitals, UWArmourProtection.Status status,
            UWInventoryModel? inventory)
        {
            if (vitals == null || status == null)
                return;

            for (int tick = 0; tick < ticks; tick++)
            {
                vitals.RunGameTick(status.DamageTypeProof);

                if (inventory != null)
                    inventory.BurnTick(1, vitals.TickInCycle);
            }
        }
    }
}
