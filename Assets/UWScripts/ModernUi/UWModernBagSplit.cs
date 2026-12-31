using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;
using Window = UnderworldRevisited.ModernUi.UWModernBagPages.Window;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// SPLITTING A STACK in the modern bags: Shift and the left button
    /// on a stack - in a bag window, the backpack or a paperdoll slot - open a small leather box above
    /// it, as WoW does, instead of the original's "Move how many?" in the message scroll:
    ///
    ///   - it starts at 1; digits type a number (the first one replaces the 1, more than the stack
    ///     becomes the stack), Backspace takes one back; - and + (the buttons, the arrow keys up and
    ///     down, the mouse wheel over the box) count one down and up;
    ///   - Enter or OK takes that many onto the pointer (UWInventoryModel.TakeFromStack: the rest
    ///     stays in its slot); all of them is the same as a plain click. Escape, the right button or
    ///     a click beside the box cancel;
    ///   - while it is open the keys belong to it (UWInputLayers.HoldsLetters), as while typing a
    ///     name - the action bar's 1 to 0 among them;
    ///   - what was taken goes back onto its stack when the bags put the pointer's thing back
    ///     (UWModernBagDrag.ReturnCursorItem), else wherever there is room.
    /// </summary>
    internal sealed class UWModernBagSplit
    {
        public UWModernBagSplit(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        private UWInput Input => _bags.Scene.Input;

        /// <summary>The box in original pixels: the leather frame, - and + as round buttons, the
        /// number between them, OK at the right.</summary>
        private const int SplitWidth = 70;

        private const int SplitHeight = 19;

        private const int SplitButton = 9;

        private const int SplitMinusX = 5;

        private const int SplitBoxX = 16;

        private const int SplitBoxWidth = 26;

        private const int SplitPlusX = 44;

        private const int SplitOkX = 55;

        private const int SplitOkWidth = 12;

        private const int SplitRow = 5;

        // The count of a stack and its cap are UWObject.PieceCount and
        // UWObject.MaxStackCount (the port's deliberate "stacks stop at 511").

        /// <summary>The digits typed, by the key's place (UWTextEntry.Digits). No more than the
        /// stack holds (UWCountInput clamps while typing here).</summary>
        private UWTextEntry _splitDigits;

        private UWTextEntry SplitDigits()
        {
            if (_splitDigits == null)
                _splitDigits = UWTextEntry.Digits(digit => _splitInput.TypeDigit(digit - '0'));

            return _splitDigits;
        }

        /// <summary>The stack being split; null while no box is open.</summary>
        private UWObject _splitItem;

        /// <summary>Where it lies: a window's slot, or (window null) a paperdoll slot.</summary>
        private Window _splitWindow;

        private int _splitSlot = -1;

        private UWArmorItemMap.BodySlot _splitEquip;

        /// <summary>The screen spot the box sits above (a paperdoll slot: where the click was).</summary>
        private Rect _splitAnchor;

        /// <summary>The count typed or stepped (UWCountInput with the box's policy: clamps at the ends and while
        /// typing, a digit after a step replaces, Enter on 0 lets the box go).</summary>
        private readonly UWCountInput _splitInput = new UWCountInput(UWCountInput.ModernSplitBox);

        /// <summary>The frame the box closed: its keys and its click are still its own then.</summary>
        private int _splitClosedFrame = -1;

        private Rect _splitRect;

        private Rect _splitMinusRect;

        private Rect _splitPlusRect;

        private Rect _splitOkRect;

        private RectTransform _splitRoot;

        private RawImage _splitBack;

        private readonly UWVersionedTexture _splitBackArt = new UWVersionedTexture();

        private Image _splitBox;

        private Text _splitNumber;

        private RawImage _splitMinus;

        private RawImage _splitPlus;

        private Text _splitMinusText;

        private Text _splitPlusText;

        private Text _splitOk;

        /// <summary>A box is open (it runs instead of the bags' own clicks).</summary>
        internal bool IsOpen => _splitItem != null;

        /// <summary>Whether the split box has the keys (UWInputLayers.HoldsLetters) - also in the frame
        /// it closed, so its Escape or Enter does nothing more (UWModernBags.IsSplitting).</summary>
        internal bool HasInput => _splitItem != null || _splitClosedFrame == Time.frameCount;

        /// <summary>Where the open box lies on the screen, empty while none is open.</summary>
        internal Rect ScreenRect => _splitRect;

        /// <summary>Shift and the left button on a thing (or the context menu's Split, force): a stack
        /// opens the box (true), anything else is taken as by a click.</summary>
        internal bool TryBegin(UWObject item, Window window, int slot, UWArmorItemMap.BodySlot equip, Rect anchor,
            bool force = false)
        {
            if ((!force && !Input.IsShiftHeld) || item == null || item.PieceCount < 2)
                return false;

            _splitItem = item;
            _splitWindow = window;
            _splitSlot = slot;
            _splitEquip = equip;
            _splitAnchor = anchor;
            _splitInput.Begin(item.PieceCount);
            SplitDigits().Begin();
            _bags.Clicks.EndPress();

            // The keys are the box's from now on, not only from the next frame.
            Input.SetTextEntryActive(true);

            return true;
        }

        /// <summary>
        /// A STACK IN THE WORLD (the world menu's Split): the box at the menu's place; OK takes that many
        /// from the world onto the pointer by the take's own rules (IUWModernWorld.TakeToPointer with a count: reach, weight,
        /// the second game's theft and triggers) - a stack too heavy as a whole can be taken in part.
        /// </summary>
        internal bool TryBeginWorld(UWObject obj, Rect anchor)
        {
            if (obj == null || !TryBegin(obj, null, -1, default, anchor, true))
                return false;

            _splitThing = obj;

            return true;
        }

        /// <summary>The thing in the world the box splits, null for the bags' own.</summary>
        private UWObject _splitThing;

        /// <summary>The thing lying where the box was opened now.</summary>
        private UWObject SplitSource()
        {
            // A thing in the world: as long as it is there (the game's answer).
            if (_splitThing != null)
            {
                IUWModernSession game = Modern.Session;

                return game != null && game.World.IsInWorld(_splitThing) ? _splitThing : null;
            }

            UWInventoryModel inventory = _bags.Inventory;

            if (inventory == null)
                return null;

            if (_splitWindow == null)
                return inventory.GetEquipped(_splitEquip);

            UWModernBagPages pages = _bags.Pages;

            // THE ORIGINAL'S PAGE (Classic Wide, Classic Modular): window 0 stands in for its slots
            // while the bag windows stay shut - inactive, so the check below would find nothing and the
            // box would close in the frame it opened.
            if (_bags.Pages.IsPageShown && _splitWindow == pages.GetWindow(0))
                return pages.GetItem(pages.PageWindow(), _splitSlot);

            return _splitWindow.Root.gameObject.activeSelf ? pages.GetItem(_splitWindow, _splitSlot) : null;
        }

        internal void End()
        {
            if (_splitItem == null)
                return;

            _splitItem = null;
            _splitWindow = null;
            _splitThing = null;
            _splitClosedFrame = Time.frameCount;

            if (_splitInput.IsOpen)
                _splitInput.Cancel();

            SplitDigits().End();
        }

        /// <summary>
        /// THE GAMEPAD ON THE SPLIT BOX: the box lies across, minus left and plus
        /// right - so left and right, not up and down: the d-pad's left and right or the walk stick
        /// pushed sideways step the count, held faster and after two seconds by ten (the repeat is
        /// UWCountInput's, the same as the classic prompt's); A takes that many, B lets the box go.
        /// A and B as they are bound, the d-pad by
        /// its place; the press is the box's, so the pad's pointer does not click with it (UWInputLayers).
        /// True when the box closed.
        /// </summary>
        private bool UpdateSplitPad()
        {
            Gamepad pad = Input.PadDevice;

            if (pad == null)
                return false;

            // A and B as they are bound (PadClick, PadBack: their first binding); the d-pad and the stick by their place.
            if (Input.PadPressed(UWAct.PadClick, 0, "<Gamepad>/buttonSouth"))
            {
                EnterSplit();

                return true;
            }

            if (_bags.Scene.InputLayers.Takes(UWInputLayer.BagSplit, UWBackKey.PadButton))
            {
                End();
                return true;
            }

            float stick = (_bags.Scene.Settings.GamepadSwapSticks ? pad.rightStick : pad.leftStick).ReadValue().x;
            int direction = pad.dpad.right.isPressed ? 1 : pad.dpad.left.isPressed ? -1
                : Mathf.Abs(stick) >= 0.5f ? (stick > 0f ? 1 : -1) : 0;

            _splitInput.HoldDirection(direction, Time.unscaledTime);

            return false;
        }

        /// <summary>Enter or the pad's A: that many onto the pointer; with 0 or nothing typed the box
        /// goes (UWCountInput.Enter with the box's policy).</summary>
        private void EnterSplit()
        {
            if (_splitInput.Enter())
                ConfirmSplit(_splitInput.TakenCount);
            else
                End();
        }

        /// <summary>Keys and clicks while the box is open; called by UWModernBags.Update instead of the bags' own.</summary>
        internal void Update(UWControls controls)
        {
            // The stack moved or changed meanwhile: nothing to split any more.
            if (_splitItem == null || SplitSource() != _splitItem || _splitItem.PieceCount < 2)
            {
                End();
                return;
            }

            // The stack as it is now caps the count (it was read anew for every step and digit).
            _splitInput.Maximum = _splitItem.PieceCount;

            if (UpdateSplitPad())
                return;

            Keyboard keyboard = Input.Keyboard;

            if (keyboard != null)
            {
                if (UWTextEntry.EnterPressed)
                {
                    EnterSplit();
                    return;
                }

                if (_bags.Scene.InputLayers.Takes(UWInputLayer.BagSplit, UWBackKey.Escape))
                {
                    End();
                    return;
                }

                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame)
                    _splitInput.Step(1);
                else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
                    _splitInput.Step(-1);

                if (UWTextEntry.BackspacePressed)
                    _splitInput.Backspace();

                SplitDigits().ReadKeys();
            }

            if (!Input.Pointer.HasMouse || !_bags.Scene.PointerLayers.Reaches(UWPointerLayer.ModernBags))
                return;

            Vector2 pointer = Input.Pointer.Position;
            float wheel = Input.Pointer.Scroll.y;

            if (Mathf.Abs(wheel) > 0.01f && _splitRect.Contains(pointer))
                _splitInput.Step(wheel > 0f ? 1 : -1);

            if (controls.Player.Interact.WasPressedThisFrame())
            {
                End();
                return;
            }

            if (!controls.Player.CursorDrag.WasPressedThisFrame())
                return;

            if (_splitMinusRect.Contains(pointer))
                _splitInput.Step(-1);
            else if (_splitPlusRect.Contains(pointer))
                _splitInput.Step(1);
            else if (_splitOkRect.Contains(pointer))
                ConfirmSplit(_splitInput.Commit(Mathf.Max(1, _splitInput.Value)));
            else if (!_splitRect.Contains(pointer))
                End();
        }

        /// <summary>Takes count onto the pointer; the whole stack as a plain click takes it.</summary>
        private void ConfirmSplit(int count)
        {
            UWObject item = _splitItem;
            Window window = _splitWindow;
            int slot = _splitSlot;
            UWArmorItemMap.BodySlot equip = _splitEquip;
            UWObject obj = _splitThing;
            UWInventoryModel inventory = _bags.Inventory;

            End();

            if (inventory == null || inventory.CursorItem != null)
                return;

            // From the world: the take's rules for that many (the whole as Pick up).
            if (obj != null)
            {
                IUWModernSession game = Modern.Session;

                if (game != null)
                    game.World.TakeToPointer(obj, Mathf.Clamp(count, 1, item.PieceCount));

                _bags.Clicks.EndPress();

                return;
            }

            int total = item.PieceCount;
            int clampedCount = Mathf.Clamp(count, 1, total);

            if (clampedCount >= total)
            {
                if (window != null)
                    _bags.Drag.Take(window, slot, inventory);
                else
                    _bags.Drag.TakeEquipped(equip, inventory);
            }
            else if (inventory.TakeFromStack(item, clampedCount))
            {
                // The stack a part was taken from, for putting it back.
                _bags.Drag.TookFromStack(item);
            }

            // It stays on the pointer until the next click puts it down.
            _bags.Clicks.EndPress();
        }

        // ------------------------------------------------- Drawing

        internal void Layout()
        {
            if (_splitRoot == null)
                BuildSplit();

            bool open = _splitItem != null;

            _splitRoot.gameObject.SetActive(open);

            if (!open)
            {
                _splitRect = Rect.zero;
                _splitMinusRect = Rect.zero;
                _splitPlusRect = Rect.zero;
                _splitOkRect = Rect.zero;
                return;
            }

            UWArtStamp stamp = UWVersionedTexture.Colours();

            if (!_splitBackArt.IsCurrent(stamp))
                _splitBack.texture = _splitBackArt.Set(stamp, UWModernHudArt.BuildLeather(_bags.Data.GameData.Textures, SplitWidth, SplitHeight, Modern.Filter));

            // Over everything of the bags, the tooltip hidden.
            _splitRoot.SetAsLastSibling();
            _bags.View.HideTooltip();

            float scale = _bags.View.Scale;
            float width = SplitWidth * scale;
            float height = SplitHeight * scale;
            Rect anchor = _splitWindow != null && _splitSlot >= 0 && _splitSlot < _splitWindow.Slots.Count
                ? _bags.Pages.SlotRect(_splitWindow, _splitSlot) : _splitAnchor;

            // Above the stack, below it where the screen ends.
            float x = Mathf.Clamp(Mathf.Round(anchor.center.x - (width * 0.5f)), 0f, Screen.width - width);
            float y = Mathf.Round(anchor.yMax + (2 * scale));

            if (y + height > Screen.height)
                y = Mathf.Round(anchor.yMin - (2 * scale) - height);

            _splitRect = new Rect(x, y, width, height);
            UWUiKit.SetRect(_splitBack.rectTransform, x, y, width, height);

            float rowY = y + (SplitRow * scale);
            float button = SplitButton * scale;
            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);

            _splitMinusRect = new Rect(x + (SplitMinusX * scale), rowY, button, button);
            _splitPlusRect = new Rect(x + (SplitPlusX * scale), rowY, button, button);
            _splitOkRect = new Rect(x + (SplitOkX * scale), rowY, SplitOkWidth * scale, button);

            LayoutSplitButton(_splitMinus, _splitMinusText, _splitMinusRect, pointer);
            LayoutSplitButton(_splitPlus, _splitPlusText, _splitPlusRect, pointer);

            UWUiKit.SetRect(_splitBox.rectTransform, x + (SplitBoxX * scale), rowY, SplitBoxWidth * scale, button);

            _splitNumber.text = _splitInput.Text + "<color=#b8a68a> / " + _splitItem.PieceCount + "</color>";
            _splitNumber.fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
            UWUiKit.SetRect(_splitNumber.rectTransform, x + (SplitBoxX * scale), rowY + (0.5f * scale), SplitBoxWidth * scale, button);

            _splitOk.color = _splitOkRect.Contains(pointer) ? UWModernPalette.LightText : UWModernPalette.Gold;
            _splitOk.text = UWText.T("hud.split.ok");
            _splitOk.fontSize = Mathf.Max(9, Mathf.RoundToInt(4.4f * scale));
            UWUiKit.SetRect(_splitOk.rectTransform, _splitOkRect.x, _splitOkRect.y + (0.5f * scale), _splitOkRect.width, _splitOkRect.height);
        }

        private void LayoutSplitButton(RawImage disc, Text text, Rect rect, Vector2 pointer)
        {
            float scale = _bags.View.Scale;

            disc.texture = rect.Contains(pointer) ? _bags.View.DiscHoverTexture : _bags.View.DiscTexture;
            disc.enabled = true;
            UWUiKit.SetRect(disc.rectTransform, rect.x, rect.y, rect.width, rect.height);

            text.fontSize = Mathf.Max(10, Mathf.RoundToInt(5.5f * scale));
            UWUiKit.SetRect(text.rectTransform, rect.x, rect.y + (0.3f * scale), rect.width, rect.height);
        }

        private void BuildSplit()
        {
            _splitRoot = UWUiKit.CreateGroup(_bags.View.Root, "Split stack");

            _splitBack = UWUiKit.CreateRawImage(_splitRoot, "Leather", true);
            UWPixelArtUI.Apply(_splitBack);

            _splitBox = UWUiKit.CreateImage(_splitRoot, "Number box", UWModernPalette.InputFill);

            _splitNumber = UWUiKit.CreateText(_splitRoot, "Number", TextAnchor.MiddleCenter, UWModernPalette.HudText);
            _splitNumber.color = UWModernPalette.Text;
            _splitNumber.supportRichText = true;

            _splitMinus = UWUiKit.CreateRawImage(_splitRoot, "Minus");
            _splitMinusText = UWUiKit.CreateText(_splitRoot, "Minus text", TextAnchor.MiddleCenter, UWModernPalette.HudText);
            _splitMinusText.text = "−";
            _splitMinusText.color = UWModernPalette.LightText;

            _splitPlus = UWUiKit.CreateRawImage(_splitRoot, "Plus");
            _splitPlusText = UWUiKit.CreateText(_splitRoot, "Plus text", TextAnchor.MiddleCenter, UWModernPalette.HudText);
            _splitPlusText.text = "+";
            _splitPlusText.color = UWModernPalette.LightText;

            _splitOk = UWUiKit.CreateText(_splitRoot, "OK", TextAnchor.MiddleCenter, UWModernPalette.HudText);
            _splitOk.text = UWText.T("hud.split.ok");
        }

        internal void Release()
        {
            _splitBackArt.Release();
        }
    }
}
