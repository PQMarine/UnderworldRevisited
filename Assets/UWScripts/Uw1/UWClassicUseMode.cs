using System;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE CLASSIC USE MODE'S POINTER: a carried thing - or
    /// one standing in the world, the anvil - hangs on the pointer as its icon (UWDragIcon) and waits
    /// for the click that says what it is used on. THE WAITING THING, THE QUESTION AND THE CLICK'S SEQUENCE are
    /// UWPlayerUseOn's, for both games and both schemes; this class is the first
    /// game's classic side of it: the icon on the pointer (Hold, Release - UWUsePortUw1) and the click on the inventory -
    /// in the view window UWWorldInputGameUw1 reads the right button and comes back through UWItemDrag.ApplyUseModeItemInWorld.
    ///
    /// Original: in the 3D view window the right click applies the item (left still controls movement there), on the
    /// inventory page either button. Every application - whether it hits a valid target or not - ends use mode afterwards;
    /// a click elsewhere on the frame leaves it waiting (UWClassicPanelClick.TryReadWaitingClick, one rule with the
    /// target spell).
    ///
    /// THE PROMPT with which an item in use mode asks for its target: "Use &lt;thing&gt; on what?", for every item that
    /// asks (UWItemMessages.UseOnWhat, said by UWPlayerUseOn.Begin).
    /// ONE SENTENCE, NOT IN STRINGS.PAK: UseObjectWithPrompt_seg040_5BA, the original's only
    /// routine for it, assembles "Use " + the item's name (or "UNNAMED") + " on what?" from the
    /// pieces at 0x5E6B9 of UW.EXE (the reference ends it with "on?", which appears nowhere in the game image).
    /// Its callers are the Key of Infinity, KeyLockpickUsage for the lockpick and the keys, the spike, skulls
    /// and bones, the anvil, the pole, the rock hammer, Tybal's orb and the oil flask.
    /// THE KEY, THE LOCKPICK AND THE SPIKE TOO: "Use key on what?" and "Use lockpick on what?"; the spike goes through the
    /// same routine. We do not print the three sentences of the string block for them
    /// - "What lock would you like to try to pick?", "Use key on..." and "Please select door to
    /// spike..." (block 1, entries 9, 8 and 131), the reference's choice, which UW.EXE never prints.
    /// NOT FOR WANDS AND SCROLLS: they are not among the routine's callers, and the original
    /// does not ask there either.
    /// A THING STANDING IN THE WORLD (the anvil) hangs on the pointer as an inventory item does ("using the anvil
    /// turns the cursor into the anvil") and asks the same sentence.
    ///
    /// THE ANVIL AND THE OIL FLASK GO ONTO A CARRIED THING: a click in the backpack, the open
    /// container or on the paperdoll says what is repaired or filled; a click into the view
    /// does nothing. The pointer lets go FIRST (UWPlayerUseOn): it shows the pointer again, and the repair
    /// question then hides it and remembers it as visible - the other way round the pointer
    /// would stay hidden after the answer.
    /// A WORLD TOOL ON A CARRIED THING answers with its own refusal (mous_in_inv calls the
    /// same second half); the pole stays
    /// in the use mode afterwards. A click on no thing ends the mode silently, as pick_inv's 0, and goes on doing what it
    /// does: on the open container's icon it closes it.
    ///
    /// NO additional look message for the hit target: it would duplicate the one
    /// world's own right-click handling (UWClassicWorldGesture) already shows.
    /// </summary>
    public sealed class UWClassicUseMode
    {
        private UWInput Input => _controlScheme.Scene.Input;

        private readonly UWClassicPanelClick _click;

        private readonly UWGameUI _gameUi;

        private readonly UWControlScheme _controlScheme;

        private readonly UWDragIcon _icon;

        /// <summary>The count prompt is running (UWItemDrag.IsAskingCount) - its own hiding of the
        /// pointer is not undone then.</summary>
        private readonly Func<bool> _isAskingCount;

        public UWClassicUseMode(UWClassicPanelClick click, UWGameUI gameUi,
            UWControlScheme controlScheme, UWDragIcon icon, Func<bool> isAskingCount)
        {
            _click = click;
            _gameUi = gameUi;
            _controlScheme = controlScheme;
            _icon = icon;
            _isAskingCount = isAskingCount;
        }

        /// <summary>A thing waits on the classic pointer (UWPlayerUseOn.IsOnPointer).</summary>
        public bool IsActive => UWPlayerUseOn.Of(_controlScheme.Scene.Session).IsOnPointer;

        /// <summary>The thing stays in its place (unlike a drag), only its icon hangs on the cursor (same look as when
        /// dragging, UWDragIcon).</summary>
        public void Hold(UWObject item)
        {
            _icon.Hold(item);
        }

        /// <summary>The icon leaves the pointer and the system pointer comes back.</summary>
        public void Release()
        {
            _icon.Release();
        }

        /// <summary>Once a frame while a thing is in use (UWItemDrag.Update): the icon on the pointer,
        /// and the click on the inventory page. True when that click ended the mode on no thing and may go on.</summary>
        public bool Update(UWControls controls)
        {
            Vector2 mousePos = Input.Pointer.Position;
            _icon.MoveTo(mousePos);

            // THE ITEM IS THE POINTER (UseThing: force_mouse_cursor with the item, UnderworldExhumed
            // USEITEMS.C), so the system pointer stays hidden the whole time - not only at the start:
            // UWControlScheme shows it again in the classic scheme whenever a hold changes.
            _icon.KeepSystemPointerHidden(!_isAskingCount() && !_controlScheme.Scene.Prompts.IsAskingYesNo);

            if (!_click.TryReadWaitingClick(controls, out UWObject item))
                return false;

            // The mode ends but for the pole on a thing (UWPlayerUseOn.ApplyOnCarried).
            UWPlayerUseOn.Of(_controlScheme.Scene.Session).ApplyOnCarried(item);

            return item == null;
        }
    }
}
