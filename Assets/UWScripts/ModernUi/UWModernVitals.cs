using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S FLASKS AND POWER GEM: bottom
    /// left the two flasks with their values and the power gem between them, standing free on the
    /// original's stone shelf (UWModernHudArt.BuildShelf); the gem on a
    /// stand of its own and the flasks freed one by one where the layout says so (Classic+).
    ///
    /// Built in two steps (Build, BuildFlasks): the rune hollow's images lie between the shelf and the
    /// flasks on the HUD's canvas.
    /// </summary>
    public class UWModernVitals : UWModernPart
    {
        /// <summary>Original pixels between the shelf and the screen's edges.</summary>
        public const int ShelfMargin = 4;

        private RawImage _healthFlask;

        private RawImage _manaFlask;

        private RawImage _powerGem;

        /// <summary>The stone shelf under the flasks and the gem (UWModernHudArt).</summary>
        private RawImage _shelf;

        /// <summary>The shelf, built for the colours and whether the gem stands apart, with the gem's
        /// stand and the masks (EnsureArt) - its stamp says whether they are current.</summary>
        private readonly UWVersionedTexture _shelfArt = new UWVersionedTexture();

        private UWModernHudArt.ShelfLayout _shelfLayout;

        /// <summary>Which pixels of the flask and gem pictures to keep - their black backdrop goes.</summary>
        private bool[] _flaskMask;

        private bool[] _gemMask;

        /// <summary>The flasks standing free (UWModernLayout.IsFlasksApart): which pixels to keep, and
        /// the keyed copies.</summary>
        private bool[] _freeFlaskMask;

        private readonly System.Collections.Generic.Dictionary<Texture2D, Texture2D> _keyedFree
            = new System.Collections.Generic.Dictionary<Texture2D, Texture2D>();

        /// <summary>The power gem apart (UWModernLayout.IsGemApart): its stand, and where the gem lies on it.</summary>
        private RawImage _gemStand;

        private Texture2D _gemStandTexture;

        private Vector2Int _gemOnStand;

        private bool _gemApart;

        /// <summary>The gem lies in the compass (UWModernLayout.IsGemInCompass), as of the art's building.</summary>
        private bool _gemInCompass;

        /// <summary>The keyed copies of the flask and gem pictures, by the picture the session's art
        /// hands out (IUWModernArt: the same object for the same state, so this stays small).</summary>
        private readonly System.Collections.Generic.Dictionary<Texture2D, Texture2D> _keyed
            = new System.Collections.Generic.Dictionary<Texture2D, Texture2D>();

        private Text _healthText;

        private Text _manaText;

        public UWModernVitals(UWModernHud hud) : base(hud)
        {
        }

        /// <summary>The shelf and the gem's stand - under the rune hollow (UWModernHud.Build).</summary>
        public override void Build(Transform root)
        {
            _shelf = UWUiKit.CreateRawImage(root, "Shelf", new Vector2(0f, 0f), new Vector2(0f, 0f));
            _gemStand = UWUiKit.CreateRawImage(root, "Power gem stand", new Vector2(0f, 0f), new Vector2(0f, 0f));
            UWPixelArtUI.Apply(_gemStand);
        }

        /// <summary>The flasks, the gem and the values - over the rune hollow (UWModernHud.Build).</summary>
        public void BuildFlasks(Transform root)
        {
            _healthFlask = UWUiKit.CreateRawImage(root, "Vitality", new Vector2(0f, 0f), new Vector2(0f, 0f));
            _powerGem = UWUiKit.CreateRawImage(root, "Power gem", new Vector2(0f, 0f), new Vector2(0f, 0f));
            _manaFlask = UWUiKit.CreateRawImage(root, "Mana", new Vector2(0f, 0f), new Vector2(0f, 0f));

            // The free scale: hard texels at any size (UWPixelArtUI).
            UWPixelArtUI.Apply(_shelf);
            // The original's pictures: they follow the hallucination's palette (UWPixelArtUI.ApplyOriginal).
            UWPixelArtUI.ApplyOriginal(_healthFlask);
            UWPixelArtUI.ApplyOriginal(_powerGem);
            UWPixelArtUI.ApplyOriginal(_manaFlask);
            _healthText = UWUiKit.CreateText(root, "Vitality value", new Vector2(0f, 0f), new Vector2(0.5f, 0f), TextAnchor.LowerCenter, UWModernPalette.HudText, UWUiKit.HudText);
            _manaText = UWUiKit.CreateText(root, "Mana value", new Vector2(0f, 0f), new Vector2(0.5f, 0f), TextAnchor.LowerCenter, UWModernPalette.HudText, UWUiKit.HudText);
        }

        public override void OnPixelScale(float pixelScale)
        {
            base.OnPixelScale(pixelScale);

            int fontSize = FontSize;

            _healthText.fontSize = fontSize;
            _manaText.fontSize = fontSize;
        }

        /// <summary>The HUD goes: the shelf's art and the keyed copies with it.</summary>
        public void Release()
        {
            _shelfArt.Release();

            foreach (Texture2D old in _keyed.Values)
                Object.Destroy(old);

            foreach (Texture2D old in _keyedFree.Values)
                Object.Destroy(old);
        }

        /// <summary>The flasks with their values and the power gem between them, bottom left on
        /// the stone shelf.</summary>
        protected override void UpdateFrame()
        {
            EnsureArt();
            ClickFlask();

            // Its own size and place (UWModernLayout): the shelf with the values above it.
            float scale = ScaleOf(UWModernLayout.ElementEnum.Vitals);
            float margin = ShelfMargin * scale;
            UWModernHudArt.ShelfLayout layout = _shelfLayout;
            int textSize = FontOf(UWModernLayout.ElementEnum.Vitals);
            float textHeight = textSize * 1.5f;
            Rect defaultRect = new Rect(margin, margin, layout.Width * scale * UWModernHudArt.PixelAspectX,
                ((layout.Height + 1) * scale) + textHeight);

            // RIGHT OF THE RUNE PANEL while it covers them, as the message box does: a rune panel whose handle was moved down
            // reaches the bottom.
            UWModernRunePanel runes = Modern.Runes;

            if (runes != null && runes.ScreenRect.width > 0f && runes.ScreenRect.Overlaps(defaultRect))
                defaultRect.x = Mathf.Round(runes.ScreenRect.xMax + margin);

            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Vitals, defaultRect);
            Vector2 origin = placed.position;
            bool flasksApart = Modern.Layout.IsFlasksApart;

            // The flasks apart: no shelf, and the vitals' place only gives the flasks' default places.
            if (!flasksApart)
                Modern.Layout.Report(UWModernLayout.ElementEnum.Vitals, placed);

            _shelf.texture = _shelfArt.Texture;
            _shelf.enabled = _shelfArt.Texture != null && !flasksApart;

            RectTransform shelfRect = (RectTransform)_shelf.transform;
            shelfRect.anchoredPosition = origin;
            shelfRect.sizeDelta = new Vector2(layout.Width * scale * UWModernHudArt.PixelAspectX, layout.Height * scale);

            if (flasksApart)
            {
                UpdateFlaskApart(UWModernLayout.ElementEnum.HealthFlask, _healthFlask, Session.Art.HealthFlask, _healthText,
                    Session.Character.HitPoints + "/" + Session.Character.MaxHitPoints,
                    new Vector2(origin.x + (layout.HealthFlask.x * scale * UWModernHudArt.PixelAspectX), origin.y));
                UpdateFlaskApart(UWModernLayout.ElementEnum.ManaFlask, _manaFlask, Session.Art.ManaFlask, _manaText,
                    Session.Character.Mana + "/" + Session.Character.MaxMana,
                    new Vector2(origin.x + (layout.ManaFlask.x * scale * UWModernHudArt.PixelAspectX), origin.y));
            }
            else
            {
                PlaceOnShelf(_healthFlask, Keyed(Session.Art.HealthFlask, _flaskMask), layout.HealthFlask, origin, scale);
                PlaceOnShelf(_manaFlask, Keyed(Session.Art.ManaFlask, _flaskMask), layout.ManaFlask, origin, scale);
            }

            // In the compass (the second game, UWModernLayout.IsGemInCompass) the compass element draws it.
            if (_gemInCompass)
            {
                _gemStand.enabled = false;
                _powerGem.enabled = false;
            }
            else if (_gemApart)
                UpdateGemStand(placed);
            else
            {
                _gemStand.enabled = false;
                PlaceOnShelf(_powerGem, Keyed(Session.Art.PowerGem, _gemMask), layout.Gem, origin, scale);
            }

            if (flasksApart)
                return;

            _healthText.enabled = true;
            _manaText.enabled = true;
            _healthText.fontSize = textSize;
            _manaText.fontSize = textSize;

            float textY = origin.y + ((layout.Height + 1) * scale);
            float healthCentre = origin.x + ((layout.HealthFlask.x + (Width(Session.Art.HealthFlask) * 0.5f)) * scale * UWModernHudArt.PixelAspectX);
            float manaCentre = origin.x + ((layout.ManaFlask.x + (Width(Session.Art.ManaFlask) * 0.5f)) * scale * UWModernHudArt.PixelAspectX);

            _healthText.text = Session.Character.HitPoints + "/" + Session.Character.MaxHitPoints;
            _manaText.text = Session.Character.Mana + "/" + Session.Character.MaxMana;

            ((RectTransform)_healthText.transform).anchoredPosition = new Vector2(healthCentre, textY);
            ((RectTransform)_healthText.transform).sizeDelta = new Vector2(120f, _healthText.fontSize * 1.5f);
            ((RectTransform)_manaText.transform).anchoredPosition = new Vector2(manaCentre, textY);
            ((RectTransform)_manaText.transform).sizeDelta = new Vector2(120f, _manaText.fontSize * 1.5f);
        }

        /// <summary>
        /// A CLICK ON A FLASK WITH THE FREE POINTER: the same messages as a click on the classic frame's flask - the
        /// health flask says how poisoned and the vitality, the mana flask the mana - through the session's character
        /// (IUWModernCharacter.DescribeFlask; the first game's is UWHudRunes.SayFlask, the classic path itself, which
        /// Classic Wide uses too). Not while a menu or a typed line has the input, not with a thing on
        /// the pointer, and a window over the flask takes the click.
        /// </summary>
        private void ClickFlask()
        {
            if (Scheme == null || !Scheme.IsPointerFree || !Input.Pointer.HasMouse || Modern.IsMenuOpen || Input.IsTextEntryActive
                || Modern.Pointer.PanelsHeld || Modern.Session == null || !Modern.Hud.Scene.PointerLayers.Reaches(UWPointerLayer.HudParts))
                return;

            UWControls controls = Scheme.Controls;

            if (controls == null || !controls.Player.CursorDrag.WasPressedThisFrame())
                return;

            if (Modern.Inventory != null && Modern.Inventory.CursorItem != null)
                return;

            Vector2 pointer = Input.Pointer.Position;

            if (IsOver(_healthFlask, pointer))
                Session.Character.DescribeFlask(UWClickRules.FlaskPart.Vitality);
            else if (IsOver(_manaFlask, pointer))
                Session.Character.DescribeFlask(UWClickRules.FlaskPart.Mana);
        }

        /// <summary>A flask lies under the point: a click there is the interface's (UWModernHud.IsOverParts).</summary>
        internal bool Covers(Vector2 pointer) => IsOver(_healthFlask, pointer) || IsOver(_manaFlask, pointer);

        private static bool IsOver(RawImage image, Vector2 pointer)
        {
            return image != null && image.enabled && image.isActiveAndEnabled
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)image.transform, pointer, null);
        }

        /// <summary>
        /// A FLASK APART (Classic+): an element of
        /// its own with the flask standing free on its gold foot (UWHudArt.BuildFreeFlaskMask) and its
        /// value above it, as on the shelf; by default where the shelf would hold it (shelfPlace, its
        /// bottom left).
        /// </summary>
        private void UpdateFlaskApart(UWModernLayout.ElementEnum element, RawImage image, Texture2D source, Text text,
            string value, Vector2 shelfPlace)
        {
            Texture2D flask = Keyed(source, _freeFlaskMask, _keyedFree);

            if (flask == null)
            {
                image.enabled = false;
                text.enabled = false;
                return;
            }

            float scale = ScaleOf(element);
            int textSize = FontOf(element);
            float flaskWidth = flask.width * scale * UWModernHudArt.PixelAspectX;
            float flaskHeight = flask.height * scale;
            Rect placed = PlaceAndReport(element,
                new Rect(shelfPlace.x, shelfPlace.y, flaskWidth, flaskHeight + scale + (textSize * 1.5f)));

            image.texture = flask;
            image.enabled = true;

            RectTransform rect = (RectTransform)image.transform;
            rect.anchoredPosition = placed.position;
            rect.sizeDelta = new Vector2(flaskWidth, flaskHeight);

            // No values in Classic Wide: the original shows none (the stats page has them).
            text.enabled = !Modern.Layout.IsClassic;
            text.fontSize = textSize;
            text.text = value;
            ((RectTransform)text.transform).anchoredPosition = new Vector2(placed.center.x, placed.y + flaskHeight + scale);
            ((RectTransform)text.transform).sizeDelta = new Vector2(120f, textSize * 1.5f);
        }

        /// <summary>
        /// THE POWER GEM APART (Classic+; in the original the gem stands alone): its own element (UWModernLayout.ElementEnum.PowerGem) on
        /// the original's stone stand, by default right of the shelf, the gem picture (inactive,
        /// charging, full) laid on the stand as on the shelf.
        /// </summary>
        private void UpdateGemStand(Rect vitals)
        {
            // THE SECOND GAME'S GEM HAS NO STAND (UWModernLayout.IsGemOfTheCompass): apart, it is its own element alone.
            if (_gemStandTexture == null)
            {
                UpdateGemAlone(vitals);
                return;
            }

            float scale = ScaleOf(UWModernLayout.ElementEnum.PowerGem);
            float width = _gemStandTexture.width * scale * UWModernHudArt.PixelAspectX;
            float height = _gemStandTexture.height * scale;
            Rect placed = PlaceAndReport(UWModernLayout.ElementEnum.PowerGem,
                new Rect(vitals.xMax + (ShelfMargin * _pixelScale), vitals.y, width, height));

            _gemStand.texture = _gemStandTexture;
            _gemStand.enabled = true;
            ((RectTransform)_gemStand.transform).anchoredPosition = placed.position;
            ((RectTransform)_gemStand.transform).sizeDelta = placed.size;

            Texture2D gem = Keyed(Session.Art.PowerGem, _gemMask);

            if (gem == null)
            {
                _powerGem.enabled = false;
                return;
            }

            _powerGem.texture = gem;
            _powerGem.enabled = true;

            RectTransform rect = (RectTransform)_powerGem.transform;
            rect.anchoredPosition = new Vector2(placed.x + (_gemOnStand.x * scale * UWModernHudArt.PixelAspectX),
                placed.y + ((_gemStandTexture.height - _gemOnStand.y - gem.height) * scale));
            rect.sizeDelta = new Vector2(gem.width * scale * UWModernHudArt.PixelAspectX, gem.height * scale);
        }

        /// <summary>The gem as an element of its own without a stand (the second game's, where the flasks stand apart and no
        /// compass shows): by default right of the vitals' place.</summary>
        private void UpdateGemAlone(Rect vitals)
        {
            _gemStand.enabled = false;

            Texture2D gem = Keyed(Session.Art.PowerGem, _gemMask);

            if (gem == null)
            {
                _powerGem.enabled = false;
                return;
            }

            float scale = ScaleOf(UWModernLayout.ElementEnum.PowerGem);
            Rect placed = PlaceAndReport(UWModernLayout.ElementEnum.PowerGem,
                new Rect(vitals.xMax + (ShelfMargin * _pixelScale), vitals.y, gem.width * scale * UWModernHudArt.PixelAspectX, gem.height * scale));

            _powerGem.texture = gem;
            _powerGem.enabled = true;
            ((RectTransform)_powerGem.transform).anchoredPosition = placed.position;
            ((RectTransform)_powerGem.transform).sizeDelta = placed.size;
        }

        /// <summary>The shelf and the masks, built once and again when the colour help changes or the
        /// gem goes apart or back.</summary>
        private void EnsureArt()
        {
            bool gemApart = Modern.Layout.IsGemApart;
            bool gemInCompass = Modern.Layout.IsGemInCompass;
            UWArtStamp stamp = UWVersionedTexture.Colours((gemApart ? 1 : 0) + (gemInCompass ? 2 : 0));

            if (_shelfArt.IsCurrent(stamp))
                return;

            _gemApart = gemApart;
            _gemInCompass = gemInCompass;

            if (_gemStandTexture != null)
                Object.Destroy(_gemStandTexture);

            foreach (Texture2D old in _keyed.Values)
                Object.Destroy(old);

            _keyed.Clear();

            foreach (Texture2D old in _keyedFree.Values)
                Object.Destroy(old);

            _keyedFree.Clear();

            // The game's own shelf, stand and masks (IUWModernArt.BuildVitalsArt).
            // The gem in the compass is not in the row either.
            UWModernVitalsArt art = Session.Art.BuildVitalsArt(_gemApart || _gemInCompass);

            _shelfArt.Set(stamp, art.Shelf);
            _shelfLayout = art.Layout;
            _gemStandTexture = art.GemStand;
            _gemOnStand = art.GemOnStand;
            _flaskMask = art.FlaskMask;
            _freeFlaskMask = art.FreeFlaskMask;
            _gemMask = art.GemMask;
        }

        /// <summary>A flask or gem picture with its backdrop keyed out, kept per picture (in
        /// cache, _keyed unless given - the free flasks keep theirs apart).</summary>
        private Texture2D Keyed(Texture2D source, bool[] mask,
            System.Collections.Generic.Dictionary<Texture2D, Texture2D> cache = null)
        {
            if (source == null)
                return null;

            // No mask: the game's picture comes cut free already and is the game's to keep (IUWModernArt).
            if (mask == null)
                return source;

            System.Collections.Generic.Dictionary<Texture2D, Texture2D> usedCache = cache ?? _keyed;
            Texture2D keyed;

            if (usedCache.TryGetValue(source, out keyed) && keyed != null)
                return keyed;

            // UWCharacter rebuilds its pictures when the colour help changes, so old keys die off;
            // a bound keeps them from piling up in between.
            if (usedCache.Count > 256)
            {
                foreach (Texture2D old in usedCache.Values)
                    Object.Destroy(old);

                usedCache.Clear();
            }

            keyed = UWTextureFactory.ApplyMask(source, mask);
            usedCache[source] = keyed;

            return keyed;
        }

        /// <summary>Lays a picture onto the shelf, its top-left corner at a shelf pixel (rows from
        /// the top).</summary>
        private void PlaceOnShelf(RawImage image, Texture2D texture, Vector2Int at, Vector2 origin, float scale)
        {
            if (texture == null)
            {
                image.enabled = false;
                return;
            }

            image.texture = texture;
            image.enabled = true;

            RectTransform rect = (RectTransform)image.transform;
            rect.anchoredPosition = new Vector2(origin.x + (at.x * scale * UWModernHudArt.PixelAspectX),
                origin.y + ((_shelfLayout.Height - at.y - texture.height) * scale));
            rect.sizeDelta = new Vector2(texture.width * scale * UWModernHudArt.PixelAspectX, texture.height * scale);
        }

        private static float Width(Texture2D texture) => texture != null ? texture.width : 0f;
    }
}
