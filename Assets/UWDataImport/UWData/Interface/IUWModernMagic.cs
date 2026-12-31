#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE MODERN INTERFACE ASKS OF THE MAGIC: the active spells' row (a picture of
    /// SPELLS.GR and a text per place), and the runes, the shelf and the cast: the bag's runes, what could be cast, the
    /// shelf's runes and the two ways to cast.
    /// </summary>
    public interface IUWModernMagic
    {
        /// <summary>Changes whenever the active spells change; the row rebuilds its pictures then.</summary>
        int ActiveSpellVersion { get; }

        int ActiveSpellCount { get; }

        /// <summary>The picture of SPELLS.GR for the spell in a place, -1 for a spell that shows none.</summary>
        int ActiveSpellPicture(int slot);

        /// <summary>The name and state of the spell in a place for the pointer's hover, empty for none.</summary>
        string ActiveSpellText(int slot);

        /// <summary>A click on an active spell: the game names it in its messages.</summary>
        void DescribeActiveSpell(int slot);

        /// <summary>The other button on an active spell ends it, where the game lets it end.</summary>
        void CancelActiveSpell(int slot);

        // ------------------------------------------------- The runes, the shelf and the cast

        /// <summary>Whether the game's rune page stands; while it does not, nothing is chosen, looked at or cast.</summary>
        bool IsReady { get; }

        /// <summary>Another input mode holds the runes (a question, a spell being aimed): no rune click acts.</summary>
        bool IsHeldByAnotherInput { get; }

        /// <summary>How many runes the game has (the tablet's places).</summary>
        int RuneCount { get; }

        /// <summary>The object whose picture a rune shows on the tablet.</summary>
        int RuneObject(int rune);

        /// <summary>The rune is in the character's bag.</summary>
        bool HasRune(int rune);

        /// <summary>Every rune of the sequence is in the bag.</summary>
        bool HasRunes(int sequence);

        /// <summary>The highest circle the character can cast.</summary>
        int Circle { get; }

        /// <summary>Whether the spell could be cast now, and if not why (the skill check still decides).</summary>
        UWSpellCasting.CastCheckEnum CastCheck(int sequence);

        /// <summary>The runes chosen for the next cast, in order; null before the page stands.</summary>
        System.Collections.Generic.IReadOnlyList<int> Shelf { get; }

        void AddToShelf(int rune);

        void PutOnShelf(System.Collections.Generic.IReadOnlyList<int> runes);

        void ClearShelf();

        /// <summary>The other button on a rune of the bag: the game names it.</summary>
        void LookAtRune(int rune);

        /// <summary>Casts what lies on the shelf.</summary>
        void CastShelf();

        /// <summary>Casts a spell by its runes at once (the action bar), the shelf left as it is.</summary>
        void CastSequence(int sequence);

        /// <summary>The spell's picture for the rune panel's list and the action bar: a lasting spell's in SPELLS.GR
        /// as the game shows it among the active spells, a missile's in OBJECTS.GR, else null (UWRunicMagic.TryGetPicture).</summary>
        UWTexture SpellPicture(int sequence);

        /// <summary>Which of the spells the manual does not name the list shows, a bit each in the order of
        /// UWKnowledgeSources.HiddenSpells: those learned in the game, all of them with the player's "show every"
        /// switch or in a game that hides none.</summary>
        int ShownHiddenSpells { get; }
    }
}
