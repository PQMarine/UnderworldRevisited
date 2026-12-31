using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE VIEW'S PICTURES: a window's look into the depths, a gravestone,
    /// a picture scroll - the original shows them in its view window, which the modern scheme
    /// hides; here they lie in a leather frame in the middle of the screen, at the UI's size, over
    /// everything. Any key or click hides them, as in the original (UWWorldInputLoop). The picture comes from UWGameUI.CurrentWindowPicture, its
    /// canvas is made on the HUD's the first time one shows.
    /// </summary>
    public class UWModernViewPicture : UWModernPart
    {
        private Canvas _pictureCanvas;

        private RawImage _pictureFrame;

        private Image _picture;

        private readonly UWVersionedTexture _pictureFrameTexture = new UWVersionedTexture();

        private const int PictureBorder = 3;

        /// <summary>The HUD's canvas, the picture canvas's parent.</summary>
        private Transform _root;

        public UWModernViewPicture(UWModernHud hud) : base(hud)
        {
        }

        /// <summary>Nothing yet: the picture's canvas is made when the first picture shows.</summary>
        public override void Build(Transform root)
        {
            _root = root;
        }

        protected override void UpdateFrame()
        {
            Sprite sprite = Session != null ? Session.Art.ViewPicture : null;

            if (sprite == null)
            {
                if (_pictureCanvas != null)
                    _pictureCanvas.enabled = false;

                return;
            }

            if (_pictureCanvas == null)
            {
                _pictureCanvas = UWUiKit.CreateLayerCanvas(_root, "View picture", UWUiSorting.ModernViewPicture);
                UWUiKit.Stretch((RectTransform)_pictureCanvas.transform);

                _pictureFrame = UWUiKit.CreateRawImage(_pictureCanvas.transform, "Leather", Vector2.zero, Vector2.zero);
                UWPixelArtUI.Apply(_pictureFrame);
                _pictureFrame.enabled = true;
                _picture = UWUiKit.CreateImage(_pictureCanvas.transform, "Picture", Vector2.zero, Vector2.zero, Color.white);
            }

            _pictureCanvas.enabled = true;

            float scale = _pixelScale;
            Vector2 size = sprite.rect.size;
            int frameWidth = Mathf.RoundToInt(size.x * UWModernHudArt.PixelAspectX) + UWModernHudArt.LeatherLeft + UWModernHudArt.LeatherRight + (2 * PictureBorder);
            int frameHeight = Mathf.RoundToInt(size.y) + UWModernHudArt.LeatherTop + UWModernHudArt.LeatherBottom + (2 * PictureBorder);

            UWArtStamp frameStamp = UWVersionedTexture.Colours(frameWidth, frameHeight);

            if (!_pictureFrameTexture.IsCurrent(frameStamp))
            {
                _pictureFrame.texture = _pictureFrameTexture.Set(frameStamp,
                    UWModernHudArt.BuildLeather(Modern.Data.GameData.Textures, frameWidth, frameHeight, Modern.Filter));
            }

            float width = frameWidth * scale;
            float height = frameHeight * scale;
            float x = Mathf.Round((Screen.width - width) * 0.5f);
            float y = Mathf.Round((Screen.height * 0.55f) - (height * 0.5f));
            RectTransform frame = (RectTransform)_pictureFrame.transform;

            frame.anchoredPosition = new Vector2(x, y);
            frame.sizeDelta = new Vector2(width, height);

            _picture.sprite = sprite;

            RectTransform picture = (RectTransform)_picture.transform;

            picture.anchoredPosition = new Vector2(x + ((UWModernHudArt.LeatherLeft + PictureBorder) * scale),
                y + ((UWModernHudArt.LeatherBottom + PictureBorder) * scale));
            picture.sizeDelta = new Vector2(size.x * UWModernHudArt.PixelAspectX, size.y) * scale;
        }
    }
}
