#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ANIMATION LIST OF A LEVEL as the original keeps it in LEV.ARK, block 8 + level
    /// (the "animation overlay" of uw-formats.txt): up to 64 entries of six bytes - the object's
    /// number in bits 6-15 of the first word, the frames left as a signed word (-1 for ever),
    /// then the tile. The original (EFFECT.C's animlist) animates ONLY the objects in this list:
    /// add_animobj puts a freshly spawned class-7 object in (a trap's creation, a spell's picture,
    /// a blow's blood, the planted silver tree), toast_animobj takes an expired one out, and
    /// Anim_Load / Anim_Save read and write the block with the level. The count is not stored;
    /// the list ends at the first entry with object number 0, and the bytes behind it are
    /// whatever was there before (Anim_Save clears only the number of the entry after the last).
    ///
    /// The renderer honours the list too (GetFate): a blood splash saved within a second of a blow is played out once
    /// and taken away, as in the original.
    /// </summary>
    public sealed class UWAnimationOverlay
    {
        public const int BlockLength = 384;

        public const int MaxEntries = 64;

        public const int EntryLength = 6;

        /// <summary>The length that never runs out.</summary>
        public const int Forever = -1;

        /// <summary>animclassd flag 0x20 (ANIMF_REMOVE): toast_animobj takes the object off the
        /// map when its length runs out; without it the object stays, no longer animated.</summary>
        public const int RemoveAtEndFlag = 0x20;

        /// <summary>What becomes of a class-7 object of the level as loaded.</summary>
        public enum Fate
        {
            /// <summary>Listed with length -1, or not the level's own object: animates for ever.</summary>
            Forever,

            /// <summary>Listed with frames left: plays them, then goes (RemoveAtEndFlag).</summary>
            ExpiresAndGoes,

            /// <summary>Listed with frames left, a class without RemoveAtEndFlag: plays them, then
            /// stands still.</summary>
            ExpiresAndStops,

            /// <summary>Not listed: update_animobj never steps it, so it shows its owner field's
            /// picture and nothing more.</summary>
            StandsStill
        }

        /// <summary>
        /// The fate of a class-7 object (EFFECT.C update_animobj, toast_animobj): only listed objects
        /// animate, a finite length runs out. fromLevelData false - a view-only effect picture
        /// with its own clock (UWEffectPictures.Show) - and an unloaded list leave it
        /// animating as before. classFlags is the class's animclassd flags byte.
        /// </summary>
        public Fate GetFate(UWObject obj, bool fromLevelData, int classFlags, out int lengthTicks)
        {
            lengthTicks = Forever;

            if (!IsLoaded || !fromLevelData || obj == null)
                return Fate.Forever;

            Entry? entry = Find(obj);

            if (entry == null)
                return Fate.StandsStill;

            if (entry.Length < 0)
                return Fate.Forever;

            lengthTicks = entry.Length;

            return (classFlags & RemoveAtEndFlag) != 0 ? Fate.ExpiresAndGoes : Fate.ExpiresAndStops;
        }

        public sealed class Entry
        {
            /// <summary>The object, when the number could be resolved; null for a number that
            /// points at no object of the master list (kept as read).</summary>
            public UWObject? Object;

            /// <summary>The object's number as read from the file.</summary>
            public int ObjectIndex;

            /// <summary>Frames left, or Forever.</summary>
            public int Length;

            public int TileX;

            public int TileY;
        }

        public readonly List<Entry> Entries = new List<Entry>();

        /// <summary>The block as read; the bytes behind the last entry are written back as they were.</summary>
        private readonly byte[] _raw = new byte[BlockLength];

        public bool IsLoaded { get; private set; }

        /// <summary>Reads the list at an offset inside a longer block (the second game's level block); offset 0 or a
        /// short block gives an empty, unloaded list.</summary>
        public static UWAnimationOverlay Load(byte[] data, int offset, List<UWObject?>? masterlist)
        {
            return offset <= 0 ? new UWAnimationOverlay() : LoadAt(data, offset, masterlist);
        }

        /// <summary>Reads a block that is the list itself (the first game's, as the archive holds it); a short or absent
        /// block gives an empty, unloaded list.</summary>
        public static UWAnimationOverlay LoadBlock(byte[] block, List<UWObject?>? masterlist)
        {
            return LoadAt(block, 0, masterlist);
        }

        private static UWAnimationOverlay LoadAt(byte[] data, int offset, List<UWObject?>? masterlist)
        {
            UWAnimationOverlay overlay = new UWAnimationOverlay();

            if (offset + BlockLength > data.Length)
                return overlay;

            Array.Copy(data, offset, overlay._raw, 0, BlockLength);
            overlay.IsLoaded = true;

            for (int at = 0; at < MaxEntries; at++)
            {
                int entryOffset = at * EntryLength;
                int index = UWBinary.ReadU16(overlay._raw, entryOffset) >> 6;

                if (index == 0)
                    break;

                overlay.Entries.Add(new Entry
                {
                    Object = masterlist != null && index < masterlist.Count ? masterlist[index] : null,
                    ObjectIndex = index,
                    Length = (short)UWBinary.ReadU16(overlay._raw, entryOffset + 2),
                    TileX = overlay._raw[entryOffset + 4],
                    TileY = overlay._raw[entryOffset + 5]
                });
            }

            return overlay;
        }

        /// <summary>Starts an animation on an object placed in a tile, as add_animobj does; an
        /// object already listed keeps one entry. A full list takes nothing (the original gives
        /// -1 then and the caller leaves the object unanimated).</summary>
        public bool Add(UWObject obj, int length, int tileX, int tileY)
        {
            Remove(obj);

            if (Entries.Count >= MaxEntries)
                return false;

            Entries.Add(new Entry { Object = obj, Length = length, TileX = tileX, TileY = tileY });

            return true;
        }

        public bool Remove(UWObject obj)
        {
            return obj != null && Entries.RemoveAll(entry => entry.Object == obj) > 0;
        }

        /// <summary>The entry of an object, or null.</summary>
        public Entry? Find(UWObject obj)
        {
            return obj != null ? Entries.Find(entry => entry.Object == obj) : null;
        }

        /// <summary>
        /// The block as Anim_Save writes it: the entries in order with the numbers the level
        /// writer gave their objects (indexOf; an entry whose object has no number any more is
        /// dropped, one without an object keeps the number it was read with), the number of the
        /// entry after the last cleared, everything else as it was read.
        /// </summary>
        public byte[] Serialize(Func<UWObject, int> indexOf)
        {
            byte[] block = (byte[])_raw.Clone();
            int at = 0;

            foreach (Entry entry in Entries)
            {
                if (at >= MaxEntries)
                    break;

                int index = entry.Object != null
                    ? (indexOf != null ? indexOf(entry.Object) : -1)
                    : entry.ObjectIndex;

                if (index <= 0 || index >= 1024)
                    continue;

                int entryOffset = at * EntryLength;

                UWBinary.Write16(block, entryOffset, (index << 6) | (block[entryOffset] & 0x3F));
                UWBinary.Write16(block, entryOffset + 2, entry.Length & 0xFFFF);
                block[entryOffset + 4] = (byte)entry.TileX;
                block[entryOffset + 5] = (byte)entry.TileY;
                at++;
            }

            if (at < MaxEntries)
            {
                int entryOffset = at * EntryLength;

                UWBinary.Write16(block, entryOffset, block[entryOffset] & 0x3F);
            }

            return block;
        }
    }
}
