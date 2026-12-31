using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S MAP, as Underworld Exhumed's uw2 ui/AUTOMAP.C draws it:
    /// BYT.ARK's screen 0 in palette 1, every seen tile three pixels a tile (UWAutomapPainter with the second
    /// game's byte), the gem with the worlds visited and the world shown, the player's arrow on the own level,
    /// the number in the world. The picture is built as palette indices, as the original draws into its
    /// screen, and only then turned into colours. Its input is UWAutomapScreenUw2's.
    ///
    /// The notes are the first game's (UWMapNotesModel, UWMapNoteRules, the same in ManageDungeonMap but for
    /// where a note starts); the clicks that reach them are this screen's. The pointer is the game screen's,
    /// which shows PointerTexture while the map lies open (UWGameScreenUw2.MapPointer): the whole screen runs
    /// on the map's palette, so the cursors do too. The level it opens on and the arrow ask UWAutomapStateUw2:
    /// the automap can be off.
    /// </summary>
    public sealed class UWMapScreenUw2 : UWSceneBehaviour
    {
        public bool IsOpen { get; private set; }

        /// <summary>A note is being typed: the keys are the note's.</summary>
        public bool IsWriting { get; private set; }

        /// <summary>The eraser is on the pointer: the next click erases.</summary>
        public bool IsErasing { get; private set; }

        private DataImport _data;

        private Canvas _canvas;

        private RectTransform _frame;

        private RawImage _picture;

        private RawImage _quill;

        private RawImage _levelNumber;

        private readonly System.Collections.Generic.List<RawImage> _noteImages = new System.Collections.Generic.List<RawImage>();

        private UWMapNotesModel _notes;

        private UWTextEntry _textEntry;

        private Texture2D _texture;

        /// <summary>The pen and the eraser in the map's palette at the pointer's scale.</summary>
        private readonly Texture2D[] _pointers = new Texture2D[2];

        private int _pointerScale;

        /// <summary>The original's level number shown, 1 to 80.</summary>
        private int _level;

        /// <summary>Opens on the player's own level.</summary>
        public void Open(DataImport data)
        {
            _data = data;

            if (_data == null)
                return;

            EnsureCanvas();
            ReleasePointers();
            _canvas.gameObject.SetActive(true);

            // A walking theme of the world unless one plays (AUTOMAP.C:101; UW2 plan phase 5 part A).
            UWMusicDirectorUw2 music = Scene.Audio.MusicUw2;

            if (music != null && !UWMusicSelectorUw2.IsWalking(music.CurrentTheme))
                music.Walking(UWMusicSelectorUw2.PickFirst, true);

            IsOpen = true;
            Show(PlayerFile(Scene.Session)?.Automap.OpeningLevel(Scene.LevelIndex + 1) ?? Scene.LevelIndex + 1);
        }

        public void Close()
        {
            if (!IsOpen)
                return;

            EndNote();
            PlayerFile(Scene.Session)?.Automap.LeaveMap(_level);
            IsErasing = false;
            IsOpen = false;

            if (_canvas != null)
                _canvas.gameObject.SetActive(false);

            // The weapon drawn: the armed theme again (AUTOMAP.C:232).
            if (Scene.Controller.IsFightMode)
                Scene.Audio.MusicUw2?.RequestNow(UWMusicSelectorUw2.ArmedTheme);
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.MapNote, () => IsWriting);
            JoinInput(UWInputLayer.ClassicMap, () => IsOpen && !Uw2.IsModernScheme);
            JoinInput(UWInputLayer.ModernMap, () => IsOpen && Uw2.IsModernScheme);
        }

        private void OnDestroy()
        {
            IsOpen = false;
            IsWriting = false;
            ReleasePointers();
        }

        /// <summary>The pointer's picture, scale screen pixels a pixel: the pen, or the eraser on the pointer.</summary>
        public Texture2D PointerTexture(int scale)
        {
            if (_pointerScale != scale)
            {
                ReleasePointers();
                _pointerScale = scale;
            }

            int at = IsErasing ? 1 : 0;

            if (_pointers[at] == null)
            {
                Texture2D picture = InMapPalette(IsErasing ? UWClassicLayoutUw2.Map.EraserCursor : UWClassicLayoutUw2.Map.PenCursor);

                if (picture == null)
                    return null;

                _pointers[at] = UWPointerCursor.ScalePicture(picture, scale, 1f, TextureWrapMode.Clamp, "UW2 map pointer");
                Destroy(picture);
            }

            return _pointers[at];
        }

        private void ReleasePointers()
        {
            for (int at = 0; at < _pointers.Length; at++)
            {
                if (_pointers[at] != null)
                    Destroy(_pointers[at]);

                _pointers[at] = null;
            }
        }

        /// <summary>A picture of CURSORS.GR in the map's palette, colour 0 clear.</summary>
        private Texture2D InMapPalette(int cursor)
        {
            UWTexture picture = Picture(UWTexture.TextureTypes.CURSORS, cursor);

            if (picture == null)
                return null;

            byte[] indices = picture.GetMainPaletteIndices();
            int width = picture.Width;
            int height = picture.Height;
            int palette = UWScreensUw2.PaletteOf(UWScreensUw2.ScreenEnum.Automap);
            Color32[] pixels = new Color32[width * height];

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    byte index = indices[(row * width) + column];
                    Color32 colour = UWColourVision.Apply(UWScreenUi.GetColour(_data.GameData.Palettes, palette, index));

                    colour.a = index != 0 ? (byte)255 : (byte)0;
                    pixels[((height - 1 - row) * width) + column] = colour;
                }
            }

            return UWTextureFactory.FromColours(pixels, width, height, FilterMode.Point, TextureWrapMode.Clamp, "UW2 map cursor " + cursor);
        }

        private void Update()
        {
            if (!IsOpen)
                return;

            Rect screen = UWScreenUi.ScreenRectOf(_picture);

            if (screen.width <= 0f || screen.height <= 0f)
                return;

            if (IsWriting)
            {
                UpdateWriting();

                return;
            }

            Vector2 at = Input.Pointer.Position;
            int x = Mathf.FloorToInt((at.x - screen.xMin) / screen.width * UWScreenUi.ScreenWidth);
            int y = Mathf.FloorToInt((at.y - screen.yMin) / screen.height * UWScreenUi.ScreenHeight);

            // The classic scheme's Escape; the modern one's back press is the hotkeys' (UWHotkeys group 1).
            if (Scene.InputLayers.Takes(UWInputLayer.ClassicMap, UWBackKey.Escape))
            {
                Close();

                return;
            }

            // Either button acts (ManageDungeonMap: any command below 4).
            if (Input.Mouse.LeftPressed || Input.Mouse.RightPressed)
                Click(x, y);
        }

        /// <summary>The keys of the note: Enter or a click ends it, Escape keeps it too and closes the map.</summary>
        private void UpdateWriting()
        {
            // The input layer MapNote's, as the first game's note (UWHudMap.UpdateMapWriting).
            if (Scene.InputLayers.Takes(UWInputLayer.MapNote))
            {
                Close();

                return;
            }

            if (UWTextEntry.EnterPressed || Input.Mouse.LeftPressed || Input.Mouse.RightPressed)
            {
                EndNote();

                return;
            }

            if (UWTextEntry.BackspacePressed && _notes.Backspace())
                ShowNotes();

            _textEntry.ReadKeys();
        }

        private void OnTyped(char typed)
        {
            if (_notes.Type(typed))
                ShowNotes();
        }

        /// <summary>The note being typed ends, kept if it holds text. While typing the quill hangs on the text's
        /// end, not on the mouse.</summary>
        private void EndNote()
        {
            if (!_notes.End(true))
                return;

            IsWriting = false;
            Input.Pointer.IsShown = true;
            _textEntry.End();
            ShowNotes();
        }

        private void Click(int x, int y)
        {
            // The eraser takes the next click, wherever it lands, and is put down again.
            if (IsErasing)
            {
                IsErasing = false;

                // From the point leftwards, the nearest column first (EraserReachLeft, as in the original).
                for (int left = 0; left <= UWClassicLayoutUw2.Map.EraserReachLeft; left++)
                {
                    if (_notes.EraseAt(x - left, y - UWClassicLayoutUw2.Map.EraserRowsBelow))
                    {
                        ShowNotes();

                        break;
                    }
                }

                return;
            }

            switch (UWAutomapScreenUw2.ClickAt(x, y, out int gem))
            {
                case UWAutomapScreenUw2.ClickEnum.Note:
                    if (_notes.Begin(x + UWClassicLayoutUw2.Map.NoteOffset, y + UWClassicLayoutUw2.Map.NoteOffset))
                    {
                        IsWriting = true;
                        Input.Pointer.IsShown = false;
                        _textEntry.Begin();
                        ShowNotes();
                    }

                    break;

                case UWAutomapScreenUw2.ClickEnum.Erase:
                    IsErasing = true;
                    break;

                case UWAutomapScreenUw2.ClickEnum.Close:
                    Close();
                    break;

                case UWAutomapScreenUw2.ClickEnum.PreviousLevel:
                    Show(UWAutomapScreenUw2.Previous(_level));
                    break;

                case UWAutomapScreenUw2.ClickEnum.NextLevel:
                    Show(UWAutomapScreenUw2.Next(_level));
                    break;

                case UWAutomapScreenUw2.ClickEnum.Gem:
                    Show(UWAutomapScreenUw2.InWorld(_level, gem));
                    break;
            }
        }

        /// <summary>ShowAutoMapLevel: the screen of the level, built in palette indices.</summary>
        private void Show(int level)
        {
            _level = level;
            _notes.Show(level - 1);

            byte[] screen = ComposeScreen(_data, level, OwnLevel(), out _);

            if (screen == null)
                return;

            Upload(screen);
            ShowNotes();
            ShowLevelNumber(level);
        }

        /// <summary>The level the character is on, 1-based.</summary>
        private int OwnLevel()
        {
            return Scene.LevelIndex + 1;
        }

        /// <summary>
        /// THE MAP'S PICTURE AS PALETTE INDICES, top row first: BYT.ARK's blank map, the seen tiles, the gem and, on the
        /// player's own level with the automap on, his arrow (UWAutomapStateUw2). player: the middle of the arrow's
        /// place on the 320x200 screen from the top-left, also when the arrow is not drawn - the help's Map tab centres
        /// on it (UWHelpMapUw2). Null without the blank map. Shared by this screen and the help.
        /// </summary>
        public static byte[] ComposeScreen(DataImport data, int level, int ownLevel, out Vector2 player, bool playerMark = true)
        {
            player = new Vector2(UWScreenUi.ScreenWidth / 2f, UWScreenUi.ScreenHeight / 2f);

            UWTexture blank = PictureOf(data, UWTexture.TextureTypes.BLNKMAP, 0);

            if (blank == null || !blank.HasPixels)
                return null;

            byte[] screen = (byte[])blank.PaletteIndices.Clone();
            UWLevel levelData = Level(data.Session, level);

            if (levelData != null && levelData.AutomapTiles != null)
            {
                int shown = level - 1;

                UWAutomapPainter.Paint(screen, levelData.AutomapTiles,
                    (x, y, use) => UWAutomapView.Random(data.Session.Program.MapSeed, shown, x, y, use), UWGame.Uw2);
            }

            ShowGem(data, screen, level);

            if (level == ownLevel && ArrowPlace(data, out UWTexture arrow, out int left, out int top))
            {
                // Overlay's rows start at ScreenHeight - 1 - top, counted from the top.
                if (arrow != null)
                    player = new Vector2(left + (arrow.Width / 2f), UWScreenUi.ScreenHeight - 1 - top + (arrow.Height / 2f));

                // The modern minimap draws its own arrow (UWAutomapPicturesUw2, as the first game's minimap leaves its mark out).
                if (playerMark && PlayerFile(data.Session)?.Automap.IsOn != false)
                    Overlay(screen, arrow, left, top);
            }

            return screen;
        }

        /// <summary>The map's arrow (BUTTONS.GR) and its place for the character's tile, the left and the row from the bottom
        /// as Overlay takes them; false without the player's motion (the square in the game).</summary>
        private static bool ArrowPlace(DataImport data, out UWTexture arrow, out int left, out int top)
        {
            arrow = null;
            left = 0;
            top = 0;

            if (!data.Session.PlayerState.TryGetSquare(out int tileX, out int tileY))
                return false;

            UWTilePos at = new UWTilePos(tileX, tileY);

            arrow = PictureOf(data, UWTexture.TextureTypes.BUTTONS, UWClassicLayoutUw2.Map.PlayerPicture);
            left = ((at.X - 1) * 3) + UWClassicLayoutUw2.Map.PlayerOffsetX;
            top = ((at.Y - 1) * 3) + UWClassicLayoutUw2.Map.PlayerOffsetY;

            return true;
        }

        /// <summary>The middle of the map's arrow for where the character stands now, on the map screen from the top-left
        /// (ComposeScreen's player) - for the modern minimap, which asks at every frame (UWAutomapPicturesUw2).</summary>
        public static bool PlayerPixelNow(DataImport data, out Vector2 pixel)
        {
            pixel = Vector2.zero;

            if (data == null || !ArrowPlace(data, out UWTexture arrow, out int left, out int top) || arrow == null)
                return false;

            pixel = new Vector2(left + (arrow.Width / 2f), UWScreenUi.ScreenHeight - 1 - top + (arrow.Height / 2f));

            return true;
        }

        /// <summary>The indices in the map's palette as a texture, top row first in screen, opaque; old is
        /// destroyed.</summary>
        public static Texture2D UploadScreen(DataImport data, byte[] screen, Texture2D old, string name)
        {
            int width = UWScreenUi.ScreenWidth;
            int height = UWScreenUi.ScreenHeight;
            byte[] rgba = new byte[width * height * UWUploadPixels.BytesPerPixel];
            int palette = UWScreensUw2.PaletteOf(UWScreensUw2.ScreenEnum.Automap);

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    Color32 colour = UWColourVision.Apply(UWScreenUi.GetColour(data.GameData.Palettes, palette, screen[(row * width) + column]));
                    int at = (((height - 1 - row) * width) + column) * UWUploadPixels.BytesPerPixel;

                    rgba[at] = colour.r;
                    rgba[at + 1] = colour.g;
                    rgba[at + 2] = colour.b;
                    rgba[at + 3] = 255;
                }
            }

            if (old != null)
                Destroy(old);

            return UWTextureFactory.Upload(rgba, width, height, FilterMode.Point, TextureWrapMode.Clamp, name);
        }

        /// <summary>The notes' ink in the map's palette.</summary>
        public static Color32 InkOf(DataImport data)
        {
            return UWColourVision.Apply(UWScreenUi.GetColour(data.GameData.Palettes, UWScreensUw2.PaletteOf(UWScreensUw2.ScreenEnum.Automap),
                UWClassicLayoutUw2.Map.InkColour));
        }

        /// <summary>RedisplayStrings: the notes of the page in the small font, and the quill behind the one
        /// being typed.</summary>
        private void ShowNotes()
        {
            foreach (RawImage old in _noteImages)
                UWTextLabel.Hide(old);

            UWFont font = Font(UWFonts.FontType.Small);

            if (font != null)
            {
                foreach (UWMapNotesModel.ShownNote note in _notes.Layout())
                {
                    while (_noteImages.Count <= note.Index)
                        _noteImages.Add(null);

                    if (_noteImages[note.Index] == null)
                        _noteImages[note.Index] = Image("Note" + note.Index);

                    RawImage image = _noteImages[note.Index];

                    UWTextLabel.Get(image).SetLine(font, note.Text, note.Width, Ink(), false, FilterMode.Point);
                    UWScreenUi.Place(image, note.Left, note.Top);
                }
            }

            if (_quill == null)
                return;

            _quill.enabled = _notes.TryGetQuill(out int left, out int top);

            if (_quill.enabled)
            {
                // The pointer stands at the picture's middle.
                UWScreenUi.Place(_quill, left + UWClassicLayoutUw2.Map.QuillMiddleX - (_quill.texture.width / 2),
                    top + UWClassicLayoutUw2.Map.NoteOffset - UWClassicLayoutUw2.Map.QuillMiddleY - (_quill.texture.height / 2));
                _quill.transform.SetAsLastSibling();
            }
        }

        /// <summary>The level's number in the world, in the big font.</summary>
        private void ShowLevelNumber(int level)
        {
            UWFont font = Font(UWFonts.FontType.Big);

            if (font == null)
                return;

            string number = UWAutomapScreenUw2.NumberInWorld(level).ToString();

            UWTextLabel.Get(_levelNumber).SetLine(font, number, UWTextRaster.TightWidth(font, number), Ink(), false, FilterMode.Point);
            UWScreenUi.Place(_levelNumber, UWClassicLayoutUw2.Map.LevelNumberX, UWScreenUi.ScreenHeight - UWClassicLayoutUw2.Map.LevelNumberY);
        }

        private UWFont Font(UWFonts.FontType type)
        {
            return _data.GameData.Fonts != null ? _data.GameData.Fonts.Get(type) : null;
        }

        private Color32 Ink()
        {
            return InkOf(_data);
        }

        private static UWPlayerRecordUw2 PlayerFile(UWGameSession session)
        {
            return session.PlayerState.Record.FileUw2;
        }

        private static UWLevel Level(UWGameSession session, int level)
        {
            if (session == null || session.World == null || session.World.Levels == null || !UWAutomapScreenUw2.HasMap(level)
                || level > session.World.Levels.Count)
                return null;

            return session.World.Levels[level - 1];
        }

        /// <summary>show_gem_parts: the facets of the worlds visited, the world shown over them.</summary>
        private static void ShowGem(DataImport data, byte[] screen, int level)
        {
            UWGameSession session = data.Session;
            byte[] record = session != null && session.PlayerState.Record.FileUw2 != null ? session.PlayerState.Record.FileUw2.Record : null;
            int visited = record != null ? record[UWPlayerRecordUw2.WorldsVisitedOffset] : 0;

            for (int facet = 0; facet < UWClassicLayoutUw2.Map.MiddleFacet; facet++)
            {
                if ((visited & (1 << facet)) != 0)
                    Facet(data, screen, facet, facet);
            }

            int shown = UWAutomapScreenUw2.FacetOf(level);

            Facet(data, screen, shown, shown + UWClassicLayoutUw2.Map.CurrentFacetStep);
        }

        private static void Facet(DataImport data, byte[] screen, int facet, int picture)
        {
            Overlay(screen, PictureOf(data, UWTexture.TextureTypes.GEMPT, picture),
                UWClassicLayoutUw2.Map.FacetX[facet] + UWClassicLayoutUw2.Map.FacetLeft, UWClassicLayoutUw2.Map.FacetY[facet]);
        }

        /// <summary>pic_to_screen with Transparency: colour 0 leaves the screen; top the top row counted
        /// from the bottom.</summary>
        private static void Overlay(byte[] screen, UWTexture picture, int left, int top)
        {
            if (picture == null)
                return;

            byte[] indices = picture.GetMainPaletteIndices();

            for (int row = 0; row < picture.Height; row++)
            {
                int screenRow = UWScreenUi.ScreenHeight - 1 - top + row;

                if (screenRow < 0 || screenRow >= UWScreenUi.ScreenHeight)
                    continue;

                for (int column = 0; column < picture.Width; column++)
                {
                    int x = left + column;
                    byte index = indices[(row * picture.Width) + column];

                    if (index != 0 && x >= 0 && x < UWScreenUi.ScreenWidth)
                        screen[(screenRow * UWScreenUi.ScreenWidth) + x] = index;
                }
            }
        }

        private UWTexture Picture(UWTexture.TextureTypes type, int index)
        {
            return PictureOf(_data, type, index);
        }

        private static UWTexture PictureOf(DataImport data, UWTexture.TextureTypes type, int index)
        {
            return data != null && data.GameData.Textures != null ? data.GameData.Textures.Find(type, index) : null;
        }

        /// <summary>The indices in the map's palette onto the screen's picture (UploadScreen).</summary>
        private void Upload(byte[] screen)
        {
            _texture = UploadScreen(_data, screen, _texture, "UW2 map");
            UWScreenUi.SetTexture(_picture, _texture);
        }

        private void EnsureCanvas()
        {
            if (_canvas != null)
                return;

            _canvas = UWScreenUi.CreateCanvas(transform, "UW2 Map", UWUiSorting.CharacterCreation, out _frame);

            GameObject uiObject = new GameObject("Map", typeof(RectTransform));

            uiObject.transform.SetParent(_frame, false);
            _picture = uiObject.AddComponent<RawImage>();
            _picture.raycastTarget = false;
            UWScreenUi.Place(_picture, 0, 0);

            _notes = new UWMapNotesModel(level => _data.Session.World.GetMapNotes(level),
                text => UWAutomapPictures.MeasureNote(Font(UWFonts.FontType.Small), text));
            _textEntry = new UWTextEntry(Input, OnTyped);
            _levelNumber = Image("Level");

            Texture2D quill = InMapPalette(UWClassicLayoutUw2.Map.QuillCursor);

            if (quill != null)
            {
                _quill = Image("Quill");
                UWScreenUi.SetTexture(_quill, quill);
                _quill.enabled = false;
            }

            _canvas.gameObject.SetActive(false);
        }

        /// <summary>A picture on the screen, placed by its top-left corner.</summary>
        private RawImage Image(string name)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform));

            uiObject.transform.SetParent(_frame, false);

            RawImage image = uiObject.AddComponent<RawImage>();
            RectTransform rect = (RectTransform)uiObject.transform;

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            image.raycastTarget = false;

            return image;
        }
    }
}
