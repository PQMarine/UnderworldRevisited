#nullable enable

using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// WHAT A BUILT PICTURE DEPENDS ON: the version of the colours
    /// it was made with (the colour help's, or the colour help's plus the modern backs' - see
    /// UWModernBacks.ArtVersion) and up to three numbers of its own (size, variant, a switch). Two
    /// stamps are equal when every part is; a picture whose stamp differs from the one asked for
    /// is stale and gets built anew. It is one value, compared in one place.
    /// </summary>
    public readonly struct UWArtStamp : IEquatable<UWArtStamp>
    {
        public readonly int Colours;

        public readonly int A;

        public readonly int B;

        public readonly int C;

        public UWArtStamp(int colours, int a = 0, int b = 0, int c = 0)
        {
            Colours = colours;
            A = a;
            B = b;
            C = c;
        }

        public bool Equals(UWArtStamp other)
        {
            return Colours == other.Colours && A == other.A && B == other.B && C == other.C;
        }

        public override bool Equals(object other)
        {
            return other is UWArtStamp stamp && Equals(stamp);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (((((Colours * 397) ^ A) * 397) ^ B) * 397) ^ C;
            }
        }

        public static bool operator ==(UWArtStamp left, UWArtStamp right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(UWArtStamp left, UWArtStamp right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return Colours + "/" + A + "/" + B + "/" + C;
        }
    }

    /// <summary>
    /// ONE BUILT PICTURE AND ITS STAMP: Set keeps a new picture and
    /// releases the one it replaces, so no caller destroys the old one by hand. The engine
    /// side says how a picture is released and whether one still exists (Unity's destroyed
    /// textures compare equal to null only through Unity's own operator) - UWVersionedTexture.
    /// </summary>
    public sealed class UWStampedSlot<TArt> where TArt : class
    {
        private readonly Action<TArt> _release;

        private readonly Func<TArt, bool>? _isAlive;

        private bool _hasStamp;

        public UWStampedSlot(Action<TArt> release, Func<TArt, bool>? isAlive = null)
        {
            _release = release;
            _isAlive = isAlive;
        }

        public TArt? Art { get; private set; }

        public UWArtStamp Stamp { get; private set; }

        /// <summary>The picture kept was built for exactly this stamp and still exists.</summary>
        public bool IsCurrent(UWArtStamp stamp)
        {
            return _hasStamp && Stamp == stamp && IsAlive(Art);
        }

        /// <summary>Keeps a picture built for a stamp; the one it replaces is released.</summary>
        public TArt Set(UWArtStamp stamp, TArt art)
        {
            if (Art != null && !ReferenceEquals(Art, art))
                _release.Invoke(Art);

            Art = art;
            Stamp = stamp;
            _hasStamp = true;

            return art;
        }

        /// <summary>Releases the picture; the next IsCurrent is false.</summary>
        public void Release()
        {
            if (Art != null)
                _release.Invoke(Art);

            Art = null;
            _hasStamp = false;
        }

        private bool IsAlive(TArt? art)
        {
            return art != null && (_isAlive == null || _isAlive(art));
        }
    }

    /// <summary>
    /// BUILT PICTURES BY KEY, EACH WITH ITS STAMP: the modern
    /// parts that keep several pictures of one kind (leathers by size, strips by width, compass
    /// steps, papers) - TryGet answers only for the stamp asked for; Set releases what it
    /// replaces; ReleaseAll empties it.
    /// </summary>
    public sealed class UWStampedCache<TKey, TArt> where TArt : class
    {
        private readonly Dictionary<TKey, UWStampedSlot<TArt>> _slots = new Dictionary<TKey, UWStampedSlot<TArt>>();

        private readonly Action<TArt> _release;

        private readonly Func<TArt, bool>? _isAlive;

        public UWStampedCache(Action<TArt> release, Func<TArt, bool>? isAlive = null)
        {
            _release = release;
            _isAlive = isAlive;
        }

        public int Count => _slots.Count;

        public bool TryGet(TKey key, UWArtStamp stamp, out TArt? art)
        {
            if (_slots.TryGetValue(key, out UWStampedSlot<TArt> slot) && slot.IsCurrent(stamp))
            {
                art = slot.Art;

                return true;
            }

            art = null;

            return false;
        }

        public TArt Set(TKey key, UWArtStamp stamp, TArt art)
        {
            if (!_slots.TryGetValue(key, out UWStampedSlot<TArt> slot))
            {
                slot = new UWStampedSlot<TArt>(_release, _isAlive);
                _slots[key] = slot;
            }

            return slot.Set(stamp, art);
        }

        /// <summary>The picture for a key and stamp, built when there is none (or a stale one).</summary>
        public TArt? Get(TKey key, UWArtStamp stamp, Func<TArt> build)
        {
            return TryGet(key, stamp, out TArt? art) ? art : Set(key, stamp, build());
        }

        public void ReleaseAll()
        {
            foreach (UWStampedSlot<TArt> slot in _slots.Values)
                slot.Release();

            _slots.Clear();
        }
    }
}
