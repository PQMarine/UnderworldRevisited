using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// Original controls, backpack/equipment slots: click+hold (left OR right, both
    /// equivalent) on an occupied backpack slot or an equipped piece starts a
    /// drag as soon as the mouse has moved a little afterwards (see DragState.Pending/
    /// ClickMoveThreshold - before this threshold nothing has happened yet, the item is
    /// still in its place). Only when the threshold is exceeded does the item vanish
    /// IMMEDIATELY from its source slot and move into UWInventoryModel.CursorItem (not just
    /// hidden visually: it also has no weight while being dragged, as in the
    /// original). Releasing over the matching paperdoll body area or a
    /// backpack slot places it there.
    ///
    /// If the target is already occupied, the items are swapped instead of ending the drag - the item
    /// that was there then hangs on the pointer and the drag continues seamlessly (as in the original).
    ///
    /// An invalid drop (wrong armour type, or no recognised target at all) does NOT cancel the
    /// drag - the item keeps "sticking" to the pointer (only the held button is
    /// released, see DragState.StickyDrag) until a later click hits a valid target - the right button
    /// anywhere, the left button only over the UI: in the view window the left button walks and
    /// never throws the item, as in the original.
    ///
    /// If the button is released BEFORE the movement threshold was exceeded, it counts
    /// as a simple click instead of a drag - each button with its own meaning: right click =
    /// look (the item name is printed, like a world look target). Left click = open a
    /// container, read, use the item immediately, or start "use" mode (the cursor carries the
    /// item to apply it to a target), see ReleasePending and UWClassicPanelClick.
    ///
    /// World pickup (original): right-click drag on a pickable object directly in the
    /// 3D world (not backpack/paperdoll) works the same way - only with the right mouse button,
    /// since the left one controls movement there (see UWPlayerInput.BuildOriginalCoreCommand).
    /// A simple right click (no drag) on such an object only shows its name,
    /// just like with a backpack item - the actual pickup only happens on an
    /// actual drag. Modern pickup (instant via right click, no drag) is
    /// UWModernWorldInput's.
    ///
    /// Drop/throw (original): releasing (or a sticky right click) in the 3D view window itself
    /// is also a valid target, see UWClassicDrop.TryDropOrThrowInWorld and UWPlayerThrow - the
    /// lower third of the window drops in front of the player, above it the item is thrown as a
    /// projectile.
    ///
    /// Manual hit testing (RectTransformUtility) instead of Unity UI events, same convention
    /// as the rest of the project (see UWPointerZones, UWModernBags) - there is
    /// deliberately no EventSystem in the scene.
    ///
    /// The drag's state is one DragState and the press's
    /// source one UWDragSource (engine-free, it takes, returns and consumes); the conversation's
    /// trade areas are UWClassicTradeDrag, the use mode UWClassicUseMode, where the thing lands UWClassicDrop, the look and the use of a click that did
    /// not become a drag UWClassicPanelClick, the pointer picture and the hiding of the system pointer
    /// UWDragIcon, the count prompt UWCountPrompt. This class keeps the press and the
    /// drag.
    /// </summary>
    public class UWItemDrag : UWSceneBehaviour
    {
        private const float ClickMoveThreshold = UWWorldPointer.DragThreshold;

        /// <summary>
        /// THE STATE OF THE CLASSIC DRAG: one value for pending, dragging and held, beside the count prompt's and the
        /// model's flags.
        /// </summary>
        public enum DragState
        {
            /// <summary>Nothing pressed, nothing on the pointer.</summary>
            Idle,

            /// <summary>Button pressed, source already determined, but the movement threshold has not
            /// yet been exceeded - the actual drag (removal from the inventory, see BeginActualDrag)
            /// has not started yet.</summary>
            Pending,

            /// <summary>"Move how many?" (UWCountPrompt) - the rest of the drag flow does not run.</summary>
            CountPrompt,

            /// <summary>The thing on the pointer with the button that took it still held.</summary>
            HeldDrag,

            /// <summary>The thing "sticks" to the pointer: an invalid drop, a swap, a count taken or a
            /// thing handed over released the button - every further click tries again to place it.</summary>
            StickyDrag,

            /// <summary>A thing in use hangs on the pointer as its icon (UWClassicUseMode) - the thing
            /// UWPlayerUseOn holds on the classic pointer, which UWWorldInputGameUw1 reads too.</summary>
            UseMode
        }

        private UWInventory _inventory;
        private UWControlScheme _controlScheme;
        private UWGameUI _gameUi;
        private UWControls _controls;
        private DataImport _uwData;

        /// <summary>The thing's icon on the pointer and the hiding of the system pointer for it.</summary>
        private UWDragIcon _dragIcon;

        /// <summary>The conversation's trade areas as sources and places of the drag.</summary>
        private UWClassicTradeDrag _trade;

        /// <summary>The use mode: a thing in use hangs on the pointer until its target is clicked.</summary>
        private UWClassicUseMode _useMode;

        /// <summary>Where the thing on the pointer lands (UWClassicDrop).</summary>
        private UWClassicDrop _drop;

        /// <summary>The click on a carried thing that did not become a drag (UWClassicPanelClick).</summary>
        private UWClassicPanelClick _click;

        /// <summary>The drag's own state - Idle, Pending, CountPrompt, HeldDrag or StickyDrag; the use
        /// mode is the model's (see State).</summary>
        private DragState _state;

        private Vector2 _pendingStartPos;

        /// <summary>The button of the press - its release ends the pending click and the held drag.</summary>
        private bool _usingRightButton;

        /// <summary>Source slot of the item currently dragged/targeted - during Pending used for the
        /// "look"/click feedback (the item is still there), during the drag only
        /// for the case of a final cancel (see CancelDrag/
        /// UWInventoryModel.ReturnCursorItem). After a swap (see EndDragAfterPlacement) the
        /// origin of the NEW cursor item is unknown and the source is None - a
        /// cancel then falls back to the first free backpack slot.</summary>
        private UWDragSource _source;

        /// <summary>The pending click carries the USE - decided once on the press by IsUseClick;
        /// everything that reacts to a use click asks this, never the button.</summary>
        private bool _pendingIsUseClick;

        /// <summary>The state of the drag: the count prompt, then the use mode (the model's), then the
        /// drag's own - in the order Update asks them.</summary>
        public DragState State
        {
            get
            {
                if (_state != DragState.CountPrompt && UWPlayerUseOn.Of(Scene.Session).IsOnPointer)
                    return DragState.UseMode;

                return _state;
            }
        }

        /// <summary>For UWPlayerInput: during an original-style drag, crossing
        /// the 3D view window must not also count as cursor movement.</summary>
        public bool IsDragging
        {
            get { return _state == DragState.HeldDrag || _state == DragState.StickyDrag; }
        }

        /// <summary>The drag with the button still held - only then does the left button belong to
        /// the drag. Once the item merely sticks to the pointer, the left button walks again, as in the
        /// original.</summary>
        public bool IsHeldDrag
        {
            get { return _state == DragState.HeldDrag; }
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.CountPrompt, () => IsAskingCount);
        }

        private void Awake()
        {
            _inventory = GetComponent<UWInventory>();

            if (_inventory == null)
                _inventory = gameObject.AddComponent<UWInventory>();

            _controlScheme = GetComponentInParent<UWControlScheme>();
            _gameUi = GetComponent<UWGameUI>();
            _trade = new UWClassicTradeDrag(this);
            _drop = new UWClassicDrop(_inventory, _gameUi, _controlScheme, _trade);
            _click = new UWClassicPanelClick(this, _inventory, _gameUi, _trade);
        }

        private void Start()
        {
            if (_controlScheme != null)
                _controls = _controlScheme.Controls;

            _uwData = Scene.Data;

            _dragIcon = new UWDragIcon(_gameUi);
            _useMode = new UWClassicUseMode(_click, _gameUi, _controlScheme, _dragIcon,
                () => IsAskingCount);

            // Changing the object number along with the image lives here; the inventory only reports that
            // a light source has burned out.
            if (_inventory != null)
                _inventory.Model.LightBurnedOut += OnLightBurnedOut;
        }

        private void OnDestroy()
        {
            if (_inventory != null)
                _inventory.Model.LightBurnedOut -= OnLightBurnedOut;

            // The drag canvas lives at the root (UWDragIcon) and goes with this component.
            if (_dragIcon != null)
                _dragIcon.Destroy();
        }

        /// <summary>A burning light source is used up: it turns back into its
        /// unlit counterpart.</summary>
        private void OnLightBurnedOut(UWObject item)
        {
            UWObjectMechanics.Extinguish(item, _uwData != null ? _uwData.GameData.Textures : null);
        }

        private void Update()
        {
            if (_controls == null && _controlScheme != null)
                _controls = _controlScheme.Controls;

            if (_controls == null || _gameUi == null)
                return;

            // During the quantity prompt the rest of the drag flow does not run - otherwise
            // the click used to answer would immediately start the next drag. FIRST: the
            // session's question holds the input (UWControlScheme.IsInputHeld) the checks below read.
            if (UpdateCountPrompt() || UpdateTradeCount())
                return;

            // The open map is modal - no drag starts behind it.
            if (_gameUi.Map.IsMapVisible)
                return;

            // Nor during a cutscene, as look, movement and
            // interaction check the same switch. IN A CONVERSATION, however,
            // the inventory stays usable, as in the original (see
            // UWControlScheme.IsInventoryInputBlocked).
            if (_controlScheme != null && _controlScheme.IsInventoryInputBlocked)
                return;

            // While a projectile spell is waiting for its target, the inventory is silent: in the original
            // neither the left nor the right button does anything there.
            // WALKING is unaffected by this, that lives in UWPlayerMovement.
            //
            // A TARGET SPELL, however, can be discharged here - and if it misses, the
            // click then does what it would otherwise do (see
            // UWClassicPanelClick.TryResolveTargetSpell).
            //
            // ONLY IN THE CLASSIC SCHEME: its inventory is not on screen in the modern one, so its
            // slots must not be hit - a wand's Name Enchantment would go onto an invisible backpack slot
            // under the modern bags and be gone. The modern bags take it.
            bool classicScheme = Scene.UiScheme.Policy.InventoryOnFrame;

            if (classicScheme && UWPendingSpell.Of(Scene.Session).IsTargeting
                && !_click.TryResolveTargetSpell(_controls))
                return;

            // While a long text is paging, everything here is silent: the click used
            // to turn the page must not start a drag. The per-frame check is
            // needed because the order of the Update calls is not fixed - on a click on
            // the LAST page, the paging would otherwise already be done before we get here.
            if (Scene.Scroll.HoldsInput)
                return;

            // While a conversation's text waits ([MORE], a hold) the pack takes no click either (UWConversationScreen.
            // IsTextWaiting), as in the original.
            if (Scene.Conversation != null && Scene.Conversation.IsTextWaiting)
                return;

            if (!Scene.UiScheme.Policy.InventoryOnFrame)
            {
                if (IsDragging)
                    CancelDrag();
                else if (_state == DragState.Pending)
                    _state = DragState.Idle; // Item was never removed - just forget it.

                // The scheme without the inventory on the frame has no classic pointer for the thing.
                if (_useMode.IsActive)
                    UWPlayerUseOn.Of(Scene.Session).Cancel();

                return;
            }

            switch (State)
            {
                case DragState.UseMode:
                    // A click on no thing ends the mode and does what it otherwise does, as a lost target spell's.
                    if (_useMode.Update(_controls))
                        UpdateIdle();

                    return;

                case DragState.Pending:
                    UpdatePending();
                    return;

                case DragState.Idle:
                    UpdateIdle();
                    return;

                default:
                    UpdateDrag();
                    return;
            }
        }

        /// <summary>Nothing pressed: a thing on the pointer becomes a sticky drag, a press starts a
        /// pending click.</summary>
        private void UpdateIdle()
        {
            // If something hangs on the pointer without a drag running, it becomes a sticky drag: this is how
            // an item that a conversation partner hands over (take_from_npc, as in the
            // original) gets to its place - and likewise whatever a cancelled drag with a full
            // backpack left on the pointer. Otherwise it would be stuck there invisibly.
            if (_inventory.Model.CursorItem != null)
            {
                BeginActualDrag();
                LetGoOfButton();
                return;
            }

            if (Input.Mouse.LeftPressed)
                TryStartPending(false);
            else if (Input.Mouse.PressedFree(_controls.Player.Interact) && !Scene.JumpTakesRightClick)
                TryStartPending(true);
        }

        /// <summary>The thing on the pointer, held or sticking.</summary>
        private void UpdateDrag()
        {
            Vector2 mousePos = PointerPosition();
            _dragIcon.MoveTo(mousePos);

            if (_state == DragState.HeldDrag)
            {
                // Held: the button that started the drag must be released.
                InputAction buttonAction = _usingRightButton ? _controls.Player.Interact : _controls.Player.CursorDrag;

                if (buttonAction.WasReleasedThisFrame())
                    EndHeldDrag(mousePos);
            }
            else
            {
                // "Sticks" to the pointer (an invalid drop does not cancel the drag, see
                // EndHeldDrag) - every further click tries again to place it, without having to
                // hold the button again: the right button anywhere, the left button only over the
                // UI - in the view window the left button stays cursor movement and never throws
                // the item, as in the original. In a conversation the parchment covers the view, so all is UI.
                bool overUi = !_gameUi.ClassicScreen.IsScreenPositionInGameArea(mousePos)
                    || (_controlScheme != null && _controlScheme.IsConversationOpen);

                if (Input.Mouse.PressedFree(_controls.Player.Interact)
                    || (overUi && Input.Mouse.LeftPressed))
                {
                    if (_drop.TryPlaceAt(mousePos))
                        EndDragAfterPlacement();
                }
            }
        }

        /// <summary>The button that took the thing is let go: a held drag goes on sticking.</summary>
        private void LetGoOfButton()
        {
            if (_state == DragState.HeldDrag)
                _state = DragState.StickyDrag;
        }

        /// <summary>
        /// WHICH BUTTON CARRIES THE USE OVER THE UI - the one place that decides it. The left
        /// button always; the right one in the use mode, where over the UI it replaces the look,
        /// as in the original - but not in a conversation, where the function
        /// stays the usual one even with the mode lit. Opening and
        /// closing a container, the scroll arrows, starting use mode on a key or the pole, the
        /// combat toggle on the weapon hand: all of them ask _pendingIsUseClick.
        /// </summary>
        private bool IsUseClick(bool rightButton)
        {
            return UWClickRules.IsUseClick(rightButton, Scene.Controller.Command, _trade.IsConversationOpen);
        }

        /// <summary>Checks whether there is a pickable item under the mouse at all, and remembers
        /// its source - the actual drag only begins in UpdatePending, once the
        /// movement threshold is exceeded.</summary>
        private void TryStartPending(bool rightButton)
        {
            Vector2 mousePos = PointerPosition();

            // Always reset the source before exactly one (if any is hit at all) is set anew.
            _source = UWDragSource.None;

            // Decided FIRST, before any of the sources below - the trade area asks it on the
            // release as well (a left click there must mark, not look).
            _pendingIsUseClick = IsUseClick(rightButton);

            // The trade areas of the conversation, if one is running - a cross, a look or the
            // partner's slot waits for the release like any other click here.
            bool handledByTrade = _trade.TryPress(rightButton, mousePos, out UWDragSource tradeSource);

            if (handledByTrade && tradeSource.Kind != UWDragSource.KindEnum.TradeClick)
                return;

            if (handledByTrade || tradeSource.IsTrade)
            {
                BeginPending(tradeSource, rightButton, mousePos);
                return;
            }

            // The classic panel: the container icon, the scroll arrows, the open container, the
            // backpack, the paperdoll (UWClassicPanelClick.SourceAt).
            UWDragSource hit = _click.SourceAt(mousePos, _pendingIsUseClick);

            if (hit.Kind != UWDragSource.KindEnum.None)
                BeginPending(hit, rightButton, mousePos);
        }

        /// <summary>The press found its source: it waits for the release or the movement threshold.</summary>
        private void BeginPending(UWDragSource source, bool rightButton, Vector2 mousePos)
        {
            _source = source;
            _usingRightButton = rightButton;
            _pendingStartPos = mousePos;
            _state = DragState.Pending;
        }

        private void UpdatePending()
        {
            InputAction buttonAction = _usingRightButton ? _controls.Player.Interact : _controls.Player.CursorDrag;

            if (buttonAction.WasReleasedThisFrame())
            {
                // The left click that cuts a look text short in a conversation is used up - no
                // answer, no cross, no slot, as in the original.
                if (!_usingRightButton && _trade.ConsumesLeftClick)
                {
                    _state = DragState.Idle;
                    return;
                }

                ReleasePending();
                return;
            }

            Vector2 mousePos = PointerPosition();

            if (!UWDragDistance.Crossed(_pendingStartPos, mousePos, Scene.IsModernScheme))
                return; // Button still held, but no significant movement yet.

            _state = DragState.Idle;

            // No dragging possible from the container icon or the scroll arrows (no item
            // behind them).
            if (!_source.HoldsThing)
                return;

            // An item from an open container behaves like any other source when dragged
            // (backpack/equipment/world) - removed immediately and attached to the pointer,
            // no exception (confirmed by user). In a conversation a container stays where it is
            // (UWClassicTradeDrag.RefusesContainer).
            if (_trade.RefusesContainer(PeekPendingItem(), _source))
                return;

            // A stack is not picked up immediately: the original first asks how many
            // to take.
            int stackCount = GetPendingStackCount();

            if (stackCount > 1)
            {
                BeginCountPrompt(stackCount);
                return;
            }

            TakeFromSource(1);
        }

        /// <summary>
        /// Button released before the movement threshold was exceeded: simple
        /// click instead of a drag. The item was never removed, so only the look reaction
        /// (right, ALWAYS - "right click executes the
        /// look command", no exception for usable items) or, on the left, either
        /// the combat mode toggle on the active combat hand, opening a
        /// container item, closing it via its icon, OR - on a
        /// usable inventory item (see UWItemTargetRules.Classify) - the
        /// start of use mode (left click starts it, not
        /// right click). Only for
        /// inventory sources (backpack/container/equipment), not for world objects.
        /// </summary>
        private void ReleasePending()
        {
            _state = DragState.Idle;

            if (_source.Kind == UWDragSource.KindEnum.TradeClick)
            {
                _source.Click();
            }
            // A click on a bought good marks it as any other of the partner's; only a drag takes it (UseTradeSlot, uw1
            // conv/BARTER.C:341).
            else if (_source.Kind == UWDragSource.KindEnum.NpcTrade)
            {
                _trade.Trade?.ToggleNpcSelected(_source.Index);
            }
            else if (_source.Kind == UWDragSource.KindEnum.ScrollArrow)
            {
                _inventory.Model.ScrollContainer(_source.Index);
            }
            else if (_source.Kind == UWDragSource.KindEnum.ContainerIcon)
            {
                _inventory.Model.CloseContainer();
            }
            // A click that does not carry the use is the look (see IsUseClick: the right
            // button outside the use mode); a use click takes the path below.
            else if (!_pendingIsUseClick)
            {
                // Original: an EMPTY weapon hand also starts
                // combat mode on right click, unarmed. If a weapon is in it, however,
                // the right click looks at it - then combat mode only works via left click.
                if (!_click.TryToggleCombatFromEmptyHand(_source))
                    _click.Look(GetPendingSlotItem());
            }
            else
            {
                _click.Use(_source, GetPendingSlotItem());
            }
        }

        /// <summary>How many pieces lie at the drag source. 1 if it is not a stack.</summary>
        private int GetPendingStackCount()
        {
            UWObject pending = PeekPendingItem();

            return pending != null ? pending.PieceCount : 1;
        }

        /// <summary>The world thing's picture while the source is the world - null once it is gone.</summary>
        private UWEntityInfo WorldEntity()
        {
            return _source.Kind == UWDragSource.KindEnum.World ? _source.Entity as UWEntityInfo : null;
        }

        private UWObject PeekPendingItem()
        {
            // A stack ON THE GROUND is also queried before it goes to the pointer - the
            // original asks for the quantity there just as in the inventory.
            // Without this branch the world source would stay unknown, the quantity
            // therefore at one, and the whole stack silently come along.
            UWEntityInfo entity = WorldEntity();

            if (entity != null)
                return entity.ObjectData;

            return GetPendingSlotItem();
        }

        /// <summary>
        /// Attaches the requested number of pieces to the pointer. If it is less than the whole
        /// stack, the rest stays behind - the object is split for that.
        /// </summary>
        private void TakeFromSource(int count)
        {
            int total = GetPendingStackCount();
            UWEntityInfo entity = WorldEntity();

            // FROM THE WORLD the prompt's answer goes to the session's hand (UWSessionHand.AnswerCount), which asks: the weight of the chosen count ("That is too heavy for you to
            // pick up."; for a stack the chosen quantity counts, as the original's AskHowMany cuts the
            // stack before EncumCheck), the theft, the moonstone and the removal.
            if (entity != null)
            {
                OnWorldTake(Scene.Session.Hand.AnswerCount(count));
                return;
            }

            // From either side of the trade the weight counts, with the trade's own sentence.
            if (_source.IsTrade)
            {
                if (Scene.Conversation != null && Scene.Conversation.TakeFromTrade(_source, count, _inventory.Model))
                    BeginActualDrag();
                else
                    CancelDrag();

                return;
            }

            // Part of a stack is only counted off, the stack stays where it is.
            if (count < total && _source.TakePart(_inventory.Model, null, count))
            {
                BeginActualDrag();
                return;
            }

            _source.TakeWhole(_inventory.Model, null);
            BeginActualDrag();
        }

        /// <summary>The classic "Move how many?" prompt (UWCountPrompt on UWCountInput).</summary>
        private UWCountPrompt _countPrompt;

        private UWCountPrompt CountPrompt()
        {
            if (_countPrompt == null)
                _countPrompt = new UWCountPrompt(Scene);

            return _countPrompt;
        }

        /// <summary>The classic "Move how many?" prompt is running (the gamepad's pointer and letter
        /// grid stand aside, UWGamepadPointer, UWInputLayers.TypesText).</summary>
        public bool IsAskingCount => _state == DragState.CountPrompt || (_tradeCount != null && _tradeCount.IsAsking);

        /// <summary>"Move how many?" of the modern trade: its line stands in place of the conversation's answers.</summary>
        private UWCountPrompt _tradeCount;

        /// <summary>The modern trade asks how many of a stack (IUWModernInventory.AskTradeCount); a cancel answers nothing.
        /// False when nothing was asked.</summary>
        public bool AskTradeCount(UWObject item, System.Action<int> taken)
        {
            if (item == null || !item.IsStack || Scene.Conversation == null)
                return false;

            if (_tradeCount == null)
                _tradeCount = new UWCountPrompt(Scene);

            return _tradeCount.Begin(item.StackCount, count =>
            {
                if (count > 0)
                    taken(count);
            });
        }

        /// <summary>A frame of the modern trade's count, true while it has the input.</summary>
        private bool UpdateTradeCount()
        {
            if (_tradeCount == null || !_tradeCount.IsAsking)
                return false;

            if (_tradeCount.Update() != UWCountPrompt.Outcome.Running)
                Input.Pointer.IsShown = true;

            return true;
        }

        /// <summary>The first game's hand port asks for a stack's count (UWHandPortUw1.AskCount): the prompt opens for the
        /// world drag just begun; false otherwise, the stack is then taken whole.</summary>
        public bool BeginWorldCount(int maximum)
        {
            if (_state != DragState.Idle || WorldEntity() == null)
                return false;

            return BeginCountPrompt(maximum);
        }

        /// <summary>What the session's hand did with the world drag: taken onto the pointer, the drag goes on; refused (its
        /// line said), the drag ends; asked, the prompt runs.</summary>
        private void OnWorldTake(UWTakeOutcome outcome)
        {
            if (outcome == UWTakeOutcome.Taken && _inventory.Model.CursorItem != null)
                BeginActualDrag();
            else if (outcome != UWTakeOutcome.Asked)
                CancelDrag();
        }

        /// <summary>The session's count asked (UWSessionPrompt.AskCount through the prompt); false when a question stands.</summary>
        private bool BeginCountPrompt(int maximum)
        {
            if (!CountPrompt().Begin(maximum))
                return false;

            _state = DragState.CountPrompt;

            return true;
        }

        /// <summary>Keyboard, mouse and pad during the prompt (UWCountPrompt). Returns true while the
        /// prompt is running - then the rest of the drag flow must not run - and in the frame it
        /// ended: the count taken goes onto the pointer, a cancel forgets the source.</summary>
        private bool UpdateCountPrompt()
        {
            if (_state != DragState.CountPrompt)
                return false;

            switch (_countPrompt.Update())
            {
                case UWCountPrompt.Outcome.Taken:
                    // The item sticks to the pointer afterwards, it no longer depends on a held
                    // button (see UWCountPrompt.End).
                    _state = DragState.Idle;
                    TakeFromSource(_countPrompt.TakenCount);
                    LetGoOfButton();
                    break;

                case UWCountPrompt.Outcome.Cancelled:
                    _state = DragState.Idle;

                    // The hand's question is answered with nothing (UWSessionHand.AnswerCount).
                    if (WorldEntity() != null)
                        Scene.Session.Hand.AnswerCount(0);

                    _source = UWDragSource.None;
                    break;
            }

            return true;
        }

        private void BeginActualDrag()
        {
            _state = DragState.HeldDrag;
            _dragIcon.Hold(_inventory.Model.CursorItem);
        }

        /// <summary>The held button is let go: the thing lands where the pointer is (UWClassicDrop),
        /// or it sticks.</summary>
        private void EndHeldDrag(Vector2 mousePos)
        {
            if (_drop.TryPlaceAt(mousePos))
            {
                EndDragAfterPlacement();
                return;
            }

            // An invalid drop does NOT cancel the drag (confirmed in the original) - the item
            // keeps "sticking" to the pointer until a later click (see Update()) hits a
            // valid target. Only the held button is released.
            LetGoOfButton();
        }

        /// <summary>After a successful placement: if the target slot was occupied, the item
        /// previously there now hangs in CursorItem - the drag continues seamlessly with it (sticky,
        /// as with an invalid drop) instead of ending. If the target slot was empty, the drag ends
        /// normally.</summary>
        private void EndDragAfterPlacement()
        {
            if (_inventory.Model.CursorItem == null)
            {
                CancelDrag();
                return;
            }

            _source = UWDragSource.None;
            LetGoOfButton();
            _dragIcon.Change(_inventory.Model.CursorItem);
        }

        /// <summary>The item at the currently remembered click source (backpack/equipment/
        /// open container/trade), still in its source slot - null for a world source (which
        /// already has its own description directly on UWEntityInfo, see
        /// UWClassicPanelClick.Look).</summary>
        private UWObject GetPendingSlotItem()
        {
            return _source.Peek(_inventory.Model, _trade.Trade);
        }

        /// <summary>For the modern bags (UWModernBags): the thing on the pointer dropped on the
        /// paperdoll's head - eaten by the same rule as the classic drop (UWClassicDrop.TryEatOnHead);
        /// false when it is nothing to eat (a helmet goes onto the head then).</summary>
        public bool TryConsumeCursorItemOnHead()
        {
            return _drop.TryEatOnHead();
        }

        // ------------------------------------------------- For the carried use

        /// <summary>The overview map of the current level, full screen.</summary>
        public void OpenMap()
        {
            _click.OpenMap();
        }

        /// <summary>A piece is used up out of the slot the classic click hit (UWUsedFrom.ClickedSlot).</summary>
        public void UseUpClicked(UWObject item)
        {
            _source.Consume(_inventory.Model, item);
        }

        /// <summary>The classic pointer becomes the thing in use (UWPlayerUseOn through UWUsePortUw1).</summary>
        public void HoldUseIcon(UWObject item)
        {
            if (_useMode != null)
                _useMode.Hold(item);
        }

        /// <summary>The thing in use leaves the classic pointer.</summary>
        public void ReleaseUseIcon()
        {
            if (_useMode != null)
                _useMode.Release();
        }

        /// <summary>
        /// For UWClassicWorldGesture (right-click drag on a pickable thing in the 3D view): the
        /// thing goes onto the pointer through the session's hand (UWSessionHand.Take)
        /// - a stack asks for the count first (BeginWorldCount), the reach, the carrying
        /// capacity and the theft are the hand's. False when the inventory
        /// is busy (dragging, a pending click, the count prompt, use mode, something on the pointer)
        /// or takes no input - then the release falls through to UWWorldUse.TalkOrUse.
        /// </summary>
        public bool TryBeginWorldDrag(UWEntityInfo target)
        {
            if (target == null || WorldDragRefusal() != null)
                return false;

            _source = UWDragSource.World(target);
            _pendingIsUseClick = false;
            _usingRightButton = true;
            _pendingStartPos = PointerPosition();

            OnWorldTake(Scene.Session.Hand.Take(target.ObjectData, UWSessionHand.AskCount, UWTakeDestination.Pointer));

            return true;
        }

        /// <summary>The thing left the pointer without a click (the dying player's falls, UWSessionHand.DropPointerThing; the
        /// smoke run's goes into the pack): a drag left with nothing on the pointer ends, as after a placement
        /// (EndDragAfterPlacement). Otherwise its picture would stay and no other drag could begin.</summary>
        public void EndEmptyDrag()
        {
            if (IsDragging && _inventory != null && _inventory.Model.CursorItem == null)
                CancelDrag();
        }

        /// <summary>Why a drag from the world would be refused now, null when it would not (TryBeginWorldDrag; the smoke run
        /// names it when its count step fails).</summary>
        public string WorldDragRefusal()
        {
            if (_inventory == null || _gameUi == null)
                return "no inventory or interface";

            if (State != DragState.Idle)
                return "a drag in state " + State;

            if (_inventory.Model.CursorItem != null)
                return "something on the pointer";

            if (_gameUi.Map.IsMapVisible)
                return "the map is open";

            if (_controlScheme != null && _controlScheme.IsInventoryInputBlocked)
                return "the inventory input is blocked";

            if (!Scene.UiScheme.Policy.WorldDragPicksUp)
                return "the scheme does not pick up by a drag";

            return null;
        }

        /// <summary>For UWClassicWorldGesture (use mode, right click in the view window): the held item onto
        /// what is under the pointer; use mode ends either way, as before.</summary>
        public void ApplyUseModeItemInWorld(Vector2 screenPos)
        {
            if (!UWPlayerUseOn.Of(Scene.Session).IsOnPointer || IsAskingCount || UWPendingSpell.Of(Scene.Session).IsTargeting)
                return;

            UWPlayerUseOn.Of(Scene.Session).ApplyAt(screenPos);
        }

        /// <summary>The icon ends the frame on the pointer the frame is drawn with (UWDragIcon.Follow).</summary>
        private void LateUpdate()
        {
            if (_dragIcon != null)
                _dragIcon.Follow();
        }

        /// <summary>The position the pointer is drawn at (UWPointer.Position).</summary>
        private Vector2 PointerPosition()
        {
            return Input.Pointer.Position;
        }

        private void CancelDrag()
        {
            // With a still held CursorItem, falls back to the known source slot
            // (or the first free backpack slot if the origin is unknown -
            // after a swap, see EndDragAfterPlacement, for an item dragged from the world,
            // or for an item dragged from a container - all three deliberately fall back
            // only into the backpack instead of their old place) - a no-op if the item
            // was already placed successfully (CursorItem is then already null).
            // Dragged from the trade area: back there, as long as the slot is still free
            // (UWDragSource.Return).
            _source.Return(_inventory.Model, _source.IsTrade ? _trade.Trade : null);

            _state = DragState.Idle;
            _source = UWDragSource.None;
            _dragIcon.Release();
        }
    }
}
