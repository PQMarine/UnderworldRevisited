using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE RUNE HOLLOW AS AN ELEMENT (Classic+): the frame's recess (UWHudArt.BuildRuneHollow) with the prepared runes at
    /// the frame's places in it, placed by UWModernLayout - by default right of the compass, under
    /// the heading without it. A click casts as on the frame (UWModernHudInput.UpdateRuneHollowClicks).
    /// ScreenRect is where it was drawn.
    /// </summary>
    public class UWModernRuneHollow : UWModernPart
    {
        /// <summary>The hollow with the prepared runes (UWModernLayout.IsRuneHollowShown): its picture,
        /// the three runes in it, the rune icons (palette indices, UWIconPalette), where it was drawn.</summary>
        private RawImage _runeHollow;

        private readonly UWVersionedTexture _runeHollowArt = new UWVersionedTexture();

        private readonly RawImage[] _runeHollowRunes = new RawImage[UWRuneShelfModel.Capacity];

        /// <summary>The compass and the heading it stands beside or under by default.</summary>
        private readonly UWModernCompass _compass;

        private readonly UWModernHeadingStrip _heading;

        public UWModernRuneHollow(UWModernHud hud, UWModernCompass compass, UWModernHeadingStrip heading) : base(hud)
        {
            _compass = compass;
            _heading = heading;
        }

        public override void Build(Transform root)
        {
            _runeHollow = UWUiKit.CreateRawImage(root, "Rune hollow", new Vector2(0f, 0f), new Vector2(0f, 0f));
            UWPixelArtUI.Apply(_runeHollow);

            for (int at = 0; at < _runeHollowRunes.Length; at++)
            {
                _runeHollowRunes[at] = UWUiKit.CreateRawImage(root, "Prepared rune", new Vector2(0f, 0f), new Vector2(0f, 0f));
                UWIconPalette.Apply(_runeHollowRunes[at]);
            }
        }

        protected override void UpdateFrame()
        {
            ScreenRect = Rect.zero;

            if (!Modern.Layout.IsRuneHollowShown)
            {
                _runeHollow.enabled = false;

                foreach (RawImage rune in _runeHollowRunes)
                    rune.enabled = false;

                return;
            }

            bool outline = Modern.ClassicPlus.RuneHollowOutline;

            UWArtStamp hollowStamp = UWVersionedTexture.Colours(outline ? 1 : 0);

            if (!_runeHollowArt.IsCurrent(hollowStamp))
                _runeHollowArt.Set(hollowStamp, UWModernHudArt.BuildRuneHollow(Modern.Data.GameData.Textures, outline, Modern.Filter));

            Texture2D hollow = _runeHollowArt.Texture;

            // The outline puts the hollow a pixel in.
            int pad = outline ? 1 : 0;

            float scale = ScaleOf(UWModernLayout.ElementEnum.RuneHollow);
            float aspect = scale * UWModernHudArt.PixelAspectX;
            float width = hollow.width * aspect;
            float height = hollow.height * scale;
            bool compass = _compass != null && _compass.ScreenRect.width > 0f;
            Rect headingRect = _heading.ScreenRect;
            Rect fallback = compass
                ? new Rect(_compass.ScreenRect.xMax + (2f * _pixelScale), _compass.ScreenRect.center.y - (height * 0.5f), width, height)
                : new Rect(headingRect.center.x - (width * 0.5f), headingRect.y - (2f * _pixelScale) - height, width, height);
            Rect placed = PlaceAndReport(UWModernLayout.ElementEnum.RuneHollow, fallback);

            _runeHollow.texture = hollow;
            _runeHollow.enabled = true;
            ((RectTransform)_runeHollow.transform).anchoredPosition = placed.position;
            ((RectTransform)_runeHollow.transform).sizeDelta = placed.size;
            ScreenRect = placed;

            System.Collections.Generic.IReadOnlyList<int> shelf = Session.Magic.IsReady ? Session.Magic.Shelf : null;

            // The runes at the game's places in its hollow (the second game's right recess since UW2 plan stage U6 step 1).
            UWDataImport.Presentation.UWFrameCutBuilder.RuneHollowRunes(Modern.Data.GameData.Textures, out int runeX, out int runeY, out int pitch);

            for (int at = 0; at < _runeHollowRunes.Length; at++)
            {
                RawImage image = _runeHollowRunes[at];
                int rune = shelf != null && at < shelf.Count ? shelf[at] : -1;
                Texture2D icon = RuneIcon(rune);

                image.enabled = icon != null;

                if (icon == null)
                    continue;

                float iconHeight = icon.height * scale;

                image.texture = icon;
                ((RectTransform)image.transform).anchoredPosition = new Vector2(
                    placed.x + ((pad + runeX + (at * pitch)) * aspect),
                    placed.yMax - ((pad + runeY) * scale) - iconHeight);
                ((RectTransform)image.transform).sizeDelta = new Vector2(icon.width * aspect, iconHeight);
            }
        }

        /// <summary>A rune's icon (the object the game's magic names for it, IUWModernMagic.RuneObject), shared (UWIconCache).</summary>
        private Texture2D RuneIcon(int rune)
        {
            if (rune < 0 || rune >= Session.Magic.RuneCount)
                return null;

            return UWIconCache.Texture(Modern.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, Session.Magic.RuneObject(rune)),
                Modern.Filter);
        }
    }
}
