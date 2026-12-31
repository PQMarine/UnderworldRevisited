using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the compass with its needle and the status report on a click".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudCompass
    {
        private readonly UWGameUI _ui;

        internal UWHudCompass(UWGameUI ui)
        {
            _ui = ui;
        }

        /// <summary>
        /// The compass: a disc with four background pictures and sixteen needles, all in
        /// COMPASS.GR (pictures 0 to 3 the background, 4 to 19 the needles).
        ///
        /// THE POSITION OF EACH NEEDLE IS MEASURED INDIVIDUALLY. They do not stand on a common
        /// centre - each picture is only a few pixels in size and sits where the tip
        /// belongs. The numbers come from the reference's scene (Underworld.tscn, there at
        /// four times the size), converted to the 320x200 of the original.
        ///
        /// Which needle applies is computed by GetCompassStepFromView like the reference: the view direction in
        /// 256 steps, plus eight for rounding, then divided by sixteen.
        /// </summary>
        internal void Build()
        {
            if (_ui._uwData == null)
                return;

            _compassBackgrounds = new Image[CompassBackgroundCount];

            for (int at = 0; at < _compassBackgrounds.Length; at++)
            {
                _compassBackgrounds[at] = UWUiKit.CreateFrameImage(_ui._gameFrame, "CompassBg" + at,
                    CompassLeft, -CompassTop, 1f, 1f, Color.white);

                SetCompassSprite(_compassBackgrounds[at], at);
            }

            _compassNeedles = new Image[CompassNeedleCount];

            for (int at = 0; at < _compassNeedles.Length; at++)
            {
                _compassNeedles[at] = UWUiKit.CreateFrameImage(_ui._gameFrame, "CompassNeedle" + at,
                    s_compassNeedleLeft[at], -s_compassNeedleTop[at], 1f, 1f, Color.white);

                SetCompassSprite(_compassNeedles[at], CompassBackgroundCount + at);
            }
        }

        /// <summary>Puts a picture from COMPASS.GR onto an Image and adjusts its size.
        /// The same path as for all other GR pictures in the frame: get pixels from the palette,
        /// flip vertically, apply as sprite.</summary>
        private void SetCompassSprite(Image image, int index)
        {
            if (image == null)
                return;

            UWDataImport.UWData.UWTexture source = null;

            try
            {
                source = _ui._uwData.GameData.Textures.GetTextureByType(
                    UWDataImport.UWData.UWTexture.TextureTypes.COMPASS, index);
            }
            catch
            {
                source = null;
            }

            if (source == null || source.Width <= 0 || source.Height <= 0)
            {
                image.enabled = false;

                return;
            }

            Texture2D texture = UWTextureFactory.FromTexture(source, _ui.TextureFilterMode, "UWHudCompass picture", TextureWrapMode.Clamp);

            image.sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0f, 1f), 1f);

            ((RectTransform)image.transform).sizeDelta = new Vector2(texture.width, texture.height);

            image.enabled = false;
        }

        /// <summary>
        /// Holds the compass fixed instead of letting it follow the view direction - on level 9, where
        /// in the original only the effects of the void throw it off (see UWVoidRules). When
        /// freezing, the direction currently in effect stays.
        /// </summary>
        public void FreezeCompass(bool frozen)
        {
            if (frozen == _compassFrozen)
                return;

            _compassFrozen = frozen;

            if (frozen)
                _frozenCompassStep = GetCompassStepFromView();
        }

        /// <summary>Sets the frozen compass to one of the 16 directions.</summary>
        public void SetFrozenCompassStep(int step)
        {
            _frozenCompassStep = ((step % 16) + 16) % 16;
        }

        private bool _compassFrozen;

        /// <summary>The step the compass shows and its turn towards the goal (UWCompassTurn, both games').</summary>
        private readonly UWCompassTurn _turn = new UWCompassTurn();

        /// <summary>The step the compass shows now, -1 before its first frame (the smoke run compares it with CurrentStep).</summary>
        internal int ShownStep => _turn.Shown;

        private int _frozenCompassStep;

        /// <summary>The step in force, 0 (north) to 15 clockwise: the view's, or the frozen one in the
        /// void - for the modern scheme's compass and heading too (UWModernCompass, UWModernHud).</summary>
        public int CurrentStep => _compassFrozen ? _frozenCompassStep : GetCompassStepFromView();

        /// <summary>
        /// Disc and needle of one step composed into one picture, over the box that all four discs
        /// and sixteen needles take together at their measured places - so every step has the same
        /// size and the needle stays where it belongs. For the modern interface (UWModernCompass);
        /// null without the data. freed: only the cross and the needle's tip, without the disc's
        /// stone (UWHudArt.CompassCrossMask, CompassTipKeeps).
        /// </summary>
        internal Texture2D BuildComposite(int step, FilterMode filter, bool freed = false)
        {
            if (_ui._uwData == null)
                return null;

            UWDataImport.UWData.UWTexture[] pictures = new UWDataImport.UWData.UWTexture[CompassBackgroundCount + CompassNeedleCount];
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;

            for (int at = 0; at < pictures.Length; at++)
            {
                try
                {
                    pictures[at] = _ui._uwData.GameData.Textures.GetTextureByType(UWDataImport.UWData.UWTexture.TextureTypes.COMPASS, at);
                }
                catch
                {
                    pictures[at] = null;
                }

                if (pictures[at] == null || pictures[at].Width <= 0 || pictures[at].Height <= 0)
                    return null;

                PictureAt(at, out int x, out int y);
                left = Mathf.Min(left, x);
                top = Mathf.Min(top, y);
                right = Mathf.Max(right, x + pictures[at].Width);
                bottom = Mathf.Max(bottom, y + pictures[at].Height);
            }

            int width = right - left;
            int height = bottom - top;
            Color32[] canvas = new Color32[width * height];

            int disc = ((step % CompassBackgroundCount) + CompassBackgroundCount) % CompassBackgroundCount;
            int needle = CompassBackgroundCount + (((step % CompassNeedleCount) + CompassNeedleCount) % CompassNeedleCount);

            foreach (int picture in new[] { disc, needle })
            {
                PictureAt(picture, out int x, out int y);

                UWDataImport.UWData.UWTexture source = pictures[picture];
                Color32[] pixels = UWTextureFactory.Colours(source);
                bool[] keep = null;

                // Freed: the keep mask from the picture's own colours, rows top-down.
                if (freed)
                {
                    UWDataImport.UWData.UWColor32[] raw = source.GetUWColor32();

                    if (picture < CompassBackgroundCount)
                        keep = UWDataImport.Presentation.UWHudArt.CompassCrossMask(raw, source.Width, source.Height);
                    else
                    {
                        keep = new bool[raw.Length];

                        for (int at = 0; at < raw.Length; at++)
                            keep[at] = UWDataImport.Presentation.UWHudArt.CompassTipKeeps(raw[at]);
                    }
                }

                // Rows come bottom-up from UWTextureFactory.Colours, as the canvas's.
                int baseRow = height - (y - top) - source.Height;

                for (int row = 0; row < source.Height; row++)
                {
                    for (int column = 0; column < source.Width; column++)
                    {
                        Color32 pixel = pixels[(row * source.Width) + column];
                        bool kept = keep == null
                            ? pixel.a > 0
                            : keep[((source.Height - 1 - row) * source.Width) + column];

                        if (kept)
                            canvas[((baseRow + row) * width) + (x - left) + column] = pixel;
                    }
                }
            }

            return UWTextureFactory.FromColours(canvas, width, height, filter, TextureWrapMode.Clamp, "UWModernCompass step " + step);
        }

        /// <summary>The composite's top-left corner in the 320x200 frame (BuildComposite's box): where
        /// it lies to cover the frame's compass exactly (Classic Wide, UWModernClassicFrame).</summary>
        internal static Vector2Int CompositeCorner()
        {
            int left = int.MaxValue;
            int top = int.MaxValue;

            for (int at = 0; at < CompassBackgroundCount + CompassNeedleCount; at++)
            {
                PictureAt(at, out int x, out int y);
                left = Mathf.Min(left, x);
                top = Mathf.Min(top, y);
            }

            return new Vector2Int(left, top);
        }

        /// <summary>The top-left corner of a COMPASS.GR picture in the 320x200 frame: the discs at the
        /// disc's place, the needles at their measured ones.</summary>
        private static void PictureAt(int picture, out int x, out int y)
        {
            if (picture < CompassBackgroundCount)
            {
                x = (int)CompassLeft;
                y = (int)CompassTop;
            }
            else
            {
                x = (int)s_compassNeedleLeft[picture - CompassBackgroundCount];
                y = (int)s_compassNeedleTop[picture - CompassBackgroundCount];
            }
        }

        /// <summary>The view direction as compass step 0 to 15, as in the reference.</summary>
        private int GetCompassStepFromView()
        {
            // The player's heading in 256 steps as the original reads it (PlayerFacing >> 8, the motion core's),
            // then the original's own (v + 8 & 0xFF) >> 4 of display_scr (INTERACT.C).
            int heading = _ui.Scene.Session.PlayerState.HeadingByte;

            return heading >= 0 ? UWHeadings.HeadingByteToCompassStep(heading) : 0;
        }

        /// <summary>Shows the background and the needle belonging to the view direction (or the
        /// frozen step) - all others are off. Exactly the reference's procedure.</summary>
        internal void Update()
        {
            // Only the pictures are asked for: the view direction needs no level.
            if (_compassNeedles == null || _compassBackgrounds == null)
                return;

            // THE COMPASS TURNS TOWARDS ITS GOAL (uw1 ui/PANELS.C:608 adjust_compass): the
            // view's step (or the Void's frozen one) is only the goal (display_scr's set_screen_frame), the face and the
            // needle follow it one step the short way on each slow update - a quick turn or a teleport swings the needle
            // round. On the game clock, as the second game's (UWHudCompassUw2.Update): held, it stands.
            int goal = _compassFrozen ? _frozenCompassStep : GetCompassStepFromView();
            int step = _turn.Advance(goal, Time.deltaTime, UWClassicLayout.Compass.StepSeconds);

            for (int at = 0; at < _compassBackgrounds.Length; at++)
                _compassBackgrounds[at].enabled = (step % CompassBackgroundCount) == at
                    && _compassBackgrounds[at].sprite != null;

            for (int at = 0; at < _compassNeedles.Length; at++)
                _compassNeedles[at].enabled = step == at && _compassNeedles[at].sprite != null;
        }

        /// <summary>
        /// A click on one of the three arrows under the compass: the easy movement (UWEasyMovement). Both mouse buttons do it,
        /// as with the compass itself - the original's region handler does not distinguish them either. True when the click is
        /// used up.
        /// </summary>
        public bool TryEasyMovement(Vector2 screenPos)
        {
            if (!TryGetEasyMovementCommand(screenPos, out int command))
                return false;

            UWPlayerMovement movement = _ui.Scene.PlayerMovement;

            if (movement != null)
                movement.PlayerInput.HoldEasyMovement(command);

            return true;
        }

        /// <summary>A click on the compass prints the character's status: hunger, fatigue, level, day and time of day
        /// (UWStatusReport). Both mouse buttons do the same. True when the click is used up.</summary>
        public bool TryReportStatus(Vector2 screenPos)
        {
            if (!IsScreenPositionOnCompass(screenPos))
                return false;

            ReportStatus();

            return true;
        }

        /// <summary>
        /// Does a screen position lie on the compass? For the click that outputs the state of the
        /// character (see UWStatusReport). THE ORIGINAL'S AREA (UWClickRules.Compass, x 122 to 152,
        /// rows 136 to 151), not the whole disc picture (x 112 to 164, rows 131 to 157).
        /// </summary>
        public bool IsScreenPositionOnCompass(Vector2 screenPos)
        {
            return _ui.ClassicScreen.IsPointerInOriginalArea(screenPos, UWClickRules.Compass, out int _, out int _);
        }

        /// <summary>
        /// The lines of the original on a click on the compass - state, level, day
        /// and time of day (see UWStatusReport). Both mouse buttons do the same, just as in the
        /// original.
        /// </summary>
        public void ReportStatus()
        {
            if (_ui._uwData == null || _ui._character == null)
                return;

            foreach (string line in _ui.Scene.Session.StatusReport.Lines(_ui.Scene.LevelIndex + 1))
                _ui.Scene.Scroll.AddMessage(line);
        }

        /// <summary>
        /// THE THREE ARROWS UNDER THE COMPASS - the easy movement (UWEasyMovement). The pictures
        /// are part of the panel art, so only the three hit areas are ours.
        ///
        /// THE ORIGINAL registers them as three rectangles on the same handler as the keys
        /// (RegisterEvent_seg010_83, 383700-383745): x 0x6B to 0x7B with -1, 0x82 to 0x92 with 0,
        /// 0x9B to 0xAA with +1, and y 0x21 to 0x2F for the outer two, 0x1F to 0x2C for the middle
        /// one, which is why it sits two pixels higher and ends three pixels higher.
        ///
        /// THE COORDINATE: the area record keeps x0, y0, x1, y1 and the dispatcher (seg010_308 to 365,
        /// 58768-58825) lets a click through when x0 &lt;= x &lt;= x1 and y0 &lt;= y &lt;= y1, both ends
        /// included - and the Y IS COUNTED FROM THE BOTTOM of the 200 line screen. That falls into place
        /// across five areas at once: the compass disc lands on 136 to 151 from the top, inside our disc
        /// at 131 to 157; the flasks on 120 to 156; the message scroll on 170 to 199; the column of
        /// command icons on -6 to 116; and these three arrows on 153 to 167, the middle one three
        /// pixels lower at 156 to 169.
        ///
        /// THE ROW FROM THE TOP: the original's y runs 0 to 199 (clamped at 0x2580 = 199, and the
        /// pointer key "up" puts it at 199), so the row from the top is 199 - y, not 200 - y - the arrows
        /// lie on rows 152 to 166, the middle one on 155 to 168. They are tested through the same table
        /// as the other areas (UWClickRules.EasyArrows, UWClassicScreen.IsPointerInOriginalArea).
        /// </summary>
        internal bool TryGetEasyMovementCommand(Vector2 screenPos, out int command)
        {
            command = 0;

            for (int at = 0; at < UWClickRules.EasyArrows.Length; at++)
            {
                if (!_ui.ClassicScreen.IsPointerInOriginalArea(screenPos, UWClickRules.EasyArrows[at], out int _, out int _))
                    continue;

                command = s_arrowCommand[at];

                return true;
            }

            return false;
        }

        /// <summary>The command of each arrow, in the order of UWClickRules.EasyArrows (the
        /// original registers them with -1, 0 and +1).</summary>
        private static readonly int[] s_arrowCommand =
        {
            UWEasyMovement.CommandTurnLeft,
            UWEasyMovement.CommandStepForward,
            UWEasyMovement.CommandTurnRight
        };

        internal Image[] _compassBackgrounds;

        internal Image[] _compassNeedles;

        private const int CompassBackgroundCount = 4;

        private const int CompassNeedleCount = 16;

        // Position and size of the compass disc, converted from the reference's scene.
        private const float CompassLeft = UWClassicLayout.Compass.Left;
        private const float CompassTop = UWClassicLayout.Compass.Top;

        // The sixteen needle positions, north first, then clockwise.
        private static readonly float[] s_compassNeedleLeft = UWClassicLayout.Compass.NeedleLeft;

        private static readonly float[] s_compassNeedleTop = UWClassicLayout.Compass.NeedleTop;
    }
}
