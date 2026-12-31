using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE FIRST GAME'S PORT OF THE PLAYER'S CAST: the HUD's rune icons and shelf,
    /// Roaming Sight without a spell on UWCharacter. The waiting spell: the click by the scheme (IUWUiScheme.TryGetSpellTargetPoint -
    /// the classic right button in the view window, the left one keeps walking; the modern left button under the free pointer or
    /// through the crosshair, not on a window).
    /// </summary>
    public sealed class UWCastPortUw1 : UWCastPort
    {
        private UWInput Input => Scene.Input;

        public UWCastPortUw1(UWGameSession session, UWSceneObjects scene)
            : base(session, scene)
        {
        }

        /// <summary>The interface, UWCharacter and the data there.</summary>
        public override bool IsReady => Scene.GameUi != null && Scene.Character != null && Session.World.Data != null;

        public override void ShowRunes()
        {
            if (Scene.GameUi != null)
                Scene.GameUi.Runes.Show();
        }

        /// <summary>The view leaves without the spell: the one start (UWRoamingSight.Start), its component
        /// on UWCharacter as the spell's own.</summary>
        public override void BeginRoamingSightWithoutSpell()
        {
            UWCharacter character = Scene.Character;

            if (character != null)
                UWRoamingSight.Start(Scene, character.gameObject, true, null);
        }

        public override void CarriedThingsGone()
        {
            UWPlayerUseOn.Of(Session).Cancel();
            ShowRunes();
        }

        // ------------------------------------------------- The waiting spell

        /// <summary>The frame's input does not reach the waiting spell while the screens hold the world (UWWorldInputLoop).</summary>
        public override bool IsBusy => Scene.GameUi == null;

        public override bool TryReadClick(out Ray ray)
        {
            ray = default(Ray);

            bool rightButton = Input.Mouse.PressedFree(Scene.ControlScheme.Controls.Player.Interact);

            if (!rightButton && !Input.Mouse.LeftPressed)
                return false;

            if (!Scene.UiScheme.TryGetSpellTargetPoint(rightButton, Input.Mouse.LeftPressed, out Vector2 at))
                return false;

            ray = Scene.Sight.RayAt(at);

            return true;
        }

        public override bool AimIsLocked => !Scene.UiScheme.IsPointerUnlocked;

        public override bool Accepts(UWEntityInfo target)
        {
            return true;
        }
    }
}
