using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHERE THE VIEW'S BLACK IS DRAWN (cleanup plan 2, phase G step G-f3a, 2026-12-18): the picture of the session's black -
	/// the black's level or the flash's palette colour over the view, the input's hold while a black is up. The Unity side's
	/// is UWViewBlack over the running game's surface (the first game's window, the second game's view canvas); without one
	/// (a run without pictures) the black counts its time alone.
	/// </summary>
	public interface IUWBlackPresentation
	{
		/// <summary>Whether anything can be shown now (the first game's classic frame may not be built yet): a blink is
		/// refused and a night and a flash are skipped while not, as before G-f3a.</summary>
		bool CanShow { get; }

		/// <summary>Whether this palette colour can be shown (fill_FB's; false without the palettes).</summary>
		bool CanFlash(int piPaletteIndex);

		/// <summary>The view as the black stands: the flash's palette colour over all while it runs (-1: none), else the black
		/// at this level while one is up, else nothing over the view.</summary>
		void Draw(bool pbBlackUp, float pfBlackAlpha, int piFlashPalette);

		/// <summary>The input is held while a black is up; pbNight: the night's (the first game's classic scheme holds it as a
		/// modal hold, the pointer shows).</summary>
		void HoldInput(bool pbNight);

		void ReleaseInput();
	}

	/// <summary>
	/// THE VIEW'S BLACK IS THE SESSION'S (cleanup plan 2, phase G step G-f3a, D144 (a), 2026-12-18; UWViewBlack in Unity from
	/// E10a until then, one class for both games): the move's blink with its action after one frame shown fully black and its
	/// action at the end, the night's black with the clock held (E10f D53), the colour flash - the timer and the waiting
	/// actions are rules (a move, the night's next step), the picture draws the level (IUWBlackPresentation). Stepped once a
	/// frame at its own stage of the tick (UWTickStage.Black, D146 (a): where the second game's sleep loop stepped it; the
	/// first game's ran on a coroutine after the frame), run with or without a picture.
	///
	/// THE ONE CLOCK: every black and flash counts the view's frame time (the frame input's real seconds: the frame's unscaled
	/// time, the session trace's fixed one), a frame's step at most MaxStep - a level load's long frame would skip a fade.
	///
	/// WHERE THE GAMES' BLACKS PART (IUWTravelVariant.NightFades, BlinkRidesNight, kept from before E10a): the first game's
	/// night is a hard black without fades, a move waits for it and for a flash; the second game's night fades out and in, and
	/// a move takes its black (hand test 374).
	/// </summary>
	public sealed class UWSessionBlack : IUWViewBlack
	{
		/// <summary>fadeout3d and fadein3d (UWSleepRules.FadeSeconds): both games' blinks and the second game's night fades.</summary>
		public const float FadeSeconds = UWSleepRules.FadeSeconds;

		/// <summary>A frame's largest step (a level load's long frame would skip the fade out).</summary>
		public const float MaxStep = 1f / 30f;

		private readonly UWGameSession mOSession;

		private float mfLeft;
		private float mfTotal;
		private float mfFade;
		private bool mbNight;
		private bool mbFullBlackShown;
		private bool mbHeld;
		private Action mOAtBlack;
		private Action mOAtEnd;
		private float mfFlashLeft;
		private int miFlashPalette = -1;

		public UWSessionBlack(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>The picture: the program's (UWProgramRun.BlackPresentation), null without pictures.</summary>
		private static IUWBlackPresentation fPresentation => UWProgramRun.Current.BlackPresentation;

		private static bool fCanShow => fPresentation == null || fPresentation.CanShow;

		private IUWTravelVariant fStyle => mOSession.Game.Travel;

		/// <summary>A black or a flash runs.</summary>
		public bool IsActive => mfLeft > 0f || mfFlashLeft > 0f;

		public bool IsNight => mbNight && mfLeft > 0f;

		public bool IsBlinking => mOAtBlack != null;

		/// <summary>A blink's action or end waits.</summary>
		public bool IsTaken => mOAtBlack != null || mOAtEnd != null;

		public bool IsBusy => IsTaken || (!fStyle.BlinkRidesNight && IsActive);

		public float Alpha => mfLeft > 0f ? fBlackAlpha() : 0f;

		/// <summary>The flash's palette colour while it runs, else -1.</summary>
		public int FlashPalette => mfFlashLeft > 0f ? miFlashPalette : -1;

		public bool Blink(Action pfAtBlack, Action pfAtEnd)
		{
			if (pfAtBlack == null || IsTaken || !fCanShow)
				return false;

			if (IsNight && fStyle.BlinkRidesNight)
			{
				mOAtBlack = pfAtBlack;
				mOAtEnd = pfAtEnd;

				return true;
			}

			// A black runs that the blink does not ride; the first game's flash refuses it as well (until E10a its window
			// black and flash were one picture), the second game's flash lies over the blink.
			if (mfLeft > 0f || (!fStyle.BlinkRidesNight && mfFlashLeft > 0f))
				return false;

			mOAtBlack = pfAtBlack;
			mOAtEnd = pfAtEnd;
			fStart(0f, FadeSeconds, false);

			return true;
		}

		/// <summary>A night of 0 seconds is its fades alone where the night fades (the second game's passing out).</summary>
		public void Night(float pfSeconds)
		{
			float lfFade = fStyle.NightFades ? FadeSeconds : 0f;

			if (pfSeconds < 0f || pfSeconds + (2f * lfFade) <= 0f || !fCanShow)
				return;

			fStart(pfSeconds, lfFade, true);
		}

		public void EndNight()
		{
			if (mfLeft > 0f)
				fEnd();
		}

		public void Flash(int piPaletteIndex, float pfSeconds)
		{
			IUWBlackPresentation lIPresentation = fPresentation;

			if (pfSeconds <= 0f || (lIPresentation != null && (!lIPresentation.CanShow || !lIPresentation.CanFlash(piPaletteIndex))))
				return;

			miFlashPalette = piPaletteIndex;
			mfFlashLeft = pfSeconds;
			fDraw();
		}

		/// <summary>The frame's step (UWTickStage.Black) on the frame's real seconds: the fades, the blink's action after one
		/// frame fully black, the end. Nothing while no black or flash runs.</summary>
		public void Step(double pdFrameSeconds)
		{
			if (!IsActive)
				return;

			float lfFrame = (float)pdFrameSeconds;

			if (mfFlashLeft > 0f)
				mfFlashLeft -= lfFrame;

			if (mfLeft > 0f)
			{
				mfLeft -= Math.Min(lfFrame, MaxStep);

				// A blink's action at the black's middle, the full black - ONE FRAME SHOWN FULLY BLACK FIRST (per user
				// 2026-11-17: at a level change the old picture still showed through the black while the new level loaded).
				if (mOAtBlack != null && mfLeft <= mfTotal * 0.5f)
				{
					if (!mbFullBlackShown)
					{
						mbFullBlackShown = true;
						mfLeft = mfTotal * 0.5f;
						fDraw();

						return;
					}

					Action lOAction = mOAtBlack;

					mOAtBlack = null;
					mbFullBlackShown = false;

					try
					{
						lOAction();
					}
					catch (Exception lOError)
					{
						UWLog.Error("[Black] The action at full black failed: " + lOError);
					}
				}

				if (mfLeft <= 0f)
				{
					fEnd();

					return;
				}
			}

			fDraw();
		}

		/// <summary>The scene goes: the black ends without drawing, its input hold is let go, a blink's action is dropped and
		/// its end runs (the travel lets its hold and its fade go).</summary>
		public void Drop()
		{
			mfFlashLeft = 0f;
			mfLeft = 0f;
			mbNight = false;
			UWClockHolds.Release(UWClockHolds.NightHold);
			mOAtBlack = null;
			mbFullBlackShown = false;
			fReleaseInput();

			Action lOAtEnd = mOAtEnd;

			mOAtEnd = null;
			lOAtEnd?.Invoke();
		}

		/// <summary>A black of pfSeconds between two fades of pfFade (a blink's middle is its one frame of full black).</summary>
		private void fStart(float pfSeconds, float pfFade, bool pbNight)
		{
			mfFade = pfFade;
			mfTotal = pfSeconds + (2f * pfFade);
			mfLeft = mfTotal;
			mbNight = pbNight;
			mbFullBlackShown = false;

			// The world stands in the night's black (E10f D53).
			if (pbNight)
				UWClockHolds.Hold(UWClockHolds.NightHold);

			fHoldInput(pbNight);
			fDraw();
		}

		private void fEnd()
		{
			mfLeft = 0f;
			mbNight = false;
			UWClockHolds.Release(UWClockHolds.NightHold);
			mOAtBlack = null;
			mbFullBlackShown = false;
			fReleaseInput();
			fDraw();

			Action lOAtEnd = mOAtEnd;

			mOAtEnd = null;
			lOAtEnd?.Invoke();
		}

		/// <summary>In and out at both ends of the black; a hard black (no fades) full throughout.</summary>
		private float fBlackAlpha()
		{
			if (mbFullBlackShown || mfFade <= 0f)
				return 1f;

			float lfAlpha = Math.Min(mfLeft, mfTotal - mfLeft) / mfFade;

			return lfAlpha < 0f ? 0f : lfAlpha > 1f ? 1f : lfAlpha;
		}

		private void fDraw()
		{
			fPresentation?.Draw(mfLeft > 0f, Alpha, FlashPalette);
		}

		private void fHoldInput(bool pbNight)
		{
			fReleaseInput();

			if (fPresentation == null)
				return;

			mbHeld = true;
			fPresentation.HoldInput(pbNight);
		}

		private void fReleaseInput()
		{
			if (!mbHeld)
				return;

			mbHeld = false;
			fPresentation?.ReleaseInput();
		}
	}
}
