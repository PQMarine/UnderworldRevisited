using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE STONE SHELF, A DECO PANEL: the original's
    /// ledge, without a function - one can put the power gem or the flasks on it. It has the width chosen in the inspector (UWUserSettings.ModernStoneShelfWidth), is placed and
    /// sized like any part, drawn under all of them; by default bottom left above the shelf.
    /// </summary>
    public class UWModernStoneShelf : UWModernPart
    {
        /// <summary>The stone shelf deco panel (UWModernLayout.IsStoneShelfShown), its picture and the
        /// width it was built at.</summary>
        private RawImage _stoneShelf;

        private readonly UWVersionedTexture _stoneShelfTexture = new UWVersionedTexture();

        /// <summary>The stone shelf's default width in its own pixels: as wide as the flasks' shelf.</summary>
        public const int StoneShelfDefaultWidth = 81;

        public UWModernStoneShelf(UWModernHud hud) : base(hud)
        {
        }

        public override void Build(Transform root)
        {
            // The stone shelf deco panel, under everything else, so things can stand on it.
            _stoneShelf = UWUiKit.CreateRawImage(root, "Stone shelf", new Vector2(0f, 0f), new Vector2(0f, 0f));
            UWPixelArtUI.Apply(_stoneShelf);
        }

        protected override void UpdateFrame()
        {
            if (!Modern.Layout.IsStoneShelfShown)
            {
                _stoneShelf.enabled = false;
                return;
            }

            int width = Mathf.Clamp(Modern.Layout.StoneShelfWidth, UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth, Modern.Layout.StoneShelfMaxWidth);
            UWArtStamp stamp = UWVersionedTexture.Colours(width);

            if (!_stoneShelfTexture.IsCurrent(stamp))
                _stoneShelfTexture.Set(stamp, UWModernHudArt.BuildStoneShelf(Modern.Data.GameData.Textures, width, Modern.Filter));

            Texture2D stoneShelf = _stoneShelfTexture.Texture;
            float scale = ScaleOf(UWModernLayout.ElementEnum.StoneShelf);
            float shownWidth = stoneShelf.width * scale * UWModernHudArt.PixelAspectX;
            float height = stoneShelf.height * scale;
            Rect placed = PlaceAndReport(UWModernLayout.ElementEnum.StoneShelf,
                new Rect(UWModernVitals.ShelfMargin * _pixelScale, Screen.height * 0.35f, shownWidth, height));

            _stoneShelf.texture = stoneShelf;
            _stoneShelf.enabled = true;
            ((RectTransform)_stoneShelf.transform).anchoredPosition = placed.position;
            ((RectTransform)_stoneShelf.transform).sizeDelta = placed.size;
        }
    }
}
