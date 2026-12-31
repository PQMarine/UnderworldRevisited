using System;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// ONE TEXTURE BUILT FOR A STAMP (UWStampedSlot on the engine-free
    /// side): a modern part asks IsCurrent(stamp) each frame and builds only when the colours, the
    /// backs or its own size changed - Set destroys the texture it replaces. Allocation-free on the
    /// path that runs every frame:
    ///
    ///     UWArtStamp stamp = UWVersionedTexture.Colours(width, height);
    ///     if (!_back.IsCurrent(stamp))
    ///         backImage.texture = _back.Set(stamp, UWModernHudArt.BuildLeather(...));
    /// </summary>
    public sealed class UWVersionedTexture
    {
        private readonly UWStampedSlot<Texture2D> _slot = new UWStampedSlot<Texture2D>(Destroy, IsAlive);

        public Texture2D Texture => _slot.Art;

        public bool IsCurrent(UWArtStamp stamp)
        {
            return _slot.IsCurrent(stamp);
        }

        /// <summary>Keeps a texture built for a stamp and destroys the one it replaces.</summary>
        public Texture2D Set(UWArtStamp stamp, Texture2D texture)
        {
            return _slot.Set(stamp, texture);
        }

        /// <summary>The texture for a stamp, built when stale (for paths that do not run every frame:
        /// the lambda allocates).</summary>
        public Texture2D Ensure(UWArtStamp stamp, Func<Texture2D> build)
        {
            return _slot.IsCurrent(stamp) ? _slot.Art : _slot.Set(stamp, build());
        }

        /// <summary>Destroys the texture (OnDestroy, or to force a rebuild).</summary>
        public void Release()
        {
            _slot.Release();
        }

        /// <summary>A stamp on the colour help alone (UWColourVision.Version) and up to three numbers.</summary>
        public static UWArtStamp Colours(int a = 0, int b = 0, int c = 0)
        {
            return new UWArtStamp(UWColourVision.Version, a, b, c);
        }

        /// <summary>A stamp on the colour help and the modern backs (UWModernBacks.ArtVersion) and up
        /// to three numbers.</summary>
        public static UWArtStamp Backs(int a = 0, int b = 0, int c = 0)
        {
            return new UWArtStamp(UWModernBacks.ArtVersion, a, b, c);
        }

        internal static void Destroy(Texture2D texture)
        {
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
        }

        /// <summary>Unity's own null test: a destroyed texture is no texture.</summary>
        internal static bool IsAlive(Texture2D texture)
        {
            return texture != null;
        }
    }
}
