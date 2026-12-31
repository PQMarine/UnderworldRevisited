using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE ORDER THE FRAME'S INPUT GOES THROUGH, one for both games (the stage WorldInput of the game tick): a cutscene, the
    /// mantra's typing, a long text's pages, the yes/no question, the look over the windows in a conversation, whatever else
    /// holds the world, the running game's own screens and waiting clicks (IUWWorldInputGame), and at last the world itself
    /// (UWWorldInput). Whoever has the input keeps it from all that follow.
    /// </summary>
    public class UWWorldInputLoop : UWSceneBehaviour, IUWTickLoop
    {
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.WorldInput);
        }

        /// <summary>The stage's rule is the session's weapon in hand (UWGameSession.StepWeaponInHand); it needs nothing of the
        /// input.</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            RunLoop();

            return false;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
        }

        private void RunLoop()
        {
            // A cutscene has every input, in the frame it ended in too.
            if (Scene.IntroPlayer != null && Scene.IntroPlayer.HoldsKeys)
                return;

            // The three that wait for an answer hold the input themselves, so they stand before the question whether it is held.
            // THE MANTRA is typed: behind that question it would never see its own Enter.
            if (Scene.Prompts.UpdateMantra())
                return;

            // A LONG TEXT is paged to its end before anything after it is asked, as the original prints and then asks.
            if (Scene.Scroll.UpdatePaging())
                return;

            if (Scene.Prompts.UpdateYesNo())
                return;

            IUWWorldInputGame game = UWFrontEnd.OfWorld(Scene.Session).WorldInput;
            bool modern = Scene.UiScheme.Policy.WorldInput == UWWorldInputKind.KeysAndFreePointer && Scene.Modern.Session != null;

            // Q OVER THE INTERFACE IN A CONVERSATION: the conversation holds the world, not the modern windows, so Q looks at
            // the thing in the slot under the pointer there as the bags' menu does.
            if (modern && game.LooksOverWindows(Scene))
                Scene.WorldInput.Modern.UpdateLookOverUi();

            // A modal window, the free camera, a question's hold or a conversation: a click there is none in the world.
            if (Scene.ControlScheme == null || Scene.ControlScheme.IsWorldInputBlocked || game.TakesInput(Scene))
                return;

            bool clickTaken = game.TakesClick(Scene);

            // THE MODERN SCHEME'S KEYS: E, R, the right button to look, the left to draw. While a spell waits for its click they
            // rest, and a held E is given up (UWModernWorldInput.Update).
            if (modern)
                Scene.WorldInput.Modern.Update();

            Scene.WorldInput.Classic.Update(!clickTaken);
        }
    }
}
