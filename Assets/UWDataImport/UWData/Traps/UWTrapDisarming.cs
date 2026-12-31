#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Detecting and disarming the trap on an object (reference: trapdisarming). Engine-free;
    /// the use (UWSessionUse) has the question and fires the trap when an attempt sets it off.
    /// </summary>
    public sealed class UWTrapDisarming
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TrapDisarming).</summary>
        public UWTrapDisarming(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>String block 1: "You found a trap!  Do you wish to try to disarm it?"</summary>
        public const int TrapFoundMessage = 99;

        // The three disarm messages are NOT in STRINGS.PAK, but in UW.EXE - just like the missing
        // ammunition. The reference names numbers in string block 1 for them, where our entries are
        // empty. They are in the game binary, including the original's typo: "dearmed"
        // instead of "disarmed". The UWText ids are msg.trap.disarmed, .set_off and .failed
        // (DisarmedMessage, SetOffMessage, FailedMessage).

        /// <summary>The spell Remove Trap searches and disarms with this skill.</summary>
        public const int SpellTrapSkill = 45;

        /// <summary>The outcome of an attempt.</summary>
        public struct Result
        {
            /// <summary>The line for the scroll.</summary>
            public string Message;

            /// <summary>A critical failure: the trap goes off on the object's tile.</summary>
            public UWObject TrapToFire;

            /// <summary>The trigger between item and trap, or null when the trap hangs directly -
            /// see UWTrapRules.SetOffDisarmableTrap.</summary>
            public UWObject? TriggerToFire;
        }

        /// <summary>
        /// Is a trap noticed when looking?
        ///
        /// THE CHECK IS SEARCH against eight (reference: trapdisarming.DetectTrapTrigger and
        /// DoTrapSkillCheck). If you spot it, the original asks whether you want to disarm it
        /// - with a pre-typed "Yes".
        ///
        /// Detection happens ANEW EACH TIME. Whoever notices nothing can look again; there is no
        /// memory list.
        /// </summary>
        public bool Detect(UWObject target, List<UWObject?>? masterlist, int searchSkill)
        {
            UWObject? trap;
            UWObject? trigger;

            if (target == null || masterlist == null
                || !UWObjectMechanics.TryFindDisarmableTrap(target, masterlist, out trap, out trigger))
                return false;

            return UWSkillCheck.IsSuccess(_session.SkillCheck.Check(searchSkill, _session.Game.Player.TrapDetectTarget(_session.PlayerState)));
        }

        /// <summary>
        /// The spell Remove Trap (reference: trapdisarming.TrapDisarmSpell).
        ///
        /// IT DOES NOT ASK AND ROLLS WITH FIXED VALUES: 45 for detecting, 45 for
        /// disarming (obj_spells, UnderworldExhumed SPELLS.C). Against the target 8, skill_check
        /// (SKILLCHK.C) adds 0 to 30 to 37 and always grades it 2: the spell never fails and never
        /// sets the trap off.
        ///
        /// Returns false if no trap hangs on the target at all, or the spell does not find it -
        /// then the caller reports "The spell has no discernable effect.".
        /// </summary>
        public bool SpellFinds(UWObject target, List<UWObject?>? masterlist)
        {
            return Detect(target, masterlist, SpellTrapSkill);
        }

        /// <summary>
        /// The disarm attempt: Traps skill against eight.
        ///
        ///   success          the trap is gone
        ///   failure          nothing happens
        ///   critical failure the trap goes off (Result.TrapToFire)
        ///
        /// THE CHAIN IS DISARMED, not the trap itself: DefuseTrap_sub_8E27D clears the whole chain
        /// under the item's special link (see ClearObjectChain_seg027_772 on word +6), trigger and
        /// trap alike - so the item's special link goes to 0 either way.
        /// </summary>
        public Result Disarm(UWObject target, UWLevel? level, int trapsSkill)
        {
            Result result = new Result();

            UWObject? trap;
            UWObject? trigger;

            if (level == null
                || !UWObjectMechanics.TryFindDisarmableTrap(target, level.Masterlist, out trap, out trigger))
                return result;

            UWSkillCheck.ResultEnum checkResult = _session.SkillCheck.Check(trapsSkill, _session.Game.Player.TrapDisarmTarget(_session.PlayerState));

            if (UWSkillCheck.IsSuccess(checkResult))
            {
                ClearChain(target, level);

                result.Message = DisarmedMessage(trap.ID, target.ID);

                return result;
            }

            if (checkResult == UWSkillCheck.ResultEnum.CriticalFailure)
            {
                result.Message = SetOffMessage(trap.ID);
                result.TrapToFire = trap;
                result.TriggerToFire = trigger;

                return result;
            }

            result.Message = FailedMessage;

            return result;
        }

        /// <summary>
        /// Remove Trap on a CARRIED thing (obj_spells' case 3, uw1 combat/SPELLS.C:737-739): found with
        /// 45 and disarmed with 45 as in the world (SpellFinds), which never fails. The thing's special chain is cleared
        /// as DefuseTrap clears it. Null when it holds no trap: the original prints nothing then.
        /// </summary>
        public string? RemoveCarriedTrapWithSpell(UWObject item)
        {
            if (!UWObjectMechanics.TryFindDisarmableTrap(item, null, out UWObject? trap, out _))
                return null;

            if (!UWSkillCheck.IsSuccess(_session.SkillCheck.Check(SpellTrapSkill, _session.Game.Player.TrapDetectTarget(_session.PlayerState)))
                || !UWSkillCheck.IsSuccess(_session.SkillCheck.Check(SpellTrapSkill, _session.Game.Player.TrapDisarmTarget(_session.PlayerState))))
                return null;

            item.Contents.Clear();

            return DisarmedMessage(trap.ID, item.ID);
        }

        /// <summary>"The arrow trap on the chest was successfully dearmed." - the trap's name
        /// (GetTrapName; nominative) and the target's (dative), the frame msg.trap.disarmed.</summary>
        public string DisarmedMessage(int trapId, int targetId)
        {
            return _session.Texts.Sentence("msg.trap.disarmed", _session.Texts.TheObject(trapId, UWGrammarCase.Nominative),
                _session.Texts.TheObject(targetId, UWGrammarCase.Dative));
        }

        /// <summary>"Your bumbling attempts have set off the arrow trap" - without a full stop, as
        /// UW.EXE has it; the trap in the accusative.</summary>
        public string SetOffMessage(int trapId)
        {
            return _session.Texts.Sentence("msg.trap.set_off", _session.Texts.TheObject(trapId, UWGrammarCase.Accusative));
        }

        /// <summary>"Unable to defuse trap."</summary>
        public static string FailedMessage => UWText.T("msg.trap.failed");

        /// <summary>
        /// See ClearObjectChain_seg027_772 on the item's special link (UWTrapChainRemoval): the trap and
        /// what hangs behind it leave the level, their static slots go back on the free list.
        /// In the original after a successful disarm the potion's special link is 0 and the trap's slot is free.
        /// This is the original's routine itself, shared with the one-shot trigger cleanup; a trigger in
        /// between goes as ovr153_135C has it.
        /// </summary>
        private static void ClearChain(UWObject item, UWLevel level)
        {
            new UWTrapChainRemoval(level, UWGameProfiles.Uw1).ClearSpecialChain(item);
        }

        /// <summary>
        /// What the trap is called in the message: its object name, get_name in RemoveTrap
        /// (UnderworldExhumed SKILLS.C) - so a poisoning damage trap is a "damage trap" too. The
        /// "poison trap" naming of a damage trap with the owner field set is UW2's.
        /// </summary>
        public string GetTrapName(UWObject trap)
        {
            return _session.Texts.ObjectName(trap.ID);
        }
    }
}
