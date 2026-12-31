using System.Collections.Generic;
using System.IO;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE PICTURE OF A CUTSCENE: the canvas
    /// with the picture track, the subtitle, the black backdrop and the frames - drawing the frames
    /// the interpreter (UWCutsceneRunner) asks for, full screen in the 320x200 frame or inside the 3D
    /// viewport, there in the view window (classic, Classic Wide) or in the modern scheme's leather
    /// frame. Also the full-screen bitmaps of the logos and the victory screens. Owned by
    /// UWIntroPlayer, which decides when; this class only how it looks.
    /// </summary>
    public sealed class UWCutsceneView
    {
        /// <summary>Line width of cutscene text: UW.EXE CutsceneDisplayString_ovr105_3B6 breaks a
        /// line once it would exceed 0x140 (320) pixels, at most six lines.</summary>
        private const int SubtitleWidth = 320;

        public const int ScreenWidth = 320;

        public const int ScreenHeight = 200;

        private readonly UWIntroPlayer _player;

        private Canvas _canvas;

        private RawImage _pictureImage;

        /// <summary>The centred 320x200 frame a FULL-SCREEN picture sits in, kept at the pixel
        /// proportion of the classic screen (UWDisplayAspect) by UWPixelAspectFrame - the same frame the game,
        /// the conversation and the menus use. So on a wide screen the logos, the title and the intro
        /// come out 4:3 or 16:10, not stretched over the whole window.</summary>
        private RectTransform _fullScreenFrame;

        /// <summary>Black behind a full-screen picture, so the bars beside the frame do not show
        /// the game. Follows the picture, see LateUpdate.</summary>
        private Image _backdrop;

        private RawImage _subtitleImage;

        private Texture2D _pictureTexture;

        private Color32[] _pictureBuffer;

        private UWCutscene _animation;

        /// <summary>Brightness of the picture track, 0 dark to 1 bright - for the fades.</summary>
        private float _brightness = 1f;

        /// <summary>Time from which the subtitle is hidden.</summary>
        private float _subtitleUntil;

        /// <summary>Does the running cutscene play inside the viewport? See PlacePicture.</summary>
        private bool _inViewport;

        public UWCutsceneView(UWIntroPlayer player)
        {
            _player = player;
        }

        /// <summary>The open animation file, null while the picture track pauses.</summary>
        public UWCutscene Animation => _animation;

        /// <summary>Does the running cutscene play inside the viewport? Set before the first file
        /// opens - its viewport crop already needs it.</summary>
        public bool InViewport
        {
            get { return _inViewport; }
            set { _inViewport = value; }
        }

        /// <summary>The picture track's pixels, bottom row first - for the victory screens' text.
        /// Null before the canvas exists.</summary>
        public Color32[] PictureBuffer => _pictureBuffer;

        /// <summary>
        /// Full screen or the 3D viewport.
        ///
        /// IN THE VIEWPORT the frames are handled like the window and gravestone pictures: their
        /// content sits somewhere on the 320x200 canvas (bottom right), so the painted block is
        /// cut out and placed where UWGameUI puts those pictures. Scaling the whole canvas into the
        /// viewport would put the death cutscene too far down and right. The block
        /// is the union of all frames of the animation file (see PlaceViewportCrop).
        /// </summary>
        public void PlacePicture(bool inViewport)
        {
            _inViewport = inViewport;

            // The crop is placed before this (Prepare opens the file first): only a full-screen picture ends it.
            if (!inViewport)
                _cropPlaced = false;

            if (_pictureImage == null)
                return;

            RectTransform rect = (RectTransform)_pictureImage.transform;

            // FULL SCREEN goes into the 320x200 frame and so follows the 4:3 switch; IN THE VIEWPORT
            // the picture hangs on the canvas itself, because PlaceViewportCrop sets its anchors
            // in screen fractions.
            Transform parent = inViewport || _fullScreenFrame == null
                ? _canvas.transform
                : _fullScreenFrame;

            if (rect.parent != parent)
            {
                rect.SetParent(parent, false);

                // Stay beneath the subtitle.
                rect.SetSiblingIndex(parent == _canvas.transform ? 2 : 0);
            }

            if (!inViewport)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                _pictureImage.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
        }

        /// <summary>
        /// THE SECOND GAME'S WINDOW (UW2 plan phase 5 part D): a cutscene from 0x100 on plays in the 3D view's window of the
        /// classic screen (show_cutscene: x 0x10, w 0xD0, h 0x7F, 0x103 taller), so only that part of the indexed screen
        /// shows, in the 320 by 200 frame at its place over the game; no black backdrop. The modern scheme has no such
        /// window: there the part lies in the middle in the leather frame, as the first game's (PlaceInModernFrame).
        /// </summary>
        public void PlaceWindow(int x, int top, int width, int height)
        {
            _inViewport = true;
            _inModernFrame = false;
            _cropPlaced = false;

            if (_pictureImage == null || _fullScreenFrame == null)
                return;

            if (_player.Scene.UiScheme.Policy.CutsceneInLeatherFrame && Screen.width > 0 && Screen.height > 0)
            {
                PlacePicture(true);
                PlaceInModernFrame(new RectInt(x, top, width, height));

                return;
            }

            RectTransform rect = (RectTransform)_pictureImage.transform;

            if (rect.parent != _fullScreenFrame)
            {
                rect.SetParent(_fullScreenFrame, false);
                rect.SetSiblingIndex(0);
            }

            float left = (float)x / ScreenWidth;
            float bottom = (float)(ScreenHeight - top - height) / ScreenHeight;
            float widthFraction = (float)width / ScreenWidth;
            float heightFraction = (float)height / ScreenHeight;

            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(left + widthFraction, bottom + heightFraction);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            // The texture is built bottom-up (ShowIndexed).
            _pictureImage.uvRect = new Rect(left, bottom, widthFraction, heightFraction);
        }

        /// <summary>Cuts the painted block of the given animation file out of the canvas and puts
        /// it at the window picture position in the viewport.</summary>
        private void PlaceViewportCrop(string path)
        {
            _cropPlaced = false;

            if (!_inViewport || _pictureImage == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            UWGameUI ui = _player.Scene.GameUi;

            if (ui == null)
                return;

            RectInt block = MeasurePaintedBlock(path);

            // ONE FIXED CANVAS OFFSET for all viewport cutscenes. Centring each file's own block
            // would put the final death cutscene (CS403) 10 pixels too low - its painted area sits
            // elsewhere on the canvas than that of CS402. The offset is taken from CS402, whose
            // placement is confirmed.
            Vector2 offset = GetViewportCanvasOffset(ui, path, block);
            Vector2 corner = new Vector2(block.x, block.y) + offset;

            // The final death cutscene sits 2 reference pixels LOWER than the CS402 offset gives.
            // UW.EXE PlayCutscene_ovr105_1402 passes the viewport rectangle with its top 9 rows higher
            // (row 10 instead of 19) and 11 rows taller (123 instead of 112) for 0x103; with the canvas
            // bottom-aligned into that rectangle, canvas row r lands on screen row r - 67 instead of
            // r - 69.
            if (Path.GetFileName(path).StartsWith(FinalDeathFilePrefix, System.StringComparison.OrdinalIgnoreCase))
                corner.y += FinalDeathNudgeY;

            // Kept for LateUpdate: the frame may move while the picture plays (FollowFrame).
            _cropCorner = corner;
            _cropSize = new Vector2(block.width, block.height);
            _cropPlaced = true;

            _inModernFrame = false;

            if (_player.Scene.UiScheme.Policy.CutsceneInLeatherFrame)
                PlaceInModernFrame(block);
            else
                PlaceBlock(CropScreenRect(ui, _cropCorner, _cropSize), block);
        }

        /// <summary>THE MODERN SCHEME hides the classic view window: the block lies in the middle in a leather frame at the
        /// UI's size, as the view's pictures do (UWModernHud).</summary>
        private void PlaceInModernFrame(RectInt block)
        {
            _inModernFrame = true;
            PlaceBlock(PlaceModernFrame(block), block);
        }

        /// <summary>Shows only the given block of the 320x200 canvas, in the given screen rectangle.</summary>
        private void PlaceBlock(Rect screen, RectInt block)
        {
            RectTransform rect = (RectTransform)_pictureImage.transform;

            rect.anchorMin = new Vector2(screen.xMin / Screen.width, screen.yMin / Screen.height);
            rect.anchorMax = new Vector2(screen.xMax / Screen.width, screen.yMax / Screen.height);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            // The picture texture is built bottom-up (see ShowFrame and ShowIndexed).
            _pictureImage.uvRect = new Rect((float)block.x / ScreenWidth,
                (float)(ScreenHeight - block.y - block.height) / ScreenHeight,
                (float)block.width / ScreenWidth, (float)block.height / ScreenHeight);
        }

        /// <summary>The modern scheme's frame around a viewport cutscene (PlaceModernFrame).</summary>
        private RawImage _modernFrame;

        private Texture2D _modernFrameTexture;

        private bool _inModernFrame;

        private const int ModernFrameBorder = 3;

        /// <summary>The block's place in the middle of the screen at the modern UI's size, and the
        /// leather frame around it; returns the picture's screen rectangle.</summary>
        private Rect PlaceModernFrame(RectInt block)
        {
            UWModernUi modern = _player.Scene.Modern;
            float scale = modern.PixelScale;
            float width = block.width * scale;
            float height = block.height * scale;
            Rect picture = new Rect(Mathf.Round((Screen.width - width) * 0.5f), Mathf.Round((Screen.height * 0.55f) - (height * 0.5f)),
                width, height);

            int frameWidth = block.width + UWModernHudArt.LeatherLeft + UWModernHudArt.LeatherRight + (2 * ModernFrameBorder);
            int frameHeight = block.height + UWModernHudArt.LeatherTop + UWModernHudArt.LeatherBottom + (2 * ModernFrameBorder);

            if (_modernFrame == null)
            {
                GameObject frameObject = new GameObject("Modern frame", typeof(RectTransform), typeof(RawImage));
                frameObject.transform.SetParent(_canvas.transform, false);
                _modernFrame = frameObject.GetComponent<RawImage>();
                _modernFrame.raycastTarget = false;
                UWPixelArtUI.Apply(_modernFrame);
            }

            if (_modernFrameTexture == null || _modernFrameTexture.width != frameWidth || _modernFrameTexture.height != frameHeight)
            {
                if (_modernFrameTexture != null)
                    Object.Destroy(_modernFrameTexture);

                _modernFrameTexture = UWModernHudArt.BuildLeather(modern.Data.GameData.Textures, frameWidth, frameHeight, modern.Filter);
                _modernFrame.texture = _modernFrameTexture;
            }

            // BENEATH THE PICTURE - only moved when it lies above it. Setting the frame to the
            // picture's index every time would put it beneath on the first play and ABOVE on the second
            // (the frame already stands before the picture, so the picture slides down one place), so
            // every second anvil sequence would show nothing but leather.
            int pictureIndex = _pictureImage.transform.GetSiblingIndex();

            if (_modernFrame.transform.GetSiblingIndex() > pictureIndex)
                _modernFrame.transform.SetSiblingIndex(pictureIndex);

            Rect frame = new Rect(picture.x - ((UWModernHudArt.LeatherLeft + ModernFrameBorder) * scale),
                picture.y - ((UWModernHudArt.LeatherBottom + ModernFrameBorder) * scale), frameWidth * scale, frameHeight * scale);
            RectTransform rect = (RectTransform)_modernFrame.transform;

            rect.anchorMin = new Vector2(frame.xMin / Screen.width, frame.yMin / Screen.height);
            rect.anchorMax = new Vector2(frame.xMax / Screen.width, frame.yMax / Screen.height);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            return picture;
        }

        /// <summary>Files of the final death cutscene (0x103) and their vertical nudge in reference
        /// pixels, positive is down - see PlaceViewportCrop.</summary>
        private const string FinalDeathFilePrefix = "CS403.";

        private const float FinalDeathNudgeY = 2f;

        /// <summary>The reference file for the canvas offset of viewport cutscenes (death with
        /// silver tree, placement confirmed).</summary>
        private const string ViewportReferenceFile = "CS402.N01";

        private static bool s_viewportOffsetKnown;

        private static Vector2 s_viewportOffset;

        /// <summary>UI position minus canvas position, derived once from the reference file placed
        /// like a window picture. Falls back to the given file itself if the reference is missing.
        /// </summary>
        private Vector2 GetViewportCanvasOffset(UWGameUI ui, string path, RectInt block)
        {
            if (!s_viewportOffsetKnown)
            {
                string referencePath = Path.Combine(_player.CutsPath, ViewportReferenceFile);
                RectInt reference = File.Exists(referencePath) ? MeasurePaintedBlock(referencePath) : block;

                s_viewportOffset = UWClassicScreen.GetViewportPictureCorner(new Vector2(reference.width, reference.height))
                    - new Vector2(reference.x, reference.y);
                s_viewportOffsetKnown = File.Exists(referencePath);
            }

            return s_viewportOffset;
        }

        /// <summary>The painted block of a file (UWCutscene.MeasurePaintedBlock) as a rectangle.</summary>
        private static RectInt MeasurePaintedBlock(string path)
        {
            UWCutscene.MeasurePaintedBlock(path, out int x, out int y, out int width, out int height);

            return new RectInt(x, y, width, height);
        }

        /// <summary>Opens an animation file of the CUTS folder, places it (PlaceViewportCrop) and
        /// shows its frame 0; a missing or unreadable file pauses the picture track.</summary>
        public UWCutscene OpenAnimation(string fileName)
        {
            try
            {
                string path = Path.Combine(_player.CutsPath, fileName);

                if (!File.Exists(path))
                {
                    Debug.LogWarning("UWIntroPlayer: " + fileName + " missing, picture track paused.");
                    _animation = null;
                    return null;
                }

                _animation = new UWCutscene(path);

                PlaceViewportCrop(path);

                ShowFrame(0);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("UWIntroPlayer: " + fileName + " not readable - " + error.Message);
                _animation = null;
            }

            return _animation;
        }

        /// <summary>Shows a frame. If the number is outside the file, the last frame simply
        /// stays up - the counter keeps running anyway, because the script regularly
        /// counts past the end of the file and playback would otherwise get stuck.</summary>
        public void ShowFrame(int frame)
        {
            if (_animation == null || _pictureImage == null)
                return;

            if (frame < 0 || frame >= _animation.FrameCount)
                return;

            byte[] pixels = _animation.GetFrame(frame);

            for (int y = 0; y < _animation.Height; y++)
            {
                // The texture is built bottom-up, the picture top-down.
                int sourceRow = y * _animation.Width;
                int targetRow = (_animation.Height - 1 - y) * _animation.Width;

                for (int x = 0; x < _animation.Width; x++)
                {
                    byte index = pixels[sourceRow + x];

                    _pictureBuffer[targetRow + x] = new Color32(
                        _animation.PaletteRgb[(index * 3) + 0],
                        _animation.PaletteRgb[(index * 3) + 1],
                        _animation.PaletteRgb[(index * 3) + 2],
                        255);
                }
            }

            _pictureTexture.SetPixels32(_pictureBuffer);
            _pictureTexture.Apply();
            _pictureImage.enabled = true;
        }

        /// <summary>
        /// THE SECOND GAME'S SCREEN (UWCutsceneRunnerUw2, UW2 plan phase 5 part C): 320 by 200 palette indices, top-down,
        /// through the palette the DAC showed (6 bits a colour, widened as the VGA's DAC put them out). The fades are the
        /// palette's own there, so the tint stays full.
        /// </summary>
        public void ShowIndexed(byte[] indices, byte[] palette6, byte[] overlay = null, byte[] overlayPalette6 = null)
        {
            if (_pictureImage == null || _pictureTexture == null || indices == null || palette6 == null)
                return;

            for (int colour = 0; colour < 256; colour++)
            {
                _palette8[colour] = new Color32(Widen(palette6[colour * 3]), Widen(palette6[(colour * 3) + 1]),
                    Widen(palette6[(colour * 3) + 2]), 255);

                if (overlayPalette6 != null)
                    _overlay8[colour] = new Color32(Widen(overlayPalette6[colour * 3]), Widen(overlayPalette6[(colour * 3) + 1]),
                        Widen(overlayPalette6[(colour * 3) + 2]), 255);
            }

            bool hasOverlay = overlay != null && overlayPalette6 != null;

            for (int y = 0; y < ScreenHeight; y++)
            {
                // The texture is built bottom-up, the picture top-down.
                int sourceRow = y * ScreenWidth;
                int targetRow = (ScreenHeight - 1 - y) * ScreenWidth;

                for (int x = 0; x < ScreenWidth; x++)
                {
                    byte overlayIndex = hasOverlay ? overlay[sourceRow + x] : (byte)0;

                    _pictureBuffer[targetRow + x] = overlayIndex != 0 ? _overlay8[overlayIndex] : _palette8[indices[sourceRow + x]];
                }
            }

            _pictureTexture.SetPixels32(_pictureBuffer);
            _pictureTexture.Apply();
            _pictureImage.enabled = true;
            SetBrightness(1f);
        }

        private readonly Color32[] _palette8 = new Color32[256];

        private readonly Color32[] _overlay8 = new Color32[256];

        /// <summary>A 6-bit DAC value as 8 bits (the top bits repeated, so 63 is 255).</summary>
        private static byte Widen(byte value)
        {
            int masked = value & 0x3F;

            return (byte)((masked << 2) | (masked >> 4));
        }

        /// <summary>Tints the picture track - the fades, and 1 before the logos and the victory
        /// screens.</summary>
        public void SetBrightness(float brightness)
        {
            _brightness = brightness;

            if (_pictureImage != null)
                _pictureImage.color = new Color(_brightness, _brightness, _brightness, 1f);
        }

        /// <summary>A line of the interpreter: its subtitle (null while the recording speaks) and
        /// from when it goes - until on the unscaled clock.</summary>
        public void ShowLine(string subtitle, int colourIndex, float until)
        {
            ShowSubtitle(subtitle, GetColour(colourIndex));

            _subtitleUntil = until;
        }

        /// <summary>Hides the subtitle once its time is up - asked every frame while a sequence
        /// plays.</summary>
        public void HideSubtitleWhenDue()
        {
            if (_subtitleImage != null && UWTextLabel.Get(_subtitleImage).IsShown && Time.unscaledTime >= _subtitleUntil)
                UWTextLabel.Hide(_subtitleImage);
        }

        /// <summary>
        /// The colour value from the script is a palette index - into the palette of the running
        /// animation file, not palette 0 from PALS.DAT: there 244 and
        /// 245 are almost black, and the lines of the Baron and his daughter in the end sequence would stay
        /// invisible. In the files of CS000 and CS001, 240 is grey, 241 blue,
        /// 244 purple and 245 orange. Palette 0 remains the fallback when no file is open.
        /// </summary>
        private Color32 GetColour(int colourIndex)
        {
            if (_animation != null && _animation.PaletteRgb != null && colourIndex >= 0 && colourIndex < 256)
                return new Color32(_animation.PaletteRgb[colourIndex * 3], _animation.PaletteRgb[(colourIndex * 3) + 1],
                    _animation.PaletteRgb[(colourIndex * 3) + 2], 255);

            try
            {
                byte[] rgb = _player.Data.GameData.Palettes.GetPalette(0).GetRGB((byte)colourIndex);

                if (rgb[0] == 0 && rgb[1] == 0 && rgb[2] == 0)
                    return new Color32(255, 255, 255, 255);

                return new Color32(rgb[0], rgb[1], rgb[2], 255);
            }
            catch
            {
                return new Color32(255, 255, 255, 255);
            }
        }

        public void ShowSubtitle(string text, Color32 colour)
        {
            if (_subtitleImage == null)
                return;

            if (string.IsNullOrEmpty(text))
            {
                UWTextLabel.Hide(_subtitleImage);
                return;
            }

            // FONTBIG.SYS: UW.EXE PlayCutscene_ovr105_1402 opens it before every cutscene and
            // switches back to font5x6p.sys afterwards.
            UWFont font = _player.Data.GameData.Fonts.Get(UWFonts.FontType.Big);
            List<string> lines = UWFontRenderer.WrapText(font, text, SubtitleWidth);

            // Centred, as the cutscenes show it; the old subtitle goes back to UWTextTextures.
            UWTextLabel.Get(_subtitleImage).SetText(font, lines, SubtitleWidth, new[] { colour }, UWTextRaster.ColoursEnum.Codes,
                true, FilterMode.Point);
        }

        /// <summary>
        /// Draws one of the full-screen pictures from the BYT files into the picture track. Row 0 of the
        /// source is at the top, Unity starts at the bottom - hence the flip.
        /// </summary>
        public bool DrawFullScreenBitmap(UWTexture.TextureTypes type)
        {
            EnsureCanvas();
            PlacePicture(false);

            DataImport data = _player.Data;

            if (data == null || _pictureBuffer == null)
                return false;

            UWTexture source;

            // Through GetTextureByType: a language's own picture of the screen (UWPicturePack, WIN1.png).
            source = data.GameData.Textures.BitmapFiles.ContainsKey(type) ? data.GameData.Textures.GetTextureByType(type, 0) : null;

            if (source == null)
                return false;

            UWColor32[] colours = source.GetUWColor32();

            if (colours == null)
                return false;

            for (int pixel = 0; pixel < _pictureBuffer.Length; pixel++)
                _pictureBuffer[pixel] = new Color32(0, 0, 0, 255);

            int width = Mathf.Min(source.Width, ScreenWidth);
            int height = Mathf.Min(source.Height, ScreenHeight);

            for (int y = 0; y < height; y++)
            {
                int sourceRow = (source.Height - 1 - y) * source.Width;
                int targetRow = y * ScreenWidth;

                for (int x = 0; x < width; x++)
                {
                    int sourceIndex = sourceRow + x;

                    if (sourceIndex < 0 || sourceIndex >= colours.Length)
                        continue;

                    _pictureBuffer[targetRow + x] =
                        new Color32(colours[sourceIndex].R, colours[sourceIndex].G, colours[sourceIndex].B, 255);
                }
            }

            _pictureTexture.SetPixels32(_pictureBuffer);
            _pictureTexture.Apply(false, false);

            return true;
        }

        /// <summary>Clears the picture track to black without hiding it.</summary>
        public void FillBlack()
        {
            if (_pictureBuffer == null || _pictureTexture == null)
                return;

            for (int pixel = 0; pixel < _pictureBuffer.Length; pixel++)
                _pictureBuffer[pixel] = new Color32(0, 0, 0, 255);

            UploadPicture();
        }

        /// <summary>Hands the picture track's pixels to its texture (after FillBlack or the victory
        /// screens' text).</summary>
        public void UploadPicture()
        {
            _pictureTexture.SetPixels32(_pictureBuffer);
            _pictureTexture.Apply(false, false);
        }

        public void ShowPicture()
        {
            _pictureImage.enabled = true;
        }

        public void HidePicture()
        {
            if (_pictureImage != null)
                _pictureImage.enabled = false;
        }

        public void EnsureCanvas()
        {
            if (_canvas != null)
                return;

            // Fitted whole into the window, bars over and under it when narrow (UWUiFit).
            _canvas = UWUiKit.CreateClassicCanvas(_player.transform, "UW Intro Canvas", UWUiSorting.Intro);

            // The black backdrop first, then the frame for full-screen pictures - see _fullScreenFrame.
            _backdrop = UWUiKit.CreateBackdrop(_canvas.transform, "Backdrop", Color.black);
            _backdrop.enabled = false;

            _fullScreenFrame = UWUiKit.CreateClassicFrame(_canvas.transform, "Full screen frame");

            // Picture track first, so the subtitle lies on top of it.
            _pictureTexture = new Texture2D(ScreenWidth, ScreenHeight, TextureFormat.RGBA32, false);
            _pictureTexture.name = "UWIntroPlayer.cs:988";
            _pictureTexture.filterMode = FilterMode.Point;
            _pictureTexture.wrapMode = TextureWrapMode.Clamp;
            _pictureBuffer = new Color32[ScreenWidth * ScreenHeight];

            // Over the whole canvas; the pivot stays in the middle, Unity's default.
            _pictureImage = UWUiKit.CreateRawImage(_canvas.transform, "Picture", UWUiKit.Centre, UWUiKit.Centre);
            UWUiKit.Stretch(_pictureImage.rectTransform);
            _pictureImage.texture = _pictureTexture;

            // AT THE FRAME'S BOTTOM, not the window's: in a window narrower than the frame the canvas
            // reaches into the bars, and the text would stand at the window's edge far below the picture.
            // Placed in LateUpdate with the frame's shift.
            _subtitleImage = UWUiKit.CreateRawImage(_canvas.transform, "Subtitle", UWUiKit.Centre, new Vector2(0.5f, 0f));
            PlaceSubtitle();

            // THE SUBTITLE'S PIXELS AT THE PICTURE'S PROPORTION: its 320 units sit on the canvas, not in the
            // frame, so the 4:3 squeeze would pass it by - and a canvas fitted by the height of a 3:2 window
            // is only 300 units wide with 4:3 on, so the text would run off the screen.
            _subtitleImage.gameObject.AddComponent<UWPixelAspectFrame>();
        }

        /// <summary>The black backdrop follows the picture: on behind every full-screen picture,
        /// off in the viewport, where the game around it belongs to the scene. After the
        /// coroutines and before drawing, so it never lags a frame.</summary>
        public void LateUpdate()
        {
            if (_backdrop == null || _pictureImage == null)
                return;

            bool on = _pictureImage.enabled && !_inViewport;

            if (_backdrop.enabled != on)
                _backdrop.enabled = on;

            if (_modernFrame != null)
                _modernFrame.enabled = _pictureImage.enabled && _inViewport && _inModernFrame;

            FollowFrame();

            // The hole black around the crop while it plays in the classic view (UWHudPictures.PictureBackdrop), told on a
            // change only (the second game's window never sets it).
            bool sides = _pictureImage.enabled && _inViewport && _cropPlaced && !_inModernFrame;
            UWGameUI gameUi = sides != _sidesShown ? _player.Scene.GameUi : null;

            if (gameUi != null)
            {
                gameUi.Pictures.SetCutsceneInView(sides);
                _sidesShown = sides;
            }

            // WITH THE HELP OPEN THE PICTURE SLIDES LEFT with the game frame (a dream played while the help is open would lie
            // partly under it) - the same shift the conversation's frame follows (UWClassicConversationRenderer.Tick).
            if (_fullScreenFrame != null)
                _fullScreenFrame.anchoredPosition = new Vector2(UWHelpLayout.FrameShift(UWUiFit.CanvasWidth), 0f);

            PlaceSubtitle();
        }

        /// <summary>Where the viewport picture was cut out (PlaceViewportCrop), in the frame's reference pixels.</summary>
        private Vector2 _cropCorner;

        private Vector2 _cropSize;

        private bool _cropPlaced;

        /// <summary>What UWHudPictures was last told: a crop in the classic view.</summary>
        private bool _sidesShown;

        /// <summary>
        /// THE VIEWPORT PICTURE FOLLOWS THE FRAME (dying with the help open, the help closed, the frame slides back to the
        /// middle and the death sequence has to follow): its place is screen fractions, so it is taken anew each frame from the
        /// classic screen's mapping while the frame moves. The modern scheme's leather frame lies in the middle and does not
        /// move.
        /// </summary>
        private void FollowFrame()
        {
            if (!_cropPlaced || !_inViewport || _inModernFrame || _pictureImage == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            UWGameUI ui = _player.Scene.GameUi;

            if (ui == null)
                return;

            Rect screen = CropScreenRect(ui, _cropCorner, _cropSize);
            RectTransform rect = (RectTransform)_pictureImage.transform;
            Vector2 min = new Vector2(screen.xMin / Screen.width, screen.yMin / Screen.height);
            Vector2 max = new Vector2(screen.xMax / Screen.width, screen.yMax / Screen.height);

            if (rect.anchorMin != min || rect.anchorMax != max)
            {
                rect.anchorMin = min;
                rect.anchorMax = max;
            }
        }

        /// <summary>The crop's screen rectangle: moved with the middle of the hole Classic Wide widens (the anvil's sequence
        /// stands at the hole's middle with the world around it), as the window pictures
        /// (UWClassicWide.InHole); the hole around is black meanwhile (UWHudPictures.PictureBackdrop). At the original's 320 it
        /// is unchanged.</summary>
        private static Rect CropScreenRect(UWGameUI ui, Vector2 corner, Vector2 size)
        {
            return ui.ClassicScreen.GetUiPictureScreenRect(corner + new Vector2(UWClassicWide.Left, 0f), size);
        }

        /// <summary>The subtitle's bottom SubtitleBottomOffset above the frame's bottom, centred under
        /// the frame and sliding with it.</summary>
        private void PlaceSubtitle()
        {
            if (_subtitleImage == null)
                return;

            Vector2 at = new Vector2(UWHelpLayout.FrameShift(UWUiFit.CanvasWidth),
                (-UWUiFit.FrameHeight * 0.5f) + _player.SubtitleBottomOffset);

            if (_subtitleImage.rectTransform.anchoredPosition != at)
                _subtitleImage.rectTransform.anchoredPosition = at;
        }
    }
}
