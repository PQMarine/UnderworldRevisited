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
        /// THE SHAPE OF A 3D MODEL AND ITS BODY'S BOX, IN THE CORE (cleanup plan 2, phase D2 step W12d, 2026-12-02):
        /// UWModelShape took over the corners and triangles of a model's faces from UWObjectSpawner.fSpawn3DModel (the
        /// layered corners in the mesh's axes, the corners that reach the ceiling, the fan, the ear clipping, the winding
        /// of a face seen from one side), UWModelBody the arithmetic of the box. Before the old builder went, the running
        /// game built every model object of both games with both and compared meshes and boxes value by value (smoke step
        /// 'model meshes'); from then on every model with geometry of both games is pinned here, as a hash per model in
        /// Pins/model-shape.txt (built for a ceiling 96 above the object's place). Beside the pin, the rules in numbers:
        /// a face of n corners gives n - 2 triangles within its own corners, a face seen from one side is wound towards
        /// it, the bridge covers one tile, the pillar reaches the ceiling, and the box grows to the table's height and
        /// width or to the picture's size. Re-record with --only ModelShape --record when a change is meant.
        /// </summary>
        private static void fCheckModelShape(CheckContext pOContext)
        {
            Check.Group("ModelShape (a 3D model's corners, triangles and box: pinned per model, the rules in numbers)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            fModelBodyRules();

            string lsUw1Exe = pOContext.DataPath == null ? null : DataPath.FindExe(pOContext.DataPath);
            string lsUw2Exe = pOContext.Uw2DataPath == null ? null : DataPath.FindExe(pOContext.Uw2DataPath, UWGameProfiles.Uw2);

            if (lsUw1Exe != null)
            {
                UW3DModelImport lOModels = new UW3DModelImport(lsUw1Exe, UWGameProfiles.Uw1.Models);

                fModelShapeOf("uw1", lOModels, lONow);
                fModelShapeRules(lOModels);
            }
            else
                Check.Pass("model shape: uw1", "no UW.EXE here: skipped");

            if (lsUw2Exe != null)
                fModelShapeOf("uw2", new UW3DModelImport(lsUw2Exe, UWGameProfiles.Uw2.Models), lONow);
            else
                Check.Pass("model shape: uw2", "no second game here: skipped");

            fComparePins(pOContext, "model-shape.txt", "model shape", lONow, lsKey => lsKey.Substring(0, 3));
        }

        /// <summary>The ceiling above the object's place that the pinned shapes are built for.</summary>
        private const float ModelShapeLocalCeiling = 96f;

        private static void fModelShapeOf(string psGame, UW3DModelImport pOModels, SortedDictionary<string, string> pONow)
        {
            int liModels = 0;
            int liFaces = 0;
            int liManyCorners = 0;
            int liOneSided = 0;
            List<string> lsTrouble = new List<string>();

            for (int liAt = 0; liAt < UW3DModelImport.Count; liAt++)
            {
                UW3DModel lOModel = pOModels.GetModel(liAt);

                if (lOModel == null || lOModel.Faces == null || lOModel.Faces.Count == 0 || lOModel.Vertices.Count == 0)
                    continue;

                UWModelShape lOShape = UWModelShape.Build(lOModel, ModelShapeLocalCeiling);
                List<UWVector3?> lOFronts = UW3DModelLayering.FaceFronts(lOModel);
                int liTriangles = 0;
                string lsHash;

                using (MemoryStream lOBytes = new MemoryStream())
                using (BinaryWriter lOOut = new BinaryWriter(lOBytes))
                using (SHA256 lOHash = SHA256.Create())
                {
                    fWrite(lOOut, lOShape.Positions);
                    fWrite(lOOut, lOShape.FaceStart);
                    fWrite(lOOut, lOShape.FaceCornerCount);

                    for (int liFace = 0; liFace < lOShape.FaceCount; liFace++)
                    {
                        int[] liCorners = lOShape.FaceTriangles[liFace];
                        int liCount = lOShape.FaceCornerCount[liFace];

                        lOOut.Write(lOShape.FaceOneSided[liFace]);
                        lOOut.Write(liCorners.Length);

                        foreach (int liCorner in liCorners)
                            lOOut.Write(liCorner);

                        liTriangles += liCorners.Length / 3;

                        if (liCount > 4)
                            liManyCorners++;

                        // n corners give n - 2 triangles, each of the face's own corners.
                        bool lbWithin = liCorners.Length == (liCount - 2) * 3;

                        foreach (int liCorner in liCorners)
                            lbWithin &= liCorner >= 0 && liCorner < liCount;

                        if (!lbWithin)
                            lsTrouble.Add("0x" + liAt.ToString("X2") + " face " + liFace + ": " + (liCorners.Length / 3) + " triangles of " + liCount + " corners");

                        // A face seen from one side: every triangle wound towards it.
                        if (lOShape.FaceOneSided[liFace] && lOFronts[liFace].HasValue)
                        {
                            UWVector3 lOFront = new UWVector3(lOFronts[liFace].Value.X, lOFronts[liFace].Value.Z, lOFronts[liFace].Value.Y);
                            int liBase = lOShape.FaceStart[liFace];

                            liOneSided++;

                            for (int i = 0; i + 2 < liCorners.Length; i += 3)
                            {
                                UWVector3 lOA = lOShape.Positions[liBase + liCorners[i]];
                                UWVector3 lOFacing = UWVector3.Cross(lOShape.Positions[liBase + liCorners[i + 1]] - lOA, lOShape.Positions[liBase + liCorners[i + 2]] - lOA);

                                if (UWVector3.Dot(lOFacing, lOFront) < 0f)
                                    lsTrouble.Add("0x" + liAt.ToString("X2") + " face " + liFace + ": a triangle wound away from its side");
                            }
                        }
                        else if (lOShape.FaceOneSided[liFace] != lOFronts[liFace].HasValue)
                            lsTrouble.Add("0x" + liAt.ToString("X2") + " face " + liFace + ": one-sided or not");
                    }

                    fWrite(lOOut, new List<UWVector3> { lOShape.Min, lOShape.Max });
                    lOOut.Flush();
                    lsHash = Convert.ToHexString(lOHash.ComputeHash(lOBytes.ToArray())).Substring(0, 24);
                }

                liModels++;
                liFaces += lOShape.FaceCount;
                pONow[string.Format("{0} model 0x{1:X2}", psGame, liAt)] = lOShape.FaceCount + " faces, " + lOShape.Positions.Count + " corners, "
                    + liTriangles + " triangles, " + lsHash;
            }

            Check.Str("model shape: " + psGame + ": every face of n corners gives n - 2 triangles of its own corners, a one-sided face wound towards its side ("
                + liModels + " models, " + liFaces + " faces, " + liManyCorners + " with more than four corners, " + liOneSided + " one-sided)",
                string.Join("; ", lsTrouble), string.Empty);
        }

        private static void fModelShapeRules(UW3DModelImport pOModels)
        {
            UW3DModel lOBridge = pOModels.GetModel(UW3DModelImport.ModelIndex.Bridge);

            if (lOBridge != null && lOBridge.Faces.Count > 0)
            {
                UWModelShape lOShape = UWModelShape.Build(lOBridge, ModelShapeLocalCeiling);

                fWallThat(Math.Abs(lOShape.Max.X - lOShape.Min.X - 64f) < 0.001f && Math.Abs(lOShape.Max.Z - lOShape.Min.Z - 64f) < 0.001f
                    && lOShape.Min.X == -28f && lOShape.Min.Z == -28f,
                    "model shape: the bridge covers one tile on the ground, built four units off its place (-28 to 36)",
                    fBoxText(lOShape.Min, lOShape.Max));
            }

            UW3DModel lOPillar = pOModels.GetModel(UW3DModelImport.ModelIndex.Pillar);

            if (lOPillar != null && lOPillar.Faces.Count > 0)
            {
                UWModelShape lOLow = UWModelShape.Build(lOPillar, 96f);
                UWModelShape lOHigh = UWModelShape.Build(lOPillar, 200f);

                fWallThat(lOPillar.CeilingVertexIndices.Count > 0 && lOLow.Max.Y == 96f && lOHigh.Max.Y == 200f && lOLow.Min.Y == lOHigh.Min.Y
                    && lOLow.Min.X == lOHigh.Min.X && lOLow.Max.Z == lOHigh.Max.Z,
                    "model shape: the pillar's top stands at the ceiling it is built for, the rest stays",
                    fBoxText(lOLow.Min, lOLow.Max) + " and " + fBoxText(lOHigh.Min, lOHigh.Max));
            }
        }

        private static void fModelBodyRules()
        {
            UWVector3 lOCentre;
            UWVector3 lOSize;

            // A table: lower and narrower in the table than its mesh. The box is the mesh's.
            UWModelBody.Box(new UWVector3(1f, 10f, 2f), new UWVector3(40f, 20f, 30f), 0f, false, true, 8, 1, 16, 16, out lOCentre, out lOSize);

            fWallThat(lOCentre.X == 1f && lOCentre.Y == 10f && lOCentre.Z == 2f && lOSize.X == 40f && lOSize.Y == 20f && lOSize.Z == 30f,
                "model body: a model larger than its table entry keeps its mesh's box", fPlaceText(lOCentre) + ", " + fPlaceText(lOSize));

            // A boulder: 30 by 20 by 30, the table says height 15 (30 units) and radius 3 (48 units across).
            UWModelBody.Box(new UWVector3(0f, 12f, 0f), new UWVector3(30f, 20f, 30f), 2f, false, true, 15, 3, 16, 16, out lOCentre, out lOSize);

            fWallThat(lOSize.X == 48f && lOSize.Z == 48f && lOSize.Y == 30f && lOCentre.Y == 2f + 15f && lOCentre.X == 0f && lOCentre.Z == 0f,
                "model body: a lower and narrower one grows to the table's height from its own bottom and to twice its radius across",
                fPlaceText(lOCentre) + ", " + fPlaceText(lOSize));

            // Without a table entry nothing grows.
            UWModelBody.Box(new UWVector3(0f, 12f, 0f), new UWVector3(30f, 20f, 30f), 2f, false, false, 15, 3, 16, 16, out lOCentre, out lOSize);

            fWallThat(lOSize.X == 30f && lOSize.Y == 20f && lOCentre.Y == 12f, "model body: without a table entry the box is the mesh's",
                fPlaceText(lOCentre) + ", " + fPlaceText(lOSize));

            // An arrow: 25 by 6 by 6 on the floor, its picture 16 by 14.
            UWModelBody.Box(new UWVector3(3f, 3f, 0f), new UWVector3(25f, 6f, 6f), 0f, true, true, 0, 1, 16, 14, out lOCentre, out lOSize);

            fWallThat(lOSize.X == 25f && lOSize.Y == 14f && lOSize.Z == 16f && lOCentre.Y == 7f && lOCentre.X == 3f && lOCentre.Z == 0f,
                "model body: a model one walks over is at least its picture's width across and its height tall, standing on its place, and takes nothing from the table",
                fPlaceText(lOCentre) + ", " + fPlaceText(lOSize));
        }
    }
}
