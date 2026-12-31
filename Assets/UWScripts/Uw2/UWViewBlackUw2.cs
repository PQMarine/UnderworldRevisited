using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SURFACE OF THE SECOND GAME'S BLACK (UWBlackPortUw2): the night's, the move's blink and the flashes over its view, on a
    /// canvas of its own over the view window; the scene's UWGameUI stands idle. The black is the session's (UWSessionBlack,
    /// stepped by the core; the look - the night's fades, a move taking the night's black - is the game's travel variant).
    /// </summary>
    public sealed class UWViewBlackUw2 : UWSceneBehaviour
    {
        /// <summary>What the port draws on.</summary>
        public IUWBlackSurface BlackSurface { get; private set; }

        private GameObject _black;

        private RawImage _blackImage;

        private void Awake()
        {
            BlackSurface = new ViewSurface(this);
        }

        /// <summary>The second game's surface for the view's black: a canvas of its own over the view window - the whole screen in
        /// the modern scheme, whose view it is, the frame's hole in the classic one -, placed on the view each frame it shows.</summary>
        private sealed class ViewSurface : IUWBlackSurface
        {
            private readonly UWViewBlackUw2 _owner;

            public ViewSurface(UWViewBlackUw2 owner)
            {
                _owner = owner;
            }

            public bool CanShow => _owner != null;

            public void Show(Color colour)
            {
                if (_owner._black == null)
                    _owner.BuildBlack();

                Camera camera = _owner.Uw2.Screen != null ? _owner.Uw2.Screen.Viewport.Camera : null;
                Rect view = camera != null ? camera.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
                RectTransform image = (RectTransform)_owner._blackImage.transform;

                image.anchorMin = Vector2.zero;
                image.anchorMax = Vector2.zero;
                image.pivot = Vector2.zero;
                image.anchoredPosition = view.position;
                image.sizeDelta = view.size;
                _owner._blackImage.color = colour;
                _owner._black.SetActive(true);
            }

            public void Hide()
            {
                if (_owner._black != null)
                    _owner._black.SetActive(false);
            }

            public Color32? PaletteColour(int index)
            {
                DataImport data = _owner.Scene.Data;

                if (data == null || data.GameData.Palettes == null)
                    return null;

                UWDataImport.UWData.UWColor32 colour = data.GameData.Palettes.GetPalette(0).GetUWColor(index);

                return new Color32(colour.R, colour.G, colour.B, 255);
            }
        }

        private void BuildBlack()
        {
            _black = new GameObject("Night", typeof(Canvas));

            Canvas canvas = _black.GetComponent<Canvas>();

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UWUiSorting.NightUw2;
            _black.transform.SetParent(transform, false);

            GameObject image = new GameObject("Black", typeof(RawImage));

            image.transform.SetParent(_black.transform, false);
            _blackImage = image.GetComponent<RawImage>();
            _blackImage.raycastTarget = false;
        }
    }
}
