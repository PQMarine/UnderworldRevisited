using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S MINIMAP PICTURES (IUWMinimapPictures): the whole map screen as the big map
    /// and the help's map tab compose it (UWHelpMapUw2, UWMapScreenUw2.ComposeScreen: the blank map with the seen tiles, in
    /// the map's palette), without the map's arrow - the minimap draws its own - and the notes in the map's ink. The
    /// character's pixel is worked out anew at every ask (UWMapScreenUw2.PlayerPixelNow), so the minimap sees each step.
    /// </summary>
    public sealed class UWAutomapPicturesUw2 : IUWMinimapPictures
    {
        private readonly UWGameScreenUw2 _screen;

        private readonly UWHelpMapUw2 _map = new UWHelpMapUw2();

        public UWAutomapPicturesUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        public Rect TilesRect => new Rect(0f, 0f, UWScreenUi.ScreenWidth, UWScreenUi.ScreenHeight);

        public bool TryGetPlayerPixel(out Vector2 pixel)
        {
            return UWMapScreenUw2.PlayerPixelNow(_screen.Data, out pixel);
        }

        public Texture2D BuildTiles(bool playerMark)
        {
            DataImport data = _screen.Data;

            if (data == null || !_map.Build(data, _screen.Scene.LevelIndex + 1, playerMark))
                return null;

            return _map.Picture;
        }

        /// <summary>None: the tiles' picture is the whole map screen.</summary>
        public Texture2D GetParchment()
        {
            return null;
        }

        /// <summary>The notes the last BuildTiles laid out (UWHelpMapUw2: the small font, the map's ink).</summary>
        public List<UWAutomapPictures.Note> GetNotes()
        {
            return _map.Notes;
        }
    }
}
