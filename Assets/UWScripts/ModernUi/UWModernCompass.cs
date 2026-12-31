using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE ORIGINAL'S COMPASS IN THE MODERN INTERFACE: an element of its own, placed freely.
    ///
    /// The classic frame's compass (UWHudCompass) is a disc of four background pictures and sixteen
    /// needles from COMPASS.GR, each at its own measured place. Here disc and needle of a step are
    /// composed into ONE picture per step, over the box all of them take together, so the element
    /// keeps one size whatever the heading; the step is the classic compass's own
    /// (UWHudCompass.CurrentStep), frozen in the void as there. Scaled by whole pixels like the rest
    /// of the modern HUD (UWModernUi.PixelScale) and the element's own size, placed by
    /// UWModernLayout - by default top centre under the heading strip. A click reports the status,
    /// as the classic compass and the heading do.
    ///
    /// Shown under Customize when switched on in the layout editor (UWModernLayout.IsCompassShown);
    /// the heading's text then gives way to it.
    ///
    /// ITS BACK is a GENERATED one (UWModernBacks, UWBackdropArt): none by default, else an oval or a
    /// rectangle in leather, marble, stone or bronze with clouds or one of three wall textures and an
    /// optional border, the room of Pad around the cross.
    ///
    /// ALWAYS FREED: the cross without the disc's stone (UWHudCompass.BuildComposite freed,
    /// UWHudArt.CompassCrossMask). The original's compass lay embedded in the frame, and lifted out of
    /// it a back of the frame's slate or the original disc looks stuck on; the free cross looks best.
    ///
    /// PER GAME (UWCompassGeometry): the second game's disc is the middle recess of its marble ledge,
    /// the compass laid on it whole, no movement arrows; the power gem lies in the compass's middle as on
    /// that game's frame - this element draws it there (the live picture, IUWModernArt.PowerGem) while it is not apart
    /// (UWModernLayout.IsGemInCompass), and the vitals leave it out.
    /// </summary>
    public class UWModernCompass : IUWModernPart
    {
        private RawImage _image;

        /// <summary>The pictures by step, back and look, each built for the colours (UWArtCache).</summary>
        private readonly UWArtCache<int> _steps = new UWArtCache<int>();

        /// <summary>The room around the cross when it has a back.</summary>
        private const int Pad = 5;

        /// <summary>The stone disc without the cross (IsCompassDisc), built once per colour help and
        /// outline.</summary>
        private readonly UWVersionedTexture _disc = new UWVersionedTexture();

        /// <summary>The room around the picture the current one has (Pad with a back, else 0).</summary>
        private int _shownPad;

        private Texture2D _shown;

        /// <summary>The power gem in the compass (the second game), over the compass.</summary>
        private RawImage _gem;

        /// <summary>Where it was drawn on the screen (bottom-left origin); empty while hidden.</summary>
        public Rect ScreenRect { get; private set; }

        private UWModernUi Modern { get; }

        public UWModernCompass(UWModernUi modern)
        {
            Modern = modern;
        }

        public void Build(Transform root)
        {
            _image = UWUiKit.CreateRawImage(root, "Compass", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            UWPixelArtUI.Apply(_image);
            _gem = UWUiKit.CreateRawImage(root, "Power gem in the compass", new Vector2(0f, 0f), new Vector2(0f, 0f));
            UWPixelArtUI.Apply(_gem);
            _gem.enabled = false;
        }

        /// <summary>Once a frame while the modern HUD shows; pixelScale is UWModernUi.PixelScale.</summary>
        public void Update(float pixelScale)
        {
            ScreenRect = Rect.zero;

            if (_image == null)
                return;

            if (!Modern.Layout.IsCompassShown || Modern.Session == null || Modern.Data == null)
            {
                _image.enabled = false;
                _gem.enabled = false;
                return;
            }

            int step = Modern.Session.World.CompassStep;
            UWModernBacks.Back back = Modern.BackOf(UWModernLayout.ElementEnum.Compass);
            bool disc = Modern.Layout.IsCompassDisc;
            bool whole = Modern.Layout.IsClassic;
            int key = (((((back.Key * 100) + step) * 4) + (disc ? 1 : 0) + (disc && Modern.ClassicPlus.CompassOutline ? 2 : 0)) * 2)
                + (whole ? 1 : 0);

            // The colour help changes the pictures (UWColourVision): built anew then.
            UWArtStamp stamp = UWVersionedTexture.Colours();

            if (!_steps.TryGet(key, stamp, out Texture2D texture))
                texture = _steps.Set(key, stamp, BuildTexture(step, back, disc));

            if (texture == null)
            {
                _image.enabled = false;
                _gem.enabled = false;
                return;
            }

            float scale = pixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.Compass);
            float width = texture.width * scale * UWModernHudArt.PixelAspectX;
            float height = texture.height * scale;
            float top = (4f + UWModernHudArt.StripHeight + 2f) * pixelScale;

            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Compass,
                new Rect((Screen.width - width) * 0.5f, Screen.height - top - height, width, height));

            Modern.Layout.Report(UWModernLayout.ElementEnum.Compass, placed);

            _image.texture = texture;
            _image.enabled = true;
            ((RectTransform)_image.transform).anchoredPosition = new Vector2(Mathf.Round(placed.center.x - (Screen.width * 0.5f)),
                -(Screen.height - placed.yMax));
            ((RectTransform)_image.transform).sizeDelta = new Vector2(width, height);

            ScreenRect = placed;
            _shown = texture;
            _shownPad = back.Shape == UWBackdropArt.ShapeEnum.None ? 0 : Pad;

            PlaceGem(placed, scale, disc);
        }

        /// <summary>The power gem at its place in the compass (UWCompassGeometry.GemOnCross; on the disc moved by where the
        /// compass lies on it), the back's room in, at the compass's scale - while it lies in the compass.</summary>
        private void PlaceGem(Rect placed, float scale, bool disc)
        {
            Texture2D gem = Modern.Layout.IsGemInCompass ? Modern.Session.Art.PowerGem : null;

            _gem.enabled = gem != null;

            if (gem == null)
                return;

            UWTextures textures = Modern.Data.GameData.Textures;
            UWCompassGeometry at = UWCompassGeometry.Of(textures);
            int discX = 0;
            int discY = 0;

            if (disc)
                at.CrossOnDisc(textures, out discX, out discY);

            at.GemOnCross(textures, out int gemX, out int gemY);

            float aspect = scale * UWModernHudArt.PixelAspectX;
            float x = placed.x + ((_shownPad + discX + gemX) * aspect);
            float top = placed.yMax - ((_shownPad + discY + gemY) * scale);

            _gem.texture = gem;

            RectTransform rect = (RectTransform)_gem.transform;

            rect.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(top - (gem.height * scale)));
            rect.sizeDelta = new Vector2(gem.width * aspect, gem.height * scale);
        }

        /// <summary>
        /// The movement arrow on the stone disc under a screen point, -1 for none or without the
        /// disc - the original's click areas (UWHudArt.CompassDiscArrowAt), so the arrows work as on
        /// the classic frame (UWModernHudInput.UpdateMoveArrowClicks).
        /// </summary>
        public int ArrowAt(Vector2 pointer)
        {
            if (!Modern.Layout.IsCompassDisc || _shown == null || ScreenRect.width <= 0f || !ScreenRect.Contains(pointer)
                || !UWCompassGeometry.Of(Modern.Data.GameData.Textures).HasArrows)
                return -1;

            float x = (pointer.x - ScreenRect.x) / ScreenRect.width * _shown.width;
            float y = (ScreenRect.yMax - pointer.y) / ScreenRect.height * _shown.height;

            return UWHudArt.CompassDiscArrowAt(Mathf.FloorToInt(x) - _shownPad, Mathf.FloorToInt(y) - _shownPad);
        }

        /// <summary>The freed cross - on the stone disc with the arrows (disc), the cross's box
        /// lying at its place on the pedestal (MAIN.BYT 112/131) - and on its generated back when it
        /// has one.</summary>
        private Texture2D BuildTexture(int step, UWModernBacks.Back back, bool disc)
        {
            // CLASSIC WIDE: the original's disc and needle pictures whole, as the classic scheme lays
            // them over the frame - they cover the needle baked into it, which the freed cross would
            // leave showing; no back.
            if (Modern.Layout.IsClassic)
                return Modern.Session.Art.Compass(step, false);

            // On the second game's disc the compass whole: its face covers the cross baked into the recess.
            Texture2D cross = Modern.Session.Art.Compass(step, !disc || UWCompassGeometry.Of(Modern.Data.GameData.Textures).IsFreedOnDisc);

            if (cross != null && disc)
                cross = OnDisc(cross);

            if (cross == null || back.Shape == UWBackdropArt.ShapeEnum.None)
                return cross;

            int width = cross.width + (2 * Pad);
            int height = cross.height + (2 * Pad);
            Texture2D texture = UWModernHudArt.BuildBackdrop(Modern.Data.GameData.Textures, width, height, back, Modern.Filter);
            Color32[] pixels = texture.GetPixels32();
            Color32[] crossPixels = cross.GetPixels32();

            for (int y = 0; y < cross.height; y++)
            {
                for (int x = 0; x < cross.width; x++)
                {
                    Color32 pixel = crossPixels[(y * cross.width) + x];

                    if (pixel.a > 0)
                        pixels[((y + Pad) * width) + x + Pad] = pixel;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            texture.name = "UWModernCompass back " + back.Key;
            Object.Destroy(cross);

            return texture;
        }

        /// <summary>The cross laid on the stone disc; the cross's texture goes.</summary>
        private Texture2D OnDisc(Texture2D cross)
        {
            bool outline = Modern.ClassicPlus.CompassOutline;
            UWArtStamp discStamp = UWVersionedTexture.Colours(outline ? 1 : 0);

            if (!_disc.IsCurrent(discStamp))
                _disc.Set(discStamp, UWModernHudArt.BuildCompassDisc(Modern.Data.GameData.Textures, outline, Modern.Filter));

            Texture2D disc = _disc.Texture;
            int width = disc.width;
            int height = disc.height;
            UWCompassGeometry.Of(Modern.Data.GameData.Textures).CrossOnDisc(Modern.Data.GameData.Textures, out int left, out int top);
            Color32[] pixels = disc.GetPixels32();
            Color32[] crossPixels = cross.GetPixels32();

            // Rows bottom up in both: the cross's top row lies top rows under the disc's top.
            for (int y = 0; y < cross.height; y++)
            {
                int row = height - top - cross.height + y;

                for (int x = 0; x < cross.width; x++)
                {
                    Color32 pixel = crossPixels[(y * cross.width) + x];
                    int column = left + x;

                    if (pixel.a > 0 && row >= 0 && row < height && column >= 0 && column < width)
                        pixels[(row * width) + column] = pixel;
                }
            }

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "UWModernCompass disc";
            texture.filterMode = Modern.Filter;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Object.Destroy(cross);

            return texture;
        }

        public void Hide()
        {
            ScreenRect = Rect.zero;

            if (_image != null)
                _image.enabled = false;

            if (_gem != null)
                _gem.enabled = false;
        }
    }
}
