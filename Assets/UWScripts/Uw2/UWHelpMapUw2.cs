using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE HELP'S MAP TAB ON THE SECOND GAME: the first game's tab asks its UWGameUI whether a map is carried and draws
    /// its automap pictures. The second game's map has no map to carry - a level with a map opens (UWAutomapScreenUw2.HasMap) - and its picture is the
    /// whole map screen as UWMapScreenUw2 composes it: the blank map, the seen tiles three pixels a tile, the gem and
    /// the arrow (UWMapScreenUw2.ComposeScreen). The notes as on that screen, in its small font and ink, only shown -
    /// they are written on the map itself. Built anew when the player moved or the refresh time passed, as the first
    /// game's tab does.
    /// </summary>
    public sealed class UWHelpMapUw2
    {
        /// <summary>One map tile in pixels of the 320x200 screen (UWMapScreenUw2's arrow steps).</summary>
        public const int TilePixels = 3;

        private Texture2D _picture;

        private int _pictureLevel = -1;

        private Vector2 _player;

        private readonly List<UWAutomapPictures.Note> _notes = new List<UWAutomapPictures.Note>();

        private readonly List<UWTextTextures.Handle> _noteTexts = new List<UWTextTextures.Handle>();

        private readonly List<UWMapNotesModel.ShownNote> _layout = new List<UWMapNotesModel.ShownNote>();

        private string _notesKey;

        public Texture2D Picture => _picture;

        /// <summary>The middle of the player's place on the screen, from the top-left.</summary>
        public Vector2 PlayerPixel => _player;

        internal List<UWAutomapPictures.Note> Notes => _notes;

        /// <summary>Whether the level has a map at all (the second game's levels without one, such as the Void's).</summary>
        public static bool HasMap(int level)
        {
            return UWAutomapScreenUw2.HasMap(level);
        }

        /// <summary>The picture and the notes of the character's level (1-based) anew; false without them. playerMark: the map's
        /// arrow where the character stands (the modern minimap draws its own, UWAutomapPicturesUw2).</summary>
        public bool Build(DataImport data, int level, bool playerMark = true)
        {
            byte[] screen = UWMapScreenUw2.ComposeScreen(data, level, level, out Vector2 player, playerMark);

            if (screen == null)
                return false;

            _picture = UWMapScreenUw2.UploadScreen(data, screen, _picture, "UW2 help map");
            _player = player;
            _pictureLevel = level;
            BuildNotes(data, level);

            return true;
        }

        /// <summary>The level the picture shows, -1 before the first.</summary>
        public int Level => _pictureLevel;

        /// <summary>The notes as the map shows them (UWMapNotesModel's layout, the small font, the map's ink); only
        /// rebuilt when a note changed.</summary>
        private void BuildNotes(DataImport data, int level)
        {
            List<UWLevel.MapNote> notes = data.Session.World.GetMapNotes(level - 1);
            string key = UWMapNotesModel.Key(level - 1, notes);

            if (key == _notesKey)
                return;

            _notesKey = key;
            ReleaseNotes();

            UWFont font = data.GameData.Fonts != null ? data.GameData.Fonts.Get(UWFonts.FontType.Small) : null;

            if (notes == null || font == null)
                return;

            UWMapNotesModel.Layout(notes, text => UWAutomapPictures.MeasureNote(font, text), _layout);

            Color32 ink = UWMapScreenUw2.InkOf(data);

            foreach (UWMapNotesModel.ShownNote note in _layout)
            {
                UWTextTextures.Handle text = UWTextTextures.Acquire(font, new[] { note.Text }, note.Width,
                    new[] { ink }, UWTextRaster.ColoursEnum.Codes, false, FilterMode.Point);

                if (text == null)
                    continue;

                _noteTexts.Add(text);
                _notes.Add(new UWAutomapPictures.Note
                {
                    Texture = text.Texture,
                    TopLeft = new Vector2(note.Left, note.Top)
                });
            }
        }

        private void ReleaseNotes()
        {
            foreach (UWTextTextures.Handle old in _noteTexts)
                UWTextTextures.Release(old);

            _noteTexts.Clear();
            _notes.Clear();
        }

        /// <summary>Everything made goes (the tab's window closes).</summary>
        public void Release()
        {
            ReleaseNotes();
            _notesKey = null;

            if (_picture != null)
                Object.Destroy(_picture);

            _picture = null;
            _pictureLevel = -1;
        }
    }
}
