namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SCENE'S SEAT AT THE ATTACK (cleanup plan 2 phase G step G-f3d-2, 2026-12-19): what of the player's attack is a
	/// picture's or the interface's and stays the front end's - the screens that hold the weapon or the attack, the press
	/// another thing of the game took, the let-go's note, the strike's lines and its show, the shot's aim and its shooter,
	/// the second game's fight command and its modal screens. Unity's is UWAttackScene over each game's seat. Without a
	/// seat the rules run on: nothing holds, every press is free, no show, a shot aims straight ahead.
	/// </summary>
	public interface IUWAttackScene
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
		bool PressFree(in UWAttackFrameInput pOFrame);

		/// <summary>A held, aimed press may begin a swing now.</summary>
		bool CanBegin(in UWAttackFrameInput pOFrame);

		/// <summary>The button came up during a swing.</summary>
		void OnLetGo();

		/// <summary>Whom the blow asks for its lines, the status's bonus, the poison's share and the worn equipment.</summary>
		IUWStrikeHost StrikeHost { get; }

		/// <summary>The blow's result shown: the sounds, the spark, blood, the eyes, the special weapon's power.</summary>
		void ShowStrike(UWStrikeResult pOResult);

		/// <summary>Whom the shot's flight reports to.</summary>
		object Shooter { get; }

		/// <summary>Where the shot goes: heading in 256ths of a turn, 0 north, and the missile's pitch.</summary>
		void AimMissile(int piSpeedByte, out int piHeading, out int piPitch);

		/// <summary>The second game's fight command wants the weapon drawn (its hand's step; the session's command decides
		/// without a seat, G-f4c-2).</summary>
		bool FightCommand { get; }

		/// <summary>The second game's screen of its own is in front: the hand's swing stands.</summary>
		bool IsModal { get; }
	}

	/// <summary>
	/// THE PLAYER'S ATTACK AS A STAGE OF THE SESSION, ONCE FOR BOTH GAMES (cleanup plan 2 phase G step G-f3d-2, 2026-12-19;
	/// UWPlayerAttackHost in Unity until then): player_attack (UWPlayerAttackController) over the frame's input the front end
	/// wrote before the tick (TakeInput; D158 (a)) or a run's scripted frame, the session player's hand (the first game's
	/// UWWeaponSwing, the second game's UWWeaponStepsUw2) and the game around it answered here: the launcher and its
	/// ammunition, the charge speed of the weapon in hand, the noise on the vitals, the blow by UWPlayerStrikeRules on the
	/// session's world, motion and placement, the shot by UWPlayerRangedRules on the session's missiles. The kind and the
	/// column are taken by the scheme's source at the run, the view's pitch the session player's. What is the scene's is
	/// IUWAttackScene's.
	/// </summary>
	public sealed class UWSessionAttack : IUWAttackHost
	{
		private readonly UWGameSession mOSession;

		public UWSessionAttack(UWGameSession pOSession)
		{
			mOSession = pOSession;
			Controller = new UWPlayerAttackController(() => mOSession.PlayerState.Attack);
		}

		/// <summary>player_attack itself.</summary>
		public UWPlayerAttackController Controller { get; }

		/// <summary>The scene's seat, null without one.</summary>
		public IUWAttackScene Scene { get; private set; }

		/// <summary>The front end's seat for the frames to come (each frame before the tick; null: none).</summary>
		public void UseScene(IUWAttackScene pIScene)
		{
			Scene = pIScene;
		}

		private UWAttackFrameInput mOInput;

		private UWAttackKindSource meSource;

		private float mfUpInView = 0.5f;

		private float mfAcrossInView = 0.5f;

		private float mfUpOnScreen = 0.5f;

		/// <summary>
		/// THE FRAME'S INPUT, written by the front end before the tick (D158 (a)): the button and where it aims as its
		/// devices read them, the scheme's source of the kind and the pointer's place - in the view window from the bottom
		/// and the left, and on the screen from the bottom. The kind is taken at the run (Frame).
		/// </summary>
		public void TakeInput(in UWAttackFrameInput pODevices, UWAttackKindSource peSource, float pfUpInView, float pfAcrossInView,
			float pfUpOnScreen)
		{
			mOInput = pODevices;
			meSource = peSource;
			mfUpInView = pfUpInView;
			mfAcrossInView = pfAcrossInView;
			mfUpOnScreen = pfUpOnScreen;
		}

		/// <summary>No input this frame (no seat, or a screen holds the attack).</summary>
		public void TakeNoInput()
		{
			TakeInput(default(UWAttackFrameInput), meSource, 0.5f, 0.5f, 0.5f);
		}

		/// <summary>The frame the attack reads: a run's scripted one (UWAttackFrameScript), or the written input with the kind
		/// and the column by the scheme's source - the classic pointer's ninth of the view, the modern free pointer's third of
		/// the screen, the modern locked view's pitch.</summary>
		public UWAttackFrameInput Frame()
		{
			if (UWAttackFrameScript.Scripted.HasValue)
				return UWAttackFrameScript.Scripted.Value;

			UWAttackFrameInput lOFrame = mOInput;

			lOFrame.AimBy(meSource, mfUpInView, mfAcrossInView, mfUpOnScreen, mOSession.PlayerState.ViewPitch);

			return lOFrame;
		}

		private bool fSecondGame => mOSession.Game.Game == UWGame.Uw2;

		/// <summary>The hand the attack swings: the session player's, by the game.</summary>
		public IUWSwingView Hand => fSecondGame ? (IUWSwingView)mOSession.PlayerState.StepsUw2 : mOSession.PlayerState.Swing;

		/// <summary>The press, the kind, the charge and what the release kept.</summary>
		public UWPlayerAttackState State => Controller.State;

		/// <summary>A launcher's swing is at its hold: the aiming pointer, and a release shoots.</summary>
		public bool IsAiming => Controller.IsAiming;

		/// <summary>
		/// One frame of the attack at the game's attack stage (the first game's Weapon after the physics, player_attack in
		/// display_scr; the second game's AttackUw2): not while the seat holds the weapon or the attack, nor without the
		/// player's vitals or the first game's hand. True when it ran.
		/// </summary>
		public bool Run()
		{
			IUWAttackScene lIScene = Scene;

			if (mOSession.PlayerState.Vitals == null || (!fSecondGame && !mOSession.PlayerState.HasSwing))
				return false;

			if (lIScene != null && (lIScene.HoldsWeapon || lIScene.HoldsAttack))
				return false;

			Controller.Run(Frame(), Hand, this, mOSession.Clock.FrameFineTicks, UWRules.Current.Combat.Player.ChargeStepTicks);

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

		private DataImport fData => mOSession.World.Data;

		private UWInventoryModel fInventory => mOSession.PlayerState.Inventory;

		/// <summary>What the main hand holds, null when empty.</summary>
		public UWObject WeaponInHand()
		{
			UWInventoryModel lOInventory = fInventory;

			return lOInventory != null ? lOInventory.GetEquipped(lOInventory.MainHandSlot) : null;
		}

		bool IUWAttackHost.IsBusy => Scene != null && Scene.IsBusy;

		bool IUWAttackHost.PressAimed(in UWAttackFrameInput pOFrame)
		{
			return pOFrame.AimsAtWorld && (Scene == null || Scene.PressFree(pOFrame));
		}

		bool IUWAttackHost.CanBegin(in UWAttackFrameInput pOFrame)
		{
			return Scene == null || Scene.CanBegin(pOFrame);
		}

		bool IUWAttackHost.HoldsLauncher()
		{
			return UWPlayerRangedRules.LauncherInHand(fData, fInventory, out _) != null;
		}

		/// <summary>A LAUNCHER WITHOUT AMMUNITION does not begin at all: the message at once, and the press is spent until the
		/// button comes up, as check_ammo's caller does with mouse_release.</summary>
		bool IUWAttackHost.CheckAmmunitionToBegin()
		{
			return UWPlayerRangedRules.CheckAmmunitionToBegin(fData, fInventory, fStrikeHost);
		}

		int IUWAttackHost.ChargeSpeed()
		{
			DataImport lOData = fData;
			UWObject lOWeapon = WeaponInHand();

			return UWPlayerAttackState.ChargeSpeedOf(lOData != null ? lOData.ObjectClassProperties : null, lOWeapon != null ? lOWeapon.ID : -1);
		}

		/// <summary>The second game's player_weapon: the kind GetPlayerWeapon found (UWSessionPlayer.LastWeaponKind; the
		/// second game's seat until G-f3d-2). The first game has none.</summary>
		void IUWAttackHost.OnBegin(bool pbFireMode, bool pbRefused)
		{
			if (!fSecondGame)
				return;

			UWSessionPlayer lOPlayer = mOSession.PlayerState;

			if (pbRefused)
			{
				lOPlayer.TakeWeaponKind(UWCombatVariantUw2.LauncherWithoutAmmunition);
				return;
			}

			UWObject lOSwung = WeaponInHand();

			lOPlayer.TakeWeaponKind(pbFireMode ? UWCombatVariantUw2.LauncherWeapon
				: mOSession.Game.Combat.PlayerWeaponKind(lOSwung != null ? lOSwung.ID : UWCombat.FistObjectId));
		}

		void IUWAttackHost.MakeNoise(int piLevel)
		{
			mOSession.PlayerState.Vitals?.MakeNoise(piLevel);
		}

		/// <summary>
		/// The blow at the swing's strike step (UWPlayerStrikeRules.Strike over the session's world, its motion's mobiles and
		/// the level's placement once built), then the seat's show. The second game takes its status as it is at the blow
		/// (the worn and the cast; its seat until G-f3d-2).
		/// </summary>
		void IUWAttackHost.Strike()
		{
			if (State.PendingKind == AttackTypes.Ready)
				return;

			if (fSecondGame)
				mOSession.PlayerState.Host?.RefreshStatus();

			UWSessionWorld lOWorld = mOSession.World;
			UWWorldPlacement lOPlacement = lOWorld.CurrentLevel != null && lOWorld.IsLevelBuilt ? lOWorld.Placement : null;
			UWStrikeResult lOResult = UWPlayerStrikeRules.Strike(lOWorld.LevelWorld, lOWorld.Motion != null ? lOWorld.Motion.Mobile : null,
				lOPlacement, fData, fInventory, mOSession.PlayerState.Vitals, State, fStrikeHost);

			if (Scene != null)
				Scene.ShowStrike(lOResult);
		}

		/// <summary>
		/// A LAUNCHER SHOOTS ON RELEASE, not at a hit frame: PlayerCombat_seg022_11BA calls the release
		/// (see MissileRelease_seg025_9F in UWPlayerRangedRules and UWCombatVariantUw1) the moment the button comes up, with the
		/// pointer in the view window (seg013_1CC9_115) - twang, launch sound and the no-room
		/// message come at once (per user on the original, 2026-09-24). Only with the pointer in the world on the release (uw1
		/// combat/COMBAT.C:692-695; cleanup plan 2, G9) - the controller asks. Without a seat the shot goes straight ahead.
		/// </summary>
		void IUWAttackHost.Shoot()
		{
			UWSessionWorld lOWorld = mOSession.World;
			IUWAttackScene lIScene = Scene;

			UWPlayerRangedRules.Shoot(fData, fInventory, mOSession.PlayerState.Vitals, lOWorld.Motion != null ? lOWorld.Motion.Missiles : null,
				lOWorld.LevelWorld != null ? lOWorld.LevelWorld.Presentation : null, fStrikeHost,
				lIScene != null ? (UWMissileAimer)lIScene.AimMissile : fAimAhead, lIScene != null ? lIScene.Shooter : null);
		}

		private SessionStrikeHost mOOwnStrikeHost;

		/// <summary>The seat's strike host, or without a seat the session's own (G-f4c-2; none until then).</summary>
		private IUWStrikeHost fStrikeHost => Scene != null ? Scene.StrikeHost : mOOwnStrikeHost ?? (mOOwnStrikeHost = new SessionStrikeHost(mOSession));

		/// <summary>
		/// THE STRIKE HOST WITHOUT A SEAT (cleanup plan 2 G-f4c-2, 2026-12-20): what the seats answer, from the session - the
		/// attack bonus and the poison's share of the second game's policy (Valor, the poisoned weapon; the first game's are
		/// 0), the status pass after wear, the lines to the world's presentation (the lines without a scene).
		/// </summary>
		private sealed class SessionStrikeHost : IUWStrikeHost
		{
			private readonly UWGameSession mOSession;

			public SessionStrikeHost(UWGameSession pOSession)
			{
				mOSession = pOSession;
			}

			private UWPlayerPolicyUw2 fPolicy => mOSession.PlayerState.Policy as UWPlayerPolicyUw2;

			public int MeleeAttackBonus => fPolicy != null ? fPolicy.Valor : 0;

			public int PoisonWeaponShare => fPolicy != null ? fPolicy.PoisonWeaponShare : 0;

			public void EquipmentWorn()
			{
				mOSession.PlayerState.Host?.RefreshStatus();
			}

			private IUWPresentation fLines => mOSession.World.LevelWorld != null ? mOSession.World.LevelWorld.Presentation : UWSilentPresentation.Of(null);

			public void AddMessage(string psMessage)
			{
				fLines.AddMessage(psMessage);
			}

			public void AddGeneralMessage(int piIndex)
			{
				fLines.AddGeneralMessage(piIndex);
			}

			public string GetGeneralMessage(int piIndex)
			{
				return fLines.GetGeneralMessage(piIndex);
			}
		}

		/// <summary>No seat: the shot flies along the player's heading, level.</summary>
		private void fAimAhead(int piSpeedByte, out int piHeading, out int piPitch)
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;

			piHeading = lOMotion != null ? (lOMotion.CameraYaw >> 8) & 0xFF : 0;
			piPitch = 0;
		}

		void IUWAttackHost.OnLetGo()
		{
			Scene?.OnLetGo();
		}
	}
}
