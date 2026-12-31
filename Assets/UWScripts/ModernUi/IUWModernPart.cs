using UnityEngine;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// A PART OF THE MODERN HUD: something UWModernHud builds onto its
    /// canvas once and lays out every frame in a fixed order - the weapon, the shelf with the flasks,
    /// the active spells, the heading strip, the compass, the rune hollow, the original's stats and
    /// character pages, the messages, the stone shelf, the backs, the view's pictures, the crosshair.
    /// The parts share their members through UWModernPart.
    /// </summary>
    public interface IUWModernPart
    {
        /// <summary>Where the part lies on the screen this frame (pixels, bottom-left origin) where it
        /// counts as interface (UWModernHud.IsOverParts), empty while it shows nothing or takes no
        /// pointer.</summary>
        Rect ScreenRect { get; }

        /// <summary>Makes the part's images under root, once - the HUD calls the builds in the order
        /// the images are to lie in.</summary>
        void Build(Transform root);

        /// <summary>Once a frame while the modern HUD shows; pixelScale is UWModernUi.PixelScale as
        /// the HUD applied it this frame.</summary>
        void Update(float pixelScale);
    }
}
