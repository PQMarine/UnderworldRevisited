#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE MODERN INTERFACE ASKS OF THE CHARACTER: the numbers its windows show and what a click on them
    /// says. It grows by what the windows ask, no further.
    /// </summary>
    public interface IUWModernCharacter
    {
        int HitPoints { get; }

        int MaxHitPoints { get; }

        int Mana { get; }

        int MaxMana { get; }

        /// <summary>A click on a flask: the game says what the classic frame's flask says (how poisoned and the
        /// vitality, or the mana) in its own message lines.</summary>
        void DescribeFlask(UWClickRules.FlaskPart part);

        /// <summary>A click on the heading or the compass: the game reports the character's state in its
        /// messages, as the classic compass's click does.</summary>
        void ReportStatus();

        /// <summary>A character is loaded (the weight in the pack shows only then).</summary>
        bool IsLoaded { get; }

        /// <summary>The most the character carries, in tenths of a stone: the weight left on the character page and
        /// the backpack window's load.</summary>
        int MaxLoad { get; }

        /// <summary>Fills a page's sheet with the character as it is now - name, class, level, the attributes,
        /// the skills, the vitals - and hands it back (UWCharacterSheet, the pages' one reading of the character).</summary>
        UWCharacterSheet BindSheet(UWCharacterSheet sheet);
    }
}
