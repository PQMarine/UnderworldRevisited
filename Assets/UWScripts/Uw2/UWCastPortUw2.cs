using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S PORT OF THE PLAYER'S CAST: the screen's runes,
    /// Roaming Sight through UWVitalsUw2. The waiting spell: its click while the game's screens leave the world.
    /// </summary>
    public sealed class UWCastPortUw2 : UWCastPort
    {
        private UWInput Input => Scene.Input;

        private UWSceneUw2 Uw2 => Scene.Uw2;

        public UWCastPortUw2(UWGameSession session, UWSceneObjects scene)
            : base(session, scene)
        {
        }

        /// <summary>The second game's world stands.</summary>
        public override bool IsReady => Uw2.WorldView != null;

        public override void ShowRunes()
        {
            if (Uw2.Screen != null)
                Uw2.Screen.Hud.Runes.Show();
        }

        /// <summary>Roaming Sight with all slots taken: the view leaves all the same (UWExtraSpellRulesUw2).</summary>
        public override void BeginRoamingSightWithoutSpell()
        {
            if (Uw2.Vitals != null)
                Uw2.Vitals.BeginRoamingSightWithoutSpell();
        }

        public override void CarriedThingsGone()
        {
            UWPlayerUseOn.Of(Session).Cancel();
            ShowRunes();
        }

        // ------------------------------------------------- The waiting spell

        public override bool IsBusy => Uw2.WorldView == null || Uw2.IsBusy;

        public override bool TryReadClick(out Ray ray)
        {
            return Uw2.Waiting.TryReadClick(out ray);
        }

        public override bool AimIsLocked => Input.Pointer.IsLookLocked;

        public override bool Accepts(UWEntityInfo target)
        {
            return target.ObjectData != null;
        }
    }
}
