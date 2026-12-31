using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE WEAPON AND THE POWER GEM on the second game's classic screen: over the view as do_fbuf_bms draws into its frame buffer
    /// the weapon's step (WEAP.DAT and WEAP.GR by hand and kind, coloured by WEAP.CM's set for the body) and the gargoyle's
    /// teeth, which hang into the view's first row on every frame; the gem by the charge. The hand's steps are the session's
    /// (UWWeaponStepsUw2); the modern interface shows the same picture and gem from here.
    /// </summary>
    internal sealed class UWHudWeaponUw2
    {
        internal UWHudWeaponUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private Image _weapon;

        /// <summary>The weapon's place, then the teeth over it (do_fbuf_bms' order): 3DWIN.GR 0 at its frame buffer place, cut
        /// to the rows inside the view. THE WEAPON IS CUT TO THE VIEW as fbshow cuts a picture to the window: the hold's step of
        /// a sword or axe has its picture at 240, 144, right of the view and above it, which would stand on the frame.</summary>
        internal void Build()
        {
            RectTransform window = UWHudKitUw2.CreateGroup(_screen.ClassicScreen.Frame, "WeaponWindow", UWClassicLayoutUw2.Frame.ViewWindowLeft, UWClassicLayoutUw2.Frame.ViewWindowTop,
                UWClassicLayoutUw2.Frame.ViewWindowWidth, UWClassicLayoutUw2.Frame.ViewWindowHeight);

            window.gameObject.AddComponent<RectMask2D>();
            _weapon = UWHudKitUw2.ImageIn(window, "Weapon", 0f, 0f, 1f, 1f, null);

            // The textures' look (UWTextureLook): smooth or sharp bilinear in Remastered.
            UWWeaponFilterUI.Apply(_weapon);

            Texture2D teeth = _screen.Pictures.Picture(UWTexture.TextureTypes.THRREDWIN, 0, true);
            int top = UWClassicLayoutUw2.Frame.ViewWindowTop + UWClassicLayoutUw2.ViewOverlay.TopY - UWClassicLayoutUw2.ViewOverlay.TeethY;
            int cut = Mathf.Max(0, UWClassicLayoutUw2.Frame.ViewWindowTop - top);

            if (teeth != null && cut < teeth.height)
            {
                Sprite sprite = UWHudKitUw2.PartSprite(teeth, 0, cut, teeth.width, teeth.height - cut);

                UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "ViewTeeth", UWClassicLayoutUw2.Frame.ViewWindowLeft + UWClassicLayoutUw2.ViewOverlay.TeethX, top + cut,
                    UWHudKitUw2.SpriteWidth(sprite), UWHudKitUw2.SpriteHeight(sprite), sprite);
            }
        }

        private readonly Dictionary<int, Sprite> _weaponPictures = new Dictionary<int, Sprite>();

        /// <summary>
        /// THE WEAPON HAND: the rules core's (UWWeaponStepsUw2), the session player's (UWSessionPlayer.StepsUw2): the session
        /// steps it at this screen's late stage, the screen draws its step.
        /// </summary>
        private UWWeaponStepsUw2 WeaponSteps => _screen.Scene.Session.PlayerState.StepsUw2;

        /// <summary>The step's picture at its place in the view (do_fbuf_bms: weap_x, and 127 - weap_y).</summary>
        internal void Show()
        {
            UWWeaponAnimations animations = _screen.Data.GameData.WeaponAnimations;
            UWWeaponStepsUw2 steps = WeaponSteps;
            int recordIndex = ((steps.Lefty ? 0 : 1) * UWClassicLayoutUw2.Weapon.KindsPerHand) + steps.Kind;

            if (steps.IsHidden || steps.Kind < 0 || animations == null || animations.Uw2Records == null
                || recordIndex >= animations.Uw2Records.Count)
            {
                Hide();

                return;
            }

            UWWeaponAnimations.Uw2Record record = animations.Uw2Records[recordIndex];
            int step = steps.ShownStep;
            int picture = record.Steps[step] & UWClassicLayoutUw2.Weapon.PictureMask;

            if (picture >= record.PictureCount)
            {
                Hide();

                return;
            }

            int index = ((steps.Lefty ? 0 : 1) * UWClassicLayoutUw2.Weapon.PicturesPerHand) + (steps.Kind * UWClassicLayoutUw2.Weapon.PicturesPerKind) + picture;
            Sprite sprite = WeaponPicture(index);

            // THE SWAY WHILE MOVING (jiggle_weapon, do_fbuf_bms's weap_x + wxo): the first game's rule and setting
            // (UWWeaponSway), only while the weapon stands ready.
            if (_weaponSway == null)
                _weaponSway = new UWWeaponSway(_screen, () => WeaponSteps.IsReady);

            float x = record.X[picture] + _weaponSway.Offset();

            UWHudKitUw2.Place(_weapon, sprite, x, UWClassicLayoutUw2.ViewOverlay.TopY - record.Y[picture]);

            _shownPicture = sprite;
            _shownX = x;
            _shownY = record.Y[picture];
        }

        private UWWeaponSway _weaponSway;

        /// <summary>The weapon's picture of this frame and its place in the view (weap_x, weap_y from the view's bottom)
        /// for the modern interface's pictures (UWModernArtUw2); null while none is drawn.</summary>
        private Sprite _shownPicture;

        private float _shownX;

        private int _shownY;

        internal bool TryGetPicture(out Sprite picture, out float x, out int y)
        {
            picture = _shownPicture;
            x = _shownX;
            y = _shownY;

            return picture != null;
        }

        private void Hide()
        {
            _weapon.enabled = false;
            _shownPicture = null;
        }

        /// <summary>A WEAP.GR picture in WEAP.CM's colours for the body (load_weapcm): its sixteen indices
        /// through the set's palette 0 indices, 0 transparent.</summary>
        private Sprite WeaponPicture(int index)
        {
            int set = _screen.Record != null && _screen.Record.Body == UWClassicLayoutUw2.Weapon.SecondColourMapBody ? 1 : 0;
            // The sprites' xBR (UWSpriteXbr.WeaponPasses): the scaled pictures under keys of their own.
            int passes = UWSpriteXbr.WeaponPasses(_screen.Scene);
            int key = (passes << 20) | (set << 16) | index;

            if (_weaponPictures.TryGetValue(key, out Sprite sprite))
                return sprite;

            UWTexture picture = _screen.Data.GameData.Textures != null ? _screen.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.WEAPONS, index) : null;
            byte[] map = _screen.Data.GameData.MiscDataFiles != null && _screen.Data.GameData.MiscDataFiles.WeaponAttackPalettes != null
                ? _screen.Data.GameData.MiscDataFiles.WeaponAttackPalettes.Get(set) : null;
            UWPalette palette = _screen.Data.GameData.Palettes != null ? _screen.Data.GameData.Palettes.GetPalette(0) : null;

            if (picture == null || !picture.HasPixels || map == null || palette == null || picture.Width <= 0)
            {
                _weaponPictures[key] = null;

                return null;
            }

            int width = picture.Width;
            int height = picture.Height;
            byte[] rgba = new byte[width * height * UWUploadPixels.BytesPerPixel];

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int from = (row * width) + column;
                    int aux = from < picture.PaletteIndices.Length ? picture.PaletteIndices[from] & 0xF : 0;
                    int at = ((((height - 1 - row) * width) + column) * UWUploadPixels.BytesPerPixel);

                    if (aux == 0)
                        continue;

                    UWColor32 colour = palette.GetUWColor(map[aux]);

                    rgba[at + 0] = colour.R;
                    rgba[at + 1] = colour.G;
                    rgba[at + 2] = colour.B;
                    rgba[at + 3] = 255;
                }
            }

            if (passes > 0)
            {
                // Scaled, with as many pixels per unit as the scale: the layout (Place, the host's weapon frame) divides by
                // them and keeps the original's size.
                int scale = 1 << passes;
                Texture2D scaled = _screen.Pictures.Own(UWTextureFactory.Upload(UWSpriteXbr.ScaleRgba(rgba, width, height, passes),
                    width * scale, height * scale, FilterMode.Point, TextureWrapMode.Clamp, "UW2 weapon " + index + " (xBR)"));

                sprite = Sprite.Create(scaled, new Rect(0f, 0f, scaled.width, scaled.height), new Vector2(0.5f, 0.5f), scale);
            }
            else
                sprite = UWHudKitUw2.WholeSprite(_screen.Pictures.Own(UWTextureFactory.Upload(rgba, width, height, FilterMode.Point, TextureWrapMode.Clamp, "UW2 weapon " + index)));

            _weaponPictures[key] = sprite;

            return sprite;
        }

        // ------------------------------------------------- The power gem

        private Image _powerGem;

        /// <summary>The power gem (transparent) at its picture's own size.</summary>
        internal void BuildGem()
        {
            Sprite gem = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.POWER, 0, true));

            _powerGem = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "PowerGem", UWClassicLayoutUw2.PowerGem.Left, UWClassicLayoutUw2.PowerGem.Top, UWHudKitUw2.SpriteWidth(gem), UWHudKitUw2.SpriteHeight(gem), gem);
        }

        private int _power;

        private readonly Sprite[] _powerSprites = new Sprite[UWClassicLayoutUw2.PowerGem.Frames];

        /// <summary>The gem's step the attack shows on the hand (UWWeaponStepsUw2.Power, set_screen_frame(3, n)): 0 dark, the
        /// charge in steps, the full one pulses. When it became full is taken here.</summary>
        private void FollowPower()
        {
            int step = WeaponSteps.Power;

            if (step == UWClassicLayoutUw2.PowerGem.FullStep && _power != UWClassicLayoutUw2.PowerGem.FullStep)
                _powerFullSince = Time.unscaledTime;

            _power = step;
        }

        /// <summary>When the charge last became full (FollowPower), the pulse's start.</summary>
        private float _powerFullSince;

        /// <summary>
        /// The gem's picture now, the full one's pulse in it. THE PULSE STARTS WITH ITS FIRST PICTURE: adjust_power's frame goes
        /// back to 9 whenever the gem leaves the full step (last == 9), so each full charge shows 9 first, then 10, 9 ...; the
        /// pulse is counted from the moment the charge became full, not from the running clock.
        /// </summary>
        internal int PowerFrame
        {
            get
            {
                FollowPower();

                return _power == UWClassicLayoutUw2.PowerGem.FullStep
                    ? _power + ((int)((Time.unscaledTime - _powerFullSince) / UWClassicLayoutUw2.PowerGem.PulseSeconds) & 1) : _power;
            }
        }

        /// <summary>The gem's picture of this frame.</summary>
        internal void UpdateGem()
        {
            if (_powerGem == null)
                return;

            int frame = PowerFrame;

            if (_powerSprites[frame] == null)
                _powerSprites[frame] = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.POWER, frame, true));

            _powerGem.sprite = _powerSprites[frame];
        }
    }
}
