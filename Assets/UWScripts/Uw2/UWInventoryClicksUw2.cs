using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE PRESSES ON THE SECOND GAME'S INVENTORY PAGE (UW1's are UWItemDrag and UWClassicPanelClick): what a press takes, puts
    /// down, uses or looks at, and the thing on the pointer put into the world. The inventory is the session's model
    /// (UWInventoryModel), its places checked by this game's rules (IUWInventoryVariant); the page is drawn by UWHudInventoryUw2.
    /// </summary>
    internal sealed class UWInventoryClicksUw2
    {
        private UWInput Input => _screen.Scene.Input;

        internal UWInventoryClicksUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWSceneObjects Scene => _screen.Scene;

        private UWInventoryModel Inventory => _screen.Inventory;

        /// <summary>A press on the inventory page waiting to become a click (use, look) or a drag (take).</summary>
        private bool _press;

        private int _pressDisplay;

        private bool _pressRight;

        private Vector2 _pressAt;

        /// <summary>The thing was taken by a drag whose button is still down: let go, it goes where the pointer is.</summary>
        private bool _drag;

        private bool _dragRight;

        /// <summary>
        /// A press on the inventory page (DoInventoryMouse, mous_in_inv). With something on the pointer it goes
        /// into the place at once (RearrangeInventory: the model's fitting, stacking, combining, swapping; a bag
        /// there takes it; on the open bag's own place it goes back into the pack or the bag around). With
        /// nothing on it: an empty weapon hand toggles the fight, a use click on the open bag's place closes it
        /// (UWClickRules.IsUseClick), the arrows move its contents; on an object the press waits - dragged it takes the object (mouse_dragged), let go
        /// it is a click: the left button uses (a bag opens; the rest is the second game's rules), the right
        /// looks (inv_look). The Look icon makes the left button look too. The other input modes: a waiting target
        /// spell goes to the thing or ends (ResolveTarget), a missile's or a launcher's aim and the roaming view
        /// (GameInputMode 3, 4 and 8) leave the page at rest.
        /// </summary>
        internal void Click(int x, int y, bool right)
        {
            if (Scene.Controller.IsLauncherAiming || Scene.IsRoaming || UWPendingSpell.Of(Scene.Session).IsProjectileWaiting)
                return;

            int display = UWClassicLayoutUw2.Inventory.FindHit(x, y);

            if (Scene.Uw2.Waiting.HasTarget && ResolveTarget(display, UWClickAreasUw2.InventoryPageUw2.Contains(x, y)))
                return;

            if (Inventory == null || display < 1 || display > UWClassicLayoutUw2.Inventory.DownArrowDisplay)
                return;

            UWObject item = _screen.Hud.Inventory.DisplayItem(display);

            // An arrow moves the contents only while it is shown (ScrollItemsUp and ScrollItemsDown return without InvUpArrow
            // or InvDownArrow), so the hidden arrow's place does not scroll.
            // WITH A THING ON THE POINTER TOO: inv_hit sends a held thing's click on display 21 and up to DoSpecialActions (uw2
            // inv/INVPANEL.C:253), and 0x15 and 0x16 scroll there; only the displays below 21 put it down (RearrangeInventory).
            if (display == UWClassicLayoutUw2.Inventory.UpArrowDisplay)
            {
                if (Inventory.OpenContainer != null && Inventory.CanIncreaseContainerScrollOffset)
                    Inventory.ScrollContainer(UWClassicLayoutUw2.Inventory.ScrollStep);

                return;
            }

            if (display == UWClassicLayoutUw2.Inventory.DownArrowDisplay)
            {
                if (Inventory.OpenContainer != null && Inventory.CanDecreaseContainerScrollOffset)
                    Inventory.ScrollContainer(-UWClassicLayoutUw2.Inventory.ScrollStep);

                return;
            }

            if (Inventory.CursorItem != null)
            {
                PutInto(display, item);

                return;
            }

            if (display == UWClassicLayoutUw2.Inventory.OpenBagDisplay)
            {
                if (UWClickRules.IsUseClick(right, Scene.Controller.Command, Scene.Screens.IsConversationOpen))
                    Inventory.CloseContainer();

                return;
            }

            if (item == null)
            {
                // toggle_fightmode works in the game's own mode only (inplist->mode 1), not over a conversation.
                if (UWClassicLayoutUw2.Inventory.DisplayToSlot[display] == WeaponHandSlot && !Scene.Screens.IsConversationOpen)
                    Scene.Controller.ToggleFight();

                return;
            }

            _press = true;
            _pressDisplay = display;
            _pressRight = right;
            _pressAt = Input.Pointer.Position;
        }

        /// <summary>
        /// THE CLICK A TARGET SPELL OR A THING IN USE WAITS FOR, ON THE INVENTORY PAGE (mous_in_inv's case 2): a thing takes it,
        /// the arrows page on and it keeps waiting, an empty place or the open bag's own ends it unpaid - and that click goes on
        /// doing what it does, the original not waiting for the button there. True when the click is used up.
        /// </summary>
        private bool ResolveTarget(int display, bool onPage)
        {
            if (!onPage)
                return true;

            if (display == UWClassicLayoutUw2.Inventory.UpArrowDisplay || display == UWClassicLayoutUw2.Inventory.DownArrowDisplay)
                return false;

            UWObject item = display > 0 && display < UWClassicLayoutUw2.Inventory.OpenBagDisplay ? _screen.Hud.Inventory.DisplayItem(display) : null;

            if (item != null && Scene.Uw2.Waiting.ApplyToItem(item))
                return true;

            Scene.Uw2.Waiting.CancelTarget();

            return false;
        }

        /// <summary>The waiting press is over without a click or a drag; a thing dragged stays on the pointer.</summary>
        internal void ForgetPress()
        {
            _press = false;
            _drag = false;
        }

        /// <summary>A thing just taken by a drag (from here, or from a trade slot) follows its button until it comes up.</summary>
        internal void BeginDrag(bool right)
        {
            _drag = Inventory != null && Inventory.CursorItem != null;
            _dragRight = right;
        }

        /// <summary>
        /// THE BUTTON THAT DRAGGED THE THING COMES UP (DoInventoryMouse: mouse_release, then the place under the pointer): the
        /// thing goes into that place, into the player's trade slot in a conversation (display 0x18), or into the world
        /// over the view (display 0x17). What does not fit, and a release anywhere else, leaves it on the pointer.
        /// </summary>
        private void FollowDrag()
        {
            if (Input.Mouse.IsDown(_dragRight))
                return;

            _drag = false;

            // A release that fell to someone else (a window over the game, a prompt) puts nothing down.
            if (Inventory == null || Inventory.CursorItem == null
                || !(_dragRight ? Input.Mouse.RightReleased : Input.Mouse.LeftReleased))
                return;

            Vector2 at = Input.Pointer.Position;

            if (Scene.Screens.IsConversationOpen && _screen.TradeDrag.TryPutFromPointer(at))
                return;

            if (!Scene.Screens.IsConversationOpen && _screen.ClassicScreen.IsInViewWindow(at))
            {
                TryDropHeld(at);

                return;
            }

            if (_screen.Hud.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Inventory)
                && _screen.ClassicScreen.TryGetOriginalPoint(at, out float column, out float row))
                Click(Mathf.FloorToInt(column), (int)UWUiFit.FrameHeight - 1 - Mathf.FloorToInt(row), _dragRight);
        }

        /// <summary>The waiting press, each frame: dragged it takes the object, let go it uses or looks; a dragged object goes
        /// where its button comes up (FollowDrag).</summary>
        internal void FollowPress()
        {
            if (_drag)
            {
                FollowDrag();

                return;
            }

            if (!_press || Inventory == null)
            {
                _press = false;

                return;
            }

            bool held = Input.Pointer.HasMouse && Input.Mouse.IsDown(_pressRight);
            UWObject item = _screen.Hud.Inventory.DisplayItem(_pressDisplay);

            if (held && !UWDragDistance.Crossed(_pressAt, Input.Pointer.Position, _screen.Scene.IsModernScheme))
                return;

            _press = false;

            if (item == null)
                return;

            if (held)
            {
                TakeFrom(_pressDisplay, item, _pressRight);

                return;
            }

            // mous_in_inv: the right button looks unless the Use icon is lit in the game's own mode, the left looks under the
            // Look icon; everything else is DoSpecialActions'.
            if (!UWClickRules.IsUseClick(_pressRight, Scene.Controller.Command, Scene.Screens.IsConversationOpen)
                || (!_pressRight && Scene.Controller.Command == UWCommandMode.Look))
            {
                Scene.Session.Look.LookAtCarried(item);

                return;
            }

            // DoSpecialActions' case 8 and 9: a weapon or a launcher in the weapon hand draws or sheathes it instead of a use;
            // toggle_fightmode in the game's own mode.
            if (UWClassicLayoutUw2.Inventory.DisplayToSlot[_pressDisplay] == WeaponHandSlot
                && UWClickRules.WeaponHandTogglesFight(item.ID))
            {
                if (!Scene.Screens.IsConversationOpen)
                    Scene.Controller.ToggleFight();

                return;
            }

            UWPlayerUseOn.Of(Scene.Session).UseCarried(item, UWPlayerUseOn.FromEnum.Carried, true);
        }

        /// <summary>The object of a display onto the pointer (SetCursorObj): from the paperdoll, the pack or the
        /// open bag; a stack asks how many first, and what is counted off stays on the pointer (DoInventoryMouse sets
        /// GameInputMode 1 and returns). A bag that is open stays where it is, in a conversation every container but the rune
        /// bag (UWConversationScreen.RefusesContainer).</summary>
        private void TakeFrom(int hit, UWObject item, bool right)
        {
            if (Scene.Screens.IsConversationOpen && Scene.Conversation.RefusesContainer(item))
                return;

            if (Inventory.IsContainerOpen(item))
                return;

            if (_screen.CountAsk.Ask(item, count => TakeCountFrom(hit, item, count)))
                return;

            TakeCountFrom(hit, item, item != null ? item.PieceCount : 1);
            BeginDrag(right);
        }

        /// <summary>Part of a stack is counted off, the stack stays where it is; the whole leaves its place.</summary>
        private void TakeCountFrom(int hit, UWObject item, int count)
        {
            if (item != null && count < item.PieceCount && Inventory.TakeFromStack(item, count))
                return;

            int slot = UWClassicLayoutUw2.Inventory.DisplayToSlot[hit];
            int pack = slot - UWInventoryWorkspace.EquipmentSlotCount;

            if (slot < UWInventoryWorkspace.EquipmentSlotCount)
                Inventory.BeginDragFromEquip(UWInventoryModel.FromSavegameSlot(slot));
            else if (Inventory.OpenContainer != null)
                Inventory.BeginDragFromContainer(pack);
            else if (pack < Inventory.Backpack.Length)
                Inventory.BeginDragFromBackpack(pack);
        }

        /// <summary>The object on the pointer into a display's place (RearrangeInventory, PutObjectInBag): a
        /// bag there takes it; the open bag's own place gives it to the pack or to the bag around.</summary>
        private void PutInto(int hit, UWObject there)
        {
            // THE REFUSALS SAID AS IN THE FIRST GAME: "The pack is too full.", "That item does not fit." - ItemFitsSlot's
            // sentences through the shared rules and words (UWInventoryModel.PutOneLevelUp, UWItemMessages.ContainerRejection,
            // UWClassicDrop's).
            Inventory.ForgetContainerRejection();

            if (hit == UWClassicLayoutUw2.Inventory.OpenBagDisplay)
            {
                if (Inventory.OpenContainer == null)
                    return;

                // Into the bag around, or the pack's first free place ("There is no place to put that.", ItemFitsSlot 0x112).
                UWInventoryModel.PutOutcomeEnum up = Inventory.PutOneLevelUp();

                if (up == UWInventoryModel.PutOutcomeEnum.Refused)
                    SayContainerRejection();
                else if (up == UWInventoryModel.PutOutcomeEnum.NoPlace)
                    Scene.Scroll.AddMessage(Scene.Session.Texts.General(_screen.Data.GameData.Profile.Texts.GeneralMessage(UWInventoryView.NoPlaceMessage)));

                return;
            }

            if (hit >= UWClassicLayoutUw2.Inventory.DisplayToSlot.Length)
                return;

            int slot = UWClassicLayoutUw2.Inventory.DisplayToSlot[hit];
            int pack = slot - UWInventoryWorkspace.EquipmentSlotCount;
            bool intoBag = there != null && there.GetCategory() == UWObject.ObjectCategoryEnum.Containers && !Inventory.IsContainerOpen(there);

            if (slot == HeadSlot && EatFromPointer())
                return;

            bool placed = true;

            if (slot < UWInventoryWorkspace.EquipmentSlotCount)
                placed = Inventory.DropCursorItemInEquip(UWInventoryModel.FromSavegameSlot(slot));
            else if (intoBag)
                placed = Inventory.DropCursorItemIntoContainerItem(there, Inventory.OpenContainer != null);
            else if (Inventory.OpenContainer != null)
                placed = Inventory.DropCursorItemInContainer(pack);
            else if (pack < Inventory.Backpack.Length)
                placed = Inventory.DropCursorItemInBackpack(pack);

            if (!placed)
                SayContainerRejection();
        }

        /// <summary>Why a container refused the thing on the pointer, in the game's words (UWItemMessages.ContainerRejection,
        /// the first game's UWClassicDrop.ReportContainerRejection); nothing when no container refused it.</summary>
        private void SayContainerRejection()
        {
            string message = Scene.Session.Texts.Items.ContainerRejection(Inventory.LastContainerRejection, Inventory.LastContainerRejectionContainer);

            if (!string.IsNullOrEmpty(message))
                Scene.Scroll.AddMessage(message);
        }

        /// <summary>The head's slot among the eleven of the paperdoll.</summary>
        private const int HeadSlot = 0;

        /// <summary>The savegame slot of the weapon's hand: Inventory[8 - lefty] (PLAYDATA.C:371).</summary>
        private int WeaponHandSlot => UWClassicLayoutUw2.Weapon.RightHandSlot - (Inventory != null && !Inventory.IsLeftHanded ? 1 : 0);

        /// <summary>Dropped on the head (ItemFitsSlot): a single thing that can be eaten is. True when the drop is over;
        /// too full, it stays on the pointer.</summary>
        internal bool EatFromPointer()
        {
            UWObject food = Inventory?.CursorItem;

            if (food == null || !UWFoodUw2.IsEatenFromHead(food.ID) || food.IsStack)
                return false;

            int left = UWFoodUw2.LeftoverOf(food.ID);
            UWGameSession session = Scene.Session;
            UWEating.OutcomeEnum outcome = session.CarriedUseUw2.Eat(session.Ports.Use, food);

            if (outcome == UWEating.OutcomeEnum.Eaten)
            {
                Inventory.ReleaseCursorItem();

                if (left > 0)
                    PutOnPointer(left);
            }

            return outcome != UWEating.OutcomeEnum.NotFood;
        }

        private void PutOnPointer(int id)
        {
            UWObject item = _screen.Data.GameData.ObjectFactory.CreatePictured(id);

            UWObjectAppearance.Apply(item, _screen.Data.GameData.Textures, null);
            Inventory.PickUpToCursor(item);
        }

        /// <summary>
        /// PUTTING THE OBJECT ON THE POINTER DOWN OR THROWING IT (ReturnObject): the session's hand (UWSessionHand.DropOrThrow,
        /// one path for both games) from the pointer's place in the missile window. The place is the caller's: the modern
        /// scheme's captured system mouse stands in the middle of the screen, and every drop would be a throw from the
        /// centre. The press is the drop's. False with nothing on the pointer.
        /// </summary>
        internal bool TryDropHeld(Vector2 pointer)
        {
            if (Inventory == null || Inventory.CursorItem == null || Scene.Uw2.WorldView == null)
                return false;

            Scene.Uw2.Waiting.TakeDropPress();
            _screen.Viewport.PointerInMissileWindow(pointer, out int x, out int y);
            Scene.Session.Hand.DropOrThrow(x, y);

            return true;
        }
    }
}
