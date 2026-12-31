#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ANVIL ON A CARRIED THING (UseAnvilOn and repair_item, the same in both originals but for the picture and the clock:
    /// uw1 event/WORLDEV.C:666, uw2 :1047): the estimate and its question, the attempt after a yes. The rolls are
    /// UWRepairRules'.
    /// </summary>
    public sealed class UWAnvilRepair
    {
        private readonly UWGameSession _session;

        /// <summary>The anvil's repair of one game session (UWGameSession.AnvilRepair).</summary>
        public UWAnvilRepair(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// THE ESTIMATE is a pure calculation, not a check: durability minus skill plus fifteen, and from that one of five
        /// words from "trivial" to "very difficult" (UWRepairRules.TryGetQuestion). It reveals nothing the player could not
        /// work out themselves and uses nothing up. WHAT CANNOT BE REPAIRED (a durability from 0x80, negative as a signed
        /// number) says "You cannot repair that.". The question is the session's (UWSessionPrompt); nothing while one is up.
        ///
        /// AFTER A YES the first game shows the anvil first: UW.EXE's ItemRepair (UWRepairRules) calls PlayCutscene(0x104) - CS404,
        /// played inside the view window - and only then rolls and prints the result. The second game's
        /// repair_item has no picture (UWUseFacts.AnvilCutscene).
        /// </summary>
        public void Use(UWObject item, IUWUsePort port)
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (port == null || _session.Data == null || vitals == null || _session.Prompt.IsAsking)
                return;

            int skill = vitals.Skills.GetSkill(UWSkill.Repair);

            if (!_session.RepairRules.TryGetQuestion(item, skill, out string? question))
            {
                _session.Presentation.AddGeneralMessage(UWRepairRules.CannotRepairMessageOf(_session.Game.Game));

                return;
            }

            int cutscene = _session.Game.Facts.Use.AnvilCutscene;

            _session.Prompt.Ask(question, yes =>
            {
                if (!yes)
                    return;

                if (cutscene >= 0)
                    _session.Sequence.Play(cutscene, () => Attempt(item, skill, port));
                else
                    Attempt(item, skill, port);
            });
        }

        /// <summary>repair_item after the yes, with the skill of the question (the original hands it in): do_repair's rolls
        /// (UWRepairRules.Attempt), the noise, the time passed, the line, and a destroyed thing leaves the pack.</summary>
        private void Attempt(UWObject item, int skill, IUWUsePort port)
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;
            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (_session.Data == null || vitals == null)
                return;

            UWRepairRules.Result result = _session.RepairRules.Attempt(item, skill);

            // Repairing is loud (playerdat->noise = 0xF).
            vitals.Noise.MakeNoise(UWRepairRules.RepairNoise);

            // A REPAIR TAKES TIME - see UWRepairRules.Attempt for the minutes.
            _session.Game.Player.PassMinutes(_session, result.Minutes);

            if (!string.IsNullOrEmpty(result.Message))
                _session.Presentation.AddMessage(result.Message);

            if (inventory == null)
                return;

            // A destroyed item leaves the inventory as a whole, via RemoveItem, which also finds it inside closed containers.
            // TryConsumeOne would count enchanted armour down instead of removing it: its quantity bit is set and the field
            // holds a special link of 512 or more, so the item would stay on the paper doll.
            if (result.Destroyed)
                inventory.RemoveItem(item);

            inventory.NotifyChanged();
        }
    }
}
