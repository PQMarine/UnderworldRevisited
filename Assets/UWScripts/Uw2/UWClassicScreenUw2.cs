using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC SCREEN AS A PICTURE (UW1's is UWClassicScreen): its game screen (BYT.ARK block 4,
    /// UWClassicLayoutUw2.Frame) fitted whole into the window (UWUiFit), at the CRT's 4:3 when the classic screen is shown that
    /// way (UWClassicScreen.HorizontalPixelFactor), black bars beside or above and below it, widened by the widescreen box
    /// (UWClassicWide), the 3D view in its hole (UWViewportCameraUw2). In the modern scheme it hides. A screen point in the
    /// original's columns and rows is asked here.
    /// </summary>
    public sealed class UWClassicScreenUw2
    {
        private UWInput Input => _screen.Scene.Input;

        public UWClassicScreenUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private GameObject _canvasRoot;

        /// <summary>The 320 x 200 frame the classic HUD's parts draw on.</summary>
        internal RectTransform Frame { get; private set; }

        private RectTransform _leftBar;

        private RectTransform _rightBar;

        private RectTransform _topBar;

        private RectTransform _bottomBar;

        private Image _screenImage;

        /// <summary>The screen's own sprite, the original's 320 columns.</summary>
        private Sprite _screenSprite;

        private Texture2D _wideScreen;

        private int _screenExtra;

        /// <summary>The canvas as the first game's (UWGameUI.BuildCanvas): bars on all four sides, the
        /// 320 x 200 frame centred between them, the screen's picture filling it; the parts draw over it
        /// (UWClassicHudUw2.Build).</summary>
        internal void Build()
        {
            _canvasRoot = UWUiKit.CreateClassicCanvas(_screen.transform, "UW2 Classic Canvas", UWUiSorting.Classic).gameObject;

            RectTransform canvas = (RectTransform)_canvasRoot.transform;

            _leftBar = CreateSideBar("BackdropLeft", canvas, 0f);
            _rightBar = CreateSideBar("BackdropRight", canvas, 1f);
            _topBar = CreateBar("BackdropTop", canvas, 1f);
            _bottomBar = CreateBar("BackdropBottom", canvas, 0f);

            GameObject frameObject = new GameObject("GameFrame", typeof(RectTransform));
            frameObject.transform.SetParent(canvas, false);
            Frame = (RectTransform)frameObject.transform;
            Frame.anchorMin = new Vector2(0.5f, 0.5f);
            Frame.anchorMax = new Vector2(0.5f, 0.5f);
            Frame.pivot = new Vector2(0.5f, 0.5f);
            Frame.sizeDelta = new Vector2(UWUiFit.FrameWidthUnits, UWUiFit.FrameHeight);
            Frame.anchoredPosition = Vector2.zero;

            UWTexture main = _screen.Data.GameData.Textures != null ? _screen.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0) : null;
            Image screen = UWUiKit.CreateFrameImage(Frame, "GameScreen", 0f, 0f, UWUiFit.FrameWidthUnits, UWUiFit.FrameHeight, Color.white);

            UWUiKit.Stretch(screen.rectTransform);

            _screenImage = screen;

            if (main != null)
            {
                _screenSprite = UWHudKitUw2.WholeSprite(ScreenWithView(main));
                screen.sprite = _screenSprite;
            }
            else
                Debug.LogWarning("[Session] No game screen in BYT.ARK (block " + UWClassicLayoutUw2.Frame.GameScreenBlock + ").");
        }

        /// <summary>The frame's widening starts once every part stands on it.
        /// THE WIDESCREEN BOX: the first game's mechanism (UWClassicWide) on this frame with this game's cuts - every part moves
        /// by its place's band, the weapon's window with the view's middle (its left edge is the view band's cut), the scroll's
        /// paper grows, the active spells move with their hollow.</summary>
        internal void AttachWidening()
        {
            UWClassicWide.Attach(Frame, UWClassicWideGeometry.Uw2);
        }

        /// <summary>The screen is up (UWSceneUw2.IsClassicActive).</summary>
        public bool IsShown { get; private set; }

        /// <summary>The canvas stands.</summary>
        internal bool IsBuilt => _canvasRoot != null;

        /// <summary>The screen stands and the window has a size: a frame can be laid out.</summary>
        internal bool CanLayOut => _canvasRoot != null && Screen.width > 0 && Screen.height > 0;

        /// <summary>The screen each late frame: shown, the frame fitted into the window and the view in its hole; else hidden and
        /// the view the modern scheme's.</summary>
        internal void LayOut(bool shown)
        {
            _canvasRoot.SetActive(shown);

            if (shown)
            {
                IsShown = true;
                LayOutFrame();

                return;
            }

            // No columns put in while the classic screen is not shown (the help's slide reads them, UWHelpLayout).
            UWClassicWide.Update(false);

            // The classic pointer goes with the screen (the modern scheme looks with the mouse).
            if (IsShown)
                Input.Pointer.SetPicture(null, Vector2.zero);

            _screen.Viewport.ShowModern();
            IsShown = false;
        }

        private void LayOutFrame()
        {
            // THE WIDESCREEN BOX: the columns put in, the first game's rule (UWClassicWide.Update; none while
            // the conversation screen or the map shows - they keep the original's 320, as the first game's conversation frame and
            // map); the frame as wide, its picture widened by this game's cuts.
            UWClassicWide.Update(_screen.Scene.Settings.ClassicWidescreen && !_screen.Scene.Screens.IsConversationOpen && !_screen.Scene.Uw2.IsMapOpen);
            EnsureWideScreen(UWClassicWide.Extra);
            Frame.sizeDelta = new Vector2(UWUiFit.FrameWidthUnits + UWClassicWide.Extra, UWUiFit.FrameHeight);

            float factor = UWClassicScreen.HorizontalPixelFactor;
            float scale = UWUiFit.Scale;
            float side = LeftUnits(factor);
            float vertical = Mathf.Max(0f, (UWUiFit.CanvasHeight - UWUiFit.FrameHeight) / 2f);

            // THE HELP SLIDES THE FRAME TO THE LEFT as in the first game, so the help does not lie over the picture: squeezed to
            // 4:3 by the pixel factor, moved by UWHelpLayout.FrameShift.
            float shift = UWHelpLayout.FrameShift(UWUiFit.CanvasWidth);

            Frame.localScale = new Vector3(factor, 1f, 1f);
            Frame.anchoredPosition = new Vector2(shift, Frame.anchoredPosition.y);
            _leftBar.sizeDelta = new Vector2(side, _leftBar.sizeDelta.y);
            _rightBar.sizeDelta = new Vector2(Mathf.Max(0f, SideUnits(factor) - shift), _rightBar.sizeDelta.y);
            _topBar.sizeDelta = new Vector2(_topBar.sizeDelta.x, vertical);
            _bottomBar.sizeDelta = new Vector2(_bottomBar.sizeDelta.x, vertical);

            // The view's window in screen pixels (origin bottom left), as UWClassicGeometry places the
            // first game's hole.
            float left = (side * scale) + (UWClassicLayoutUw2.Frame.ViewWindowLeft * scale * factor);
            float bottom = UWUiFit.BottomMarginPixels
                + ((UWUiFit.FrameHeight - UWClassicLayoutUw2.Frame.ViewWindowTop - UWClassicLayoutUw2.Frame.ViewWindowHeight) * scale);
            // Widened by the columns put in (its left edge is the view band's first cut: it stays).
            float width = (UWClassicLayoutUw2.Frame.ViewWindowWidth + UWClassicWide.Extra) * scale * factor;
            float height = UWClassicLayoutUw2.Frame.ViewWindowHeight * scale;

            _screen.Viewport.ShowClassic(new Rect(left, bottom, width, height), factor);
        }

        /// <summary>A screen point as the original's column and row (top down), false off the frame. Clicks
        /// ask with our pointer's position (UWPointer.Position): the system mouse is captured on this screen
        /// and stands in the window's middle. THE WIDESCREEN BOX: the widened frame's column back to the original's by this
        /// game's cuts (UWClassicWide.OriginalX, the first game's rule) - the columns put in belong to no area of the
        /// original's.</summary>
        public bool TryGetOriginalPoint(Vector2 screen, out float column, out float row)
        {
            // The engine-free arithmetic (UWClassicGeometry.TryGetOriginalPointFromTop); the outputs are read on true only.
            bool onFrame = Geometry.TryGetOriginalPointFromTop(screen.x, screen.y, out column, out row);

            return IsShown && onFrame;
        }

        /// <summary>The fit of this moment as the first game's screen hands it (UWClassicScreen.Current): the scale, the pixel
        /// proportion, the bar left of the frame (with the help's slide), the bar under it, the widening and this game's cuts.</summary>
        public UWClassicGeometry Geometry
        {
            get
            {
                float factor = UWClassicScreen.HorizontalPixelFactor;
                float scale = UWUiFit.Scale;

                return new UWClassicGeometry(scale, factor, LeftUnits(factor) * scale, UWUiFit.BottomMarginPixels, UWClassicWide.Extra,
                    UWClassicWide.Geometry);
            }
        }

        /// <summary>Whether a screen point lies in the view's window on the classic screen - where a press
        /// of the left button starts the walk (UWPlayerInput).</summary>
        public bool IsInViewWindow(Vector2 screen)
        {
            return IsShown && _screen.Viewport.Camera.pixelRect.Contains(screen);
        }

        /// <summary>Whether a screen point lies in the 3D view - everywhere in the modern scheme, inside
        /// the window on the classic screen (a click on the frame uses nothing).</summary>
        public bool IsInView(Vector2 screen)
        {
            return !IsShown || _screen.Viewport.Camera.pixelRect.Contains(screen);
        }

        /// <summary>
        /// The frame's picture for the columns put in: the screen with its view cut out at 0, else this game's
        /// frame widened (UWClassicWideBuilder: the right block moved whole, the left part grown, the view's window clear),
        /// made anew when the width changes, through the colour help as the screen's.
        /// </summary>
        private void EnsureWideScreen(int extra)
        {
            if (_screenImage == null || extra == _screenExtra)
                return;

            _screenExtra = extra;

            if (_wideScreen != null)
            {
                Object.Destroy(_wideScreen);
                _wideScreen = null;
            }

            if (extra <= 0 || _screen.Data.GameData.Textures == null)
            {
                _screenImage.sprite = _screenSprite;
                return;
            }

            int capturedExtra = extra;
            System.Func<byte[]> bytes = () => UWUploadPixels.FromPicture(UWClassicWideBuilder.Build(_screen.Data.GameData.Textures, capturedExtra).Picture, UWColourVision.Filter);
            int width = UWClassicLayout.Screen.Width + capturedExtra;

            _wideScreen = _screen.Pictures.FollowColours(UWTextureFactory.Upload(bytes(), width, UWClassicLayout.Screen.Height, FilterMode.Point,
                TextureWrapMode.Clamp, "UW2 game screen widened " + capturedExtra), bytes);
            _screenImage.sprite = UWHudKitUw2.WholeSprite(_wideScreen);
        }

        /// <summary>The game screen opaque, with the view's window cleared so the camera shows through it.
        /// The picture paints the window in index 0 and edges it in index 1; the view shows in rows 17 to
        /// 143 (place_3d_view's window from 17, UWClassicLayoutUw2.Frame.RenderTop; the black row 16 above it
        /// stays, as in the original), the frame's line under it stays.</summary>
        private Texture2D ScreenWithView(UWTexture main)
        {
            return _screen.Pictures.FollowColours(_screen.Pictures.Own(UWTextureFactory.Upload(ScreenWithViewBytes(main), main.Width, main.Height, FilterMode.Point,
                TextureWrapMode.Clamp, "UW2 game screen")), () => ScreenWithViewBytes(main));
        }

        private static byte[] ScreenWithViewBytes(UWTexture main)
        {
            byte[] rgba = UWUploadPixels.FromTexture(main, UWColourVision.Filter);
            int width = main.Width;
            int height = main.Height;

            for (int at = 3; at < rgba.Length; at += UWUploadPixels.BytesPerPixel)
                rgba[at] = 255;

            for (int row = UWClassicLayoutUw2.Frame.RenderTop;
                row < UWClassicLayoutUw2.Frame.ViewWindowTop + UWClassicLayoutUw2.Frame.ViewWindowHeight; row++)
            {
                // Rows bottom up in the upload.
                int line = (height - 1 - row) * width;

                for (int column = UWClassicLayoutUw2.Frame.ViewWindowLeft;
                    column < UWClassicLayoutUw2.Frame.ViewWindowLeft + UWClassicLayoutUw2.Frame.ViewWindowWidth; column++)
                {
                    int at = (line + column) * UWUploadPixels.BytesPerPixel;

                    rgba[at + 0] = 0;
                    rgba[at + 1] = 0;
                    rgba[at + 2] = 0;
                    rgba[at + 3] = 0;
                }
            }

            return rgba;
        }

        /// <summary>The bar beside the frame in canvas units.</summary>
        private static float SideUnits(float factor)
        {
            return Mathf.Max(0f, (UWUiFit.CanvasWidth - ((UWUiFit.FrameWidthUnits + UWClassicWide.Extra) * factor)) / 2f);
        }

        /// <summary>The frame's left edge from the canvas' left, with the help's slide (UWHelpLayout.FrameShift).</summary>
        private static float LeftUnits(float factor)
        {
            return Mathf.Max(0f, SideUnits(factor) + UWHelpLayout.FrameShift(UWUiFit.CanvasWidth));
        }

        private static RectTransform CreateSideBar(string name, RectTransform parent, float edge)
        {
            RectTransform rect = (RectTransform)UWUiKit.CreateFrameImage(parent, name, 0f, 0f, 0f, 0f, Color.black).transform;

            rect.anchorMin = new Vector2(edge, 0f);
            rect.anchorMax = new Vector2(edge, 1f);
            rect.pivot = new Vector2(edge, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            return rect;
        }

        private static RectTransform CreateBar(string name, RectTransform parent, float edge)
        {
            RectTransform rect = (RectTransform)UWUiKit.CreateFrameImage(parent, name, 0f, 0f, 0f, 0f, Color.black).transform;

            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;

            return rect;
        }
    }
}
