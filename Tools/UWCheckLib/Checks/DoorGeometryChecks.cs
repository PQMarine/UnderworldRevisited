using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE SHAPES OF A DOORWAY'S PARTS, IN THE CORE (cleanup plan 2, phase D2 step W12c, 2026-12-02): UWDoorGeometry
        /// took over the corners and triangles of a door's leaf, a portcullis' bars and the frame from the spawner's
        /// spawn methods. Before the old builders went, the running game built every door of both games with both and
        /// compared the meshes value by value (smoke step 'door meshes'); from then on the shapes are pinned here - for
        /// every door object of every level its leaf or bars and its three frame parts at the height the door is drawn
        /// at, as a hash per level in Pins/door-geometry.txt. A door's leaf is pinned at the size without a picture (its
        /// real width and height are the opaque part of its picture, which the engine side measures). Beside the pin,
        /// the rules in numbers: a leaf is a box whose six faces look outwards, a portcullis is three standing and four
        /// lying bars whose faces look towards the middle (the far face is the one seen), the standing bars nearer the
        /// middle, and each frame part has two faces for the wall's picture and one for the reveal. Re-record with
        /// --only DoorGeometry --record when a change is meant.
        /// </summary>
        private static void fCheckDoorGeometry(CheckContext pOContext)
        {
            Check.Group("DoorGeometry (the shapes of a door's leaf, a portcullis' bars and the frame: pinned per level, the rules in numbers)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            fDoorGeometryRules();

            if (pOContext.Data != null && pOContext.Data.Levels != null)
                fDoorGeometryOf("uw1", pOContext.Data, lONow);

            if (pOContext.Uw2DataPath != null)
                fDoorGeometryOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lONow);
            else
                Check.Pass("door geometry: uw2", "no second game here: skipped");

            fComparePins(pOContext, "door-geometry.txt", "door geometry", lONow, lsKey => lsKey.Substring(0, 3));
        }

        private static void fWriteShape(BinaryWriter pOOut, UWDoorShape pOShape)
        {
            fWrite(pOOut, pOShape.Positions);
            fWrite(pOOut, pOShape.Triangles);
            fWrite(pOOut, pOShape.QuadTags);
        }

        private static void fDoorGeometryOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liLevels = 0;
            int liDoors = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.TileData == null)
                    continue;

                int liLevelDoors = 0;
                int liLevelBars = 0;
                string lsHash;

                using (MemoryStream lOBytes = new MemoryStream())
                using (BinaryWriter lOOut = new BinaryWriter(lOBytes))
                using (SHA256 lOHash = SHA256.Create())
                {
                    for (int liAt = 0; liAt < lOLevel.TileData.Length; liAt++)
                    {
                        UWTile lOTile = lOLevel.TileData[liAt];

                        if (lOTile == null || lOTile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (lOObject == null || lOObject.GetCategory() != UWObject.ObjectCategoryEnum.Doors)
                                continue;

                            float lfBottom = UWUnits.ZPosToWorld(UWDoorRules.DrawnZPos(lOObject));
                            float lfTop = lfBottom + UWDoorGeometry.DoorHeight;
                            bool lbBars = UWObjectIds.IsPortcullis(lOObject.ID);

                            lOOut.Write(liAt);
                            lOOut.Write(lOObject.ID);
                            fWriteShape(lOOut, lbBars
                                ? UWDoorGeometry.Portcullis(UWDoorGeometry.DoorHalfWidth, lfBottom, lfTop)
                                : UWDoorGeometry.Leaf(UWDoorGeometry.DoorHalfWidth, lfBottom, lfTop));
                            fWriteShape(lOOut, UWDoorGeometry.FrameRight(lfBottom, lfTop));
                            fWriteShape(lOOut, UWDoorGeometry.FrameLeft(lfBottom, lfTop));
                            fWriteShape(lOOut, UWDoorGeometry.Lintel(lfTop, UWWorldScale.CeilingHeight));

                            liLevelDoors++;

                            if (lbBars)
                                liLevelBars++;
                        }
                    }

                    lOOut.Flush();
                    lsHash = Convert.ToHexString(lOHash.ComputeHash(lOBytes.ToArray())).Substring(0, 24);
                }

                liLevels++;
                liDoors += liLevelDoors;
                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = liLevelDoors + " doors (" + liLevelBars + " portcullises), " + lsHash;
            }

            Check.Pass("door geometry: " + psGame, liLevels + " levels, " + liDoors + " doors with their frames");
        }

        /// <summary>The corner of a quad.</summary>
        private static UWVector3 fDoorCorner(UWDoorShape pOShape, int piQuad, int piCorner)
        {
            return pOShape.Positions[(piQuad * 4) + piCorner];
        }

        /// <summary>The middle of a quad's four corners.</summary>
        private static UWVector3 fDoorQuadMiddle(UWDoorShape pOShape, int piQuad)
        {
            return (fDoorCorner(pOShape, piQuad, 0) + fDoorCorner(pOShape, piQuad, 1) + fDoorCorner(pOShape, piQuad, 2)
                + fDoorCorner(pOShape, piQuad, 3)) / 4f;
        }

        /// <summary>The side a quad's first triangle faces (the engine's winding: the cross of its two edges from the
        /// first corner), and whether the second triangle faces the same side.</summary>
        private static UWVector3 fDoorQuadFacing(UWDoorShape pOShape, int piQuad, out bool pbBothAlike)
        {
            UWVector3 lOA = fDoorCorner(pOShape, piQuad, 0);
            UWVector3 lOFirst = UWVector3.Cross(fDoorCorner(pOShape, piQuad, 1) - lOA, fDoorCorner(pOShape, piQuad, 2) - lOA);
            UWVector3 lOSecond = UWVector3.Cross(fDoorCorner(pOShape, piQuad, 2) - lOA, fDoorCorner(pOShape, piQuad, 3) - lOA);

            pbBothAlike = UWVector3.Dot(lOFirst, lOSecond) > 0f;

            return lOFirst;
        }

        private static void fDoorBox(UWDoorShape pOShape, Func<int, bool> pOOfQuad, out UWVector3 pOMin, out UWVector3 pOMax)
        {
            pOMin = new UWVector3(float.MaxValue, float.MaxValue, float.MaxValue);
            pOMax = new UWVector3(float.MinValue, float.MinValue, float.MinValue);

            for (int liQuad = 0; liQuad < pOShape.QuadCount; liQuad++)
            {
                if (pOOfQuad != null && !pOOfQuad(liQuad))
                    continue;

                for (int liCorner = 0; liCorner < 4; liCorner++)
                {
                    UWVector3 lOAt = fDoorCorner(pOShape, liQuad, liCorner);

                    pOMin = new UWVector3(Math.Min(pOMin.X, lOAt.X), Math.Min(pOMin.Y, lOAt.Y), Math.Min(pOMin.Z, lOAt.Z));
                    pOMax = new UWVector3(Math.Max(pOMax.X, lOAt.X), Math.Max(pOMax.Y, lOAt.Y), Math.Max(pOMax.Z, lOAt.Z));
                }
            }
        }

        /// <summary>How many of a shape's quads face away from pOFrom (the first triangle's side against the line from
        /// pOFrom to the quad's middle), and whether every quad's two triangles face alike.</summary>
        private static int fDoorFacingAway(UWDoorShape pOShape, UWVector3 pOFrom, out bool pbAllAlike)
        {
            int liAway = 0;

            pbAllAlike = true;

            for (int liQuad = 0; liQuad < pOShape.QuadCount; liQuad++)
            {
                bool lbAlike;
                UWVector3 lOFacing = fDoorQuadFacing(pOShape, liQuad, out lbAlike);

                pbAllAlike &= lbAlike;

                if (UWVector3.Dot(lOFacing, fDoorQuadMiddle(pOShape, liQuad) - pOFrom) > 0f)
                    liAway++;
            }

            return liAway;
        }

        private static string fBoxText(UWVector3 pOMin, UWVector3 pOMax)
        {
            return fPlaceText(pOMin) + " to " + fPlaceText(pOMax);
        }

        private static void fDoorGeometryRules()
        {
            const float lfBottom = 32f;
            const float lfTop = lfBottom + UWDoorGeometry.DoorHeight;
            UWVector3 lOMin;
            UWVector3 lOMax;
            bool lbAlike;

            // ------------------------------------------------- The leaf
            UWDoorShape lOLeaf = UWDoorGeometry.Leaf(UWDoorGeometry.DoorHalfWidth, lfBottom, lfTop);
            bool lbTags = lOLeaf.QuadCount == 6;

            for (int liQuad = 0; liQuad < lOLeaf.QuadCount; liQuad++)
                lbTags &= lOLeaf.QuadTags[liQuad] == liQuad;

            fWallThat(lbTags && lOLeaf.Positions.Count == 24 && lOLeaf.Triangles.Count == 36
                && UWDoorGeometry.LeafFront == 0 && UWDoorGeometry.LeafBack == 1 && UWDoorGeometry.LeafBottom == 5,
                "door geometry: a leaf is six quads in the order front, back, left, right, top, bottom",
                lOLeaf.QuadCount + " quads, " + lOLeaf.Positions.Count + " corners, " + lOLeaf.Triangles.Count + " triangle corners");

            fDoorBox(lOLeaf, null, out lOMin, out lOMax);

            fWallThat(lOMin.X == -16f && lOMax.X == 16f && lOMin.Y == lfBottom && lOMax.Y == lfBottom + 52f && lOMin.Z == -1f && lOMax.Z == 1f,
                "door geometry: without a picture a leaf is 32 wide, 52 high and 2 thick", fBoxText(lOMin, lOMax));

            int liAway = fDoorFacingAway(lOLeaf, (lOMin + lOMax) / 2f, out lbAlike);

            fWallThat(liAway == 6 && lbAlike, "door geometry: every face of a leaf looks outwards", liAway + " of 6 look away from the middle");

            // ------------------------------------------------- The portcullis
            UWDoorShape lOBars = UWDoorGeometry.Portcullis(UWDoorGeometry.DoorHalfWidth, lfBottom, lfTop);
            int liStanding = 0;
            int liLying = 0;
            bool lbStripes = true;

            for (int liQuad = 0; liQuad < lOBars.QuadCount; liQuad++)
            {
                int liTag = lOBars.QuadTags[liQuad];
                bool lbLies = (liTag & UWDoorGeometry.PortcullisHorizontal) != 0;
                int liStripe = liTag & UWDoorGeometry.PortcullisStripeMask;

                if (lbLies)
                    liLying++;
                else
                    liStanding++;

                lbStripes &= liStripe >= 0 && liStripe < (lbLies ? UWDoorGeometry.HorizontalStripes : UWDoorGeometry.VerticalStripes);
            }

            fWallThat(liStanding == 3 * 2 * 6 && liLying == 4 * 2 * 7 && lbStripes,
                "door geometry: a portcullis is three standing bars of six stripes and four lying ones of seven, each with a front and a back",
                liStanding + " standing and " + liLying + " lying quads");

            liAway = fDoorFacingAway(lOBars, new UWVector3(0f, 0f, 0f), out lbAlike);

            bool lbTowardsMiddle = lbAlike;

            for (int liQuad = 0; liQuad < lOBars.QuadCount; liQuad++)
            {
                bool lbQuadAlike;
                UWVector3 lOFacing = fDoorQuadFacing(lOBars, liQuad, out lbQuadAlike);

                // A face in front of the middle plane (z below zero) looks towards z above zero and the other way round.
                lbTowardsMiddle &= lOFacing.X == 0f && lOFacing.Y == 0f && (lOFacing.Z * fDoorQuadMiddle(lOBars, liQuad).Z) < 0f;
            }

            fWallThat(lbTowardsMiddle, "door geometry: every face of a bar looks towards the middle plane, so the one seen is the far one",
                lOBars.QuadCount + " quads");

            fDoorBox(lOBars, liQuad => (lOBars.QuadTags[liQuad] & UWDoorGeometry.PortcullisHorizontal) == 0, out lOMin, out lOMax);

            fWallThat(lOMin.X == -16f + 6.25f - 1.25f && lOMax.X == 16f - 6.25f + 1.25f && lOMin.Y == lfBottom && lOMax.Y == lfTop
                && lOMin.Z == -0.5f && lOMax.Z == 0.5f,
                "door geometry: the standing bars are 2.5 wide with the outer ones' middles 6.25 from the edge, as high as the door, half a unit off the middle plane",
                fBoxText(lOMin, lOMax));

            fDoorBox(lOBars, liQuad => (lOBars.QuadTags[liQuad] & UWDoorGeometry.PortcullisHorizontal) != 0, out lOMin, out lOMax);

            fWallThat(lOMin.X == -16f && lOMax.X == 16f && lOMin.Y == lfBottom + 8.5f - 1.75f && lOMax.Y == lfBottom + 8.5f + 33f + 1.75f
                && lOMin.Z == -1f && lOMax.Z == 1f,
                "door geometry: the lying bars span the opening, 3.5 high from 8.5 above the bottom every 11, one unit off the middle plane (behind the standing ones' far faces)",
                fBoxText(lOMin, lOMax));

            // ------------------------------------------------- The frame
            UWDoorShape lORight = UWDoorGeometry.FrameRight(lfBottom, lfTop);
            UWDoorShape lOLeft = UWDoorGeometry.FrameLeft(lfBottom, lfTop);
            UWDoorShape lOLintel = UWDoorGeometry.Lintel(lfTop, UWWorldScale.CeilingHeight);
            bool lbParts = true;
            bool lbOutwards = true;

            foreach (UWDoorShape lOPart in new[] { lORight, lOLeft, lOLintel })
            {
                lbParts &= lOPart.QuadCount == 3 && lOPart.QuadTags[0] == UWDoorGeometry.FrameTextured
                    && lOPart.QuadTags[1] == UWDoorGeometry.FrameTextured && lOPart.QuadTags[2] == UWDoorGeometry.FrameSolid;

                fDoorBox(lOPart, null, out lOMin, out lOMax);
                lbOutwards &= fDoorFacingAway(lOPart, (lOMin + lOMax) / 2f, out lbAlike) == 3 && lbAlike;
            }

            fWallThat(lbParts, "door geometry: each frame part is two faces with the wall's picture and then one of the reveal's colour", "three parts");
            fWallThat(lbOutwards, "door geometry: every face of a frame part looks outwards (the reveal into the opening, the lintel's down)", "three parts");

            fDoorBox(lORight, null, out lOMin, out lOMax);

            bool lbPosts = lOMin.X == -32f && lOMax.X == -16f && lOMin.Y == lfBottom && lOMax.Y == lfTop && lOMin.Z == -1f && lOMax.Z == 1f;
            string lsPosts = fBoxText(lOMin, lOMax);

            fDoorBox(lOLeft, null, out lOMin, out lOMax);
            lbPosts &= lOMin.X == 16f && lOMax.X == 32f && lOMin.Y == lfBottom && lOMax.Y == lfTop && lOMin.Z == -1f && lOMax.Z == 1f;

            fWallThat(lbPosts, "door geometry: the posts fill the tile's width beside the opening, 16 to 32 on either side, as high as the door",
                lsPosts + " and " + fBoxText(lOMin, lOMax));

            fDoorBox(lOLintel, null, out lOMin, out lOMax);

            fWallThat(lOMin.X == -32f && lOMax.X == 32f && lOMin.Y == lfTop && lOMax.Y == UWWorldScale.CeilingHeight && lOMin.Z == -1f && lOMax.Z == 1f,
                "door geometry: the lintel spans the tile from the door's top to the ceiling", fBoxText(lOMin, lOMax));
        }
    }
}
