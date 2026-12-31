using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S CROSSHAIR: the game's own
    /// pointer in the view's middle while the pointer is locked, the original's target pointer while
    /// a spell or a drawn bow waits, the ring of E's hold, the name of what the crosshair is on
    /// (UWModernWorldInput.CrosshairTargetName) and the gamepad's button hint under it.
    /// </summary>
    public class UWModernCrosshair : UWModernPart
    {
        private Text _target;

        private Image _crosshair;

        /// <summary>In the crosshair's place while a spell waits for its target and the pointer is
        /// locked: the original's target pointer.</summary>
        private RawImage _targetCursor;

        /// <summary>The bar under the crosshair while E is held for the direct use.</summary>
        private Image _holdBar;

        private float _targetTimer;

        private RawImage _padUseGlyph;

        private RawImage _padLookGlyph;

        private Text _padUseText;

        private Text _padLookText;

        /// <summary>Beside the name of a locked door: the key that fits it, or the crossed-out key icon (GitHub issue 30).</summary>
        private RawImage _lockIcon;

        /// <summary>The crossed-out key icon, made once per colour version (the colour help).</summary>
        private Texture2D _noKeyIcon;

        private int _noKeyIconColours = -1;

        /// <summary>The keys' own pictures by id.</summary>
        private readonly System.Collections.Generic.Dictionary<int, Texture2D> _keyPictures = new System.Collections.Generic.Dictionary<int, Texture2D>();

        private int _keyPicturesColours = -1;

        public UWModernCrosshair(UWModernHud hud) : base(hud)
        {
        }

        public override void Build(Transform root)
        {
            _crosshair = UWUiKit.CreateImage(root, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Color(1f, 1f, 1f, 0.85f));
            _targetCursor = UWUiKit.CreateRawImage(root, "Spell target", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            UWPixelArtUI.Apply(_targetCursor);
            _targetCursor.enabled = false;
            _target = UWUiKit.CreateText(root, "Target", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), TextAnchor.UpperCenter, UWModernPalette.HudText, UWUiKit.HudText);
            _lockIcon = UWUiKit.CreateRawImage(root, "Door lock", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            UWPixelArtUI.Apply(_lockIcon);
            _lockIcon.enabled = false;
            _holdBar = UWUiKit.CreateImage(root, "Hold ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                UWModernPalette.WithAlpha(UWModernPalette.Accent, 0.9f));
            _holdBar.enabled = false;

            // A ring that fills clockwise from the top (UpdateFrame).
            Texture2D ring = UWModernActionBar.BuildRing(128, 60f, 7f);

            _holdBar.sprite = Sprite.Create(ring, new Rect(0f, 0f, ring.width, ring.height), new Vector2(0.5f, 0.5f));
            _holdBar.color = Color.white;
            _holdBar.type = Image.Type.Filled;
            _holdBar.fillMethod = Image.FillMethod.Radial360;
            _holdBar.fillOrigin = (int)Image.Origin360.Top;
            _holdBar.fillClockwise = true;
        }

        public override void OnPixelScale(float pixelScale)
        {
            base.OnPixelScale(pixelScale);

            float scale = pixelScale;
            int fontSize = FontSize;

            _target.fontSize = fontSize;

            float cross = Mathf.Max(2f, scale);

            ((RectTransform)_crosshair.transform).sizeDelta = new Vector2(cross * 2f, cross * 2f);
            ((RectTransform)_target.transform).anchoredPosition = new Vector2(0f, -4f * scale);
            ((RectTransform)_target.transform).sizeDelta = new Vector2(600f, fontSize * 2f);
        }

        /// <summary>The crosshair and the name of its target, asked ten times a second.</summary>
        protected override void UpdateFrame()
        {
            bool cross = !_hud.IsOpen && (Scheme == null || !Scheme.IsUIModalOpen);

            // The view's middle against the screen's: in Classic Wide the hole's (UWModernClassicFrame).
            Vector2 offset = Modern.ClassicArea.ViewCentre - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            ((RectTransform)_crosshair.transform).anchoredPosition = offset;
            ((RectTransform)_target.transform).anchoredPosition = offset + new Vector2(0f, -4f * _pixelScale);

            // The game's own pointer in the middle, the target pointer while a spell or a drawn
            // ranged weapon waits; with the pointer free none (UWPointerCursor.CrosshairPicture).
            bool locked = cross && !Modern.Pointer.IsFree;
            Texture2D cursor = Session.Art.Crosshair(locked);

            _targetCursor.enabled = cursor != null;
            // The dot only where the pointer pictures are missing.
            _crosshair.enabled = locked && cursor == null;

            if (cursor != null)
            {
                _targetCursor.texture = cursor;
                ((RectTransform)_targetCursor.transform).anchoredPosition = offset;
                ((RectTransform)_targetCursor.transform).sizeDelta = new Vector2(cursor.width * _pixelScale * UWModernHudArt.PixelAspectX, cursor.height * _pixelScale);
            }

            // The hold of E for the direct use (UWModernWorldInput.UseHoldProgress): a ring filling
            // clockwise around the pointer; with
            // the pointer free around the pointer, where E acts then.
            float hold = Session.World.UseHoldProgress;

            _holdBar.enabled = cross && hold >= 0f;

            if (_holdBar.enabled)
            {
                float ring = 24f * _pixelScale;
                RectTransform rect = (RectTransform)_holdBar.transform;
                Vector2 at = offset;

                if (Modern.Pointer.IsFree && Input.Pointer.HasMouse)
                    at = Input.Pointer.Position - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

                rect.anchoredPosition = at;
                rect.sizeDelta = new Vector2(ring, ring);
                _holdBar.fillAmount = hold;
            }

            _targetTimer -= Time.unscaledDeltaTime;

            if (_targetTimer > 0f)
                return;

            _targetTimer = 0.1f;
            _target.text = cross ? Session.World.TargetName ?? string.Empty : string.Empty;
            UpdateLockIcon(cross && _target.text.Length > 0, offset);

            UpdatePadPrompt(cross && !Modern.Pointer.IsFree, offset);
        }

        /// <summary>
        /// THE KEY BESIDE A LOCKED DOOR'S NAME (GitHub issue 30): the key in
        /// the bags that fits it, in its own picture - every key of the original is "a_key", the shape tells which -, or
        /// where none fits the key icon crossed out (UWKeyIconBuilder, the game's palette colours). Right of the name, on
        /// its first line, as high as a line of the text.
        /// </summary>
        private void UpdateLockIcon(bool shown, Vector2 offset)
        {
            int key = -1;
            bool locked = shown && Session.World.TryGetTargetLock(out key);
            Texture2D picture = locked ? (key >= 0 ? KeyPicture(key) : NoKeyIcon()) : null;

            _lockIcon.enabled = picture != null;

            if (picture == null)
                return;

            // Whole pixels of the picture, as many as make it about a line of the text high (pixel art stays crisp).
            // One scale for both pictures (UWKeyIconBuilder.ScaleHeight), so the no-key icon looks no larger than a key.
            int scale = Mathf.Max(1, Mathf.RoundToInt(_target.fontSize * 1.2f / UWDataImport.Presentation.UWKeyIconBuilder.ScaleHeight));
            float height = picture.height * scale;
            float width = picture.width * scale * UWModernHudArt.PixelAspectX;
            float lineMiddle = (-4f * _pixelScale) - (_target.fontSize * 0.6f);

            _lockIcon.texture = picture;
            ((RectTransform)_lockIcon.transform).sizeDelta = new Vector2(width, height);
            ((RectTransform)_lockIcon.transform).anchoredPosition = offset
                + new Vector2((_target.preferredWidth * 0.5f) + (2f * _pixelScale) + (width * 0.5f), lineMiddle);
        }

        /// <summary>A key's own picture (OBJECTS.GR), made once per colour version.</summary>
        private Texture2D KeyPicture(int keyId)
        {
            if (_keyPicturesColours != UWColourVision.Version)
            {
                foreach (Texture2D old in _keyPictures.Values)
                    Object.Destroy(old);

                _keyPictures.Clear();
                _keyPicturesColours = UWColourVision.Version;
            }

            if (_keyPictures.TryGetValue(keyId, out Texture2D picture))
                return picture;

            UWTexture key = ObjectTexture(keyId);

            picture = key != null
                ? UWTextureFactory.FromPicture(UWDataImport.Presentation.UWKeyIconBuilder.Crop(UWPicture.FromOwnClear(key)), FilterMode.Point, "Key " + keyId)
                : null;
            _keyPictures[keyId] = picture;

            return picture;
        }

        /// <summary>The generic key with its X in the game's palette colours, made once per colour version.</summary>
        private Texture2D NoKeyIcon()
        {
            if (_noKeyIcon != null && _noKeyIconColours == UWColourVision.Version)
                return _noKeyIcon;

            if (_noKeyIcon != null)
                Object.Destroy(_noKeyIcon);

            _noKeyIcon = null;
            _noKeyIconColours = UWColourVision.Version;

            UWPalette palette = Modern.Data != null && Modern.Data.GameData.Palettes != null ? Modern.Data.GameData.Palettes.GetPalette(0) : null;

            if (palette == null)
                return null;

            UWPicture icon = UWDataImport.Presentation.UWKeyIconBuilder.BuildNoKey(
                UWDataImport.Presentation.UWKeyIconBuilder.Nearest(palette, UWDataImport.Presentation.UWKeyIconBuilder.InkWanted),
                UWDataImport.Presentation.UWKeyIconBuilder.Nearest(palette, UWDataImport.Presentation.UWKeyIconBuilder.StrokeWanted),
                UWDataImport.Presentation.UWKeyIconBuilder.Nearest(palette, UWDataImport.Presentation.UWKeyIconBuilder.DarkWanted));

            _noKeyIcon = UWTextureFactory.FromPicture(icon, FilterMode.Point, "No key");

            return _noKeyIcon;
        }

        private UWTexture ObjectTexture(int objectId)
        {
            try
            {
                return Modern.Data != null ? Modern.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, objectId) : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// THE GAMEPAD'S BUTTON HINT under the crosshair's target name: A with what it does there
        /// (UWModernWorldInput.CrosshairPadVerb),
        /// X to look - while the pad is in use and the hints are on (UWUserSettings.ShowsPadHints), with
        /// the pointer locked. The glyphs of the buttons as bound, their names where a glyph is
        /// missing.
        /// </summary>
        private void UpdatePadPrompt(bool locked, Vector2 offset)
        {
            string verb = locked && Input.Pad.ShowsHints && Session != null ? Session.World.TargetPadVerb : null;

            if (_padUseGlyph == null)
            {
                if (verb == null)
                    return;

                Transform parent = _target.transform.parent;

                _padUseGlyph = UWUiKit.CreateRawImage(parent, "Pad use glyph", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));
                _padLookGlyph = UWUiKit.CreateRawImage(parent, "Pad look glyph", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));
                _padUseText = UWUiKit.CreateText(parent, "Pad use", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), TextAnchor.MiddleLeft, UWModernPalette.HudText, UWUiKit.HudText);
                _padLookText = UWUiKit.CreateText(parent, "Pad look", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), TextAnchor.MiddleLeft, UWModernPalette.HudText, UWUiKit.HudText);
            }

            bool show = verb != null;

            _padUseGlyph.enabled = show;
            _padLookGlyph.enabled = show;
            _padUseText.enabled = show;
            _padLookText.enabled = show;

            if (!show)
                return;

            Texture2D use = Input.Names.PadGlyph("ModernUse", 1);
            Texture2D look = Input.Names.PadGlyph("ModernLook", 1);
            int fontSize = _target.fontSize;
            float glyph = Mathf.Round(fontSize * 1.5f);
            float gap = Mathf.Round(glyph * 0.2f);

            _padUseText.fontSize = fontSize;
            _padLookText.fontSize = fontSize;
            _padUseText.text = use != null ? verb : Input.Names.ButtonName(Input.Names.PadPath("ModernUse", 1)) + " " + verb;
            _padLookText.text = look != null ? UWText.T("hud.crosshair.look")
                : Input.Names.ButtonName(Input.Names.PadPath("ModernLook", 1)) + " " + UWText.T("hud.crosshair.look");

            float useWidth = _padUseText.preferredWidth;
            float lookWidth = _padLookText.preferredWidth;
            float useGlyph = use != null ? glyph + gap : 0f;
            float lookGlyph = look != null ? glyph + gap : 0f;
            float total = useGlyph + useWidth + glyph + lookGlyph + lookWidth;
            // Under the name, at the view's middle as the crosshair.
            float x = offset.x - (total * 0.5f);
            float y = offset.y - (4f * _pixelScale) - (fontSize * 1.5f);

            _padUseGlyph.texture = use;
            _padUseGlyph.enabled = use != null;
            Place(_padUseGlyph.transform, x, y, glyph, glyph);
            Place(_padUseText.transform, x + useGlyph, y, useWidth + 2f, glyph);

            x += useGlyph + useWidth + glyph;

            _padLookGlyph.texture = look;
            _padLookGlyph.enabled = look != null;
            Place(_padLookGlyph.transform, x, y, glyph, glyph);
            Place(_padLookText.transform, x + lookGlyph, y, lookWidth + 2f, glyph);
        }

        private static void Place(Transform transform, float x, float y, float width, float height)
        {
            RectTransform rect = (RectTransform)transform;

            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
