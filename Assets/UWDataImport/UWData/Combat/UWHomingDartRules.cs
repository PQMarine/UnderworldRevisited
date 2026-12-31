#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE HOMING DART OF DEADLY SEEKER (Underworld Exhumed uw2 critter/PATHFIND.C
    /// check_homing, store_targ, merge_angles, sys/MISCUTIL.C get_theta, combat/SPELLS.C process_area). After every step
    /// that keeps it in flight (move_me_joe) the dart looks for the nearest creature in a box ahead of it - the player
    /// counts, its shooter (last_hit) does not - and turns towards it, harder the closer it is, and pitches towards its
    /// height; with none it weaves at random. It trails a sparkle half the time and loses a hit point one step in four,
    /// which ends its flight; once it has struck a creature (the loner bit) it ends at once. Only the second game has
    /// the dart (item 0x1B); the first game's object there is none.
    /// </summary>
    public sealed class UWHomingDartRules
    {
        private readonly IUWMotionWorld _world;

        private readonly IUWMobileObjectHost _host;

        /// <summary>The rules over the motion's world and host (UWMobileObjectMotion).</summary>
        public UWHomingDartRules(IUWMotionWorld world, IUWMobileObjectHost host)
        {
            _world = world;
            _host = host;
        }

        /// <summary>ITEM_HOMING_DART.</summary>
        public const int ItemId = 0x1B;

        /// <summary>put_effect's class 14: the sparkle behind the dart, three frames.</summary>
        public const int TrailEffectId = UWObjectClassProperties.AnimationFirstId + 14;

        public const int TrailFrames = 3;

        /// <summary>The map's size in tiles (process_area's clipping).</summary>
        private const int MapSize = 64;

        /// <summary>No target found (htarget -1, hdist 0x7FFF).</summary>
        private const int NoDistance = 0x7FFF;

        /// <summary>One steering step on a dart that is still in flight (move_me_joe's check_homing).</summary>
        public void Steer(UWMobileRecord record)
        {
            int x8 = (record.TileX << 3) + (record.XPos & 7);
            int y8 = (record.TileY << 3) + (record.YPos & 7);

            if (FindTarget(record, x8, y8, out int targetX8, out int targetY8, out int targetZ, out int distance))
            {
                int vector = GetTheta(x8, y8, targetX8, targetY8);
                int step = distance < 12 ? 2 : distance < 32 ? 4 : 6;

                record.HeadingByte = MergeAngles(record.HeadingByte & 0xFF, (vector >> 8) & 0xFF, (step + 8) << 2);

                int pitch = record.VzField & 0x1F;

                // unsigned in the original: a target below gives a huge difference, divided as unsigned.
                int heightDiff = (targetZ - record.ZPos) & 0xFFFF;
                int desired = (heightDiff / 24) + 16;
                int newPitch = ((pitch * (step + 4)) + (desired * (8 - step))) / 12;

                record.VzField = newPitch & 0x1F;
            }
            else
            {
                record.HeadingByte = (record.HeadingByte + (_world.Random() & 7) - 3) & 0xFF;

                int pitch = record.VzField & 0x1F;

                if ((_world.Random() & 4) == 0)
                {
                    if (pitch < 14)
                        pitch++;
                    else if (pitch > 18)
                        pitch--;
                    else
                        pitch = pitch + (_world.Random() & 3) - 1;
                }

                record.VzField = pitch & 0x1F;
            }

            if ((_world.Random() & 2) == 0)
                _host.ShowEffectAtObject(TrailEffectId, record, TrailFrames);

            if (record.Loner)
                record.Hp = 0;
            else if ((_world.Random() & 3) == 0 && record.Hp != 0)
                record.Hp--;
        }

        /// <summary>
        /// check_homing's box and process_area(1, last_hit, store_targ, 0, ...): three tiles by three around the dart's
        /// tile, one more ahead along its octant's quarter; process_area walks x0..x0+w and y0..y0+h both inclusive
        /// (so four by five in fact), clipped to the map; of the creatures there but the shooter the nearest by fine
        /// Manhattan distance, the first found on a tie.
        /// </summary>
        public bool FindTarget(UWMobileRecord record, int x8, int y8,
            out int targetX8, out int targetY8, out int targetZ, out int distance)
        {
            targetX8 = 0;
            targetY8 = 0;
            targetZ = 0;
            distance = NoDistance;

            bool found = false;

            int x0 = record.TileX - 1;
            int y0 = record.TileY - 1;
            int width = 3;
            int height = 3;
            int cardinal = ((record.Octant + 1) & 7) >> 1;

            if (cardinal > 1)
            {
                if (cardinal == 3)
                    x0--;
                else
                    y0--;
            }

            if ((cardinal & 1) != 0)
                width++;
            else
                height++;

            if (x0 >= MapSize || x0 + width < 0 || y0 >= MapSize || y0 + height < 0)
                return false;

            if (x0 < 0)
            {
                width -= -x0;
                x0 = 0;
            }
            else if (x0 + width >= MapSize)
                width -= x0 + width - MapSize;

            if (y0 < 0)
            {
                height -= -y0;
                y0 = 0;
            }
            else if (y0 + height > MapSize)
                height -= y0 + height - MapSize;

            if (width <= 0 || height <= 0)
                return false;

            List<UWMotionBody> bodies = new List<UWMotionBody>();

            for (int x = x0; x <= x0 + width; x++)
            {
                for (int y = y0; y <= y0 + height; y++)
                {
                    if (x < 0 || x >= MapSize || y < 0 || y >= MapSize)
                        continue;

                    bodies.Clear();
                    _world.GetBodiesInTile(x, y, bodies);

                    foreach (UWMotionBody body in bodies)
                    {
                        if (!body.IsCreature || body.Index == record.Owner || body.Index == record.Index)
                            continue;

                        int bodyX8 = (x << 3) + (body.XPos & 7);
                        int bodyY8 = (y << 3) + (body.YPos & 7);
                        int bodyDistance = System.Math.Abs(bodyX8 - x8) + System.Math.Abs(bodyY8 - y8);

                        if (bodyDistance < distance)
                        {
                            targetX8 = bodyX8;
                            targetY8 = bodyY8;
                            targetZ = body.ZPos;
                            distance = bodyDistance;
                            found = true;
                        }
                    }
                }
            }

            return found;
        }

        /// <summary>get_theta: the angle from (sx, sy) to (x, y), 0 to 0xFFFF, 0 along +y and 0x4000 along +x: the
        /// vector scaled to length 0x7FFF by the original's root (cSqRt), then cAtan2 of it; 0 for no vector.</summary>
        public static int GetTheta(int sx, int sy, int x, int y)
        {
            int dx = x - sx;
            int dy = y - sy;
            int dist = UWVanillaMath.Sqrt((dx * dx) + (dy * dy));

            if (dist == 0)
                return 0;

            int vx = (int)((long)dx * 0x7FFF / dist);
            int vy = (int)((long)dy * 0x7FFF / dist);

            return UWVanillaMath.Atan2(vx, vy) & 0xFFFF;
        }

        /// <summary>merge_angles: src turned magnitude / 64 of the way towards dst (0 to 255), the short way round.</summary>
        public static int MergeAngles(int src, int dst, int magnitude)
        {
            if (dst - src > 128)
            {
                src += 256;
                magnitude = 64 - magnitude;

                int tmp = src;

                src = dst;
                dst = tmp;
            }
            else if (dst - src < -128)
                dst += 256;

            return 0xFF & ((magnitude * (dst - src) / 64) + src);
        }
    }
}
