using UnderworldRevisited.ModernUi;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GARGOYLE'S EYES ON THE CLASSIC FRAME, BOTH GAMES' (EYES.GR at IUWClassicLayout.Eyes): the picture the session's
    /// eyes are at (UWGargoyleEyes), and the same eyes' pictures for the modern heading strip. One each in the games' classic
    /// HUDs (UWClassicHud, UWClassicHudUw2).
    /// </summary>
    internal sealed class UWHudEyes
    {
        internal UWHudEyes(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private readonly UWSceneObjects _scene;

        private UWGargoyleEyes Eyes => _scene.Session.Eyes;

        private RawImage _image;

        /// <summary>The pictures, each built for the colour help (UWColourVision).</summary>
        private readonly UWArtCache<int> _pictures = new UWArtCache<int>();

        /// <summary>The image on the game's frame, over its head.</summary>
        internal void Build(RectTransform frame)
        {
            UWRectInt place = UWClassicLayouts.Of(_scene.Session.Game.Game).Eyes;

            _image = UWUiKit.CreateRawImageAt(frame, "Eyes", place.X, place.Y);
            _image.rectTransform.sizeDelta = new Vector2(place.Width, place.Height);
        }

        /// <summary>Each frame, in both schemes: the eyes' course goes on.</summary>
        internal void Advance()
        {
            Eyes.Advance(Time.deltaTime);
        }

        /// <summary>The image is on, with a picture (the smoke run).</summary>
        internal bool IsShown => _image != null && _image.enabled;

        /// <summary>The course's picture on the classic frame; none while another picture lies in the frame's place.</summary>
        internal void Show(bool frameShown)
        {
            Texture2D picture = frameShown ? Picture(Eyes.Picture) : null;

            _image.texture = picture;
            _image.enabled = picture != null;
        }

        /// <summary>The eyes for the modern heading strip (IUWModernWorld.FoeEyes).</summary>
        internal UWModernFoeEyes ForHeadingStrip()
        {
            UWGargoyleEyes eyes = Eyes;

            if (!eyes.IsStripLit)
                return default(UWModernFoeEyes);

            return new UWModernFoeEyes
            {
                IsLit = true,
                Picture = Picture(eyes.StripPicture),
                Alpha = eyes.Alpha,
                Name = eyes.Name,
                Group = eyes.Group
            };
        }

        /// <summary>A picture of EYES.GR, opaque as the original draws it.</summary>
        private Texture2D Picture(int index)
        {
            UWArtStamp stamp = UWVersionedTexture.Colours();

            if (_pictures.TryGet(index, stamp, out Texture2D texture))
                return texture;

            DataImport data = _scene.Session.World.Data;
            UWTexture source = data?.GameData.Textures?.Find(UWTexture.TextureTypes.EYES, index);

            if (!UWTexture.IsUsable(source))
                return null;

            return _pictures.Set(index, stamp, UWTextureFactory.Upload(UWUploadPixels.FromTextureWhole(source, UWColourVision.Filter, false),
                source.Width, source.Height, FilterMode.Point, TextureWrapMode.Clamp, "UWHudEyes picture " + index));
        }
    }
}
