#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S MOTION STEPS: the variant of UWPlayerMotion,
    /// UWPlayerTerrainRules, UWMobileObjectMotion and UWCreatureMotion for the first game.
    /// </summary>
    public sealed class UWMotionVariantUw1 : IUWMotionVariant
    {
        /// <summary>An impact above this hurts (its high byte is the damage).</summary>
        public const int ImpactThreshold = 0x100;

        public int ScaleSpeed(UWRulesMotion.SpeedRules rules, int baseSpeed, int state, int swimmingSkill)
        {
            return baseSpeed * rules.TenthsByState[state] / 10;
        }

        /// <summary>The port's turn step in every state, as UW.EXE's motion was read (UW2 plan phase 2
        /// step 4 left it so).</summary>
        public int ScaleTurn(int turnStep, int state)
        {
            return turnStep;
        }

        public const int FacingFollowStep = 0x400;
        public bool FallHurts(int level)
        {
            return true;
        }

        public bool StrikesMobilesAgain(int itemId) => false;

        public int WaterLandingSound(int mass, out int volume)
        {
            volume = (short)(mass - 600) / 50;

            return 5;
        }

        public bool LandsInWater(int flags)
        {
            return (flags & 1) != 0;
        }

        /// <summary>The dragon skin boots keep out the lava, and only the lava.</summary>
        public bool LavaSpares(bool dragonSkinBoots)
        {
            return dragonSkinBoots;
        }

        /// <summary>The same for a creature and an object.</summary>
        public int ImpactDamage(int impact, bool creature, int hitPoints)
        {
            int impactWord = impact & 0xFFFF;

            return impactWord > ImpactThreshold ? impactWord >> 8 : 0;
        }

        /// <summary>OBJPHYS.C:316-319, "the hit points are stored again after the impact".</summary>

        /// <summary>This game's UWMotionFacts.</summary>
        public static readonly UWMotionFacts Facts = new UWMotionFacts(
            facingFollow: FacingFollowStep,
            iceAndCurrents: false,
            impactWearUndone: true,
            putDownSplashes: false,
            iceHoldsPlacedObjects: false,
            nothingRestsInVoid: true,
            blinkHoldsMovement: false);
    }
}
