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

		public void AddQuad(UWVector3 pOA, UWVector3 pOB, UWVector3 pOC, UWVector3 pOD, int piTag)
		{
			int liBase = Positions.Count;

			Positions.Add(pOA);
			Positions.Add(pOB);
			Positions.Add(pOC);
			Positions.Add(pOD);

			Triangles.Add(liBase);
			Triangles.Add(liBase + 1);
			Triangles.Add(liBase + 2);
			Triangles.Add(liBase);
			Triangles.Add(liBase + 2);
			Triangles.Add(liBase + 3);

			QuadTags.Add(piTag);
		}
	}

	/// <summary>
	/// THE SHAPES OF A DOORWAY'S PARTS: the leaf of a door or a secret door, the bars of a portcullis, the two posts of
	/// the frame and the lintel. Engine-free since cleanup plan 2, phase D2 step W12c (2026-12-02; until then built inside
	/// UWObjectSpawner's spawn methods on the engine's vectors): the engine side gives each quad its picture, colour and
	/// material by the quad's tag and makes the meshes, and the core can meet exactly these triangles (the picker, W10e).
	/// The meshes of every door of both games were compared with the old code's in the running game before it went
	/// (smoke step 'door meshes'), and the shapes are pinned since (self-check group DoorGeometry).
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
		public static UWDoorShape Leaf(float pfHalfWidth, float pfBottom, float pfTop)
		{
			const float lfHalfDepth = LeafHalfDepth;
			UWDoorShape lOShape = new UWDoorShape();

			lOShape.AddQuad(
				new UWVector3(pfHalfWidth, pfBottom, -lfHalfDepth), new UWVector3(-pfHalfWidth, pfBottom, -lfHalfDepth),
				new UWVector3(-pfHalfWidth, pfTop, -lfHalfDepth), new UWVector3(pfHalfWidth, pfTop, -lfHalfDepth), LeafFront);

			lOShape.AddQuad(
				new UWVector3(-pfHalfWidth, pfBottom, lfHalfDepth), new UWVector3(pfHalfWidth, pfBottom, lfHalfDepth),
				new UWVector3(pfHalfWidth, pfTop, lfHalfDepth), new UWVector3(-pfHalfWidth, pfTop, lfHalfDepth), LeafBack);

			lOShape.AddQuad(
				new UWVector3(-pfHalfWidth, pfBottom, -lfHalfDepth), new UWVector3(-pfHalfWidth, pfBottom, lfHalfDepth),
				new UWVector3(-pfHalfWidth, pfTop, lfHalfDepth), new UWVector3(-pfHalfWidth, pfTop, -lfHalfDepth), LeafLeft);

			lOShape.AddQuad(
				new UWVector3(pfHalfWidth, pfBottom, lfHalfDepth), new UWVector3(pfHalfWidth, pfBottom, -lfHalfDepth),
				new UWVector3(pfHalfWidth, pfTop, -lfHalfDepth), new UWVector3(pfHalfWidth, pfTop, lfHalfDepth), LeafRight);

			lOShape.AddQuad(
				new UWVector3(-pfHalfWidth, pfTop, lfHalfDepth), new UWVector3(pfHalfWidth, pfTop, lfHalfDepth),
				new UWVector3(pfHalfWidth, pfTop, -lfHalfDepth), new UWVector3(-pfHalfWidth, pfTop, -lfHalfDepth), LeafTop);

			lOShape.AddQuad(
				new UWVector3(-pfHalfWidth, pfBottom, -lfHalfDepth), new UWVector3(pfHalfWidth, pfBottom, -lfHalfDepth),
				new UWVector3(pfHalfWidth, pfBottom, lfHalfDepth), new UWVector3(-pfHalfWidth, pfBottom, lfHalfDepth), LeafBottom);

			return lOShape;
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
		/// COUNTED ON THE ORIGINAL (per user, 2026-09-05): three vertical bars, four horizontal. The thicknesses were
		/// first set by eye (4 and 5, then 3 and 3.5; before that five and three bars, both 1.5 thick) and are superseded
		/// by the measurement.
		///
		/// MEASURED ON A SCREENSHOT OF THE ORIGINAL (lantern, directly in front of the grille, 2026-09-05), converted via
		/// the gate's width: the opening is 256 pixels wide in the image and 32 units in the world, so one pixel is 0.125
		/// units wide; vertically one image row is 0.5 units (4 pixels per original row, and those are 1.2 times as high
		/// as wide).
		///   vertical bars:   three, each 6 original columns = 2.5 units wide, with centres at 19.5 %, 50 % and 80.5 % of
		///                    the width - 6.25 units from the edge to the centre.
		///   horizontal bars: four, each 7 original rows = 3.5 units high, 22 rows = 11 units apart; the topmost sits
		///                    10.5 units below the top edge, the lowest therefore 8.5 above the floor. Raised by nine
		///                    tenths of its height (the engine side's lift) the lowest bar's lower edge is at 53.55, above
		///                    the top edge of 52: in the original no crossbar is visible any more when open.
		///
		/// NO SIDE FACES. The original has none: from the frame the user sees the FAR face of the grille (2026-09-05),
		/// which only works if nothing lies in between - and it fits the original's rendering glitch in which the
		/// triangles of one colour get twisted: flat polygons, not solids. The bar's depth is kept by the front and the
		/// back lying at different z.
		///
		/// BACK TO FRONT: the two faces of a bar are wound so that with back faces culled the one seen is the FAR one, as
		/// in the original (per user in an image comparison, 2026-09-05). VERTICALS IN FRONT: in the middle of a
		/// horizontal bar the vertical ones' stripes run through undisturbed. Because the face seen is the far one, the
		/// verticals' faces sit CLOSER to the middle than the horizontals', not further out: the smaller depth wins the
		/// depth test from behind.
		/// </summary>
		public static UWDoorShape Portcullis(float pfHalfWidth, float pfBottom, float pfTop)
		{
			UWDoorShape lOShape = new UWDoorShape();

			for (int i = 0; i < VerticalBarCount; i++)
			{
				float lfT = VerticalBarCount == 1 ? 0.5f : (float)i / (VerticalBarCount - 1);
				float lfX = fLerp(-pfHalfWidth + VerticalBarMargin, pfHalfWidth - VerticalBarMargin, lfT);

				fAddBar(lOShape, VerticalStripes, 0,
					new UWVector3(lfX - VerticalBarWidth * 0.5f, pfBottom, -VerticalBarDepth * 0.5f),
					new UWVector3(lfX + VerticalBarWidth * 0.5f, pfTop, VerticalBarDepth * 0.5f));
			}

			for (int i = 0; i < HorizontalBarCount; i++)
			{
				float lfY = pfBottom + LowestHorizontalBar + (HorizontalBarSpacing * i);

				fAddBar(lOShape, HorizontalStripes, PortcullisHorizontal,
					new UWVector3(-pfHalfWidth, lfY - HorizontalBarHeight * 0.5f, -HorizontalBarDepth * 0.5f),
					new UWVector3(pfHalfWidth, lfY + HorizontalBarHeight * 0.5f, HorizontalBarDepth * 0.5f));
			}

			return lOShape;
		}

		/// <summary>From pfA to pfB by pfT, which is held within 0 to 1.</summary>
		private static float fLerp(float pfA, float pfB, float pfT)
		{
			pfT = pfT < 0f ? 0f : pfT > 1f ? 1f : pfT;

			return pfA + ((pfB - pfA) * pfT);
		}

		/// <summary>A bar's front (at the lower z) and back, striped across its thin side.</summary>
		private static void fAddBar(UWDoorShape pOShape, int piStripes, int piTagBase, UWVector3 pOMin, UWVector3 pOMax)
		{
			bool lbThinX = (pOMax.X - pOMin.X) <= (pOMax.Y - pOMin.Y);

			if (lbThinX)
			{
				fAddStripesAcrossX(pOShape, piStripes, piTagBase, pOMin.X, pOMax.X, pOMin.Y, pOMax.Y, pOMin.Z, false);
				fAddStripesAcrossX(pOShape, piStripes, piTagBase, pOMin.X, pOMax.X, pOMin.Y, pOMax.Y, pOMax.Z, true);
			}
			else
			{
				fAddStripesAcrossY(pOShape, piStripes, piTagBase, pOMin.X, pOMax.X, pOMin.Y, pOMax.Y, pOMin.Z, false);
				fAddStripesAcrossY(pOShape, piStripes, piTagBase, pOMin.X, pOMax.X, pOMin.Y, pOMax.Y, pOMax.Z, true);
			}
		}

		private static void fAddStripesAcrossX(UWDoorShape pOShape, int piStripes, int piTagBase, float pfXMin, float pfXMax, float pfYMin,
			float pfYMax, float pfZ, bool pbBack)
		{
			float[] lfBottomX = new float[piStripes + 1];

			for (int liAt = 0; liAt <= piStripes; liAt++)
				lfBottomX[liAt] = fLerp(pfXMin, pfXMax, (float)liAt / piStripes);

			for (int i = 0; i < piStripes; i++)
			{
				fAddStripe(pOShape, piTagBase + i, pbBack,
					new UWVector3(lfBottomX[i], pfYMin, pfZ), new UWVector3(lfBottomX[i + 1], pfYMin, pfZ),
					new UWVector3(lfBottomX[i + 1], pfYMax, pfZ), new UWVector3(lfBottomX[i], pfYMax, pfZ));
			}
		}

		private static void fAddStripesAcrossY(UWDoorShape pOShape, int piStripes, int piTagBase, float pfXMin, float pfXMax, float pfYMin,
			float pfYMax, float pfZ, bool pbBack)
		{
			// The corners run right edge first, left edge second - the other way round from the stripes across X - so
			// that with the stripes turned by a quarter the triangles keep their winding, and with it the side they face.
			float[] lfRightY = new float[piStripes + 1];

			for (int liAt = 0; liAt <= piStripes; liAt++)
				lfRightY[liAt] = fLerp(pfYMin, pfYMax, (float)liAt / piStripes);

			for (int i = 0; i < piStripes; i++)
			{
				fAddStripe(pOShape, piTagBase + i, pbBack,
					new UWVector3(pfXMax, lfRightY[i], pfZ), new UWVector3(pfXMax, lfRightY[i + 1], pfZ),
					new UWVector3(pfXMin, lfRightY[i + 1], pfZ), new UWVector3(pfXMin, lfRightY[i], pfZ));
			}
		}

		/// <summary>One stripe; the back's corners run the other way round, so both faces look towards the bar's
		/// middle.</summary>
		private static void fAddStripe(UWDoorShape pOShape, int piTag, bool pbBack, UWVector3 pOA, UWVector3 pOB, UWVector3 pOC, UWVector3 pOD)
		{
			if (!pbBack)
				pOShape.AddQuad(pOA, pOB, pOC, pOD, piTag);
			else
				pOShape.AddQuad(pOD, pOC, pOB, pOA, piTag);
		}

		// ------------------------------------------------- The frame

		/// <summary>A frame quad that shows the wall's picture (the faces towards and away from the viewer).</summary>
		public const int FrameTextured = 0;

		/// <summary>A frame quad of one colour: the reveal, the narrow face towards the opening.</summary>
		public const int FrameSolid = 1;

		/// <summary>The post on the side of x below zero: from the opening's edge to the tile's.</summary>
		public static UWDoorShape FrameRight(float pfBottom, float pfTop)
		{
			const float lfDepth = LeafHalfDepth;
			UWDoorShape lOShape = new UWDoorShape();

			lOShape.AddQuad(new UWVector3(-16f, pfBottom, -lfDepth), new UWVector3(-32f, pfBottom, -lfDepth), new UWVector3(-32f, pfTop, -lfDepth),
				new UWVector3(-16f, pfTop, -lfDepth), FrameTextured);
			lOShape.AddQuad(new UWVector3(-32f, pfBottom, lfDepth), new UWVector3(-16f, pfBottom, lfDepth), new UWVector3(-16f, pfTop, lfDepth),
				new UWVector3(-32f, pfTop, lfDepth), FrameTextured);
			lOShape.AddQuad(new UWVector3(-16f, pfBottom, lfDepth), new UWVector3(-16f, pfBottom, -lfDepth), new UWVector3(-16f, pfTop, -lfDepth),
				new UWVector3(-16f, pfTop, lfDepth), FrameSolid);

			return lOShape;
		}

		/// <summary>The post on the side of x above zero.</summary>
		public static UWDoorShape FrameLeft(float pfBottom, float pfTop)
		{
			const float lfDepth = LeafHalfDepth;
			UWDoorShape lOShape = new UWDoorShape();

			lOShape.AddQuad(new UWVector3(32f, pfBottom, -lfDepth), new UWVector3(16f, pfBottom, -lfDepth), new UWVector3(16f, pfTop, -lfDepth),
				new UWVector3(32f, pfTop, -lfDepth), FrameTextured);
			lOShape.AddQuad(new UWVector3(16f, pfBottom, lfDepth), new UWVector3(32f, pfBottom, lfDepth), new UWVector3(32f, pfTop, lfDepth),
				new UWVector3(16f, pfTop, lfDepth), FrameTextured);
			lOShape.AddQuad(new UWVector3(16f, pfBottom, -lfDepth), new UWVector3(16f, pfBottom, lfDepth), new UWVector3(16f, pfTop, lfDepth),
				new UWVector3(16f, pfTop, -lfDepth), FrameSolid);

			return lOShape;
		}

		/// <summary>The lintel: the whole tile's width from the door's top to the ceiling.</summary>
		public static UWDoorShape Lintel(float pfTop, float pfCeiling)
		{
			const float lfDepth = LeafHalfDepth;
			UWDoorShape lOShape = new UWDoorShape();

			lOShape.AddQuad(new UWVector3(32f, pfTop, -lfDepth), new UWVector3(-32f, pfTop, -lfDepth), new UWVector3(-32f, pfCeiling, -lfDepth),
				new UWVector3(32f, pfCeiling, -lfDepth), FrameTextured);
			lOShape.AddQuad(new UWVector3(-32f, pfTop, lfDepth), new UWVector3(32f, pfTop, lfDepth), new UWVector3(32f, pfCeiling, lfDepth),
				new UWVector3(-32f, pfCeiling, lfDepth), FrameTextured);
			lOShape.AddQuad(new UWVector3(-32f, pfTop, -lfDepth), new UWVector3(32f, pfTop, -lfDepth), new UWVector3(32f, pfTop, lfDepth),
				new UWVector3(-32f, pfTop, lfDepth), FrameSolid);

			return lOShape;
		}
	}
}
