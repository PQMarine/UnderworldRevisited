using System.Collections.Generic;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The modern parts keep their built pictures by a stamp
    /// (UWArtStamp: the colours' version and up to three numbers). Pinned: equal stamps only when every part is equal, a
    /// slot is current
    /// only for its own stamp and while its picture lives, Set releases exactly the picture it
    /// replaces (not the same one twice), and the keyed cache answers per key and stamp.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class ArtProbe
        {
            public bool Alive = true;
        }

        private static void CheckArtStamp()
        {
            Check.Group("Art stamps (UWArtStamp, UWStampedSlot, UWStampedCache - cleanup step 5.4)");

            ExpectBool("stamp: equal when every part is", new UWArtStamp(3, 10, 20) == new UWArtStamp(3, 10, 20), true);
            ExpectBool("stamp: another colour version differs", new UWArtStamp(3, 10, 20) == new UWArtStamp(4, 10, 20), false);
            ExpectBool("stamp: another size differs", new UWArtStamp(3, 10, 20) != new UWArtStamp(3, 20, 10), true);
            ExpectBool("stamp: the third number counts", new UWArtStamp(3, 1, 2, 0) == new UWArtStamp(3, 1, 2, 1), false);

            List<ArtProbe> released = new List<ArtProbe>();
            UWStampedSlot<ArtProbe> slot = new UWStampedSlot<ArtProbe>(art =>
            {
                art.Alive = false;
                released.Add(art);
            }, art => art.Alive);

            UWArtStamp first = new UWArtStamp(1, 5);

            ExpectBool("slot: nothing is current at first", slot.IsCurrent(first), false);

            ArtProbe a = slot.Set(first, new ArtProbe());

            ExpectBool("slot: current for its own stamp", slot.IsCurrent(first), true);
            ExpectBool("slot: not for another", slot.IsCurrent(new UWArtStamp(2, 5)), false);

            slot.Set(first, a);
            ExpectInt("slot: setting the same picture again releases nothing", released.Count, 0);

            ArtProbe b = slot.Set(new UWArtStamp(2, 5), new ArtProbe());

            ExpectBool("slot: a new picture releases the old one", released.Count == 1 && released[0] == a && !a.Alive, true);
            ExpectBool("slot: and keeps the new", slot.Art == b && b.Alive, true);

            b.Alive = false;
            ExpectBool("slot: a picture destroyed elsewhere is not current", slot.IsCurrent(new UWArtStamp(2, 5)), false);

            slot.Release();
            ExpectBool("slot: Release empties it", slot.Art == null && !slot.IsCurrent(new UWArtStamp(2, 5)), true);

            int built = 0;
            int cacheReleased = 0;
            UWStampedCache<int, ArtProbe> cache = new UWStampedCache<int, ArtProbe>(art => cacheReleased++);

            cache.Get(7, new UWArtStamp(1), () => { built++; return new ArtProbe(); });
            cache.Get(7, new UWArtStamp(1), () => { built++; return new ArtProbe(); });
            ExpectInt("cache: a key is built once per stamp", built, 1);

            cache.Get(8, new UWArtStamp(1), () => { built++; return new ArtProbe(); });
            cache.Get(7, new UWArtStamp(2), () => { built++; return new ArtProbe(); });
            ExpectBool("cache: another key or a new stamp builds anew and releases only the stale one",
                built == 3 && cacheReleased == 1 && cache.Count == 2, true);
            ExpectBool("cache: TryGet answers only for the stamp asked", cache.TryGet(8, new UWArtStamp(1), out _)
                && !cache.TryGet(8, new UWArtStamp(2), out _), true);

            cache.ReleaseAll();
            ExpectBool("cache: ReleaseAll releases everything", cacheReleased == 3 && cache.Count == 0, true);
        }
    }
}
