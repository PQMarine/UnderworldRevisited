using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S COMPASS on the classic screen (UW1's counterpart is UWHudCompass): the face and the needle, and
    /// their turn towards the heading (UWCompassTurn).
    /// </summary>
    internal sealed class UWHudCompassUw2
    {
        internal UWHudCompassUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private Image _compassFace;

        private Image _compassNeedle;

        private Sprite[] _compassPictures;

        /// <summary>The compass's step and its turn towards the goal (adjust_compass on the slow update; UWCompassTurn, both
        /// games').</summary>
        private readonly UWCompassTurn _compassTurn = new UWCompassTurn();

        /// <summary>The compass's goal, the heading it turns to (set_screen_frame(2)); -1 before the first.</summary>
        private int _compassGoal = -1;

        /// <summary>The compass's step shown (the smoke run reads it).</summary>
        internal int Shown => _compassTurn.Shown;

        /// <summary>The compass's goal, -1 before the first.</summary>
        internal int Goal => _compassGoal;

        /// <summary>set_screen_frame(2, v): the view's heading in sixteen steps as the goal, not in the Ethereal Void. The modern
        /// compass and heading show it, so the screen's loop asks each frame in both schemes.</summary>
        internal int FollowHeading()
        {
            Camera view = _screen.Scene.ViewCamera;

            if (view == null)
                return _compassGoal;

            int level = _screen.Scene.LevelIndex + 1;

            if ((level - 1) / UWClassicLayoutUw2.Compass.LevelsPerWorld != UWClassicLayoutUw2.Compass.StillWorld || _compassGoal < 0)
                _compassGoal = UWHeadings.HeadingByteToCompassStep(UWHeadings.DegreesToHeadingByte(view.transform.eulerAngles.y));

            return _compassGoal;
        }

        /// <summary>The compass's face and needle (opaque, as their sprites are drawn), each at its picture's own size;
        /// COMPASS.GR's four faces, then the sixteen needles.</summary>
        internal void Build()
        {
            _compassPictures = new Sprite[UWClassicLayoutUw2.Compass.FirstNeedle + UWClassicLayoutUw2.Compass.NeedleX.Length];

            for (int at = 0; at < _compassPictures.Length; at++)
                _compassPictures[at] = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.COMPASS, at, false));

            _compassFace = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "CompassFace", UWClassicLayoutUw2.Compass.Left, UWClassicLayoutUw2.Compass.Top, 1f, 1f, null);
            _compassNeedle = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "CompassNeedle", 0f, 0f, 1f, 1f, null);
        }

        /// <summary>
        /// The face by heading and 3, the needle by heading at nedl_x/nedl_y (set_compass) - the heading in sixteen steps as the
        /// first game's compass reads the view. ITS TURN: in the original the compass steps back into place after the Void, not
        /// at once. The heading is only the compass's goal (display_scr's set_screen_frame(2)),
        /// which it follows one step the short way on each slow update (adjust_compass), and in the Ethereal Void the goal is
        /// not set at all - the compass stands still there (FollowHeading). The first picture is the heading itself.
        /// </summary>
        internal void Update()
        {
            int goal = FollowHeading();

            if (goal < 0 || _compassPictures == null)
                return;

            int wasShown = _compassTurn.Shown;
            int step = _compassTurn.Advance(goal, Time.deltaTime, UWClassicLayoutUw2.Compass.StepSeconds);

            if (step == wasShown)
                return;

            UWHudKitUw2.Place(_compassFace, _compassPictures[step & 3], UWClassicLayoutUw2.Compass.Left, UWClassicLayoutUw2.Compass.Top);
            UWHudKitUw2.Place(_compassNeedle, _compassPictures[UWClassicLayoutUw2.Compass.FirstNeedle + step],
                UWClassicLayoutUw2.Compass.NeedleBaseX + UWClassicLayoutUw2.Compass.NeedleX[step],
                UWUiFit.FrameHeight - 1 - (UWClassicLayoutUw2.Compass.NeedleBaseY + UWClassicLayoutUw2.Compass.NeedleY[step]));
        }

        /// <summary>print_info: the status lines, not during a conversation (the classic compass's click, the modern heading strip's).</summary>
        internal void SayStatus()
        {
            if (_screen.Record != null && !_screen.Scene.Screens.IsConversationOpen)
            {
                foreach (string line in _screen.Scene.Session.StatusReport.Lines(_screen.Scene.LevelIndex + 1))
                    _screen.Scene.Scroll.AddMessage(line);
            }
        }
    }
}
