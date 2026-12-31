#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// QUEST THINGS THE ORIGINAL FORGOT TO PROTECT (a deviation, under the Game option "Fix bugs of the original";
    /// UWRulesDeviations.QuestThingsProtected). Word 0 bit 13 keeps a loose thing from every blow, from water and from lava
    /// (damage_object, chkTenacious), and the original's data sets it on the quest things that are not indestructible by their
    /// quality class: the horn, Mors Gotha's book, the amethyst rod. Two of the second game have neither
    /// (UWObjectFacts.UnprotectedQuestThings): the delgnigzator on level 34, the only one in the game, and Altara's rod, which
    /// her conversation makes once out of three other things. Once broken or sunk they are gone for good.
    ///
    /// OURS GIVES THEM THE BIT, so every rule that asks it spares them as it spares the others: a level's as it is built, the
    /// carried ones as they arrive in a level, a new one as the partner makes it. The bit goes into the save like any other of
    /// the thing's, and the original honours it there.
    ///
    /// Not among them: the djinn's bottle, which is there to be broken.
    /// </summary>
    public sealed class UWQuestThingGuard
    {
        /// <summary>The deviation's default (UWRulesDeviations.QuestThingsProtected).</summary>
        public const bool QuestThingsProtectedApplied = true;

        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.QuestThingGuard).</summary>
        public UWQuestThingGuard(UWGameSession session)
        {
            _session = session;
        }

        private IReadOnlyList<int> Kinds => _session.Game.Facts.Objects.UnprotectedQuestThings;

        private bool IsActive => Kinds.Count > 0 && _session.Rules.Deviations.QuestThingsProtected;

        /// <summary>The things lying in a level, contents included.</summary>
        public void ProtectIn(UWLevel level)
        {
            if (!IsActive)
                return;

            foreach (UWObject item in UWObjectLimitRules.LyingObjects(level))
                Protect(item);
        }

        /// <summary>Carried things, contents included.</summary>
        public void ProtectCarried(IEnumerable<UWObject?>? roots)
        {
            if (!IsActive)
                return;

            foreach (UWObject item in UWObjectLimitRules.WithContents(roots))
                Protect(item);
        }

        /// <summary>One thing, when it is of such a kind.</summary>
        public void Protect(UWObject item)
        {
            if (!IsActive)
                return;

            foreach (int kind in Kinds)
                if (item.ID == kind)
                    item.DoorDirection = true;
        }
    }
}
