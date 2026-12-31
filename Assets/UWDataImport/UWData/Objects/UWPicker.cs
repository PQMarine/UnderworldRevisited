#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Where a body of the pick stands: its own point and its three axes in the world, each of length one (a body is
    /// moved and turned, never stretched). The front-end gives it from what it draws.
    /// </summary>
    public struct UWPickPose
    {
        public UWVector3 Origin;

        public UWVector3 Right;

        public UWVector3 Up;

        public UWVector3 Forward;

        public static UWPickPose Identity
        {
            get
            {
                return new UWPickPose
                {
                    Right = new UWVector3(1f, 0f, 0f),
                    Up = new UWVector3(0f, 1f, 0f),
                    Forward = new UWVector3(0f, 0f, 1f)
                };
            }
        }

        public UWVector3 ToLocalPoint(UWVector3 world)
        {
            return ToLocalDirection(world - Origin);
        }

        public UWVector3 ToLocalDirection(UWVector3 world)
        {
            return new UWVector3(UWVector3.Dot(world, Right), UWVector3.Dot(world, Up), UWVector3.Dot(world, Forward));
        }

        public UWVector3 ToWorldDirection(UWVector3 local)
        {
            return (Right * local.X) + (Up * local.Y) + (Forward * local.Z);
        }

        public UWVector3 ToWorldPoint(UWVector3 local)
        {
            return Origin + ToWorldDirection(local);
        }
    }

    /// <summary>
    /// TRIANGLES A RAY IS ASKED AGAINST, in their body's own axes: a level chunk's faces, a door's leaf, a frame, the
    /// drawn faces of a 3D model. A large one (a chunk) sorts its triangles into squares of one tile in plan, so a ray
    /// tests only the triangles of the squares it passes.
    /// </summary>
    public sealed class UWPickMesh
    {
        private readonly float[] _x;

        private readonly float[] _y;

        private readonly float[] _z;

        private readonly int[] _triangles;

        public readonly UWVector3 Min;

        public readonly UWVector3 Max;

        /// <summary>From this many triangles on, the squares are built.</summary>
        private const int SquaresFrom = 64;

        private const float SquareSize = UWWorldScale.TileSize;

        /// <summary>A square's box reaches this far beyond its triangles, so a face lying exactly on its edge is not
        /// lost to the rounding.</summary>
        private const float SquareMargin = 0.5f;

        /// <summary>How far round the ray the squares are looked up - further than a square's box reaches, so no square
        /// the ray passes is left out; each one found is still asked by its own box.</summary>
        private const float SquareReach = 1f;

        private readonly int _squaresX;

        private readonly int _squaresZ;

        private readonly int[]?[]? _squareTriangles;

        private readonly float[] _squareMinY = Array.Empty<float>();

        private readonly float[] _squareMaxY = Array.Empty<float>();

        public int TriangleCount
        {
            get { return _triangles.Length / 3; }
        }

        public int CornerCount
        {
            get { return _x.Length; }
        }

        /// <summary>squares false keeps even a large one unsorted: every triangle is tested (the self-check compares
        /// the two).</summary>
        public UWPickMesh(IReadOnlyList<UWVector3> corners, IReadOnlyList<int> triangles, bool squares = true)
        {
            int cornerCount = corners.Count;

            _x = new float[cornerCount];
            _y = new float[cornerCount];
            _z = new float[cornerCount];

            UWVector3 min = cornerCount > 0 ? corners[0] : default(UWVector3);
            UWVector3 max = min;

            for (int at = 0; at < cornerCount; at++)
            {
                UWVector3 corner = corners[at];

                _x[at] = corner.X;
                _y[at] = corner.Y;
                _z[at] = corner.Z;

                min = new UWVector3(Math.Min(min.X, corner.X), Math.Min(min.Y, corner.Y), Math.Min(min.Z, corner.Z));
                max = new UWVector3(Math.Max(max.X, corner.X), Math.Max(max.Y, corner.Y), Math.Max(max.Z, corner.Z));
            }

            Min = min;
            Max = max;

            int count = triangles.Count - (triangles.Count % 3);

            _triangles = new int[count];

            for (int at = 0; at < count; at++)
                _triangles[at] = triangles[at];

            if (!squares || count / 3 < SquaresFrom)
                return;

            _squaresX = Math.Max(1, Math.Min(UWWorldScale.TilesPerAxis, (int)Math.Ceiling((Max.X - Min.X) / SquareSize)));
            _squaresZ = Math.Max(1, Math.Min(UWWorldScale.TilesPerAxis, (int)Math.Ceiling((Max.Z - Min.Z) / SquareSize)));

            int squareCount = _squaresX * _squaresZ;
            List<int>?[] lists = new List<int>?[squareCount];

            _squareMinY = new float[squareCount];
            _squareMaxY = new float[squareCount];

            for (int at = 0; at + 2 < count; at += 3)
            {
                int a = _triangles[at];
                int b = _triangles[at + 1];
                int c = _triangles[at + 2];
                float minY = Math.Min(_y[a], Math.Min(_y[b], _y[c]));
                float maxY = Math.Max(_y[a], Math.Max(_y[b], _y[c]));
                int fromX = Square(Math.Min(_x[a], Math.Min(_x[b], _x[c])) - Min.X, _squaresX);
                int toX = Square(Math.Max(_x[a], Math.Max(_x[b], _x[c])) - Min.X, _squaresX);
                int fromZ = Square(Math.Min(_z[a], Math.Min(_z[b], _z[c])) - Min.Z, _squaresZ);
                int toZ = Square(Math.Max(_z[a], Math.Max(_z[b], _z[c])) - Min.Z, _squaresZ);

                for (int z = fromZ; z <= toZ; z++)
                {
                    for (int x = fromX; x <= toX; x++)
                    {
                        int square = (z * _squaresX) + x;

                        List<int>? list = lists[square];

                        if (list == null)
                        {
                            list = lists[square] = new List<int>();
                            _squareMinY[square] = minY;
                            _squareMaxY[square] = maxY;
                        }
                        else
                        {
                            _squareMinY[square] = Math.Min(_squareMinY[square], minY);
                            _squareMaxY[square] = Math.Max(_squareMaxY[square], maxY);
                        }

                        list.Add(at);
                    }
                }
            }

            _squareTriangles = new int[]?[squareCount];

            for (int at = 0; at < squareCount; at++)
                _squareTriangles[at] = lists[at]?.ToArray();
        }

        private static int Square(float fromMin, int squares)
        {
            int square = (int)Math.Floor(fromMin / SquareSize);

            return square < 0 ? 0 : square >= squares ? squares - 1 : square;
        }

        public UWVector3 Corner(int triangle, int corner)
        {
            int at = _triangles[(triangle * 3) + corner];

            return new UWVector3(_x[at], _y[at], _z[at]);
        }

        /// <summary>
        /// The nearest crossing of the ray with a triangle, up to limit along it. frontOnly: only a triangle seen from
        /// its front counts (a body the ray meets, as the level's faces: a wall seen from behind is none). edge is how
        /// far beyond a triangle's edges a crossing still counts, in the triangle's own measure - nothing for a model's
        /// drawn faces, a hair for a body, so a ray along the seam of two faces is not lost between them.
        ///
        /// A LARGE MESH IS ASKED SQUARE BY SQUARE ALONG THE RAY: row by row of the squares the ray's stretch inside the
        /// mesh passes, in each row the squares between where the ray enters and leaves it. everyTriangle asks every
        /// triangle instead (the checks compare the two).
        /// </summary>
        public bool Cross(UWVector3 origin, UWVector3 direction, bool frontOnly, float edge, float limit, out float along,
            out int triangle, bool everyTriangle = false)
        {
            along = limit;
            triangle = -1;

            if (_squareTriangles == null || everyTriangle)
            {
                for (int at = 0; at + 2 < _triangles.Length; at += 3)
                    CrossOne(at, origin, direction, frontOnly, edge, ref along, ref triangle);

                return triangle >= 0;
            }

            if (!UWPicker.CrossBox(origin, direction, Margin(Min, -SquareMargin), Margin(Max, SquareMargin), out float entry, out float exit,
                    out int _) || exit < 0f || entry > along)
                return false;

            // The ray's stretch inside the mesh's box, and the rows it passes.
            float from = Math.Max(entry, 0f);
            float to = Math.Min(exit, along);
            float rowA = origin.Z + (direction.Z * from);
            float rowB = origin.Z + (direction.Z * to);
            int rowFrom = Square(Math.Min(rowA, rowB) - SquareReach - Min.Z, _squaresZ);
            int rowTo = Square(Math.Max(rowA, rowB) + SquareReach - Min.Z, _squaresZ);

            for (int z = rowFrom; z <= rowTo; z++)
            {
                // The stretch inside this row (the last row holds what reaches beyond it).
                float stretchFrom = from;
                float stretchTo = to;

                if (direction.Z != 0f)
                {
                    float lowZ = Min.Z + (z * SquareSize) - SquareReach;
                    float highZ = z == _squaresZ - 1 ? Math.Max(Min.Z + ((z + 1) * SquareSize), Max.Z) + SquareReach
                        : Min.Z + ((z + 1) * SquareSize) + SquareReach;
                    float near = (lowZ - origin.Z) / direction.Z;
                    float far = (highZ - origin.Z) / direction.Z;

                    if (near > far)
                    {
                        float swap = near;

                        near = far;
                        far = swap;
                    }

                    stretchFrom = Math.Max(stretchFrom, near);
                    stretchTo = Math.Min(stretchTo, far);

                    if (stretchFrom > stretchTo)
                        continue;
                }

                float columnA = origin.X + (direction.X * stretchFrom);
                float columnB = origin.X + (direction.X * stretchTo);
                int columnFrom = Square(Math.Min(columnA, columnB) - SquareReach - Min.X, _squaresX);
                int columnTo = Square(Math.Max(columnA, columnB) + SquareReach - Min.X, _squaresX);

                for (int x = columnFrom; x <= columnTo; x++)
                {
                    int square = (z * _squaresX) + x;
                    int[]? ofSquare = _squareTriangles[square];

                    if (ofSquare == null)
                        continue;

                    UWVector3 low = new UWVector3(Min.X + (x * SquareSize) - SquareMargin, _squareMinY[square] - SquareMargin,
                        Min.Z + (z * SquareSize) - SquareMargin);
                    UWVector3 high = new UWVector3(Min.X + ((x + 1) * SquareSize) + SquareMargin, _squareMaxY[square] + SquareMargin,
                        Min.Z + ((z + 1) * SquareSize) + SquareMargin);

                    // The last square of a row holds what reaches beyond it.
                    if (x == _squaresX - 1)
                        high.X = Math.Max(high.X, Max.X + SquareMargin);

                    if (z == _squaresZ - 1)
                        high.Z = Math.Max(high.Z, Max.Z + SquareMargin);

                    if (!UWPicker.CrossBox(origin, direction, low, high, out entry, out exit, out int _) || exit < 0f || entry > along)
                        continue;

                    for (int at = 0; at < ofSquare.Length; at++)
                        CrossOne(ofSquare[at], origin, direction, frontOnly, edge, ref along, ref triangle);
                }
            }

            return triangle >= 0;
        }

        private static UWVector3 Margin(UWVector3 corner, float by)
        {
            return new UWVector3(corner.X + by, corner.Y + by, corner.Z + by);
        }

        /// <summary>The triangle's determinant below which the ray runs along it (Moeller-Trumbore).</summary>
        private const float FlatDeterminant = 1e-6f;

        /// <summary>
        /// Moeller-Trumbore, term by term as the pointer's test for a model was written on the engine's vectors.
        /// A nearer crossing than along replaces it.
        /// </summary>
        private void CrossOne(int at, UWVector3 origin, UWVector3 direction, bool frontOnly, float edge, ref float along,
            ref int triangle)
        {
            int a = _triangles[at];
            int b = _triangles[at + 1];
            int c = _triangles[at + 2];
            float ax = _x[a];
            float ay = _y[a];
            float az = _z[a];
            float e1x = _x[b] - ax;
            float e1y = _y[b] - ay;
            float e1z = _z[b] - az;
            float e2x = _x[c] - ax;
            float e2y = _y[c] - ay;
            float e2z = _z[c] - az;

            // P = direction x edge2
            float px = (direction.Y * e2z) - (direction.Z * e2y);
            float py = (direction.Z * e2x) - (direction.X * e2z);
            float pz = (direction.X * e2y) - (direction.Y * e2x);
            float det = (e1x * px) + (e1y * py) + (e1z * pz);

            // Seen from its front the determinant is above zero: the front is the side the corners run clockwise on.
            if (frontOnly ? det < FlatDeterminant : Math.Abs(det) < FlatDeterminant)
                return;

            float inv = 1f / det;
            float tx = origin.X - ax;
            float ty = origin.Y - ay;
            float tz = origin.Z - az;
            float u = ((tx * px) + (ty * py) + (tz * pz)) * inv;

            if (u < -edge || u > 1f + edge)
                return;

            // Q = T x edge1
            float qx = (ty * e1z) - (tz * e1y);
            float qy = (tz * e1x) - (tx * e1z);
            float qz = (tx * e1y) - (ty * e1x);
            float v = ((direction.X * qx) + (direction.Y * qy) + (direction.Z * qz)) * inv;

            if (v < -edge || u + v > 1f + edge)
                return;

            float t = ((e2x * qx) + (e2y * qy) + (e2z * qz)) * inv;

            if (t > 0f && t < along)
            {
                along = t;
                triangle = at / 3;
            }
        }
    }

    /// <summary>What a body of the pick is drawn as, asked only when the ray has met the body: the front-end's.</summary>
    public interface IUWPickDrawn
    {
        /// <summary>The faces a 3D model is drawn with, in the body's own axes; null when there are none to ask.</summary>
        UWPickMesh PickModel { get; }

        /// <summary>The picture a sprite shows now, as a quad in its own units from its point: the quad's bounds. False
        /// for a body without a picture that can be asked - it then counts by its box.</summary>
        bool TryGetPictureBounds(out float minX, out float maxX, out float minY, out float maxY);

        /// <summary>The quad's lower left corner and its measures; false when it cannot be asked.</summary>
        bool TryGetPictureQuad(out float left, out float bottom, out float width, out float height);

        /// <summary>Whether the picture is drawn at this place of the quad, 0 to 1 across and up.</summary>
        bool IsPictureOpaque(float across, float up);
    }

    /// <summary>The bridges' decks by tile, for the rule that a deck covers what lies under it.</summary>
    public interface IUWPickDecks
    {
        /// <summary>The deck's plane in the tile of this point of the world; false without a bridge there.</summary>
        bool TryGetDeck(UWVector3 world, out float planeY);
    }

    /// <summary>
    /// ONE BODY THE POINTER'S RAY CAN MEET: a box or triangles, where it stands, and what it stands for. The front-end
    /// keeps one for everything it draws that can be looked at, and for the level's faces.
    /// </summary>
    public sealed class UWPickBody
    {
        /// <summary>The front-end's own handle of the thing.</summary>
        public object? Owner;

        /// <summary>The order the bodies came into the world in: equal distances keep it.</summary>
        public int Sequence;

        /// <summary>Off: the ray does not meet it (a thing in flight).</summary>
        public bool Enabled = true;

        public UWPickPose Pose = UWPickPose.Identity;

        /// <summary>Triangles, met from their front; else the box.</summary>
        public UWPickMesh? Mesh;

        public UWVector3 BoxCentre;

        public UWVector3 BoxSize;

        /// <summary>One walks through it (a thing without a height in the common object table, a logic volume).</summary>
        public bool WalkedThrough;

        /// <summary>It stands for something that can be looked at (a wall's faces do not, a door's frame does).</summary>
        public bool HasEntity;

        /// <summary>That something is an object of the level; ObjectId is its id.</summary>
        public bool HasObject;

        public int ObjectId;

        public bool IsDoor;

        public bool CanBePickedUp;

        /// <summary>The thing it stands for is drawn as a 3D model (the deck rule is for sprites).</summary>
        public bool EntityIsModel;

        /// <summary>A 3D model aimed at by its drawn faces, not by this box (Drawn.PickModel).</summary>
        public bool ByModelShape;

        /// <summary>A creature whose picture is shown: met by its picture alone where the ray passes its box.</summary>
        public bool ByPictureAlone;

        public IUWPickDrawn? Drawn;

        /// <summary>
        /// A BALL ROUND THE BODY'S SHAPE IN THE WORLD, for the picker's first look: a ray that passes the ball passes the
        /// body, and the body's own shape is not asked. SettleBound sets it from the pose and the shape as they stand;
        /// a radius of nought means it was never set, and every ray goes on to the shape.
        /// </summary>
        public UWVector3 BoundCentre;

        public float BoundRadius;

        public void SettleBound()
        {
            UWVector3 middle = Mesh != null ? (Mesh.Min + Mesh.Max) * 0.5f : BoxCentre;
            UWVector3 half = Mesh != null ? (Mesh.Max - Mesh.Min) * 0.5f : BoxSize * 0.5f;

            BoundCentre = Pose.ToWorldPoint(middle);
            BoundRadius = (UWPicker.Length(half) * UWPicker.BoundGrowth) + UWPicker.BoundSlack;
        }
    }

    /// <summary>The view a pick is made in: sprites stand across it.</summary>
    public struct UWPickView
    {
        /// <summary>False without a camera: no sprite's pixels are asked then.</summary>
        public bool HasCamera;

        /// <summary>The view matrix's third row: from the world towards the eye.</summary>
        public UWVector3 ToCamera;

        /// <summary>The height of the camera's up.</summary>
        public float UpY;

        /// <summary>The camera's forward.</summary>
        public UWVector3 Ahead;
    }

    public enum UWPickKind
    {
        /// <summary>Wall, floor or ceiling, and a door's frame: nothing of the level's objects.</summary>
        Geometry,

        Door,

        Creature,

        /// <summary>A bridge is a floor: nothing is taken through its plate.</summary>
        Bridge,

        Pickable,

        /// <summary>A spell effect or another animation that is looked and reached past.</summary>
        PassThroughEffect,

        /// <summary>The fountain's water and the silver tree: animated, but themselves what is meant - nothing behind
        /// them is taken.</summary>
        AnimatedSolid,

        /// <summary>A solid thing that cannot be taken: barrel, chest, table, boulder.</summary>
        Solid,

        /// <summary>A thing one walks over and cannot take: a blood pool, a bone pile.</summary>
        WalkOver
    }

    public struct UWPickHit
    {
        public UWPickBody Body;

        public UWPickKind Kind;

        /// <summary>How far along the ray the hit lies, the order the hits are read in: the body's surface for most, a
        /// model's first crossed face, a creature's picture where the ray passed its box.</summary>
        public float Distance;

        /// <summary>Where the ray met the body's surface (for a creature met by its picture alone: its own spot at the
        /// crossing's height), the surface's direction there and how far along the ray that is.</summary>
        public UWVector3 Point;

        public UWVector3 Normal;

        public float SurfaceDistance;

        /// <summary>The triangle met, for a body of triangles; -1 else.</summary>
        public int Triangle;

        /// <summary>A creature met by its picture alone.</summary>
        public bool ByPicture;
    }

    /// <summary>What one ray found, read by policy.</summary>
    public sealed class UWPickResult
    {
        /// <summary>The sifted hits, nearest first.</summary>
        public readonly List<UWPickHit> Hits = new List<UWPickHit>();

        public bool HasFrontmost;

        public UWPickHit FrontmostHit;

        /// <summary>The first pickable thing along the ray; HasPickable says there is one.</summary>
        public bool HasPickable;

        public UWPickHit PickableHit;
    }

    /// <summary>
    /// ONE MEASUREMENT OF THE WORLD ALONG A RAY, IN THE CORE: the ray is run against the bodies themselves - a box, or
    /// triangles met from their front as the level's faces - and sifted by these rules:
    ///
    ///   a body one walks through that stands for nothing (a logic volume) is looked through;
    ///   a sprite counts only where the ray meets a drawn pixel of its picture, which stands across the view through the
    ///   sprite's point (the view's basis is passed in);
    ///   a sprite under a bridge's deck seen from the other side is covered;
    ///   a 3D model counts where the ray first crosses one of its drawn faces, not at its box;
    ///   a creature counts wherever its picture is drawn, beside its box too.
    ///
    /// What is left is classified once (UWPickKind) and read by policy: the frontmost thing (an effect is looked past
    /// when an object or creature lies behind it) and the first thing that can be taken (a thing one walks over does not
    /// stop the search, anything else that cannot be taken does).
    ///
    /// The square roots here bring a direction to length one, as the engine's vectors did; the pick is a question about
    /// the view, no rule of the simulation runs through it.
    /// </summary>
    public sealed class UWPicker
    {
        /// <summary>The least a sprite's height is scaled by the view's pitch: cos 22.5 degrees, the original's bound
        /// (in_scalebm's MAT_YY).</summary>
        public const float SpriteHeightFloor = 0.9238795f;

        /// <summary>The most a sprite leans with the view: sin 22.5 degrees of horizontal lean, the original's bound.</summary>
        public const float SpriteLeanLimit = 0.3826834f;

        /// <summary>How far beyond a triangle's edges a body of triangles is still met, in the triangle's own measure.</summary>
        public const float BodyEdge = 1e-4f;

        /// <summary>How far beside the quad's bounds a point still goes on to the exact test.</summary>
        private const float BoundsSlack = 0.01f;

        /// <summary>A body's ball is this much larger than its shape's half diagonal, and BoundSlack units more: the
        /// first look only ever lets a ray go that passes the shape with room to spare.</summary>
        public const float BoundGrowth = 1.001f;

        public const float BoundSlack = 0.5f;

        /// <summary>
        /// THE TWO SHORT CUTS, which change no answer: a body whose ball the ray passes is not asked by its shape, and a
        /// large mesh is asked square by square along the ray. Off: every body by its shape, every triangle - the checks
        /// and the smoke run compare the two.
        /// </summary>
        public bool Shortcuts = true;

        private readonly HashSet<UWPickBody> _met = new HashSet<UWPickBody>();

        public UWPickResult Measure(IReadOnlyList<UWPickBody> bodies, UWVector3 origin, UWVector3 direction, float range,
            UWPickView view, IUWPickDecks decks)
        {
            UWPickResult result = new UWPickResult();

            _met.Clear();

            for (int at = 0; at < bodies.Count; at++)
            {
                UWPickBody body = bodies[at];

                if (body == null || !body.Enabled)
                    continue;

                if (Shortcuts && body.BoundRadius > 0f && PassesBall(body, origin, direction, range))
                    continue;

                if (!MeetBody(body, origin, direction, range, out UWPickHit hit, !Shortcuts))
                    continue;

                _met.Add(body);

                // PURE LOGIC VOLUMES (move triggers, level transitions) are invisible and carry no object - they are
                // looked and reached through.
                if (body.WalkedThrough && !body.HasEntity)
                    continue;

                if (SpritePixel(body, origin, direction, view, out float _) == SpritePixelEnum.Missed
                    || CoveredByDeck(body, origin, direction, view, decks))
                    continue;

                float distance = hit.SurfaceDistance;

                if (ModelShape(body, origin, direction, ref distance, !Shortcuts) == ShapeEnum.Missed)
                    continue;

                hit.Kind = Classify(body);
                hit.Distance = distance;

                Insert(result.Hits, hit);
            }

            // A CREATURE IS PICKED BY THE PIXELS OF ITS CURRENT FRAME, NOT BY ITS BOX: one
            // whose box the ray did not meet is asked by its picture alone, a hit at the picture's depth.
            for (int at = 0; at < bodies.Count; at++)
            {
                UWPickBody body = bodies[at];

                if (body == null || !body.Enabled || !body.ByPictureAlone || _met.Contains(body))
                    continue;

                if (SpritePixel(body, origin, direction, view, out float along) != SpritePixelEnum.Opaque || along <= 0f
                    || along > range)
                    continue;

                if (CoveredByDeck(body, origin, direction, view, decks))
                    continue;

                UWVector3 pivot = body.Pose.Origin;

                Insert(result.Hits, new UWPickHit
                {
                    Body = body,
                    Kind = UWPickKind.Creature,
                    Distance = along,
                    Point = new UWVector3(pivot.X, origin.Y + (direction.Y * along), pivot.Z),
                    Normal = direction * -1f,
                    SurfaceDistance = along,
                    Triangle = -1,
                    ByPicture = true
                });
            }

            SettleStone(result.Hits);
            ReadFrontmost(result);
            ReadPickable(result);

            _met.Clear();

            return result;
        }

        /// <summary>
        /// THE HITS IN THE ORDER OF WHAT IS DRAWN ALONG THE RAY: nearest first; of two bodies at one and the same distance
        /// (things lying on one spot) THE ONE THAT CAME INTO THE WORLD LATER first - the later of a tile's list is drawn
        /// over the earlier. SettleStone then lets a thing come before bare stone at its distance.
        /// </summary>
        private static void Insert(List<UWPickHit> hits, UWPickHit hit)
        {
            int at = hits.Count;

            while (at > 0 && (hits[at - 1].Distance > hit.Distance
                || (hits[at - 1].Distance == hit.Distance && hits[at - 1].Body.Sequence < hit.Body.Sequence)))
                at--;

            hits.Insert(at, hit);
        }

        /// <summary>How near to one another a thing and bare stone count as at one distance, in world units.</summary>
        public const float SameDistance = 0.01f;

        /// <summary>
        /// A THING COMES BEFORE BARE STONE AT ITS DISTANCE: a door's leaf and its frame share a plane where they meet, a
        /// portcullis and its lintel likewise, and the door is what is meant. The two distances come from two bodies' own
        /// arithmetic and differ in their last digits, so what lies within SameDistance behind the stone counts as at
        /// its distance. The engine's physics gave the leaf or the frame there by chance.
        /// </summary>
        private static void SettleStone(List<UWPickHit> hits)
        {
            for (int at = hits.Count - 2; at >= 0; at--)
            {
                if (hits[at].Kind != UWPickKind.Geometry)
                    continue;

                int to = at;

                while (to + 1 < hits.Count && hits[to + 1].Kind != UWPickKind.Geometry
                    && hits[to + 1].Distance - hits[at].Distance <= SameDistance)
                    to++;

                if (to == at)
                    continue;

                UWPickHit stone = hits[at];

                hits.RemoveAt(at);
                hits.Insert(to, stone);
            }
        }

        // ------------------------------------------------- The ray against a body

        /// <summary>Whether the ray (its direction of length one) passes the body's ball: beside it, behind the eye or
        /// beyond the range.</summary>
        private static bool PassesBall(UWPickBody body, UWVector3 origin, UWVector3 direction, float range)
        {
            float x = body.BoundCentre.X - origin.X;
            float y = body.BoundCentre.Y - origin.Y;
            float z = body.BoundCentre.Z - origin.Z;
            float far = (x * x) + (y * y) + (z * z);
            float round = body.BoundRadius * body.BoundRadius;

            // The eye inside the ball: on to the shape.
            if (far <= round)
                return false;

            float along = (x * direction.X) + (y * direction.Y) + (z * direction.Z);

            return along < 0f || far - (along * along) > round || along - body.BoundRadius > range;
        }

        /// <summary>
        /// Where the ray meets the body's own shape within the range. A box is met where the ray enters it, not from
        /// inside; triangles where the ray first crosses one from its front.
        /// </summary>
        public static bool MeetBody(UWPickBody body, UWVector3 origin, UWVector3 direction, float range, out UWPickHit hit,
            bool everyTriangle = false)
        {
            hit = new UWPickHit { Body = body, Triangle = -1 };

            UWVector3 localOrigin = body.Pose.ToLocalPoint(origin);
            UWVector3 localDirection = body.Pose.ToLocalDirection(direction);

            if (body.Mesh != null)
            {
                if (!body.Mesh.Cross(localOrigin, localDirection, true, BodyEdge, range, out float along, out int triangle, everyTriangle))
                    return false;

                UWVector3 a = body.Mesh.Corner(triangle, 0);
                UWVector3 front = UWVector3.Cross(body.Mesh.Corner(triangle, 1) - a, body.Mesh.Corner(triangle, 2) - a);

                hit.SurfaceDistance = along;
                hit.Point = origin + (direction * along);
                hit.Normal = body.Pose.ToWorldDirection(Normalized(front));
                hit.Triangle = triangle;

                return true;
            }

            UWVector3 half = body.BoxSize * 0.5f;
            UWVector3 low = body.BoxCentre - half;
            UWVector3 high = body.BoxCentre + half;

            // From inside a box nothing of it is met - nor from a point on its very side (as the engine's physics held it).
            if (localOrigin.X > low.X && localOrigin.X < high.X && localOrigin.Y > low.Y && localOrigin.Y < high.Y && localOrigin.Z > low.Z
                && localOrigin.Z < high.Z)
                return false;

            if (!CrossBox(localOrigin, localDirection, low, high, out float entry, out float exit, out int side) || entry <= 0f || entry > range
                || side < 0)
                return false;

            // The side the ray comes in through looks back along it.
            float towards = side == 0 ? localDirection.X : side == 1 ? localDirection.Y : localDirection.Z;
            float sign = towards > 0f ? -1f : 1f;
            UWVector3 normal = new UWVector3(side == 0 ? sign : 0f, side == 1 ? sign : 0f, side == 2 ? sign : 0f);

            hit.SurfaceDistance = entry;
            hit.Point = origin + (direction * entry);
            hit.Normal = body.Pose.ToWorldDirection(normal);

            return true;
        }

        /// <summary>
        /// The stretch of the ray's line inside a box of its own axes: where it comes in and goes out (entry may lie behind
        /// the origin) and the axis of the side it comes in through (0 x, 1 y, 2 z; -1 when it starts inside along every
        /// axis). False when the line passes the box.
        /// </summary>
        public static bool CrossBox(UWVector3 origin, UWVector3 direction, UWVector3 low, UWVector3 high, out float entry,
            out float exit, out int side)
        {
            entry = float.NegativeInfinity;
            exit = float.PositiveInfinity;
            side = -1;

            return CrossSlab(origin.X, direction.X, low.X, high.X, 0, ref entry, ref exit, ref side)
                && CrossSlab(origin.Y, direction.Y, low.Y, high.Y, 1, ref entry, ref exit, ref side)
                && CrossSlab(origin.Z, direction.Z, low.Z, high.Z, 2, ref entry, ref exit, ref side)
                && entry <= exit;
        }

        private static bool CrossSlab(float origin, float direction, float low, float high, int axis, ref float entry,
            ref float exit, ref int side)
        {
            if (direction == 0f)
                return origin >= low && origin <= high;

            float inv = 1f / direction;
            float near = (low - origin) * inv;
            float far = (high - origin) * inv;

            if (near > far)
            {
                float swap = near;

                near = far;
                far = swap;
            }

            if (near > entry)
            {
                entry = near;
                side = axis;
            }

            if (far < exit)
                exit = far;

            return true;
        }

        // ------------------------------------------------- What a body is

        public static UWPickKind Classify(UWPickBody body)
        {
            // Wall, floor or ceiling - and a door's frame, which stands for something without being an object.
            if (!body.HasEntity || !body.HasObject)
                return UWPickKind.Geometry;

            int id = body.ObjectId;

            if (body.IsDoor)
                return UWPickKind.Door;

            if (UWObjectIds.IsCreature(id))
                return UWPickKind.Creature;

            // A BRIDGE is a floor: the Wine of Compassion under the plate on level 6, 27/50, would be taken through it;
            // in the original the plate is lifted first.
            if (id == UWObjectIds.Bridge)
                return UWPickKind.Bridge;

            if (body.CanBePickedUp)
                return UWPickKind.Pickable;

            if (IsPassThroughEffect(id))
                return UWPickKind.PassThroughEffect;

            // The silver tree and the fountain's water: one walks through them, but nothing behind them can be taken.
            if (UWObjectIds.IsAnimated(id))
                return UWPickKind.AnimatedSolid;

            // A SOLID THING that cannot be taken stops the taking too - a barrel, chest, table, boulder: in the original
            // the pointer picks what is drawn there, and an item behind a barrel cannot be taken through it.
            // Only what one walks over (blood, bones) lets the search on.
            return body.WalkedThrough ? UWPickKind.WalkOver : UWPickKind.Solid;
        }

        /// <summary>Last animation object.</summary>
        private const int AnimationLastId = 0x1CF;

        /// <summary>A spell effect or another animation (0x1C0-0x1CF) that the pointer looks and reaches past - not the
        /// fountain's water and not the silver tree, which are themselves what is meant.</summary>
        public static bool IsPassThroughEffect(int objectId)
        {
            return objectId >= UWObjectClassProperties.AnimationFirstId && objectId <= AnimationLastId
                && objectId != UWObjectMechanics.FountainWaterObjectId && objectId != UWSilverTreeRules.TreeObjectId;
        }

        // ------------------------------------------------- The two readings

        /// <summary>
        /// Looking and using take the first thing, except that an effect is looked past when an object or creature lies
        /// behind it: the sparks above the Slasher of Veils on level 8 (0x1C7) are almost fully transparent, you hit the
        /// Slasher behind them. If only wall or floor lies behind the effect, the effect still
        /// counts.
        /// </summary>
        private static void ReadFrontmost(UWPickResult result)
        {
            bool haveEffect = false;
            UWPickHit effect = default(UWPickHit);

            foreach (UWPickHit hit in result.Hits)
            {
                if (hit.Kind == UWPickKind.PassThroughEffect)
                {
                    if (!haveEffect)
                    {
                        haveEffect = true;
                        effect = hit;
                    }

                    continue;
                }

                // Behind an effect only an object or creature counts, not a wall.
                if (haveEffect && !hit.Body.HasEntity)
                    break;

                result.HasFrontmost = true;
                result.FrontmostHit = hit;

                return;
            }

            if (haveEffect)
            {
                result.HasFrontmost = true;
                result.FrontmostHit = effect;
            }
        }

        /// <summary>
        /// Taking finds the first PICKABLE thing. NON-PICKABLE THINGS DO NOT STOP IT: a blood pool or a bone pile often
        /// lies exactly where a creature's loot lies, and would hide it. Walls, doors, creatures,
        /// bridges, solid things and the animated solids still stop it - you do not reach through them.
        /// </summary>
        private static void ReadPickable(UWPickResult result)
        {
            foreach (UWPickHit hit in result.Hits)
            {
                switch (hit.Kind)
                {
                    case UWPickKind.Pickable:
                        result.HasPickable = true;
                        result.PickableHit = hit;
                        return;

                    case UWPickKind.PassThroughEffect:
                    case UWPickKind.WalkOver:
                        continue;

                    default:
                        return;
                }
            }
        }

        // ------------------------------------------------- A model by its drawn faces

        private enum ShapeEnum
        {
            NotAModel,
            Missed,
            Crossed
        }

        /// <summary>
        /// A 3D MODEL IS AIMED AT BY ITS SHAPE, NOT ITS BOX (beside a barrel the bread could not be
        /// taken, "the barrel is always used"). A model's box is widened to its radius in the common object table - far
        /// larger than the barrel as drawn. So a hit on a model's box counts only if the ray really crosses one of the
        /// model's faces, and THERE - the nearest crossing, either side of a face (a crossing at the box's front would
        /// put the back legs of a table in front of a thing under it).
        /// </summary>
        private static ShapeEnum ModelShape(UWPickBody body, UWVector3 origin, UWVector3 direction, ref float distance,
            bool everyTriangle)
        {
            if (!body.ByModelShape || body.Drawn == null)
                return ShapeEnum.NotAModel;

            UWPickMesh model = body.Drawn.PickModel;

            if (model == null)
                return ShapeEnum.NotAModel;

            UWVector3 localOrigin = body.Pose.ToLocalPoint(origin);
            UWVector3 localDirection = body.Pose.ToLocalDirection(direction);

            if (!model.Cross(localOrigin, localDirection, false, 0f, float.MaxValue, out float nearest, out int _, everyTriangle))
                return ShapeEnum.Missed;

            UWVector3 world = body.Pose.ToWorldPoint(localOrigin + (localDirection * nearest));

            distance = Length(world - origin);

            return ShapeEnum.Crossed;
        }

        // ------------------------------------------------- A sprite by its pixels

        /// <summary>The tile a point of the world lies in, as the painter counts it: a tile's middle stands on a whole
        /// multiple of its size.</summary>
        public static void TileOf(UWVector3 world, out int tileX, out int tileZ)
        {
            float size = UWWorldScale.TileSize;

            tileX = (int)Math.Floor((world.X + (size * 0.5f)) / size);
            tileZ = (int)Math.Floor((world.Z + (size * 0.5f)) / size);
        }

        /// <summary>
        /// A SPRITE UNDER A BRIDGE'S DECK, SEEN FROM THE OTHER SIDE (UW1 level 6: from some five
        /// squares away the label would name the Wine of Compassion under its plate; the original shows nothing of it): covered
        /// where the ray meets the deck inside the sprite's tile, or where, at the sprite's own depth, the ray is on the
        /// eye's side of the deck (the bottle's tip, a little above the plate).
        /// </summary>
        private static bool CoveredByDeck(UWPickBody body, UWVector3 origin, UWVector3 direction, UWPickView view, IUWPickDecks decks)
        {
            if (decks == null || !body.HasEntity || body.EntityIsModel || !body.HasObject)
                return false;

            UWVector3 pivot = body.Pose.Origin;

            if (!decks.TryGetDeck(pivot, out float deck))
                return false;

            float eye = origin.Y;

            if ((pivot.Y - deck) * (eye - deck) >= 0f)
                return false;

            TileOf(pivot, out int tileX, out int tileZ);

            UWVector3 ahead = view.HasCamera ? view.Ahead : direction;
            float rayAhead = UWVector3.Dot(direction, ahead);

            if (rayAhead > 1.0e-5f)
            {
                UWVector3 atSprite = origin + (direction * (UWVector3.Dot(pivot - origin, ahead) / rayAhead));

                TileOf(atSprite, out int atX, out int atZ);

                if ((atSprite.Y - deck) * (eye - deck) > 0f && atX == tileX && atZ == tileZ)
                    return true;
            }

            if (Math.Abs(direction.Y) < 1.0e-5f)
                return false;

            float along = (deck - eye) / direction.Y;

            if (along <= 0f)
                return false;

            TileOf(origin + (direction * along), out int deckX, out int deckZ);

            return deckX == tileX && deckZ == tileZ;
        }

        private enum SpritePixelEnum
        {
            /// <summary>No sprite, or one that cannot be asked (no readable picture, the ray along its plane).</summary>
            NotASprite,

            /// <summary>The ray passes the picture or meets a transparent pixel of it.</summary>
            Missed,

            Opaque
        }

        /// <summary>
        /// A SPRITE IS AIMED AT BY ITS PIXELS, NOT ITS BOX (in front of the small boulder on level 4,
        /// 35/5, the rock hammer would be used on the blood stain beside it; the original takes the boulder). The
        /// original picks what is drawn under the pointer; a sprite's box is the size of its whole picture, square in
        /// plan, and a low stain's box reaches over the thing next to it. So a sprite counts only where the ray meets a
        /// drawn pixel of the picture as it stands across the view through the sprite's point. along is how far along
        /// the ray the picture's plane lies (negative behind the ray's origin).
        /// </summary>
        private static SpritePixelEnum SpritePixel(UWPickBody body, UWVector3 origin, UWVector3 direction, UWPickView view,
            out float along)
        {
            along = 0f;

            if (body.Drawn == null || !body.Drawn.TryGetPictureBounds(out float minX, out float maxX, out float minY, out float maxY)
                || !TryGetSpriteFrame(view, out UWVector3 back, out UWVector3 right, out UWVector3 up, out float heightScale))
                return SpritePixelEnum.NotASprite;

            UWVector3 plane = body.Pose.Origin;
            float facing = UWVector3.Dot(direction, back);

            if (Math.Abs(facing) < 1e-5f)
                return SpritePixelEnum.NotASprite;

            along = UWVector3.Dot(plane - origin, back) / facing;

            UWVector3 point = origin + (direction * along);
            float x = UWVector3.Dot(point - plane, right);
            float y = UWVector3.Dot(point - plane, up) / heightScale;

            // Beside the quad altogether: answered from its bounds, before the quad itself is asked for.
            if (x < minX - BoundsSlack || x > maxX + BoundsSlack || y < minY - BoundsSlack || y > maxY + BoundsSlack)
                return SpritePixelEnum.Missed;

            if (!body.Drawn.TryGetPictureQuad(out float left, out float bottom, out float width, out float height)
                || Math.Abs(width) < 1e-5f || Math.Abs(height) < 1e-5f)
                return SpritePixelEnum.NotASprite;

            float s = (x - left) / width;
            float t = (y - bottom) / height;

            if (s < 0f || s > 1f || t < 0f || t > 1f)
                return SpritePixelEnum.Missed;

            return body.Drawn.IsPictureOpaque(s, t) ? SpritePixelEnum.Opaque : SpritePixelEnum.Missed;
        }

        /// <summary>
        /// The frame a sprite stands in for this view: back is the view matrix's third row, right across its flattened
        /// forward; the picture stands on right and the screen's up (right x back), parallel to the screen in both axes as
        /// the original draws a sprite, its lean held at the original's bound and its height times the view's yy (the
        /// camera's up's height, at least SpriteHeightFloor).
        /// </summary>
        public static bool TryGetSpriteFrame(UWPickView view, out UWVector3 back, out UWVector3 right, out UWVector3 up,
            out float heightScale)
        {
            back = new UWVector3(0f, 0f, -1f);
            right = new UWVector3(1f, 0f, 0f);
            up = new UWVector3(0f, 1f, 0f);
            heightScale = 1f;

            if (!view.HasCamera)
                return false;

            UWVector3 toCamera = view.ToCamera;

            back = Normalized(toCamera);

            toCamera.Y = 0f;

            UWVector3 forward = Normalized(toCamera + new UWVector3(0f, 0f, 1e-4f));

            right = Normalized(UWVector3.Cross(forward, new UWVector3(0f, 1f, 0f)));
            up = Normalized(UWVector3.Cross(right, back));

            // Its lean held at the original's bound (sin and cos 22.5 degrees).
            UWVector3 lean = new UWVector3(up.X, 0f, up.Z);
            float leanLength = Length(lean);

            if (leanLength > SpriteLeanLimit)
                up = new UWVector3(0f, SpriteHeightFloor, 0f) + (lean * (SpriteLeanLimit / leanLength));

            heightScale = Math.Max(view.UpY, SpriteHeightFloor);

            return true;
        }

        /// <summary>Where a point of a sprite's quad (in the quad's own units from its point) is drawn in the world - the
        /// other way round of the pixel test.</summary>
        public static bool TryGetSpritePoint(UWPickView view, UWVector3 pivot, float x, float y, out UWVector3 world)
        {
            world = pivot;

            if (!TryGetSpriteFrame(view, out UWVector3 _, out UWVector3 right, out UWVector3 up, out float heightScale))
                return false;

            world = pivot + (right * x) + (up * (y * heightScale));

            return true;
        }

        // ------------------------------------------------- Lengths

        /// <summary>A vector's length, as the engine's vector gives it.</summary>
        public static float Length(UWVector3 vector)
        {
            return (float)Math.Sqrt((vector.X * vector.X) + (vector.Y * vector.Y) + (vector.Z * vector.Z));
        }

        /// <summary>The vector at length one, as the engine's vector gives it: nothing for one shorter than a hair.</summary>
        public static UWVector3 Normalized(UWVector3 vector)
        {
            float length = Length(vector);

            return length > 1E-05f ? vector / length : default(UWVector3);
        }
    }
}
