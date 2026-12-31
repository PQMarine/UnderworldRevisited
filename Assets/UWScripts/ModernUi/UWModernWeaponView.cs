using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S DRAWN WEAPON: from the same
    /// frames and Weapons.dat offsets as the classic view, the original's 172 x 112 viewport mapped
    /// onto the screen (WeaponScale, the HUD's Inspector value). A frame a mod extends
    /// (UWWeaponView.CurrentWeaponExtended, Docs/WIDESCREEN-WEAPONS-PLAN.md) is drawn instead, placed
    /// so that the original's part lies exactly where the original would.
    /// </summary>
    public class UWModernWeaponView : UWModernPart
    {
        /// <summary>How large the weapon is drawn against the screen: 1 maps the game's view height (the first game's
        /// 112 rows, the second's 128; UWModernWeaponFrame.ViewHeight) onto the screen height - UWModernHud's
        /// Inspector value, handed in each frame.</summary>
        public float WeaponScale { get; set; } = 0.8f;

        private RawImage _weapon;

        /// <summary>The HUD's canvas, the weapon's parent outside Classic Wide.</summary>
        private Transform _root;

        /// <summary>The game's view on the screen for a weapon that is cut at its edges (UWModernWeaponFrame.ClipToView,
        /// stage U4 part A step 3: the second game's pictures reach beyond the view). Unused on the first game.</summary>
        private RectTransform _clip;

        public UWModernWeaponView(UWModernHud hud) : base(hud)
        {
        }

        public override void Build(Transform root)
        {
            _root = root;
            _clip = UWUiKit.CreateClipArea(root, "Weapon view");
            _weapon = UWUiKit.CreateRawImage(root, "Weapon", new Vector2(0f, 0f), new Vector2(0f, 1f));

            // The textures' look (UWTextureLook): smooth or sharp bilinear in Remastered.
            UWWeaponFilterUI.Apply(_weapon);
        }

        /// <summary>The drawn weapon: frame, offset, raise and sway from the session's art
        /// (IUWModernArt.TryGetWeapon), laid out as the classic view lays it out (UWGameUI.Update) with the original
        /// viewport's bottom on the screen's bottom and its centre on the screen's centre.</summary>
        protected override void UpdateFrame()
        {
            if (!Session.Art.TryGetWeapon(out UWModernWeaponFrame frameNow))
            {
                _weapon.enabled = false;
                return;
            }

            Texture2D texture = frameNow.Texture;

            float scale = Screen.height / frameNow.ViewHeight * WeaponScale;
            float centreX = Screen.width * 0.5f;
            float bottom = 0f;

            // CLASSIC WIDE: the weapon at the frame's pixel size, its offsets from row 131 as the
            // classic scheme's (UWGameUI: WTopOffset), the view's middle across; it lies under the
            // frame (UWModernClassicFrame.WeaponLayer), which covers what reaches below the hole.
            // The second game's pictures reach beyond its view (ClipToView): cut there in Classic Wide too, the view's width
            // round the hole's middle - the widened hole would show what the original cuts.
            UWModernClassicFrame frame = Modern.ClassicFrame;
            bool clip = frameNow.ClipToView;
            Transform parent = clip ? _clip
                : Modern.Layout.IsClassic && frame != null && frame.WeaponLayer != null ? frame.WeaponLayer : _root;

            if (_weapon.transform.parent != parent)
                _weapon.transform.SetParent(parent, false);

            if (Modern.Layout.IsClassic)
            {
                scale = Modern.ClassicArea.RowScale;
                centreX = Modern.ClassicArea.Hole.center.x;
                bottom = Modern.ClassicArea.TopY - (Modern.ClassicArea.WeaponRow * Modern.ClassicArea.RowScale);
            }

            float left = centreX
                + ((frameNow.OffsetX + frameNow.Sway - (frameNow.ViewWidth * 0.5f)) * scale * UWModernHudArt.PixelAspectX);

            // Cut at the view's edges: the view's rect on the screen, its bottom on the screen's and its middle on the
            // screen's, and the weapon placed inside it.
            if (clip)
            {
                float viewWidth = frameNow.ViewWidth * scale * UWModernHudArt.PixelAspectX;
                float viewLeft = centreX - (viewWidth * 0.5f);

                UWUiKit.SetRect(_clip, viewLeft, bottom, viewWidth, frameNow.ViewHeight * scale);
                left -= viewLeft;
            }
            // Sizes in the original's pixels, not the texture's (larger with the sprites' xBR, UWSpriteXbr.WeaponPasses).
            Vector2 size = frameNow.Size;
            // In the clip area its bottom is the view's (the second game's weapon in Classic Wide, where the view's bottom is
            // not the screen's).
            float top = (clip ? 0f : bottom) + ((frameNow.OffsetY - (size.y * (1f - frameNow.Ready))) * scale);

            // A mod's larger picture: moved left and up by where the original lies in it; the raise above
            // keeps the original's height, so the original's part moves as the original does.
            Texture2D extended = frameNow.Extended;

            if (extended != null)
            {
                left -= frameNow.ExtendedLeft * scale * UWModernHudArt.PixelAspectX;
                top += frameNow.ExtendedTop * scale;
                texture = extended;
                size = frameNow.ExtendedSize;
            }

            _weapon.texture = texture;
            _weapon.enabled = true;

            RectTransform rect = (RectTransform)_weapon.transform;
            rect.anchoredPosition = new Vector2(left, top);
            rect.sizeDelta = new Vector2(size.x * scale * UWModernHudArt.PixelAspectX, size.y * scale);
        }
    }
}
