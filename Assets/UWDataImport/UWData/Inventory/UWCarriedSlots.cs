#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE NUMBERS OF THE CARRIED OBJECTS. In the original the inventory lives in the current level's static slots, and
    /// some rules seed with an object's number - the barter's appraisal of every item (ovr095_16B1). So a carried item
    /// needs a number, or its appraisal comes out random (the Gray Goblin would take an offer that the original refuses).
    ///
    ///   RestoreGame_ovr140_44B -> ovr118_639 -> ovr118_573: the player object's chain goes into
    ///     the level by ovr118_3CB - each object takes GetFreeObject(static), the top of the
    ///     level's static free list, then its contents (a link in word 3 without the quantity bit)
    ///     the same way, then the next in the chain. The object in the hand comes last.
    ///   Leaving a level (ovr140_92, ovr140_12D, both through the same restore afterwards) frees
    ///     them first by ClearObjectList_ovr118_4BE: an object's contents, then the rest of its
    ///     chain, then the object itself goes back onto the free list.
    ///   Splitting a stack ("Move how many?", ovr121_A14): the part taken KEEPS the number, the
    ///     rest left behind is a new object from GetFreeObject.
    ///
    /// DEVIATION (slots at creation, UWWorldEdit): a thing picked up in the level keeps the
    /// slot it lay in as its carried number, and a carried thing put down lies in the slot it was
    /// carried in - the original moves neither record.
    ///
    /// NOT FOLLOWED: objects used up, destroyed or created in the inventory otherwise (they would
    /// free or take a slot in the original; a slot lost that way comes back when the level's list
    /// runs empty or the level is saved), and the place in the chain an item picked up during
    /// play gets - on a level change ours takes the chain in the order the save game writer uses.
    /// Right after loading the numbers are exact; the longer the play, the more they can drift.
    /// </summary>
    public sealed class UWCarriedSlots
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CarriedSlots).</summary>
        public UWCarriedSlots(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The level the carried objects live in, the session's.</summary>
        private UWLevel? Level
        {
            get { return _session.World.CurrentLevel; }
        }

        /// <summary>An object's number for the rules that seed with it: its carried number, or
        /// its place in the level's object list, or 0.</summary>
        public int NumberOf(UWObject item)
        {
            if (item == null)
                return 0;

            if (item.SlotIndex > 0)
                return item.SlotIndex;

            int index = Level != null ? Level.Masterlist.IndexOf(item) : -1;

            return index > 0 ? index : 0;
        }

        /// <summary>ovr118_3CB: the chain into the level, each object before its contents.</summary>
        public static void TakeSlots(UWLevel level, IList<UWObject> chain)
        {
            foreach (UWObject item in chain)
            {
                if (item == null)
                    continue;

                item.SlotIndex = level.TakeStaticSlot();

                if (HasContents(item))
                    TakeSlots(level, item.Contents);
            }
        }

        /// <summary>ClearObjectList_ovr118_4BE: the chain out of the level - contents first, then
        /// the rest of the chain, the object itself last.</summary>
        public static void ReturnSlots(UWLevel? level, IList<UWObject> chain)
        {
            if (level == null)
                return;

            ReturnFrom(level, chain, 0);
        }

        private static void ReturnFrom(UWLevel level, IList<UWObject> chain, int at)
        {
            if (at >= chain.Count)
                return;

            UWObject item = chain[at];

            if (item != null && HasContents(item))
                ReturnFrom(level, item.Contents, 0);

            ReturnFrom(level, chain, at + 1);

            if (item != null && item.SlotIndex > 0)
            {
                level.ReturnStaticSlot(item.SlotIndex);
                item.SlotIndex = 0;
            }
        }

        /// <summary>ovr121_A14: taken leaves source with part of the stack. The taken part
        /// keeps the stack's number, what stays behind gets a new one.</summary>
        public void OnSplit(UWObject source, UWObject taken)
        {
            taken.SlotIndex = NumberOf(source);
            source.SlotIndex = Level != null ? Level.TakeStaticSlot() : 0;
        }

        /// <summary>A carried stack joins another: the one that disappears frees its slot.</summary>
        public void OnMerged(UWObject gone)
        {
            if (gone.SlotIndex <= 0)
                return;

            if (Level != null)
                Level.ReturnStaticSlot(gone.SlotIndex);

            gone.SlotIndex = 0;
        }

        /// <summary>The recursion of ovr118_3CB and ClearObjectList: no quantity bit and a link in
        /// word 3 - a container's contents, a wand's spell object.</summary>
        private static bool HasContents(UWObject item)
        {
            return !item.HasQuantity && item.Contents.Count > 0;
        }
    }
}
