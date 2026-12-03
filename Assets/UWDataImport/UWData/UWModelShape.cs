using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SHAPE OF A 3D MODEL AS A MESH TAKES IT: every face with corners of its own (pictures and colours differ per
	/// face, so no corner is shared), its triangles, and the box around all of it. In the mesh's space: x and z on the
	/// ground, y up, in world units, around the object's place (UWDrawnPlace.Model); the object's heading turns it.
	///
	/// Engine-free since cleanup plan 2, phase D2 step W12d (2026-12-02; until then inside UWObjectSpawner.fSpawn3DModel
	/// on the engine's vectors): the engine side lays the pictures, colours and materials on face by face and makes the
	/// mesh, and the core can meet these triangles and this box (the picker, W10e). The meshes of every model object of
	/// both games were compared with the old code's in the running game before it went (smoke step 'model meshes': the
	/// 358 of the first game and the 1010 of the second, equal value by value), and the shapes are pinned since
	/// (self-check group ModelShape). The same step showed that Centre, Size and Bottom with UWModelBody.Box give every
	/// one of those objects the box its engine collider has, without any mesh.
	///
	/// ONE THING STAYS THE ENGINE SIDE'S: a pictured side that reaches the ceiling (the pillar) is CUT into pieces of one
	/// repeat of its picture there, because an atlas picture cannot wrap (UWObjectSpawner.fAddRepeatedSide). The pieces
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
		/// The shape of a model. pfLocalCeiling is the ceiling's height above the object's place: the corners a model
		/// marks as reaching the ceiling (node 008C: the pillar) stand there, because which ceiling that is depends on
		/// where the object stands - without it such a model would have no height.
		///
		/// The model's X, Y, Z (height) become the mesh's x, z, y: the model bytecode keeps Z as the height (UW.EXE's
		/// model interpreter). The corners are the layered ones (UW3DModelLayering.FaceCorners: the faces of one
		/// back-face test laid on its plane, the later a hair above the earlier, as the original paints in program
		/// order).
		/// </summary>
		public static UWModelShape Build(UW3DModel pOModel, float pfLocalCeiling)
		{
			UWModelShape lOShape = new UWModelShape();
			List<UWVector3[]> lOLayered = UW3DModelLayering.FaceCorners(pOModel);
			List<UWVector3?> lOFronts = UW3DModelLayering.FaceFronts(pOModel);

			for (int liFace = 0; liFace < pOModel.Faces.Count; liFace++)
			{
				UW3DModelFace lOFace = pOModel.Faces[liFace];
				int liBase = lOShape.Positions.Count;
				int liCount = lOFace.VertexIndices.Count;

				for (int i = 0; i < liCount; i++)
				{
					UWVector3 lV = lOLayered[liFace][i];
					float lfY = pOModel.CeilingVertexIndices.Contains(lOFace.VertexIndices[i]) ? pfLocalCeiling : lV.Z * ModelScale;

					lOShape.Positions.Add(new UWVector3(lV.X * ModelScale, lfY, lV.Y * ModelScale));
				}

				// The side the face is seen from, in the mesh's axes.
				UWVector3? lOFrontAt = lOFronts[liFace];
				UWVector3? lOFront = lOFrontAt.HasValue
					? new UWVector3(lOFrontAt.Value.X, lOFrontAt.Value.Z, lOFrontAt.Value.Y)
					: (UWVector3?)null;
				List<int> lOTriangles = new List<int>();

				if (liCount <= 4)
				{
					// For three and four corners the plain fan (0,1,2 then 0,2,3).
					for (int i = 1; i + 1 < liCount; i++)
						fAddTriangle(lOTriangles, lOShape.Positions, liBase, 0, i, i + 1, lOFront);
				}
				else
				{
					// From five corners on a fan is no longer enough: the ankh's outline turns inwards where the crossbar
					// meets the stem, and a fan from corner 0 would fill such notches.
					List<int> lOEars = fTriangulatePolygon(lOShape.Positions, liBase, liCount);

					for (int i = 0; i + 2 < lOEars.Count; i += 3)
						fAddTriangle(lOTriangles, lOShape.Positions, liBase, lOEars[i], lOEars[i + 1], lOEars[i + 2], lOFront);
				}

				lOShape.FaceStart.Add(liBase);
				lOShape.FaceCornerCount.Add(liCount);
				lOShape.FaceTriangles.Add(lOTriangles.ToArray());
				lOShape.FaceOneSided.Add(lOFront.HasValue);
			}

			if (lOShape.Positions.Count > 0)
			{
				UWVector3 lOMin = lOShape.Positions[0];
				UWVector3 lOMax = lOShape.Positions[0];

				for (int i = 1; i < lOShape.Positions.Count; i++)
				{
					UWVector3 lOAt = lOShape.Positions[i];

					lOMin = new UWVector3(lOAt.X < lOMin.X ? lOAt.X : lOMin.X, lOAt.Y < lOMin.Y ? lOAt.Y : lOMin.Y, lOAt.Z < lOMin.Z ? lOAt.Z : lOMin.Z);
					lOMax = new UWVector3(lOAt.X > lOMax.X ? lOAt.X : lOMax.X, lOAt.Y > lOMax.Y ? lOAt.Y : lOMax.Y, lOAt.Z > lOMax.Z ? lOAt.Z : lOMax.Z);
				}

				lOShape.Min = lOMin;
				lOShape.Max = lOMax;
			}

			return lOShape;
		}

		/// <summary>A face's triangle as corner numbers within the face, wound so that its front faces pOFront when given
		/// (the engine's front: the side the cross of b - a and c - a points to); in the order given otherwise.</summary>
		private static void fAddTriangle(List<int> pOTriangles, List<UWVector3> pOVerts, int piBase, int piA, int piB, int piC, UWVector3? pOFront)
		{
			if (pOFront.HasValue
				&& UWVector3.Dot(UWVector3.Cross(pOVerts[piBase + piB] - pOVerts[piBase + piA], pOVerts[piBase + piC] - pOVerts[piBase + piA]),
					pOFront.Value) < 0f)
			{
				int liSwap = piB;

				piB = piC;
				piC = liSwap;
			}

			pOTriangles.Add(piA);
			pOTriangles.Add(piB);
			pOTriangles.Add(piC);
		}

		/// <summary>
		/// Ear clipping for a face that need not be convex (the ankh's outline: at the armpits between crossbar and stem
		/// the edge turns inwards). The corners are laid onto the face's own plane, then cut in two dimensions. Gives
		/// corner numbers within the face, three a triangle, in the fan's order (previous, this, next).
		///
		/// THE PLANE'S AXES ARE BROUGHT TO LENGTH ONE, WITH A SQUARE ROOT, exactly as the engine side did it until this
		/// step: every decision below is the sign of an area, and many faces have corners ON ONE LINE (the corners that
		/// close a T-junction, UW3DModelLayering.CloseTJunctions), where that area is zero but for the rounding - so which
		/// ear is cut first hangs on the last bit, and axes of another length cut the chest's faces along other diagonals
		/// (found by the comparison with the old meshes, 2026-12-02). A square root is rounded the same on every machine
		/// (IEEE 754), so the result is still the same everywhere; it is one entry of the determinism lint's list.
		/// </summary>
		private static List<int> fTriangulatePolygon(List<UWVector3> pOVerts, int piBase, int piCount)
		{
			List<int> lOResult = new List<int>();

			// The face's normal by Newell's method - sound for corners slightly off one plane too.
			UWVector3 lONormal = new UWVector3(0f, 0f, 0f);

			for (int i = 0; i < piCount; i++)
			{
				UWVector3 lOCurrent = pOVerts[piBase + i];
				UWVector3 lONext = pOVerts[piBase + ((i + 1) % piCount)];

				lONormal.X += (lOCurrent.Y - lONext.Y) * (lOCurrent.Z + lONext.Z);
				lONormal.Y += (lOCurrent.Z - lONext.Z) * (lOCurrent.X + lONext.X);
				lONormal.Z += (lOCurrent.X - lONext.X) * (lOCurrent.Y + lONext.Y);
			}

			// No area at all (the corners on one line): any plane will do.
			if (lONormal.SqrMagnitude < 1e-8f)
				lONormal = new UWVector3(0f, 1f, 0f);

			lONormal = fNormalized(lONormal);

			// The first axis across the normal and up, or across the normal and x where the normal itself is nearly up.
			bool lbNearlyUp = !((lONormal.Y < 0f ? -lONormal.Y : lONormal.Y) < 0.9f);
			UWVector3 lOTangent = lbNearlyUp ? new UWVector3(1f, 0f, 0f) : new UWVector3(0f, 1f, 0f);
			UWVector3 lOU = fNormalized(UWVector3.Cross(lONormal, lOTangent));
			UWVector3 lOV = UWVector3.Cross(lONormal, lOU);

			UWVector3 lOOrigin = pOVerts[piBase];
			float[] lfX = new float[piCount];
			float[] lfY = new float[piCount];

			for (int i = 0; i < piCount; i++)
			{
				UWVector3 lORel = pOVerts[piBase + i] - lOOrigin;

				lfX[i] = UWVector3.Dot(lORel, lOU);
				lfY[i] = UWVector3.Dot(lORel, lOV);
			}

			// Ear clipping wants one sense of rotation: found by the shoelace sum, not assumed, and turned if needed.
			float lfArea = 0f;

			for (int i = 0; i < piCount; i++)
			{
				int liNext = (i + 1) % piCount;

				lfArea += (lfX[i] * lfY[liNext]) - (lfX[liNext] * lfY[i]);
			}

			List<int> lOIndices = new List<int>(piCount);

			for (int i = 0; i < piCount; i++)
				lOIndices.Add(i);

			if (lfArea < 0f)
				lOIndices.Reverse();

			// A net against endless loops on corners without area.
			int liGuard = (piCount * piCount) + 8;

			while (lOIndices.Count > 3 && liGuard-- > 0)
			{
				bool lbClipped = false;

				for (int i = 0; i < lOIndices.Count; i++)
				{
					int liPrev = lOIndices[(i - 1 + lOIndices.Count) % lOIndices.Count];
					int liCurr = lOIndices[i];
					int liNext = lOIndices[(i + 1) % lOIndices.Count];

					// An ear's corner turns the polygon's own way; one that turns the other way is a notch.
					float lfCross = ((lfX[liCurr] - lfX[liPrev]) * (lfY[liNext] - lfY[liPrev])) - ((lfY[liCurr] - lfY[liPrev]) * (lfX[liNext] - lfX[liPrev]));

					if (lfCross <= 0f)
						continue;

					bool lbAnyInside = false;

					for (int j = 0; j < lOIndices.Count; j++)
					{
						int liTest = lOIndices[j];

						if (liTest == liPrev || liTest == liCurr || liTest == liNext)
							continue;

						if (fPointInTriangle(lfX, lfY, liTest, liPrev, liCurr, liNext))
						{
							lbAnyInside = true;
							break;
						}
					}

					if (lbAnyInside)
						continue;

					lOResult.Add(liPrev);
					lOResult.Add(liCurr);
					lOResult.Add(liNext);

					lOIndices.RemoveAt(i);
					lbClipped = true;
					break;
				}

				// Corners without area: rather fewer triangles than an endless loop.
				if (!lbClipped)
					break;
			}

			if (lOIndices.Count == 3)
			{
				lOResult.Add(lOIndices[0]);
				lOResult.Add(lOIndices[1]);
				lOResult.Add(lOIndices[2]);
			}

			return lOResult;
		}

		/// <summary>The vector at length one, as the engine brings one there (its length as a float of the root of the
		/// squares' sum; a vector of no length stays none).</summary>
		private static UWVector3 fNormalized(UWVector3 pOVector)
		{
			float lfLength = (float)System.Math.Sqrt((pOVector.X * pOVector.X) + (pOVector.Y * pOVector.Y) + (pOVector.Z * pOVector.Z));

			return lfLength > 1E-05f ? pOVector / lfLength : new UWVector3(0f, 0f, 0f);
		}

		private static bool fPointInTriangle(float[] pfX, float[] pfY, int piP, int piA, int piB, int piC)
		{
			float lfD1 = fSign(pfX, pfY, piP, piA, piB);
			float lfD2 = fSign(pfX, pfY, piP, piB, piC);
			float lfD3 = fSign(pfX, pfY, piP, piC, piA);

			bool lbHasNeg = lfD1 < 0f || lfD2 < 0f || lfD3 < 0f;
			bool lbHasPos = lfD1 > 0f || lfD2 > 0f || lfD3 > 0f;

			return !(lbHasNeg && lbHasPos);
		}

		private static float fSign(float[] pfX, float[] pfY, int pi1, int pi2, int pi3)
		{
			return ((pfX[pi1] - pfX[pi3]) * (pfY[pi2] - pfY[pi3])) - ((pfX[pi2] - pfX[pi3]) * (pfY[pi1] - pfY[pi3]));
		}
	}

	/// <summary>
	/// THE BODY OF A 3D MODEL: the box that stands in the way and that a click meets. Engine-free since cleanup plan 2,
	/// phase D2 step W12d (2026-12-02; until then the arithmetic in UWObjectSpawner.fSpawn3DModel).
	/// </summary>
	public static class UWModelBody
	{
		/// <summary>
		/// The box of a model from the box around its mesh (its middle, its size and its lowest height), in the mesh's
		/// space.
		///
		/// AT LEAST AS TALL AS COMOBJ.DAT SAYS (pbTable with piTableHeight in zpos steps): the original collides with an
		/// object's height from that table, not with its picture; the boulder's model is lower than its height of 15.
		/// With the table height one gets onto a boulder on flat ground from standing and from a run, as in the original
		/// (per user, 2026-09-24). AND AT LEAST AS WIDE AS ITS RADIUS (piTableRadius in eighths of a tile): the
		/// original's object is a circle of that many eighths. A boulder (3, 48 units across) closes a corridor of 64 -
		/// in the original one cannot pass it without jumping on (per user, 2026-09-24).
		///
		/// A MODEL ONE WALKS OVER (pbNoCollision: COMOBJ height 0 or not solid - among the models the ammunition) gets a
		/// LARGER BOX TO BE CLICKED: the arrow's model measures only 25 by 6 by 6 units, lying on the floor a very
		/// narrow target from the eye forty units above (per user 2026-09-07, the arrows of level 2, 9/44). It gets what
		/// it had as a flat picture: at least its picture's width on the ground and its picture's height, standing on
		/// the object's place.
		/// </summary>
		public static void Box(UWVector3 pOBoundsCentre, UWVector3 pOBoundsSize, float pfBoundsBottom, bool pbNoCollision, bool pbTable,
			int piTableHeight, int piTableRadius, int piPictureWidth, int piPictureHeight, out UWVector3 pOCentre, out UWVector3 pOSize)
		{
			pOCentre = pOBoundsCentre;
			pOSize = pOBoundsSize;

			if (!pbNoCollision && pbTable)
			{
				float lfTableHeight = piTableHeight * UWWorldScale.ZPosStep;
				float lfTableWidth = piTableRadius * 2f * UWWorldScale.SubTileStep;

				if (lfTableWidth > pOSize.X || lfTableWidth > pOSize.Z)
					pOSize = new UWVector3(pOSize.X > lfTableWidth ? pOSize.X : lfTableWidth, pOSize.Y, pOSize.Z > lfTableWidth ? pOSize.Z : lfTableWidth);

				if (lfTableHeight > pOSize.Y)
				{
					pOSize = new UWVector3(pOSize.X, lfTableHeight, pOSize.Z);
					pOCentre = new UWVector3(pOCentre.X, pfBoundsBottom + (lfTableHeight * 0.5f), pOCentre.Z);
				}
			}

			if (pbNoCollision)
			{
				UWVector3 lOPickSize = new UWVector3(pOSize.X > piPictureWidth ? pOSize.X : piPictureWidth,
					pOSize.Y > piPictureHeight ? pOSize.Y : piPictureHeight, pOSize.Z > piPictureWidth ? pOSize.Z : piPictureWidth);

				pOCentre = new UWVector3(pOCentre.X, lOPickSize.Y * 0.5f, pOCentre.Z);
				pOSize = lOPickSize;
			}
		}
	}
}
