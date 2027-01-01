using System;
using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// ONE PRESS, ONE WINDOW: a key or a click that a modern window takes does nothing in the window behind it.
    /// </summary>
    internal sealed class UWSmokeModernWindows : UWSmokeStep
    {
        public UWSmokeModernWindows(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// ONE PRESS, ONE WINDOW (UWInputLayers), in the modern scheme of either game with a real key: the split box, a thing's
        /// menu and the instrument have the keys (a digit uses no action bar slot, the map's key opens no map), and each Escape
        /// closes the topmost alone - the box, the menu, the bags; then it opens the game menu and closes it.
        /// </summary>
        internal IEnumerator OnePressOneWindow()
        {
            const string Step = "one press, one window";
            const UnityEngine.InputSystem.Key Escape = UnityEngine.InputSystem.Key.Escape;
            const UnityEngine.InputSystem.Key Digit = UnityEngine.InputSystem.Key.Digit2;
            UWModernBags bags = Modern.Bags;

            if (bags == null || Modern.Hud == null)
            {
                Skip(Step, "no modern bags in this game");
                yield break;
            }

            List<string> problems = new List<string>();
            List<string> done = new List<string>();
            Vector2 at = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            UWObject thing = null;

            foreach (UWEntityInfo entity in Scene.LevelPicture.GetWorldEntities())
            {
                if (entity != null && entity.CanBePickedUp && entity.ObjectData != null)
                {
                    thing = entity.ObjectData;
                    break;
                }
            }

            // The digit alone uses the slot: the control for the two below.
            yield return PressSlot(Digit, 1);

            if (!_slotPressed)
                problems.Add("the digit alone did not press the action bar's slot");

            bags.OpenBags.OpenAll();
            Modern.Pointer.Free();
            yield return null;
            yield return null;

            if (BeginSplitCarried(bags))
            {
                yield return PressSlot(Digit, 1);

                if (_slotPressed)
                    problems.Add("a digit in the split box pressed the action bar's slot");

                if (!bags.IsSplitting)
                    problems.Add("the split box did not stay open");

                yield return Keyboard.Press(Escape);

                if (bags.IsSplitting || !bags.IsOpen || Modern.IsMenuOpen)
                    problems.Add("Escape on the split box: " + Windows(bags));

                done.Add("the split box");
            }
            else
            {
                done.Add("no carried stack for the split box");
            }

            if (thing != null)
            {
                bags.OpenWorldMenu(thing, null, false, true, at);
                yield return null;
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);

                if (!bags.IsMenuOpen || Modern.IsMapOpen)
                    problems.Add("the map's key under a thing's menu: " + Windows(bags));

                yield return Keyboard.Press(Escape);

                if (bags.IsMenuOpen || !bags.IsOpen || Modern.IsMenuOpen)
                    problems.Add("Escape on a thing's menu: " + Windows(bags));

                done.Add("a thing's menu");
            }

            // The bags without a window have nothing to close (GitHub issue 27).
            if (Modern.HasClosable)
            {
                yield return Keyboard.Press(Escape);

                if (bags.IsOpen || Modern.IsMenuOpen)
                    problems.Add("Escape on the bags: " + Windows(bags));

                done.Add("the bags");
            }

            yield return Keyboard.Press(Escape);

            if (!Modern.IsMenuOpen)
                problems.Add("Escape with nothing open: " + Windows(bags));

            yield return Keyboard.Press(Escape);

            if (Modern.IsMenuOpen)
                problems.Add("Escape on the game menu: " + Windows(bags));

            done.Add("the game menu");

            GameObject host = IsUw2 ? Uw2.Screen.gameObject : Scene.GameUi.gameObject;

            if (IsUw2 ? UWInstrumentPlayer.BeginSecondGame(Scene, host, 0, line => { }, 0)
                : UWInstrumentPlayer.Begin(Scene, host, new UWObject((ushort)UWItemUse.MandolinObjectId)))
            {
                yield return null;
                yield return null;
                yield return PressSlot(Digit, 1);

                if (_slotPressed)
                    problems.Add("a note on the instrument pressed the action bar's slot");

                yield return Keyboard.Press(Escape);

                if (Scene.Screens.IsInstrumentPlaying || Modern.IsMenuOpen)
                    problems.Add("Escape on the instrument: it plays on " + Scene.Screens.IsInstrumentPlaying + ", " + Windows(bags));

                done.Add("the instrument");
            }

            // The second game's screen itself: the run's save carries no map.
            if (IsUw2)
                Uw2.Screen.OpenMapScreen();
            else
                Scene.GameUi.Map.ShowMap(Scene.LevelIndex);

            yield return Until("the map open", () => Modern.IsMapOpen, 2f);

            if (!Modern.IsMapOpen)
            {
                problems.Add("the map did not open");
            }
            else
            {
                string font = null;

                yield return FontOverMap(said => font = said);

                if (font != null)
                    problems.Add(font);

                yield return Keyboard.Press(Escape);

                done.Add("the map");

                if (Modern.IsMapOpen || Modern.IsMenuOpen)
                    problems.Add("Escape on the map: " + Windows(bags));

                if (Modern.IsMapOpen && IsUw2)
                    Uw2.Screen.GetComponent<UWMapScreenUw2>().Close();
            }

            if (Modern.IsMenuOpen)
                Modern.Menu.CloseMenu();

            if (bags.IsOpen)
                bags.Close();

            if (Modern.Pointer.IsFree)
                Modern.Pointer.Lock();

            yield return Frames();

            if (problems.Count > 0)
                Fail(Step, string.Join("; ", problems));
            else if (ClockFree(Step))
                Ok(Step, string.Join(", ", done));
        }

        /// <summary>
        /// ONE CLICK, ONE WINDOW (UWPointerLayers), in the modern scheme of either game with real clicks and the wheel. A window laid
        /// over the parts for the test - the combat log's layer, then the debug panel's - must take every click from the bags, the
        /// action bar, the character panel's handle, the minimap and the pointer's right button; without it each answers. And each
        /// part is the topmost one at its own middle as it stands by itself.
        /// </summary>
        internal IEnumerator OneClickOneWindow()
        {
            const string Step = "one click, one window";
            UWModernBags bags = Modern.Bags;
            UWInventoryModel inventory = Modern.Inventory;

            if (bags == null || inventory == null || Modern.ActionBar == null)
            {
                Skip(Step, "no modern bags in this game");
                yield break;
            }

            List<string> problems = new List<string>();
            List<string> done = new List<string>();
            UWPointerLayer? over = null;

            Scene.PointerLayers.Join(UWPointerLayer.CombatLog, (x, y) => over == UWPointerLayer.CombatLog);
            Scene.PointerLayers.Join(UWPointerLayer.DebugPanel, (x, y) => over == UWPointerLayer.DebugPanel);

            Modern.Pointer.Free();
            bags.Open();
            yield return Still("the bags", () => bags.Pages.SlotRect(bags.Pages.GetWindow(0), 0));

            foreach ((UWPointerLayer layer, Rect rect) in new[]
            {
                (UWPointerLayer.ActionBar, Modern.ActionBar.SlotRect(0)),
                (UWPointerLayer.Minimap, Modern.Minimap != null ? Modern.Minimap.ScreenRect : Rect.zero)
            })
            {
                if (rect.width <= 0f)
                    continue;

                UWPointerLayer? top = Scene.PointerLayers.At(rect.center.x, rect.center.y);

                if (top != layer && !(layer == UWPointerLayer.Minimap && top == UWPointerLayer.MinimapInHead))
                    problems.Add("at the middle of " + layer + " lies " + (top.HasValue ? top.Value.ToString() : "nothing"));
            }

            // ------------------------------------------------- A thing out of the backpack, onto the action bar

            int from = Array.FindIndex(inventory.Backpack, thing => thing != null && thing.GetCategory() != UWObject.ObjectCategoryEnum.Containers
                && thing.PieceCount < 2);
            Rect slot = from >= 0 ? bags.Pages.SlotRect(bags.Pages.GetWindow(0), from) : Rect.zero;
            Rect bar = Modern.ActionBar.SlotRect(UWControls.ModernSlotCount - 1);

            if (slot.width <= 0f || bar.width <= 0f || inventory.CursorItem != null)
            {
                done.Add("no single thing in the backpack to take");
            }
            else
            {
                foreach (UWPointerLayer layer in new[] { UWPointerLayer.CombatLog, UWPointerLayer.DebugPanel })
                {
                    over = layer;
                    yield return Click(false, slot.center, slot.center);

                    if (inventory.CursorItem != null)
                    {
                        problems.Add("a click on " + layer + " took the thing out of the backpack beneath");
                        bags.ReturnCursorItem();
                    }
                }

                over = null;
                yield return Click(false, slot.center, slot.center);

                if (inventory.CursorItem == null)
                {
                    problems.Add("a click on the backpack took nothing");
                }
                else
                {
                    over = UWPointerLayer.CombatLog;
                    yield return Click(false, bar.center, bar.center);

                    if (inventory.CursorItem == null)
                        problems.Add("a thing let go on the combat log went onto the action bar beneath");

                    over = null;

                    if (inventory.CursorItem != null)
                        yield return Click(false, bar.center, bar.center);

                    if (inventory.CursorItem != null)
                    {
                        problems.Add("a thing let go on the action bar stayed on the pointer");
                        bags.ReturnCursorItem();
                    }

                    done.Add("the backpack and the action bar");
                }
            }

            bags.Close();
            yield return Frames();

            // ------------------------------------------------- The character panel's handle

            UWModernPanel panel = Modern.Panel;
            Rect handle = panel != null ? panel.HandleRect : Rect.zero;

            if (handle.width > 0f)
            {
                bool open = panel.IsOpen;

                over = UWPointerLayer.CombatLog;
                yield return Click(false, handle.center, handle.center);

                if (panel.IsOpen != open)
                    problems.Add("a click on the combat log moved the character panel beneath");

                over = null;
                yield return Click(false, panel.HandleRect.center, panel.HandleRect.center);

                if (panel.IsOpen == open)
                    problems.Add("a click on the character panel's handle did nothing");
                else
                    done.Add("the character panel's handle");

                if (panel.IsOpen)
                    panel.Close();

                yield return Still("the character panel", () => panel.HandleRect);
            }

            // ------------------------------------------------- The wheel over the minimap

            if (Modern.Minimap != null && Modern.Minimap.ScreenRect.width > 0f)
            {
                int zoom = Scene.Settings.MinimapZoom;
                Vector2 middle = Modern.Minimap.ScreenRect.center;

                over = UWPointerLayer.CombatLog;
                yield return Wheel(middle);

                if (Scene.Settings.MinimapZoom != zoom)
                    problems.Add("the wheel over the combat log zoomed the minimap beneath");

                over = null;
                yield return Wheel(middle);

                if (Scene.Settings.MinimapZoom == zoom)
                    problems.Add("the wheel over the minimap did not zoom it");
                else
                    done.Add("the wheel over the minimap");

                Scene.Settings.MinimapZoom = zoom;
            }

            // ------------------------------------------------- A flask

            Vector2? flask = Modern.Hud != null ? FindPoint(point => Modern.Hud.IsOverFlask(point)) : null;

            if (flask.HasValue)
            {
                long said = SaidCount();

                if (Scene.PointerLayers.At(flask.Value.x, flask.Value.y) != UWPointerLayer.HudParts)
                    problems.Add("a flask leaves its click to the world behind it");

                yield return Click(false, flask.Value, flask.Value);

                if (SaidCount() == said)
                    problems.Add("a click on a flask said nothing");
                else
                    done.Add("a flask");
            }

            // ------------------------------------------------- The right button on the debug panel

            if (!Modern.Pointer.HoldToLook && Modern.Pointer.IsFree)
            {
                over = UWPointerLayer.DebugPanel;
                yield return Click(true, MiddleOfScreen, MiddleOfScreen);

                if (!Modern.Pointer.IsFree)
                {
                    problems.Add("a right click on the debug panel switched the pointer");
                    Modern.Pointer.Free();
                }

                done.Add("the right button on the debug panel");
            }

            over = null;

            if (Modern.Pointer.IsFree)
                Modern.Pointer.Lock();

            yield return Frames();

            if (problems.Count > 0)
                Fail(Step, string.Join("; ", problems));
            else if (ClockFree(Step))
                Ok(Step, string.Join(", ", done));
        }

        /// <summary>One notch of the wheel, up, with the pointer at a point: the pad's, which its mouse turns.</summary>
        private IEnumerator Wheel(Vector2 at)
        {
            Vector2? before = Scene.Input.Script.PointerAt;

            Scene.Input.Script.PointerAt = at;
            yield return null;
            yield return null;
            Scene.Input.Pointer.PadWheel(1);
            yield return Frames();
            Scene.Input.Script.PointerAt = before;
        }

        /// <summary>The split box on the first carried stack a bag window shows.</summary>
        private static bool BeginSplitCarried(UWModernBags bags)
        {
            foreach (UWModernBagPages.Window window in bags.Pages.Windows)
            {
                for (int slot = 0; window.Root.gameObject.activeSelf && slot < window.Slots.Count; slot++)
                {
                    if (bags.Split.TryBegin(bags.Pages.GetItem(window, slot), window, slot, default, bags.Pages.SlotRect(window, slot), true))
                        return true;
                }
            }

            return false;
        }

        /// <summary>What is open, for the one-press step's text.</summary>
        private string Windows(UWModernBags bags)
        {
            return "split box " + bags.IsSplitting + ", thing's menu " + bags.IsMenuOpen + ", bags " + bags.IsOpen + ", game menu " + Modern.IsMenuOpen
                + ", map " + Modern.IsMapOpen;
        }

        /// <summary>The last PressSlot's key pressed the slot.</summary>
        private bool _slotPressed;

        /// <summary>A key pressed as Press does, watching whether the action bar's slot sees it.</summary>
        private IEnumerator PressSlot(UnityEngine.InputSystem.Key key, int slot)
        {
            IEnumerator press = Keyboard.Press(key);

            _slotPressed = false;

            while (press.MoveNext())
            {
                yield return press.Current;

                _slotPressed |= Scene.PlayerControls.Player.ModernSlots[slot].WasPressedThisFrame();
            }
        }
    }
}
