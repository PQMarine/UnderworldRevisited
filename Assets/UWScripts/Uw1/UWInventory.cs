using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The player's inventory on the Unity side. The data and rules - equipment slots, backpack,
    /// pointer item, containers, stacking, combining, weight, burning down - live engine-free in
    /// UWInventoryModel. This component shows the session's (Model, which callers ask).
    ///
    /// Sits on the same GameObject as UWGameUI (made there, UWGameUI.Awake) - no manual wiring in the scene required.
    /// </summary>
    public class UWInventory : UWSceneBehaviour
    {
        private UWInventoryModel _model;

        // The light sources burn on the player tick (UWInventoryModel.BurnTick), at the torch's rate of 3.

        /// <summary>The engine-free inventory.</summary>
        public UWInventoryModel Model
        {
            get
            {
                EnsureModel();
                return _model;
            }
        }

        /// <summary>
        /// The first game's inventory to the current session's player: by the character's Init
        /// before its vitals begin, and again once the interface is set up (UWFrontEndUw1.InitialiseUi) - its carried
        /// light is the session player's light's from then on. Not in the second game, whose inventory the session player
        /// makes (UWSessionControllerUw2).
        ///
        /// THE SESSION MAKES IT: a game's start makes the first game's inventory on the session
        /// player and loads it (UWSessionStart.StartFirstGame); this component shows and drives that one from the character's
        /// Init on. Without a start (the launch's main menu) it keeps its own, which HandToSession gives the session.
        /// </summary>
        public void TakeSessionModel()
        {
            UWInventoryModel model = Scene.Session.PlayerState.Inventory;

            if (model == null || Scene.Installation.Game.Game == UWGame.Uw2)
                return;

            _model = model;
        }

        public void HandToSession()
        {
            if (Scene.Installation.Game.Game != UWGame.Uw2)
                Scene.Session.PlayerState.TakeInventory(Model);
        }

        private void EnsureModel()
        {
            if (_model != null)
                return;

            _model = new UWInventoryModel(() => Scene.Data, () => Scene.Level, Scene.Session);
        }
    }
}
