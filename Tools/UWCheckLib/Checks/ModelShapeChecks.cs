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
        /// THE SHAPE OF A 3D MODEL AND ITS BODY'S BOX, IN THE CORE:
        /// UWModelShape holds the corners and triangles of a model's faces (the
        /// layered corners in the mesh's axes, the corners that reach the ceiling, the fan, the ear clipping, the winding
        /// of a face seen from one side), UWModelBody the arithmetic of the box. Every model with geometry of both games
        /// is pinned here, as a hash per model in Pins/model-shape.txt (built for a ceiling 96 above the object's place).
        /// Beside the pin, the rules in numbers:
        /// a face of n corners gives n - 2 triangles within its own corners, a face seen from one side is wound towards
        /// it, the bridge covers one tile, the pillar reaches the ceiling, and the box grows to the table's height and
        /// width or to the picture's size. Re-record with --only ModelShape --record when a change is meant.
        /// </summary>
        private static void CheckModelShape(CheckContext context)
        {
            Check.Group("ModelShape (a 3D model's corners, triangles and box: pinned per model, the rules in numbers)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            ModelBodyRules();

            string uw1Exe = context.DataPath == null ? null : DataPath.FindExe(context.DataPath);
            string uw2Exe = context.Uw2DataPath == null ? null : DataPath.FindExe(context.Uw2DataPath, UWGameProfiles.Uw2);

            if (uw1Exe != null)
            {
                UW3DModelImport models = new UW3DModelImport(uw1Exe, UWGameProfiles.Uw1.Models);

                ModelShapeOf("uw1", models, now);
                ModelShapeRules(models);
            }
            else
                Check.Pass("model shape: uw1", "no UW.EXE here: skipped");

            if (uw2Exe != null)
                ModelShapeOf("uw2", new UW3DModelImport(uw2Exe, UWGameProfiles.Uw2.Models), now);
            else
                Check.Pass("model shape: uw2", "no second game here: skipped");

            ComparePins(context, "model-shape.txt", "model shape", now, key => key.Substring(0, 3));
        }

        /// <summary>The ceiling above the object's place that the pinned shapes are built for.</summary>
        private const float ModelShapeLocalCeiling = 96f;

        private static void ModelShapeOf(string game, UW3DModelImport models, SortedDictionary<string, string> now)
        {
            int modelCount = 0;
            int faces = 0;
            int manyCorners = 0;
            int oneSided = 0;
            List<string> trouble = new List<string>();

            for (int at = 0; at < UW3DModelImport.Count; at++)
            {
                UW3DModel model = models.GetModel(at);

                if (model == null || model.Faces == null || model.Faces.Count == 0 || model.Vertices.Count == 0)
                    continue;

                UWModelShape shape = UWModelShape.Build(model, ModelShapeLocalCeiling);
                List<UWVector3?> fronts = UW3DModelLayering.FaceFronts(model);
                int triangles = 0;
                string hash;

                using (MemoryStream bytes = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(bytes))
                using (SHA256 hasher = SHA256.Create())
                {
                    Write(writer, shape.Positions);
                    Write(writer, shape.FaceStart);
                    Write(writer, shape.FaceCornerCount);

                    for (int face = 0; face < shape.FaceCount; face++)
                    {
                        int[] corners = shape.FaceTriangles[face];
                        int count = shape.FaceCornerCount[face];

                        writer.Write(shape.FaceOneSided[face]);
                        writer.Write(corners.Length);

                        foreach (int corner in corners)
                            writer.Write(corner);

                        triangles += corners.Length / 3;

                        if (count > 4)
                            manyCorners++;

                        // n corners give n - 2 triangles, each of the face's own corners.
                        bool within = corners.Length == (count - 2) * 3;

                        foreach (int corner in corners)
                            within &= corner >= 0 && corner < count;

                        if (!within)
                            trouble.Add("0x" + at.ToString("X2") + " face " + face + ": " + (corners.Length / 3) + " triangles of " + count + " corners");

                        // A face seen from one side: every triangle wound towards it.
                        if (shape.FaceOneSided[face] && fronts[face].HasValue)
                        {
                            UWVector3 front = new UWVector3(fronts[face].Value.X, fronts[face].Value.Z, fronts[face].Value.Y);
                            int faceStart = shape.FaceStart[face];

                            oneSided++;

                            for (int i = 0; i + 2 < corners.Length; i += 3)
                            {
                                UWVector3 a = shape.Positions[faceStart + corners[i]];
                                UWVector3 facing = UWVector3.Cross(shape.Positions[faceStart + corners[i + 1]] - a, shape.Positions[faceStart + corners[i + 2]] - a);

                                if (UWVector3.Dot(facing, front) < 0f)
                                    trouble.Add("0x" + at.ToString("X2") + " face " + face + ": a triangle wound away from its side");
                            }
                        }
                        else if (shape.FaceOneSided[face] != fronts[face].HasValue)
                            trouble.Add("0x" + at.ToString("X2") + " face " + face + ": one-sided or not");
                    }

                    Write(writer, new List<UWVector3> { shape.Min, shape.Max });
                    writer.Flush();
                    hash = Convert.ToHexString(hasher.ComputeHash(bytes.ToArray())).Substring(0, 24);
                }

                modelCount++;
                faces += shape.FaceCount;
                now[string.Format("{0} model 0x{1:X2}", game, at)] = shape.FaceCount + " faces, " + shape.Positions.Count + " corners, "
                    + triangles + " triangles, " + hash;
            }

            Check.Str("model shape: " + game + ": every face of n corners gives n - 2 triangles of its own corners, a one-sided face wound towards its side ("
                + modelCount + " models, " + faces + " faces, " + manyCorners + " with more than four corners, " + oneSided + " one-sided)",
                string.Join("; ", trouble), string.Empty);
        }

        private static void ModelShapeRules(UW3DModelImport models)
        {
            UW3DModel bridge = models.GetModel(UW3DModelImport.ModelIndex.Bridge);

            if (bridge != null && bridge.Faces.Count > 0)
            {
                UWModelShape shape = UWModelShape.Build(bridge, ModelShapeLocalCeiling);

                WallThat(Math.Abs(shape.Max.X - shape.Min.X - 64f) < 0.001f && Math.Abs(shape.Max.Z - shape.Min.Z - 64f) < 0.001f
                    && shape.Min.X == -28f && shape.Min.Z == -28f,
                    "model shape: the bridge covers one tile on the ground, built four units off its place (-28 to 36)",
                    BoxText(shape.Min, shape.Max));
            }

            UW3DModel pillar = models.GetModel(UW3DModelImport.ModelIndex.Pillar);

            if (pillar != null && pillar.Faces.Count > 0)
            {
                UWModelShape low = UWModelShape.Build(pillar, 96f);
                UWModelShape high = UWModelShape.Build(pillar, 200f);

                WallThat(pillar.CeilingVertexIndices.Count > 0 && low.Max.Y == 96f && high.Max.Y == 200f && low.Min.Y == high.Min.Y
                    && low.Min.X == high.Min.X && low.Max.Z == high.Max.Z,
                    "model shape: the pillar's top stands at the ceiling it is built for, the rest stays",
                    BoxText(low.Min, low.Max) + " and " + BoxText(high.Min, high.Max));
            }
        }

        private static void ModelBodyRules()
        {
            UWVector3 centre;
            UWVector3 size;

            // A table: lower and narrower in the table than its mesh. The box is the mesh's.
            UWModelBody.Box(new UWVector3(1f, 10f, 2f), new UWVector3(40f, 20f, 30f), 0f, false, true, 8, 1, 16, 16, out centre, out size);

            WallThat(centre.X == 1f && centre.Y == 10f && centre.Z == 2f && size.X == 40f && size.Y == 20f && size.Z == 30f,
                "model body: a model larger than its table entry keeps its mesh's box", PlaceText(centre) + ", " + PlaceText(size));

            // A boulder: 30 by 20 by 30, the table says height 15 (30 units) and radius 3 (48 units across).
            UWModelBody.Box(new UWVector3(0f, 12f, 0f), new UWVector3(30f, 20f, 30f), 2f, false, true, 15, 3, 16, 16, out centre, out size);

            WallThat(size.X == 48f && size.Z == 48f && size.Y == 30f && centre.Y == 2f + 15f && centre.X == 0f && centre.Z == 0f,
                "model body: a lower and narrower one grows to the table's height from its own bottom and to twice its radius across",
                PlaceText(centre) + ", " + PlaceText(size));

            // Without a table entry nothing grows.
            UWModelBody.Box(new UWVector3(0f, 12f, 0f), new UWVector3(30f, 20f, 30f), 2f, false, false, 15, 3, 16, 16, out centre, out size);

            WallThat(size.X == 30f && size.Y == 20f && centre.Y == 12f, "model body: without a table entry the box is the mesh's",
                PlaceText(centre) + ", " + PlaceText(size));

            // An arrow: 25 by 6 by 6 on the floor, its picture 16 by 14.
            UWModelBody.Box(new UWVector3(3f, 3f, 0f), new UWVector3(25f, 6f, 6f), 0f, true, true, 0, 1, 16, 14, out centre, out size);

            WallThat(size.X == 25f && size.Y == 14f && size.Z == 16f && centre.Y == 7f && centre.X == 3f && centre.Z == 0f,
                "model body: a model one walks over is at least its picture's width across and its height tall, standing on its place, and takes nothing from the table",
                PlaceText(centre) + ", " + PlaceText(size));
        }
    }
}
