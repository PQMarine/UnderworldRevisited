using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE LAYOUT EDITOR'S RULES, engine-free (cleanup plan 2 step F-i, 2026-12-15, D75 (a); until then private in
	/// UWModernLayoutEditor, which now only draws and hands the screen and the parts in): where a dragged part snaps,
	/// what percent the size handle gives, how wide the stone shelf's dragged edge makes it, and the wheel's percent step.
	///
	///   - NEAREST: of the part's own points against the lines, the nearest within SnapDistance, strictly closer, so
	///     the first of equals wins (the own points in order, the lines in order) - the shift and the line as the guide,
	///     -1 for none;
	///   - SNAP: per axis the part's edges and centre against the screen's margins (four original pixels at the UI
	///     size) and middle, then the other parts' edges and centres in the order given;
	///   - THE SIZE HANDLE: the percent at the drag's start times the width's factor (floored at 0.1), rounded to whole
	///     5 % halfway to even (UWRounding.HalfToEven, Unity's Mathf.RoundToInt); UWHudLayout clamps it to 50..200;
	///   - THE STONE SHELF'S EDGE: the other edge stays, the dragged edge (snapped to the screen's sides, margins and
	///     middle and the other parts' edges and centres) gives the width in the shelf's own pixels, held to
	///     minimum..maximum; the width rounds to whole shelf pixels, so the edge can end one screen pixel past the
	///     screen (as before the move).
	///
	/// Floats throughout as the editor computed them. Held against Tools/UWSelfCheck/Pins/layout-edit.txt (group
	/// LayoutEdit), pins written in step F2-0 from the editor's code before this class existed.
	/// </summary>
	public static class UWLayoutEditRules
	{
		/// <summary>How near a line must be to snap to it, in screen pixels.</summary>
		public const float SnapDistance = 10f;

		/// <summary>The size handle's step in percent.</summary>
		public const int SizeStepPercent = 5;

		/// <summary>The wheel's and the inspector's step of a part's size in percent.</summary>
		public const int PercentStep = 10;

		/// <summary>The size handle's factor never goes below this.</summary>
		public const float MinSizeFactor = 0.1f;

		/// <summary>The screen's margin for snapping: four original pixels at the UI size.</summary>
		public static float Margin(float pfPixelScale)
		{
			return 4f * pfPixelScale;
		}

		/// <summary>The nearest of the own points to the lines within SnapDistance: the shift to it, and the line as
		/// pfGuide (-1 for none, shift 0).</summary>
		public static float Nearest(IReadOnlyList<float> pfOwn, IReadOnlyList<float> pOLines, out float pfGuide)
		{
			float lfBest = SnapDistance;
			float lfShift = 0f;

			pfGuide = -1f;

			for (int liOwn = 0; liOwn < pfOwn.Count; liOwn++)
			{
				float lfOwn = pfOwn[liOwn];

				for (int liLine = 0; liLine < pOLines.Count; liLine++)
				{
					float lfLine = pOLines[liLine];
					float lfDistance = Math.Abs(lfLine - lfOwn);

					if (lfDistance < lfBest)
					{
						lfBest = lfDistance;
						lfShift = lfLine - lfOwn;
						pfGuide = lfLine;
					}
				}
			}

			return lfShift;
		}

		/// <summary>The dragged part snapped per axis to the screen's margins and middle and to the other parts' edges
		/// and centres (pOOthers in their order, the dragged part not among them); the guides -1 where nothing was near.</summary>
		public static UWRect Snap(UWRect pORect, float pfScreenWidth, float pfScreenHeight, float pfPixelScale,
			IReadOnlyList<UWRect> pOOthers, out float pfGuideX, out float pfGuideY)
		{
			float lfMargin = Margin(pfPixelScale);
			List<float> lOLinesX = new List<float> { lfMargin, pfScreenWidth * 0.5f, pfScreenWidth - lfMargin };
			List<float> lOLinesY = new List<float> { lfMargin, pfScreenHeight * 0.5f, pfScreenHeight - lfMargin };

			for (int liAt = 0; liAt < pOOthers.Count; liAt++)
			{
				UWRect lOOther = pOOthers[liAt];

				lOLinesX.Add(lOOther.XMin);
				lOLinesX.Add(lOOther.CenterX);
				lOLinesX.Add(lOOther.XMax);
				lOLinesY.Add(lOOther.YMin);
				lOLinesY.Add(lOOther.CenterY);
				lOLinesY.Add(lOOther.YMax);
			}

			float lfShiftX = Nearest(new[] { pORect.XMin, pORect.CenterX, pORect.XMax }, lOLinesX, out pfGuideX);
			float lfShiftY = Nearest(new[] { pORect.YMin, pORect.CenterY, pORect.YMax }, lOLinesY, out pfGuideY);

			return new UWRect(pORect.X + lfShiftX, pORect.Y + lfShiftY, pORect.Width, pORect.Height);
		}

		/// <summary>The size handle dragged by pfDeltaX from a part piStartPercent large and pfStartWidth wide: the new
		/// percent in whole steps of SizeStepPercent, not yet clamped (UWHudLayout.SetPercent clamps).</summary>
		public static int SizePercent(int piStartPercent, float pfStartWidth, float pfDeltaX)
		{
			float lfFactor = Math.Max(MinSizeFactor, (pfStartWidth + pfDeltaX) / Math.Max(1f, pfStartWidth));

			return UWRounding.HalfToEven(piStartPercent * lfFactor / SizeStepPercent) * SizeStepPercent;
		}

		/// <summary>The stone shelf's edge dragged by pfDeltaX (piSide 1 the right edge, -1 the left): the rect with the
		/// other edge kept, the width in shelf pixels as piWidth (piMinWidth..piMaxWidth) and, with pbSnap, the line the
		/// edge snapped to as pfGuide (-1 for none). The lines are the screen's sides, margins and middle and the other
		/// parts' edges and centres in the order given.</summary>
		public static UWRect Widen(UWRect pODragRect, int piSide, float pfDeltaX, bool pbSnap, float pfScreenWidth,
			float pfPixelScale, IReadOnlyList<UWRect> pOOthers, float pfShelfPixel, int piMinWidth, int piMaxWidth,
			out int piWidth, out float pfGuide)
		{
			float lfEdge = (piSide > 0 ? pODragRect.XMax : pODragRect.XMin) + pfDeltaX;

			pfGuide = -1f;

			if (pbSnap)
			{
				float lfMargin = Margin(pfPixelScale);
				List<float> lOLines = new List<float>
				{
					0f, lfMargin, pfScreenWidth * 0.5f, pfScreenWidth - lfMargin, pfScreenWidth
				};

				for (int liAt = 0; liAt < pOOthers.Count; liAt++)
				{
					UWRect lOOther = pOOthers[liAt];

					lOLines.Add(lOOther.XMin);
					lOLines.Add(lOOther.CenterX);
					lOLines.Add(lOOther.XMax);
				}

				lfEdge += Nearest(new[] { lfEdge }, lOLines, out pfGuide);
			}

			float lfPixels = piSide > 0 ? lfEdge - pODragRect.XMin : pODragRect.XMax - lfEdge;

			piWidth = UWMath.Clamp(UWRounding.HalfToEven(lfPixels / Math.Max(0.01f, pfShelfPixel)), piMinWidth, piMaxWidth);

			float lfWidth = piWidth * pfShelfPixel;

			return new UWRect(piSide > 0 ? pODragRect.XMin : pODragRect.XMax - lfWidth, pODragRect.Y, lfWidth, pODragRect.Height);
		}
	}
}
