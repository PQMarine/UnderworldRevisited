using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's part of the input's order: its screens and prompts, the click of a waiting spell or
    /// use (UWWaitingClickUw2, read at the attack's stage) and the thing on the pointer put into the world.</summary>
    public sealed class UWWorldInputGameUw2 : IUWWorldInputGame
    {
        public bool LooksOverWindows(UWSceneObjects scene)
        {
            return scene.Screens.IsConversationOpen && !IsAnotherScreenUp(scene);
        }

        /// <summary>The panels and the prompts that have the input while they are up.</summary>
        public bool TakesInput(UWSceneObjects scene)
        {
            return scene.Screens.IsConversationOpen || scene.Holds.IsHeldBy(UWClockHolds.NightHold) || scene.IsRoaming
                || scene.Session.PlayerState.IsParalysedUw2 || IsAnotherScreenUp(scene);
        }

        /// <summary>What takes the keys in a conversation too. THE INSTRUMENT HAS ONLY THE KEYS: the mouse goes on in the world, as in
        /// the first game.</summary>
        private static bool IsAnotherScreenUp(UWSceneObjects scene)
        {
            return scene.PlayerControls == null || scene.Screens.MenuBarTakesInput || scene.Uw2.IsOptionsOpen || scene.Uw2.IsMapOpen
                || scene.Uw2.IsAskingCount || scene.Prompts.IsAskingYesNo || scene.Uw2.IsWaitingForPage 
                || (scene.Input.IsTextEntryActive && !scene.Screens.IsInstrumentPlaying);
        }

        /// <summary>
        /// A waiting spell or use has the right button (mous_in_3d's GameInputMode 2 and 3). Else the classic right click with a
        /// thing on the pointer puts it into the world (GameInputMode 1: ReturnObject), whatever the command, and also while
        /// the left button walks (GameInputMode 1 asks no button).
        /// </summary>
        public bool TakesClick(UWSceneObjects scene)
        {
            if (scene.Uw2.Waiting.TookClick)
                return true;

            return scene.UiScheme.Policy.WorldInput == UWWorldInputKind.RightButtonGesture
                && scene.Input.Mouse.PressedFree(scene.PlayerControls.Player.Interact)
                && !scene.UiScheme.IsPointerOutsideView(scene.Input.Pointer.Position)
                && scene.Uw2.Screen != null && scene.Uw2.Screen.InventoryClicks.TryDropHeld(scene.Input.Pointer.Position);
        }
    }
}
