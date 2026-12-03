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

        public UWVector3 ToLocalPoint(UWVector3 pOWorld)
        {
            return ToLocalDirection(pOWorld - Origin);
        }

        public UWVector3 ToLocalDirection(UWVector3 pOWorld)
        {
            return new UWVector3(UWVector3.Dot(pOWorld, Right), UWVector3.Dot(pOWorld, Up), UWVector3.Dot(pOWorld, Forward));
        }

        public UWVector3 ToWorldDirection(UWVector3 pOLocal)
        {
            return (Right * pOLocal.X) + (Up * pOLocal.Y) + (Forward * pOLocal.Z);
        }

        public UWVector3 ToWorldPoint(UWVector3 pOLocal)
        {
            return Origin + ToWorldDirection(pOLocal);
        }
    }

    /// <summary>
    /// TRIANGLES A RAY IS ASKED AGAINST, in their body's own axes: a level chunk's faces, a door's leaf, a frame, the
    /// drawn faces of a 3D model. A large one (a chunk) sorts its triangles into squares of one tile in plan, so a ray
    /// tests only the triangles of the squares it passes.
    /// </summary>
    public sealed class UWPickMesh
    {
        private readonly float[] mfX;

        private readonly float[] mfY;

        private readonly float[] mfZ;

        private readonly int[] miTriangles;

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

        private readonly int miSquaresX;

        private readonly int miSquaresZ;

        private readonly int[][] miSquareTriangles;

        private readonly float[] mfSquareMinY;

        private readonly float[] mfSquareMaxY;

        public int TriangleCount
        {
            get { return miTriangles.Length / 3; }
        }

        public int CornerCount
        {
            get { return mfX.Length; }
        }

        /// <summary>pbSquares false keeps even a large one unsorted: every triangle is tested (the self-check compares
        /// the two).</summary>
        public UWPickMesh(IReadOnlyList<UWVector3> pOCorners, IReadOnlyList<int> piTriangles, bool pbSquares = true)
        {
            int liCorners = pOCorners.Count;

            mfX = new float[liCorners];
            mfY = new float[liCorners];
            mfZ = new float[liCorners];

            UWVector3 lOMin = liCorners > 0 ? pOCorners[0] : default(UWVector3);
            UWVector3 lOMax = lOMin;

            for (int liAt = 0; liAt < liCorners; liAt++)
            {
                UWVector3 lOCorner = pOCorners[liAt];

                mfX[liAt] = lOCorner.X;
                mfY[liAt] = lOCorner.Y;
                mfZ[liAt] = lOCorner.Z;

                lOMin = new UWVector3(Math.Min(lOMin.X, lOCorner.X), Math.Min(lOMin.Y, lOCorner.Y), Math.Min(lOMin.Z, lOCorner.Z));
                lOMax = new UWVector3(Math.Max(lOMax.X, lOCorner.X), Math.Max(lOMax.Y, lOCorner.Y), Math.Max(lOMax.Z, lOCorner.Z));
            }

            Min = lOMin;
            Max = lOMax;

            int liCount = piTriangles.Count - (piTriangles.Count % 3);

            miTriangles = new int[liCount];

            for (int liAt = 0; liAt < liCount; liAt++)
                miTriangles[liAt] = piTriangles[liAt];

            if (!pbSquares || liCount / 3 < SquaresFrom)
                return;

            miSquaresX = Math.Max(1, Math.Min(UWWorldScale.TilesPerAxis, (int)Math.Ceiling((Max.X - Min.X) / SquareSize)));
            miSquaresZ = Math.Max(1, Math.Min(UWWorldScale.TilesPerAxis, (int)Math.Ceiling((Max.Z - Min.Z) / SquareSize)));

            int liSquares = miSquaresX * miSquaresZ;
            List<int>[] lOLists = new List<int>[liSquares];

            mfSquareMinY = new float[liSquares];
            mfSquareMaxY = new float[liSquares];

            for (int liAt = 0; liAt + 2 < liCount; liAt += 3)
            {
                int liA = miTriangles[liAt];
                int liB = miTriangles[liAt + 1];
                int liC = miTriangles[liAt + 2];
                float lfMinY = Math.Min(mfY[liA], Math.Min(mfY[liB], mfY[liC]));
                float lfMaxY = Math.Max(mfY[liA], Math.Max(mfY[liB], mfY[liC]));
                int liFromX = fSquare(Math.Min(mfX[liA], Math.Min(mfX[liB], mfX[liC])) - Min.X, miSquaresX);
                int liToX = fSquare(Math.Max(mfX[liA], Math.Max(mfX[liB], mfX[liC])) - Min.X, miSquaresX);
                int liFromZ = fSquare(Math.Min(mfZ[liA], Math.Min(mfZ[liB], mfZ[liC])) - Min.Z, miSquaresZ);
                int liToZ = fSquare(Math.Max(mfZ[liA], Math.Max(mfZ[liB], mfZ[liC])) - Min.Z, miSquaresZ);

                for (int liZ = liFromZ; liZ <= liToZ; liZ++)
                {
                    for (int liX = liFromX; liX <= liToX; liX++)
                    {
                        int liSquare = (liZ * miSquaresX) + liX;

                        if (lOLists[liSquare] == null)
                        {
                            lOLists[liSquare] = new List<int>();
                            mfSquareMinY[liSquare] = lfMinY;
                            mfSquareMaxY[liSquare] = lfMaxY;
                        }
                        else
                        {
                            mfSquareMinY[liSquare] = Math.Min(mfSquareMinY[liSquare], lfMinY);
                            mfSquareMaxY[liSquare] = Math.Max(mfSquareMaxY[liSquare], lfMaxY);
                        }

                        lOLists[liSquare].Add(liAt);
                    }
                }
            }

            miSquareTriangles = new int[liSquares][];

            for (int liAt = 0; liAt < liSquares; liAt++)
                miSquareTriangles[liAt] = lOLists[liAt] != null ? lOLists[liAt].ToArray() : null;
        }

        private static int fSquare(float pfFromMin, int piSquares)
        {
            int liSquare = (int)Math.Floor(pfFromMin / SquareSize);

            return liSquare < 0 ? 0 : liSquare >= piSquares ? piSquares - 1 : liSquare;
        }

        public UWVector3 Corner(int piTriangle, int piCorner)
        {
            int liAt = miTriangles[(piTriangle * 3) + piCorner];

            return new UWVector3(mfX[liAt], mfY[liAt], mfZ[liAt]);
        }

        /// <summary>
        /// The nearest crossing of the ray with a triangle, up to pfLimit along it. pbFrontOnly: only a triangle seen from
        /// its front counts (a body the ray meets, as the level's faces: a wall seen from behind is none). pfEdge is how
        /// far beyond a triangle's edges a crossing still counts, in the triangle's own measure - nothing for a model's
        /// drawn faces, a hair for a body, so a ray along the seam of two faces is not lost between them.
        ///
        /// A LARGE MESH IS ASKED SQUARE BY SQUARE ALONG THE RAY: row by row of the squares the ray's stretch inside the
        /// mesh passes, in each row the squares between where the ray enters and leaves it. Until 2026-12-03 every
        /// square of the mesh was asked by its box, 256 a chunk; the squares asked now are the same ones that passed,
        /// in the same order, so the answer is the same to the triangle. pbEveryTriangle asks every triangle instead
        /// (the checks compare the two).
        /// </summary>
        public bool Cross(UWVector3 pOOrigin, UWVector3 pODirection, bool pbFrontOnly, float pfEdge, float pfLimit, out float pfAlong,
            out int piTriangle, bool pbEveryTriangle = false)
        {
            pfAlong = pfLimit;
            piTriangle = -1;

            if (miSquareTriangles == null || pbEveryTriangle)
            {
                for (int liAt = 0; liAt + 2 < miTriangles.Length; liAt += 3)
                    fCrossOne(liAt, pOOrigin, pODirection, pbFrontOnly, pfEdge, ref pfAlong, ref piTriangle);

                return piTriangle >= 0;
            }

            if (!UWPicker.CrossBox(pOOrigin, pODirection, fMargin(Min, -SquareMargin), fMargin(Max, SquareMargin), out float lfIn, out float lfOut,
                    out int _) || lfOut < 0f || lfIn > pfAlong)
                return false;

            // The ray's stretch inside the mesh's box, and the rows it passes.
            float lfFrom = Math.Max(lfIn, 0f);
            float lfTo = Math.Min(lfOut, pfAlong);
            float lfRowA = pOOrigin.Z + (pODirection.Z * lfFrom);
            float lfRowB = pOOrigin.Z + (pODirection.Z * lfTo);
            int liRowFrom = fSquare(Math.Min(lfRowA, lfRowB) - SquareReach - Min.Z, miSquaresZ);
            int liRowTo = fSquare(Math.Max(lfRowA, lfRowB) + SquareReach - Min.Z, miSquaresZ);

            for (int liZ = liRowFrom; liZ <= liRowTo; liZ++)
            {
                // The stretch inside this row (the last row holds what reaches beyond it).
                float lfRowFrom = lfFrom;
                float lfRowTo = lfTo;

                if (pODirection.Z != 0f)
                {
                    float lfLowZ = Min.Z + (liZ * SquareSize) - SquareReach;
                    float lfHighZ = liZ == miSquaresZ - 1 ? Math.Max(Min.Z + ((liZ + 1) * SquareSize), Max.Z) + SquareReach
                        : Min.Z + ((liZ + 1) * SquareSize) + SquareReach;
                    float lfNear = (lfLowZ - pOOrigin.Z) / pODirection.Z;
                    float lfFar = (lfHighZ - pOOrigin.Z) / pODirection.Z;

                    if (lfNear > lfFar)
                    {
                        float lfSwap = lfNear;

                        lfNear = lfFar;
                        lfFar = lfSwap;
                    }

                    lfRowFrom = Math.Max(lfRowFrom, lfNear);
                    lfRowTo = Math.Min(lfRowTo, lfFar);

                    if (lfRowFrom > lfRowTo)
                        continue;
                }

                float lfColumnA = pOOrigin.X + (pODirection.X * lfRowFrom);
                float lfColumnB = pOOrigin.X + (pODirection.X * lfRowTo);
                int liColumnFrom = fSquare(Math.Min(lfColumnA, lfColumnB) - SquareReach - Min.X, miSquaresX);
                int liColumnTo = fSquare(Math.Max(lfColumnA, lfColumnB) + SquareReach - Min.X, miSquaresX);

                for (int liX = liColumnFrom; liX <= liColumnTo; liX++)
                {
                    int liSquare = (liZ * miSquaresX) + liX;
                    int[] liOfSquare = miSquareTriangles[liSquare];

                    if (liOfSquare == null)
                        continue;

                    UWVector3 lOLow = new UWVector3(Min.X + (liX * SquareSize) - SquareMargin, mfSquareMinY[liSquare] - SquareMargin,
                        Min.Z + (liZ * SquareSize) - SquareMargin);
                    UWVector3 lOHigh = new UWVector3(Min.X + ((liX + 1) * SquareSize) + SquareMargin, mfSquareMaxY[liSquare] + SquareMargin,
                        Min.Z + ((liZ + 1) * SquareSize) + SquareMargin);

                    // The last square of a row holds what reaches beyond it.
                    if (liX == miSquaresX - 1)
                        lOHigh.X = Math.Max(lOHigh.X, Max.X + SquareMargin);

                    if (liZ == miSquaresZ - 1)
                        lOHigh.Z = Math.Max(lOHigh.Z, Max.Z + SquareMargin);

                    if (!UWPicker.CrossBox(pOOrigin, pODirection, lOLow, lOHigh, out lfIn, out lfOut, out int _) || lfOut < 0f || lfIn > pfAlong)
                        continue;

                    for (int liAt = 0; liAt < liOfSquare.Length; liAt++)
                        fCrossOne(liOfSquare[liAt], pOOrigin, pODirection, pbFrontOnly, pfEdge, ref pfAlong, ref piTriangle);
                }
            }

            return piTriangle >= 0;
        }

        private static UWVector3 fMargin(UWVector3 pOCorner, float pfBy)
        {
            return new UWVector3(pOCorner.X + pfBy, pOCorner.Y + pfBy, pOCorner.Z + pfBy);
        }

        /// <summary>The triangle's determinant below which the ray runs along it (Moeller-Trumbore).</summary>
        private const float FlatDeterminant = 1e-6f;

        /// <summary>
        /// Moeller-Trumbore, term by term as the pointer's test for a model was written on the engine's vectors
        /// (UWWorldPicker.fRayCrossesTriangleAt until cleanup plan 2, phase D2 step W10e). A nearer crossing than pfAlong
        /// replaces it.
        /// </summary>
        private void fCrossOne(int piAt, UWVector3 pOOrigin, UWVector3 pODirection, bool pbFrontOnly, float pfEdge, ref float pfAlong,
            ref int piTriangle)
        {
            int liA = miTriangles[piAt];
            int liB = miTriangles[piAt + 1];
            int liC = miTriangles[piAt + 2];
            float lfAx = mfX[liA];
            float lfAy = mfY[liA];
            float lfAz = mfZ[liA];
            float lfE1x = mfX[liB] - lfAx;
            float lfE1y = mfY[liB] - lfAy;
            float lfE1z = mfZ[liB] - lfAz;
            float lfE2x = mfX[liC] - lfAx;
            float lfE2y = mfY[liC] - lfAy;
            float lfE2z = mfZ[liC] - lfAz;

            // P = direction x edge2
            float lfPx = (pODirection.Y * lfE2z) - (pODirection.Z * lfE2y);
            float lfPy = (pODirection.Z * lfE2x) - (pODirection.X * lfE2z);
            float lfPz = (pODirection.X * lfE2y) - (pODirection.Y * lfE2x);
            float lfDet = (lfE1x * lfPx) + (lfE1y * lfPy) + (lfE1z * lfPz);

            // Seen from its front the determinant is above zero: the front is the side the corners run clockwise on.
            if (pbFrontOnly ? lfDet < FlatDeterminant : Math.Abs(lfDet) < FlatDeterminant)
                return;

            float lfInv = 1f / lfDet;
            float lfTx = pOOrigin.X - lfAx;
            float lfTy = pOOrigin.Y - lfAy;
            float lfTz = pOOrigin.Z - lfAz;
            float lfU = ((lfTx * lfPx) + (lfTy * lfPy) + (lfTz * lfPz)) * lfInv;

            if (lfU < -pfEdge || lfU > 1f + pfEdge)
                return;

            // Q = T x edge1
            float lfQx = (lfTy * lfE1z) - (lfTz * lfE1y);
            float lfQy = (lfTz * lfE1x) - (lfTx * lfE1z);
            float lfQz = (lfTx * lfE1y) - (lfTy * lfE1x);
            float lfV = ((pODirection.X * lfQx) + (pODirection.Y * lfQy) + (pODirection.Z * lfQz)) * lfInv;

            if (lfV < -pfEdge || lfU + lfV > 1f + pfEdge)
                return;

            float lfT = ((lfE2x * lfQx) + (lfE2y * lfQy) + (lfE2z * lfQz)) * lfInv;

            if (lfT > 0f && lfT < pfAlong)
            {
                pfAlong = lfT;
                piTriangle = piAt / 3;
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
        bool TryGetPictureBounds(out float pfMinX, out float pfMaxX, out float pfMinY, out float pfMaxY);

        /// <summary>The quad's lower left corner and its measures; false when it cannot be asked.</summary>
        bool TryGetPictureQuad(out float pfLeft, out float pfBottom, out float pfWidth, out float pfHeight);

        /// <summary>Whether the picture is drawn at this place of the quad, 0 to 1 across and up.</summary>
        bool IsPictureOpaque(float pfAcross, float pfUp);
    }

    /// <summary>The bridges' decks by tile, for the rule that a deck covers what lies under it.</summary>
    public interface IUWPickDecks
    {
        /// <summary>The deck's plane in the tile of this point of the world; false without a bridge there.</summary>
        bool TryGetDeck(UWVector3 pOWorld, out float pfPlaneY);
    }

    /// <summary>
    /// ONE BODY THE POINTER'S RAY CAN MEET: a box or triangles, where it stands, and what it stands for. The front-end
    /// keeps one for everything it draws that can be looked at, and for the level's faces.
    /// </summary>
    public sealed class UWPickBody
    {
        /// <summary>The front-end's own handle of the thing.</summary>
        public object Owner;

        /// <summary>The order the bodies came into the world in: equal distances keep it.</summary>
        public int Sequence;

        /// <summary>Off: the ray does not meet it (a thing in flight).</summary>
        public bool Enabled = true;

        public UWPickPose Pose = UWPickPose.Identity;

        /// <summary>Triangles, met from their front; else the box.</summary>
        public UWPickMesh Mesh;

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

        public IUWPickDrawn Drawn;

        /// <summary>
        /// A BALL ROUND THE BODY'S SHAPE IN THE WORLD, for the picker's first look: a ray that passes the ball passes the
        /// body, and the body's own shape is not asked. SettleBound sets it from the pose and the shape as they stand;
        /// a radius of nought means it was never set, and every ray goes on to the shape.
        /// </summary>
        public UWVector3 BoundCentre;

        public float BoundRadius;

        public void SettleBound()
        {
            UWVector3 lOMiddle = Mesh != null ? (Mesh.Min + Mesh.Max) * 0.5f : BoxCentre;
            UWVector3 lOHalf = Mesh != null ? (Mesh.Max - Mesh.Min) * 0.5f : BoxSize * 0.5f;

            BoundCentre = Pose.ToWorldPoint(lOMiddle);
            BoundRadius = (UWPicker.Length(lOHalf) * UWPicker.BoundGrowth) + UWPicker.BoundSlack;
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
    /// ONE MEASUREMENT OF THE WORLD ALONG A RAY, IN THE CORE (cleanup plan 2, phase D2 step W10e, 2026-12-03; decision
    /// D11: picking goes wholly into the core). Until then UWWorldPicker asked the engine's physics for everything the ray
    /// passes and sifted the answer; here the ray is run against the bodies themselves - a box, or triangles met from
    /// their front as the level's faces - and the sifting is the same, rule for rule:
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

        private readonly HashSet<UWPickBody> mOMet = new HashSet<UWPickBody>();

        public UWPickResult Measure(IReadOnlyList<UWPickBody> pOBodies, UWVector3 pOOrigin, UWVector3 pODirection, float pfRange,
            UWPickView pOView, IUWPickDecks pIDecks)
        {
            UWPickResult lOResult = new UWPickResult();

            mOMet.Clear();

            for (int liAt = 0; liAt < pOBodies.Count; liAt++)
            {
                UWPickBody lOBody = pOBodies[liAt];

                if (lOBody == null || !lOBody.Enabled)
                    continue;

                if (Shortcuts && lOBody.BoundRadius > 0f && fPassesBall(lOBody, pOOrigin, pODirection, pfRange))
                    continue;

                if (!MeetBody(lOBody, pOOrigin, pODirection, pfRange, out UWPickHit lOHit, !Shortcuts))
                    continue;

                mOMet.Add(lOBody);

                // PURE LOGIC VOLUMES (move triggers, level transitions) are invisible and carry no object - they are
                // looked and reached through.
                if (lOBody.WalkedThrough && !lOBody.HasEntity)
                    continue;

                if (fSpritePixel(lOBody, pOOrigin, pODirection, pOView, out float _) == SpritePixelEnum.Missed
                    || fCoveredByDeck(lOBody, pOOrigin, pODirection, pOView, pIDecks))
                    continue;

                float lfDistance = lOHit.SurfaceDistance;

                if (fModelShape(lOBody, pOOrigin, pODirection, ref lfDistance, !Shortcuts) == ShapeEnum.Missed)
                    continue;

                lOHit.Kind = Classify(lOBody);
                lOHit.Distance = lfDistance;

                fInsert(lOResult.Hits, lOHit);
            }

            // A CREATURE IS PICKED BY THE PIXELS OF ITS CURRENT FRAME, NOT BY ITS BOX (decision D14 of cleanup plan 2): one
            // whose box the ray did not meet is asked by its picture alone, a hit at the picture's depth.
            for (int liAt = 0; liAt < pOBodies.Count; liAt++)
            {
                UWPickBody lOBody = pOBodies[liAt];

                if (lOBody == null || !lOBody.Enabled || !lOBody.ByPictureAlone || mOMet.Contains(lOBody))
                    continue;

                if (fSpritePixel(lOBody, pOOrigin, pODirection, pOView, out float lfAlong) != SpritePixelEnum.Opaque || lfAlong <= 0f
                    || lfAlong > pfRange)
                    continue;

                if (fCoveredByDeck(lOBody, pOOrigin, pODirection, pOView, pIDecks))
                    continue;

                UWVector3 lOPivot = lOBody.Pose.Origin;

                fInsert(lOResult.Hits, new UWPickHit
                {
                    Body = lOBody,
                    Kind = UWPickKind.Creature,
                    Distance = lfAlong,
                    Point = new UWVector3(lOPivot.X, pOOrigin.Y + (pODirection.Y * lfAlong), lOPivot.Z),
                    Normal = pODirection * -1f,
                    SurfaceDistance = lfAlong,
                    Triangle = -1,
                    ByPicture = true
                });
            }

            fSettleStone(lOResult.Hits);
            fReadFrontmost(lOResult);
            fReadPickable(lOResult);

            mOMet.Clear();

            return lOResult;
        }

        /// <summary>
        /// THE HITS IN THE ORDER OF WHAT IS DRAWN ALONG THE RAY: nearest first; of two bodies at one and the same distance
        /// (things lying on one spot) THE ONE THAT CAME INTO THE WORLD LATER first - the later of a tile's list is drawn
        /// over the earlier. The engine's physics left that order to chance: whatever its search met first, the same
        /// ray another way round in the next run (the comparison of 2026-12-03). fSettleStone then lets a thing come
        /// before bare stone at its distance.
        /// </summary>
        private static void fInsert(List<UWPickHit> pOHits, UWPickHit pOHit)
        {
            int liAt = pOHits.Count;

            while (liAt > 0 && (pOHits[liAt - 1].Distance > pOHit.Distance
                || (pOHits[liAt - 1].Distance == pOHit.Distance && pOHits[liAt - 1].Body.Sequence < pOHit.Body.Sequence)))
                liAt--;

            pOHits.Insert(liAt, pOHit);
        }

        /// <summary>How near to one another a thing and bare stone count as at one distance, in world units.</summary>
        public const float SameDistance = 0.01f;

        /// <summary>
        /// A THING COMES BEFORE BARE STONE AT ITS DISTANCE: a door's leaf and its frame share a plane where they meet, a
        /// portcullis and its lintel likewise, and the door is what is meant. The two distances come from two bodies' own
        /// arithmetic and differ in their last digits, so what lies within SameDistance behind the stone counts as at
        /// its distance. The engine's physics gave the leaf or the frame there by chance.
        /// </summary>
        private static void fSettleStone(List<UWPickHit> pOHits)
        {
            for (int liAt = pOHits.Count - 2; liAt >= 0; liAt--)
            {
                if (pOHits[liAt].Kind != UWPickKind.Geometry)
                    continue;

                int liTo = liAt;

                while (liTo + 1 < pOHits.Count && pOHits[liTo + 1].Kind != UWPickKind.Geometry
                    && pOHits[liTo + 1].Distance - pOHits[liAt].Distance <= SameDistance)
                    liTo++;

                if (liTo == liAt)
                    continue;

                UWPickHit lOStone = pOHits[liAt];

                pOHits.RemoveAt(liAt);
                pOHits.Insert(liTo, lOStone);
            }
        }

        // ------------------------------------------------- The ray against a body

        /// <summary>Whether the ray (its direction of length one) passes the body's ball: beside it, behind the eye or
        /// beyond the range.</summary>
        private static bool fPassesBall(UWPickBody pOBody, UWVector3 pOOrigin, UWVector3 pODirection, float pfRange)
        {
            float lfX = pOBody.BoundCentre.X - pOOrigin.X;
            float lfY = pOBody.BoundCentre.Y - pOOrigin.Y;
            float lfZ = pOBody.BoundCentre.Z - pOOrigin.Z;
            float lfFar = (lfX * lfX) + (lfY * lfY) + (lfZ * lfZ);
            float lfRound = pOBody.BoundRadius * pOBody.BoundRadius;

            // The eye inside the ball: on to the shape.
            if (lfFar <= lfRound)
                return false;

            float lfAlong = (lfX * pODirection.X) + (lfY * pODirection.Y) + (lfZ * pODirection.Z);

            return lfAlong < 0f || lfFar - (lfAlong * lfAlong) > lfRound || lfAlong - pOBody.BoundRadius > pfRange;
        }

        /// <summary>
        /// Where the ray meets the body's own shape within the range. A box is met where the ray enters it, not from
        /// inside; triangles where the ray first crosses one from its front.
        /// </summary>
        public static bool MeetBody(UWPickBody pOBody, UWVector3 pOOrigin, UWVector3 pODirection, float pfRange, out UWPickHit pOHit,
            bool pbEveryTriangle = false)
        {
            pOHit = new UWPickHit { Body = pOBody, Triangle = -1 };

            UWVector3 lOOrigin = pOBody.Pose.ToLocalPoint(pOOrigin);
            UWVector3 lODirection = pOBody.Pose.ToLocalDirection(pODirection);

            if (pOBody.Mesh != null)
            {
                if (!pOBody.Mesh.Cross(lOOrigin, lODirection, true, BodyEdge, pfRange, out float lfAlong, out int liTriangle, pbEveryTriangle))
                    return false;

                UWVector3 lOA = pOBody.Mesh.Corner(liTriangle, 0);
                UWVector3 lOFront = UWVector3.Cross(pOBody.Mesh.Corner(liTriangle, 1) - lOA, pOBody.Mesh.Corner(liTriangle, 2) - lOA);

                pOHit.SurfaceDistance = lfAlong;
                pOHit.Point = pOOrigin + (pODirection * lfAlong);
                pOHit.Normal = pOBody.Pose.ToWorldDirection(Normalized(lOFront));
                pOHit.Triangle = liTriangle;

                return true;
            }

            UWVector3 lOHalf = pOBody.BoxSize * 0.5f;
            UWVector3 lOLow = pOBody.BoxCentre - lOHalf;
            UWVector3 lOHigh = pOBody.BoxCentre + lOHalf;

            // From inside a box nothing of it is met - nor from a point on its very side (as the engine's physics held it).
            if (lOOrigin.X > lOLow.X && lOOrigin.X < lOHigh.X && lOOrigin.Y > lOLow.Y && lOOrigin.Y < lOHigh.Y && lOOrigin.Z > lOLow.Z
                && lOOrigin.Z < lOHigh.Z)
                return false;

            if (!CrossBox(lOOrigin, lODirection, lOLow, lOHigh, out float lfIn, out float lfOut, out int liSide) || lfIn <= 0f || lfIn > pfRange
                || liSide < 0)
                return false;

            // The side the ray comes in through looks back along it.
            float lfTowards = liSide == 0 ? lODirection.X : liSide == 1 ? lODirection.Y : lODirection.Z;
            float lfSign = lfTowards > 0f ? -1f : 1f;
            UWVector3 lONormal = new UWVector3(liSide == 0 ? lfSign : 0f, liSide == 1 ? lfSign : 0f, liSide == 2 ? lfSign : 0f);

            pOHit.SurfaceDistance = lfIn;
            pOHit.Point = pOOrigin + (pODirection * lfIn);
            pOHit.Normal = pOBody.Pose.ToWorldDirection(lONormal);

            return true;
        }

        /// <summary>
        /// The stretch of the ray's line inside a box of its own axes: where it comes in and goes out (pfIn may lie behind
        /// the origin) and the axis of the side it comes in through (0 x, 1 y, 2 z; -1 when it starts inside along every
        /// axis). False when the line passes the box.
        /// </summary>
        public static bool CrossBox(UWVector3 pOOrigin, UWVector3 pODirection, UWVector3 pOLow, UWVector3 pOHigh, out float pfIn,
            out float pfOut, out int piSide)
        {
            pfIn = float.NegativeInfinity;
            pfOut = float.PositiveInfinity;
            piSide = -1;

            return fCrossSlab(pOOrigin.X, pODirection.X, pOLow.X, pOHigh.X, 0, ref pfIn, ref pfOut, ref piSide)
                && fCrossSlab(pOOrigin.Y, pODirection.Y, pOLow.Y, pOHigh.Y, 1, ref pfIn, ref pfOut, ref piSide)
                && fCrossSlab(pOOrigin.Z, pODirection.Z, pOLow.Z, pOHigh.Z, 2, ref pfIn, ref pfOut, ref piSide)
                && pfIn <= pfOut;
        }

        private static bool fCrossSlab(float pfOrigin, float pfDirection, float pfLow, float pfHigh, int piAxis, ref float pfIn,
            ref float pfOut, ref int piSide)
        {
            if (pfDirection == 0f)
                return pfOrigin >= pfLow && pfOrigin <= pfHigh;

            float lfInv = 1f / pfDirection;
            float lfNear = (pfLow - pfOrigin) * lfInv;
            float lfFar = (pfHigh - pfOrigin) * lfInv;

            if (lfNear > lfFar)
            {
                float lfSwap = lfNear;

                lfNear = lfFar;
                lfFar = lfSwap;
            }

            if (lfNear > pfIn)
            {
                pfIn = lfNear;
                piSide = piAxis;
            }

            if (lfFar < pfOut)
                pfOut = lfFar;

            return true;
        }

        // ------------------------------------------------- What a body is

        public static UWPickKind Classify(UWPickBody pOBody)
        {
            // Wall, floor or ceiling - and a door's frame, which stands for something without being an object.
            if (!pOBody.HasEntity || !pOBody.HasObject)
                return UWPickKind.Geometry;

            int liId = pOBody.ObjectId;

            if (pOBody.IsDoor)
                return UWPickKind.Door;

            if (UWObjectIds.IsCreature(liId))
                return UWPickKind.Creature;

            // A BRIDGE is a floor: the Wine of Compassion under the plate on level 6, 27/50, could be taken through it
            // (per user, 2026-09-29); in the original the plate is lifted first.
            if (liId == UWObjectIds.Bridge)
                return UWPickKind.Bridge;

            if (pOBody.CanBePickedUp)
                return UWPickKind.Pickable;

            if (IsPassThroughEffect(liId))
                return UWPickKind.PassThroughEffect;

            // The silver tree and the fountain's water: one walks through them, but nothing behind them can be taken (per
            // user on the original, 2026-10-11).
            if (UWObjectIds.IsAnimated(liId))
                return UWPickKind.AnimatedSolid;

            // A SOLID THING that cannot be taken stops the taking too - a barrel, chest, table, boulder: in the original
            // the pointer picks what is drawn there, and an item behind a barrel cannot be taken through it (per user,
            // 2026-09-30). Only what one walks over (blood, bones) lets the search on.
            return pOBody.WalkedThrough ? UWPickKind.WalkOver : UWPickKind.Solid;
        }

        /// <summary>Last animation object.</summary>
        private const int AnimationLastId = 0x1CF;

        /// <summary>A spell effect or another animation (0x1C0-0x1CF) that the pointer looks and reaches past - not the
        /// fountain's water and not the silver tree, which are themselves what is meant.</summary>
        public static bool IsPassThroughEffect(int piObjectId)
        {
            return piObjectId >= UWObjectClassProperties.AnimationFirstId && piObjectId <= AnimationLastId
                && piObjectId != UWObjectMechanics.FountainWaterObjectId && piObjectId != UWSilverTreeRules.TreeObjectId;
        }

        // ------------------------------------------------- The two readings

        /// <summary>
        /// Looking and using take the first thing, except that an effect is looked past when an object or creature lies
        /// behind it: the sparks above the Slasher of Veils on level 8 (0x1C7) are almost fully transparent, you hit the
        /// Slasher behind them (per user, 2026-09-14). If only wall or floor lies behind the effect, the effect still
        /// counts.
        /// </summary>
        private static void fReadFrontmost(UWPickResult pOResult)
        {
            bool lbHaveEffect = false;
            UWPickHit lOEffect = default(UWPickHit);

            foreach (UWPickHit lOHit in pOResult.Hits)
            {
                if (lOHit.Kind == UWPickKind.PassThroughEffect)
                {
                    if (!lbHaveEffect)
                    {
                        lbHaveEffect = true;
                        lOEffect = lOHit;
                    }

                    continue;
                }

                // Behind an effect only an object or creature counts, not a wall.
                if (lbHaveEffect && !lOHit.Body.HasEntity)
                    break;

                pOResult.HasFrontmost = true;
                pOResult.FrontmostHit = lOHit;

                return;
            }

            if (lbHaveEffect)
            {
                pOResult.HasFrontmost = true;
                pOResult.FrontmostHit = lOEffect;
            }
        }

        /// <summary>
        /// Taking finds the first PICKABLE thing. NON-PICKABLE THINGS DO NOT STOP IT: a blood pool or a bone pile often
        /// lies exactly where a creature's loot lies, and used to hide it (per user, 2026-09-13). Walls, doors, creatures,
        /// bridges, solid things and the animated solids still stop it - you do not reach through them.
        /// </summary>
        private static void fReadPickable(UWPickResult pOResult)
        {
            foreach (UWPickHit lOHit in pOResult.Hits)
            {
                switch (lOHit.Kind)
                {
                    case UWPickKind.Pickable:
                        pOResult.HasPickable = true;
                        pOResult.PickableHit = lOHit;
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
        /// A 3D MODEL IS AIMED AT BY ITS SHAPE, NOT ITS BOX (per user, 2026-09-30: beside a barrel the bread could not be
        /// taken, "the barrel is always used"). A model's box is widened to its radius in the common object table - far
        /// larger than the barrel as drawn. So a hit on a model's box counts only if the ray really crosses one of the
        /// model's faces, and THERE - the nearest crossing, either side of a face (per user 2026-11-19: until then any
        /// crossing counted at the box's front, so the back legs of a table stood in front of a thing under it).
        /// </summary>
        private static ShapeEnum fModelShape(UWPickBody pOBody, UWVector3 pOOrigin, UWVector3 pODirection, ref float pfDistance,
            bool pbEveryTriangle)
        {
            if (!pOBody.ByModelShape || pOBody.Drawn == null)
                return ShapeEnum.NotAModel;

            UWPickMesh lOModel = pOBody.Drawn.PickModel;

            if (lOModel == null)
                return ShapeEnum.NotAModel;

            UWVector3 lOOrigin = pOBody.Pose.ToLocalPoint(pOOrigin);
            UWVector3 lODirection = pOBody.Pose.ToLocalDirection(pODirection);

            if (!lOModel.Cross(lOOrigin, lODirection, false, 0f, float.MaxValue, out float lfNearest, out int _, pbEveryTriangle))
                return ShapeEnum.Missed;

            UWVector3 lOWorld = pOBody.Pose.ToWorldPoint(lOOrigin + (lODirection * lfNearest));

            pfDistance = Length(lOWorld - pOOrigin);

            return ShapeEnum.Crossed;
        }

        // ------------------------------------------------- A sprite by its pixels

        /// <summary>The tile a point of the world lies in, as the painter counts it: a tile's middle stands on a whole
        /// multiple of its size.</summary>
        public static void TileOf(UWVector3 pOWorld, out int piTileX, out int piTileZ)
        {
            float lfSize = UWWorldScale.TileSize;

            piTileX = (int)Math.Floor((pOWorld.X + (lfSize * 0.5f)) / lfSize);
            piTileZ = (int)Math.Floor((pOWorld.Z + (lfSize * 0.5f)) / lfSize);
        }

        /// <summary>
        /// A SPRITE UNDER A BRIDGE'S DECK, SEEN FROM THE OTHER SIDE (per user 2026-11-22, UW1 level 6: from some five
        /// squares away the label named the Wine of Compassion under its plate; the original shows nothing of it): covered
        /// where the ray meets the deck inside the sprite's tile, or where, at the sprite's own depth, the ray is on the
        /// eye's side of the deck (the bottle's tip, a little above the plate).
        /// </summary>
        private static bool fCoveredByDeck(UWPickBody pOBody, UWVector3 pOOrigin, UWVector3 pODirection, UWPickView pOView, IUWPickDecks pIDecks)
        {
            if (pIDecks == null || !pOBody.HasEntity || pOBody.EntityIsModel || !pOBody.HasObject)
                return false;

            UWVector3 lOPivot = pOBody.Pose.Origin;

            if (!pIDecks.TryGetDeck(lOPivot, out float lfDeck))
                return false;

            float lfEye = pOOrigin.Y;

            if ((lOPivot.Y - lfDeck) * (lfEye - lfDeck) >= 0f)
                return false;

            TileOf(lOPivot, out int liTileX, out int liTileZ);

            UWVector3 lOAhead = pOView.HasCamera ? pOView.Ahead : pODirection;
            float lfRayAhead = UWVector3.Dot(pODirection, lOAhead);

            if (lfRayAhead > 1.0e-5f)
            {
                UWVector3 lOAtSprite = pOOrigin + (pODirection * (UWVector3.Dot(lOPivot - pOOrigin, lOAhead) / lfRayAhead));

                TileOf(lOAtSprite, out int liAtX, out int liAtZ);

                if ((lOAtSprite.Y - lfDeck) * (lfEye - lfDeck) > 0f && liAtX == liTileX && liAtZ == liTileZ)
                    return true;
            }

            if (Math.Abs(pODirection.Y) < 1.0e-5f)
                return false;

            float lfAlong = (lfDeck - lfEye) / pODirection.Y;

            if (lfAlong <= 0f)
                return false;

            TileOf(pOOrigin + (pODirection * lfAlong), out int liDeckX, out int liDeckZ);

            return liDeckX == liTileX && liDeckZ == liTileZ;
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
        /// A SPRITE IS AIMED AT BY ITS PIXELS, NOT ITS BOX (per user, 2026-10-01: in front of the small boulder on level 4,
        /// 35/5, the rock hammer was always used on the blood stain beside it; the original takes the boulder). The
        /// original picks what is drawn under the pointer; a sprite's box is the size of its whole picture, square in
        /// plan, and a low stain's box reaches over the thing next to it. So a sprite counts only where the ray meets a
        /// drawn pixel of the picture as it stands across the view through the sprite's point. pfAlong is how far along
        /// the ray the picture's plane lies (negative behind the ray's origin).
        /// </summary>
        private static SpritePixelEnum fSpritePixel(UWPickBody pOBody, UWVector3 pOOrigin, UWVector3 pODirection, UWPickView pOView,
            out float pfAlong)
        {
            pfAlong = 0f;

            if (pOBody.Drawn == null || !pOBody.Drawn.TryGetPictureBounds(out float lfMinX, out float lfMaxX, out float lfMinY, out float lfMaxY)
                || !TryGetSpriteFrame(pOView, out UWVector3 lOBack, out UWVector3 lORight, out UWVector3 lOUp, out float lfHeightScale))
                return SpritePixelEnum.NotASprite;

            UWVector3 lOPlane = pOBody.Pose.Origin;
            float lfFacing = UWVector3.Dot(pODirection, lOBack);

            if (Math.Abs(lfFacing) < 1e-5f)
                return SpritePixelEnum.NotASprite;

            pfAlong = UWVector3.Dot(lOPlane - pOOrigin, lOBack) / lfFacing;

            UWVector3 lOPoint = pOOrigin + (pODirection * pfAlong);
            float lfX = UWVector3.Dot(lOPoint - lOPlane, lORight);
            float lfY = UWVector3.Dot(lOPoint - lOPlane, lOUp) / lfHeightScale;

            // Beside the quad altogether: answered from its bounds, before the quad itself is asked for.
            if (lfX < lfMinX - BoundsSlack || lfX > lfMaxX + BoundsSlack || lfY < lfMinY - BoundsSlack || lfY > lfMaxY + BoundsSlack)
                return SpritePixelEnum.Missed;

            if (!pOBody.Drawn.TryGetPictureQuad(out float lfLeft, out float lfBottom, out float lfWidth, out float lfHeight)
                || Math.Abs(lfWidth) < 1e-5f || Math.Abs(lfHeight) < 1e-5f)
                return SpritePixelEnum.NotASprite;

            float lfS = (lfX - lfLeft) / lfWidth;
            float lfT = (lfY - lfBottom) / lfHeight;

            if (lfS < 0f || lfS > 1f || lfT < 0f || lfT > 1f)
                return SpritePixelEnum.Missed;

            return pOBody.Drawn.IsPictureOpaque(lfS, lfT) ? SpritePixelEnum.Opaque : SpritePixelEnum.Missed;
        }

        /// <summary>
        /// The frame a sprite stands in for this view: back is the view matrix's third row, right across its flattened
        /// forward; the picture stands on right and the screen's up (right x back), parallel to the screen in both axes as
        /// the original draws a sprite, its lean held at the original's bound and its height times the view's yy (the
        /// camera's up's height, at least SpriteHeightFloor).
        /// </summary>
        public static bool TryGetSpriteFrame(UWPickView pOView, out UWVector3 pOBack, out UWVector3 pORight, out UWVector3 pOUp,
            out float pfHeightScale)
        {
            pOBack = new UWVector3(0f, 0f, -1f);
            pORight = new UWVector3(1f, 0f, 0f);
            pOUp = new UWVector3(0f, 1f, 0f);
            pfHeightScale = 1f;

            if (!pOView.HasCamera)
                return false;

            UWVector3 lOToCamera = pOView.ToCamera;

            pOBack = Normalized(lOToCamera);

            lOToCamera.Y = 0f;

            UWVector3 lOForward = Normalized(lOToCamera + new UWVector3(0f, 0f, 1e-4f));

            pORight = Normalized(UWVector3.Cross(lOForward, new UWVector3(0f, 1f, 0f)));
            pOUp = Normalized(UWVector3.Cross(pORight, pOBack));

            // Its lean held at the original's bound (sin and cos 22.5 degrees).
            UWVector3 lOLean = new UWVector3(pOUp.X, 0f, pOUp.Z);
            float lfLean = Length(lOLean);

            if (lfLean > SpriteLeanLimit)
                pOUp = new UWVector3(0f, SpriteHeightFloor, 0f) + (lOLean * (SpriteLeanLimit / lfLean));

            pfHeightScale = Math.Max(pOView.UpY, SpriteHeightFloor);

            return true;
        }

        /// <summary>Where a point of a sprite's quad (in the quad's own units from its point) is drawn in the world - the
        /// other way round of the pixel test.</summary>
        public static bool TryGetSpritePoint(UWPickView pOView, UWVector3 pOPivot, float pfX, float pfY, out UWVector3 pOWorld)
        {
            pOWorld = pOPivot;

            if (!TryGetSpriteFrame(pOView, out UWVector3 _, out UWVector3 lORight, out UWVector3 lOUp, out float lfHeightScale))
                return false;

            pOWorld = pOPivot + (lORight * pfX) + (lOUp * (pfY * lfHeightScale));

            return true;
        }

        // ------------------------------------------------- Lengths

        /// <summary>A vector's length, as the engine's vector gives it.</summary>
        public static float Length(UWVector3 pOVector)
        {
            return (float)Math.Sqrt((pOVector.X * pOVector.X) + (pOVector.Y * pOVector.Y) + (pOVector.Z * pOVector.Z));
        }

        /// <summary>The vector at length one, as the engine's vector gives it: nothing for one shorter than a hair.</summary>
        public static UWVector3 Normalized(UWVector3 pOVector)
        {
            float lfLength = Length(pOVector);

            return lfLength > 1E-05f ? pOVector / lfLength : default(UWVector3);
        }
    }
}
