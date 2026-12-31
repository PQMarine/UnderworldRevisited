using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's MAP tab - see OnDrawKit. Its zoom is kept in the settings (UWUserSettings.HelpMapSpan).</summary>
    public sealed class UWHelpMapTab : UWHelpTab
    {
        /// <summary>How many tiles the map tab shows across; the wheel changes it.</summary>
        private int MapSpan => Mathf.Clamp(Scene.Settings.HelpMapSpan, MinMapSpan, MaxMapSpan);

        private const int MapSpanStep = 4;

        private const int MinMapSpan = 8;

        private const int MaxMapSpan = 64;

        /// <summary>How often the tiles are redrawn while standing still - the automap also fills in
        /// from what is seen, not only where one walks.</summary>
        private const float MapRefreshSeconds = 0.5f;

        private Rect _pendingMapRect;

        private Texture2D _mapTiles;

        private Vector2 _mapBuiltAt = new Vector2(-1f, -1f);

        private float _mapBuiltTime = -1f;

        public override UWHelpTabId Id => UWHelpTabId.Map;

        public override string TitleId => "help.tab.map";

        public override bool Scrolls => false;

        /// <summary>The wheel zooms by MapSpanStep tiles, out when turned towards the player (IMGUI's
        /// delta above 0, the Input System's below), kept in the settings.</summary>
        private void Zoom(int outward)
        {
            int span = Mathf.Clamp(MapSpan + (outward > 0 ? MapSpanStep : -MapSpanStep), MinMapSpan, MaxMapSpan);

            if (Scene.Settings.HelpMapSpan != span)
            {
                Scene.Settings.HelpMapSpan = span;
                Scene.Settings.Save();
            }
        }

        /// <summary>
        /// THE MAP TAB: a cut-out of the map around the
        /// character, in the original's look - the parchment, the discovered tiles, the notes -, kept
        /// up to date while the help is open. Only with the map carried, as the real one. Notes are
        /// only shown: they are written and erased on the real map alone.
        ///
        /// ON THE KIT: the map in the room left below the lines at whole screen pixels per map pixel (the placement
        /// of its pixel pass, PlaceMap), cut at the room's edges and at the sliding frame's; the wheel
        /// over it zooms.
        /// </summary>
        protected override void OnDrawKit(UWHelpKitFlow flow)
        {
            if (Scene.Session.Game.Facts.Help.ShowsWorldMap)
            {
                DrawSecondGame(flow);

                return;
            }

            UWGameUI ui = Scene.GameUi;

            if (ui == null)
            {
                flow.Line(UWText.T("help.map.title"), UWHelpLookEnum.Heading);
                flow.Line(UWText.T("help.map.no_level"), UWHelpLookEnum.Dim);

                return;
            }

            if (!ui.IsCarryingMap)
            {
                flow.Line(UWText.T("help.map.title"), UWHelpLookEnum.Heading);
                flow.Line(UWText.T("help.map.no_map"), UWHelpLookEnum.Dim);

                return;
            }

            flow.Line(UWText.F("help.map.level",
                Scene.LevelIndex + 1), UWHelpLookEnum.Dim);
            flow.Space(6f);

            Rect space = flow.Rest();

            if (space.width < 4f || space.height < 4f)
                return;

            UWKitRows kit = flow.Kit;
            float wheel = kit.WheelIn(space);

            if (wheel != 0f)
                Zoom(wheel < 0f ? 1 : -1);

            // The room in whole screen pixels, rounded as the IMGUI form rounds it (the flow's units are
            // the canvas', from the screen's top-left corner).
            float uiScale = _context.Scale;
            float left = Mathf.Round(space.x * uiScale);
            float top = Mathf.Round(space.y * uiScale);

            _pendingMapRect = new Rect(left, top, Mathf.Round(space.xMax * uiScale) - left, Mathf.Round(space.yMax * uiScale) - top);

            UWAutomapPictures map = ui.AutomapPictures;

            if (!PlaceMap(map, out Rect clip, out int scale, out float originX, out float originY))
                return;

            Rect clipUnits = Units(clip, uiScale);

            kit.BeginClipArea(clipUnits);
            kit.Fill(clipUnits, UWGuiTheme.Background);

            Texture2D parchment = map.GetParchment();

            if (parchment != null)
                kit.Picture(Units(new Rect(clip.x + originX, clip.y + originY, parchment.width * scale,
                    parchment.height * scale), uiScale), parchment);

            if (_mapTiles != null)
            {
                Vector2 tiles = UWAutomapPictures.TilesTopLeft;
                float size = UWAutomapPictures.TilesSize * scale;

                kit.Picture(Units(new Rect(clip.x + originX + (tiles.x * scale), clip.y + originY + (tiles.y * scale),
                    size, size), uiScale), _mapTiles);
            }

            foreach (UWAutomapPictures.Note note in map.GetNotes())
            {
                kit.Picture(Units(new Rect(clip.x + originX + (note.TopLeft.x * scale), clip.y + originY + (note.TopLeft.y * scale),
                    note.Texture.width * scale, note.Texture.height * scale), uiScale), note.Texture);
            }

            kit.EndClipArea();
        }

        /// <summary>The second game's map (UWHelpMapUw2).</summary>
        private readonly UWHelpMapUw2 _secondMap = new UWHelpMapUw2();

        private UWTilePos _secondBuiltAt;

        /// <summary>
        /// THE SECOND GAME'S MAP IN THE TAB: its level's whole map screen as UWMapScreenUw2
        /// composes it, the notes over it, placed and zoomed as the first game's cut-out (Place) at three pixels a
        /// tile. No map to carry: a level without a map says so.
        /// </summary>
        private void DrawSecondGame(UWHelpKitFlow flow)
        {
            UWDataImport.DataImport data = Scene.Data;

            if (Scene.Level == null)
            {
                flow.Line(UWText.T("help.map.title"), UWHelpLookEnum.Heading);
                flow.Line(UWText.T("help.map.no_level"), UWHelpLookEnum.Dim);

                return;
            }

            int level = Scene.LevelIndex + 1;

            if (!UWHelpMapUw2.HasMap(level))
            {
                flow.Line(UWText.T("help.map.title"), UWHelpLookEnum.Heading);
                flow.Line(UWText.T("help.map.no_map_uw2"), UWHelpLookEnum.Dim);

                return;
            }

            flow.Line(UWText.F("help.map.level", level), UWHelpLookEnum.Dim);
            flow.Space(6f);

            Rect space = flow.Rest();

            if (space.width < 4f || space.height < 4f)
                return;

            UWKitRows kit = flow.Kit;
            float wheel = kit.WheelIn(space);

            if (wheel != 0f)
                Zoom(wheel < 0f ? 1 : -1);

            float uiScale = _context.Scale;
            float left = Mathf.Round(space.x * uiScale);
            float top = Mathf.Round(space.y * uiScale);

            _pendingMapRect = new Rect(left, top, Mathf.Round(space.xMax * uiScale) - left, Mathf.Round(space.yMax * uiScale) - top);

            // Anew on another level, another tile or after the refresh time (the map fills from what is seen).
            // The player's square in the game, not the camera's.
            UWTilePos at = Scene.Session.PlayerState.TryGetSquare(out int tileX, out int tileY)
                ? new UWTilePos(tileX, tileY) : _secondBuiltAt;

            if (_secondMap.Picture == null || _secondMap.Level != level || at.X != _secondBuiltAt.X || at.Y != _secondBuiltAt.Y
                || Time.unscaledTime - _mapBuiltTime >= MapRefreshSeconds)
            {
                if (!_secondMap.Build(data, level))
                    return;

                _secondBuiltAt = at;
                _mapBuiltTime = Time.unscaledTime;
            }

            if (!Place(_secondMap.PlayerPixel, UWHelpMapUw2.TilePixels, out Rect clip, out int scale, out float originX, out float originY))
                return;

            Rect clipUnits = Units(clip, uiScale);
            Texture2D picture = _secondMap.Picture;

            kit.BeginClipArea(clipUnits);
            kit.Fill(clipUnits, UWGuiTheme.Background);
            kit.Picture(Units(new Rect(clip.x + originX, clip.y + originY, picture.width * scale,
                picture.height * scale), uiScale), picture);

            foreach (UWAutomapPictures.Note note in _secondMap.Notes)
            {
                kit.Picture(Units(new Rect(clip.x + originX + (note.TopLeft.x * scale), clip.y + originY + (note.TopLeft.y * scale),
                    note.Texture.width * scale, note.Texture.height * scale), uiScale), note.Texture);
            }

            kit.EndClipArea();
        }

        /// <summary>The second game's picture and notes go with the tab.</summary>
        public override void OnHidden()
        {
            base.OnHidden();
            _secondMap.Release();
        }

        /// <summary>A rectangle of screen pixels in the kit's units.</summary>
        private static Rect Units(Rect pixels, float scale)
        {
            return new Rect(pixels.x / scale, pixels.y / scale, pixels.width / scale, pixels.height / scale);
        }

        /// <summary>
        /// Where the map goes in its room (_pendingMapRect, screen pixels, moved out of the
        /// IMGUI form's pixel pass with its numbers): the room cut at the panel's left edge (clip), the
        /// whole pixels per map pixel (scale) and the parchment's corner inside the clip, centred on the
        /// character. False while there is nothing to draw. The tiles are built anew when the character
        /// moved or MapRefreshSeconds passed.
        /// </summary>
        private bool PlaceMap(UWAutomapPictures map, out Rect clip, out int scale, out float originX, out float originY)
        {
            clip = Rect.zero;
            scale = 1;
            originX = 0f;
            originY = 0f;

            if (!map.TryGetPlayerPixel(out Vector2 player))
                return false;

            if (_mapTiles == null || player != _mapBuiltAt || Time.unscaledTime - _mapBuiltTime >= MapRefreshSeconds)
            {
                _mapTiles = map.BuildTiles();
                _mapBuiltAt = player;
                _mapBuiltTime = Time.unscaledTime;
            }

            return Place(player, UWAutomapPictures.TilePixels, out clip, out scale, out originX, out originY);
        }

        /// <summary>The room cut at the panel's left edge (clip), the whole pixels per map pixel for the span of
        /// tiles tilePixels wide each, and the 320x200 screen's corner inside the clip, centred on player (both
        /// games' maps).</summary>
        private bool Place(Vector2 player, int tilePixels, out Rect clip, out int scale, out float originX, out float originY)
        {
            clip = Rect.zero;
            scale = 1;
            originX = 0f;
            originY = 0f;

            Vector2 playerPixel = player;
            float left = Mathf.Max(_pendingMapRect.x, _context.ClipPixels);

            clip = new Rect(left, _pendingMapRect.y, _pendingMapRect.xMax - left, _pendingMapRect.height);

            if (clip.width <= 0f || clip.height <= 0f)
                return false;

            scale = Mathf.Max(1, Mathf.RoundToInt(_pendingMapRect.width / (MapSpan * tilePixels)));
            originX = Mathf.Round(_pendingMapRect.center.x - left - (playerPixel.x * scale));
            originY = Mathf.Round((_pendingMapRect.height / 2f) - (playerPixel.y * scale));

            return true;
        }
    }
}
