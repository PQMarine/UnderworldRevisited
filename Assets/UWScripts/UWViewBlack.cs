using System;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE PICTURE OF THE VIEW'S BLACK (cleanup plan 2 phase G step G-f3a, 2026-12-18; IUWBlackPresentation): the session's
/// black (UWSessionBlack) counts the time, runs the waiting actions and holds the night's clock; this draws it on the running
/// game's surface - the first game's window (UWHudPictures), the second game's view canvas (UWSleepUw2) - and holds the
/// input while a black is up. From E10a until G-f3a this class was the black itself, one for both games, stepped by each
/// game's host (the first game's coroutine after the frame, the second game's sleep loop).
///
/// THE PROGRAM'S ONE (Presentation): put into UWProgramRun.Current.BlackPresentation with the tick host
/// (UWSessionClockFeed); it asks the running game's surface each time.
/// </summary>
public sealed class UWViewBlack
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

    /// <summary>The input's hold while a black is up (UWControlScheme.HoldInput or HoldUiModal).</summary>
    private const string Hold = "view black";

    private readonly IUWViewBlackSurface mISurface;

    /// <summary>The night holds the input as a modal hold (the pointer shows), asked when the night starts: the first game's
    /// classic scheme.</summary>
    private readonly Func<bool> mfNightHoldsModal;

    public UWViewBlack(IUWViewBlackSurface pISurface, Func<bool> pfNightHoldsModal)
    {
        mISurface = pISurface;
        mfNightHoldsModal = pfNightHoldsModal;
    }

    /// <summary>The running game's surface: the second game's on UWSleepUw2, the first game's on UWHudPictures.</summary>
    private static UWViewBlack fRunning
    {
        get
        {
            if (UWGameRun.IsSecondGameWorld)
                return UWSleepUw2.Current != null ? UWSleepUw2.Current.Black : null;

            return UWScene.GameUi != null ? UWScene.GameUi.Pictures.Black : null;
        }
    }

    /// <summary>The program's presentation of the session's black.</summary>
    public static readonly IUWBlackPresentation Presentation = new RunningGame();

    /// <summary>The session's black (UWGameSession.Black), what the scene's callers ask.</summary>
    public static UWSessionBlack Session => UWGameSession.Current.Black;

    private sealed class RunningGame : IUWBlackPresentation
    {
        private bool mbHeld;

        private bool mbModalHold;

        public bool CanShow
        {
            get
            {
                UWViewBlack lOBlack = fRunning;

                return lOBlack != null && lOBlack.mISurface != null && lOBlack.mISurface.CanShow;
            }
        }

        public bool CanFlash(int piPaletteIndex)
        {
            UWViewBlack lOBlack = fRunning;

            return lOBlack != null && lOBlack.mISurface != null && lOBlack.mISurface.PaletteColour(piPaletteIndex) != null;
        }

        public void Draw(bool pbBlackUp, float pfBlackAlpha, int piFlashPalette)
        {
            UWViewBlack lOBlack = fRunning;

            if (lOBlack == null || lOBlack.mISurface == null)
                return;

            Color32? lOFlash = piFlashPalette >= 0 ? lOBlack.mISurface.PaletteColour(piFlashPalette) : null;

            if (lOFlash != null)
                lOBlack.mISurface.Show(new Color32(lOFlash.Value.r, lOFlash.Value.g, lOFlash.Value.b, 255));
            else if (pbBlackUp)
                lOBlack.mISurface.Show(new Color(0f, 0f, 0f, pfBlackAlpha));
            else
                lOBlack.mISurface.Hide();
        }

        public void HoldInput(bool pbNight)
        {
            UWControlScheme lOScheme = UWControlScheme.Shared;
            UWViewBlack lOBlack = fRunning;

            ReleaseInput();

            if (lOScheme == null)
                return;

            mbModalHold = pbNight && lOBlack != null && lOBlack.mfNightHoldsModal != null && lOBlack.mfNightHoldsModal();
            mbHeld = true;

            if (mbModalHold)
                lOScheme.HoldUiModal(Hold);
            else
                lOScheme.HoldInput(Hold);
        }

        public void ReleaseInput()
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
    }
}
