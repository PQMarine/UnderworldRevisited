#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF THE INVENTORY WHERE THE GAMES PART: what goes
    /// into which place of the paperdoll. Both games' ItemFitsSlot (Underworld Exhumed inv/INVPANEL.C) ask
    /// the same: an armour piece by the category of its OBJECTS.DAT row, a ring by its, the hands and
    /// shoulders anything but a stack of weapons in the weapon hand. The first game's port answers from
    /// its own tables (UWArmorItemMap); the second game's from the class data; the containers' masks likewise.
    /// </summary>
    public interface IUWInventoryVariant
    {
        /// <summary>Whether the item may be put into the place (the weapon hand is pmMainHand).</summary>
        bool FitsBodySlot(UWObject item, UWArmorItemMap.BodySlot slot, UWArmorItemMap.BodySlot mainHand,
            UWObjectClassProperties classes);

        /// <summary>The place an item goes to when it is put on without a place (the armour's own, a
        /// ring's left one, else the right hand).</summary>
        bool TryGetPreferredBodySlot(UWObject item, UWObjectClassProperties classes, out UWArmorItemMap.BodySlot slot);

        /// <summary>Whether a container's OBJECTS.DAT mask takes the item: -1 anything, an item id below
        /// 0x200, else 0x200 plus a kind (runes, missiles, scrolls, food, and the second game's keys).</summary>
        bool MatchesContainerMask(int mask, UWObject item, UWObjectClassProperties classes);
    }

    /// <summary>
    /// The inventory facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWInventoryVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWInventoryFacts
    {
        public UWInventoryFacts(int loreLookTarget)
        {
            LoreLookTarget = loreLookTarget;
        }

        /// <summary>The target of the Lore roll when an item is looked at in the inventory (UW1: 0x0A, seg024_24DC_109B;
        /// UW2: 8, inv_look in ui/INTERACT.C).</summary>
        public int LoreLookTarget { get; }
    }
}
