using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE PLAYER'S CAST (IUWCastPort), what both games share of it: the session, its waiting spell
    /// (UWPendingSpell), the view's swing and the missile's aim (UWAttackPort's). What the waiting spell asks of its game - which
    /// click aims it, and where it goes without one - is the game's port too.
    /// </summary>
    public abstract class UWCastPort : IUWCastPort
    {
        protected UWCastPort(UWGameSession session, UWSceneObjects scene)
        {
            Session = session;
            Scene = scene;
            PendingSpell = new UWPendingSpell(session, scene, this);
        }

        /// <summary>The session this port is registered with.</summary>
        protected UWGameSession Session { get; }

        /// <summary>The scene's objects, those of the scene that is loaded.</summary>
        protected UWSceneObjects Scene { get; }

        /// <summary>This session's waiting spell.</summary>
        public UWPendingSpell PendingSpell { get; }

        public abstract bool IsReady { get; }

        /// <summary>try_cast returns while GameInputMode is not 0.</summary>
        public bool InAnotherInputMode => Scene.Controller.IsPartway;

        public abstract void ShowRunes();

        public abstract void BeginRoamingSightWithoutSpell();

        public abstract void CarriedThingsGone();

        public void SwingView(int steps)
        {
            UWPlayerLook look = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerLook>() : null;

            if (look != null)
                look.Swing(steps);
        }

        public void SpellWaits()
        {
            PendingSpell.Begin();
        }

        public void ReleaseSpell()
        {
            PendingSpell.Fire();
        }

        // ------------------------------------------------- What the waiting spell asks (UWPendingSpell)

        /// <summary>The game's screens hold the world: a waiting spell takes no click (the second game's conversation, map,
        /// options, questions, pages, paralysis; the first game's frame input does not reach it then).</summary>
        public abstract bool IsBusy { get; }

        /// <summary>The click that aims the waiting spell, and the ray it goes along: the classic right button in the view,
        /// the modern left button under the free pointer (not on a window) or the attack button through the crosshair.
        /// False without such a click this frame.</summary>
        public abstract bool TryReadClick(out Ray ray);

        /// <summary>Whether the modern aim is the crosshair now (a missile flies at once after its cast).</summary>
        public abstract bool AimIsLocked { get; }

        /// <summary>The missile's heading and pitch: the classic pointer in the view window, else along aim (the click's
        /// ray), else through the crosshair: a wand's, and a cast's with the aim locked.</summary>
        public void AimMissile(Ray? aim, int speedByte, out int heading, out int pitch)
        {
            UWAttackPort.Of(Session).AimMissile(aim ?? UWWorldPicker.CrosshairRay(Scene.ViewCamera), speedByte, out heading, out pitch);
        }

        /// <summary>A target under the click that the spell may take at all: the second game asks for its record, the first game's
        /// spell is spent on a wall or a door frame too.</summary>
        public abstract bool Accepts(UWEntityInfo target);
    }
}
