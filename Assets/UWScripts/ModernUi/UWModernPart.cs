using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BASE OF THE MODERN HUD'S PIECES (split out of UWModernHud): what they share.
    ///
    ///   - The scene's control scheme, through the HUD that owns the part (UWModernHud finds it in
    ///     its Start). THE RUNNING GAME through Session (IUWModernSession, the modern interface on
    ///     interfaces): the parts name no game and none of its components.
    ///   - The UI's scale as the HUD applied it this frame (_pixelScale), and an element's own size
    ///     on top of it (ScaleOf; FontOf for its text) - UWModernLayout's size per element.
    ///   - THE SCALE'S CHANGE (OnPixelScale): sizes that follow only from the scale, set again only
    ///     when it changes (UWModernHud.ApplyPixelScale).
    ///   - THE PLACEMENT from the layout settings: UWModernLayout.Place gives the element's rect (its
    ///     default while it was never moved), Report hands it back for the layout editor and the parts
    ///     that keep beside it (PlaceAndReport).
    ///   - The art is rebuilt on its stamp (UWVersionedTexture, UWArtCache: the colour help, the backs,
    ///     the size); the pointer gate of the HUD's buttons is the root's
    ///     (UWModernUi.HudTakesPointer), asked by the HUD's routing (UWModernHudInput).
    /// </summary>
    public abstract class UWModernPart : IUWModernPart
    {
        protected UWModernPart(UWModernHud hud)
        {
            _hud = hud;
        }

        /// <summary>The HUD that owns the part.</summary>
        protected readonly UWModernHud _hud;

        protected UWModernUi Modern => _hud.Scene.Modern;

        protected UWInput Input => _hud.Scene.Input;

        /// <summary>The UI's scale as the HUD applied it (UWModernHud.ApplyPixelScale); -1 until then.</summary>
        protected float _pixelScale = -1f;

        public Rect ScreenRect { get; protected set; }

        public abstract void Build(Transform root);

        public void Update(float pixelScale)
        {
            _pixelScale = pixelScale;
            UpdateFrame();
        }

        /// <summary>The scale changed: what follows from it alone (font sizes, fixed places).</summary>
        public virtual void OnPixelScale(float pixelScale)
        {
            _pixelScale = pixelScale;
        }

        /// <summary>The part's frame, at _pixelScale.</summary>
        protected abstract void UpdateFrame();

        /// <summary>The running game as the windows see it (UWModernUi.Session): the character, the active spells,
        /// the messages and the state's pictures.</summary>
        protected IUWModernSession Session => Modern.Session;

        protected UWControlScheme Scheme => _hud.Scheme;

        /// <summary>The text size that goes with the UI's scale (UWModernUi.FontSize).</summary>
        protected int FontSize => Modern.FontSize;

        /// <summary>An element's scale: the UI's times the element's own size (UWModernLayout.Scale).</summary>
        protected float ScaleOf(UWModernLayout.ElementEnum element)
        {
            return _pixelScale * Modern.Layout.Scale(element);
        }

        /// <summary>An element's text size: the UI's at the element's own size, 9 at least.</summary>
        protected int FontOf(UWModernLayout.ElementEnum element)
        {
            return Mathf.Max(9, Mathf.RoundToInt(FontSize * Modern.Layout.Scale(element)));
        }

        /// <summary>The element's place (UWModernLayout.Place, fallbackRect while it was never moved),
        /// reported back for the layout editor and the parts beside it.</summary>
        protected Rect PlaceAndReport(UWModernLayout.ElementEnum element, Rect fallbackRect)
        {
            Rect placed = Modern.Layout.Place(element, fallbackRect);

            Modern.Layout.Report(element, placed);

            return placed;
        }

        /// <summary>Puts a picture or text at a rect of its parent (its anchors and pivot as built).</summary>
        protected static void SetRect(Graphic graphic, Rect rect)
        {
            RectTransform graphicRect = (RectTransform)graphic.transform;

            graphicRect.anchoredPosition = rect.position;
            graphicRect.sizeDelta = rect.size;
        }
    }
}
