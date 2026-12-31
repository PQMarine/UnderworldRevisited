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
        /// WHERE A THING IS DRAWN, IN THE CORE: UWDrawnPlace.
        /// Every object of both games is pinned in every tile of every level as a free thing, a
        /// wall thing, a model and a door, as a hash per level in Pins/drawn-place.txt. Beside the pin, the rules in
        /// numbers: the draw offset on both ground axes, a model at 4 of our units within its eighth, a wall thing at 7
        /// reaching the tile's edge across the wall, a door at sub-tile 0 four units inside its tile's edge and one
        /// without the sub-tile rule on the centre. Re-record with --only DrawnPlace --record when a change is meant.
        /// </summary>
        private static void CheckDrawnPlace(CheckContext context)
        {
            Check.Group("DrawnPlace (where a free thing, a wall thing, a model and a door are drawn: pinned per level, the rules in numbers)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            DrawnPlaceRules();

            if (context.Data != null && context.Data.Session.World.Levels != null)
                DrawnPlaceOf("uw1", context.Data, now);

            if (context.Uw2DataPath != null)
                DrawnPlaceOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), now);
            else
                Check.Pass("drawn place: uw2", "no second game here: skipped");

            ComparePins(context, "drawn-place.txt", "drawn place", now, key => key.Substring(0, 3));
        }

        /// <summary>Half the thickness of the thickest door part, as the spawner passes it (its DoorAssemblyHalfDepth).</summary>
        private const float DrawnPlaceDoorHalfDepth = 1.5f;

        private static void Write(BinaryWriter writer, UWVector3 vector)
        {
            writer.Write(BitConverter.SingleToInt32Bits(vector.X));
            writer.Write(BitConverter.SingleToInt32Bits(vector.Y));
            writer.Write(BitConverter.SingleToInt32Bits(vector.Z));
        }

        private static void DrawnPlaceOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int levels = 0;
            int objects = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                int levelObjects = 0;
                string hash;

                using (MemoryStream bytes = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(bytes))
                using (SHA256 hasher = SHA256.Create())
                {
                    for (int at = 0; at < level.TileData.Length; at++)
                    {
                        UWTile tile = level.TileData[at];

                        if (tile == null || tile.ObjectsInTile == null)
                            continue;

                        int x = at % UWWorldScale.TilesPerAxis;
                        int z = at / UWWorldScale.TilesPerAxis;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null)
                                continue;

                            writer.Write(at);
                            writer.Write(obj.ID);
                            Write(writer, UWDrawnPlace.Object(x, z, obj));
                            Write(writer, UWDrawnPlace.Decal(x, z, obj));
                            Write(writer, UWDrawnPlace.Model(x, z, obj));
                            Write(writer, UWDrawnPlace.Door(x, z, obj, true, UWDrawnPlace.DefaultDoorSubTileReference,
                                DrawnPlaceDoorHalfDepth));
                            levelObjects++;
                        }
                    }

                    writer.Flush();
                    hash = Convert.ToHexString(hasher.ComputeHash(bytes.ToArray())).Substring(0, 24);
                }

                levels++;
                objects += levelObjects;
                now[string.Format("{0} level {1:00}", game, levelIndex + 1)] = levelObjects + " objects, " + hash;
            }

            Check.Pass("drawn place: " + game, levels + " levels, " + objects + " objects in their tiles");
        }

        private static void DrawnPlaceRules()
        {
            // Tile 10/20: its centre at 640/1280, its lower corner at 608/1248.
            UWObject obj = new UWObject(1) { XPos = 7, YPos = 0, ZPos = 16, Heading = 0 };
            UWVector3 spot = UWDrawnPlace.Spot(10, 20, obj);
            UWVector3 objectPlace = UWDrawnPlace.Object(10, 20, obj);
            UWVector3 model = UWDrawnPlace.Model(10, 20, obj);

            WallThat(spot.X == 608f + 56f + 3.75f && spot.Z == 1248f + 3.75f && spot.Y == 32f,
                "drawn place: a spot is the eighth's corner plus 3.75, the height two units a zpos step", PlaceText(spot));
            WallThat(objectPlace.X == spot.X + 0.1f && objectPlace.Z == spot.Z + 0.1f && objectPlace.Y == spot.Y,
                "drawn place: a free thing is drawn a tenth off its spot on both ground axes", PlaceText(objectPlace));
            WallThat(Math.Abs(model.X - (608f + 56f + 4f)) < 0.0001f && Math.Abs(model.Z - (1248f + 4f)) < 0.0001f,
                "drawn place: a model stands at 4 of our units within its eighth (16 of the original's)", PlaceText(model));

            // A plaque facing north or south (heading 0 or 4) hangs on a wall that runs along X: across the wall is Z.
            UWObject plaque = new UWObject(1) { XPos = 3, YPos = 7, ZPos = 16, Heading = 0 };
            UWVector3 decal = UWDrawnPlace.Decal(10, 20, plaque);

            WallThat(decal.Z == 1248f + 63f + 0.1f && decal.X == 608f + 24f + 3.75f + 0.1f,
                "drawn place: a wall thing at 7 reaches a unit before the tile's edge across the wall, and stands along it where every object does",
                PlaceText(decal));

            plaque.Heading = 2;
            plaque.XPos = 7;
            plaque.YPos = 3;
            decal = UWDrawnPlace.Decal(10, 20, plaque);

            WallThat(decal.X == 608f + 63f + 0.1f && decal.Z == 1248f + 24f + 3.75f + 0.1f,
                "drawn place: the same for a wall along Z (heading 2 or 6)", PlaceText(decal));

            // The secret door of level 1, 35/58, measured in the original: sub-tile 0, four units inside the tile's edge.
            UWObject door = new UWObject(0x140) { XPos = 0, YPos = 4, ZPos = 16, Heading = 2 };
            UWVector3 at = UWDrawnPlace.Door(10, 20, door, true, UWDrawnPlace.DefaultDoorSubTileReference, DrawnPlaceDoorHalfDepth);

            WallThat(at.X == 640f - 28f && at.Z == 1280f && at.Y == 0f,
                "drawn place: a door at sub-tile 0 stands four units inside its tile's edge, centred in the opening", PlaceText(at));

            at = UWDrawnPlace.Door(10, 20, door, false, UWDrawnPlace.DefaultDoorSubTileReference, DrawnPlaceDoorHalfDepth);

            WallThat(at.X == 640f && at.Z == 1280f, "drawn place: without the sub-tile rule a door stands on the tile's centre", PlaceText(at));

            door.XPos = 7;
            at = UWDrawnPlace.Door(10, 20, door, true, 4f, DrawnPlaceDoorHalfDepth);

            WallThat(at.X == 640f + 24f, "drawn place: a door at 7 with the reference 4 stands three eighths past the centre", PlaceText(at));

            door.XPos = 0;
            at = UWDrawnPlace.Door(10, 20, door, true, 4f, DrawnPlaceDoorHalfDepth);

            WallThat(at.X == 640f - 30.5f, "drawn place: a door on the tile's edge is held half its thickness inside", PlaceText(at));
        }

        private static string PlaceText(UWVector3 at)
        {
            return at.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " / "
                + at.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " / "
                + at.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
