using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE ATTACK (IUWAttackPort), what both games share of it: the blow's show at the struck body
    /// (UWPlayerMelee), what a hit looks like (UWHitFeedback), and where a shot, a throw of a spell and a wand go. The attack
    /// itself is the session's (UWSessionAttack). Each game's port answers for its button, its screens, its view window and its
    /// eyes.
    /// </summary>
    public abstract class UWAttackPort : IUWAttackPort
    {
        private readonly UWPlayerMelee _melee;

        protected UWAttackPort(UWGameSession session, UWSceneObjects scene)
        {
            Session = session;
            Scene = scene;
            Feedback = new UWHitFeedback(session, scene);
            _melee = new UWPlayerMelee(session, scene, Feedback);
        }

        /// <summary>A game's attack port, its session's.</summary>
        public static UWAttackPort Of(UWGameSession session) => (UWAttackPort)session.Ports.Attack;

        /// <summary>The session this port is registered with.</summary>
        protected UWGameSession Session { get; }

        /// <summary>The scene's objects, those of the scene that is loaded.</summary>
        protected UWSceneObjects Scene { get; }

        /// <summary>What a hit of the player's looks like, by blow or by missile.</summary>
        public UWHitFeedback Feedback { get; }

        public abstract bool HoldsWeapon { get; }

        public abstract bool HoldsAttack { get; }

        public abstract bool FightCommand { get; }

        public abstract bool IsModal { get; }

        public abstract bool IsBusy { get; }

        public abstract void WriteInput(UWSessionAttack attack);

        public abstract bool PressFree(in UWAttackFrameInput frame);

        public abstract bool CanBegin(in UWAttackFrameInput frame);

        /// <summary>The button came up: the pointer's world gesture ends with it.</summary>
        public void OnLetGo()
        {
            Scene.WorldInput.Classic.CancelPointer();
        }

        public void ShowStrike(UWStrikeResult result)
        {
            _melee.Show(result);
        }

        // ------------------------------------------------- The aim

        /// <summary>The shot's aim: the classic pointer in the view window, else where the free pointer stands on the world or
        /// along the crosshair.</summary>
        public void AimMissile(int speedByte, out int heading, out int pitch)
        {
            AimMissile(ShotRay, speedByte, out heading, out pitch);
        }

        /// <summary>The same with the modern ray given (a spell's click, a wand's view).</summary>
        public void AimMissile(Ray modern, int speedByte, out int heading, out int pitch)
        {
            if (!TryAimAtPointer(out heading, out pitch))
                UWMissiles.AimFromDirection(modern.direction, speedByte, out heading, out pitch);
        }

        /// <summary>The original's aim from the pointer in the view window (InitPlayerProjectilesValues, player_settr); false in
        /// the modern scheme.</summary>
        protected abstract bool TryAimAtPointer(out int heading, out int pitch);

        /// <summary>The modern shot's ray, as E and Q aim (UWModernWorldInput.AimRay): the free pointer's on the world, else the
        /// view's.</summary>
        public Ray ShotRay => Scene.WorldInput.Modern.AimRay();
    }
}
