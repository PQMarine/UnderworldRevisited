using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S COMPASS on the classic screen (cleanup plan 2 phase F step F-e2: out of UWGameScreenUw2, the code as
/// it was; UW1's UWHudCompass): the face and the needle, and their turn towards the heading (UWCompassTurn). The power gem
/// and the eyes, built with it until then, stay the screen's and are built right after it.
/// </summary>
internal sealed class UWHudCompassUw2
{
    internal UWHudCompassUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private Image mOCompassFace;

    private Image mOCompassNeedle;

    private Sprite[] mOCompassPictures;

    /// <summary>The compass's step and its turn towards the goal (adjust_compass on the slow update; UWCompassTurn, both
    /// games', since cleanup plan 2 phase B step 11).</summary>
    private readonly UWCompassTurn mOCompassTurn = new UWCompassTurn();

    /// <summary>The compass's goal, the heading it turns to (set_screen_frame(2)); -1 before the first.</summary>
    private int miCompassGoal = -1;

    /// <summary>The compass's step shown (the smoke run reads it).</summary>
    internal int Shown => mOCompassTurn.Shown;

    /// <summary>The compass's goal, -1 before the first.</summary>
    internal int Goal => miCompassGoal;

    /// <summary>The compass's face and needle (opaque, as their sprites are drawn), each at its picture's own size;
    /// COMPASS.GR's four faces, then the sixteen needles.</summary>
    internal void Build()
    {
        mOCompassPictures = new Sprite[UWClassicLayoutUw2.Compass.FirstNeedle + UWClassicLayoutUw2.Compass.NeedleX.Length];

        for (int liAt = 0; liAt < mOCompassPictures.Length; liAt++)
            mOCompassPictures[liAt] = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.COMPASS, liAt, false));

        mOCompassFace = mOScreen.FrameImage("CompassFace", UWClassicLayoutUw2.Compass.Left, UWClassicLayoutUw2.Compass.Top, 1f, 1f, null);
        mOCompassNeedle = mOScreen.FrameImage("CompassNeedle", 0f, 0f, 1f, 1f, null);
    }

    /// <summary>
    /// The face by heading and 3, the needle by heading at nedl_x/nedl_y (set_compass) - the heading in sixteen steps as the
    /// first game's compass reads the view. ITS TURN (UW2 beta gate, per user on the original 2026-11-25: after the Void it
    /// stepped back into place, not at once): the heading is only the compass's goal (display_scr's set_screen_frame(2)),
    /// which it follows one step the short way on each slow update (adjust_compass), and in the Ethereal Void the goal is
    /// not set at all - the compass stands still there. The first picture is the heading itself.
    /// </summary>
    internal void Update()
    {
        Camera lOView = UWViewpoint.Current;

        if (lOView == null || mOCompassPictures == null)
            return;

        int liLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex + 1 : 1;

        if ((liLevel - 1) / UWClassicLayoutUw2.Compass.LevelsPerWorld != UWClassicLayoutUw2.Compass.StillWorld || miCompassGoal < 0)
            miCompassGoal = UWHeadings.HeadingByteToCompassStep(UWHeadings.DegreesToHeadingByte(lOView.transform.eulerAngles.y));

        int liWasShown = mOCompassTurn.Shown;
        int liStep = mOCompassTurn.Advance(miCompassGoal, Time.deltaTime, UWClassicLayoutUw2.Compass.StepSeconds);

        if (liStep == liWasShown)
            return;

        UWGameScreenUw2.Place(mOCompassFace, mOCompassPictures[liStep & 3], UWClassicLayoutUw2.Compass.Left, UWClassicLayoutUw2.Compass.Top);
        UWGameScreenUw2.Place(mOCompassNeedle, mOCompassPictures[UWClassicLayoutUw2.Compass.FirstNeedle + liStep],
            UWClassicLayoutUw2.Compass.NeedleBaseX + UWClassicLayoutUw2.Compass.NeedleX[liStep],
            UWUiFit.FrameHeight - 1 - (UWClassicLayoutUw2.Compass.NeedleBaseY + UWClassicLayoutUw2.Compass.NeedleY[liStep]));
    }
}
