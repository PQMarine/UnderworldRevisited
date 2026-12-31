using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// WHAT A GESTURE AT A THING IN THE WORLD COMES TO, for both schemes and both games: a creature is talked to, anything else
    /// is the session's use (UWSessionUse: player_3duse's reach and line, UseObj's dispatch, the use trigger and the thing's
    /// spell).
    /// </summary>
    public sealed class UWWorldUse
    {
        private readonly UWSceneObjects _scene;

        public UWWorldUse(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>
        /// THE AUTOMATIC KEY: the scheme's (UWUiSchemePolicy.KeyUsedAutomatically, the modern one) and the player's switch
        /// (UWUserSettings.AutoKey, Gameplay, Aids). Off, the key is used by hand as in the original, and the crosshair
        /// shows no key (UWModernWorldInput.TryGetCrosshairLock). One search serves both games (UWDoorUse.KeyAtHand).
        /// </summary>
        public bool KeyUsedAutomatically => _scene.UiScheme.Policy.KeyUsedAutomatically && _scene.Settings.AutoKey;

        /// <summary>
        /// player_3dget's branch for what is not taken: whom one talks to (IUWConversationVariant.IsTalkedTo) is talked to as
        /// far as the eye sees, without a reach of its own as in the original, beyond the light's band nothing happens;
        /// anything else is used. Nothing for a surface.
        /// </summary>
        public void TalkOrUse(UWEntityInfo target)
        {
            if (target == null || target.ObjectData == null)
                return;

            UWGameSession session = _scene.Session;

            if (!session.Game.Conversation.IsTalkedTo(target.ObjectData))
                session.Use.Use(target.ObjectData);
            else if (_scene.Sight.Sees(target.transform.position))
                session.Talk.TalkTo(target.ObjectData);
        }
    }
}
