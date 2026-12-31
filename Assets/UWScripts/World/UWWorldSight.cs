using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// WHAT THE EYE SEES OF THE WORLD, for both games: which thing or surface a ray meets as far as the light reaches, and the
    /// words for a wall, a floor or a ceiling. The ray goes through the player's camera, at the classic pointer or through the
    /// crosshair; while the roaming sight has the view, through its camera. One for the program (UWSceneObjects.Sight); the level, the session and the camera
    /// are asked at the call.
    /// </summary>
    public sealed class UWWorldSight
    {
        private readonly UWSceneObjects _scene;

        public UWWorldSight(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The body's camera, or the roaming one, whose place the sight band takes too (EyeOf).</summary>
        private Camera View => _scene.IsRoaming ? _scene.ViewCamera : _scene.ActiveCamera;

        /// <summary>Through the crosshair, the middle of the camera's view, which in Classic Wide is not the middle of the
        /// screen.</summary>
        public Ray CrosshairRay => UWWorldPicker.CrosshairRay(View);

        /// <summary>Through a point of the screen.</summary>
        public Ray RayAt(Vector2 point)
        {
            Camera camera = View;

            return camera != null ? camera.ScreenPointToRay(point) : CrosshairRay;
        }

        /// <summary>
        /// WHAT LIES UNDER A POINT OF THE SCREEN AS pick_3d FINDS IT: the thing drawn there, and on the classic screen, where the
        /// point is on a wall or the floor, the first thing found round it (UWPointerSearch, check_around: the original reads its
        /// pick buffer so, and a click beside a small thing on the floor takes it) - as far as the game searches
        /// (UWObjectFacts.PointerSearchLegs; the first game does not). The modern scheme aims exactly.
        /// </summary>
        public UWWorldPicker.Measurement MeasureAt(Vector2 point)
        {
            UWWorldPicker.Measurement measured = UWWorldPicker.Measure(RayAt(point));

            // Only on a wall or the floor (the pick buffer's texture colours): a thing, a door or nothing at all stays as it is.
            if (_scene.UiScheme.Policy.AimSource != UWAimSource.PointerInView || !measured.HasFrontmost || measured.Frontmost != null)
                return measured;

            Camera camera = View;
            Rect view = camera != null ? camera.pixelRect : default;

            if (view.width <= 0f || view.height <= 0f)
                return measured;

            // A step is one of the original's columns or rows of the view window, which may be widened (UWClassicWide). Only
            // the second game searches, so the window is its.
            float column = view.width / (UWClassicLayoutUw2.Frame.ViewWindowWidth + UWClassicWide.Extra);
            float row = view.height / UWClassicLayoutUw2.Frame.ViewWindowHeight;

            foreach ((int x, int y) in UWPointerSearch.Places(_scene.Session.Game.Facts.Objects.PointerSearchLegs))
            {
                // The original's rows count down the screen, ours up.
                Vector2 place = point + new Vector2(x * column, -y * row);

                if (!view.Contains(place))
                    continue;

                UWWorldPicker.Measurement around = UWWorldPicker.Measure(RayAt(place));

                if (around.Frontmost != null && around.Frontmost.ObjectData != null)
                    return around;
            }

            return measured;
        }

        /// <summary>What a ray shows: the frontmost thing or the wall's or floor's words, and the pickable thing behind a blood
        /// pool or a bone pile. Beyond the sight nothing.</summary>
        public void Aim(Ray ray, out UWEntityInfo frontmost, out string chunk, out UWEntityInfo pickable)
        {
            Aim(UWWorldPicker.Measure(ray), out frontmost, out chunk, out pickable);
        }

        public void Aim(UWWorldPicker.Measurement measured, out UWEntityInfo frontmost, out string chunk, out UWEntityInfo pickable)
        {
            frontmost = null;
            chunk = null;
            pickable = null;

            if (!measured.HasFrontmost || !Sees(measured.FrontmostHit))
                return;

            frontmost = measured.Frontmost;
            chunk = frontmost == null ? Describe(measured.FrontmostHit) : null;
            pickable = measured.Pickable;
        }

        /// <summary>
        /// How far the eye reaches. LOOKING HAS NO RANGE OF ITS OWN in the original (the reference
        /// calls look.LookAt without any reach check) - what limits it is the renderer: the tile band
        /// goes only as deep as the viewing distance of the current light level (SHADES.DAT, see
        /// UWExplorationRules and UWPlayerTerrain.ViewingDistance), and what is not drawn is not
        /// there. It counts in ROWS OF TILES along the view direction snapped to a quadrant, exactly
        /// as the band is built - which is why the boundary falls on the tile edge.
        ///
        /// A WALL FACE BELONGS TO THE OPEN TILE IN FRONT OF IT, not to the solid one behind: the
        /// renderer draws it while working through the open tile, the solid tile itself has no
        /// geometry. That is why the hit point is moved along the surface normal TOWARDS the eye.
        ///
        /// EXAMPLE FROM THE ORIGINAL (UW1, level 2): standing on tile 34/15 at fine
        /// position 1 and looking east at the wall of the solid tile 38, whose face is drawn on tile
        /// 37 and therefore lies three rows ahead, it reads "You see a rough hewn wall."; one hair
        /// further west the player stands on tile 33, the face is the fourth row and the answer is
        /// "You see nothing.". Carrying no light that is light level 0, viewing distance 3 - and with
        /// the Taper of Sacrifice (brightness 3, viewing distance 4) it is exactly one tile more.
        /// </summary>
        public bool Sees(UWWorldPicker.Surface hit)
        {
            // A hair out of the surface, towards the eye: a wall face is drawn on the open tile in
            // front of it, and that is the row the band counts.
            return Sees(hit.Point + (hit.Normal * 0.5f));
        }

        /// <summary>
        /// The same for a point that already lies on the tile that is drawn - a creature's feet, for addressing it.
        /// THE SESSION'S SIGHT BAND (UWSightBand): the rows ahead of the eye in its
        /// quadrant against the viewing distance of the player's light. The eye is the motion's tile and camera yaw; while
        /// the roaming sight takes the view away from the body, the roaming camera's (UWSceneObjects.ViewCamera).
        /// Without a session everything is in sight.
        /// </summary>
        public bool Sees(Vector3 surface)
        {
            UWGameSession session = _scene.Session;

            if (session == null)
                return true;

            return UWSightBand.Reaches(EyeOf(session), UWTileQueries.WorldToTile(surface.x, surface.z),
                session.SightBand.ViewingDistance);
        }

        /// <summary>The session's eye, or the roaming camera's while the roaming sight runs.</summary>
        private UWSightEye EyeOf(UWGameSession session)
        {
            Camera eye = _scene.IsRoaming ? _scene.ViewCamera : null;

            if (eye == null)
                return session.SightBand.Eye;

            Vector3 at = eye.transform.position;
            int yaw = Mathf.RoundToInt(Mathf.Repeat(eye.transform.eulerAngles.y, 360f) / 360f * 65536f) & 0xFFFF;

            return new UWSightEye(UWTileQueries.WorldToTile(at.x, at.z), yaw);
        }

        /// <summary>
        /// Walls, floors and ceilings are merged into chunk meshes and therefore
        /// have no UWEntityInfo of their own. Via the met triangle's number the
        /// tile can be found again and the description built from it.
        /// </summary>
        private string Describe(UWWorldPicker.Surface hit)
        {
            UWDataImport.DataImport data = _scene.Session != null ? _scene.Session.World.Data : null;
            UWLevelChunk chunk = hit.Chunk;

            if (data == null || chunk == null)
                return null;

            int tileIndex = chunk.GetTileIndex(hit.Triangle);

            if (tileIndex < 0 || chunk.LevelIndex >= _scene.Session.World.Levels.Count)
                return null;

            UWTile tile = _scene.Session.World.Levels[chunk.LevelIndex].TileData[tileIndex];

            // The surface normal tells whether floor, ceiling or wall was hit.
            float up = Vector3.Dot(hit.Normal, Vector3.up);

            int textureIndex;

            // look_nothing (INTERACT.C): a wall its texture, a floor 0x1FE - its floor id, the ceiling
            // 0x1FF ("the ceiling") - each one higher in our parsed block (the project's usual +1).
            if (up > 0.5f)
                textureIndex = 511 - tile.TextureFloor;
            else if (up < -0.5f)
                textureIndex = 0x1FF + 1;
            else
                textureIndex = tile.TextureWall + 1;

            try
            {
                return data.GameData.GetTextureDescription(textureIndex);
            }
            catch
            {
                return null;
            }
        }
    }
}
