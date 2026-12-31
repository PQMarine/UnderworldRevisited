using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHAT THE MODERN INTERFACE ASKS OF THE INVENTORY. THE RULES ARE THE MODEL'S: UWInventoryModel is engine-free and
    /// both games run it, so the windows hold it directly - the pointer's object, the slots, the drags and drops,
    /// the weight, a container's refusal. What reaches past the model into the game is here: using a carried
    /// thing, looking at it, a spell waiting for it, and the pointer's object leaving for the world.
    ///
    /// In Unity's assembly for the screen point of the two world actions; the rest names only data types.
    /// </summary>
    public interface IUWModernInventory
    {
        /// <summary>The character's inventory, null before a character is loaded.</summary>
        UWInventoryModel Model { get; }

        // ------------------------------------------------- Using

        /// <summary>The game can use things now.</summary>
        bool CanUse { get; }

        /// <summary>The game's use of a carried thing (the map, a book, what works at once, what asks for a target), from where
        /// the windows ask.</summary>
        void Use(UWObject item, UWModernUseFrom from);

        /// <summary>A carried container was opened in a window of its own: what opening sets off in the game happens
        /// here (UseObj runs the thing's traps and the spell it holds).</summary>
        void ContainerOpened(UWObject container);

        /// <summary>The pointer's object dropped on the head: eaten or drunk if it can be. True when it was taken
        /// (a stack gives one; what is left stays on the pointer).</summary>
        bool TryConsumePointerItem();

        /// <summary>The pointer's object released over the view: laid down or thrown as the game does it. True
        /// when it left the pointer.</summary>
        bool DropOrThrowPointerItem(Vector2 screenPoint);

        /// <summary>"Move how many?" before part of a stack leaves a trade slot (UWModernBagTrade), its line in place of the
        /// conversation's answers; taken gets the count, and nothing is said of a cancel. False with nothing asked for a single
        /// thing, or while something else is asked.</summary>
        bool AskTradeCount(UWObject item, System.Action<int> taken);

        // ------------------------------------------------- Looking

        /// <summary>inv_look: the session's look at a carried thing (UWSessionLook.LookAtCarried) - its look triggers, then the
        /// lines or a book's text into the game's messages.</summary>
        void SayLook(UWObject item);

        // ------------------------------------------------- A spell waiting for a thing

        /// <summary>A spell waits for a carried thing to be clicked (Name Enchantment).</summary>
        bool IsItemSpellPending { get; }

        /// <summary>The click while such a spell waits, by the modern rule: on no thing it keeps waiting.</summary>
        UWPendingSpellState.InventoryClickOutcome CastPendingSpellOn(UWObject item);
    }

    /// <summary>Where the windows use a carried thing from (IUWModernInventory.Use).</summary>
    public enum UWModernUseFrom
    {
        /// <summary>E over a slot of the bags or the character panel.</summary>
        Bags,

        /// <summary>The Use entry of the bags' menu.</summary>
        Menu,

        /// <summary>A slot of the action bar.</summary>
        ActionBar
    }
}
