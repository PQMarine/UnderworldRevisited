#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The eight talismans of the virtues. In the game they carry their own names, which are NOT in
    /// the object name block but in string block 1 at numbers 262 to 270:
    ///
    ///   the Book of Honesty, the Taper of Sacrifice (twice, for extinguished and burning),
    ///   the Wine of Compassion, the Standard of Honor, the Shield of Valor,
    ///   the Cup of Wonder, the Sword of Justice, the Ring of Humility
    ///
    /// They are recognised by their object id. This is not a shot in the dark: the nine
    /// associated objects are the only ones of their kind that carry the value 60 in COMOBJ.DAT
    /// byte 9 - the same field that decides whether an item is lost in water and lava
    /// (see UWCommonObjectProperties.SinksInLiquid). A talisman that could be lost in the
    /// lake would also be bad for the game.
    ///
    /// The mapping of item to virtue follows from the names themselves - a sword can
    /// only be the talisman of Justice, a shield only that of Valor. The original calls
    /// our "shiny sword" the "Sword of Justice".
    /// </summary>
    public sealed class UWTalismans
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.Talismans).</summary>
        public UWTalismans(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>String block of the general messages, in which the names are stored.</summary>
        public const int NameStringBlock = 1;

        private static readonly Dictionary<int, int> s_names = new Dictionary<int, int>
        {
            { 310, 262 }, // a_book        -> the Book of Honesty
            { 147, 263 }, // a_taper       -> the Taper of Sacrifice
            { 151, 264 }, // a_lit taper   -> the Taper of Sacrifice
            { 191, 265 }, // bottle of wine-> the Wine of Compassion
            { 287, 266 }, // a_standard    -> the Standard of Honor
            { 55, 267 },  // a_shiny shield-> the Shield of Valor
            { 174, 268 }, // a_shiny cup   -> the Cup of Wonder
            { 10, 269 },  // a_shiny sword -> the Sword of Justice
            { 54, 270 }   // an_iron ring  -> the Ring of Humility
        };

        /// <summary>Only in the first game (UWObjectFacts.HasTalismans).</summary>
        private bool GameHasThem()
        {
            return _session.Game.Facts.Objects.HasTalismans;
        }

        public bool IsTalisman(int objectId)
        {
            return GameHasThem() && s_names.ContainsKey(objectId);
        }

        /// <summary>
        /// The full name including article, e.g. "the Sword of Justice" - without the full stop that
        /// the string carries at its end. Returns null if it is not a talisman.
        /// </summary>
        public string? GetName(int objectId, UWStrings strings)
        {
            int stringNumber;

            if (!GameHasThem() || !s_names.TryGetValue(objectId, out stringNumber))
                return null;

            if (!strings.TryGetString(NameStringBlock, stringNumber, out string? name) || string.IsNullOrWhiteSpace(name))
                return null;

            return name.Trim().TrimEnd('.');
        }
    }
}
