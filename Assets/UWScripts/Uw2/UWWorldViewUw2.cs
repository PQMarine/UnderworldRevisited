using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S VIEW IN ITS SESSION: what its scene needs beside the level (Start) and the waiting clicks
    /// at the attack's stage (UWWaitingClickUw2). The light of its levels (DL.DAT's minimum, which the tile's light bit turns on
    /// or off) is the session's (UWGameSession.StepLightMinimumUw2, the player's tile), and UWLighting follows it.
    /// The first game never has this component.
    /// </summary>
    public class UWWorldViewUw2 : UWSceneBehaviour, IUWTickLoop
    {
        private void Start()
        {
            // The game tick runs this loop's stages.
            Scene.Stages.Join(this, UWTickStage.WorldViewUw2, UWTickStage.AttackUw2);

            Scene.Add<UWVitalsUw2>(gameObject);
            Scene.Add<UWViewBlackUw2>(gameObject);

            // The creatures' frame tick, the session's clock with them (UWCritterDriver).
            if (GetComponent<UWCritterDriver>() == null)
                Scene.Add<UWCritterDriver>(gameObject);

            // The scene's start leaves the sound to this view: without this the effects were the first
            // game's after its menu, or none at all.
            if (Scene.Data != null)
                Scene.Audio.Init(Scene.Data);

            // The game screen around the view (phase 3 step 1).
            UWGameScreenUw2.Attach(Camera.main, Scene.Data, Scene);

            // The session's first theme, the world's first walking theme (MAINMENU.C:224 at the end of real_start; UW2 plan
            // phase 5 part A); the menu's theme gives way at once.
            Scene.Audio.MusicUw2?.Walking(UWMusicSelectorUw2.PickFirst);
        }

        /// <summary>The loop's stages of the game tick: the waiting spell's or use's click before the session's attack
        /// (AttackUw2); the light of the player's tile after the movement (WorldViewUw2)
        /// is the session's rule.</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            if (stage == UWTickStage.AttackUw2)
                UpdateWaitingClick();

            return false;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
        }

        /// <summary>
        /// The click that aims the waiting spell or gives the waiting use its target (UWWaitingClickUw2), under the attack's holds:
        /// a conversation, the map, the options or a prompt has the game, and player_attack does not run
        /// meanwhile (spoken to with the weapon drawn back, the blow goes only after the talk).
        /// </summary>
        private void UpdateWaitingClick()
        {
            UWPlayerPolicyUw2 vitals = Scene.Session.PlayerState.PolicyUw2;

            if (Uw2.Screen != null && vitals != null && vitals.Vitals != null && !Uw2.IsModalOpen)
                Uw2.Waiting.Update();
        }
    }
}
