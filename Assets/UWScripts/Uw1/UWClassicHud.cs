using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE CLASSIC HUD'S PARTS IN ONE OWNER: the sections of the original's screen - UWHudInventory, UWHudMessageLog,
    /// UWHudPanel, UWHudRunes, UWHudMap, UWHudPictures, UWHudCompass, UWHudOptions, UWHudConversation,
    /// UWHudCommands, the map's pictures (UWAutomapPictures) and the HUD dragons (UWHudDragons) -
    /// each created on first use through its accessor here, the paperdoll with its armour, the
    /// weapon, the power gem and the flasks drawn directly, the frame's picture for the width
    /// (Classic Wide) and the sprites these pictures share.
    ///
    /// THE ORDER IS LOAD-BEARING: the parts are built in the order of
    /// the drawing (BuildWeapon before the frame's background, BuildWindowPicture before the frame
    /// picture, the paperdoll and the panels after it, the compass, the dragons, the options and the
    /// command icons last, above everything), and updated in the order of UWGameUI.Update (the
    /// weapon, the paperdoll, the inventory, the scroll, the panel, then the compass and the dragons
    /// at the very end). The sections reach the shared services through UWGameUI (_ui: game data,
    /// frame, character, interaction, inventory, filter mode), and one another through
    /// UWGameUI's accessors, which forward here.
    /// </summary>
    public sealed class UWClassicHud
    {
        public UWClassicHud(UWGameUI ui)
        {
            _ui = ui;
        }

        private readonly UWGameUI _ui;

        // Original pixel coordinates (reference resolution 320x200) for the canvas elements -
        // unscaled, the CanvasScaler takes care of that.
        private const float WLeftOffset = UWClassicLayout.Frame.WeaponLeft;
        private const float WTopOffset = UWClassicLayout.Frame.WeaponTop;
        // The paper doll: UWPaperdollLayout, shared with the modern
        // character panel and the modern original page.
        private const float CharLeftOffset = UWPaperdollLayout.BodyX;
        private const float CharTopOffset = UWPaperdollLayout.BodyY;
        private const float HelmetArmorLeftOffset = UWPaperdollLayout.HelmetX;
        private const float HelmetArmorTopOffset = UWPaperdollLayout.HelmetY;
        private const float GlovesArmorLeftOffset = UWPaperdollLayout.GlovesX;
        private const float GlovesArmorTopOffset = UWPaperdollLayout.GlovesY;
        private const float ChestArmorLeftOffset = UWPaperdollLayout.ChestX;
        private const float ChestArmorTopOffset = UWPaperdollLayout.ChestY;
        private const float LegsArmorLeftOffset = UWPaperdollLayout.LegsX;
        private const float LegsArmorTopOffset = UWPaperdollLayout.LegsY;
        private const float BootsArmorLeftOffset = UWPaperdollLayout.BootsX;
        private const float BootsArmorTopOffset = UWPaperdollLayout.BootsY;
        private const float PowerGemLeft = UWClassicLayout.PowerGem.Left;
        private const float PowerGemTop = UWClassicLayout.PowerGem.Top;
        private const float HealthFlaskLeft = UWClassicLayout.Flasks.HealthLeft;
        private const float ManaFlaskLeft = UWClassicLayout.Flasks.ManaLeft;
        private const float FlaskTop = UWClassicLayout.Flasks.Top;

        private Image _weaponImage;
        private Image _charBackdropImage;
        private Image _charImage;
        private Image _helmetImage;
        private Image _glovesImage;
        private Image _chestImage;
        private Image _legsImage;
        private Image _bootsImage;
        private Image _powerGemImage;
        internal Image _healthFlaskImage;
        internal Image _manaFlaskImage;

        // Cached texture references, to call Sprite.Create only on a real change
        // instead of allocating anew every frame.
        private Texture2D _prevWeaponTex;
        private Texture2D _prevCharTex;
        private Texture2D _prevHelmetTex;
        private Texture2D _prevGlovesTex;
        private Texture2D _prevChestTex;
        private Texture2D _prevLegsTex;
        private Texture2D _prevBootsTex;
        private Texture2D _prevPowerGemTex;
        private Texture2D _prevHealthFlaskTex;
        private Texture2D _prevManaFlaskTex;

        private RectTransform CurrentFrame()
        {
            return _ui._gameFrame;
        }

        // ------------------------------------------------- Building, in the drawing order

        /// <summary>The weapon, first on the frame: behind the frame picture (so that in the
        /// original window it shines through its transparent centre, but is cut off at the edge by
        /// the frame) - UWGameUI.BuildCanvas creates the frame's background right after.</summary>
        internal void BuildWeapon()
        {
            _weaponImage = UWUiKit.CreateFrameImage(CurrentFrame(), "Weapon", WLeftOffset, -WTopOffset, 1f, 1f, Color.white);

            // The textures' look (UWTextureLook): smooth or sharp bilinear in Remastered.
            UWWeaponFilterUI.Apply(_weaponImage);

            // The widened frame moves the parts (UWClassicWide); the weapon with the hole's middle.
            UWClassicWide.Attach(CurrentFrame());
            UWClassicWide.InHole((RectTransform)_weaponImage.transform);
        }

        /// <summary>The window picture, after the background and before the frame picture.</summary>
        internal void BuildWindowPicture()
        {
            Pictures.Build();

            if (Pictures._windowPictureImage != null)
                UWClassicWide.InHole((RectTransform)Pictures._windowPictureImage.transform);

            // The black behind a picture grows with the hole (UWHudPictures.PictureBackdrop).
            UWClassicWide.Widened(Pictures.PictureBackdrop);
        }

        /// <summary>The gargoyle's eyes, the paper doll with its armour, the gem, the flasks, the backpack, the container
        /// view, the equipment slots and the message scroll - above the frame picture.</summary>
        internal void BuildPaperdollAndPanels()
        {
            Eyes.Build(CurrentFrame());

            _charBackdropImage = UWUiKit.CreateFrameImage(CurrentFrame(), "CharBackdrop", CharLeftOffset, -CharTopOffset, 1f, 1f, Color.black);
            _charImage = UWUiKit.CreateFrameImage(CurrentFrame(), "CharBody", CharLeftOffset, -CharTopOffset, 1f, 1f, Color.white);
            _helmetImage = UWUiKit.CreateFrameImage(CurrentFrame(), "Helmet", HelmetArmorLeftOffset, -HelmetArmorTopOffset, 1f, 1f, Color.white);
            _glovesImage = UWUiKit.CreateFrameImage(CurrentFrame(), "Gloves", GlovesArmorLeftOffset, -GlovesArmorTopOffset, 1f, 1f, Color.white);
            _legsImage = UWUiKit.CreateFrameImage(CurrentFrame(), "Legs", LegsArmorLeftOffset, -LegsArmorTopOffset, 1f, 1f, Color.white);
            _chestImage = UWUiKit.CreateFrameImage(CurrentFrame(), "Chest", ChestArmorLeftOffset, -ChestArmorTopOffset, 1f, 1f, Color.white);
            _bootsImage = UWUiKit.CreateFrameImage(CurrentFrame(), "Boots", BootsArmorLeftOffset, -BootsArmorTopOffset, 1f, 1f, Color.white);
            _powerGemImage = UWUiKit.CreateFrameImage(CurrentFrame(), "PowerGem", PowerGemLeft, -PowerGemTop, 1f, 1f, Color.white);
            _healthFlaskImage = UWUiKit.CreateFrameImage(CurrentFrame(), "HealthFlask", HealthFlaskLeft, -FlaskTop, 1f, 1f, Color.white);
            _manaFlaskImage = UWUiKit.CreateFrameImage(CurrentFrame(), "ManaFlask", ManaFlaskLeft, -FlaskTop, 1f, 1f, Color.white);

            Inventory.BuildBackpackSlots();
            Inventory.BuildContainerView();
            Inventory.BuildEquipmentSlots();
            MessageLog.Build();
        }

        /// <summary>
        /// The parts built at runtime after the canvas (compass, dragons, options menu, command
        /// icons). Each section builds its own part and BuildCanvas assigns every reference itself
        /// (Inventory.BuildBackpackSlots, BuildContainerView and BuildEquipmentSlots, MessageLog.Build,
        /// Pictures.Build).
        /// </summary>
        internal void BuildAfterCanvas()
        {
            // BELOW the frame. Laid above it, thick black bars appear. The black outline at the left dragon
            // in the original is not an overdrawing by the frame: the dragon reaches into the hole, and the black of the
            // picture fills the area right next to it there, where the 3D view otherwise is.
            Pictures._windowPictureImage.transform.SetSiblingIndex(_ui._mainFrameImage.transform.GetSiblingIndex());

            Pictures._windowPictureImage.enabled = false;
            Pictures.PlaceBackdropBehindPicture();

            // THE COMPASS IS BUILT AT RUNTIME, not in the prefab. It consists of twenty
            // small pictures from COMPASS.GR, of which always exactly two are visible - storing that
            // in a prefab gains nothing.
            //
            // Attached as the LAST children they lie above the frame picture, in which the compass
            // without needle is already baked in.
            Compass.Build();

            // The HUD dragons: neck, head and tail pictures from DRAGONS.GR above the frame, see
            // UWHudDragons.
            Dragons = new UWHudDragons(CurrentFrame(), GetDragonSprite);

            // The same applies to the options panel: it consists of nine pictures that constantly
            // change, and therefore does not belong in the prefab.
            Options.Build();
            Commands.Build();
        }

        internal Image CreateCenterPivotImage(string name, float centerX, float centerTopY, float width, float height)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(CurrentFrame(), false);

            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(centerX, -centerTopY);
            rect.sizeDelta = new Vector2(width, height);

            return obj.GetComponent<Image>();
        }

        /// <summary>Builds a scroll arrow placeholder square with pivot bottom-right (grows
        /// up and left from a right-aligned anchor line) - unlike UWUiKit.CreateFrameImage,
        /// which only knows the top-left convention.</summary>
        internal Image CreateScrollArrowPlaceholder(string name, float rightX)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(CurrentFrame(), false);

            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(rightX, -UWHudInventory.ContainerScrollTop);
            rect.sizeDelta = new Vector2(UWHudInventory.ContainerScrollSize, UWHudInventory.ContainerScrollSize);

            Image image = obj.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.4f);
            image.raycastTarget = false;
            image.gameObject.SetActive(false);

            return image;
        }

        // ------------------------------------------------- The frame's parts, once a frame

        /// <summary>Every frame while the classic frame shows, after UWGameUI has laid out the frame
        /// and its bars: the weapon, the paper doll, the gem and the flasks, then the sections.</summary>
        internal void Update()
        {
            UWCharacter character = _ui._character;

            _weaponImage.gameObject.SetActive(character.Weapon.DrawWWeapon);

            if (character.Weapon.DrawWWeapon)
            {
                WeaponCoordinate offset = character.Weapon.GetWeaponOffset();
                UpdateSprite(_weaponImage, character.Weapon.CurrentWeaponTexture, ref _prevWeaponTex);
                // The original's size, not the texture's: larger with the sprites' xBR (UWSpriteXbr.WeaponPasses).
                ((RectTransform)_weaponImage.transform).sizeDelta = character.Weapon.CurrentWeaponSize;

                float y = -WTopOffset + offset.Y - (character.Weapon.CurrentWeaponSize.y * (1f - character.Weapon.CurrentReadyWeaponTime));

                ((RectTransform)_weaponImage.transform).anchoredPosition = new Vector2(WLeftOffset + offset.X + _ui.WeaponSway.Offset(), y);
            }

            UpdateSprite(_charImage, character.Paperdoll.CharTexture, ref _prevCharTex);
            MatchSize(_charBackdropImage, _charImage);
            UpdateSprite(_helmetImage, character.Paperdoll.HelmetTexture, ref _prevHelmetTex);
            UpdateSprite(_glovesImage, character.Paperdoll.GlovesTexture, ref _prevGlovesTex);
            UpdateSprite(_chestImage, character.Paperdoll.ChestArmorTexture, ref _prevChestTex);
            UpdateSprite(_legsImage, character.Paperdoll.LegsArmorTexture, ref _prevLegsTex);
            UpdateSprite(_bootsImage, character.Paperdoll.BootsTexture, ref _prevBootsTex);
            UpdateSprite(_powerGemImage, character.Weapon.PowerGemTeture, ref _prevPowerGemTex);
            UpdateSprite(_healthFlaskImage, character.Flasks.HealthFlaskTeture, ref _prevHealthFlaskTex);
            UpdateSprite(_manaFlaskImage, character.Flasks.ManaFlaskTeture, ref _prevManaFlaskTex);

            // CONV.BYT covers the gargoyle; the map lies over the whole frame.
            Eyes.Show(!Conversation._conversationFrame);
            Inventory.Update();
            MessageLog.Refresh();
            Panel.Update();
            Panel.RefreshStatsIfChanged();

            // AT THE VERY END, after everything that makes up the frame. The compass is an
            // extra; if something goes wrong there, it should not drag down the paper doll, the equipment
            // and the backpack - those come later in the same pass.
            Compass.Update();
            UpdateDragons();
        }

        // ------------------------------------------------- The dragons

        /// <summary>The HUD dragons' pictures and state machine (UWHudDragons), built after the canvas;
        /// the runes are put below them (UWHudRunes).</summary>
        internal UWHudDragons Dragons { get; private set; }

        private readonly Dictionary<int, Sprite> _dragonSprites = new Dictionary<int, Sprite>();

        private bool _dragonsHidden;

        /// <summary>
        /// Runs the dragons only on the main game screen (UW.EXE: the UI update is part of game mode 0,
        /// not of the map or the conversation). The conversation frame has its own dragons baked in, so
        /// the pictures are hidden there. Also the cover request of UW.EXE PlayerUpdateTick_seg024_24DC_3A4:
        /// damage this tick times four above the maximum, or any damage below 16 vitality.
        /// </summary>
        private void UpdateDragons()
        {
            if (Dragons == null)
                return;

            // In conversation the pictures stay: CONV.BYT has the same resting dragons pixel for pixel,
            // and without them the selected runes would lie over the right dragon.
            // They only stand still there.
            bool hidden = false;

            if (hidden != _dragonsHidden)
            {
                _dragonsHidden = hidden;
                Dragons.SetVisible(!hidden);
            }

            if (Conversation._conversationFrame || Map.IsMapVisible)
                return;

            UWPlayerVitals vitals = _ui._character != null ? _ui.Scene.Session.PlayerState.Vitals : null;

            if (vitals != null)
            {
                int damage = vitals.TakeDamageThisTick();

                if (damage > 0 && ((damage * 4) > vitals.MaxHP || vitals.CurrentHP < CoverVitality))
                    UWHudDragons.Request(UWHudDragons.CoverAnimation);
            }

            Dragons.Tick();
        }

        /// <summary>Below this vitality any damage makes a dragon cover its eyes.</summary>
        private const int CoverVitality = 16;

        /// <summary>A dragon picture from DRAGONS.GR as a sprite, kept per index - the classic frame's
        /// dragons and Classic Wide's (UWModernClassicFrame) share them.</summary>
        internal Sprite GetDragonSprite(int index)
        {
            Sprite sprite;

            if (_dragonSprites.TryGetValue(index, out sprite))
                return sprite;

            UWTexture source = null;

            try
            {
                source = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.DRAGONS, index);
            }
            catch
            {
                source = null;
            }

            if (source == null || source.Width <= 0 || source.Height <= 0)
            {
                _dragonSprites[index] = null;
                return null;
            }

            Texture2D texture = UWTextureFactory.FromTexture(source, _ui.TextureFilterMode, "UWGameUI dragon " + index, TextureWrapMode.Clamp);

            sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0f, 1f), 1f);
            _dragonSprites[index] = sprite;

            return sprite;
        }

        // ------------------------------------------------- Sprites

        /// <summary>Sets sprite and size anew only on an actual texture change, instead of
        /// allocating a new sprite on every call.</summary>
        private void UpdateSprite(Image image, Texture2D texture, ref Texture2D cached)
        {
            if (texture == null || texture == cached)
                return;

            cached = texture;
            image.sprite = SpriteOf(texture);
            ((RectTransform)image.transform).sizeDelta = new Vector2(texture.width, texture.height);
        }

        /// <summary>
        /// ONE SPRITE PER TEXTURE for the pictures UpdateSprite shows: the weapon's frames, the paperdoll, the gem and the
        /// flasks. A new sprite per change would never be destroyed - in combat one per weapon frame. The
        /// textures are their owners' caches' (UWWeaponView, UWPaperdollView, UWFlaskView), which
        /// destroy the ones they replace; a sprite whose texture is gone is destroyed on the next new
        /// one, and all of them with the interface.
        /// </summary>
        private readonly Dictionary<Texture2D, Sprite> _spritesByTexture = new Dictionary<Texture2D, Sprite>();

        private readonly List<Texture2D> _goneTextures = new List<Texture2D>();

        private Sprite SpriteOf(Texture2D texture)
        {
            if (_spritesByTexture.TryGetValue(texture, out Sprite sprite) && sprite != null)
                return sprite;

            // Unity's own null test: a destroyed texture compares equal to null.
            foreach (KeyValuePair<Texture2D, Sprite> entry in _spritesByTexture)
            {
                if (entry.Key == null)
                    _goneTextures.Add(entry.Key);
            }

            foreach (Texture2D gone in _goneTextures)
            {
                if (_spritesByTexture[gone] != null)
                    Object.Destroy(_spritesByTexture[gone]);

                _spritesByTexture.Remove(gone);
            }

            _goneTextures.Clear();

            sprite = UWGameUI.ToSprite(texture);
            _spritesByTexture[texture] = sprite;

            return sprite;
        }

        /// <summary>With the interface (UWGameUI.OnDestroy): the sprites go.</summary>
        internal void Release()
        {
            foreach (Sprite sprite in _spritesByTexture.Values)
            {
                if (sprite != null)
                    Object.Destroy(sprite);
            }

            _spritesByTexture.Clear();
        }

        private static void MatchSize(Image target, Image source)
        {
            ((RectTransform)target.transform).sizeDelta = ((RectTransform)source.transform).sizeDelta;
        }

        /// <summary>Sets a fixed graphic from the game data as the sprite of the Image on
        /// target (nothing happens if the object, the Image or the graphic is missing).</summary>
        internal void SetStaticSprite(Transform target, UWTexture.TextureTypes type, int index)
        {
            Image image = target != null ? target.GetComponent<Image>() : null;
            UWTexture source = _ui._uwData.GameData.Textures.GetTextureByType(type, index);

            if (image == null || source == null)
                return;

            image.sprite = UWGameUI.ToSprite(UWTextureFactory.FromTexture(source, _ui.TextureFilterMode, "UWGameUI." + type + "_" + index));
        }

        // ------------------------------------------------- The frame's picture for the width

        private int _wideExtraShown;

        private Sprite _wideSprite;

        private Sprite _mainSprite;

        /// <summary>The colour help the widened frame was uploaded with (UWColourVision.Version).</summary>
        private int _wideColourShown = -1;

        /// <summary>The widened frame's picture and the width it was built for: a change of the
        /// colour help only uploads it anew, the build itself is slow (millions of colour distances
        /// at a large Extra).</summary>
        private UWPicture _widePicture;

        private int _widePictureExtra = -1;

        /// <summary>
        /// The frame picture for the width (UWClassicWide): the original's at 320, else MAIN.BYT
        /// widened by Extra columns (UWHudArt.BuildClassicWideFrame), built when the width changes.
        /// The conversation frame swaps the picture itself (UWHudConversation), so nothing is set
        /// while it shows, and after it the picture is set anew.
        ///
        /// THE COLOUR HELP: the widened
        /// frame follows UWColourVision like every other picture and is uploaded anew when it
        /// changes, so with the filter on its frame and its panels match (the modern Classic+ frame,
        /// UWModernClassicFrame, follows it too). With the filter off nothing changes.
        /// </summary>
        internal void ApplyWideFrame()
        {
            if (_ui._mainFrameImage == null || _ui._uwData == null || _ui._mainTexture == null)
                return;

            if (Conversation._conversationFrame)
            {
                _wideExtraShown = -1;
                return;
            }

            int extra = UWClassicWide.Extra;

            if (extra == _wideExtraShown && (extra <= 0 || _wideColourShown == UWColourVision.Version))
                return;

            _wideExtraShown = extra;

            // The background behind the frame is a 320 x 200 picture: stretched over the widened
            // frame its hole would not fit the frame's, and the frame covers all but its own hole,
            // so the view would not widen.
            if (_ui._backgroundImage != null)
                _ui._backgroundImage.enabled = extra <= 0;

            if (extra <= 0)
            {
                if (_mainSprite == null)
                    _mainSprite = UWGameUI.ToSprite(_ui._mainTexture);

                _ui._mainFrameImage.sprite = _mainSprite;
                return;
            }

            if (_wideSprite != null)
            {
                Object.Destroy(_wideSprite.texture);
                Object.Destroy(_wideSprite);
            }

            if (_widePicture == null || _widePictureExtra != extra)
            {
                _widePicture = UWHudArt.BuildClassicWideFrame(_ui._uwData.GameData.Textures, extra).Picture;
                _widePictureExtra = extra;
            }

            // Rows turned bottom up, the transparent pixels keeping their colours as MAIN.BYT's do,
            // the colour help applied (see above).
            Texture2D texture = UWTextureFactory.FromPictureKeepingColours(_widePicture, _ui.TextureFilterMode, TextureWrapMode.Clamp,
                "UWGameUI classic wide " + extra);

            _wideColourShown = UWColourVision.Version;
            _wideSprite = UWGameUI.ToSprite(texture);
            _ui._mainFrameImage.sprite = _wideSprite;
        }

        private UWHudEyes _eyes;

        /// <summary>The gargoyle's eyes.</summary>
        internal UWHudEyes Eyes => _eyes ?? (_eyes = new UWHudEyes(_ui.Scene));

        // ------------------------------------------------- Compass section (see UWHudCompass)

        private UWHudCompass _hudCompass;

        internal UWHudCompass Compass
        {
            get { return _hudCompass ?? (_hudCompass = new UWHudCompass(_ui)); }
        }

        // ------------------------------------------------- Conversation section (see UWHudConversation)

        private UWHudConversation _hudConversation;

        internal UWHudConversation Conversation
        {
            get { return _hudConversation ?? (_hudConversation = new UWHudConversation(_ui)); }
        }

        // ------------------------------------------------- MessageLog section (see UWHudMessageLog)

        private UWHudMessageLog _hudMessageLog;

        internal UWHudMessageLog MessageLog
        {
            get { return _hudMessageLog ?? (_hudMessageLog = new UWHudMessageLog(_ui)); }
        }

        // ------------------------------------------------- Options section (see UWHudOptions)

        private UWHudOptions _hudOptions;

        /// <summary>The classic options panel is open - the menu bar shows itself then (UWSetupMenu).
        /// Asked without creating the panel.</summary>
        public bool IsOptionsOpen => _hudOptions != null && _hudOptions.IsOpen;

        internal UWHudOptions Options
        {
            get { return _hudOptions ?? (_hudOptions = new UWHudOptions(_ui)); }
        }

        // ------------------------------------------------- Command icons (see UWHudCommands)

        private UWHudCommands _hudCommands;

        internal UWHudCommands Commands
        {
            get { return _hudCommands ?? (_hudCommands = new UWHudCommands(_ui)); }
        }

        // ------------------------------------------------- Pictures section (see UWHudPictures)

        private UWHudPictures _hudPictures;

        internal UWHudPictures Pictures
        {
            get { return _hudPictures ?? (_hudPictures = new UWHudPictures(_ui)); }
        }

        // ------------------------------------------------- Map section (see UWHudMap)

        private UWHudMap _hudMap;

        internal UWHudMap Map
        {
            get { return _hudMap ?? (_hudMap = new UWHudMap(_ui)); }
        }

        private UWAutomapPictures _automapPictures;

        /// <summary>The map's pictures (tiles, parchment, notes) for the map, the help window's map tab
        /// and the modern minimap - the latter two do not go through the classic map.</summary>
        internal UWAutomapPictures AutomapPictures
        {
            get { return _automapPictures ?? (_automapPictures = new UWAutomapPictures(_ui)); }
        }

        // ------------------------------------------------- Inventory section (see UWHudInventory)

        private UWHudInventory _hudInventory;

        internal UWHudInventory Inventory
        {
            get { return _hudInventory ?? (_hudInventory = new UWHudInventory(_ui)); }
        }

        // ------------------------------------------------- Runes section (see UWHudRunes)

        private UWHudRunes _hudRunes;

        internal UWHudRunes Runes
        {
            get { return _hudRunes ?? (_hudRunes = new UWHudRunes(_ui)); }
        }

        // ------------------------------------------------- Panel section (see UWHudPanel)

        private UWHudPanel _hudPanel;

        internal UWHudPanel Panel
        {
            get { return _hudPanel ?? (_hudPanel = new UWHudPanel(_ui)); }
        }
    }
}
