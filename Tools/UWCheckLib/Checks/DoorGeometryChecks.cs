using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SHAPES OF A DOORWAY'S PARTS, IN THE CORE: UWDoorGeometry
        /// builds the corners and triangles of a door's leaf, a portcullis' bars and the frame. They are pinned here - for
        /// every door object of every level its leaf or bars and its three frame parts at the height the door is drawn
        /// at, as a hash per level in Pins/door-geometry.txt. A door's leaf is pinned at the size without a picture (its
        /// real width and height are the opaque part of its picture, which the engine side measures). Beside the pin,
        /// the rules in numbers: a leaf is a box whose six faces look outwards, a portcullis is three standing and four
        /// lying bars whose faces look towards the middle (the far face is the one seen), the standing bars nearer the
        /// middle, and each frame part has two faces for the wall's picture and one for the reveal. Re-record with
        /// --only DoorGeometry --record when a change is meant.
        /// </summary>
        private static void CheckDoorGeometry(CheckContext context)
        {
            Check.Group("DoorGeometry (the shapes of a door's leaf, a portcullis' bars and the frame: pinned per level, the rules in numbers)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            DoorGeometryRules();

            if (context.Data != null && context.Data.Session.World.Levels != null)
                DoorGeometryOf("uw1", context.Data, now);

            if (context.Uw2DataPath != null)
                DoorGeometryOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), now);
            else
                Check.Pass("door geometry: uw2", "no second game here: skipped");

            ComparePins(context, "door-geometry.txt", "door geometry", now, key => key.Substring(0, 3));
        }

        private static void WriteShape(BinaryWriter writer, UWDoorShape shape)
        {
            Write(writer, shape.Positions);
            Write(writer, shape.Triangles);
            Write(writer, shape.QuadTags);
        }

        private static void DoorGeometryOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int levels = 0;
            int doors = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                int levelDoors = 0;
                int levelBars = 0;
                string hash;

                using (MemoryStream bytes = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(bytes))
                using (SHA256 sha = SHA256.Create())
                {
                    for (int at = 0; at < level.TileData.Length; at++)
                    {
                        UWTile tile = level.TileData[at];

                        if (tile == null || tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null || obj.GetCategory() != UWObject.ObjectCategoryEnum.Doors)
                                continue;

                            float bottom = UWUnits.ZPosToWorld(new UWDoorRecord(obj).DrawnZPos);
                            float top = bottom + UWDoorGeometry.DoorHeight;
                            bool bars = UWObjectIds.IsPortcullis(obj.ID);

                            writer.Write(at);
                            writer.Write(obj.ID);
                            WriteShape(writer, bars
                                ? UWDoorGeometry.Portcullis(UWDoorGeometry.DoorHalfWidth, bottom, top)
                                : UWDoorGeometry.Leaf(UWDoorGeometry.DoorHalfWidth, bottom, top));
                            WriteShape(writer, UWDoorGeometry.FrameRight(bottom, top));
                            WriteShape(writer, UWDoorGeometry.FrameLeft(bottom, top));
                            WriteShape(writer, UWDoorGeometry.Lintel(top, UWWorldScale.CeilingHeight));

                            levelDoors++;

                            if (bars)
                                levelBars++;
                        }
                    }

                    writer.Flush();
                    hash = Convert.ToHexString(sha.ComputeHash(bytes.ToArray())).Substring(0, 24);
                }

                levels++;
                doors += levelDoors;
                now[string.Format("{0} level {1:00}", game, levelIndex + 1)] = levelDoors + " doors (" + levelBars + " portcullises), " + hash;
            }

            Check.Pass("door geometry: " + game, levels + " levels, " + doors + " doors with their frames");
        }

        /// <summary>The corner of a quad.</summary>
        private static UWVector3 DoorCorner(UWDoorShape shape, int quad, int corner)
        {
            return shape.Positions[(quad * 4) + corner];
        }

        /// <summary>The middle of a quad's four corners.</summary>
        private static UWVector3 DoorQuadMiddle(UWDoorShape shape, int quad)
        {
            return (DoorCorner(shape, quad, 0) + DoorCorner(shape, quad, 1) + DoorCorner(shape, quad, 2)
                + DoorCorner(shape, quad, 3)) / 4f;
        }

        /// <summary>The side a quad's first triangle faces (the engine's winding: the cross of its two edges from the
        /// first corner), and whether the second triangle faces the same side.</summary>
        private static UWVector3 DoorQuadFacing(UWDoorShape shape, int quad, out bool bothAlike)
        {
            UWVector3 a = DoorCorner(shape, quad, 0);
            UWVector3 first = UWVector3.Cross(DoorCorner(shape, quad, 1) - a, DoorCorner(shape, quad, 2) - a);
            UWVector3 second = UWVector3.Cross(DoorCorner(shape, quad, 2) - a, DoorCorner(shape, quad, 3) - a);

            bothAlike = UWVector3.Dot(first, second) > 0f;

            return first;
        }

        private static void DoorBox(UWDoorShape shape, Func<int, bool> ofQuad, out UWVector3 min, out UWVector3 max)
        {
            min = new UWVector3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new UWVector3(float.MinValue, float.MinValue, float.MinValue);

            for (int quad = 0; quad < shape.QuadCount; quad++)
            {
                if (ofQuad != null && !ofQuad(quad))
                    continue;

                for (int corner = 0; corner < 4; corner++)
                {
                    UWVector3 at = DoorCorner(shape, quad, corner);

                    min = new UWVector3(Math.Min(min.X, at.X), Math.Min(min.Y, at.Y), Math.Min(min.Z, at.Z));
                    max = new UWVector3(Math.Max(max.X, at.X), Math.Max(max.Y, at.Y), Math.Max(max.Z, at.Z));
                }
            }
        }

        /// <summary>How many of a shape's quads face away from from (the first triangle's side against the line from
        /// from to the quad's middle), and whether every quad's two triangles face alike.</summary>
        private static int DoorFacingAway(UWDoorShape shape, UWVector3 from, out bool allAlike)
        {
            int away = 0;

            allAlike = true;

            for (int quad = 0; quad < shape.QuadCount; quad++)
            {
                bool alike;
                UWVector3 facing = DoorQuadFacing(shape, quad, out alike);

                allAlike &= alike;

                if (UWVector3.Dot(facing, DoorQuadMiddle(shape, quad) - from) > 0f)
                    away++;
            }

            return away;
        }

        private static string BoxText(UWVector3 min, UWVector3 max)
        {
            return PlaceText(min) + " to " + PlaceText(max);
        }

        private static void DoorGeometryRules()
        {
            const float Bottom = 32f;
            const float Top = Bottom + UWDoorGeometry.DoorHeight;
            UWVector3 min;
            UWVector3 max;
            bool alike;

            // ------------------------------------------------- The leaf
            UWDoorShape leaf = UWDoorGeometry.Leaf(UWDoorGeometry.DoorHalfWidth, Bottom, Top);
            bool tags = leaf.QuadCount == 6;

            for (int quad = 0; quad < leaf.QuadCount; quad++)
                tags &= leaf.QuadTags[quad] == quad;

            WallThat(tags && leaf.Positions.Count == 24 && leaf.Triangles.Count == 36
                && UWDoorGeometry.LeafFront == 0 && UWDoorGeometry.LeafBack == 1 && UWDoorGeometry.LeafBottom == 5,
                "door geometry: a leaf is six quads in the order front, back, left, right, top, bottom",
                leaf.QuadCount + " quads, " + leaf.Positions.Count + " corners, " + leaf.Triangles.Count + " triangle corners");

            DoorBox(leaf, null, out min, out max);

            WallThat(min.X == -16f && max.X == 16f && min.Y == Bottom && max.Y == Bottom + 52f && min.Z == -1f && max.Z == 1f,
                "door geometry: without a picture a leaf is 32 wide, 52 high and 2 thick", BoxText(min, max));

            int away = DoorFacingAway(leaf, (min + max) / 2f, out alike);

            WallThat(away == 6 && alike, "door geometry: every face of a leaf looks outwards", away + " of 6 look away from the middle");

            // ------------------------------------------------- The portcullis
            UWDoorShape bars = UWDoorGeometry.Portcullis(UWDoorGeometry.DoorHalfWidth, Bottom, Top);
            int standing = 0;
            int lying = 0;
            bool stripes = true;

            for (int quad = 0; quad < bars.QuadCount; quad++)
            {
                int tag = bars.QuadTags[quad];
                bool lies = (tag & UWDoorGeometry.PortcullisHorizontal) != 0;
                int stripe = tag & UWDoorGeometry.PortcullisStripeMask;

                if (lies)
                    lying++;
                else
                    standing++;

                stripes &= stripe >= 0 && stripe < (lies ? UWDoorGeometry.HorizontalStripes : UWDoorGeometry.VerticalStripes);
            }

            WallThat(standing == 3 * 2 * 6 && lying == 4 * 2 * 7 && stripes,
                "door geometry: a portcullis is three standing bars of six stripes and four lying ones of seven, each with a front and a back",
                standing + " standing and " + lying + " lying quads");

            away = DoorFacingAway(bars, new UWVector3(0f, 0f, 0f), out alike);

            bool towardsMiddle = alike;

            for (int quad = 0; quad < bars.QuadCount; quad++)
            {
                bool quadAlike;
                UWVector3 facing = DoorQuadFacing(bars, quad, out quadAlike);

                // A face in front of the middle plane (z below zero) looks towards z above zero and the other way round.
                towardsMiddle &= facing.X == 0f && facing.Y == 0f && (facing.Z * DoorQuadMiddle(bars, quad).Z) < 0f;
            }

            WallThat(towardsMiddle, "door geometry: every face of a bar looks towards the middle plane, so the one seen is the far one",
                bars.QuadCount + " quads");

            DoorBox(bars, quad => (bars.QuadTags[quad] & UWDoorGeometry.PortcullisHorizontal) == 0, out min, out max);

            WallThat(min.X == -16f + 6.25f - 1.25f && max.X == 16f - 6.25f + 1.25f && min.Y == Bottom && max.Y == Top
                && min.Z == -0.5f && max.Z == 0.5f,
                "door geometry: the standing bars are 2.5 wide with the outer ones' middles 6.25 from the edge, as high as the door, half a unit off the middle plane",
                BoxText(min, max));

            DoorBox(bars, quad => (bars.QuadTags[quad] & UWDoorGeometry.PortcullisHorizontal) != 0, out min, out max);

            WallThat(min.X == -16f && max.X == 16f && min.Y == Bottom + 8.5f - 1.75f && max.Y == Bottom + 8.5f + 33f + 1.75f
                && min.Z == -1f && max.Z == 1f,
                "door geometry: the lying bars span the opening, 3.5 high from 8.5 above the bottom every 11, one unit off the middle plane (behind the standing ones' far faces)",
                BoxText(min, max));

            // ------------------------------------------------- The frame
            UWDoorShape right = UWDoorGeometry.FrameRight(Bottom, Top);
            UWDoorShape left = UWDoorGeometry.FrameLeft(Bottom, Top);
            UWDoorShape lintel = UWDoorGeometry.Lintel(Top, UWWorldScale.CeilingHeight);
            bool parts = true;
            bool outwards = true;

            foreach (UWDoorShape part in new[] { right, left, lintel })
            {
                parts &= part.QuadCount == 3 && part.QuadTags[0] == UWDoorGeometry.FrameTextured
                    && part.QuadTags[1] == UWDoorGeometry.FrameTextured && part.QuadTags[2] == UWDoorGeometry.FrameSolid;

                DoorBox(part, null, out min, out max);
                outwards &= DoorFacingAway(part, (min + max) / 2f, out alike) == 3 && alike;
            }

            WallThat(parts, "door geometry: each frame part is two faces with the wall's picture and then one of the reveal's colour", "three parts");
            WallThat(outwards, "door geometry: every face of a frame part looks outwards (the reveal into the opening, the lintel's down)", "three parts");

            DoorBox(right, null, out min, out max);

            bool posts = min.X == -32f && max.X == -16f && min.Y == Bottom && max.Y == Top && min.Z == -1f && max.Z == 1f;
            string postsText = BoxText(min, max);

            DoorBox(left, null, out min, out max);
            posts &= min.X == 16f && max.X == 32f && min.Y == Bottom && max.Y == Top && min.Z == -1f && max.Z == 1f;

            WallThat(posts, "door geometry: the posts fill the tile's width beside the opening, 16 to 32 on either side, as high as the door",
                postsText + " and " + BoxText(min, max));

            DoorBox(lintel, null, out min, out max);

            WallThat(min.X == -32f && max.X == 32f && min.Y == Top && max.Y == UWWorldScale.CeilingHeight && min.Z == -1f && max.Z == 1f,
                "door geometry: the lintel spans the tile from the door's top to the ceiling", BoxText(min, max));
        }
    }
}
