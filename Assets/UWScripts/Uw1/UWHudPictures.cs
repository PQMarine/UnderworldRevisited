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
    /// The HUD section "the pictures in the 3D window (window views, scrolls, gravestones) and the window flash".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudPictures
    {
        private UWInput Input => _ui.Scene.Input;

        private readonly UWGameUI _ui;

        internal UWHudPictures(UWGameUI ui)
        {
            _ui = ui;
            BlackSurface = new WindowSurface(this);
        }

        internal Image _windowPictureImage;

        private Sprite[] _windowPictures;

        /// <summary>Top-left corner of the window picture in the viewport, computed from the position of the painted
        /// area within the cutout (see BuildWindowPictures).</summary>
        private Vector2 _windowPictureCorner;

        /// <summary>Whether a window picture is currently shown - as long as it is, the display is modal,
        /// the next key press or click only hides it again (see
        /// UWWorldInputLoop).</summary>
        public bool IsWindowPictureVisible
        {
            get { return _windowPictureImage != null && _windowPictureImage.enabled; }
        }

        /// <summary>The picture shown in the view window now, null for none - the modern scheme shows
        /// it in a frame of its own (UWModernHud), its classic window being hidden.</summary>
        public Sprite CurrentWindowPicture => IsWindowPictureVisible ? _windowPictureImage.sprite : null;

        /// <summary>Shows the window picture of the given level in the viewport. Returns false
        /// if the cutscene file is missing (incomplete game data - the CUTS folder often lies
        /// only in the CD image), then only the plain look text remains.</summary>
        public bool ShowWindowPicture(int levelIndex)
        {
            if (_windowPictureImage == null)
                return false;

            Sprite sprite = GetWindowPicture(UWObjectMechanics.GetWindowFrame(levelIndex));

            if (sprite == null)
                return false;

            Vector2 size = sprite.rect.size;
            RectTransform rect = (RectTransform)_windowPictureImage.transform;

            _windowPictureImage.sprite = sprite;
            rect.sizeDelta = size;
            // The position is set here on every display and thus deliberately overwrites what
            // is in the prefab: moving it in the prefab has no effect.
            rect.anchoredPosition = new Vector2(_windowPictureCorner.x, -_windowPictureCorner.y);

            _windowPictureImage.enabled = true;
            SyncPictureBackdrop();

            return true;
        }

        /// <summary>
        /// Shows the picture of a scroll's cutscene in the viewport (UWObjectMechanics.GetBookCutscene,
        /// the map piece's 0x108) - the same area and the same modal handling as for the windows,
        /// only from a different cutscene; the first image of its first page, where the original
        /// plays it.
        ///
        /// Returns false if the file is missing (the CUTS folder often lies only in the CD image).
        /// </summary>
        public bool ShowScrollPicture(int cutscene)
        {
            if (_windowPictureImage == null || _ui._uwData == null || cutscene < 0)
                return false;

            string file = UWCutscene.FileName(cutscene, 1);

            if (_scrollPicture == null || _scrollPictureFile != file)
            {
                _scrollPicture = null;
                _scrollPictureFile = file;

                UWCutscene cutsceneFile = _ui._uwData.GameData.GetCutscene(file);

                if (cutsceneFile == null)
                {
                    Debug.LogWarning("UWGameUI: " + file
                        + " not found - picture scrolls stay empty. The CUTS folder belongs next to DATA.");

                    return false;
                }

                Vector2 contentMin;
                Vector2 contentSize;

                MeasureWindowContent(cutsceneFile, out contentMin, out contentSize);

                _scrollPicture = BuildCutsceneSprite(cutsceneFile, 0,
                    (int)contentMin.x, (int)contentMin.y,
                    (int)contentSize.x, (int)contentSize.y);

                _scrollPictureCorner = UWClassicScreen.GetViewportPictureCorner(contentSize);
            }

            if (_scrollPicture == null)
                return false;

            RectTransform rect = (RectTransform)_windowPictureImage.transform;

            _windowPictureImage.sprite = _scrollPicture;
            rect.sizeDelta = _scrollPicture.rect.size;
            rect.anchoredPosition = new Vector2(_scrollPictureCorner.x, -_scrollPictureCorner.y);

            _windowPictureImage.enabled = true;
            SyncPictureBackdrop();

            return true;
        }

        private Sprite _scrollPicture;

        /// <summary>The cutscene page _scrollPicture was cut from.</summary>
        private string _scrollPictureFile;

        private Vector2 _scrollPictureCorner;

        /// <summary>Cuts a picture section out of a cutscene and makes a sprite
        /// of it. Drawn opaque, including the transparency marker - for the same reason as with
        /// the window pictures, see BuildWindowPictures.</summary>
        private Sprite BuildCutsceneSprite(UWCutscene cutscene, int frame,
            int minX, int minY, int width, int height)
        {
            byte[] pixels = cutscene.GetFrame(frame);

            if (pixels == null || width <= 0 || height <= 0)
                return null;

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "UWHudPictures cutscene sprite";
            texture.filterMode = _ui.TextureFilterMode;
            texture.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    byte index = pixels[((minY + y) * cutscene.Width) + minX + x];

                    texture.SetPixel(x, height - 1 - y, new Color32(
                        cutscene.PaletteRgb[(index * 3) + 0],
                        cutscene.PaletteRgb[(index * 3) + 1],
                        cutscene.PaletteRgb[(index * 3) + 2],
                        255));
                }
            }

            texture.Apply();

            return Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.zero, 1f);
        }

        /// <summary>
        /// Shows the picture of a gravestone from CS401.N01 in the viewport - the same area and
        /// the same modal handling as for the windows.
        ///
        /// Each picture has its own painted block, therefore it is measured per picture. The
        /// reference draws this file transparently over a disabled 3D picture, i.e. onto
        /// black - the background becomes black here. Placement as with the window pictures.
        /// </summary>
        public bool ShowGravePicture(int frame)
        {
            if (_windowPictureImage == null || _ui._uwData == null || frame < 0)
                return false;

            Sprite sprite;
            Vector2 corner;

            if (!_gravePictures.TryGetValue(frame, out sprite))
            {
                UWCutscene cutscene = _ui._uwData.GameData.GetCutscene(GraveCutsceneFile);

                if (cutscene == null || frame >= cutscene.FrameCount)
                {
                    _gravePictures[frame] = null;
                    return false;
                }

                sprite = BuildGraveSprite(cutscene, frame);
                _gravePictures[frame] = sprite;
            }

            if (sprite == null)
                return false;

            Vector2 size = sprite.rect.size;

            // The same spot as the window pictures (BuildWindowPictures): the grave pictures lie
            // on the canvas likewise at bottom right, with the same block - horizontally centred,
            // vertically with the measured distance from the top.
            corner = UWClassicScreen.GetViewportPictureCorner(size);

            RectTransform rect = (RectTransform)_windowPictureImage.transform;

            _windowPictureImage.sprite = sprite;
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(corner.x, -corner.y);

            _windowPictureImage.enabled = true;
            SyncPictureBackdrop();

            return true;
        }

        private const string GraveCutsceneFile = "CS401.N01";

        private readonly System.Collections.Generic.Dictionary<int, Sprite> _gravePictures
            = new System.Collections.Generic.Dictionary<int, Sprite>();

        /// <summary>Cut out the painted block of a grave picture; background (colour of the
        /// top-left corner) becomes black.</summary>
        private Sprite BuildGraveSprite(UWCutscene cutscene, int frame)
        {
            byte[] pixels = cutscene.GetFrame(frame);

            if (pixels == null || pixels.Length < cutscene.Width * cutscene.Height)
                return null;

            byte background = pixels[0];
            int minX = cutscene.Width;
            int minY = cutscene.Height;
            int maxX = -1;
            int maxY = -1;

            for (int y = 0; y < cutscene.Height; y++)
            {
                for (int x = 0; x < cutscene.Width; x++)
                {
                    if (pixels[(y * cutscene.Width) + x] == background)
                        continue;

                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                }
            }

            if (maxX < minX)
                return null;

            int width = maxX - minX + 1;
            int height = maxY - minY + 1;

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "UWHudPictures grave picture";
            texture.filterMode = _ui.TextureFilterMode;
            texture.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    byte index = pixels[((minY + y) * cutscene.Width) + minX + x];

                    Color32 colour = index == background
                        ? new Color32(0, 0, 0, 255)
                        : new Color32(cutscene.PaletteRgb[index * 3], cutscene.PaletteRgb[(index * 3) + 1],
                            cutscene.PaletteRgb[(index * 3) + 2], 255);

                    texture.SetPixel(x, height - 1 - y, colour);
                }
            }

            texture.Apply();

            return Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.zero, 1f);
        }

        /// <summary>The frame a press hid the window picture.</summary>
        private int _windowPictureHiddenFrame = -1;

        /// <summary>
        /// A DISPLAYED WINDOW PICTURE IS MODAL (the mouse cursor disappears as with a full-screen cutscene): the next key
        /// press or click only hides it again and triggers nothing else. The gamepad too, a stick pushed out as well - walking
        /// off hides it. True while it had this frame's input.
        /// </summary>
        public bool UpdateWindowPicture()
        {
            if (!IsWindowPictureVisible)
                return false;

            // ANY input is wanted here, not a specific binding: read from the devices, not from the input actions.
            if (Input.AnyKeyPressed || Input.Mouse.AnyPressed || Input.Pad.AnyPressed(true))
            {
                _windowPictureHiddenFrame = Time.frameCount;
                HideWindowPicture();
            }

            return true;
        }

        /// <summary>The window picture takes this frame's press (UWInputLayers): it is up and nothing before it has the
        /// input, or the press of this frame hid it.</summary>
        public bool TakesKeys => _windowPictureHiddenFrame == Time.frameCount
            || (IsWindowPictureVisible && !_ui.Scene.Prompts.IsChanting && !_ui.Scene.Prompts.IsAskingYesNo
                && !(_ui.Scene.ControlScheme != null && _ui.Scene.ControlScheme.IsWorldInputBlocked)
                && !_ui.Scene.Screens.IsConversationOpen);

        public void HideWindowPicture()
        {
            if (_windowPictureImage != null)
                _windowPictureImage.enabled = false;

            SyncPictureBackdrop();
        }

        /// <summary>Builds the window pictures once from CS400.N01. The frames are
        /// delta-compressed, so decoding from the start is needed anyway - here all
        /// seven at once. From each frame only the painted block is cut out
        /// (the 320x200 canvas is empty all around), so that the result fits the viewport
        /// exactly.</summary>
        private Sprite GetWindowPicture(int frame)
        {
            if (_windowPictures == null)
            {
                UWCutscene cutscene = _ui._uwData == null
                    ? null
                    : _ui._uwData.GameData.GetCutscene(UWObjectMechanics.WindowCutsceneFile);

                if (cutscene == null)
                {
                    _windowPictures = new Sprite[0];
                    Debug.LogWarning("UWGameUI: " + UWObjectMechanics.WindowCutsceneFile
                        + " not found - window pictures stay off. The CUTS folder belongs next to DATA.");
                }
                else
                {
                    _windowPictures = BuildWindowPictures(cutscene);
                }
            }

            if (frame < 0 || frame >= _windowPictures.Length)
                return null;

            return _windowPictures[frame];
        }

        /// <summary>Finds the painted block on the canvas (position and size), measured on frame 0.
        ///
        /// The background is the palette index of the top-left corner, not a fixed zero.
        /// In CS400 that corner is index 0, the transparency marker (R0 G0 B7, the known dark blue
        /// of this project, see UWPalette); real black in that cutscene lies on indices 1 and 3
        /// (R0 G0 B0).
        /// For CS400 that is the same, for CS410 - the picture scroll - it is not: its canvas is
        /// filled all around with a REAL colour. With a fixed zero the block there would cover
        /// the whole canvas, and the picture would come out much too big and misplaced.</summary>
        private static void MeasureWindowContent(UWCutscene cutscene, out Vector2 min, out Vector2 size)
        {
            byte[] pixels = cutscene.GetFrame(0);

            byte background = pixels.Length > 0 ? pixels[0] : (byte)0;
            int minX = cutscene.Width;
            int minY = cutscene.Height;
            int maxX = -1;
            int maxY = -1;

            for (int y = 0; y < cutscene.Height; y++)
            {
                for (int x = 0; x < cutscene.Width; x++)
                {
                    if (pixels[(y * cutscene.Width) + x] == background)
                        continue;

                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            if (maxX < minX || maxY < minY)
            {
                min = Vector2.zero;
                size = new Vector2(cutscene.Width, cutscene.Height);
                return;
            }

            min = new Vector2(minX, minY);
            size = new Vector2(maxX - minX + 1, maxY - minY + 1);
        }

        private Sprite[] BuildWindowPictures(UWCutscene cutscene)
        {
            // What is cut out is EXACTLY the painted area (172x112), no more. A hole-sized cutout
            // would bring the black of the empty canvas all around, and the game would show black bars
            // left and top in the viewport that do not exist in the original.
            //
            // What the original shows in the few pixels between picture edge and hole edge is
            // not known.
            Vector2 contentMin;
            Vector2 contentSize;

            MeasureWindowContent(cutscene, out contentMin, out contentSize);

            int minX = (int)contentMin.x;
            int minY = (int)contentMin.y;
            int width = (int)contentSize.x;
            int height = (int)contentSize.y;

            // Horizontally the centring in the inclusively counted hole works out (2 pixels
            // left and right). VERTICALLY NOT: centred would be 5
            // pixels at the top, measured in the original it is 2. Which
            // rule the original uses is open - the value is measured, not derived.
            _windowPictureCorner = UWClassicScreen.GetViewportPictureCorner(contentSize);

            // Frame 7 is the delta back to frame 0 (animator loop), not a picture of its own.
            int count = Mathf.Min(cutscene.FrameCount, 7);
            Sprite[] result = new Sprite[count];

            for (int frame = 0; frame < count; frame++)
            {
                byte[] pixels = cutscene.GetFrame(frame);
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.name = "UWHudPictures window picture";
                texture.filterMode = _ui.TextureFilterMode;
                texture.wrapMode = TextureWrapMode.Clamp;

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        byte index = pixels[((minY + y) * cutscene.Width) + minX + x];

                        // Drawn opaque, including the transparency marker (index 0, R0 G0 B7): it
                        // fills the dark area behind the bars in the picture, and that is
                        // black in the original. Leaving it transparent here would show the same
                        // area, provided black lies behind it - the difference would only become visible
                        // if the original let the 3D view shine through there,
                        // which it does not.
                        texture.SetPixel(x, height - 1 - y, new Color32(
                            cutscene.PaletteRgb[(index * 3) + 0],
                            cutscene.PaletteRgb[(index * 3) + 1],
                            cutscene.PaletteRgb[(index * 3) + 2],
                            255));
                    }
                }

                texture.Apply();
                result[frame] = Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.zero, 1f);
            }

            return result;
        }

        // ------------------------------------------------- The view's black

        /// <summary>
        /// The first game's surface of the view's black (UWBlackPortUw1; the session's black, which the core
        /// steps): the night's (UWSleepRules' ShowNightBlack: "when sleeping if no
        /// dream comes: two seconds of black in the viewport", only the window - the frame with backpack and compass stays),
        /// the move's blink (new_player_pos with NewPlyFade 3: the stairs, the teleport trap, Gate Travel) and the
        /// palette flashes (a cursed thing's 0xA8, the Void's), in the frame's hole in the classic scheme and over the whole
        /// screen in the modern one, whose view it is. The first game's
        /// look: the night a hard black without fades, a move waits for it, the classic night's hold a modal one (the pointer
        /// shows, as for the conversation and the cutscene).
        /// </summary>
        public IUWBlackSurface BlackSurface { get; }

        private Image _modernFlashImage;

        /// <summary>The first game's surface: the whole screen in the modern scheme, the frame's hole in the classic one,
        /// chosen each frame it shows (the other one off).</summary>
        private sealed class WindowSurface : IUWBlackSurface
        {
            private readonly UWHudPictures _owner;

            public WindowSurface(UWHudPictures owner)
            {
                _owner = owner;
            }

            /// <summary>The UI is up (off in noclip: its frame driver could not run) and has the picture it draws on.</summary>
            public bool CanShow => _owner._ui != null && _owner._ui.isActiveAndEnabled
                && (_owner._ui.Scene.UiScheme.Policy.FlashFillsScreen || _owner._ui._gameFrame != null);

            public void Show(Color colour)
            {
                Image image;
                Image other;

                if (_owner._ui.Scene.UiScheme.Policy.FlashFillsScreen)
                {
                    _owner.EnsureModernFlashImage();
                    image = _owner._modernFlashImage;
                    other = _owner._windowFlashImage;
                }
                else
                {
                    if (_owner._ui._gameFrame == null)
                        return;

                    _owner.EnsureWindowFlashImage();
                    image = _owner._windowFlashImage;
                    other = _owner._modernFlashImage;
                }

                if (other != null)
                    other.enabled = false;

                image.color = colour;
                image.enabled = true;
            }

            public void Hide()
            {
                if (_owner._modernFlashImage != null)
                    _owner._modernFlashImage.enabled = false;

                if (_owner._windowFlashImage != null)
                    _owner._windowFlashImage.enabled = false;
            }

            public Color32? PaletteColour(int index)
            {
                DataImport data = _owner._ui._uwData;

                if (data == null || data.GameData.Palettes == null)
                    return null;

                UWDataImport.UWData.UWColor32 colour = data.GameData.Palettes.GetPalette(0).GetUWColor(index);

                return new Color32(colour.R, colour.G, colour.B, 255);
            }
        }


        private void EnsureModernFlashImage()
        {
            if (_modernFlashImage != null)
                return;

            // Its scaler was left at Unity's defaults, which are the kit's one pixel per unit.
            Canvas canvas = UWUiKit.CreateOverlayCanvas(_ui.transform, "Modern flash", UWUiSorting.ModernFlash);

            // Coloured by who shows it: black, or the palette colour of the flash.
            _modernFlashImage = UWUiKit.CreateBackdrop(canvas.transform, "Black", Color.white);
            _modernFlashImage.enabled = false;
        }

        private void EnsureWindowFlashImage()
        {
            if (_windowFlashImage != null)
                return;

            _windowFlashImage = UWUiKit.CreateFrameImage(_ui._gameFrame, "WindowFlash",
                UWClassicLayout.Frame.WindowHoleLeft, -UWClassicLayout.Frame.WindowHoleTop, UWClassicLayout.Frame.WindowHoleWidth, UWClassicLayout.Frame.WindowHoleHeight, Color.black);

            // IN FRONT of the frame picture, so that the frame still lies above and the black
            // area sits cleanly in the hole - just like the window picture (see there).
            _windowFlashImage.transform.SetSiblingIndex(_ui._mainFrameImage.transform.GetSiblingIndex());
            _windowFlashImage.enabled = false;

            // THE WHOLE WIDENED HOLE: with Classic Wide the columns put in at the right would show the
            // world through a fade if the black had only the original hole's width.
            UWClassicWide.Widened(_windowFlashImage.rectTransform);
        }

        private Image _windowFlashImage;

        /// <summary>The picture in the 3D window - created before the main frame so that it sits IN the hole and the frame lies above it, exactly as in the original, where the UI around it stays visible.</summary>
        internal void Build()
        {
            _windowPictureImage = UWUiKit.CreateFrameImage(_ui._gameFrame, "WindowPicture",
                UWClassicLayout.Frame.WindowHoleLeft, -UWClassicLayout.Frame.WindowHoleTop, 1f, 1f, Color.white);
            _windowPictureImage.enabled = false;

            BuildPictureBackdrop();
        }

        // ------------------------------------------------- The hole black behind a picture

        /// <summary>
        /// THE HOLE BLACK BEHIND A PICTURE: a picture in the view (a window, a scroll, a grave) and a
        /// cutscene in the view keep the original's size and stand in the middle of the hole (widened by Classic Wide,
        /// UWClassicWide.InHole; the cutscene's crop likewise); the rest of the hole is black while one shows. The original
        /// draws its view only into 172 x 113 at 52/19, so a picture covers all of it and the hole around stays black; our
        /// camera fills the whole hole, and its edge (two columns left, three right, seven rows below) and the columns
        /// Classic Wide puts in would show the world beside the picture. Over the hole, widened with it (UWClassicWide.Widened),
        /// behind the window picture and the frame.
        /// </summary>
        internal RectTransform PictureBackdrop { get; private set; }

        /// <summary>A cutscene plays in the classic view (UWCutsceneView), set on a change by it.</summary>
        private bool _cutsceneInView;

        private void BuildPictureBackdrop()
        {
            Image black = UWUiKit.CreateFrameImage(_ui._gameFrame, "PictureBackdrop",
                UWClassicLayout.Frame.WindowHoleLeft, -UWClassicLayout.Frame.WindowHoleTop, UWClassicLayout.Frame.WindowHoleWidth, UWClassicLayout.Frame.WindowHoleHeight, Color.black);

            PictureBackdrop = black.rectTransform;
            PictureBackdrop.gameObject.SetActive(false);
        }

        /// <summary>Just behind the window picture and the frame picture, whichever comes first, once the frame's parts have
        /// their order (UWClassicHud.BuildAfterCanvas): the frame's parts reaching into the hole (the dragons) stay above it.
        /// </summary>
        internal void PlaceBackdropBehindPicture()
        {
            if (PictureBackdrop == null || _windowPictureImage == null || _ui._mainFrameImage == null)
                return;

            int before = Mathf.Min(_windowPictureImage.transform.GetSiblingIndex(), _ui._mainFrameImage.transform.GetSiblingIndex());
            int at = PictureBackdrop.GetSiblingIndex();

            if (at > before)
                PictureBackdrop.SetSiblingIndex(before);
            else if (at < before - 1)
                PictureBackdrop.SetSiblingIndex(before - 1);
        }

        /// <summary>The black shows while a picture or a cutscene is in the view.</summary>
        private void SyncPictureBackdrop()
        {
            bool on = IsWindowPictureVisible || _cutsceneInView;

            if (PictureBackdrop != null && PictureBackdrop.gameObject.activeSelf != on)
                PictureBackdrop.gameObject.SetActive(on);
        }

        /// <summary>A cutscene plays in the classic view or no longer (UWCutsceneView.LateUpdate).</summary>
        internal void SetCutsceneInView(bool on)
        {
            _cutsceneInView = on;
            SyncPictureBackdrop();
        }
    }
}
