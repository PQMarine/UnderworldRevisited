using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's port of the player's hand (UWSessionHand): its count line (UWCountAskUw2).</summary>
    public sealed class UWHandPortUw2 : IUWHandPort
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        private UWSceneUw2 Uw2 => _scene.Uw2;

        public UWHandPortUw2(UWGameSession session, UWSceneObjects scene)
        {
            _session = session;
            _scene = scene;
        }

        /// <summary>The classic screen's count line (and a conversation's): its answer goes back to the hand; a cancelled
        /// line answers nothing, the question goes with the next take.</summary>
        public bool AskCount(UWObject obj, int maximum)
        {
            return Uw2.Screen != null && Uw2.Screen.CountAsk.Ask(obj, taken => _session.Hand.AnswerCount(taken));
        }

        /// <summary>The screen and the bag windows read the pointer's thing anew each frame: nothing to end.</summary>
        public void PointerThingDropped()
        {
        }
    }
}
