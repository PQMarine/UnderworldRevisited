#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The carried weight as a number shown. What things weigh is UWCommonObjectProperties.WeighTenthStones, what the
    /// character carries UWInventoryModel.GetCarriedTenthStones. Static: arithmetic on numbers, it knows no thing.
    ///
    /// COMOBJ.DAT holds a mass per object type in TENTHS of stones (bits 4 to 15 of the second
    /// word, see UWCommonObjectProperties.MassTenthStones). Everything the character carries
    /// is counted: equipment, backpack and the contents of containers.
    ///
    /// What the original does with the weight is described in UWPlayerFile.MaxWeight - it also
    /// notes there that the documented formula does not match the stored values.
    /// </summary>
    public static class UWInventoryWeight
    {
        /// <summary>What the circle below the paper doll shows: the capacity left in WHOLE stones,
        /// never below 0 - the original shows no decimal place (see UWHudInventory.RefreshWeight). Both numbers in tenths,
        /// the first the most the character carries (IUWModernCharacter.MaxLoad: either game).</summary>
        public static int RemainingStones(int maxTenthStones, int carriedTenthStones)
        {
            return System.Math.Max(0, maxTenthStones - carriedTenthStones) / 10;
        }

        /// <summary>Tenths of stones as a readable number, e.g. "12.4".</summary>
        public static string Format(int tenthStones)
        {
            return (tenthStones / 10) + "." + (tenthStones % 10);
        }
    }
}
