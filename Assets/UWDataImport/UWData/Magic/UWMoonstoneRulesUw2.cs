#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S MOONSTONES (two places in the player's record), sharing the stone test of UWMoonstoneRules.
    /// </summary>
    public sealed class UWMoonstoneRulesUw2
    {
        private readonly UWPlayerRecordUw2 _record;

        internal UWMoonstoneRulesUw2(UWPlayerRecordUw2 record)
        {
            _record = record;
        }

        /// <summary>
        /// THE SECOND GAME KEEPS TWO (player->moonstones[0..1]): putting a thing holding a
        /// moonstone into the world (DoSpecialActions' 0x17 after ReturnObject, uw2 inv/BAGS.C) writes the level into the
        /// first empty place; taking one from the world (player_3dget, ui/INTERACT.C) clears the first place holding this
        /// level. Gate Travel reads them (UWExtraSpellRulesUw2).
        /// </summary>
        public void OnPutIntoWorld(UWObject item, int dungeonLevel)
        {
            if (!UWMoonstoneRules.IsOrContainsMoonstone(item))
                return;

            for (int at = 0; at < UWPlayerRecordUw2.MoonstoneCount; at++)
                if (_record.Moonstone(at) == 0)
                {
                    _record.SetMoonstone(at, dungeonLevel);

                    return;
                }
        }

        /// <summary>The second game's take from the world: the first place holding this level is cleared.</summary>
        public void OnTakenFromWorld(UWObject item, int dungeonLevel)
        {
            if (!UWMoonstoneRules.IsOrContainsMoonstone(item))
                return;

            for (int at = 0; at < UWPlayerRecordUw2.MoonstoneCount; at++)
                if (_record.Moonstone(at) == dungeonLevel)
                {
                    _record.SetMoonstone(at, 0);

                    return;
                }
        }
    }
}
