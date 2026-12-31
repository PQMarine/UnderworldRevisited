#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ORIGINAL PAINTS A MODEL'S FACES IN PROGRAM ORDER. The model interpreter (INTERP.ASM) has no depth buffer: a
    /// back-face test (jnorm, UW3DModelSideTest) opens a region, the faces in it are drawn one over the other in the order
    /// the program lists them, the later on top. The chest's metal bands follow their wooden face in the same region and lie
    /// in its plane or up to two units under it (the long side's band at a constant x, the wood leaning out with height),
    /// so with our depth buffer the wood would win.
    ///
    /// Rebuilt for the mesh: a face lying in the plane of its innermost back-face test (every corner within PlaneTolerance)
    /// is put exactly onto that plane and lifted off it by RankOffset for each face before it in the same region, along
    /// the side the test shows. A face that does not lie in its test's plane - a test guarding a group of faces facing
    /// different ways - stays as it is.
    ///
    /// ACROSS REGIONS TOO: the chest's corner bands have back-face tests of their own, planes tilted a little against the
    /// wood they lie on, and come later in the program - so the original paints them over the wood, while our depth buffer
    /// would let the wood win below the line where the two planes cross. A later face whose plane is nearly that of an
    /// earlier one (normals within ParallelCosine, every corner within PlaneTolerance of it) is pushed to lie at least
    /// RankOffset in front of it.
    ///
    /// ONLY A FACE THAT COVERS AN EARLIER ONE MOVES: facets of two or three triangles in one plane lie side by side and
    /// cover nothing (the boulders, the shrine); moving them would split shared corners and open thin cracks to the
    /// background, since the faces are one-sided (FaceFronts). So a face keeps the model's corners unless it overlaps an
    /// earlier face of nearly the same surface (the chest's bands on its wood); such a face goes onto its test's plane and
    /// then at least RankOffset in front of every face it covers, measured from that face's own plane.
    /// </summary>
    public static class UW3DModelLayering
    {
        /// <summary>How far a corner may lie off the test's plane and still count as in it: four model units (a tile is 256).</summary>
        public const float PlaneTolerance = 4f / 256f;

        /// <summary>The lift per face painted before it in the same region: a third of a model unit.</summary>
        public const float RankOffset = 0.35f / 256f;

        /// <summary>Two faces' planes count as one surface when their normals are this close (about eleven degrees).</summary>
        public const double ParallelCosine = 0.98;

        private struct LaidFace
        {
            /// <summary>The corners as laid (an overlay moved, else the model's).</summary>
            public UWVector3[] Corners;

            /// <summary>The model's own corners, for the overlap test.</summary>
            public UWVector3[] Original;

            /// <summary>The test's plane normal, towards the side the test shows.</summary>
            public double NX, NY, NZ;

            /// <summary>The face's own plane as laid (Newell's normal turned to the test's side, through the corners' mean).</summary>
            public double ONX, ONY, ONZ, OD;

            /// <summary>How far its frontmost corner stands in front of that plane (0 for a flat face): a face of more
            /// corners than three need not be flat, and a later face must be in front of all of it.</summary>
            public double Above;
        }

        /// <summary>
        /// The corners of every face as the mesh should take them, in the model's units (X, Y, Z with Z the height): laid on
        /// their test's plane and layered by program order where they lie in it, else the model's own vertices.
        /// </summary>
        public static List<UWVector3[]> FaceCorners(UW3DModel model)
        {
            List<UWVector3[]> result = new List<UWVector3[]>(model.Faces.Count);
            List<LaidFace> laid = new List<LaidFace>();

            foreach (UW3DModelFace face in model.Faces)
            {
                UWVector3[] corners = new UWVector3[face.VertexIndices.Count];

                for (int at = 0; at < corners.Length; at++)
                    corners[at] = model.Vertices[face.VertexIndices[at]];

                UW3DModelSideTest? test = InnermostPlane(face);

                if (test != null && Plane(test, out double nx, out double ny, out double nz, out double d)
                    && AllNear(corners, nx, ny, nz, d))
                {
                    double side = test.Else ? -1 : 1;
                    UWVector3[] original = (UWVector3[])corners.Clone();
                    List<LaidFace> under = new List<LaidFace>();

                    foreach (LaidFace earlier in laid)
                        if (SameSurface(original, nx * side, ny * side, nz * side, earlier)
                            && Overlap(original, earlier.Original, earlier.ONX, earlier.ONY, earlier.ONZ))
                            under.Add(earlier);

                    // AN OVERLAY: onto its test's plane, then in front of every face it covers.
                    if (under.Count > 0)
                    {
                        for (int at = 0; at < corners.Length; at++)
                        {
                            UWVector3 v = corners[at];
                            double move = -(nx * v.X + ny * v.Y + nz * v.Z + d);

                            corners[at] = new UWVector3((float)(v.X + nx * move), (float)(v.Y + ny * move), (float)(v.Z + nz * move));
                        }

                        foreach (LaidFace earlier in under)
                            PaintOver(corners, earlier);
                    }

                    laid.Add(Lay(corners, original, nx * side, ny * side, nz * side));
                }

                result.Add(corners);
            }

            return result;
        }

        /// <summary>
        /// THE SIDE EACH FACE IS SEEN FROM: a face lying in the plane of its innermost back-face test (the rule of
        /// FaceCorners) is drawn by the original only from the side that test shows (the inner sides of the bridge side walls
        /// in the second game's Void are see-through). Per face the unit normal towards that side in the model's units
        /// (X, Y, Z with Z the height), or null for a face drawn from both sides (no test, or a test guarding faces that do
        /// not lie in its plane).
        /// </summary>
        public static List<UWVector3?> FaceFronts(UW3DModel model)
        {
            List<UWVector3?> result = new List<UWVector3?>(model.Faces.Count);

            foreach (UW3DModelFace face in model.Faces)
            {
                UWVector3[] corners = new UWVector3[face.VertexIndices.Count];

                for (int at = 0; at < corners.Length; at++)
                    corners[at] = model.Vertices[face.VertexIndices[at]];

                UW3DModelSideTest? test = InnermostPlane(face);

                if (test != null && Plane(test, out double nx, out double ny, out double nz, out double d)
                    && AllNear(corners, nx, ny, nz, d))
                {
                    double side = test.Else ? -1 : 1;

                    result.Add(new UWVector3((float)(nx * side), (float)(ny * side), (float)(nz * side)));
                }
                else
                    result.Add(null);
            }

            return result;
        }

        /// <summary>How close to an edge a corner of another face counts as lying on it: a model unit (a tile is 256).</summary>
        public const float EdgeTolerance = 1f / 256f;

        /// <summary>
        /// THE T-JUNCTIONS CLOSED: where a corner of one face lies
        /// on an edge of another, that edge gets the corner too, so both faces meet in the same points (the shrine's loop on
        /// 40-44 at 42 and its crossbar on 6-75 at 8, the large boulder on 7-18 at 35). The original's rasterizer fills a
        /// polygon from its outline and shows no crack there; ours splits it into triangles, which can leave one. Faces with a
        /// corner raised to the ceiling at runtime are left as they are. Returns how many corners were put in.
        /// </summary>
        public static int CloseTJunctions(UW3DModel model)
        {
            int added = 0;

            foreach (UW3DModelFace face in model.Faces)
            {
                if (face.VertexIndices.Exists(at => model.CeilingVertexIndices.Contains(at)))
                    continue;

                for (int edge = 0; edge < face.VertexIndices.Count; edge++)
                {
                    int indexA = face.VertexIndices[edge];
                    int indexB = face.VertexIndices[(edge + 1) % face.VertexIndices.Count];
                    UWVector3 a = model.Vertices[indexA];
                    UWVector3 b = model.Vertices[indexB];
                    double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
                    double length2 = dx * dx + dy * dy + dz * dz;

                    if (length2 < 1e-12)
                        continue;

                    int on = -1;
                    double onT = 2;

                    for (int v = 0; v < model.Vertices.Count; v++)
                    {
                        if (face.VertexIndices.Contains(v) || model.CeilingVertexIndices.Contains(v))
                            continue;

                        UWVector3 p = model.Vertices[v];
                        double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy + (p.Z - a.Z) * dz) / length2;

                        if (t <= 0.001 || t >= 0.999 || t >= onT)
                            continue;

                        double qx = a.X + t * dx - p.X, qy = a.Y + t * dy - p.Y, qz = a.Z + t * dz - p.Z;

                        if (qx * qx + qy * qy + qz * qz > EdgeTolerance * EdgeTolerance)
                            continue;

                        // Only a corner another face uses: a vertex no face names is no junction.
                        if (!model.Faces.Exists(other => other != face && other.VertexIndices.Contains(v)))
                            continue;

                        on = v;
                        onT = t;
                    }

                    if (on < 0)
                        continue;

                    // The nearest such corner goes in after A; the edge from it to B is looked at in the next pass.
                    face.VertexIndices.Insert(edge + 1, on);

                    if (face.Uvs != null && face.Uvs.Count > edge)
                    {
                        UWVector2 ua = face.Uvs[edge];
                        UWVector2 ub = face.Uvs[(edge + 1) % face.Uvs.Count];

                        // A list of the face's own (the parser may hand one list to several faces).
                        face.Uvs = new List<UWVector2>(face.Uvs);
                        face.Uvs.Insert(edge + 1, new UWVector2((float)(ua.X + (ub.X - ua.X) * onT), (float)(ua.Y + (ub.Y - ua.Y) * onT)));
                    }

                    added++;
                }
            }

            return added;
        }

        /// <summary>A laid face with its own plane: Newell's normal of the laid corners, turned to the test's side.</summary>
        private static LaidFace Lay(UWVector3[] corners, UWVector3[] original, double nx, double ny, double nz)
        {
            double x = 0, y = 0, z = 0, cx = 0, cy = 0, cz = 0;
            int count = corners.Length;

            for (int at = 0; at < count; at++)
            {
                UWVector3 a = corners[at];
                UWVector3 b = corners[(at + 1) % count];

                x += (a.Y - b.Y) * (a.Z + b.Z);
                y += (a.Z - b.Z) * (a.X + b.X);
                z += (a.X - b.X) * (a.Y + b.Y);
                cx += a.X;
                cy += a.Y;
                cz += a.Z;
            }

            double length = Math.Sqrt(x * x + y * y + z * z);

            if (length < 1e-12)
            {
                x = nx;
                y = ny;
                z = nz;
                length = 1;
            }

            x /= length;
            y /= length;
            z /= length;

            if (x * nx + y * ny + z * nz < 0)
            {
                x = -x;
                y = -y;
                z = -z;
            }

            double d = -(x * cx + y * cy + z * cz) / count;
            double above = 0;

            foreach (UWVector3 v in corners)
                above = Math.Max(above, x * v.X + y * v.Y + z * v.Z + d);

            return new LaidFace
            {
                Corners = corners, Original = original, NX = nx, NY = ny, NZ = nz,
                ONX = x, ONY = y, ONZ = z, OD = d, Above = above
            };
        }

        /// <summary>Whether a face (its test's normal towards the shown side) lies on nearly the same surface as an earlier:
        /// normals within ParallelCosine, every corner within PlaneTolerance of the earlier face's own plane.</summary>
        private static bool SameSurface(UWVector3[] corners, double nx, double ny, double nz, LaidFace earlier)
        {
            if (nx * earlier.NX + ny * earlier.NY + nz * earlier.NZ < ParallelCosine)
                return false;

            foreach (UWVector3 v in corners)
                if (Math.Abs(earlier.ONX * v.X + earlier.ONY * v.Y + earlier.ONZ * v.Z + earlier.OD) > PlaneTolerance)
                    return false;

            return true;
        }

        /// <summary>
        /// Whether two faces of one surface overlap, seen along its normal - not merely touch: a point well inside the one
        /// lying well inside the other, either way round (AnySampleInside). Two triangles of a boulder's facet share an edge
        /// and cover nothing; a band on the chest's wood lies inside it.
        /// </summary>
        private static bool Overlap(UWVector3[] a, UWVector3[] b, double nx, double ny, double nz)
        {
            // Two axes across the normal.
            double ux, uy, uz;

            if (Math.Abs(nx) < 0.9)
            {
                ux = 0;
                uy = nz;
                uz = -ny;
            }
            else
            {
                ux = -nz;
                uy = 0;
                uz = nx;
            }

            double u = Math.Sqrt(ux * ux + uy * uy + uz * uz);

            ux /= u;
            uy /= u;
            uz /= u;

            double vx = ny * uz - nz * uy, vy = nz * ux - nx * uz, vz = nx * uy - ny * ux;

            double[] flatA = Flat(a, ux, uy, uz, vx, vy, vz);
            double[] flatB = Flat(b, ux, uy, uz, vx, vy, vz);

            return AnySampleInside(flatA, flatB) || AnySampleInside(flatB, flatA);
        }

        private static double[] Flat(UWVector3[] corners, double ux, double uy, double uz, double vx, double vy, double vz)
        {
            double[] result = new double[corners.Length * 2];

            for (int at = 0; at < corners.Length; at++)
            {
                UWVector3 v = corners[at];

                result[at * 2] = ux * v.X + uy * v.Y + uz * v.Z;
                result[at * 2 + 1] = vx * v.X + vy * v.Y + vz * v.Z;
            }

            return result;
        }

        /// <summary>Samples per axis over a face's bounding box for the overlap test.</summary>
        private const int SampleGrid = 16;

        /// <summary>How far inside both outlines an overlap sample must lie: a quarter model unit - the chest's band along the
        /// top of its end is only two units tall.</summary>
        public const float OverlapMargin = 0.25f / 256f;

        /// <summary>
        /// Whether a point well inside the one face lies well inside the other: a grid over the face's bounding box, each
        /// point inside the face itself and inside the other, at least OverlapMargin from both outlines. A grid, not a few
        /// points by the corners: panels that lie almost on the wood they sit on (the chest's end panels) share most of its
        /// edges, and points next to the corners would all fall by a shared edge and take the panels for neighbours.
        /// </summary>
        private static bool AnySampleInside(double[] polygon, double[] other)
        {
            int count = polygon.Length / 2;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

            for (int at = 0; at < count; at++)
            {
                minX = Math.Min(minX, polygon[at * 2]);
                maxX = Math.Max(maxX, polygon[at * 2]);
                minY = Math.Min(minY, polygon[at * 2 + 1]);
                maxY = Math.Max(maxY, polygon[at * 2 + 1]);
            }

            for (int x = 0; x < SampleGrid; x++)
            {
                double sampleX = minX + (maxX - minX) * (x + 0.5) / SampleGrid;

                for (int y = 0; y < SampleGrid; y++)
                {
                    double sampleY = minY + (maxY - minY) * (y + 0.5) / SampleGrid;

                    if (Inside(sampleX, sampleY, polygon) && Inside(sampleX, sampleY, other))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Even-odd point in polygon, and at least OverlapMargin away from each of its edges: a sample next to a shared edge
        /// (the shrine's middle piece under the loop's ring) would fall a hair inside the other face and wrongly lift the
        /// piece.
        /// </summary>
        private static bool Inside(double x, double y, double[] polygon)
        {
            int count = polygon.Length / 2;
            bool inside = false;

            for (int at = 0, prev = count - 1; at < count; prev = at++)
            {
                double xa = polygon[at * 2], ya = polygon[at * 2 + 1];
                double xb = polygon[prev * 2], yb = polygon[prev * 2 + 1];

                if (EdgeDistance(x, y, xa, ya, xb, yb) < OverlapMargin)
                    return false;

                if ((ya > y) != (yb > y) && x < (xb - xa) * (y - ya) / (yb - ya) + xa)
                    inside = !inside;
            }

            return inside;
        }

        private static double EdgeDistance(double x, double y, double xa, double ya, double xb, double yb)
        {
            double dx = xb - xa, dy = yb - ya;
            double length2 = dx * dx + dy * dy;
            double t = length2 < 1e-18 ? 0 : Math.Max(0, Math.Min(1, ((x - xa) * dx + (y - ya) * dy) / length2));
            double qx = xa + t * dx - x, qy = ya + t * dy - y;

            return Math.Sqrt(qx * qx + qy * qy);
        }

        /// <summary>A face over earlier comes to lie at least RankOffset in front of that face's own plane, corner by
        /// corner along its normal.</summary>
        private static void PaintOver(UWVector3[] corners, LaidFace earlier)
        {
            for (int at = 0; at < corners.Length; at++)
            {
                UWVector3 v = corners[at];
                // In front of the earlier face's frontmost corner, not only its mean plane (UW2's bed: the side of its cover, painted
                // after the grey sheet's side, would let a triangle of the sheet show through - the sheet's side of seven corners
                // stands up to a model unit off its mean plane).
                double shortfall = RankOffset + earlier.Above - (earlier.ONX * v.X + earlier.ONY * v.Y + earlier.ONZ * v.Z + earlier.OD);

                if (shortfall > 0)
                    corners[at] = new UWVector3((float)(v.X + earlier.ONX * shortfall), (float)(v.Y + earlier.ONY * shortfall), (float)(v.Z + earlier.ONZ * shortfall));
            }
        }

        /// <summary>The face's innermost back-face test (not a register skip), or null.</summary>
        private static UW3DModelSideTest? InnermostPlane(UW3DModelFace face)
        {
            if (face.SideTests == null)
                return null;

            for (int at = face.SideTests.Count - 1; at >= 0; at--)
                if (!face.SideTests[at].Register)
                    return face.SideTests[at];

            return null;
        }

        /// <summary>
        /// The test's plane in the model's units, the unit normal pointing to the side the test shows: the interpreter's
        /// x, y, z are our X, Z (height), Y, and the test holds where n * (p + eye) is not negative, so the plane is
        /// n . (v * 256 + p) = 0.
        /// </summary>
        private static bool Plane(UW3DModelSideTest test, out double nx, out double ny, out double nz, out double d)
        {
            double x = test.NX, y = test.NZ, z = test.NY;
            double length = Math.Sqrt(x * x + y * y + z * z);

            nx = ny = nz = d = 0;

            if (length < 1)
                return false;

            nx = x / length;
            ny = y / length;
            nz = z / length;
            d = (nx * test.PX + ny * test.PZ + nz * test.PY) / 256.0;

            return true;
        }

        private static bool AllNear(UWVector3[] corners, double nx, double ny, double nz, double d)
        {
            foreach (UWVector3 v in corners)
                if (Math.Abs(nx * v.X + ny * v.Y + nz * v.Z + d) > PlaneTolerance)
                    return false;

            return true;
        }
    }
}
