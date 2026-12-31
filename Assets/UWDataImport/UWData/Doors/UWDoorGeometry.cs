#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The shape of a door part as quads: four corners each, two triangles each (corners 0-1-2 and 0-2-3), and one tag
    /// per quad that says which face it is. In the door's own space: x across the opening, y up (world height), z
    /// through the opening; the door's place (UWDrawnPlace.Door) and its heading put it into the world.
    /// </summary>
    public sealed class UWDoorShape
    {
        /// <summary>Four per quad, in the quad's order.</summary>
        public readonly List<UWVector3> Positions = new List<UWVector3>();

        /// <summary>Six per quad.</summary>
        public readonly List<int> Triangles = new List<int>();

        /// <summary>One per quad; its meaning is the builder's (UWDoorGeometry's constants).</summary>
        public readonly List<int> QuadTags = new List<int>();

        public int QuadCount => QuadTags.Count;

        public void AddQuad(UWVector3 a, UWVector3 b, UWVector3 c, UWVector3 d, int tag)
        {
            int baseIndex = Positions.Count;

            Positions.Add(a);
            Positions.Add(b);
            Positions.Add(c);
            Positions.Add(d);

            Triangles.Add(baseIndex);
            Triangles.Add(baseIndex + 1);
            Triangles.Add(baseIndex + 2);
            Triangles.Add(baseIndex);
            Triangles.Add(baseIndex + 2);
            Triangles.Add(baseIndex + 3);

            QuadTags.Add(tag);
        }
    }

    /// <summary>
    /// THE SHAPES OF A DOORWAY'S PARTS: the leaf of a door or a secret door, the bars of a portcullis, the two posts of
    /// the frame and the lintel. Engine-free: the engine side gives each quad its picture, colour and material by the
    /// quad's tag and makes the meshes, and the core can meet exactly these triangles (the picker). The shapes are
    /// pinned by the self-check group DoorGeometry.
    ///
    /// The order of the quads and of their corners is the meshes' own and must stay: a frame is met from its front only,
    /// and the engine side lays pictures onto corners by their place in the quad.
    /// </summary>
    public static class UWDoorGeometry
    {
        /// <summary>A door's height where its picture gives none (a secret door, a portcullis).</summary>
        public const float DoorHeight = 52f;

        /// <summary>Half a door's width where its picture gives none: the opening is half a tile wide.</summary>
        public const float DoorHalfWidth = 16f;

        /// <summary>Half the thickness of a leaf, a post and the lintel.</summary>
        public const float LeafHalfDepth = 1f;

        // ------------------------------------------------- The leaf

        /// <summary>The leaf's face on the side its heading looks away from (z below zero).</summary>
        public const int LeafFront = 0;

        public const int LeafBack = 1;

        /// <summary>The narrow side at x below zero.</summary>
        public const int LeafLeft = 2;

        public const int LeafRight = 3;

        public const int LeafTop = 4;

        public const int LeafBottom = 5;

        /// <summary>A leaf: a box of two faces and four narrow sides, in the order of the tags.</summary>
        public static UWDoorShape Leaf(float halfWidth, float bottom, float top)
        {
            const float HalfDepth = LeafHalfDepth;
            UWDoorShape shape = new UWDoorShape();

            shape.AddQuad(
                new UWVector3(halfWidth, bottom, -HalfDepth), new UWVector3(-halfWidth, bottom, -HalfDepth),
                new UWVector3(-halfWidth, top, -HalfDepth), new UWVector3(halfWidth, top, -HalfDepth), LeafFront);

            shape.AddQuad(
                new UWVector3(-halfWidth, bottom, HalfDepth), new UWVector3(halfWidth, bottom, HalfDepth),
                new UWVector3(halfWidth, top, HalfDepth), new UWVector3(-halfWidth, top, HalfDepth), LeafBack);

            shape.AddQuad(
                new UWVector3(-halfWidth, bottom, -HalfDepth), new UWVector3(-halfWidth, bottom, HalfDepth),
                new UWVector3(-halfWidth, top, HalfDepth), new UWVector3(-halfWidth, top, -HalfDepth), LeafLeft);

            shape.AddQuad(
                new UWVector3(halfWidth, bottom, HalfDepth), new UWVector3(halfWidth, bottom, -HalfDepth),
                new UWVector3(halfWidth, top, -HalfDepth), new UWVector3(halfWidth, top, HalfDepth), LeafRight);

            shape.AddQuad(
                new UWVector3(-halfWidth, top, HalfDepth), new UWVector3(halfWidth, top, HalfDepth),
                new UWVector3(halfWidth, top, -HalfDepth), new UWVector3(-halfWidth, top, -HalfDepth), LeafTop);

            shape.AddQuad(
                new UWVector3(-halfWidth, bottom, -HalfDepth), new UWVector3(halfWidth, bottom, -HalfDepth),
                new UWVector3(halfWidth, bottom, HalfDepth), new UWVector3(-halfWidth, bottom, HalfDepth), LeafBottom);

            return shape;
        }

        // ------------------------------------------------- The portcullis

        /// <summary>A portcullis quad's tag: the stripe's number within its bar, counted across the bar (0 to
        /// VerticalStripes - 1, or to HorizontalStripes - 1), plus PortcullisHorizontal for a quad of a horizontal
        /// bar.</summary>
        public const int PortcullisHorizontal = 0x100;

        public const int PortcullisStripeMask = 0xFF;

        /// <summary>Stripes across a vertical bar, each its own tone (UWPortcullisLook).</summary>
        public const int VerticalStripes = 6;

        public const int HorizontalStripes = 7;

        public const int VerticalBarCount = 3;

        public const int HorizontalBarCount = 4;

        public const float VerticalBarWidth = 2.5f;

        public const float HorizontalBarHeight = 3.5f;

        public const float VerticalBarDepth = 1f;

        public const float HorizontalBarDepth = 2f;

        /// <summary>The outer vertical bars' middle from the opening's edge.</summary>
        public const float VerticalBarMargin = 6.25f;

        public const float HorizontalBarSpacing = 11f;

        /// <summary>The lowest horizontal bar's middle above the bottom.</summary>
        public const float LowestHorizontalBar = 8.5f;

        /// <summary>
        /// The bars of a portcullis: three vertical and four horizontal ones, each a flat front and a flat back cut into
        /// stripes across the bar (one quad a stripe, for the tones). The drawn mesh and the mesh a ray meets are the
        /// same quads; the ray meets them from both sides.
        ///
        /// COUNTED ON THE ORIGINAL: three vertical bars, four horizontal.
        ///
        /// MEASURED ON A SCREENSHOT OF THE ORIGINAL (lantern, directly in front of the grille), converted via the gate's
        /// width: the opening is 256 pixels wide in the image and 32 units in the world, so one pixel is 0.125 units wide;
        /// vertically one image row is 0.5 units (4 pixels per original row, and those are 1.2 times as high as wide).
        ///   vertical bars:   three, each 6 original columns = 2.5 units wide, with centres at 19.5 %, 50 % and 80.5 % of
        ///                    the width - 6.25 units from the edge to the centre.
        ///   horizontal bars: four, each 7 original rows = 3.5 units high, 22 rows = 11 units apart; the topmost sits
        ///                    10.5 units below the top edge, the lowest therefore 8.5 above the floor. Raised by nine
        ///                    tenths of its height (the engine side's lift) the lowest bar's lower edge is at 53.55, above
        ///                    the top edge of 52: in the original no crossbar is visible any more when open.
        ///
        /// NO SIDE FACES. The original has none: from the frame one sees the FAR face of the grille, which only works if
        /// nothing lies in between - and it fits the original's rendering glitch in which the triangles of one colour get
        /// twisted: flat polygons, not solids. The bar's Depth is kept by the front and the back lying at different z.
        ///
        /// BACK TO FRONT: the two faces of a bar are wound so that with back faces culled the one seen is the FAR one, as
        /// in the original. VERTICALS IN FRONT: in the middle of a horizontal bar the vertical ones' stripes run through
        /// undisturbed. Because the face seen is the far one, the verticals' faces sit CLOSER to the middle than the
        /// horizontals', not further out: the smaller Depth wins the Depth test from behind.
        /// </summary>
        public static UWDoorShape Portcullis(float halfWidth, float bottom, float top)
        {
            UWDoorShape shape = new UWDoorShape();

            for (int i = 0; i < VerticalBarCount; i++)
            {
                float t = VerticalBarCount == 1 ? 0.5f : (float)i / (VerticalBarCount - 1);
                float x = Lerp(-halfWidth + VerticalBarMargin, halfWidth - VerticalBarMargin, t);

                AddBar(shape, VerticalStripes, 0,
                    new UWVector3(x - VerticalBarWidth * 0.5f, bottom, -VerticalBarDepth * 0.5f),
                    new UWVector3(x + VerticalBarWidth * 0.5f, top, VerticalBarDepth * 0.5f));
            }

            for (int i = 0; i < HorizontalBarCount; i++)
            {
                float y = bottom + LowestHorizontalBar + (HorizontalBarSpacing * i);

                AddBar(shape, HorizontalStripes, PortcullisHorizontal,
                    new UWVector3(-halfWidth, y - HorizontalBarHeight * 0.5f, -HorizontalBarDepth * 0.5f),
                    new UWVector3(halfWidth, y + HorizontalBarHeight * 0.5f, HorizontalBarDepth * 0.5f));
            }

            return shape;
        }

        /// <summary>From a to b by t, which is held within 0 to 1.</summary>
        private static float Lerp(float a, float b, float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;

            return a + ((b - a) * t);
        }

        /// <summary>A bar's front (at the lower z) and back, striped across its thin side.</summary>
        private static void AddBar(UWDoorShape shape, int stripes, int tagBase, UWVector3 min, UWVector3 max)
        {
            bool thinX = (max.X - min.X) <= (max.Y - min.Y);

            if (thinX)
            {
                AddStripesAcrossX(shape, stripes, tagBase, min.X, max.X, min.Y, max.Y, min.Z, false);
                AddStripesAcrossX(shape, stripes, tagBase, min.X, max.X, min.Y, max.Y, max.Z, true);
            }
            else
            {
                AddStripesAcrossY(shape, stripes, tagBase, min.X, max.X, min.Y, max.Y, min.Z, false);
                AddStripesAcrossY(shape, stripes, tagBase, min.X, max.X, min.Y, max.Y, max.Z, true);
            }
        }

        private static void AddStripesAcrossX(UWDoorShape shape, int stripes, int tagBase, float xMin, float xMax, float yMin,
            float yMax, float z, bool back)
        {
            float[] bottomX = new float[stripes + 1];

            for (int at = 0; at <= stripes; at++)
                bottomX[at] = Lerp(xMin, xMax, (float)at / stripes);

            for (int i = 0; i < stripes; i++)
            {
                AddStripe(shape, tagBase + i, back,
                    new UWVector3(bottomX[i], yMin, z), new UWVector3(bottomX[i + 1], yMin, z),
                    new UWVector3(bottomX[i + 1], yMax, z), new UWVector3(bottomX[i], yMax, z));
            }
        }

        private static void AddStripesAcrossY(UWDoorShape shape, int stripes, int tagBase, float xMin, float xMax, float yMin,
            float yMax, float z, bool back)
        {
            // The corners run right edge first, left edge second - the other way round from the stripes across X - so
            // that with the stripes turned by a quarter the triangles keep their winding, and with it the side they face.
            float[] rightY = new float[stripes + 1];

            for (int at = 0; at <= stripes; at++)
                rightY[at] = Lerp(yMin, yMax, (float)at / stripes);

            for (int i = 0; i < stripes; i++)
            {
                AddStripe(shape, tagBase + i, back,
                    new UWVector3(xMax, rightY[i], z), new UWVector3(xMax, rightY[i + 1], z),
                    new UWVector3(xMin, rightY[i + 1], z), new UWVector3(xMin, rightY[i], z));
            }
        }

        /// <summary>One stripe; the back's corners run the other way round, so both faces look towards the bar's
        /// middle.</summary>
        private static void AddStripe(UWDoorShape shape, int tag, bool back, UWVector3 a, UWVector3 b, UWVector3 c, UWVector3 d)
        {
            if (!back)
                shape.AddQuad(a, b, c, d, tag);
            else
                shape.AddQuad(d, c, b, a, tag);
        }

        // ------------------------------------------------- The frame

        /// <summary>A frame quad that shows the wall's picture (the faces towards and away from the viewer).</summary>
        public const int FrameTextured = 0;

        /// <summary>A frame quad of one colour: the reveal, the narrow face towards the opening.</summary>
        public const int FrameSolid = 1;

        /// <summary>The post on the side of x below zero: from the opening's edge to the tile's.</summary>
        public static UWDoorShape FrameRight(float bottom, float top)
        {
            const float Depth = LeafHalfDepth;
            UWDoorShape shape = new UWDoorShape();

            shape.AddQuad(new UWVector3(-16f, bottom, -Depth), new UWVector3(-32f, bottom, -Depth), new UWVector3(-32f, top, -Depth),
                new UWVector3(-16f, top, -Depth), FrameTextured);
            shape.AddQuad(new UWVector3(-32f, bottom, Depth), new UWVector3(-16f, bottom, Depth), new UWVector3(-16f, top, Depth),
                new UWVector3(-32f, top, Depth), FrameTextured);
            shape.AddQuad(new UWVector3(-16f, bottom, Depth), new UWVector3(-16f, bottom, -Depth), new UWVector3(-16f, top, -Depth),
                new UWVector3(-16f, top, Depth), FrameSolid);

            return shape;
        }

        /// <summary>The post on the side of x above zero.</summary>
        public static UWDoorShape FrameLeft(float bottom, float top)
        {
            const float Depth = LeafHalfDepth;
            UWDoorShape shape = new UWDoorShape();

            shape.AddQuad(new UWVector3(32f, bottom, -Depth), new UWVector3(16f, bottom, -Depth), new UWVector3(16f, top, -Depth),
                new UWVector3(32f, top, -Depth), FrameTextured);
            shape.AddQuad(new UWVector3(16f, bottom, Depth), new UWVector3(32f, bottom, Depth), new UWVector3(32f, top, Depth),
                new UWVector3(16f, top, Depth), FrameTextured);
            shape.AddQuad(new UWVector3(16f, bottom, -Depth), new UWVector3(16f, bottom, Depth), new UWVector3(16f, top, Depth),
                new UWVector3(16f, top, -Depth), FrameSolid);

            return shape;
        }

        /// <summary>The lintel: the whole tile's width from the door's top to the ceiling.</summary>
        public static UWDoorShape Lintel(float top, float ceiling)
        {
            const float Depth = LeafHalfDepth;
            UWDoorShape shape = new UWDoorShape();

            shape.AddQuad(new UWVector3(32f, top, -Depth), new UWVector3(-32f, top, -Depth), new UWVector3(-32f, ceiling, -Depth),
                new UWVector3(32f, ceiling, -Depth), FrameTextured);
            shape.AddQuad(new UWVector3(-32f, top, Depth), new UWVector3(32f, top, Depth), new UWVector3(32f, ceiling, Depth),
                new UWVector3(-32f, ceiling, Depth), FrameTextured);
            shape.AddQuad(new UWVector3(-32f, top, -Depth), new UWVector3(32f, top, -Depth), new UWVector3(32f, top, Depth),
                new UWVector3(-32f, top, Depth), FrameSolid);

            return shape;
        }
    }
}
