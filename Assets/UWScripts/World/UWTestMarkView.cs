using System;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE TEST MARKS IN THE WORLD (UWTestMarks): test-focus.json beside settings.json is read when it
    /// changes (once a second the file's time is compared, only with the debug keys on), and every mark of the level the player is on stands as a
    /// numbered badge on a pin over its square's floor - drawn on a canvas of its own, so it shows through walls, inside the
    /// 3D view (the camera's rectangle; the classic scheme's view is a window in the HUD). A mark behind the player or out of
    /// the view is held at the view's edge, so its direction stays readable. Only with the
    /// debug keys on (UWUserSettings.DebugKeys), whether the debug panel is open or not; without the file nothing is drawn.
    /// Owned by the debug overlay (UWDebugOverlay), which also lists the marks in its report.
    /// </summary>
    public sealed class UWTestMarkView
    {
        /// <summary>How often the file's time is compared, in seconds.</summary>
        private const float PollSeconds = 1f;

        /// <summary>The badge: its height and the room around the number.</summary>
        private const float BadgeHeight = 22f;

        private const float BadgePad = 6f;

        private const int NumberSize = 16;

        private const int LabelSize = 11;

        /// <summary>The pin stands this high over the floor (world units; a tile is 64).</summary>
        private const float PinHeight = 40f;

        /// <summary>A badge held at the edge keeps this far from it (layout units).</summary>
        private const float EdgeInset = 24f;

        private static readonly Color s_badgeGround = new Color(0.05f, 0.05f, 0.06f, 0.85f);

        private static readonly Color s_pinColour = new Color(1f, 0.78f, 0.25f, 0.9f);

        private readonly UWKitRows _kit;

        private float _nextPoll;

        private DateTime _fileTime = DateTime.MinValue;

        private bool _fileSeen;

        /// <summary>Why the file could not be read, else null.</summary>
        public string Problem { get; private set; }

        private readonly UWSceneObjects _scene;

        public UWTestMarkView(UWSceneObjects scene, Transform owner)
        {
            _scene = scene;
            _kit = new UWKitRows(scene, owner, UWUiSorting.TestMarks, null) { FixedPalette = UWGuiTheme.Plain };
        }

        public void Dispose()
        {
            _kit.Dispose();
        }

        // ------------------------------------------------- The file

        /// <summary>Reads test-focus.json when it appeared, changed or went away (UWTestMarks.Current).</summary>
        public void Poll()
        {
            if (Time.unscaledTime < _nextPoll)
                return;

            _nextPoll = Time.unscaledTime + PollSeconds;

            string path;

            try
            {
                path = _scene.UserFolder.Combine(UWTestMarks.FileName);
            }
            catch (Exception)
            {
                return;
            }

            if (!File.Exists(path))
            {
                if (_fileSeen)
                {
                    _fileSeen = false;
                    _fileTime = DateTime.MinValue;
                    UWTestMarks.Current = null;
                    Problem = null;
                }

                return;
            }

            DateTime time = File.GetLastWriteTimeUtc(path);

            if (_fileSeen && time == _fileTime)
                return;

            _fileSeen = true;
            _fileTime = time;

            try
            {
                UWTestMarks marks = UWTestMarks.Parse(File.ReadAllText(path), out string error);

                // A broken file keeps the marks as they were and says why (the report's Test section).
                if (marks != null)
                    UWTestMarks.Current = marks;

                Problem = error;
            }
            catch (Exception error)
            {
                Problem = error.Message;
            }

            Debug.Log("[TestMarks] " + UWTestMarks.FileName + (Problem != null ? " could not be read: " + Problem
                : " read: test " + UWTestMarks.Current.Test + ", " + UWTestMarks.Current.Marks.Count + " marks"));
        }

        // ------------------------------------------------- The report

        /// <summary>The marks for the report's Test section: where each lies from the player in words.</summary>
        public void Fill(UWDebugSnapshot snapshot)
        {
            UWTestMarks marks = UWTestMarks.Current;

            if (marks == null && Problem == null)
                return;

            snapshot.Test = marks != null ? (marks.Test + (string.IsNullOrEmpty(marks.Title) ? string.Empty : ": " + marks.Title)) : "?";
            snapshot.TestProblem = Problem;

            foreach (UWTrapLog.Entry entry in _scene.Session.TrapLog.MarkedEntries)
                snapshot.MarkedTraps.Add(entry);

            if (marks == null)
                return;

            bool isUw2 = _scene.Game.IsSecondGameWorld;
            int levelNumber = _scene.LevelIndex + 1;
            UWLevel level = _scene.Level;
            UWTile here = snapshot.HasPlace && level != null ? level.GetTile(snapshot.TileX, snapshot.TileZ) : null;

            foreach (UWTestMarks.Mark mark in marks.Marks)
            {
                bool markOnLevel = mark.IsOn(isUw2, levelNumber);
                string where;

                if (!markOnLevel)
                    where = "on level " + mark.Level + (mark.Game != null ? " of " + mark.Game.ToUpperInvariant() : string.Empty);
                else if (!snapshot.HasPlace)
                    where = "on this level";
                else
                {
                    UWTile there = level != null ? level.GetTile(mark.X, mark.Y) : null;
                    int steps = here != null && there != null ? (there.FloorHeight - here.FloorHeight) >> 4 : 0;

                    where = UWTestMarks.Direction(snapshot.TileX, snapshot.TileZ, mark.X, mark.Y, steps);
                }

                snapshot.TestMarks.Add(new UWDebugTestMark
                {
                    Number = mark.Number,
                    Label = mark.Label,
                    Expect = mark.Expect,
                    Where = where,
                    IsHere = markOnLevel
                });
            }
        }

        // ------------------------------------------------- The badges

        private static UWKitRows.HelpLook Look(int size, Color colour, bool bold)
        {
            return new UWKitRows.HelpLook { Size = size, Colour = colour, Anchor = TextAnchor.MiddleCenter, Bold = bold };
        }

        /// <summary>Draws this frame's badges; shown false (no camera, the debug keys off) puts the canvas out.</summary>
        public void Draw(bool shown, Camera camera)
        {
            UWTestMarks marks = UWTestMarks.Current;
            UWLevel level = _scene.Level;
            bool visible = shown && camera != null && marks != null && level != null && marks.Marks.Count > 0;

            _kit.Begin(visible, false, false, false);

            if (!visible)
                return;

            bool isUw2 = _scene.Game.IsSecondGameWorld;
            int levelNumber = _scene.LevelIndex + 1;
            float scale = UWGuiTheme.Scale;
            float width = _kit.Width;
            float height = Screen.height / scale;

            foreach (UWTestMarks.Mark mark in marks.Marks)
            {
                if (!mark.IsOn(isUw2, levelNumber))
                    continue;

                UWTile tile = level.GetTile(mark.X, mark.Y);

                if (tile == null)
                    continue;

                float floor = UWUnits.ZPosToWorld(tile.FloorHeight >> 1);
                Vector3 foot = new Vector3(UWUnits.TileCentreToWorldAxis(mark.X), floor, UWUnits.TileCentreToWorldAxis(mark.Y));
                Vector3 top = foot + (Vector3.up * PinHeight);

                DrawMark(mark, camera, foot, top, scale, width, height);
            }

            _kit.End();
        }

        private void DrawMark(UWTestMarks.Mark mark, Camera camera, Vector3 foot, Vector3 top, float scale, float width, float height)
        {
            Vector3 screenFoot = camera.WorldToScreenPoint(foot);
            Vector3 screenTop = camera.WorldToScreenPoint(top);
            bool inFront = screenFoot.z > 0f && screenTop.z > 0f;

            // Screen pixels (y up) to layout units (y down).
            Vector2 footAt = new Vector2(screenFoot.x / scale, height - (screenFoot.y / scale));
            Vector2 topAt = new Vector2(screenTop.x / scale, height - (screenTop.y / scale));

            string number = mark.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            UWKitRows.HelpLook numberLook = Look(NumberSize, UWGuiTheme.Plain.Accent, true);
            UWKitRows.HelpLook labelLook = Look(LabelSize, UWGuiTheme.Plain.Text, false);
            float numberWidth = Mathf.Max(BadgeHeight, _kit.HelpTextWidth(number, numberLook) + (2f * BadgePad));
            float labelWidth = string.IsNullOrEmpty(mark.Label) ? 0f : _kit.HelpTextWidth(mark.Label, labelLook) + (2f * BadgePad);

            // THE 3D VIEW, not the screen (in the classic scheme the marks right of the small view would stand
            // over the HUD and the inventory): the camera's own rectangle on the screen, in layout units.
            Rect pixels = camera.pixelRect;
            Rect view = new Rect(pixels.x / scale, height - (pixels.yMax / scale), pixels.width / scale, pixels.height / scale);

            bool inView = inFront && view.Contains(topAt);
            Vector2 badgeAt = topAt;

            if (inView)
            {
                // The pin from the floor to the badge, cut at the view's lower edge.
                float pinTop = Mathf.Max(view.yMin, Mathf.Min(topAt.y, footAt.y));
                float pinBottom = Mathf.Min(view.yMax, Mathf.Max(topAt.y, footAt.y));

                if (pinBottom > pinTop && footAt.x >= view.xMin && footAt.x <= view.xMax)
                {
                    _kit.Fill(new Rect(footAt.x - 1f, pinTop, 2f, pinBottom - pinTop), s_pinColour);

                    if (view.Contains(footAt))
                        _kit.Fill(new Rect(footAt.x - 4f, footAt.y - 2f, 8f, 4f), s_pinColour);
                }
            }
            else
            {
                // Out of the view or behind: held at the view's edge in the mark's direction from its centre.
                Vector2 centre = view.center;
                Vector2 direction = topAt - centre;

                if (!inFront)
                    direction = -direction;

                if (direction.sqrMagnitude < 0.001f)
                    direction = Vector2.down;

                float halfWidth = Mathf.Max(1f, (view.width * 0.5f) - EdgeInset);
                float halfHeight = Mathf.Max(1f, (view.height * 0.5f) - EdgeInset);
                float reach = Mathf.Min(halfWidth / Mathf.Max(0.001f, Mathf.Abs(direction.x)), halfHeight / Mathf.Max(0.001f, Mathf.Abs(direction.y)));

                badgeAt = centre + (direction * reach);
            }

            // The badge: the number on the accent, the label beside it, kept inside the view.
            float total = numberWidth + labelWidth;
            Rect numberRect = new Rect(badgeAt.x - (numberWidth * 0.5f), badgeAt.y - BadgeHeight, numberWidth, BadgeHeight);

            numberRect.x = Mathf.Clamp(numberRect.x, view.xMin, Mathf.Max(view.xMin, view.xMax - total));
            numberRect.y = Mathf.Clamp(numberRect.y, view.yMin, Mathf.Max(view.yMin, view.yMax - BadgeHeight));

            _kit.Fill(new Rect(numberRect.x - 1f, numberRect.y - 1f, total + 2f, BadgeHeight + 2f), s_pinColour);
            _kit.Fill(new Rect(numberRect.x, numberRect.y, total, BadgeHeight), s_badgeGround);
            _kit.HelpText(numberRect, number, numberLook);

            if (labelWidth > 0f)
                _kit.HelpText(new Rect(numberRect.xMax, numberRect.y, labelWidth, BadgeHeight), mark.Label, labelLook);
        }
    }
}
