#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The flames around an explosion - fireball_effect (UnderworldExhumed obj/EFFECT.C). A
    /// fireball that strikes becomes the explosion 0x1C2 (mts_doanim), and three to five flames are
    /// scattered around it: each a copy of the explosion as its next or next but one picture
    /// (0x1C3 or 0x1C4), moved by -2 to +2 eighths each way - rerolled until it stays inside the
    /// tile - and by -8 to +7 zpos steps - and each its own short animation: a start picture r of
    /// 0 to 2 and a length of 2 - r + 0..2 ticks (one length for all would look too even).
    ///
    /// One rule for the fireball's impact (UWMissileWorld.ShowImpact: the original's impact is
    /// three animated parts and more) and for Flame Wind (UWAreaSpellRules).
    /// </summary>
    public sealed class UWExplosionRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ExplosionRules).</summary>
        public UWExplosionRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The explosion a fireball becomes (ITEM_EXPLOSION_1C2).</summary>
        public const int ExplosionObjectId = 0x1C2;

        /// <summary>rand() % 3 + 2 down to 0: three to five flames.</summary>
        public const int FlameCountRange = 3;

        public const int FlameCountBase = 3;

        /// <summary>A flame's height: the explosion's - 8 + (rand() &amp; 0xF).</summary>
        public const int FlameZDrop = 8;

        public const int FlameZSpread = 0x10;

        /// <summary>add_animobj's length for the explosion (mts_doanim) - the lightning's splash
        /// has the same.</summary>
        public const int ExplosionLengthTicks = 4;

        /// <summary>A flame's start picture: rand() % 3.</summary>
        public const int FlameStartRange = 3;

        /// <summary>A flame's length: 2 - start + rand() % 3.</summary>
        public const int FlameLengthBase = 2;

        public const int FlameLengthRange = 3;

        /// <summary>
        /// How long an animation of the given length shows, in seconds: update_animobj (EFFECT.C)
        /// takes the elapsed ticks off the length and ends it only when the rest is below 0, so a
        /// length of n lasts n + 1 ticks, at UWObjectDamageRules.AnimationTicksPerSecond.
        /// </summary>
        public static float LengthToSeconds(int lengthTicks)
        {
            return (lengthTicks + 1) / UWObjectDamageRules.AnimationTicksPerSecond;
        }

        /// <summary>The same in PIT ticks of the game's clock: n + 1 steps of 0x40 - for what ends by rule, an object of
        /// the level with frames left (UWAnimationExpiry).</summary>
        public static int LengthToPitTicks(int lengthTicks)
        {
            return (lengthTicks + 1) * UWObjectDamageRules.AnimationPitTicks;
        }

        /// <summary>The fine offset each way: rand() % 5 - 2.</summary>
        public const int FineOffsetRange = 5;

        public const int FineOffsetBase = 2;

        /// <summary>One flame: its eighth in the tile, its zpos and its picture.</summary>
        public struct Flame
        {
            public int FineX;

            public int FineY;

            public int ZPos;

            public int ObjectId;

            /// <summary>The picture the animation starts on (0 to 2).</summary>
            public int StartFrame;

            /// <summary>add_animobj's length (0 to 4) - see LengthToSeconds.</summary>
            public int LengthTicks;
        }

        /// <summary>The flames of an explosion at the given eighths of its tile and height, in the
        /// original's order of rolls (count, then per flame the picture, x, y, z, start, length).</summary>
        public List<Flame> ScatterFlames(int explosionId, int fineX, int fineY, int zPos)
        {
            List<Flame> flames = new List<Flame>();
            int count = _session.Random.Next(FlameCountRange) + FlameCountBase;

            for (int at = 0; at < count; at++)
            {
                Flame flame;

                flame.ObjectId = explosionId + _session.Random.Next(2) + 1;
                flame.FineX = ScatterFine(fineX);
                flame.FineY = ScatterFine(fineY);
                flame.ZPos = zPos - FlameZDrop + _session.Random.Next(FlameZSpread);
                flame.StartFrame = _session.Random.Next(FlameStartRange);
                flame.LengthTicks = FlameLengthBase - flame.StartFrame + _session.Random.Next(FlameLengthRange);

                flames.Add(flame);
            }

            return flames;
        }

        /// <summary>A fine coordinate moved by rand() % 5 - 2, rerolled until it stays in 0 to 7.</summary>
        private int ScatterFine(int fine)
        {
            int offset;

            do
                offset = _session.Random.Next(FineOffsetRange) - FineOffsetBase;
            while (fine + offset < 0 || fine + offset > 7);

            return fine + offset;
        }
    }
}
