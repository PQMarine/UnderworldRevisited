using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S 3D MODELS: UW3DModelImport reads UW2.EXE at the second game's layout (UW3DModelLayout.Uw2). Every
    /// model the table names runs through the interpreter without an unknown opcode and without being cut off (the second
    /// game's one new opcode, 0xD2 do_compact_map, on model 0x0A); the models both games have keep the first game's shape
    /// but for four (the arrow 0x08, 0x0D, the table 0x18, the chair 0x1C; counted index by index);
    /// the object-to-model table after the colour records names only models with geometry; the first game's import is
    /// unchanged (the Models group pins it).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUw2Models(CheckContext context)
        {
            Check.Group("The second game's 3D models from UW2.EXE (UW2 plan, phase 1 step 5)");

            string uw2Exe = context.Uw2DataPath == null ? null : DataPath.FindExe(context.Uw2DataPath, UWGameProfiles.Uw2);
            string uw1Exe = context.DataPath == null ? null : DataPath.FindExe(context.DataPath);

            if (uw2Exe == null)
            {
                Check.Pass("uw2 models", "no second game here: skipped");

                return;
            }

            UW3DModelImport uw2 = new UW3DModelImport(uw2Exe, UWGameProfiles.Uw2.Models);
            UW3DModelImport uw1 = uw1Exe != null ? new UW3DModelImport(uw1Exe, UWGameProfiles.Uw1.Models) : null;
            int models = 0;
            int faces = 0;
            List<string> trouble = new List<string>();
            List<string> changed = new List<string>();
            HashSet<int> withGeometry = new HashSet<int>();

            for (int at = 0; at < UW3DModelImport.Count; at++)
            {
                UW3DModel model = uw2.GetModel(at);

                // Every model the table names, with faces or without (model 0x0A had none while 0xD2 was unknown).
                if (model != null && model.UnknownNodeIds.Count > 0)
                    trouble.Add("0x" + at.ToString("X2") + " unknown " + string.Join(",", model.UnknownNodeIds));

                if (model == null || model.Faces == null || model.Faces.Count == 0)
                    continue;

                models++;
                faces += model.Faces.Count;
                withGeometry.Add(at);

                UW3DModel first = uw1 != null ? uw1.GetModel(at) : null;

                if (first != null && first.Faces != null && first.Faces.Count > 0
                    && (first.Faces.Count != model.Faces.Count || first.Vertices.Count != model.Vertices.Count))
                    changed.Add("0x" + at.ToString("X2"));
            }

            Check.Str("uw2 models: models with geometry and their faces (as read)", models + " " + faces, "30 583");
            Check.Str("uw2 models: ... every one without an unknown opcode", string.Join("; ", trouble), string.Empty);
            Check.Str("uw2 models: the models both games have that differ in vertices or faces (as read)", string.Join(" ", changed), "0x08 0x0D 0x18 0x1C");
            Check.Bool("uw2 models: the door frame's first colour from the second game's record", uw2.GetPrimaryPaletteIndex(UW3DModelImport.ModelIndex.DoorFrame) != 0, true);
            // The door leaf's narrow sides (UWObjectSpawner.SpawnDoor; UnderworldExhumed DRAWOBJ.C rect_cols[0xE]).
            Check.Str("uw2 models: the door leaf's side colour, first and second game", (uw1 != null ? uw1.GetPrimaryPaletteIndex(UW3DModelImport.ModelIndex.DoorLeaf).ToString("X2") : "--") + " " + uw2.GetPrimaryPaletteIndex(UW3DModelImport.ModelIndex.DoorLeaf).ToString("X2"), "EC 8F");

            // The model of each 3D object type, items 0x150 to 0x16F: a model with geometry or none.
            byte[] exe = File.ReadAllBytes(uw2Exe);
            List<string> noGeometry = new List<string>();
            int typed = 0;

            for (int type = 0; type < 32; type++)
            {
                int model = (short)UWBinary.ReadU16(exe, UW3DModelLayout.Uw2ObjectModelsStart + (2 * type));

                if (model < 0)
                    continue;

                typed++;

                if (!withGeometry.Contains(model))
                    noGeometry.Add("0x" + (0x150 + type).ToString("X3") + ":" + model);
            }

            Check.Str("uw2 models: the 3D object types with a model (as read), each model with geometry", typed + " " + string.Join(" ", noGeometry), "26 ");

            // The importer's lookup of that table (UW3DModelImport.GetObjectModel): the bed, the large blackrock gem and the shelf
            // of the second game; the first game's table names the shrine and the bench as its mapping does.
            Check.Str("uw2 models: GetObjectModel - bed, large blackrock gem, shelf; none past the table or below it",
                uw2.GetObjectModel(0x167) + " " + uw2.GetObjectModel(0x168) + " " + uw2.GetObjectModel(0x169) + " "
                + uw2.GetObjectModel(0x16F) + " " + uw2.GetObjectModel(0x170) + " " + uw2.GetObjectModel(0x14F),
                "29 30 31 -1 -1 -1");

            // THE LARGE BLACKROCK GEM (UWBlackrockGemLook, do_rect model 0x1E): the registers its faces are painted from,
            // and the colours: facets 0 and 3 used, facet 5 shown, the rest dark; the body pulsing; all used blinking.
            SortedSet<int> gemRegisters = new SortedSet<int>();

            foreach (UW3DModelFace face in uw2.GetModel(UWBlackrockGemLook.Model).Faces)
                if (face.Uvs == null)
                    gemRegisters.Add(face.ColorRegister);

            List<string> facets = new List<string>();

            foreach (int register in new[] { 0, 1, 2, 0xC, 0xD, 0xE, 0xF, 0x10 })
                facets.Add(UWBlackrockGemLook.Colour(register, 0x09, 5, 0).ToString("X2"));

            Check.Str("uw2 models: the gem's face registers (as read); facets 0 and 3 used, 5 shown; the body over 512 ticks; all used",
                string.Join(",", gemRegisters) + " | " + string.Join(" ", facets) + " | "
                + UWBlackrockGemLook.Colour(3, 0x09, 5, 0).ToString("X2") + UWBlackrockGemLook.Colour(3, 0x09, 5, 0xC0).ToString("X2")
                + UWBlackrockGemLook.Colour(3, 0x09, 5, 0x100).ToString("X2") + UWBlackrockGemLook.Colour(3, 0x09, 5, 0x1C0).ToString("X2")
                + " | " + UWBlackrockGemLook.Colour(3, 0xFF, 5, 0).ToString("X2") + UWBlackrockGemLook.Colour(0, 0xFF, 5, 0).ToString("X2")
                + UWBlackrockGemLook.Colour(0, 0xFF, 5, 0x80).ToString("X2") + UWBlackrockGemLook.Colour(4, 0x09, 5, 0),
                "0,1,2,3,12,13,14,15,16 | 4D 52 52 4D 52 4F 52 52 | 53565653 | 504C4F-1");

            // THE MOONGATE (UWMoongateLook, do_rect's flag 0x80): its faces (record colour, Gouraud, the corner shades as read) in
            // both games, and the colour of the Void's yellow gate (link 0x237) over 512 ticks of the clock, a face with record
            // colour 2, and the volcano gate (link 0x2C0).
            foreach (UW3DModelImport game in new[] { uw2, uw1 })
            {
                if (game == null)
                    continue;

                UW3DModel gate = game.GetModel(UWMoongateLook.Model);
                List<string> gateFaces = new List<string>();

                foreach (UW3DModelFace face in gate.Faces)
                    gateFaces.Add(face.ColorIndex + (face.IsGouraud ? "g" : "f"));

                List<string> shades = new List<string>();

                foreach (KeyValuePair<int, byte> shade in gate.VertexDarkValues)
                    shades.Add(shade.Value.ToString());

                Check.Str("models: the moongate's faces and corner shades as read (" + (game == uw2 ? "uw2" : "uw1") + ")",
                    string.Join(",", gateFaces) + " | " + string.Join("", shades), "0g,0g,0g,0g | 555522220");
            }

            // THE FACES SEEN FROM ONE SIDE (UW3DModelLayering.FaceFronts): the inner sides of the Void's bridges are see-through in
            // the original. The bridge's deck from above, its underside from below, its two side walls from outside, in both games;
            // and how many of the chest's faces are one-sided.
            foreach (UW3DModelImport game in new[] { uw2, uw1 })
            {
                if (game == null)
                    continue;

                List<string> fronts = new List<string>();

                foreach (UWVector3? front in UW3DModelLayering.FaceFronts(game.GetModel(UW3DModelImport.ModelIndex.Bridge)))
                    fronts.Add(front.HasValue
                        ? string.Format("{0:0},{1:0},{2:0}", front.Value.X, front.Value.Y, front.Value.Z) : "both");

                Check.Str("models: the bridge's faces seen from one side, X,Y,height (" + (game == uw2 ? "uw2" : "uw1") + ")",
                    string.Join(" ", fronts), "0,0,1 0,0,-1 1,0,0 -1,0,0");
            }

            List<string> gateColours = new List<string>();

            for (int tick = 0; tick < 0x200; tick += 0x40)
                gateColours.Add(UWMoongateLook.Colour(0x237, 0, tick).ToString("X2"));

            Check.Str("models: the moongate's colour over the clock (link 0x237), record colour 2, the volcano gate",
                string.Join(" ", gateColours) + " | " + UWMoongateLook.Colour(0x237, 2, 0x40).ToString("X2") + " | "
                + UWMoongateLook.Colour(0x2C0, 0, 0).ToString("X2"),
                "37 38 39 3A 3A 39 38 37 | 3A | C0");

            if (uw1 != null)
                Check.Str("uw2 models: the first game's table through GetObjectModel - shrine, bench",
                    uw1.GetObjectModel(0x157) + " " + uw1.GetObjectModel(0x150),
                    UW3DModelImport.ModelIndex.Shrine + " " + UW3DModelImport.ModelIndex.Bench);

            // The original paints a back-face test's faces in program order (UW3DModelLayering): only a face covering an earlier
            // one moves - how many move and how far at most (in model units): the chest in either game, the portcullis, the three
            // boulders, the shrine, the table.
            if (uw1 != null)
                Check.Str("models: faces moved to paint over (count, farthest in units): chest uw1, uw2 | portcullis | boulders | shrine | table",
                    Layered(uw1.GetModel(UW3DModelImport.ModelIndex.Chest)) + " | " + Layered(uw2.GetModel(UW3DModelImport.ModelIndex.Chest))
                    + " | " + Layered(uw1.GetModel(UW3DModelImport.ModelIndex.Portcullis)) + " | "
                    + Layered(uw1.GetModel(UW3DModelImport.ModelIndex.SmallBoulder)) + ", " + Layered(uw1.GetModel(UW3DModelImport.ModelIndex.MediumBoulder))
                    + ", " + Layered(uw1.GetModel(UW3DModelImport.ModelIndex.LargeBoulder)) + " | " + Layered(uw1.GetModel(UW3DModelImport.ModelIndex.Shrine))
                    + " | " + Layered(uw1.GetModel(UW3DModelImport.ModelIndex.Table)),
                    "19 1.51 | 19 1.51 | 0 0.00 | 0 0.00, 0 0.00, 0 0.00 | 0 0.00 | 0 0.00");

            // IN FRONT OF THE EARLIER FACE'S FRONTMOST CORNER: the second game's bed has a triangle of the grey sheet's side that
            // must not show through the cover's side painted after it. The bed's two long sides (faces 12 under 13, 15 under 16),
            // how far the sheet's frontmost corner stands in front of the cover's plane, in model units - negative is behind.
            Check.Str("uw2 models: the bed's cover sides in front of the sheet's (frontmost sheet corner, units)",
                Frontmost(uw2.GetModel(0x1D), 12, 13).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " "
                + Frontmost(uw2.GetModel(0x1D), 15, 16).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                "-0.35 -0.35");

            // THE T-JUNCTIONS (UW3DModelLayering.CloseTJunctions, run by the import): the shrine's loop and crossbar, the
            // large boulder - the faces' corner counts after it, and a second run finds nothing more.
            if (uw1 != null)
            {
                UW3DModel shrine = uw1.GetModel(UW3DModelImport.ModelIndex.Shrine);
                UW3DModel large = uw1.GetModel(UW3DModelImport.ModelIndex.LargeBoulder);
                int shrineCorners = 0, largeCorners = 0;

                foreach (UW3DModelFace face in shrine.Faces)
                    shrineCorners += face.VertexIndices.Count;

                foreach (UW3DModelFace face in large.Faces)
                    largeCorners += face.VertexIndices.Count;

                Check.Str("models: corners after closing the T-junctions (shrine, large boulder), and a second run",
                    shrineCorners + " " + largeCorners + " | " + UW3DModelLayering.CloseTJunctions(shrine) + " " + UW3DModelLayering.CloseTJunctions(large),
                    "261 181 | 0 0");
            }
        }

        /// <summary>How far the frontmost laid corner of face under stands in front of face over's laid plane, in model
        /// units (a tile is 256), the plane's normal towards the side over's innermost back-face test shows.</summary>
        private static double Frontmost(UW3DModel model, int under, int over)
        {
            List<UWVector3[]> corners = UW3DModelLayering.FaceCorners(model);
            UWVector3[] overCorners = corners[over];
            double x = 0, y = 0, z = 0, cx = 0, cy = 0, cz = 0;

            for (int at = 0; at < overCorners.Length; at++)
            {
                UWVector3 a = overCorners[at];
                UWVector3 b = overCorners[(at + 1) % overCorners.Length];

                x += (a.Y - b.Y) * (a.Z + b.Z);
                y += (a.Z - b.Z) * (a.X + b.X);
                z += (a.X - b.X) * (a.Y + b.Y);
                cx += a.X;
                cy += a.Y;
                cz += a.Z;
            }

            double length = System.Math.Sqrt(x * x + y * y + z * z);
            List<UW3DModelSideTest> tests = model.Faces[over].SideTests;
            UW3DModelSideTest test = tests[tests.Count - 1];
            double sign = x * test.NX < 0 ? -1 : 1;

            x *= sign / length;
            y *= sign / length;
            z *= sign / length;

            double d = -(x * cx + y * cy + z * cz) / overCorners.Length;
            double worst = double.MinValue;

            foreach (UWVector3 v in corners[under])
                worst = System.Math.Max(worst, x * v.X + y * v.Y + z * v.Z + d);

            return worst * 256;
        }

        private static string Layered(UW3DModel model)
        {
            List<UWVector3[]> corners = UW3DModelLayering.FaceCorners(model);
            int moved = 0;
            double farthest = 0;

            for (int face = 0; face < model.Faces.Count; face++)
            {
                double faceShift = 0;

                for (int at = 0; at < corners[face].Length; at++)
                {
                    UWVector3 from = model.Vertices[model.Faces[face].VertexIndices[at]];
                    UWVector3 to = corners[face][at];
                    double x = from.X - to.X, y = from.Y - to.Y, z = from.Z - to.Z;

                    faceShift = System.Math.Max(faceShift, System.Math.Sqrt(x * x + y * y + z * z) * 256);
                }

                if (faceShift > 0.001)
                    moved++;

                farthest = System.Math.Max(farthest, faceShift);
            }

            return moved + " " + farthest.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
