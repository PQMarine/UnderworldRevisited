using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>Where a game draws the view's black: the first game's window (UWHudPictures), the second game's view canvas
    /// (UWViewBlackUw2).</summary>
    public interface IUWBlackSurface
    {
        /// <summary>Whether anything can be shown now (the first game's classic frame may not be built yet).</summary>
        bool CanShow { get; }

        /// <summary>The view covered in this colour (its alpha the black's).</summary>
        void Show(Color colour);

        void Hide();

        /// <summary>A palette colour (fill_FB's), null without the palettes.</summary>
        Color32? PaletteColour(int index);
    }

    /// <summary>
    /// THE FRONT END'S PORT OF THE VIEW'S BLACK (IUWBlackPort), what both games share of it: the session's black
    /// (UWSessionBlack) counts the time, runs the waiting actions and holds the night's clock; this draws it on the game's
    /// surface and holds the input while a black is up.
    /// </summary>
    public abstract class UWBlackPort : IUWBlackPort
    {
        /// <summary>The input's hold while a black is up (UWControlScheme.HoldInput or HoldUiModal).</summary>
        private const string Hold = "view black";

        protected UWBlackPort(UWSceneObjects scene)
        {
            Scene = scene;
        }

        /// <summary>The scene's objects, those of the scene that is loaded.</summary>
        protected UWSceneObjects Scene { get; }

        private bool _held;

        private bool _modalHold;

        /// <summary>The scene's surface, null without one.</summary>
        protected abstract IUWBlackSurface Surface { get; }

        /// <summary>The night holds the input as a modal hold (the pointer shows), asked when the night starts.</summary>
        protected abstract bool NightHoldsModal { get; }

        public bool CanShow => Surface != null && Surface.CanShow;

        public bool CanFlash(int paletteIndex)
        {
            return Surface != null && Surface.PaletteColour(paletteIndex) != null;
        }

        public void Draw(bool blackUp, float blackAlpha, int flashPalette)
        {
            IUWBlackSurface surface = Surface;

            if (surface == null)
                return;

            Color32? flash = flashPalette >= 0 ? surface.PaletteColour(flashPalette) : null;

            if (flash != null)
                surface.Show(new Color32(flash.Value.r, flash.Value.g, flash.Value.b, 255));
            else if (blackUp)
                surface.Show(new Color(0f, 0f, 0f, blackAlpha));
            else
                surface.Hide();
        }

        public void HoldInput(bool night)
        {
            UWControlScheme scheme = Scene.Scheme;

            ReleaseInput();

            if (scheme == null)
                return;

            _modalHold = night && Surface != null && NightHoldsModal;
            _held = true;

            if (_modalHold)
                scheme.HoldUiModal(Hold);
            else
                scheme.HoldInput(Hold);
        }

        public void ReleaseInput()
        {
            UWControlScheme scheme = Scene.Scheme;

            if (!_held)
                return;

            _held = false;

            if (scheme == null)
                return;

            if (_modalHold)
                scheme.ReleaseUiModal(Hold);
            else
                scheme.ReleaseInput(Hold);
        }
    }
}
