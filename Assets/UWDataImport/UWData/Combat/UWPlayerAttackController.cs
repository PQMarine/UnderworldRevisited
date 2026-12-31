#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>Where a swing stands, as player_attack reads it: the first game by weap_frame (0 to 2, 3, 6), the second by
    /// the step's flag bits (below 0x40, 0x40, 0x80).</summary>
    public enum UWSwingPoint
    {
        /// <summary>No swing.</summary>
        None,

        /// <summary>Before the hold: a let-go button gives the swing up.</summary>
        LeadIn,

        /// <summary>The hold: the charge runs while the button is down, the release goes on to the blow.</summary>
        Hold,

        /// <summary>On the way from the hold to the blow's step, or past it.</summary>
        Release,

        /// <summary>The blow's step.</summary>
        Strike
    }

    /// <summary>
    /// A GAME'S WEAPON HAND AS THE ATTACK SEES IT: the first game's
    /// UWWeaponSwing, the second game's UWWeaponStepsUw2, each under its screen. The controller asks where the swing
    /// stands and tells it to begin, to go on from the hold, to give up in the lead-in, to stop (a shot), and which gem
    /// step to show (player_attack's set_screen_frame(3, n): 0 none, 1 the press, 1 + charge / 12, 9 full).
    /// </summary>
    public interface IUWSwingView
    {
        /// <summary>The weapon is drawn and stands ready (weap_frame -1): a press may begin a swing.</summary>
        bool IsReady { get; }

        bool IsSwinging { get; }

        UWSwingPoint Point { get; }

        void BeginSwing(AttackTypes kind);

        /// <summary>The button came up on the hold: on to the blow.</summary>
        void ResumeSwing();

        /// <summary>Let go in the lead-in: the weapon goes back to ready.</summary>
        void CancelSwing();

        /// <summary>The swing ends here, the weapon stands ready (a shot, clear_fight_state).</summary>
        void StopSwing();

        void ShowPower(int step);
    }

    /// <summary>
    /// THE GAME AROUND THE ATTACK: what decides whether a press is meant as a blow and may begin one, the weapon in
    /// the hand (a launcher, its ammunition, the charge's speed), and what the attack does to the world - the noise, the
    /// blow, the shot. Both games' host is the session's attack (UWSessionAttack), over the scene's port.
    /// </summary>
    public interface IUWAttackHost
    {
        /// <summary>The attack waits and the button reads as up (the second game's prompts, its paralysis ...).</summary>
        bool IsBusy { get; }

        /// <summary>The press that went down this frame is meant as a blow: it aims at the world, with the game free. It
        /// decides for as long as the button stays down.</summary>
        bool PressAimed(in UWAttackFrameInput frame);

        /// <summary>A held, aimed press may begin a swing now.</summary>
        bool CanBegin(in UWAttackFrameInput frame);

        /// <summary>A launcher is in the hand: the swing is a shot (fire_mode, fixed at the press).</summary>
        bool HoldsLauncher();

        /// <summary>A launcher has its ammunition; false says so (GetPlayerWeapon's refusal).</summary>
        bool CheckAmmunitionToBegin();

        /// <summary>What one charge step adds: the weapon's speed.</summary>
        int ChargeSpeed();

        /// <summary>A swing began (fireMode) or a launcher without ammunition refused (refused).</summary>
        void OnBegin(bool fireMode, bool refused);

        void MakeNoise(int level);

        /// <summary>The blow at its step, with what the release kept (UWPlayerAttackState.Pending...).</summary>
        void Strike();

        /// <summary>The shot on the release after the hold.</summary>
        void Shoot();

        /// <summary>The button came up during a swing, whatever came of it.</summary>
        void OnLetGo();
    }

    /// <summary>
    /// THE PLAYER'S ATTACK, ONCE FOR BOTH GAMES (player_attack, uw1 and uw2 combat/COMBAT.C): run once a
    /// frame at the attack's stage over the frame's input (UWAttackFrameInput), the game's swing (IUWSwingView) and the
    /// game around it (IUWAttackHost). The press begins a swing when the weapon stands ready, the kind chosen there; in
    /// the lead-in a let-go button gives it up; at the hold the button held charges by the weapon's speed every 16 ticks
    /// and is loud, the release keeps the charge, the kind and the ninth and goes on; the blow's step lands the blow
    /// (loud). A launcher's swing (fire mode, fixed at the press) aims at the hold and shoots on the release, if the
    /// pointer aims at the world. The swing's steps are the view's, advanced after this at the drawing.
    /// </summary>
    public sealed class UWPlayerAttackController
    {
        public enum PhaseEnum
        {
            None,

            /// <summary>The lead-in and the hold, the button down.</summary>
            Raising,

            /// <summary>The button came up on the hold, the weapon goes on to the strike's step.</summary>
            Released,

            /// <summary>The blow is done, the weapon comes back.</summary>
            Struck
        }

        /// <summary>Over a fixed state (the checks).</summary>
        public UWPlayerAttackController(UWPlayerAttackState state)
        {
            _state = () => state;
        }

        /// <summary>Over the state state gives each time it is asked (the game: the current session player's).</summary>
        public UWPlayerAttackController(System.Func<UWPlayerAttackState> state)
        {
            _state = state;
        }

        private readonly System.Func<UWPlayerAttackState> _state;

        /// <summary>The press, the kind, the charge and what the release kept.</summary>
        public UWPlayerAttackState State => _state();

        public PhaseEnum Phase { get; private set; } = PhaseEnum.None;

        /// <summary>A launcher is in this swing (fire_mode).</summary>
        public bool IsFireMode { get; private set; }

        /// <summary>The launcher is drawn: the aiming pointer, and a release shoots.</summary>
        public bool IsAiming { get; private set; }

        /// <summary>The button went down where a blow is meant; that decides for as long as it stays down.</summary>
        public bool IsAimed { get; private set; }

        /// <summary>A launcher without ammunition refused the press; spent until the button is up (mouse_release).</summary>
        public bool IsRefused { get; private set; }

        /// <summary>
        /// One frame of the attack. fineTicks the frame's fine ticks of the session clock, chargeStepTicks the rule
        /// set's charge step (combat.player.chargeStepTicks). The caller does not run it while a screen of the game's own
        /// has it (the original's player_attack does not run then).
        /// </summary>
        public void Run(in UWAttackFrameInput frame, IUWSwingView view, IUWAttackHost host, int fineTicks, int chargeStepTicks)
        {
            if (frame.WentDown)
            {
                State.FromPad = frame.FromPad;
                IsAimed = host.PressAimed(frame);
                State.PressInViewport = IsAimed;
            }

            if (IsRefused && !frame.Held)
                IsRefused = false;

            // PRESSED AGAIN DURING A BLOW, the next starts when the weapon is ready and the button still down.
            if (Phase == PhaseEnum.None)
            {
                if (host.CanBegin(frame) && view.IsReady && IsAimed && frame.Held && !IsRefused)
                    Begin(frame, view, host);

                return;
            }

            if (!view.IsSwinging)
            {
                Finish(view);

                return;
            }

            UWSwingPoint point = view.Point;
            bool held = !host.IsBusy && frame.Held;

            if (IsFireMode)
            {
                RunShot(frame, view, host, point, held);

                return;
            }

            if (Phase == PhaseEnum.Raising)
            {
                if (point == UWSwingPoint.LeadIn || point == UWSwingPoint.None)
                {
                    if (!held)
                    {
                        view.CancelSwing();
                        Finish(view);
                        host.OnLetGo();
                    }

                    return;
                }

                if (point == UWSwingPoint.Hold)
                {
                    if (held)
                    {
                        host.MakeNoise(UWPlayerNoise.ChargingNoise);
                        State.StepCharge(fineTicks, chargeStepTicks);
                        view.ShowPower(UWPowerGem.GetFrame(State.PlayPow));

                        return;
                    }

                    State.Release(true);
                    Phase = PhaseEnum.Released;
                    view.ResumeSwing();
                    host.OnLetGo();

                    return;
                }
            }

            if (point == UWSwingPoint.Strike && Phase != PhaseEnum.Struck)
            {
                if (Phase == PhaseEnum.Raising)
                    State.Release(true);

                Phase = PhaseEnum.Struck;
                view.ShowPower(0);
                host.MakeNoise(UWPlayerNoise.StrikeNoise);

                if (State.TakePendingBlow())
                    host.Strike();
            }
        }

        /// <summary>clear_fight_state: a blow under way ends here, the weapon ready.</summary>
        public void Clear(IUWSwingView view)
        {
            IsAimed = false;

            if (Phase == PhaseEnum.None || view == null)
                return;

            view.StopSwing();
            Finish(view);
        }

        /// <summary>Forgets the swing without telling the weapon - the weapon went away or came out:
        /// the charge, a blow waiting for its step, the phase.</summary>
        public void Reset()
        {
            State.Reset();
            Phase = PhaseEnum.None;
            IsFireMode = false;
            IsAiming = false;
        }

        /// <summary>player_attack's fire_mode: let go before the hold, nothing flies; at the hold the gem goes full and the
        /// aiming pointer comes up; the release after it shoots, if the pointer aims at the world.</summary>
        private void RunShot(in UWAttackFrameInput frame, IUWSwingView view, IUWAttackHost host, UWSwingPoint point,
            bool held)
        {
            if (point == UWSwingPoint.LeadIn || point == UWSwingPoint.None)
            {
                if (!held)
                {
                    view.CancelSwing();
                    Finish(view);
                    host.OnLetGo();
                }

                return;
            }

            if (!IsAiming)
            {
                IsAiming = true;
                view.ShowPower(UWPowerGem.RangedFrame);

                return;
            }

            if (held)
                return;

            if (!host.IsBusy && (State.FromPad || frame.PointerAimsAtWorld))
                host.Shoot();

            view.StopSwing();
            Finish(view);
            host.OnLetGo();
        }

        private void Begin(in UWAttackFrameInput frame, IUWSwingView view, IUWAttackHost host)
        {
            IsFireMode = host.HoldsLauncher();

            // A launcher without its ammunition says so and does not begin (GetPlayerWeapon).
            if (IsFireMode && !host.CheckAmmunitionToBegin())
            {
                IsFireMode = false;
                IsRefused = true;
                host.OnBegin(true, true);

                return;
            }

            host.OnBegin(IsFireMode, false);

            // The kind and the clicked column the frame's source gives.
            State.SetKind(frame.Kind);

            if (frame.Column != UWAttackFrameInput.NoColumn)
                State.SetColumn(frame.Column);

            State.Begin(host.ChargeSpeed());
            Phase = PhaseEnum.Raising;
            view.BeginSwing(frame.Kind);
            view.ShowPower(1);
        }

        private void Finish(IUWSwingView view)
        {
            Phase = PhaseEnum.None;
            IsFireMode = false;
            IsAiming = false;
            State.IsAttacking = false;
            State.ClearCharge();
            view.ShowPower(0);
        }
    }
}
