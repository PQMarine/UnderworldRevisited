using System;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// TEXTURES BY KEY, EACH BUILT FOR A STAMP (UWStampedCache on the
    /// engine-free side) - the modern parts that keep several of a kind: Get(key, stamp, build), or
    /// TryGet and Set on the paths that run every frame. ReleaseAll destroys them all.
    /// </summary>
    public sealed class UWArtCache<TKey>
    {
        private readonly UWStampedCache<TKey, Texture2D> _cache =
            new UWStampedCache<TKey, Texture2D>(UWVersionedTexture.Destroy, UWVersionedTexture.IsAlive);

        public int Count => _cache.Count;

        public bool TryGet(TKey key, UWArtStamp stamp, out Texture2D texture)
        {
            return _cache.TryGet(key, stamp, out texture);
        }

        public Texture2D Set(TKey key, UWArtStamp stamp, Texture2D texture)
        {
            return _cache.Set(key, stamp, texture);
        }

        public Texture2D Get(TKey key, UWArtStamp stamp, Func<Texture2D> build)
        {
            return _cache.Get(key, stamp, build);
        }

        public void ReleaseAll()
        {
            _cache.ReleaseAll();
        }
    }
}
