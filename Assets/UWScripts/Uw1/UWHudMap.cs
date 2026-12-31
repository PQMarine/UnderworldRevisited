using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the full-screen automap with tiles, borders, doors, notes, paging and erasing".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudMap
    {
        private UWInput Input => _ui.Scene.Input;

        private readonly UWGameUI _ui;

        internal UWHudMap(UWGameUI ui)
        {
            _ui = ui;
            _notes = new UWMapNotesModel(
                level => _ui._uwData != null ? _ui._uwData.Session.World.GetMapNotes(level) : null, MeasureNote);
            _textEntry = new UWTextEntry(_ui.Scene.Input, OnMapTextInput);
        }

        // ------------------------------------------------- Full-screen map

        /// <summary>
        /// The map on the parchment, BLNKMAP.BYT.
        ///
        /// Text, compass rose, ERASE and CLOSE are already contained in the background picture - only
        /// the map itself is drawn.
        ///
        /// Tile size and origin: three pixels a tile, the cell of tile x/y at (3x + 7, 3y + 4)
        /// from the bottom, read in ovr092_48B. What the tiles show is UWAutomapView's, drawn for all
        /// three places that show the map by UWAutomapPictures.
        /// </summary>
        private const float MapLeft = UWAutomapView.BlockLeft;

        private const float MapTop = UWAutomapView.BlockTop;

        private const int MapTilesSize = UWAutomapView.BlockSize;

        /// <summary>The ink of the notes and the level number (UWClassicLayout.Map.s_noteColour).</summary>
        private static readonly Color32 s_noteColour = UWAutomapPictures.s_noteColour;

        /// <summary>The notes, the shown level page, the eraser and what a click does; this class keeps
        /// the screen, the pointer and the keyboard.</summary>
        private readonly UWMapNotesModel _notes;

        /// <summary>The note's typing - the text events and, where none arrive (Linux), the keys
        /// themselves.</summary>
        private readonly UWTextEntry _textEntry;

        internal RawImage _mapBackgroundImage;

        private RawImage _mapTilesImage;

        /// <summary>The level whose map should be shown - the one the character stands on.
        /// </summary>
        public int CurrentMapLevelIndex
        {
            get { return _ui.Scene.LevelIndex; }
        }

        public bool IsMapVisible
        {
            get { return _mapBackgroundImage != null && _mapBackgroundImage.gameObject.activeSelf; }
        }

        /// <summary>Shows the map of the given level. Returns false if the parchment or
        /// the map data are missing.</summary>
        public bool ShowMap(int levelIndex)
        {
            _notes.Show(levelIndex);

            BuildMapScreen();

            if (_mapBackgroundImage == null)
                return false;

            if (!BuildMapTiles(levelIndex))
                return false;

            RefreshMapLevelNumber(levelIndex);
            RefreshMapNotes();

            _mapBackgroundImage.gameObject.SetActive(true);
            _mapBackgroundImage.transform.SetAsLastSibling();

            SetMapModal(true);

            // THE WORLD STANDS WHILE THE MAP LIES OPEN, as the original's automap screen runs no physics (UWClockHolds.MapHold).
            _ui.Scene.Holds.Hold(UWClockHolds.MapHold);

            // With the map "Maps & Legends" plays (reference: map.cs).
            _ui.Scene.Audio.MusicUw1?.Request(UWMusicSelector.MapsAndLegendsTheme);

            // NO LEVEL LINE IN THE SCROLL: in the original, UseReadable_seg040_352B_19A8 ->
            // ShowMapAndOtherFullScreenUIs_ovr109_2FF -> OpenAutomap_ovr092_0 write nothing to the scroll.
            // "You are on the ... level" comes only from the compass, PrintCompassStatusMessage_seg024_32.
            // The level number stays on the map itself.
            return true;
        }

        public void HideMap()
        {
            // NOTHING is written here. The original writes notes and automap only when saving the
            // save game, and that is exactly where they are written in our version too (see
            // UWSavegameWriter).

            if (_mapBackgroundImage != null)
                _mapBackgroundImage.gameObject.SetActive(false);

            // Back to the level - or to Armed if the weapon is drawn (reference:
            // uimanager_map).
            _ui.Scene.Audio.MusicUw1?.ResumeAfterInterruption(_ui.Scene.Controller.IsFightMode);

            // The note being written is kept, the eraser put down.
            if (_notes.Close())
                AfterNoteEnded();

            SetMapModal(false);
            _ui.Scene.Holds.Release(UWClockHolds.MapHold);
        }

        /// <summary>Reports the open map as a modal window - then the character stands still
        /// and view as well as interaction pause.</summary>
        private void SetMapModal(bool open)
        {
            if (_ui._controlScheme == null)
                _ui._controlScheme = _ui.Scene.ControlScheme;

            if (_ui._controlScheme != null)
                _ui._controlScheme.SetUiModal("map", open);
        }

        /// <summary>
        /// The level number next to the baked-in word "Level".
        ///
        /// The word itself is in the background picture, only the number after it is drawn - and
        /// CENTRED, so that a two-digit number does not wander to the right.
        /// </summary>
        private const float MapLevelNumberCentre = UWClassicLayout.Map.LevelNumberCentre;

        private const float MapLevelNumberTop = UWClassicLayout.Map.LevelNumberTop;

        private RawImage _mapLevelImage;

        private int _mapLevelShown = -1;

        /// <summary>
        /// Where the number stands: on its column after the original's "Level" - and further right after a
        /// language's word that is wider (UWPictureWords writes it into the map, from its box's left edge): the
        /// number then keeps the English distance to the word's end ("Ebene" is 35 pixels in
        /// FONTCHAR, "Level" 29).
        /// </summary>
        private float LevelNumberCentre()
        {
            UWPictureWords words = _ui._uwData?.GameData.Textures?.Words;
            UWPictureWords.Box[] boxes = words?.BoxesOf(UWTexture.TextureTypes.BLNKMAP, 0);

            if (boxes == null || boxes.Length == 0 || boxes[0].TextId != LevelWordId)
                return MapLevelNumberCentre;

            string word = UWText.T(LevelWordId);
            UWFont font = words.FontOf(boxes[0]);

            if (word == UWText.English(LevelWordId) || font == null)
                return MapLevelNumberCentre;

            int englishEnd = boxes[0].X + UWPictureWords.LineWidth(font, UWText.English(LevelWordId), boxes[0].Spacing);
            int end = boxes[0].X + UWPictureWords.LineWidth(font, word, boxes[0].Spacing);

            return MapLevelNumberCentre + Mathf.Max(0, end - englishEnd);
        }

        /// <summary>The map's painted "Level" (UWPictureWords).</summary>
        private const string LevelWordId = "picture.map.level";

        private void RefreshMapLevelNumber(int levelIndex)
        {
            if (_mapBackgroundImage == null || _ui._uwData == null || levelIndex == _mapLevelShown)
                return;

            UWFont font = _ui._uwData.GameData.Fonts.Get(UWFonts.FontType.Big);

            if (font == null)
                return;

            _mapLevelShown = levelIndex;

            string text = (levelIndex + 1).ToString();

            if (_mapLevelImage == null)
            {
                GameObject levelNumberObject = new GameObject("MapLevelNumber", typeof(RectTransform), typeof(RawImage));
                levelNumberObject.transform.SetParent(_mapBackgroundImage.transform, false);

                RectTransform rect = (RectTransform)levelNumberObject.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                _mapLevelImage = levelNumberObject.GetComponent<RawImage>();
                _mapLevelImage.raycastTarget = false;
            }

            // As the original: from the left, centre minus half the width with the glyphs' spacing, in whole
            // pixels (AUTOMAP.C: 0x121 - string_width(num) / 2). Centring the tight picture would put "10" a
            // pixel right of the original's.
            int left = Mathf.RoundToInt(LevelNumberCentre()) - (font.MeasureText(text, 0, UWTextLayout.CharacterSpacing) / 2);

            ((RectTransform)_mapLevelImage.transform).anchoredPosition = new Vector2(left, -MapLevelNumberTop);

            // The previous level's number is given back to UWTextTextures, so its texture does not
            // stay behind on every level change.
            UWTextLabel.Get(_mapLevelImage).SetLine(font, text, UWTextRaster.TightWidth(font, text), s_noteColour, false,
                _ui.TextureFilterMode);
        }

        /// <summary>
        /// The labels on the map.
        ///
        /// Their position is stored as a SCREEN pixel in the save game, not as a tile - and Y counts from
        /// the bottom. Example: 104/162 on level 4 stands in the original at top centre.
        ///
        /// Written with font4x5p, the small font - in the original the letters are
        /// four pixels tall.
        ///
        /// Where each label stands and how wide it is comes from UWMapNotesModel.Layout - the same
        /// layout the help window's map tab and the modern minimap use (UWAutomapPictures.GetNotes).
        /// </summary>
        private System.Collections.Generic.List<RawImage> _mapNoteImages;

        private void RefreshMapNotes()
        {
            if (_mapBackgroundImage == null || _ui._uwData == null)
                return;

            if (_mapNoteImages == null)
                _mapNoteImages = new System.Collections.Generic.List<RawImage>();

            foreach (RawImage old in _mapNoteImages)
                UWTextLabel.Hide(old);

            UWFont font = _ui._uwData.GameData.Fonts.Get(UWFonts.FontType.Small);

            if (font == null)
                return;

            foreach (UWMapNotesModel.ShownNote note in _notes.Layout())
            {
                while (_mapNoteImages.Count <= note.Index)
                    _mapNoteImages.Add(null);

                if (_mapNoteImages[note.Index] == null)
                {
                    GameObject noteObject = new GameObject("MapNote" + note.Index,
                        typeof(RectTransform), typeof(RawImage));
                    noteObject.transform.SetParent(_mapBackgroundImage.transform, false);

                    RectTransform rect = (RectTransform)noteObject.transform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);

                    _mapNoteImages[note.Index] = noteObject.GetComponent<RawImage>();
                    _mapNoteImages[note.Index].raycastTarget = false;
                }

                RawImage image = _mapNoteImages[note.Index];
                UWTextLabel label = UWTextLabel.Get(image);

                // The label gives the previous text of the note back to UWTextTextures, so no
                // texture stays behind on every redraw.
                label.SetLine(font, note.Text, note.Width, s_noteColour, false, _ui.TextureFilterMode);

                Texture2D texture = label.Picture;

                if (texture == null)
                    continue;

                RectTransform noteRect = (RectTransform)image.transform;

                noteRect.anchoredPosition = new Vector2(note.Left, -note.Top);
            }

            // While writing, the quill stands right behind the text; a still empty line shows only
            // the quill.
            if (_notes.TryGetQuill(out int quillLeft, out int quillTop))
                RefreshMapWriteQuill(quillLeft, quillTop);
        }

        private void BuildMapScreen()
        {
            if (_mapBackgroundImage != null || _ui._gameFrame == null || _ui._uwData == null)
                return;

            // Through GetTextureByType: the map's words in the language (UWPictureWords).
            UWTexture source = _ui._uwData.GameData.Textures.BitmapFiles.ContainsKey(UWTexture.TextureTypes.BLNKMAP)
                ? _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.BLNKMAP, 0) : null;

            if (source == null)
                return;

            GameObject mapScreenObject = new GameObject("MapScreen", typeof(RectTransform), typeof(RawImage));
            mapScreenObject.transform.SetParent(_ui._gameFrame, false);

            RectTransform rect = (RectTransform)mapScreenObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(UWHudPanel.FrameWidth, UWHudPanel.FrameHeight);

            Texture2D texture = UWTextureFactory.FromTexture(source, _ui.TextureFilterMode, "UWHudMap map screen", TextureWrapMode.Clamp);

            _mapBackgroundImage = mapScreenObject.GetComponent<RawImage>();
            _mapBackgroundImage.texture = texture;
            _mapBackgroundImage.raycastTarget = false;

            GameObject tiles = new GameObject("MapTiles", typeof(RectTransform), typeof(RawImage));
            tiles.transform.SetParent(mapScreenObject.transform, false);

            RectTransform tileRect = (RectTransform)tiles.transform;
            tileRect.anchorMin = new Vector2(0f, 1f);
            tileRect.anchorMax = new Vector2(0f, 1f);
            tileRect.pivot = new Vector2(0f, 1f);
            tileRect.anchoredPosition = new Vector2(MapLeft, -MapTop);
            tileRect.sizeDelta = new Vector2(MapTilesSize, MapTilesSize);

            _mapTilesImage = tiles.GetComponent<RawImage>();
            _mapTilesImage.raycastTarget = false;

            mapScreenObject.SetActive(false);
        }

        /// <summary>
        /// Draws the discovered tiles.
        ///
        /// One byte per tile: at the bottom the tile type, at the top the display type. In UW1
        /// top 1 means water, 2 lava, 4 door, 9 and 10 bridge, 12 stairs - DIFFERENT from
        /// uw-formats.txt, which has the Underworld 2 version. A tile type above 9 means
        /// undiscovered; there the parchment stays visible.
        ///
        /// The colours are taken over from the reference, which took them from the original.
        /// </summary>
        private bool BuildMapTiles(int levelIndex)
        {
            if (_mapTilesImage == null)
                return false;

            if (_mapTiles == null)
                _mapTiles = new byte[UWAutomapView.BufferLength];

            // The discovered tiles and, on the level the character stands on, his mark - drawn as
            // for the help window's map tab and the modern minimap (UWAutomapView).
            _ui.AutomapPictures.Compose(_mapTiles, levelIndex, true);

            if (_mapTilesTexture == null)
                _mapTilesTexture = UWTextureFactory.Upload(_mapTiles, MapTilesSize, MapTilesSize, _ui.TextureFilterMode,
                    TextureWrapMode.Clamp, "UWHudMap map tiles");
            else
                UWTextureFactory.Reupload(_mapTilesTexture, _mapTiles);

            _mapTilesImage.texture = _mapTilesTexture;

            return true;
        }

        private byte[] _mapTiles;

        private Texture2D _mapTilesTexture;

        /// <summary>The CLOSE button at bottom right on the parchment, estimated on the background
        /// picture. A click on it closes the map.</summary>
        private static readonly Rect s_mapCloseRect = ToRect(UWClassicLayout.Map.Close);

        private static Rect ToRect(UWRectInt rect)
        {
            return new Rect(rect.X, rect.Y, rect.Width, rect.Height);
        }

        /// <summary>The pointers of the map view from CURSORS.GR: 12 is the flat-lying
        /// quill, 13 the eraser stone - the same one that is also depicted on the parchment.</summary>
        internal const int MapQuillCursor = 12;

        internal const int MapEraseCursor = 13;

        /// <summary>string_width of the notes' small font: the sum of the glyph widths.</summary>
        private int MeasureNote(string text)
        {
            return UWAutomapPictures.MeasureNote(_ui._uwData != null ? _ui._uwData.GameData.Fonts.Get(UWFonts.FontType.Small) : null, text);
        }

        /// <summary>
        /// The upright quill that sticks to the right of the text while writing.
        ///
        /// CURSORS.GR 14 - the same quill as when pointing, only steeper. It moves on with every
        /// character in the original, so it hangs on the text end and not
        /// on the mouse pointer.
        /// </summary>
        private const int MapWriteCursor = 14;

        private RawImage _mapWriteQuillImage;

        /// <summary>
        /// Where the quill stands: its lower left corner, the tip, at the text's end, its lowest row
        /// UWClassicLayout.Map.WritingQuillRowsBelowTop rows below the text's top - the row above
        /// the clicked one, where the original puts it (AUTOMAP.C mouse_putxy(curx + 10, my + 0x12)
        /// with the picture's middle as the hot spot).
        /// </summary>
        private void RefreshMapWriteQuill(float left, float top)
        {
            if (_mapBackgroundImage == null || _ui.PointerCursor.Pictures == null
                || MapWriteCursor >= _ui.PointerCursor.Pictures.Count)
                return;

            if (_mapWriteQuillImage == null)
            {
                GameObject quillObject = new GameObject("MapWriteQuill", typeof(RectTransform), typeof(RawImage));
                quillObject.transform.SetParent(_mapBackgroundImage.transform, false);

                RectTransform quillRect = (RectTransform)quillObject.transform;
                quillRect.anchorMin = new Vector2(0f, 1f);
                quillRect.anchorMax = new Vector2(0f, 1f);
                quillRect.pivot = new Vector2(0f, 0f);

                _mapWriteQuillImage = quillObject.GetComponent<RawImage>();
                _mapWriteQuillImage.raycastTarget = false;
                _mapWriteQuillImage.texture = _ui.PointerCursor.Pictures[MapWriteCursor];
                _mapWriteQuillImage.SetNativeSize();
            }

            ((RectTransform)_mapWriteQuillImage.transform).anchoredPosition = new Vector2(
                left,
                -(top + UWClassicLayout.Map.WritingQuillRowsBelowTop));

            _mapWriteQuillImage.enabled = true;
            _mapWriteQuillImage.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Writing a note.
        ///
        /// A click with the quill on the parchment sets the start, then you type. The
        /// line holds 46 characters - measured on the original, although the field has 50 bytes. Enter
        /// finishes the line, Escape keeps it too and closes the map (see UpdateMapWriting).
        ///
        /// The position is stored as a SCREEN pixel, with Y from the bottom - just as the save game
        /// keeps it. The note's text, its length and the click that starts it are UWMapNotesModel's.
        /// </summary>
        internal bool IsWritingNote => _notes.IsWriting;

        /// <summary>The eraser is armed: the pointer is the eraser stone (UWGameUI's cursor).</summary>
        internal bool IsErasing => _notes.IsErasing;

        /// <summary>A note has started at the click.</summary>
        private void AfterNoteStarted()
        {
            // While writing, the quill sticks to the text and no longer follows the mouse.
            // The system pointer therefore goes away, the quill is drawn by us.
            Input.Pointer.IsShown = false;

            _textEntry.Begin();

            // Draw ONLY here: the quill depends on the writing state, and that is set one line
            // earlier.
            RefreshMapNotes();
        }

        private void EndMapNote(bool keep)
        {
            if (_notes.End(keep))
                AfterNoteEnded();
        }

        /// <summary>The note being written has ended - kept, or dropped when empty.</summary>
        private void AfterNoteEnded()
        {
            Input.Pointer.IsShown = true;

            if (_mapWriteQuillImage != null)
                _mapWriteQuillImage.enabled = false;

            _textEntry.End();

            RefreshMapNotes();
        }

        private void OnMapTextInput(char letter)
        {
            if (_notes.Type(letter))
                RefreshMapNotes();
        }

        /// <summary>Backspace, Enter and Escape; the characters themselves come via onTextInput,
        /// and where none come (Linux) from the keys (UWTextEntry.ReadKeys).</summary>
        private bool UpdateMapWriting()
        {
            if (!_notes.IsWriting)
                return false;

            if (!Input.HasKeyboard)
                return true;

            // Escape takes over the text AND closes the map immediately in the original,
            // so it does not discard.
            if (_ui.Scene.InputLayers.Takes(UWInputLayer.MapNote))
            {
                EndMapNote(true);
                HideMap();

                return true;
            }

            if (UWTextEntry.EnterPressed)
            {
                EndMapNote(true);

                return true;
            }

            if (UWTextEntry.BackspacePressed && _notes.Backspace())
                RefreshMapNotes();

            // Where no text events arrive (Linux), the keys themselves (UWTypedKeys) - the four other
            // text inputs always read them.
            _textEntry.ReadKeys();

            return true;
        }

        /// <summary>As long as the map is open, nothing happens in the world. The click on CLOSE
        /// closes it. What a click does is UWMapNotesModel.Click's.</summary>
        internal void Update()
        {
            if (!IsMapVisible)
                return;

            // While writing, the keyboard belongs to the line.
            bool writing = UpdateMapWriting();

            // The classic scheme's Escape; the modern one's back press is the hotkeys' (UWHotkeys group 1).
            if (_ui.Scene.InputLayers.Takes(UWInputLayer.ClassicMap, UWBackKey.Escape))
            {
                HideMap();

                return;
            }

            if (!Input.Pointer.HasMouse)
                return;

            bool left = Input.Mouse.LeftPressed;
            bool right = Input.Mouse.RightPressed;

            if (!left && !right)
                return;

            Vector2 local;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)_mapBackgroundImage.transform,
                Input.Pointer.Position, null, out local))
                return;

            // While writing at the start of the frame, any click only ends the note - also when Enter
            // ended it in this very frame.
            if (writing)
            {
                EndMapNote(true);

                return;
            }

            // Both buttons alike, as in the original: the parchment's y counts
            // from the top.
            switch (_notes.Click(local.x, -local.y))
            {
                case UWMapNotesModel.ClickEnum.NoteEnded:
                    AfterNoteEnded();
                    break;

                case UWMapNotesModel.ClickEnum.Erased:
                    RefreshMapNotes();
                    break;

                case UWMapNotesModel.ClickEnum.Paged:
                    BuildMapTiles(_notes.ShownLevel);
                    RefreshMapLevelNumber(_notes.ShownLevel);
                    RefreshMapNotes();
                    break;

                case UWMapNotesModel.ClickEnum.Close:
                    HideMap();
                    break;

                case UWMapNotesModel.ClickEnum.NoteStarted:
                    AfterNoteStarted();
                    break;
            }
        }
    }
}
