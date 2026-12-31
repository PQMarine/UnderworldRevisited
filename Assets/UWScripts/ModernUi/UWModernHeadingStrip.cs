using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S HEADING: top centre the heading
    /// in sixteen points, as the compass needle has, in the heading strip that opens on a hit
    /// (UpdateStrip); in Classic Wide only the gargoyle's eyes on the frame's head
    /// (UpdateStripClassic). ScreenRect is the heading as a button: the classic
    /// compass's click reports the status (IUWModernCharacter.ReportStatus); here a click on the heading does
    /// (UWModernHudInput).
    /// </summary>
    public class UWModernHeadingStrip : UWModernPart
    {
        private Text _heading;

        /// <summary>The heading under the free pointer: gold (UWModernHudInput sets it).</summary>
        public bool IsHovered { get; set; }

        private RawImage _strip;

        private RawImage _stripEyes;

        private Text _foeName;

        private Text _foeState;

        /// <summary>The game's eyes this frame (IUWModernWorld.FoeEyes).</summary>
        private UWModernFoeEyes _eyes;

        /// <summary>0 closed (the heading alone) to 1 open (the gargoyle and the foe).</summary>
        private float _stripOpen;

        /// <summary>The open strip's half width, original pixels - from the foe's name, fixed while
        /// the strip moves so the brand stands still.</summary>
        private int _stripOpenHalf = UWModernHudArt.StripMinOpenHalf;

        /// <summary>The foe's text, from the heading's centre.</summary>
        private const float FoeFromCentre = 14f;

        /// <summary>Per width and open half (width * 1000 + half), each built for the colours
        /// (UWArtCache).</summary>
        private readonly UWArtCache<int> _stripTextures = new UWArtCache<int>();

        /// <summary>Seconds the strip takes to open or close.</summary>
        private const float StripSeconds = 0.25f;

        private static readonly Color[] s_foeColours =
        {
            new Color32(120, 210, 110, 255), new Color32(230, 200, 90, 255), new Color32(230, 90, 70, 255)
        };

        /// <summary>The foe's states and the sixteen headings by their ids in the text table (UWText).</summary>
        private static readonly string[] s_foeStates = { "hud.foe.healthy", "hud.foe.wounded", "hud.foe.critical" };

        private static readonly string[] s_headings =
        {
            "hud.heading.n", "hud.heading.nne", "hud.heading.ne", "hud.heading.ene", "hud.heading.e", "hud.heading.ese",
            "hud.heading.se", "hud.heading.sse", "hud.heading.s", "hud.heading.ssw", "hud.heading.sw", "hud.heading.wsw",
            "hud.heading.w", "hud.heading.wnw", "hud.heading.nw", "hud.heading.nnw"
        };

        /// <summary>The original's compass, which stands in for the heading's text while it shows.</summary>
        private readonly UWModernCompass _compass;

        public UWModernHeadingStrip(UWModernHud hud, UWModernCompass compass) : base(hud)
        {
            _compass = compass;
        }

        public override void Build(Transform root)
        {
            // The heading strip under the heading (UpdateStrip).
            _strip = UWUiKit.CreateRawImage(root, "Heading strip", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            UWPixelArtUI.Apply(_strip);
            _stripEyes = UWUiKit.CreateRawImage(root, "Gargoyle eyes", new Vector2(0.5f, 1f), new Vector2(0f, 1f));
            UWPixelArtUI.Apply(_stripEyes);
            _foeName = UWUiKit.CreateText(root, "Foe", new Vector2(0.5f, 1f), new Vector2(0f, 1f), TextAnchor.MiddleLeft, UWModernPalette.HudText, UWUiKit.HudText);
            _foeState = UWUiKit.CreateText(root, "Foe state", new Vector2(0.5f, 1f), new Vector2(0f, 1f), TextAnchor.MiddleLeft, UWModernPalette.HudText, UWUiKit.HudText);

            _heading = UWUiKit.CreateText(root, "Heading", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), TextAnchor.MiddleCenter, UWModernPalette.HudText, UWUiKit.HudText);
        }

        public override void OnPixelScale(float pixelScale)
        {
            base.OnPixelScale(pixelScale);

            float margin = 6f * pixelScale;
            int fontSize = FontSize;

            _heading.fontSize = Mathf.RoundToInt(fontSize * 1.1f);
            ((RectTransform)_heading.transform).anchoredPosition = new Vector2(0f, -margin);
            ((RectTransform)_heading.transform).sizeDelta = new Vector2(400f, fontSize * 2f);
        }

        protected override void UpdateFrame()
        {
            UpdateHeading();
            UpdateStrip();
        }

        /// <summary>After the compass's frame: the heading's text gives way to the compass while it
        /// shows (UWModernHud.UpdateCompass).</summary>
        public void AfterCompass()
        {
            _heading.enabled = _compass.ScreenRect.width <= 0f;
        }

        /// <summary>CLASSIC WIDE: the gargoyle is the frame's; the strip, the heading and the foe's
        /// name stay away, and the eyes alone are drawn on its head, lit as the strip would show them.</summary>
        private void UpdateStripClassic()
        {
            _strip.enabled = false;
            _heading.enabled = false;
            _foeName.enabled = false;
            _foeState.enabled = false;
            ScreenRect = Rect.zero;

            _eyes = Session.World.FoeEyes;

            Texture2D eyes = _eyes.IsLit ? _eyes.Picture : null;

            _stripEyes.enabled = eyes != null;

            if (eyes == null)
                return;

            Rect rect = Modern.ClassicArea.EyesRect();
            RectTransform transform = (RectTransform)_stripEyes.transform;

            _stripEyes.texture = eyes;
            _stripEyes.color = new Color(1f, 1f, 1f, _eyes.Alpha);
            // Anchored at the top centre, its pivot top left (Build).
            transform.anchoredPosition = new Vector2(rect.x - (Screen.width * 0.5f), -(Screen.height - rect.yMax));
            transform.sizeDelta = rect.size;
        }

        /// <summary>The heading in sixteen points, as many as the compass needle has (UWHudCompass).</summary>
        private void UpdateHeading()
        {
            // The classic compass's step (UWHudCompass.CurrentStep): the view's in sixteen points, and
            // in the void the frozen one, as the original's compass shows it.
            int step = Session.World.CompassStep;

            _heading.text = UWText.T(s_headings[step]);

            // Its button area around the word, and gold under the free pointer.
            float headingWidth = Mathf.Max(_heading.preferredWidth, FontSize * 2f) + FontSize;
            float headingHeight = FontSize * 1.8f;

            ScreenRect = new Rect((Screen.width - headingWidth) * 0.5f, Screen.height - (6f * _pixelScale) - headingHeight,
                headingWidth, headingHeight);
            _heading.color = IsHovered ? UWModernPalette.Gold : UWModernPalette.HudText;
        }

        /// <summary>
        /// THE HEADING STRIP (UWModernHudArt.BuildHeadingStrip):
        /// closed around the heading; when a hit lights the gargoyle's eyes (IUWModernWorld.FoeEyes) it opens
        /// to both sides - the burned gargoyle with the original's eyes at the left, the foe's name and
        /// condition at the right - and closes again once they have faded. A click on it reports the
        /// status, as the heading did.
        /// </summary>
        private void UpdateStrip()
        {
            if (Modern.Layout.IsClassic)
            {
                UpdateStripClassic();
                return;
            }

            _eyes = Session.World.FoeEyes;

            bool lit = _eyes.IsLit;
            float element = Modern.Layout.Scale(UWModernLayout.ElementEnum.Heading);
            float scale = _pixelScale * element;
            string name = lit ? _eyes.Name : null;
            int group = Mathf.Clamp(_eyes.Group, 0, 2);

            // The texts first: their width decides how far the strip opens - decided while it is
            // closed, so the brand does not move while it opens.
            _foeName.text = name ?? string.Empty;
            _foeName.fontSize = Mathf.Max(9, Mathf.RoundToInt(FontSize * element));
            _foeState.text = UWText.T(s_foeStates[group]);
            _foeState.fontSize = Mathf.Max(9, Mathf.RoundToInt(FontSize * 0.75f * element));
            _heading.fontSize = Mathf.RoundToInt(FontSize * 1.1f * element);

            if (lit && _stripOpen <= 0f)
            {
                float text = Mathf.Max(_foeName.preferredWidth, _foeState.preferredWidth) / scale;

                _stripOpenHalf = Mathf.Clamp(Mathf.CeilToInt(FoeFromCentre + text + 6f), UWModernHudArt.StripMinOpenHalf, 100);
            }

            _stripOpen = Mathf.MoveTowards(_stripOpen, lit ? 1f : 0f, Time.unscaledDeltaTime / StripSeconds);

            float ease = _stripOpen * _stripOpen * (3f - (2f * _stripOpen));
            int openWidth = Mathf.RoundToInt(Mathf.Lerp(UWModernHudArt.StripClosedWidth, 2 * _stripOpenHalf, ease));

            // WHILE THE COMPASS STANDS IN FOR THE TEXT the gargoyle sits in the closed strip's middle and moves to its place at the
            // left as the strip opens; without it the brand shows only on the open strip.
            // The compass's rect is the last frame's (UWModernHud.UpdateCompass runs after this).
            bool compass = _compass != null && _compass.ScreenRect.width > 0f;

            // THE GARGOYLE AT THE ORIGINAL'S PIXEL PROPORTION (UWModernHudArt.PixelAspectX): the strip
            // is built that much wider in its own pixels and shown that much narrower, so it keeps its
            // width on the screen (the text's room) while the head and its eyes are narrowed.
            int texWidth = Mathf.RoundToInt(openWidth / UWModernHudArt.PixelAspectX);
            int texOpenHalf = Mathf.RoundToInt(_stripOpenHalf / UWModernHudArt.PixelAspectX);
            int brandLeft = UWModernHudArt.BrandLeft(texWidth, texOpenHalf);

            if (compass)
                brandLeft = Mathf.RoundToInt(Mathf.Lerp(UWHudArt.BrandCentredLeft(texWidth), brandLeft, ease));

            // The brand's place follows from the width, the open half and the compass.
            int key = (((texWidth * 1000) + texOpenHalf) * 2) + (compass ? 1 : 0);

            UWArtStamp stripStamp = UWVersionedTexture.Colours();

            if (!_stripTextures.TryGet(key, stripStamp, out Texture2D texture))
            {
                texture = _stripTextures.Set(key, stripStamp, compass
                    ? UWModernHudArt.BuildHeadingStripWithBrandAt(Modern.Data.GameData.Textures, texWidth, brandLeft, Modern.Filter)
                    : UWModernHudArt.BuildHeadingStrip(Modern.Data.GameData.Textures, texWidth, texOpenHalf, Modern.Filter,
                        Mathf.RoundToInt(UWModernHudArt.StripClosedWidth / UWModernHudArt.PixelAspectX)));
            }

            float top = 4f * _pixelScale;
            float height = UWModernHudArt.StripHeight * scale;
            float width = texWidth * scale * UWModernHudArt.PixelAspectX;

            // Its own place (UWModernLayout): the strip's rect, the heading's offset from the top
            // centre all its parts are anchored at.
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Heading,
                new Rect((Screen.width - width) * 0.5f, Screen.height - top - height, width, height));
            float shiftX = Mathf.Round(placed.center.x - (Screen.width * 0.5f));

            top = Screen.height - placed.yMax;
            Modern.Layout.Report(UWModernLayout.ElementEnum.Heading, placed);

            _strip.texture = texture;
            _strip.enabled = true;
            ((RectTransform)_strip.transform).anchoredPosition = new Vector2(shiftX, -top);
            ((RectTransform)_strip.transform).sizeDelta = new Vector2(width, height);

            // The heading in the strip's middle, and its click area the strip.
            ((RectTransform)_heading.transform).anchoredPosition = new Vector2(shiftX, -top);
            ((RectTransform)_heading.transform).sizeDelta = new Vector2(UWModernHudArt.StripClosedWidth * scale, height);
            ScreenRect = placed;

            // The eyes in the brand, once the strip shows them.
            Texture2D eyes = lit ? _eyes.Picture : null;
            int eyesX = brandLeft + UWModernHudArt.EyesLeftInBrand;

            _stripEyes.enabled = eyes != null && eyesX >= UWModernHudArt.LeatherLeft;

            if (_stripEyes.enabled)
            {
                _stripEyes.texture = eyes;
                _stripEyes.color = new Color(1f, 1f, 1f, _eyes.Alpha);
                ((RectTransform)_stripEyes.transform).anchoredPosition = new Vector2(shiftX + ((eyesX - (texWidth * 0.5f)) * scale * UWModernHudArt.PixelAspectX),
                    -top - ((UWModernHudArt.BrandTop + UWModernHudArt.EyesTopInBrand) * scale));
                ((RectTransform)_stripEyes.transform).sizeDelta = new Vector2(eyes.width * scale * UWModernHudArt.PixelAspectX, eyes.height * scale);
            }

            // The foe at the right, once the strip is open.
            float foe = Mathf.InverseLerp(0.85f, 1f, _stripOpen) * _eyes.Alpha;
            float foeX = shiftX + (FoeFromCentre * scale);

            _foeName.enabled = foe > 0f && !string.IsNullOrEmpty(name);
            _foeState.enabled = _foeName.enabled;

            if (_foeName.enabled)
            {
                _foeName.color = UWModernPalette.WithAlpha(UWModernPalette.Text, foe);
                ((RectTransform)_foeName.transform).anchoredPosition = new Vector2(foeX, -top - (3f * scale));
                ((RectTransform)_foeName.transform).sizeDelta = new Vector2((_stripOpenHalf - FoeFromCentre) * scale, 9f * scale);

                Color state = s_foeColours[group];

                state.a = foe;
                _foeState.color = state;
                ((RectTransform)_foeState.transform).anchoredPosition = new Vector2(foeX, -top - (12f * scale));
                ((RectTransform)_foeState.transform).sizeDelta = new Vector2((_stripOpenHalf - FoeFromCentre) * scale, 8f * scale);
            }
        }
    }
}
