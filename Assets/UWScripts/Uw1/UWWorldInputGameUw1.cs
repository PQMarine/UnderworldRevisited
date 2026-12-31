using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>The first game's part of the input's order: its conversation and window picture, the thing used on another, the
    /// waiting spell and the compass.</summary>
    public sealed class UWWorldInputGameUw1 : IUWWorldInputGame
    {
        public bool LooksOverWindows(UWSceneObjects scene)
        {
            return scene.Screens.IsConversationOpen;
        }

        public bool TakesInput(UWSceneObjects scene)
        {
            return scene.Screens.IsConversationOpen || (scene.GameUi != null && scene.GameUi.Pictures.UpdateWindowPicture());
        }

        public bool TakesClick(UWSceneObjects scene)
        {
            // THE COMPASS COMES FIRST: print_info and the arrows' handler are click areas of their own and ask no input mode,
            // so they answer with a thing in use on the pointer and while a spell waits too, and both go on waiting.
            if (scene.UiScheme.Policy.WorldInput == UWWorldInputKind.RightButtonGesture && scene.GameUi != null && ClicksCompass(scene))
                return true;

            // DURING USE MODE (UWPlayerUseOn, the thing on the classic pointer) the right click in the 3D view puts the held item
            // onto what is there - read by exactly one class, this one, so that no second reading of
            // the same click can follow (the look text would appear twice when using a key).
            // Clicks on the inventory during use mode stay with UWItemDrag.
            if (UWPlayerUseOn.Of(scene.Session).IsOnPointer)
            {
                scene.WorldInput.Classic.UpdateUseModeInWorld();

                return true;
            }

            // A spell still waiting for its target intercepts the next click.
            return UWPendingSpell.Of(scene.Session).UpdateTargeting();
        }

        /// <summary>The three arrows under the compass move, a click on the compass itself prints the
        /// status - both use the click up. The arrows come first because they lie below the
        /// disc and a miss there should not report the status. The arrows also take the HELD
        /// button, because holding one repeats the step (UWPlayerInput.HoldEasyMovement).
        /// (The compass belongs to the classic frame, which the modern scheme does not show.)</summary>
        private static bool ClicksCompass(UWSceneObjects scene)
        {
            InputAction right = scene.PlayerControls.Player.Interact;
            UWHudCompass compass = scene.GameUi.Compass;

            return (((right.IsPressed() && !scene.Input.Mouse.IsBlocked) || scene.Input.Mouse.LeftHeld) && compass.TryEasyMovement(scene.Input.Pointer.Position))
                || ((scene.Input.Mouse.PressedFree(right) || scene.Input.Mouse.LeftPressed) && compass.TryReportStatus(scene.Input.Pointer.Position));
        }
    }
}
