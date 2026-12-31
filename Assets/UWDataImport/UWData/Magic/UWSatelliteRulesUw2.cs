#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MAGIC SATELLITE (Underworld Exhumed uw2 combat/SPELLS2.C creat_spell's case
    /// 6, critter/PATHFIND.C check_sat, motion/OBJPHYS.C mob_init and missile_newhit). The spell puts the satellite (item
    /// 0x1E, a missile) nine eighths ahead of the caster, 0x12 above the floor, heading a quarter turn to one side of the
    /// caster's facing, at a speed of 15 to 29 with 63 hit points and no gravity; its source (last_hit) is the caster.
    /// After every step that keeps it in flight it steers round the source: the tangent to the circle round it mixed with
    /// a pull back to about four eighths away, its pitch after the source's height, its speed kept at 15 at the least. It
    /// loses a hit point about one step in 32 and ends at once after striking a creature (the loner bit); it never strikes
    /// its source (missile_newhit). Only the second game has it; the first game's object 0x1E is none.
    /// </summary>
    public sealed class UWSatelliteRulesUw2
    {
        private readonly IUWMotionWorld _world;

        private readonly IUWMobileObjectHost _host;

        /// <summary>The rules over the motion's world and host (UWMobileObjectMotion).</summary>
        public UWSatelliteRulesUw2(IUWMotionWorld world, IUWMobileObjectHost host)
        {
            _world = world;
            _host = host;
        }

        /// <summary>ITEM_SATELLITE.</summary>
        public const int ItemId = 0x1E;

        /// <summary>creat_spell's SET_SPEED(obj, rand() % 0xF + 0xF).</summary>
        public const int SpeedBase = 0xF;

        public const int SpeedRange = 0xF;

        /// <summary>creat_spell's z += 0x12 above the floor.</summary>
        public const int Rise = 0x12;

        /// <summary>check_sat's distance it pulls back to, in eighths.</summary>
        private const int OrbitDistance = 4;

        /// <summary>
        /// check_sat on the record of a satellite still in flight; host finds the source by its index (Owner). A source
        /// that is gone ends the satellite (the original reads whatever record the index holds).
        /// </summary>
        public void Steer(UWMobileRecord record)
        {
            if (!_host.TryGetSourceSpot(record.Owner, out int sourceX8, out int sourceY8, out int sourceZ))
            {
                record.Hp = 0;

                return;
            }

            int x8 = (record.TileX << 3) + (record.XPos & 7);
            int y8 = (record.TileY << 3) + (record.YPos & 7);
            int vector = UWHomingDartRules.GetTheta(x8, y8, sourceX8, sourceY8) & 0xFFFF;
            int theta = (vector + 0x4000) & 0xFFFF;
            int diff = System.Math.Abs((theta >> 8) - (record.HeadingByte & 0xFF));

            if (diff > 0x80)
                diff = 0xFF - diff;

            // The tangent the satellite already runs along, not the other one.
            if (diff > 0x40)
                theta = (theta + 0x8000) & 0xFFFF;

            int distance = System.Math.Abs(x8 - sourceX8) + System.Math.Abs(y8 - sourceY8);
            int divisor = 2;

            if (distance < OrbitDistance)
                vector = (vector + 0x8000) & 0xFFFF;
            else
                divisor = 8;

            int turn = (System.Math.Abs(distance - OrbitDistance) << 3) / divisor;

            if (turn > 0x40)
                turn = 0x40;

            int heading = UWHomingDartRules.MergeAngles(record.HeadingByte & 0xFF, theta >> 8, 0x20);

            record.HeadingByte = UWHomingDartRules.MergeAngles(heading, vector >> 8, turn);

            int pitch = record.VzField & 0x1F;
            int zPitch = ((sourceZ - record.ZPos + 0xF) / 8) + 0x10;
            int newPitch = (pitch + zPitch) / 2;

            if ((_world.Random() & 3) == 0)
            {
                if (newPitch < 0xF)
                    newPitch++;
                else if (newPitch > 0x11)
                    newPitch--;
                else
                    newPitch = newPitch + (_world.Random() & 3) - 1;
            }

            record.VzField = newPitch & 0x1F;

            if (record.SpeedByte < SpeedBase)
                record.SpeedByte = SpeedBase;

            if (record.Loner)
                record.Hp = 0;
            else if ((_world.Random() & 0x1F) == 1 && record.Hp > 0)
                record.Hp--;
        }

        /// <summary>creat_spell's heading for the satellite: the swerved heading plus a quarter turn, to either side by
        /// rand() &amp; 1 (heading + (rand() &amp; 1) * 0x7F + 0x40).</summary>
        public static int StartHeading(int swervedHeading, int random)
        {
            return (swervedHeading + ((random & 1) * 0x7F) + 0x40) & 0xFF;
        }

        /// <summary>creat_spell's height: the floor + 0x12, one more above 0x78 (as it stands), at most 0x7F.</summary>
        public static int StartZ(int floorZ)
        {
            int z = floorZ + Rise;

            if (z > 0x78)
                z++;

            return System.Math.Min(z, 0x7F);
        }
    }
}
