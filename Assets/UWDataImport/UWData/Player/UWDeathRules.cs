#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT BECOMES OF THE PLAYER AT ZERO HIT POINTS (player_is_dead, UnderworldExhumed
    /// game/SKILLS.C, with do_resurrect beside it; UW.EXE DeathAndResurrection_ovr143_1610 and
    /// Resurrection_ovr143_1521). Engine-free: the vitals raise UWPlayerVitals.Died on the
    /// crossing and the session's death step acts on it (UWGameSession.StepDeath).
    ///
    ///   Talisman counter (quest 36) is 0     vitality 4, no death (UW.EXE checks PLAYER.DAT 0x6D).
    ///   Silver tree planted, not on level 9  resurrection at the tree.
    ///   Otherwise                            final death.
    /// </summary>
    public sealed class UWDeathRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.DeathRules).</summary>
        public UWDeathRules(UWGameSession session)
        {
            _session = session;
        }

        public enum Outcome
        {
            /// <summary>The last talisman is gone: the player cannot die and keeps 4 hit points.</summary>
            Spared,

            /// <summary>Death, then back at the silver tree.</summary>
            Resurrect,

            /// <summary>The end (real_death(1)).</summary>
            Final
        }

        /// <summary>Vitality set when the talisman counter is 0 instead of dying.</summary>
        public const int SparedVitality = 4;

        /// <summary>Death costs an eighth of the experience (player_get_exp(-(exp >> 3))).</summary>
        public const int ExperienceLossShift = 3;

        /// <summary>Up to this maximum the resurrection restores all of it (avghit > 8, max_mana > 8).</summary>
        public const int FullRestoreLimit = 8;

        /// <summary>
        /// The decision: talismans is quest flag 36 (the talismans still to destroy), treeLevel
        /// the silver tree's level, 1-based and 0 for none (player->tree), levelIndex the level the
        /// player died on, 0-based, levelCount the levels there are. A tree level beyond them
        /// counts as none.
        /// </summary>
        public Outcome Decide(int talismans, int treeLevel, int levelIndex, int levelCount)
        {
            if (talismans == 0)
                return Outcome.Spared;

            if (treeLevel > 0 && treeLevel <= levelCount && levelIndex != _session.Rules.Levels.Void)
                return Outcome.Resurrect;

            return Outcome.Final;
        }

        /// <summary>The experience a death takes.</summary>
        public static int ExperienceLoss(int experience)
        {
            return experience >> ExperienceLossShift;
        }

        /// <summary>The hit points after the resurrection: the maximum less 2 and rand() * 3 / 0x8000
        /// (0 to 2), all of it up to 8 (do_resurrect). Draws only above 8.</summary>
        public int ResurrectionHitPoints(int maxHitPoints)
        {
            return maxHitPoints > FullRestoreLimit ? maxHitPoints - 2 - _session.Random.Next(3) : maxHitPoints;
        }

        /// <summary>The mana after the resurrection: the maximum less an eighth and 2, all of it up
        /// to 8 (do_resurrect).</summary>
        public static int ResurrectionMana(int maxMana)
        {
            return maxMana > FullRestoreLimit ? maxMana - (2 + (maxMana / 8)) : maxMana;
        }
    }
}
