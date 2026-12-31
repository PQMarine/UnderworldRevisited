using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE CLICKS ON THE SECOND GAME'S FLASKS, COMPASS, SHELF AND PANEL: which part a click means; what it does there is the
    /// part's.
    /// </summary>
    internal sealed class UWPanelClicksUw2
    {
        private UWInput Input => _screen.Scene.Input;

        internal UWPanelClicksUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWSceneObjects Scene => _screen.Scene;

        private UWClassicHudUw2 Hud => _screen.Hud;

        /// <summary>
        /// THE FLASKS' AND THE PANEL'S CLICKS: the chain (flask_info's middle columns, above its bottom ten
        /// rows) slides the inventory page to the statistics and any other back (pull_chain, not while a
        /// slide runs); low on a flask its value goes to the scroll; the statistics page's bottom strip
        /// scrolls the skill list (mous_in_stat). A waiting target spell stays through all of it but a click on
        /// the inventory page (UWInventoryClicksUw2.ResolveTarget).
        /// </summary>
        internal void Update()
        {
            Hud.Statistics.HoldScroll();

            bool right = Input.Mouse.RightPressed;

            if (!Input.Pointer.HasMouse || !(right || Input.Mouse.LeftPressed)
                || !_screen.ClassicScreen.TryGetOriginalPoint(Input.Pointer.Position, out float column, out float row))
                return;

            int x = Mathf.FloorToInt(column);
            int y = (int)UWUiFit.FrameHeight - 1 - Mathf.FloorToInt(row);

            // flask_info (UWClickAreasUw2.FlaskAtUw2, the rule Classic Wide asks too).
            if (UWClickAreasUw2.IsInFlasksUw2(x, y))
            {
                UWClickRules.FlaskPart part = UWClickAreasUw2.FlaskAtUw2(x - UWClassicLayoutUw2.FlaskClicks.Left,
                    y - UWClassicLayoutUw2.FlaskClicks.BottomY);

                // The values not during a conversation, as in the original.
                if (part == UWClickRules.FlaskPart.Chain)
                    Hud.Panel.PullChain();
                else if (part != UWClickRules.FlaskPart.None && !Scene.Screens.IsConversationOpen)
                    Hud.Flasks.SayValue(part);

                return;
            }

            // The compass (print_info), not during a conversation, as the flasks' words.
            if (x >= UWClassicLayoutUw2.Compass.ClickLeft && x <= UWClassicLayoutUw2.Compass.ClickRight
                && y >= UWClassicLayoutUw2.Compass.ClickBottomY && y <= UWClassicLayoutUw2.Compass.ClickTopY)
            {
                Hud.Compass.SayStatus();

                return;
            }

            // The cast area over the shelf (try_cast): the right button does nothing there.
            if (x >= UWClassicLayoutUw2.Runes.CastLeft && x <= UWClassicLayoutUw2.Runes.CastRight
                && y >= UWClassicLayoutUw2.Runes.CastBottomY && y <= UWClassicLayoutUw2.Runes.CastTopY)
            {
                // Not while the view roams (try_cast returns while GameInputMode is set).
                if (_screen.Record != null && !Scene.Screens.IsConversationOpen && !right
                    && !Scene.IsRoaming && !Scene.Session.PlayerState.IsParalysedUw2)
                    Scene.Session.Casting.CastShelf();

                return;
            }

            // The active spells' icons (try_clear): the right button says how stable, the left dispels.
            if (x >= UWClassicLayoutUw2.Runes.ActiveLeft && x <= UWClassicLayoutUw2.Runes.ActiveRight
                && y >= UWClassicLayoutUw2.Runes.CastBottomY && y <= UWClassicLayoutUw2.Runes.CastTopY)
            {
                if (_screen.Record != null)
                    Hud.Runes.ClickActiveSpell(2 - ((x - UWClassicLayoutUw2.Runes.ActiveLeft) >> 4), right);

                return;
            }

            // The pages take nothing while the player is paralysed or asleep in the Void (mous_in_panel returns). While the view
            // roams the inventory and the runes rest by their own rule (GameInputMode 8), the skill list pages.
            if (Scene.Session.PlayerState.IsParalysedUw2 || Scene.Session.PlayerState.IsAsleepInVoidUw2)
                return;

            if (Hud.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Inventory) && _screen.Inventory != null)
            {
                _screen.InventoryClicks.Click(x, y, right);

                return;
            }

            if (Hud.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Runes))
            {
                Hud.Runes.Click(x, y, right);

                return;
            }

            Hud.Statistics.Click(x, y);
        }
    }
}
