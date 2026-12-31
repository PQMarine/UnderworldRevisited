using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE BLACK LOADING COVER across the whole screen, from Show until Hide - and that across a scene restart
    /// (DontDestroyOnLoad). ONE FOR THE PROGRAM (UWSceneObjects.Cover).
    ///
    /// After character creation the scene is rebuilt. Without a cover one would see
    /// the old world in the last frame and, during loading, whatever was left of it. It is
    /// removed by UWSceneStart in the frame that builds the new world.
    /// </summary>
    public sealed class UWLoadingCover
    {
        private readonly UWBusy _busy;

        private GameObject _cover;

        private Image _black;

        private UWBusyLine _busyLine;

        public UWLoadingCover(UWBusy busy)
        {
            _busy = busy;
        }

        /// <summary>The cover stands (the smoke run asks: a cover left up after a start is a black game).</summary>
        public bool IsShown => _cover != null && _cover.activeSelf;

        /// <summary>The busy line stands on the cover (the smoke run asks).</summary>
        public bool IsBusyLineShown => _cover != null && _busyLine != null;

        /// <summary>Black until Hide is called. busy puts the busy line under the cover (UWBusy: a load, the search, the
        /// extraction say what they do), which stays until the cover goes. The conversations' fades keep it plain.</summary>
        public void Show(bool busy = false)
        {
            if (_cover != null)
            {
                _cover.SetActive(true);
                SetAlpha(1f);
            }
            else
            {
                _cover = new GameObject("UW Loading Cover", typeof(Canvas));
                Object.DontDestroyOnLoad(_cover);

                Canvas canvas = _cover.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = UWUiSorting.LoadingCover;

                _black = UWUiKit.CreateBackdrop(_cover.transform, "Black", Color.black);
            }

            if (busy && _busyLine == null)
                _busyLine = UWBusyLine.Create(_cover.transform, _busy);
        }

        /// <summary>The cover as a fade: 0 transparent, 1 black. The end of a conversation
        /// uses it to fade out and back in (see UWConversationScreen).</summary>
        public void SetAlpha(float alpha)
        {
            if (_black != null)
                _black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        }

        public void Hide()
        {
            if (_cover != null)
            {
                Object.Destroy(_cover);
                _cover = null;
                _busyLine = null;
            }
        }
    }
}
