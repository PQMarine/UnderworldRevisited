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
        /// WHERE A THING IS DRAWN, IN THE CORE (cleanup plan 2, phase D2 step W12b, 2026-12-02): UWDrawnPlace took over
        /// UWViewpoint.SubTileToWorld and the spawner's four placement functions. Before the old ones went, the running
        /// game placed every object of both games with both and compared the positions value by value (smoke step
        /// 'placement'); from then on they are pinned here - every object in every tile of every level as a free thing, a
        /// wall thing, a model and a door, as a hash per level in Pins/drawn-place.txt. Beside the pin, the rules in
        /// numbers: the draw offset on both ground axes, a model at 4 of our units within its eighth, a wall thing at 7
        /// reaching the tile's edge across the wall, a door at sub-tile 0 four units inside its tile's edge and one
        /// without the sub-tile rule on the centre. Re-record with --only DrawnPlace --record when a change is meant.
        /// </summary>
        private static void fCheckDrawnPlace(CheckContext pOContext)
        {
            Check.Group("DrawnPlace (where a free thing, a wall thing, a model and a door are drawn: pinned per level, the rules in numbers)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            fDrawnPlaceRules();

            if (pOContext.Data != null && pOContext.Data.Levels != null)
                fDrawnPlaceOf("uw1", pOContext.Data, lONow);

            if (pOContext.Uw2DataPath != null)
                fDrawnPlaceOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lONow);
            else
                Check.Pass("drawn place: uw2", "no second game here: skipped");

            fComparePins(pOContext, "drawn-place.txt", "drawn place", lONow, lsKey => lsKey.Substring(0, 3));
        }

        /// <summary>Half the thickness of the thickest door part, as the spawner passes it (its DoorAssemblyHalfDepth).</summary>
        private const float DrawnPlaceDoorHalfDepth = 1.5f;

        private static void fWrite(BinaryWriter pOOut, UWVector3 pOVector)
        {
            pOOut.Write(BitConverter.SingleToInt32Bits(pOVector.X));
            pOOut.Write(BitConverter.SingleToInt32Bits(pOVector.Y));
            pOOut.Write(BitConverter.SingleToInt32Bits(pOVector.Z));
        }

        private static void fDrawnPlaceOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liLevels = 0;
            int liObjects = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.TileData == null)
                    continue;

                int liLevelObjects = 0;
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

                        int liX = liAt % UWWorldScale.TilesPerAxis;
                        int liZ = liAt / UWWorldScale.TilesPerAxis;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (lOObject == null)
                                continue;

                            lOOut.Write(liAt);
                            lOOut.Write(lOObject.ID);
                            fWrite(lOOut, UWDrawnPlace.Object(liX, liZ, lOObject));
                            fWrite(lOOut, UWDrawnPlace.Decal(liX, liZ, lOObject));
                            fWrite(lOOut, UWDrawnPlace.Model(liX, liZ, lOObject));
                            fWrite(lOOut, UWDrawnPlace.Door(liX, liZ, lOObject, true, UWDrawnPlace.DefaultDoorSubTileReference,
                                DrawnPlaceDoorHalfDepth));
                            liLevelObjects++;
                        }
                    }

                    lOOut.Flush();
                    lsHash = Convert.ToHexString(lOHash.ComputeHash(lOBytes.ToArray())).Substring(0, 24);
                }

                liLevels++;
                liObjects += liLevelObjects;
                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = liLevelObjects + " objects, " + lsHash;
            }

            Check.Pass("drawn place: " + psGame, liLevels + " levels, " + liObjects + " objects in their tiles");
        }

        private static void fDrawnPlaceRules()
        {
            // Tile 10/20: its centre at 640/1280, its lower corner at 608/1248.
            UWObject lOThing = new UWObject(1) { XPos = 7, YPos = 0, ZPos = 16, Heading = 0 };
            UWVector3 lOSpot = UWDrawnPlace.Spot(10, 20, lOThing);
            UWVector3 lOObject = UWDrawnPlace.Object(10, 20, lOThing);
            UWVector3 lOModel = UWDrawnPlace.Model(10, 20, lOThing);

            fWallThat(lOSpot.X == 608f + 56f + 3.75f && lOSpot.Z == 1248f + 3.75f && lOSpot.Y == 32f,
                "drawn place: a spot is the eighth's corner plus 3.75, the height two units a zpos step", fPlaceText(lOSpot));
            fWallThat(lOObject.X == lOSpot.X + 0.1f && lOObject.Z == lOSpot.Z + 0.1f && lOObject.Y == lOSpot.Y,
                "drawn place: a free thing is drawn a tenth off its spot on both ground axes", fPlaceText(lOObject));
            fWallThat(Math.Abs(lOModel.X - (608f + 56f + 4f)) < 0.0001f && Math.Abs(lOModel.Z - (1248f + 4f)) < 0.0001f,
                "drawn place: a model stands at 4 of our units within its eighth (16 of the original's)", fPlaceText(lOModel));

            // A plaque facing north or south (heading 0 or 4) hangs on a wall that runs along X: across the wall is Z.
            UWObject lOPlaque = new UWObject(1) { XPos = 3, YPos = 7, ZPos = 16, Heading = 0 };
            UWVector3 lODecal = UWDrawnPlace.Decal(10, 20, lOPlaque);

            fWallThat(lODecal.Z == 1248f + 63f + 0.1f && lODecal.X == 608f + 24f + 3.75f + 0.1f,
                "drawn place: a wall thing at 7 reaches a unit before the tile's edge across the wall, and stands along it where every object does",
                fPlaceText(lODecal));

            lOPlaque.Heading = 2;
            lOPlaque.XPos = 7;
            lOPlaque.YPos = 3;
            lODecal = UWDrawnPlace.Decal(10, 20, lOPlaque);

            fWallThat(lODecal.X == 608f + 63f + 0.1f && lODecal.Z == 1248f + 24f + 3.75f + 0.1f,
                "drawn place: the same for a wall along Z (heading 2 or 6)", fPlaceText(lODecal));

            // The secret door of level 1, 35/58, measured in the original: sub-tile 0, four units inside the tile's edge.
            UWObject lODoor = new UWObject(0x140) { XPos = 0, YPos = 4, ZPos = 16, Heading = 2 };
            UWVector3 lOAt = UWDrawnPlace.Door(10, 20, lODoor, true, UWDrawnPlace.DefaultDoorSubTileReference, DrawnPlaceDoorHalfDepth);

            fWallThat(lOAt.X == 640f - 28f && lOAt.Z == 1280f && lOAt.Y == 0f,
                "drawn place: a door at sub-tile 0 stands four units inside its tile's edge, centred in the opening", fPlaceText(lOAt));

            lOAt = UWDrawnPlace.Door(10, 20, lODoor, false, UWDrawnPlace.DefaultDoorSubTileReference, DrawnPlaceDoorHalfDepth);

            fWallThat(lOAt.X == 640f && lOAt.Z == 1280f, "drawn place: without the sub-tile rule a door stands on the tile's centre", fPlaceText(lOAt));

            lODoor.XPos = 7;
            lOAt = UWDrawnPlace.Door(10, 20, lODoor, true, 4f, DrawnPlaceDoorHalfDepth);

            fWallThat(lOAt.X == 640f + 24f, "drawn place: a door at 7 with the reference 4 stands three eighths past the centre", fPlaceText(lOAt));

            lODoor.XPos = 0;
            lOAt = UWDrawnPlace.Door(10, 20, lODoor, true, 4f, DrawnPlaceDoorHalfDepth);

            fWallThat(lOAt.X == 640f - 30.5f, "drawn place: a door on the tile's edge is held half its thickness inside", fPlaceText(lOAt));
        }

        private static string fPlaceText(UWVector3 pOAt)
        {
            return pOAt.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " / "
                + pOAt.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " / "
                + pOAt.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
