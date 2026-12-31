#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// A spell currently in effect on the player. No more than three at once - that is how many
    /// icon slots the original has next to the compass.
    ///
    /// Stability is the remaining duration. It drops by one on every player tick, twenty-one
    /// seconds (UWPlayerTick), as the reference does; at one the spell is over. You can end it
    /// yourself at any time.
    /// </summary>
    public struct UWActiveSpellEffect
    {
        public int MajorClass;

        public int MinorClass;

        public int Stability;

        /// <summary>The spell as the record's word: the lower byte the major class in the lower nibble and the minor class above
        /// it, the upper byte the stability (the reference: playerdatstatus.GetEffectClass/GetEffectStability).</summary>
        public int Word => (MajorClass & 0xF) | ((MinorClass & 0xF) << 4) | ((Stability & 0xFF) << 8);

        public static UWActiveSpellEffect FromWord(int word) => new UWActiveSpellEffect
        {
            MajorClass = word & 0xF, MinorClass = (word >> 4) & 0xF, Stability = (word >> 8) & 0xFF
        };
    }
}
