#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SHAPE OF A 3D MODEL AS A MESH TAKES IT: every face with corners of its own (pictures and colours differ per
    /// face, so no corner is shared), its triangles, and the box around all of it. In the mesh's space: x and z on the
    /// ground, y up, in world units, around the object's place (UWDrawnPlace.Model); the object's heading turns it.
    ///
    /// Engine-free: the engine side lays the pictures, colours and materials on face by face and makes the mesh, and the
    /// core can meet these triangles and this box (the picker). The shapes are pinned by the self-check group ModelShape.
    /// Centre, Size and Bottom with UWModelBody.Box give every model object the box its engine collider has, without any mesh.
    ///
    /// ONE THING STAYS THE ENGINE SIDE'S: a pictured side that reaches the ceiling (the pillar) is CUT into pieces of one
    /// repeat of its picture there, because an atlas picture cannot wrap (UWObjectSpawner.AddRepeatedSide). The pieces
    /// cover the same quad this shape holds for that face.
    /// </summary>
    public sealed class UWModelShape
    {
        /// <summary>A model's units are tiles (CONFIRMED on the bridge, which measures exactly 1 by 1); the mesh's are
        /// the world's.</summary>
        public const float ModelScale = UWWorldScale.TileSize;

        /// <summary>Every face's corners one after the other, in the faces' order and each face's own.</summary>
        public readonly List<UWVector3> Positions = new List<UWVector3>();

        /// <summary>Per face: where its corners begin in Positions.</summary>
        public readonly List<int> FaceStart = new List<int>();

        /// <summary>Per face: how many corners it has.</summary>
        public readonly List<int> FaceCornerCount = new List<int>();

        /// <summary>Per face: its triangles as corner numbers WITHIN the face, three a triangle. A face seen from one
        /// side only (FaceOneSided) has them wound towards that side.</summary>
        public readonly List<int[]> FaceTriangles = new List<int[]>();

        /// <summary>Per face: whether the original draws it from one side only (UW3DModelLayering.FaceFronts).</summary>
        public readonly List<bool> FaceOneSided = new List<bool>();

        /// <summary>The box around all corners.</summary>
        public UWVector3 Min;

        public UWVector3 Max;

        /// <summary>The box's middle, half the sum of its two corners - as the engine's mesh bounds give it.</summary>
        public UWVector3 Centre => (Min + Max) * 0.5f;

        /// <summary>The box's size.</summary>
        public UWVector3 Size => Max - Min;

        /// <summary>The box's lowest height as the engine's bounds give it: the middle less half the size (which may be
        /// a last bit off Min's).</summary>
        public float Bottom => Centre.Y - (Size.Y * 0.5f);

        public int FaceCount => FaceStart.Count;

        /// <summary>
        /// The shape of a model. localCeiling is the ceiling's height above the object's place: the corners a model
        /// marks as reaching the ceiling (node 008C: the pillar) stand there, because which ceiling that is depends on
        /// where the object stands - without it such a model would have no height.
        ///
        /// The model's X, Y, Z (height) become the mesh's x, z, y: the model bytecode keeps Z as the height (UW.EXE's
        /// model interpreter). The corners are the layered ones (UW3DModelLayering.FaceCorners: the faces of one
        /// back-face test laid on its plane, the later a hair above the earlier, as the original paints in program
        /// order).
        /// </summary>
        public static UWModelShape Build(UW3DModel model, float localCeiling)
        {
            UWModelShape shape = new UWModelShape();
            List<UWVector3[]> layered = UW3DModelLayering.FaceCorners(model);
            List<UWVector3?> fronts = UW3DModelLayering.FaceFronts(model);

            for (int faceIndex = 0; faceIndex < model.Faces.Count; faceIndex++)
            {
                UW3DModelFace face = model.Faces[faceIndex];
                int baseIndex = shape.Positions.Count;
                int count = face.VertexIndices.Count;

                for (int i = 0; i < count; i++)
                {
                    UWVector3 v = layered[faceIndex][i];
                    float y = model.CeilingVertexIndices.Contains(face.VertexIndices[i]) ? localCeiling : v.Z * ModelScale;

                    shape.Positions.Add(new UWVector3(v.X * ModelScale, y, v.Y * ModelScale));
                }

                // The side the face is seen from, in the mesh's axes.
                UWVector3? frontAt = fronts[faceIndex];
                UWVector3? front = frontAt.HasValue
                    ? new UWVector3(frontAt.Value.X, frontAt.Value.Z, frontAt.Value.Y)
                    : (UWVector3?)null;
                List<int> triangles = new List<int>();

                if (count <= 4)
                {
                    // For three and four corners the plain fan (0,1,2 then 0,2,3).
                    for (int i = 1; i + 1 < count; i++)
                        AddTriangle(triangles, shape.Positions, baseIndex, 0, i, i + 1, front);
                }
                else
                {
                    // From five corners on a fan is not enough: the ankh's outline turns inwards where the crossbar
                    // meets the stem, and a fan from corner 0 would fill such notches.
                    List<int> ears = TriangulatePolygon(shape.Positions, baseIndex, count);

                    for (int i = 0; i + 2 < ears.Count; i += 3)
                        AddTriangle(triangles, shape.Positions, baseIndex, ears[i], ears[i + 1], ears[i + 2], front);
                }

                shape.FaceStart.Add(baseIndex);
                shape.FaceCornerCount.Add(count);
                shape.FaceTriangles.Add(triangles.ToArray());
                shape.FaceOneSided.Add(front.HasValue);
            }

            if (shape.Positions.Count > 0)
            {
                UWVector3 min = shape.Positions[0];
                UWVector3 max = shape.Positions[0];

                for (int i = 1; i < shape.Positions.Count; i++)
                {
                    UWVector3 at = shape.Positions[i];

                    min = new UWVector3(at.X < min.X ? at.X : min.X, at.Y < min.Y ? at.Y : min.Y, at.Z < min.Z ? at.Z : min.Z);
                    max = new UWVector3(at.X > max.X ? at.X : max.X, at.Y > max.Y ? at.Y : max.Y, at.Z > max.Z ? at.Z : max.Z);
                }

                shape.Min = min;
                shape.Max = max;
            }

            return shape;
        }

        /// <summary>A face's triangle as corner numbers within the face, wound so that its front faces front when given
        /// (the engine's front: the side the cross of b - a and c - a points to); in the order given otherwise.</summary>
        private static void AddTriangle(List<int> triangles, List<UWVector3> verts, int baseIndex, int a, int b, int c, UWVector3? front)
        {
            if (front.HasValue
                && UWVector3.Dot(UWVector3.Cross(verts[baseIndex + b] - verts[baseIndex + a], verts[baseIndex + c] - verts[baseIndex + a]),
                    front.Value) < 0f)
            {
                int swap = b;

                b = c;
                c = swap;
            }

            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>
        /// Ear clipping for a face that need not be convex (the ankh's outline: at the armpits between crossbar and stem
        /// the edge turns inwards). The corners are laid onto the face's own plane, then cut in two dimensions. Gives
        /// corner numbers within the face, three a triangle, in the fan's order (previous, this, next).
        ///
        /// THE PLANE'S AXES ARE BROUGHT TO LENGTH ONE, WITH A SQUARE ROOT: every decision below is the sign of an area, and many
        /// faces have corners ON ONE LINE (the corners that close a T-junction, UW3DModelLayering.CloseTJunctions), where that
        /// area is zero but for the rounding - so which ear is cut first hangs on the last bit, and axes of another length cut
        /// the chest's faces along other diagonals. A square root is rounded the same on every machine (IEEE 754), so the result
        /// is still the same everywhere; it is one entry of the determinism lint's list.
        /// </summary>
        private static List<int> TriangulatePolygon(List<UWVector3> verts, int baseIndex, int count)
        {
            List<int> result = new List<int>();

            // The face's normal by Newell's method - sound for corners slightly off one plane too.
            UWVector3 normal = new UWVector3(0f, 0f, 0f);

            for (int i = 0; i < count; i++)
            {
                UWVector3 current = verts[baseIndex + i];
                UWVector3 next = verts[baseIndex + ((i + 1) % count)];

                normal.X += (current.Y - next.Y) * (current.Z + next.Z);
                normal.Y += (current.Z - next.Z) * (current.X + next.X);
                normal.Z += (current.X - next.X) * (current.Y + next.Y);
            }

            // No area at all (the corners on one line): any plane will do.
            if (normal.SqrMagnitude < 1e-8f)
                normal = new UWVector3(0f, 1f, 0f);

            normal = Normalized(normal);

            // The first axis across the normal and up, or across the normal and x where the normal itself is nearly up.
            bool nearlyUp = !((normal.Y < 0f ? -normal.Y : normal.Y) < 0.9f);
            UWVector3 tangent = nearlyUp ? new UWVector3(1f, 0f, 0f) : new UWVector3(0f, 1f, 0f);
            UWVector3 u = Normalized(UWVector3.Cross(normal, tangent));
            UWVector3 v = UWVector3.Cross(normal, u);

            UWVector3 origin = verts[baseIndex];
            float[] x = new float[count];
            float[] y = new float[count];

            for (int i = 0; i < count; i++)
            {
                UWVector3 rel = verts[baseIndex + i] - origin;

                x[i] = UWVector3.Dot(rel, u);
                y[i] = UWVector3.Dot(rel, v);
            }

            // Ear clipping wants one sense of rotation: found by the shoelace sum, not assumed, and turned if needed.
            float area = 0f;

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;

                area += (x[i] * y[next]) - (x[next] * y[i]);
            }

            List<int> indices = new List<int>(count);

            for (int i = 0; i < count; i++)
                indices.Add(i);

            if (area < 0f)
                indices.Reverse();

            // A net against endless loops on corners without area.
            int guard = (count * count) + 8;

            while (indices.Count > 3 && guard-- > 0)
            {
                bool clipped = false;

                for (int i = 0; i < indices.Count; i++)
                {
                    int prev = indices[(i - 1 + indices.Count) % indices.Count];
                    int curr = indices[i];
                    int next = indices[(i + 1) % indices.Count];

                    // An ear's corner turns the polygon's own way; one that turns the other way is a notch.
                    float cross = ((x[curr] - x[prev]) * (y[next] - y[prev])) - ((y[curr] - y[prev]) * (x[next] - x[prev]));

                    if (cross <= 0f)
                        continue;

                    bool anyInside = false;

                    for (int j = 0; j < indices.Count; j++)
                    {
                        int test = indices[j];

                        if (test == prev || test == curr || test == next)
                            continue;

                        if (PointInTriangle(x, y, test, prev, curr, next))
                        {
                            anyInside = true;
                            break;
                        }
                    }

                    if (anyInside)
                        continue;

                    result.Add(prev);
                    result.Add(curr);
                    result.Add(next);

                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }

                // Corners without area: rather fewer triangles than an endless loop.
                if (!clipped)
                    break;
            }

            if (indices.Count == 3)
            {
                result.Add(indices[0]);
                result.Add(indices[1]);
                result.Add(indices[2]);
            }

            return result;
        }

        /// <summary>The vector at length one, as the engine brings one there (its length as a float of the root of the
        /// squares' sum; a vector of no length stays none).</summary>
        private static UWVector3 Normalized(UWVector3 vector)
        {
            float length = (float)System.Math.Sqrt((vector.X * vector.X) + (vector.Y * vector.Y) + (vector.Z * vector.Z));

            return length > 1E-05f ? vector / length : new UWVector3(0f, 0f, 0f);
        }

        private static bool PointInTriangle(float[] x, float[] y, int p, int a, int b, int c)
        {
            float d1 = Sign(x, y, p, a, b);
            float d2 = Sign(x, y, p, b, c);
            float d3 = Sign(x, y, p, c, a);

            bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;

            return !(hasNeg && hasPos);
        }

        private static float Sign(float[] x, float[] y, int vertex1, int vertex2, int vertex3)
        {
            return ((x[vertex1] - x[vertex3]) * (y[vertex2] - y[vertex3])) - ((x[vertex2] - x[vertex3]) * (y[vertex1] - y[vertex3]));
        }
    }

    /// <summary>
    /// THE BODY OF A 3D MODEL: the box that stands in the way and that a click meets. Engine-free.
    /// </summary>
    public static class UWModelBody
    {
        /// <summary>
        /// The box of a model from the box around its mesh (its middle, its size and its lowest height), in the mesh's
        /// space.
        ///
        /// AT LEAST AS TALL AS COMOBJ.DAT SAYS (table with tableHeight in zpos steps): the original collides with an
        /// object's height from that table, not with its picture; the boulder's model is lower than its height of 15.
        /// With the table height one gets onto a boulder on flat ground from standing and from a run, as in the original.
        /// AND AT LEAST AS WIDE AS ITS RADIUS (tableRadius in eighths of a tile): the
        /// original's object is a circle of that many eighths. A boulder (3, 48 units across) closes a corridor of 64 -
        /// in the original one cannot pass it without jumping on.
        ///
        /// A MODEL ONE WALKS OVER (noCollision: COMOBJ height 0 or not solid - among the models the ammunition) gets a
        /// LARGER BOX TO BE CLICKED: the arrow's model measures only 25 by 6 by 6 units, lying on the floor a very
        /// narrow target from the eye forty units above (the arrows of level 2, 9/44). It gets what
        /// it had as a flat picture: at least its picture's width on the ground and its picture's height, standing on
        /// the object's place.
        /// </summary>
        public static void Box(UWVector3 boundsCentre, UWVector3 boundsSize, float boundsBottom, bool noCollision, bool table,
            int tableHeight, int tableRadius, int pictureWidth, int pictureHeight, out UWVector3 centre, out UWVector3 size)
        {
            centre = boundsCentre;
            size = boundsSize;

            if (!noCollision && table)
            {
                float scaledTableHeight = tableHeight * UWWorldScale.ZPosStep;
                float tableWidth = tableRadius * 2f * UWWorldScale.SubTileStep;

                if (tableWidth > size.X || tableWidth > size.Z)
                    size = new UWVector3(size.X > tableWidth ? size.X : tableWidth, size.Y, size.Z > tableWidth ? size.Z : tableWidth);

                if (scaledTableHeight > size.Y)
                {
                    size = new UWVector3(size.X, scaledTableHeight, size.Z);
                    centre = new UWVector3(centre.X, boundsBottom + (scaledTableHeight * 0.5f), centre.Z);
                }
            }

            if (noCollision)
            {
                UWVector3 pickSize = new UWVector3(size.X > pictureWidth ? size.X : pictureWidth,
                    size.Y > pictureHeight ? size.Y : pictureHeight, size.Z > pictureWidth ? size.Z : pictureWidth);

                centre = new UWVector3(centre.X, pickSize.Y * 0.5f, centre.Z);
                size = pickSize;
            }
        }
    }
}
