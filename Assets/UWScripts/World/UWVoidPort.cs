using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE ETHEREAL VOID (IUWVoidPort): the first game's compass, which stands still there and is thrown off
    /// by the effects. The effects, their odds, their ticks and the drain are the session's (UWGameSession.StepVoid); the second
    /// game's Void has none of them, so it never asks.
    /// </summary>
    public sealed class UWVoidPort : IUWVoidPort
    {
        private readonly UWSceneObjects _scene;

        public UWVoidPort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The game's UI is up and active (the view and the panel hang off the main camera; off in noclip).</summary>
        public bool IsViewShown => _scene.GameUi != null && _scene.GameUi.isActiveAndEnabled;

        public void ShowCompassStep(int step)
        {
            if (_scene.GameUi != null)
                _scene.GameUi.Compass.SetFrozenCompassStep(step);
        }

        public void FreezeCompass(bool frozen)
        {
            if (_scene.GameUi != null)
                _scene.GameUi.Compass.FreezeCompass(frozen);
        }
    }
}
