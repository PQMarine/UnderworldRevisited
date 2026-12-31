#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWPowerGem
    {
        /// <summary>
        /// WHICH FRAME THE GEM SHOWS WHILE A BLOW IS BEING CHARGED: one plus the charge
        /// divided by twelve, over the charge's full range of 0 to 100
        /// (seg022_230E_133B to 1367, 83027-83063; the charge itself grows there by the
        /// weapon table's byte 4 per 0x10 PIT ticks and is capped at 100). Frame 1 is the
        /// unpowered red, 2 to 8 are the seven yellow levels, 9 is the first green one.
        /// </summary>
        public const int ChargeStep = 12;

        /// <summary>
        /// A RANGED WEAPON NEVER CHARGES THE GEM: the sling jumps from red
        /// straight to green, without yellow, exactly when the targeting cursor appears.
        ///
        /// The branch is at seg022_230E_1276 (82909): when the drag reaches the attack zone
        /// and the weapon is a ranged one, the whole charge path is skipped and label 1294
        /// sets the gem to frame 9 in one go, switches the cursor to the crosshair 0x1075 and
        /// clears the swing type. The seven yellow frames are simply never used with a bow, a
        /// crossbow or a sling.
        ///
        /// THE CHARGE IS NOT ONLY MISSING FROM THE PICTURE - it does not exist for a shot at
        /// all, which is why the damage of a missile counts with the neutral 0x80 however long
        /// the button was held (see UWPlayerAttack.GetMissileBaseDamage).
        ///
        /// The ranged table has rows of three bytes, so byte 4 of a row
        /// is the second byte of the NEXT row, and for the last row it falls into the melee
        /// table right behind it. This out-of-bounds reading is real but is never done, because the loop is not entered.
        /// </summary>
        public const int RangedFrame = 9;

        /// <summary>The gem while a melee blow is charged, 1 to 9.</summary>
        public static int GetFrame(int charge)
        {
            if (charge < 0)
                charge = 0;

            return 1 + (charge / ChargeStep);
        }

        /// <summary>The gem with a ranged weapon: red until the crosshair is up, green from
        /// then on - see RangedFrame.</summary>
        public static int GetRangedFrame(bool targeting)
        {
            return targeting ? RangedFrame : 1;
        }

        public UWTexture Inactive { get; set; }

        public UWTexture Unpowered { get; set; }

        public List<UWTexture> Powering { get; set; }

        public List<UWTexture> FullyPowered { get; set; }

        public UWPowerGem(UWTextures textures)
        {
            List<UWTexture> texturesByType = textures.GetTexturesByType(UWTexture.TextureTypes.POWER);
            Inactive = texturesByType[0];
            Unpowered = texturesByType[1];
            Powering = texturesByType.GetRange(2, 7);
            // The rest is the green pulse: five pictures in the first game's POWER.GR (14), two in the
            // second's (11; its adjust_power shows frames 0 to 10, 9 pulsing, Underworld Exhumed uw2
            // ui/PANELS.C:430; UW2 plan phase 2 step 1).
            FullyPowered = texturesByType.GetRange(9, texturesByType.Count - 9);
        }
    }
}
