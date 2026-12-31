using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE HOMING DART OF DEADLY SEEKER (UWHomingDartRules): check_homing's box,
        /// merge_angles, get_theta, the steering, the trail, the hit points and the loner bit.
        /// </summary>
        private void CheckHomingDart()
        {
            Check.Group("Homing dart (UWHomingDartRules - Deadly Seeker)");

            // merge_angles: a quarter of the way at 16, the short way round across 0.
            ExpectInt("homing: merge_angles 0 towards 64 by 16/64", UWHomingDartRules.MergeAngles(0, 64, 16), 16);
            ExpectInt("homing: merge_angles 250 towards 10 the short way (across 0)", UWHomingDartRules.MergeAngles(250, 10, 32), 2);
            ExpectInt("homing: merge_angles 10 towards 250 the short way (across 0)", UWHomingDartRules.MergeAngles(10, 250, 32), 2);
            ExpectInt("homing: merge_angles all the way at 64", UWHomingDartRules.MergeAngles(30, 90, 64), 90);

            // get_theta: 0 along +y, 0x40 (high byte) along +x, 0x80 along -y.
            ExpectInt("homing: get_theta north", UWHomingDartRules.GetTheta(100, 100, 100, 120) >> 8, 0);
            ExpectInt("homing: get_theta east", UWHomingDartRules.GetTheta(100, 100, 120, 100) >> 8, 0x40);
            ExpectInt("homing: get_theta south", UWHomingDartRules.GetTheta(100, 100, 100, 80) >> 8, 0x80);
            ExpectInt("homing: get_theta no vector", UWHomingDartRules.GetTheta(5, 5, 5, 5), 0);

            // The box: octant 0 (north) - x 7 to 10, y 7 to 11 around tile 8/8 (process_area's inclusive bounds).
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileRecord dart = new UWMobileRecord
            {
                Object = new UWObject((ushort)UWHomingDartRules.ItemId), Index = 20, TileX = 8, TileY = 8, XPos = 4, YPos = 4,
                ZPos = 20, Octant = 0, HeadingByte = 0, Owner = 1, Hp = 10, VzField = 16
            };

            world.AddBody(8, 13, new UWMotionBody { Index = 40, ItemId = 0x44, XPos = 4, YPos = 4, ZPos = 20, IsMobile = true, IsCreature = true });
            ExpectBool("homing: a creature beyond the box is not found",
                new UWHomingDartRules(world, world).FindTarget(dart, (8 << 3) + 4, (8 << 3) + 4, out int _, out int _, out int _, out int _), false);

            world.AddBody(8, 8, new UWMotionBody { Index = 1, ItemId = 0x7F, XPos = 4, YPos = 2, ZPos = 20, IsMobile = true, IsCreature = true });
            world.AddBody(10, 11, new UWMotionBody { Index = 41, ItemId = 0x44, XPos = 0, YPos = 0, ZPos = 20, IsMobile = true, IsCreature = true });
            world.AddBody(9, 10, new UWMotionBody { Index = 42, ItemId = 0x44, XPos = 4, YPos = 4, ZPos = 100, IsMobile = true, IsCreature = true });

            bool found = new UWHomingDartRules(world, world).FindTarget(dart, (8 << 3) + 4, (8 << 3) + 4, out int tx, out int ty, out int tz, out int dist);

            ExpectBool("homing: the nearest creature in the box, not the shooter (the player, index 1)",
                found && tx == (9 << 3) + 4 && ty == (10 << 3) + 4 && tz == 100 && dist == 24, true);

            // One step towards it (north-east of the dart): the heading turns right, the pitch up, maybe a trail.
            new UWHomingDartRules(world, world).Steer(dart);

            ExpectBool("homing: steered towards the target in the north-east (heading 0 turns right)",
                dart.HeadingByte > 0 && dart.HeadingByte < 0x40, true);
            // 80 above: (16 * 8 + (80 / 24 + 16) * 4) / 12 = 17 - a small height difference does not move it at all.
            ExpectInt("homing: pitched up towards the much higher target", dart.VzField, 17);

            // The loner bit ends it at once.
            dart.Loner = true;
            new UWHomingDartRules(world, world).Steer(dart);
            ExpectInt("homing: after striking a creature (loner) the dart ends", dart.Hp, 0);

            // Without a target it weaves and loses a hit point now and then; the trail shows half the time.
            FakeMotionWorld empty = new FakeMotionWorld(_context);
            UWMobileRecord weaver = new UWMobileRecord
            {
                Object = new UWObject((ushort)UWHomingDartRules.ItemId), Index = 21, TileX = 8, TileY = 8, XPos = 4, YPos = 4,
                ZPos = 20, Octant = 0, HeadingByte = 0x80, Owner = 1, Hp = 40, VzField = 16
            };
            int maxTurn = 0;

            for (int step = 0; step < 40; step++)
            {
                int before = weaver.HeadingByte;

                new UWHomingDartRules(empty, empty).Steer(weaver);
                maxTurn = System.Math.Max(maxTurn, System.Math.Abs(weaver.HeadingByte - before));
            }

            int trails = empty.Log.FindAll(line => line.StartsWith("effect " + UWHomingDartRules.TrailEffectId, System.StringComparison.Ordinal)).Count;

            ExpectBool("homing: weaving turns at most 4 a step", maxTurn <= 4, true);
            ExpectBool("homing: 40 steps lose some hit points, not all", weaver.Hp < 40 && weaver.Hp > 10, true);
            ExpectBool("homing: the trail shows about half the time", trails > 10 && trails < 30, true);
        }
    }
}
