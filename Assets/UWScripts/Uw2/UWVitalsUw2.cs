using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S PLAYER IN THE SCENE: his stage of the game tick, which waits for the game's data, and Roaming Sight's
    /// view, whose component is this object's. What else the screen shows of him is UWPlayerPortUw2's. The vitals, their host
    /// and the second game's rules (UWPlayerPolicyUw2: the record as the save's truth, the saved time, the paralysis, Killorn's
    /// countdown, the day's step) are the session's player's. The session's step begins them from its data
    /// (UWGameSession.StepVitalsUw2). Death is the session's too
    /// (UWGameSession.StepDeath).
    /// </summary>
    public sealed class UWVitalsUw2 : UWSceneBehaviour, IUWTickLoop
    {
        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.VitalsUw2);
        }

        /// <summary>
        /// The vitals' stage of the game tick, once the record and the data are there. The vitals' begin (UWSessionPlayer.IsSecondGameStartDue, the store's Replaced)
        /// and the player's step are the session's (UWGameSession.StepVitalsUw2, from the session's data).
        /// </summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            UWSessionPlayer player = Scene.Session.PlayerState;

            if (player == null || player.Record.FileUw2 == null || Scene.Data == null)
                return false;

            return true;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
        }

        // ------------------------------------------------- Roaming Sight

        /// <summary>The view leaves the player with the spell, and comes back with its end.</summary>
        public void ShowRoamingSight(bool active)
        {
            if (active)
                BeginRoamingSight(false);
            else if (Scene.RoamingSight != null)
                Scene.RoamingSight.Stop();
        }

        /// <summary>
        /// ROAMING SIGHT CAST WITH ALL SLOTS TAKEN: nothing in the spells ends it. Escape (modern) and a
        /// level change end the effect.
        /// </summary>
        public void BeginRoamingSightWithoutSpell()
        {
            BeginRoamingSight(true);
        }

        /// <summary>xt_spells' home_cam(0) and attach_eye(-1) - the view rises from the player's spot and facing (UWRoamingSight,
        /// the first game's), the body stays. One start for both games (UWRoamingSight.Start); this game's
        /// pointer cell.</summary>
        private void BeginRoamingSight(bool withoutSpell)
        {
            UWRoamingSight.Start(Scene, gameObject, withoutSpell, RoamingPointerCell);
        }

        /// <summary>move_cam(0)'s thirds: the left button held in the classic view window (mous_in_3d's player_mous_move).</summary>
        private bool RoamingPointerCell(out int column, out int row)
        {
            column = 1;
            row = 1;

            UWGameScreenUw2 screen = Uw2.Screen;

            if (screen == null || !Input.Pointer.HasMouse || !Input.Pointer.LeftHeld || !screen.ClassicScreen.IsInViewWindow(Input.Pointer.Position))
                return false;

            column = Mathf.Clamp(Mathf.FloorToInt(screen.Viewport.ViewAcrossOf(Input.Pointer.Position) * 3f), 0, 2);
            row = Mathf.Clamp(Mathf.FloorToInt((1f - screen.Viewport.ViewHeightOf(Input.Pointer.Position)) * 3f), 0, 2);

            return true;
        }
    }
}
