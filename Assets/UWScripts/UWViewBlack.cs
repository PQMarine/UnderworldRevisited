using System;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE VIEW'S BLACK, ONCE FOR BOTH GAMES (cleanup plan 2 phase E2 step E10a, 2026-12-12; IUWViewBlack): the move's blink,
/// the night's black and the colour flash on one clock and one set of rules. Until E10a there were two of each - the
/// first game's in UWHudPictures (the blink on a coroutine, the night and the flash on coroutines with the scaled
/// clock's WaitForSeconds, a flash stopping a night and leaving its input hold behind), the second game's in UWSleepUw2
/// (on its loop). Each game gives a surface (IUWViewBlackSurface: where the black is drawn, the palette) and its look
/// (Style); the host steps it once a frame where its black ran before (Step).
///
/// THE ONE CLOCK: every black and flash counts the view's frame time (UWSessionClockFeed.ViewFrameSeconds: the frame's
/// unscaled time, the session trace's fixed one), a frame's step at most MaxStep - a level load's long frame would skip a
/// fade. The first game's night and flash counted the scaled clock until E10a and stood still while the world was held.
/// </summary>
public sealed class UWViewBlack : IUWViewBlack
{
    /// <summary>Where a game draws its black (UWHudPictures for the first game, UWSleepUw2 for the second).</summary>
    public interface IUWViewBlackSurface
    {
        /// <summary>Whether anything can be shown now (the first game's classic frame may not be built yet).</summary>
        bool CanShow { get; }

        /// <summary>The view covered in this colour (its alpha the black's).</summary>
        void Show(Color pOColour);

        void Hide();

        /// <summary>A palette colour (fill_FB's), null without the palettes.</summary>
        Color32? PaletteColour(int piIndex);
    }

    /// <summary>
    /// WHERE THE GAMES' BLACKS PART TODAY (kept from before E10a, candidates of E10 for the user): the first game's night is
    /// a hard black without fades (UWSleepRules' ShowNightBlack, the passing out's two fades long), a move waits for it and
    /// for a flash; the second game's night fades out and in, and a move takes its black (hand test 374). The night's hold
    /// is a modal one in the first game's classic scheme (the pointer shows), an input hold elsewhere.
    /// </summary>
    public struct StyleRow
    {
        /// <summary>The night fades out and in (FadeSeconds each), its time between.</summary>
        public bool NightFades;

        /// <summary>A blink asked for while the night is black takes the night's black (its action at the night's middle,
        /// its end at the night's end); otherwise the night and a flash make a move wait (IsBusy) and refuse a blink.</summary>
        public bool BlinkRidesNight;

        /// <summary>The night holds the input as a modal hold (the pointer shows), asked when the night starts.</summary>
        public Func<bool> NightHoldsModal;
    }

    /// <summary>fadeout3d and fadein3d (UWSleepRules.FadeSeconds): both games' blinks and the second game's night fades.</summary>
    public const float FadeSeconds = UWSleepRules.FadeSeconds;

    /// <summary>A frame's largest step (a level load's long frame would skip the fade out).</summary>
    private const float MaxStep = 1f / 30f;

    /// <summary>The input's hold while a black is up (UWControlScheme.HoldInput or HoldUiModal).</summary>
    private const string Hold = "view black";

    private readonly IUWViewBlackSurface mISurface;

    private readonly StyleRow mOStyle;

    private float mfLeft;

    private float mfTotal;

    /// <summary>The fades of the running black (FadeSeconds, or 0 for a hard black).</summary>
    private float mfFade;

    private bool mbNight;

    private bool mbFullBlackShown;

    private bool mbModalHold;

    private bool mbHeld;

    private Action mOAtBlack;

    private Action mOAtEnd;

    private float mfFlashLeft;

    private Color mOFlashColour;

    /// <summary>Raised when a black or flash starts: the first game's host starts its frame driver unless it runs.</summary>
    public event Action Started;

    public UWViewBlack(IUWViewBlackSurface pISurface, StyleRow pOStyle)
    {
        mISurface = pISurface;
        mOStyle = pOStyle;
    }

    /// <summary>The running game's view black: the second game's on UWSleepUw2, the first game's on UWHudPictures.</summary>
    public static UWViewBlack Current
    {
        get
        {
            if (UWGameRun.IsSecondGameWorld)
                return UWSleepUw2.Current != null ? UWSleepUw2.Current.Black : null;

            return UWScene.GameUi != null ? UWScene.GameUi.Pictures.Black : null;
        }
    }

    /// <summary>A black or a flash runs: the host steps it.</summary>
    public bool IsActive => mfLeft > 0f || mfFlashLeft > 0f;

    public bool IsNight => mbNight && mfLeft > 0f;

    public bool IsBlinking => mOAtBlack != null;

    /// <summary>A blink's action or its end still waits.</summary>
    public bool IsTaken => mOAtBlack != null || mOAtEnd != null;

    public bool IsBusy => IsTaken || (!mOStyle.BlinkRidesNight && IsActive);

    public float Alpha => mfLeft > 0f ? fBlackAlpha() : 0f;

    public bool Blink(Action pfAtBlack, Action pfAtEnd)
    {
        if (pfAtBlack == null || IsTaken || mISurface == null || !mISurface.CanShow)
            return false;

        if (IsNight && mOStyle.BlinkRidesNight)
        {
            mOAtBlack = pfAtBlack;
            mOAtEnd = pfAtEnd;

            return true;
        }

        // A black runs that the blink does not ride; the first game's flash refuses it as well (until E10a its window
        // black and flash were one picture), the second game's flash lies over the blink.
        if (mfLeft > 0f || (!mOStyle.BlinkRidesNight && mfFlashLeft > 0f))
            return false;

        mOAtBlack = pfAtBlack;
        mOAtEnd = pfAtEnd;
        fStart(0f, FadeSeconds, false);

        return true;
    }

    /// <summary>A night of 0 seconds is its fades alone where the night fades (the second game's passing out).</summary>
    public void Night(float pfSeconds)
    {
        float lfFade = mOStyle.NightFades ? FadeSeconds : 0f;

        if (pfSeconds < 0f || pfSeconds + (2f * lfFade) <= 0f || mISurface == null || !mISurface.CanShow)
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
        Color32? lOColour = mISurface != null && pfSeconds > 0f && mISurface.CanShow ? mISurface.PaletteColour(piPaletteIndex) : null;

        if (lOColour == null)
            return;

        mOFlashColour = new Color32(lOColour.Value.r, lOColour.Value.g, lOColour.Value.b, 255);
        mfFlashLeft = pfSeconds;
        fDraw();
        Started?.Invoke();
    }

    /// <summary>The frame's step, where the game's black ran before E10a (the second game's sleep loop, the first game's
    /// coroutine): the fades, the blink's action after one frame fully black, the end.</summary>
    public void Step()
    {
        float lfFrame = UWSessionClockFeed.ViewFrameSeconds;

        if (mfFlashLeft > 0f)
            mfFlashLeft -= lfFrame;

        if (mfLeft > 0f)
        {
            mfLeft -= Mathf.Min(lfFrame, MaxStep);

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
                    Debug.LogException(lOError);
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
            UWGameClock.Hold(UWGameClock.NightHold);

        fHoldInput(pbNight && mOStyle.NightHoldsModal != null && mOStyle.NightHoldsModal());
        fDraw();
        Started?.Invoke();
    }

    private void fEnd()
    {
        mfLeft = 0f;
        mbNight = false;
        UWGameClock.Release(UWGameClock.NightHold);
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

        return Mathf.Clamp01(Mathf.Min(mfLeft, mfTotal - mfLeft) / mfFade);
    }

    /// <summary>The surface: the flash over all while it runs, else the black, else nothing.</summary>
    private void fDraw()
    {
        if (mISurface == null)
            return;

        if (mfFlashLeft > 0f)
            mISurface.Show(mOFlashColour);
        else if (mfLeft > 0f)
            mISurface.Show(new Color(0f, 0f, 0f, fBlackAlpha()));
        else
            mISurface.Hide();
    }

    private void fHoldInput(bool pbModal)
    {
        UWControlScheme lOScheme = UWControlScheme.Shared;

        fReleaseInput();

        if (lOScheme == null)
            return;

        mbModalHold = pbModal;
        mbHeld = true;

        if (pbModal)
            lOScheme.HoldUiModal(Hold);
        else
            lOScheme.HoldInput(Hold);
    }

    private void fReleaseInput()
    {
        UWControlScheme lOScheme = UWControlScheme.Shared;

        if (!mbHeld)
            return;

        mbHeld = false;

        if (lOScheme == null)
            return;

        if (mbModalHold)
            lOScheme.ReleaseUiModal(Hold);
        else
            lOScheme.ReleaseInput(Hold);
    }

    /// <summary>The host goes (its scene ends): the black ends without drawing, its input hold is let go, a blink's action
    /// is dropped and its end runs (the travel lets its hold and its fade go), as the second game's black ended before.</summary>
    public void Drop()
    {
        mfFlashLeft = 0f;
        mfLeft = 0f;
        mbNight = false;
        UWGameClock.Release(UWGameClock.NightHold);
        mOAtBlack = null;
        mbFullBlackShown = false;
        fReleaseInput();

        Action lOAtEnd = mOAtEnd;

        mOAtEnd = null;
        lOAtEnd?.Invoke();
    }
}
