#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S MOTION, as Underworld Exhumed's
    /// matched sources have it (docs/UW1-UW2-DIFFERENCES.md, "Movement and physics"):
    ///
    /// - newFPS (uw2 motion/PHYSICS.C:748-770): the speeds are the full ones times a share out of 20 -
    ///   on foot 20, swimming Swimming / 2 + 4, lava 14, ice 20, levitating 1, flying 14, slow falling
    ///   4. It also sets a turn rate (pTurn, the same share on the ground) that nothing reads: the turn
    ///   is PlayerTurn in every state (PHYSICS.C:402, 671), as in the first game.
    /// - The view swings towards the motion by up to 0x600 a step (PHYSICS.C:591-596).
    /// - No fall damage on levels 65 to 72, (PlayerLevel - 1) / 8 == 8 (PHYSICS.C:604).
    /// - Lava spares nobody (PLAYMOVE.C:520); an impact hurts above 0x180, a creature a quarter, an
    ///   object of fewer than 0x20 hit points four times (OBJPHYS.C:299-305).
    ///
    /// Ice, currents and paralysis are the second game's own.
    /// The shares are this variant's, not the rule set's TenthsByState (the first game's tenths).
    /// </summary>
    public sealed class UWMotionVariantUw2 : IUWMotionVariant
    {
        /// <summary>newFPS's ratios by state, out of 20.</summary>
        public static readonly int[] TwentiethsByState = { 20, 6, 14, 20, 1, 14, 4 };

        public const int ShareDivisor = 20;

        /// <summary>The swimming state's index.</summary>
        public const int SwimmingState = 1;

        /// <summary>The swimming share: Swimming / 2 + this.</summary>
        public const int SwimmingShareBase = 4;

        public const int FacingFollowStep = 0x600;

        public const int ImpactThreshold = 0x180;

        /// <summary>An object with fewer hit points takes the impact four times.</summary>
        public const int FragileHitPoints = 0x20;

        /// <summary>The world without fall damage: (level - 1) / 8 == 8.</summary>
        public const int NoFallDamageWorld = 8;

        public const int LevelsPerWorld = 8;

        public int ScaleSpeed(UWRulesMotion.SpeedRules rules, int baseSpeed, int state, int swimmingSkill)
        {
            int share = state == SwimmingState
                ? (swimmingSkill / 2) + SwimmingShareBase
                : TwentiethsByState[state];

            return baseSpeed * share / ShareDivisor;
        }

        /// <summary>The full turn in every state: newFPS's pTurn is never read (see the class comment).</summary>
        public int ScaleTurn(int turnStep, int state)
        {
            return turnStep;
        }
        public bool FallHurts(int level)
        {
            return (level - 1) / LevelsPerWorld != NoFallDamageWorld;
        }

        /// <summary>The fireball do_objhit lets strike again (ITEM_FIREBALL_1D).</summary>
        public const int RepeatingFireballId = 0x1D;

        /// <summary>The resilient sphere do_objhit lets strike again (ITEM_RESILIENT_SPHERE_13F).</summary>
        public const int ResilientSphereId = 0x13F;

        public bool StrikesMobilesAgain(int itemId) => itemId == RepeatingFireballId || itemId == ResilientSphereId;

        /// <summary>The light splash below this mass, the middle one below MediumSplashMass, else the first game's.</summary>
        public const int LightSplashMass = 20;

        public const int MediumSplashMass = 100;

        public int WaterLandingSound(int mass, out int volume)
        {
            volume = 0;

            return mass < LightSplashMass ? 0x18 : mass < MediumSplashMass ? 0x19 : 5;
        }

        /// <summary>Water only: with Bouncing one hops on snow in the original, so the first game's bit test, which takes the ice
        /// (terrain 3) for water, does not apply here.</summary>
        public bool LandsInWater(int flags)
        {
            return (flags & 3) == 1;
        }

        /// <summary>munge_vectors' kinds: ice moves the first motion towards the second, a current or a
        /// slope adds them.</summary>
        public const int MungeIce = 2;

        public const int MungeAdd = 3;

        /// <summary>The strength that moves the whole way (strength / 0x40).</summary>
        public const int MungeFull = 0x40;

        /// <summary>
        /// munge_vectors (Underworld Exhumed uw2 motion/PHYSICS.C:297): two motions as heading and speed,
        /// each turned into a vector by the table sine and cosine (cFstSinCos, the table entry without
        /// interpolation - UWMotionTables.SinCosCoarse) divided by 0x800 and times the speed; ice moves the
        /// first towards the second by strength / 0x40 (at most 0x40), a current or slope adds them. The
        /// result back through the square root of the sum of the squares of a sixteenth of each (1 and
        /// below is 0) and, when it moves, the arctangent of the vector scaled to 0x7FFF; standing keeps
        /// the first heading. A strength of 0 or less returns the first motion.
        /// </summary>
        public static void MungeVectors(int kind, int heading, int speed, int heading2, int speed2, int strength,
            out int outHeading, out int outSpeed)
        {
            if (strength <= 0)
            {
                outSpeed = speed;
                outHeading = heading;

                return;
            }

            if (strength > MungeFull)
                strength = MungeFull;

            UWMotionTables.SinCosCoarse(heading, out int x1, out int y1);
            UWMotionTables.SinCosCoarse(heading2, out int x2, out int y2);

            x1 = (short)((short)(x1 / 0x800) * speed);
            y1 = (short)((short)(y1 / 0x800) * speed);
            x2 = (short)((short)(x2 / 0x800) * speed2);
            y2 = (short)((short)(y2 / 0x800) * speed2);

            int vx;
            int vy;

            if (kind == MungeIce)
            {
                vx = (short)(x1 + (int)((long)(short)(x2 - x1) * strength / MungeFull));
                vy = (short)(y1 + (int)((long)(short)(y2 - y1) * strength / MungeFull));
            }
            else
            {
                vx = (short)(x2 + x1);
                vy = (short)(y2 + y1);
            }

            long x = vx / 16;
            long y = vy / 16;

            outSpeed = UWVanillaMath.Sqrt((int)((x * x) + (y * y)));

            if (outSpeed <= 1)
                outSpeed = 0;

            if (outSpeed != 0)
            {
                x = x * 0x7FFF / outSpeed;
                y = y * 0x7FFF / outSpeed;
                outHeading = UWVanillaMath.Atan2((short)x, (short)y) & 0xFFFF;
            }
            else
            {
                outHeading = heading;
            }
        }

        public bool LavaSpares(bool dragonSkinBoots)
        {
            return false;
        }

        public int ImpactDamage(int impact, bool creature, int hitPoints)
        {
            int maskedImpact = impact & 0xFFFF;

            if (maskedImpact <= ImpactThreshold)
                return 0;

            int damage = maskedImpact >> 8;

            if (creature)
                return damage / 4;

            return hitPoints < FragileHitPoints ? damage * 4 : damage;
        }

        /// <summary>No write-back after the impact (OBJPHYS.C:295-312): the wear stays, unlike in the first game.</summary>

        /// <summary>This game's UWMotionFacts.</summary>
        public static readonly UWMotionFacts Facts = new UWMotionFacts(
            facingFollow: FacingFollowStep,
            iceAndCurrents: true,
            impactWearUndone: false,
            putDownSplashes: true,
            iceHoldsPlacedObjects: true,
            nothingRestsInVoid: false,
            blinkHoldsMovement: true);
    }
}
