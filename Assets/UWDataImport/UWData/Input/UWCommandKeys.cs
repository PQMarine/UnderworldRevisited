#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE COMMAND ICONS' FUNCTION KEYS, F1 to F6 (init_player's key table, uw1 and uw2 game/PLAYER.C): each game has them in the
    /// order its own icons stand in - the first game's column from top to bottom, the second game's bar row by row. F7 to
    /// F10 are the same in both. The modern scheme has no command icons; there F1 opens the game menu in both games.
    /// They are the built-in keys: a key the player chose replaces them (UWKeyBindings).
    /// </summary>
    public sealed class UWCommandKeys
    {
        /// <summary>The function key that opens the game menu in the modern scheme.</summary>
        private const int ModernOptionsKey = 1;

        /// <summary>The acts on F1 to F6.</summary>
        private readonly UWAct[] _acts;

        private UWCommandKeys(params UWAct[] acts)
        {
            _acts = acts;
        }

        /// <summary>uw1 game/PLAYER.C:247-252: options, talk, get, look, fight, use.</summary>
        public static readonly UWCommandKeys Uw1 = new UWCommandKeys(UWAct.KeyOptions, UWAct.KeyTalk, UWAct.KeyGet, UWAct.KeyLook,
            UWAct.KeyFight, UWAct.KeyUse);

        /// <summary>uw2 game/PLAYER.C:241-246: fight, use, get, talk, look, options.</summary>
        public static readonly UWCommandKeys Uw2 = new UWCommandKeys(UWAct.KeyFight, UWAct.KeyUse, UWAct.KeyGet, UWAct.KeyTalk,
            UWAct.KeyLook, UWAct.KeyOptions);

        /// <summary>The number of the act's function key, 1 for F1; 0 for an act that is no command.</summary>
        public int KeyOf(UWAct act, bool modernScheme)
        {
            return modernScheme && act == UWAct.KeyOptions ? ModernOptionsKey : Array.IndexOf(_acts, act) + 1;
        }
    }
}
