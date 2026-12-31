#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ONE walk along an object chain. Objects hang together
    /// through their "next" link (UWObject.Link, word +4 bits 6-15): the objects of a tile, the
    /// contents of a container, the triggers and traps behind a switch, the inventory behind
    /// the player object. The chain starts at an index - a tile's first object, or a container's
    /// "sp_link" (UWObject.Quantity when HasQuantity is clear) - and ends at link 0. The rules read a thing's
    /// Contents, which loading made from this walk; only a trap's or trigger's link is followed during play (Held).
    ///
    /// Every walk stops at a null record, at a link of 0 or beyond the list, after
    /// maxSteps objects and, unless the caller says otherwise, at the first object seen twice,
    /// so a damaged file whose links run in a circle does not loop for ever.
    /// A revisit cannot be hidden from a caller that only SEARCHES the chain (the result is the
    /// same object or none); a caller that COLLECTS passes stopOnRevisit false where it must
    /// collect the circle up to its limit, so its list stays what it was.
    /// </summary>
    public static class UWObjectChain
    {
        /// <summary>
        /// The objects from record first along the next links. Records at or beyond count
        /// are out of bounds (count is at most the list's count - the save game may declare
        /// fewer inventory records than the list holds). Yields nothing for first 0.
        /// </summary>
        public static IEnumerable<UWObject> WalkFrom(int first, IList<UWObject?>? records, int count,
            int maxSteps, bool stopOnRevisit = true)
        {
            if (records == null)
                yield break;

            if (count > records.Count)
                count = records.Count;

            HashSet<UWObject>? seen = stopOnRevisit ? new HashSet<UWObject>() : null;
            int at = first;

            for (int step = 0; step < maxSteps && at > 0 && at < count; step++)
            {
                UWObject? current = records[at];

                if (current == null)
                    yield break;

                if (seen != null && !seen.Add(current))
                    yield break;

                yield return current;

                at = current.Link;
            }
        }

        /// <summary>
        /// The chain behind an object's special link - a container's contents, a switch's
        /// triggers, a wand's spell. The CALLER has checked that the quantity field is a link
        /// (HasQuantity clear): with the quantity bit set the field is a count or a spell id,
        /// never a record index.
        /// </summary>
        public static IEnumerable<UWObject> Walk(UWObject owner, IList<UWObject?>? records, int maxSteps,
            bool stopOnRevisit = true)
        {
            if (records == null)
                return System.Array.Empty<UWObject>();

            return WalkFrom(owner.Quantity, records, records.Count, maxSteps, stopOnRevisit);
        }

        /// <summary>
        /// What hangs off an object, in chain order: its Contents, and for a trap or trigger of a level, which has none,
        /// the chain its link names in records (UWObject.LinksToTarget; maxSteps bounds that walk). Nothing with the
        /// quantity bit, whose field is a count.
        /// </summary>
        public static IEnumerable<UWObject> Held(UWObject? owner, IList<UWObject?>? records, int maxSteps)
        {
            if (owner == null || owner.HasQuantity)
                return System.Array.Empty<UWObject>();

            if (owner.Contents.Count > 0 || !owner.LinksToTarget)
                return owner.Contents;

            return Walk(owner, records, maxSteps);
        }
    }
}
