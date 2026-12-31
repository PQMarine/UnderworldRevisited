using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The map's pictures as textures: the tiles of a level, the blank
    /// parchment, the notes. What they show is UWAutomapView's and UWMapNotesModel's (engine-free);
    /// this class only finds the level, the character's tile and the font and uploads the result. It
    /// serves the classic map (UWHudMap, also the modern scheme's big map), the help window's map tab
    /// and the modern minimap.
    /// Owned by UWGameUI (AutomapPictures). The first game's answer to the minimap (IUWMinimapPictures),
    /// the second game's is UWAutomapPicturesUw2.
    /// </summary>
    public sealed class UWAutomapPictures : IUWMinimapPictures
    {
        private readonly UWGameUI _ui;

        internal UWAutomapPictures(UWGameUI ui)
        {
            _ui = ui;
        }

        /// <summary>The ink of the notes and the level number (UWClassicLayout.Map.s_noteColour).</summary>
        internal static readonly Color32 s_noteColour = new Color32(UWClassicLayout.Map.NoteColour.R,
            UWClassicLayout.Map.NoteColour.G, UWClassicLayout.Map.NoteColour.B, UWClassicLayout.Map.NoteColour.A);

        // The seed of the map's random steps is the run's one (UWProgramRun.MapSeed, both games'): the
        // same on every redraw and every opening of the map, in all three places that show it.

        /// <summary>Where the tiles sit on the 320x200 map screen (top-left, screen pixels).</summary>
        internal static Vector2 TilesTopLeft => new Vector2(UWAutomapView.BlockLeft, UWAutomapView.BlockTop);

        /// <summary>The side of the tiles' block in map screen pixels.</summary>
        internal const int TilesSize = UWAutomapView.BlockSize;

        /// <summary>How large one tile is, in map screen pixels.</summary>
        internal const int TilePixels = UWAutomapView.TileSize;

        /// <summary>The tiles' block on the map screen (IUWMinimapPictures).</summary>
        public Rect TilesRect => new Rect(TilesTopLeft.x, TilesTopLeft.y, TilesSize, TilesSize);

        /// <summary>
        /// The level's map into rgba (UWAutomapView.BufferLength bytes, bottom row first): the
        /// discovered tiles and - with playerMark, on the level the character really stands on - his
        /// mark.
        /// </summary>
        internal void Compose(byte[] rgba, int levelIndex, bool playerMark)
        {
            // The player's square in the game, not the drawn body's.
            int tileX = -1;
            int tileY = -1;
            bool mark = playerMark && levelIndex == _ui.Scene.LevelIndex && _ui.Scene.Session.PlayerState.TryGetSquare(out tileX, out tileY);
            UWTilePos tile = mark ? new UWTilePos(tileX, tileY) : default(UWTilePos);

            List<UWLevel> levels = _ui._uwData?.Session.World.Levels;
            UWLevel level = levels != null && levelIndex >= 0 && levelIndex < levels.Count ? levels[levelIndex] : null;

            UWAutomapView.Compose(rgba, _ui._uwData?.GameData, level, levelIndex, _ui.Scene.Program.MapSeed, UWColourVision.Filter, mark, tile.X, tile.Y);
        }

        /// <summary>The tiles with the player's mark [1] and without [0] - each a texture of its own,
        /// as the help's map tab and the modern minimap both hold theirs.</summary>
        private readonly Texture2D[] _tiles = new Texture2D[2];

        private readonly byte[][] _tilePixels = new byte[2][];

        /// <summary>The discovered tiles of the level the character stands on, freshly drawn into the
        /// texture of this kind (the map's own stays untouched). playerMark: the original's cross
        /// where the character stands - the modern minimap leaves it out, its arrow says it.</summary>
        public Texture2D BuildTiles(bool playerMark = true)
        {
            int kind = playerMark ? 1 : 0;

            if (_tilePixels[kind] == null)
                _tilePixels[kind] = new byte[UWAutomapView.BufferLength];

            Compose(_tilePixels[kind], _ui.Scene.LevelIndex, playerMark);

            if (_tiles[kind] == null)
                _tiles[kind] = UWTextureFactory.Upload(_tilePixels[kind], UWAutomapView.BlockSize, UWAutomapView.BlockSize,
                    FilterMode.Point, TextureWrapMode.Clamp, "UWAutomapPictures tiles");
            else
                UWTextureFactory.Reupload(_tiles[kind], _tilePixels[kind]);

            return _tiles[kind];
        }

        private Texture2D _parchment;

        /// <summary>The blank map (BLNKMAP.GR, 320x200) as a texture of its own, for the help
        /// window's map tab and the modern minimap.</summary>
        public Texture2D GetParchment()
        {
            if (_parchment != null || _ui._uwData == null)
                return _parchment;

            // Through GetTextureByType: the map's words in the language (UWPictureWords).
            UWTexture source = _ui._uwData.GameData.Textures.BitmapFiles.ContainsKey(UWTexture.TextureTypes.BLNKMAP)
                ? _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.BLNKMAP, 0) : null;

            if (source == null)
                return null;

            _parchment = UWTextureFactory.FromTexture(source, FilterMode.Point, "UWAutomapPictures parchment", TextureWrapMode.Clamp);

            return _parchment;
        }

        /// <summary>One note of the map as the help window and the minimap draw it: the rendered text
        /// and its top-left corner on the 320x200 map screen.</summary>
        public struct Note
        {
            public Texture2D Texture;
            public Vector2 TopLeft;
        }

        private readonly List<Note> _notes = new List<Note>();

        /// <summary>The notes' texts, held from UWTextTextures.</summary>
        private readonly List<UWTextTextures.Handle> _noteTexts = new List<UWTextTextures.Handle>();

        private readonly List<UWMapNotesModel.ShownNote> _layout = new List<UWMapNotesModel.ShownNote>();

        private string _notesKey;

        /// <summary>The notes of the level the character stands on, rendered as on the map (small
        /// font, dark brown), laid out by UWMapNotesModel. Only rebuilt when a note changed. Read-only -
        /// notes are written and erased on the real map alone.</summary>
        public List<Note> GetNotes()
        {
            if (_ui._uwData == null)
                return _notes;

            int level = _ui.Scene.LevelIndex;
            List<UWLevel.MapNote> notes = _ui._uwData.Session.World.GetMapNotes(level);
            string key = UWMapNotesModel.Key(level, notes);

            if (key == _notesKey)
                return _notes;

            _notesKey = key;

            foreach (UWTextTextures.Handle old in _noteTexts)
                UWTextTextures.Release(old);

            _noteTexts.Clear();
            _notes.Clear();

            UWFont font = _ui._uwData.GameData.Fonts.Get(UWFonts.FontType.Small);

            if (notes == null || font == null)
                return _notes;

            UWMapNotesModel.Layout(notes, text => MeasureNote(font, text), _layout);

            foreach (UWMapNotesModel.ShownNote note in _layout)
            {
                // The same picture the map's label asks for (UWHudMap.RefreshMapNotes): the note's text
                // in the small font, in the note ink, as wide as the label.
                UWTextTextures.Handle text = UWTextTextures.Acquire(font, new[] { note.Text }, note.Width,
                    new[] { s_noteColour }, UWTextRaster.ColoursEnum.Codes, false, FilterMode.Point);

                if (text == null)
                    continue;

                _noteTexts.Add(text);
                _notes.Add(new Note
                {
                    Texture = text.Texture,
                    TopLeft = new Vector2(note.Left, note.Top)
                });
            }

            return _notes;
        }

        /// <summary>The middle of the character's tile on the 320x200 map screen (top-left
        /// origin), or false when there is no level.</summary>
        public bool TryGetPlayerPixel(out Vector2 pixel)
        {
            pixel = Vector2.zero;

            // The player's square in the game, not the drawn body's.
            if (!_ui.Scene.Session.PlayerState.TryGetSquare(out int tileX, out int tileY))
                return false;

            UWAutomapView.PlayerPixel(tileX, tileY, out float x, out float y);
            pixel = new Vector2(x, y);

            return true;
        }

        /// <summary>string_width of the notes' small font: the sum of the glyph widths.</summary>
        internal static int MeasureNote(UWFont font, string text)
        {
            return font != null ? font.MeasureText(text, 0, UWFontRenderer.CharacterSpacing) : 0;
        }
    }
}
