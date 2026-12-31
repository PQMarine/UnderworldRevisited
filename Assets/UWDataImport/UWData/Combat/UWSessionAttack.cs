#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE ATTACK: what of the player's attack is a
    /// picture's or the interface's and stays the front end's - the screens that hold the weapon or the attack, the press
    /// another thing of the game took, the let-go's note, the strike's show, the shot's aim,
    /// the second game's fight command and its modal screens. Each game's front end is one. Without a
    /// port the rules run on: nothing holds, every press is free, no show, a shot aims straight ahead.
    /// </summary>
    public interface IUWAttackPort
    {
        /// <summary>The weapon's stages do not run at all: the first game's conversation, map, yes/no question or window
        /// picture (the original's main loop stands under them).</summary>
        bool HoldsWeapon { get; }

        /// <summary>player_attack does not run this frame: a screen of the game's own has the game; afterwards the button as
        /// it is then decides.</summary>
        bool HoldsAttack { get; }

        /// <summary>The attack waits and the button reads as up (IUWAttackHost.IsBusy).</summary>
        bool IsBusy { get; }

        /// <summary>Beside aiming at the world: nothing else of the game took this press (a page, a spell, a drop).</summary>
        bool PressFree(in UWAttackFrameInput frame);

        /// <summary>A held, aimed press may begin a swing now.</summary>
        bool CanBegin(in UWAttackFrameInput frame);

        /// <summary>The button came up during a swing.</summary>
        void OnLetGo();

        /// <summary>The button and where it aims as the devices read them now, given to the attack (UWSessionAttack.TakeInput).
        /// Asked once a frame before the tick, while neither the weapon nor the attack is held (UWSessionAttack.ReadInput).</summary>
        void WriteInput(UWSessionAttack attack);

        /// <summary>The blow's result shown: the sounds, the spark, blood, the eyes.</summary>
        void ShowStrike(UWStrikeResult result);

        /// <summary>Where the shot goes: heading in 256ths of a turn, 0 north, and the missile's pitch.</summary>
        void AimMissile(int speedByte, out int heading, out int pitch);

        /// <summary>The second game's fight command wants the weapon drawn (its hand's step; the session's command decides
        /// without a port).</summary>
        bool FightCommand { get; }

        /// <summary>The second game's screen of its own is in front: the hand's swing stands.</summary>
        bool IsModal { get; }
    }

    /// <summary>
    /// THE PLAYER'S ATTACK AS A STAGE OF THE SESSION, ONCE FOR BOTH GAMES: player_attack (UWPlayerAttackController) over the
    /// frame's input the front end wrote before the tick (TakeInput) or a run's scripted frame, the session player's hand (the first game's
    /// UWWeaponSwing, the second game's UWWeaponStepsUw2) and the game around it answered here: the launcher and its
    /// ammunition, the charge speed of the weapon in hand, the noise on the vitals, the blow by UWPlayerStrikeRules on the
    /// session's world, motion and placement, the shot by UWPlayerRangedRules on the session's missiles. The kind and the
    /// column are taken by the scheme's source at the run, the view's pitch the session player's. What is the front end's is
    /// IUWAttackPort's.
    /// </summary>
    public sealed class UWSessionAttack : IUWAttackHost
    {
        private readonly UWGameSession _session;

        public UWSessionAttack(UWGameSession session)
        {
            _session = session;
            _strikeHost = new SessionStrikeHost(session);
            Controller = new UWPlayerAttackController(() => _session.PlayerState.Attack);
        }

        /// <summary>player_attack itself.</summary>
        public UWPlayerAttackController Controller { get; }

        /// <summary>The front end's port, null without one.</summary>
        private IUWAttackPort? Port => _session.Ports.Attack;

        private UWAttackFrameInput _input;

        private UWAttackKindSource _source;

        private float _upInView = 0.5f;

        private float _acrossInView = 0.5f;

        private float _upOnScreen = 0.5f;

        /// <summary>
        /// THE FRAME'S INPUT FROM THE PORT, before the tick: its devices are read (IUWAttackPort.WriteInput), but not while it
        /// holds the weapon or the attack, as player_attack did not read them then.
        /// </summary>
        public void ReadInput()
        {
            IUWAttackPort? port = Port;

            if (port == null || port.HoldsWeapon || port.HoldsAttack)
                TakeNoInput();
            else
                port.WriteInput(this);
        }

        /// <summary>
        /// THE FRAME'S INPUT, written by the front end before the tick (D158 (a)): the button and where it aims as its
        /// devices read them, the scheme's source of the kind and the pointer's place - in the view window from the bottom
        /// and the left, and on the screen from the bottom. The kind is taken at the run (Frame).
        /// </summary>
        public void TakeInput(in UWAttackFrameInput devices, UWAttackKindSource source, float upInView, float acrossInView,
            float upOnScreen)
        {
            _input = devices;
            _source = source;
            _upInView = upInView;
            _acrossInView = acrossInView;
            _upOnScreen = upOnScreen;
        }

        /// <summary>No input this frame (no port, or a screen holds the attack).</summary>
        public void TakeNoInput()
        {
            TakeInput(default(UWAttackFrameInput), _source, 0.5f, 0.5f, 0.5f);
        }

        /// <summary>The frame the attack reads: a run's scripted one (UWRunScript.Attack), or the written input with the kind
        /// and the column by the scheme's source - the classic pointer's ninth of the view, the modern free pointer's third of
        /// the screen, the modern locked view's pitch.</summary>
        public UWAttackFrameInput Frame()
        {
            if (_session.Program.Script.Attack.HasValue)
                return _session.Program.Script.Attack.Value;

            UWAttackFrameInput frame = _input;

            frame.AimBy(_source, _upInView, _acrossInView, _upOnScreen, _session.PlayerState.ViewPitch);

            return frame;
        }

        private bool StepAttack => _session.Game.Facts.Combat.StepAttack;

        /// <summary>The hand the attack swings: the session player's, by the game.</summary>
        public IUWSwingView Hand => StepAttack ? (IUWSwingView)_session.PlayerState.StepsUw2 : _session.PlayerState.Swing;

        /// <summary>The press, the kind, the charge and what the release kept.</summary>
        public UWPlayerAttackState State => Controller.State;

        /// <summary>A launcher's swing is at its hold: the aiming pointer, and a release shoots.</summary>
        public bool IsAiming => Controller.IsAiming;

        /// <summary>
        /// One frame of the attack at the game's attack stage (the first game's Weapon after the physics, player_attack in
        /// display_scr; the second game's AttackUw2): not while the port holds the weapon or the attack, nor without the
        /// player's vitals or the first game's hand. True when it ran.
        /// </summary>
        public bool Run()
        {
            IUWAttackPort? port = Port;

            if (_session.PlayerState.Vitals == null || (!StepAttack && !_session.PlayerState.HasSwing))
                return false;

            if (port != null && (port.HoldsWeapon || port.HoldsAttack))
                return false;

            Controller.Run(Frame(), Hand, this, _session.Clock.FrameFineTicks, _session.Rules.Combat.Player.ChargeStepTicks);

            return true;
        }

        /// <summary>clear_fight_state: a blow under way ends here, the weapon ready.</summary>
        public void Clear()
        {
            Controller.Clear(Hand);
        }

        /// <summary>The weapon went away or came out: the charge, a blow waiting for its step, the phase are forgotten.</summary>
        public void Reset()
        {
            Controller.Reset();
        }

        // ------------------------------------------------- The game around the attack (IUWAttackHost)

        private DataImport? Data => _session.World.Data;

        private UWInventoryModel? Inventory => _session.PlayerState.Inventory;

        /// <summary>What the main hand holds, null when empty.</summary>
        public UWObject? WeaponInHand()
        {
            UWInventoryModel? inventory = Inventory;

            return inventory != null ? inventory.GetEquipped(inventory.MainHandSlot) : null;
        }

        bool IUWAttackHost.IsBusy => Port != null && Port.IsBusy;

        bool IUWAttackHost.PressAimed(in UWAttackFrameInput frame)
        {
            return frame.AimsAtWorld && (Port == null || Port.PressFree(frame));
        }

        bool IUWAttackHost.CanBegin(in UWAttackFrameInput frame)
        {
            return Port == null || Port.CanBegin(frame);
        }

        bool IUWAttackHost.HoldsLauncher()
        {
            return _session.PlayerRangedRules.LauncherInHand(Inventory, out _) != null;
        }

        /// <summary>A LAUNCHER WITHOUT AMMUNITION does not begin at all: the message at once, and the press is spent until the
        /// button comes up, as check_ammo's caller does with mouse_release.</summary>
        bool IUWAttackHost.CheckAmmunitionToBegin()
        {
            return _session.PlayerRangedRules.CheckAmmunitionToBegin(Inventory, _strikeHost);
        }

        int IUWAttackHost.ChargeSpeed()
        {
            DataImport? data = Data;
            UWObject? weapon = WeaponInHand();

            return UWPlayerAttackState.ChargeSpeedOf(data != null ? data.GameData.ObjectClassProperties : null, weapon != null ? weapon.ID : -1);
        }

        /// <summary>The second game's player_weapon: the kind GetPlayerWeapon found (UWSessionPlayer.LastWeaponKind). The first game
        /// has none.</summary>
        void IUWAttackHost.OnBegin(bool fireMode, bool refused)
        {
            if (!StepAttack)
                return;

            UWSessionPlayer player = _session.PlayerState;

            if (refused)
            {
                player.TakeWeaponKind(UWCombatVariantUw2.LauncherWithoutAmmunition);
                return;
            }

            UWObject? swung = WeaponInHand();

            player.TakeWeaponKind(fireMode ? UWCombatVariantUw2.LauncherWeapon
                : _session.Game.Combat.PlayerWeaponKind(swung != null ? swung.ID : UWCombat.FistObjectId));
        }

        void IUWAttackHost.MakeNoise(int level)
        {
            _session.PlayerState.Vitals?.Noise.MakeNoise(level);
        }

        /// <summary>
        /// The blow at the swing's strike step (UWPlayerStrikeRules.Strike over the session's world, its motion's mobiles and
        /// the level's placement once built), then the port's show and the special weapon's power (UWWeaponPowersUw2). The second game takes its status as it is at the blow
        /// (the worn and the cast).
        /// </summary>
        void IUWAttackHost.Strike()
        {
            if (State.PendingKind == AttackTypes.Ready)
                return;

            if (StepAttack)
                _session.PlayerState.Host?.RefreshStatus();

            UWSessionWorld world = _session.World;
            UWStrikeResult result = _session.PlayerStrikeRules.Strike(world.LevelWorld, world.Motion != null ? world.Motion.Mobile : null,
                Placement, Data, Inventory, _session.PlayerState.Vitals, State, _strikeHost);

            Port?.ShowStrike(result);

            if (result.PowerFires)
                _session.WeaponPowersUw2.Fire(result);
        }

        /// <summary>The level's placement once built, where a worn-out piece's debris lies.</summary>
        private UWWorldPlacement? Placement => _session.World.CurrentLevel != null && _session.World.IsLevelBuilt ? _session.World.Placement : null;

        /// <summary>A critical hit on the player wears the piece the body part picks (UWPlayerStrikeRules.WearOnCriticalHit) -
        /// the creature's blow, from the player's defender.</summary>
        public void WearOnCriticalHit(int part)
        {
            if (Data != null && Inventory != null)
                _session.PlayerStrikeRules.WearOnCriticalHit(Placement, Data, Inventory, _strikeHost, part);
        }

        /// <summary>
        /// A LAUNCHER SHOOTS ON RELEASE, not at a hit frame: PlayerCombat_seg022_11BA calls the release
        /// (see MissileRelease_seg025_9F in UWPlayerRangedRules and UWCombatVariantUw1) the moment the button comes up, with the
        /// pointer in the view window (seg013_1CC9_115) - twang, launch sound and the no-room
        /// message come at once. Only with the pointer in the world on the release (uw1
        /// combat/COMBAT.C:692-695) - the controller asks. Without a port the shot goes straight ahead.
        /// </summary>
        void IUWAttackHost.Shoot()
        {
            UWSessionWorld world = _session.World;
            IUWAttackPort? port = Port;

            _session.PlayerRangedRules.Shoot(Inventory, _session.PlayerState.Vitals, world.Motion != null ? world.Motion.Missiles : null,
                _session.Presentation, _strikeHost, port != null ? (UWMissileAimer)port.AimMissile : AimAhead);
        }

        private readonly SessionStrikeHost _strikeHost;

        /// <summary>
        /// WHAT THE BLOW'S AND THE SHOT'S RULES ASK FOR (IUWStrikeHost), from the session - the
        /// attack bonus and the poison's share of the second game's policy (Valor, the poisoned weapon; the first game's are
        /// 0), the status pass after wear, the lines the session's.
        /// </summary>
        private sealed class SessionStrikeHost : IUWStrikeHost
        {
            private readonly UWGameSession _session;

            public SessionStrikeHost(UWGameSession session)
            {
                _session = session;
            }

            private UWPlayerPolicyUw2? Policy => _session.PlayerState.Policy as UWPlayerPolicyUw2;

            public int MeleeAttackBonus => Policy != null ? Policy.Valor : 0;

            public int PoisonWeaponShare => Policy != null ? Policy.PoisonWeaponShare : 0;

            public void EquipmentWorn()
            {
                _session.PlayerState.Host?.RefreshStatus();
            }

            public void AddMessage(string message)
            {
                _session.Presentation.AddMessage(message);
            }

            public void AddGeneralMessage(int index)
            {
                _session.Presentation.AddGeneralMessage(index);
            }

            public string GetGeneralMessage(int index)
            {
                return _session.Presentation.GetGeneralMessage(index);
            }
        }

        /// <summary>No port: the shot flies along the player's heading, level.</summary>
        private void AimAhead(int speedByte, out int heading, out int pitch)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            heading = motion != null ? (motion.CameraYaw >> 8) & 0xFF : 0;
            pitch = 0;
        }

        void IUWAttackHost.OnLetGo()
        {
            Port?.OnLetGo();
        }
    }
}
