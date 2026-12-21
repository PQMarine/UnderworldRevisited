namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER OF A SESSION, his live state (UWGameSession.PlayerState; cleanup plan 2 phase E step E2a,
	/// 2026-12-04): the vitals with the worn status, the inventory, the motion core and the light - the objects the
	/// game runs on, where the core can reach them without a scene. UWGameSession.Player beside it is the character
	/// as PLAYER.DAT held him when the game began.
	///
	/// WHY: until this step each of them hung on a component of its own, and which one depended on the game - the
	/// first game's UWCharacter and UWInventory, the second game's UWVitalsUw2 and UWGameScreenUw2 - so every reader
	/// chose between the games (the Unity avatar's CurrentVitals, its Inventory and DamageTypeProof). The session's
	/// player is the one answer, and what the core's avatar (step E2b) and the save as a snapshot (E11) are built on.
	///
	/// THE VITALS AND THEIR HOST ARE MADE HERE (cleanup plan 2, phase G step G-f2, 2026-12-18), with the game's policy
	/// (UWPlayerPolicyUw1, UWPlayerPolicyUw2): the first game's when its front end sets the character up
	/// (BeginFirstGame), the second game's whenever the record is another (BeginSecondGame). The game's component only
	/// shows them (Presenter). STILL MADE BY THE COMPONENTS: the inventory its callbacks, the motion its world - handed
	/// over when they are made or when the session becomes current (UWLevelLoader). Null before that - a main menu's
	/// session has no motion, the second game's none of them until its first frame.
	/// </summary>
	public sealed class UWSessionPlayer
	{
		/// <summary>
		/// THE PLAYER OF THE CURRENT SESSION (phase E step E3f): the one way to the player for both games, in place of
		/// choosing the first game's character or the second game's vitals component by an if on the game. Null without
		/// a session; its members are null before the scene's components handed theirs over and after the scene ended.
		/// </summary>
		public static UWSessionPlayer Current => UWGameSession.Current != null ? UWGameSession.Current.PlayerState : null;

		/// <summary>The current session's player's vitals, null without them (step E3f: in place of the first game's
		/// UWCharacter.Vitals and the second game's UWVitalsUw2.Current.Vitals).</summary>
		public static UWPlayerVitals CurrentVitals => Current != null ? Current.Vitals : null;

		/// <summary>
		/// FREEZE TIME among the current player's active spells: no creature moves, animates or talks. Read by every
		/// creature in its own frame, so static - both games' vitals (step E3f: the first game kept a copy of its own,
		/// set from the vitals' ActiveSpellsChanged, the second game read its component's).
		/// </summary>
		public static bool IsTimeFrozen => CurrentVitals != null && CurrentVitals.TimeIsFrozen;

		public UWSessionPlayer()
		{
			Defender = new UWPlayerDefender(this);
			Record.Replaced += () => IsSecondGameStartDue = true;
		}

		/// <summary>The game's part of the host (G-f2): the rows of the vitals' events and the frame's hooks. Null before the
		/// vitals began.</summary>
		public UWPlayerPolicy Policy { get; private set; }

		/// <summary>What the engine shows of the player (the game's component, G-f2), null without one.</summary>
		public IUWPlayerPresenter Presenter { get; private set; }

		/// <summary>The game's component shows this player from now on.</summary>
		public void UsePresenter(IUWPlayerPresenter pIPresenter)
		{
			Presenter = pIPresenter;
		}

		/// <summary>The component goes: it shows nothing any more.</summary>
		public void LeavePresenter(IUWPlayerPresenter pIPresenter)
		{
			if (ReferenceEquals(Presenter, pIPresenter))
				Presenter = null;
		}

		/// <summary>
		/// THE FIRST GAME'S VITALS BEGIN (G-f2; UWCharacter.Init made them until then): a host whose status is made at the
		/// first frame, the first game's policy, new vitals with the events wired (UWPlayerHost.Attach). Their numbers come
		/// with Initialise, which the caller runs once the inventory is the session's - seeding the active spells makes the
		/// status, which reads it.
		/// </summary>
		public UWPlayerVitals BeginFirstGame(DataImport pOData)
		{
			UWPlayerHost lOHost = new UWPlayerHost(true, UWPlayerTick.PitTicks);

			fBegin(lOHost, new UWPlayerPolicyUw1(this, lOHost, pOData));

			return Vitals;
		}

		/// <summary>The second game's record is another (a load, a new character) or this player has none of its vitals yet
		/// (a new scene): BeginSecondGame is due once the game's data is there.</summary>
		public bool IsSecondGameStartDue { get; private set; } = true;

		/// <summary>
		/// THE SECOND GAME'S VITALS BEGIN FROM THE RECORD (G-f2; UWVitalsUw2.fStart until then, at the first frame after the
		/// record was replaced): a host whose first status waits for the inventory, the second game's policy over the record,
		/// new vitals with the events wired and the day's step, initialised from the record's character
		/// (UWPlayerData.FromSecondGame). False without a second game's record.
		/// </summary>
		public bool BeginSecondGame(DataImport pOData)
		{
			UWPlayerFile lOFile = Record.FileUw2;

			if (lOFile == null)
				return false;

			IsSecondGameStartDue = false;

			UWPlayerHost lOHost = new UWPlayerHost(false, UWPlayerVariantUw2.TickPitTicks);
			UWPlayerPolicyUw2 lOPolicy = new UWPlayerPolicyUw2(this, lOHost, pOData, lOFile);

			fBegin(lOHost, lOPolicy);
			Vitals.DayStepDue += lOPolicy.StepDay;
			Vitals.Initialise(pOData, UWPlayerVitals.StartValues.Default, Record.ReadCharacter());

			return true;
		}

		/// <summary>The host runs the policy, the vitals are made on the host and handed over with their events wired.</summary>
		private void fBegin(UWPlayerHost pOHost, UWPlayerPolicy pOPolicy)
		{
			Policy = pOPolicy;
			pOHost.Use(pOPolicy);
			pOHost.Attach(this, new UWPlayerVitals(pOHost));
		}

		/// <summary>The player as a blow's or a missile's defender, over what this holds (step E3a). One for the
		/// session; the game around it gives the wear of a critical hit (UWPlayerDefender.WearOnCriticalHit).</summary>
		public UWPlayerDefender Defender { get; }

		/// <summary>The player's blow from the press to the hit frame (press, kind, ninth, charge, what the release kept): the
		/// game's, both games' (cleanup plan 2 G-e3, D130 (c)) - the attack components (Interaction, UWAttackUw2) owned one each
		/// until then and ask the current session's each time now. Kept through Clear: it is no scene component's.</summary>
		public UWPlayerAttackState Attack { get; } = new UWPlayerAttackState();

		/// <summary>A spell waiting for its target (UWPendingSpellState): the game's as the attack state (G-e3); UWPendingSpell
		/// asks the current session's each time.</summary>
		public UWPendingSpellState PendingSpell { get; } = new UWPendingSpellState();

		/// <summary>Health, mana, attributes, skills, experience, hunger, poison, the game clock and the active spells.</summary>
		public UWPlayerVitals Vitals { get; private set; }

		/// <summary>What the last status pass made of the worn equipment and the active spells: armour and protection
		/// per body part, the immunities, the weapon skill of the defence, the stealth and motion bits. The vitals'
		/// companion - handed over with them.</summary>
		public UWArmourProtection.Status Status { get; private set; }

		/// <summary>What the player wears and carries. Its carried light is this player's light's (TakeInventory).</summary>
		public UWInventoryModel Inventory { get; private set; }

		/// <summary>PLAYER.DAT's record behind its store, both games (step E3e for the second, E11a-1 for the first; the
		/// second game's rules read FileUw2). Outlives the scene: not cleared.</summary>
		public UWPlayerStore Record { get; } = new UWPlayerStore();

		/// <summary>What runs the player around the vitals - the status, its pass (step E3c). Its Status is this one's.</summary>
		public UWPlayerHost Host { get; private set; }

		/// <summary>THE FLASKS' SHOWN LEVELS AND BUBBLES (cleanup plan 2 G-f4c-2, 2026-12-20): one gauge for both games,
		/// stepped by the session's tick (UWGameSession.StepFlasks) - its rolls are the game's rand(), the original's
		/// update_screen draws them in its main loop. The first game's UWFlaskView and the second game's screens read it; each
		/// kept a gauge of its own on the engine's frame time until then.</summary>
		public UWFlaskGauge Flasks { get; } = new UWFlaskGauge();

		/// <summary>The flasks' step this frame moved a level or a bubble (the pictures redraw).</summary>
		public bool FlasksMoved { get; internal set; }

		/// <summary>The motion core: the place, the heading and the motion's state. Made by the level build (MakeMotion,
		/// cleanup plan 2 G-f2; UWPlayerMovement made it on its first frame with a world until then), anew when the motion's
		/// world changes.</summary>
		public UWPlayerMotion Motion { get; private set; }

		/// <summary>
		/// THE MOTION BY THE BUILD (G-f2, 2026-12-18): the level build makes the player's motion on its world, or keeps the one
		/// it has on the same world (a level change keeps the motion, a new scene's world makes a new one). A placement or a
		/// heading handed before (PlaceAt, SetHeading) is taken at once - the spot waits here, never in a transform. Returns
		/// whether the motion is new.
		/// </summary>
		public bool MakeMotion(IUWMotionWorld pOWorld, UWCommonObjectProperties pOProperties)
		{
			if (Motion != null && ReferenceEquals(Motion.World, pOWorld))
				return false;

			Motion = new UWPlayerMotion(pOWorld, pOProperties);

			if (mbSpotWaiting)
			{
				mbSpotWaiting = false;
				Motion.PlaceAt(miSpotX, miSpotY, miSpotZ, miHeading);
			}
			else
			{
				Motion.CameraYaw = miHeading;
				Motion.MotionYaw = miHeading;
			}

			return true;
		}

		/// <summary>
		/// THE PLACEMENT (G-c2 handed it to the motion; G-f2 to the session): the feet's spot in the original's units (fine
		/// x/y 0 to 0x3FFF, fine z 0 to 0x3FF), with the heading the motion has, or the one last set - a level entry, a
		/// loaded save, a teleport. Without a motion yet the spot waits for the build (MakeMotion).
		/// </summary>
		public void PlaceAt(int piX, int piY, int piFineZ)
		{
			piX = piX < 0 ? 0 : piX > 0x3FFF ? 0x3FFF : piX;
			piY = piY < 0 ? 0 : piY > 0x3FFF ? 0x3FFF : piY;
			piFineZ = piFineZ < 0 ? 0 : piFineZ > 0x3FF ? 0x3FF : piFineZ;

			if (Motion != null)
			{
				Motion.PlaceAt(piX, piY, piFineZ, Motion.CameraYaw);

				return;
			}

			mbSpotWaiting = true;
			miSpotX = piX;
			miSpotY = piY;
			miSpotZ = piFineZ;
		}

		/// <summary>The loader's heading (a loaded save, a teleport, a new game), in the original's units: onto the motion's
		/// two yaws as a placement sets them, or kept for the motion still to come.</summary>
		public void SetHeading(int piAngle)
		{
			miHeading = piAngle & 0xFFFF;

			if (Motion != null)
			{
				Motion.CameraYaw = miHeading;
				Motion.MotionYaw = miHeading;
			}
		}

		/// <summary>The spot waiting for the motion (PlaceAt before MakeMotion).</summary>
		private bool mbSpotWaiting;
		private int miSpotX;
		private int miSpotY;
		private int miSpotZ;

		/// <summary>The heading last set, for a motion still to come.</summary>
		private int miHeading;

		/// <summary>The first game's rune shelf, the runes in the casting hollow (the second game's is its session
		/// controller's, with a store). The session's since cleanup plan 2 phase G step G-b1 (2026-12-17); until then
		/// UWHudRunes held it, so a cast that clears it (Armageddon's death, UWCastSeatUw1) cleared it only while the HUD
		/// existed. UWHudRunes draws it, the save reads it.</summary>
		public UWRuneShelfModel RuneShelf { get; } = new UWRuneShelfModel();

		/// <summary>What the player sees by, made here (G-f2; UWLighting made it, with a start id from the scene, and handed
		/// it over until then): the carried source from the inventory (TakeInventory), its status's part - the cast or worn
		/// light, Roaming Sight - from this player's host and vitals (step E3g, fLightFromPlayer). UWLighting draws it and
		/// writes what only the scene knows (the place's minimum, the crystal ball, the debug's brightness). A fresh one when
		/// the scene ends (Clear).</summary>
		public UWPlayerLight Light { get; private set; } = new UWPlayerLight();

		/// <summary>OBJECTS.DAT's light sources for the light's carried brightness, null in a session without data.</summary>
		private UWObjectProperties mOLightProperties;

		/// <summary>The session's world (UWGameSession's constructor; cleanup plan 2 G-f3d-1): the world the player's rules
		/// ask (UWPlayerPolicy.World).</summary>
		public UWSessionWorld SessionWorld { get; private set; }

		internal void UseWorld(UWSessionWorld pOWorld)
		{
			SessionWorld = pOWorld;
		}

		/// <summary>The session's data (UWGameSession's constructor): the light's sources, the weapon hands' steps (the
		/// first game's hand begins sheathed with the axe, the scene's start weapon on UWCharacter, which UWWeaponView
		/// initialised the hand with a second time until cleanup plan 2 G-f4c-2; the weapon in hand follows the equipment
		/// once drawn, UWGameSession.StepWeaponInHand).</summary>
		internal void UseGameData(UWGameData pOData)
		{
			mOLightProperties = pOData != null ? pOData.ObjectProperties : null;
			Light.ObjectProperties = mOLightProperties;
			mOWeaponAnimations = pOData != null ? pOData.WeaponAnimations : null;

			if (pOData != null && pOData.Profile.Game == UWGame.Uw1 && pOData.WeaponAnimations != null && pOData.PowerGem != null)
				Swing.Init(pOData.WeaponAnimations, pOData.PowerGem, WeaponTypes.RightHandAxe);
		}

		// ------------------------------------------------- The weapon hands (cleanup plan 2 phase G step G-f3d-2)

		/// <summary>WEAP.DAT's steps, null in a session without data.</summary>
		private UWWeaponAnimations mOWeaponAnimations;

		/// <summary>
		/// THE FIRST GAME'S WEAPON HAND (UWWeaponSwing; UWWeaponView's until G-f3d-2, 2026-12-19): drawing, sheathing, the
		/// swing's steps, the gem. The session steps it at the weapon's late stage (UWGameSession.StepWeaponSteps) and the
		/// attack swings it (UWSessionAttack.Hand); the scene's UWWeaponView turns its frames into pictures.
		/// </summary>
		public UWWeaponSwing Swing { get; } = new UWWeaponSwing();

		/// <summary>Whether the first game's hand has its pictures' steps (UseGameData, UWWeaponView.Init).</summary>
		public bool HasSwing => Swing.IsInitialised;

		private UWWeaponStepsUw2 mOStepsUw2;

		/// <summary>THE SECOND GAME'S WEAPON HAND (UWWeaponStepsUw2; the screen's until G-f3d-2), made on first use with
		/// WEAP.DAT's records: stepped at the screen's late stage (UWGameSession.StepWeaponUw2), swung by the attack.</summary>
		public UWWeaponStepsUw2 StepsUw2
		{
			get
			{
				if (mOStepsUw2 == null)
					mOStepsUw2 = new UWWeaponStepsUw2(mOWeaponAnimations != null ? mOWeaponAnimations.Uw2Records : null);

				return mOStepsUw2;
			}
		}

		/// <summary>
		/// What the second game's hand holds now (the game's PLAYDATA.C; the screen's fKindInHand until G-f3d-2): read from
		/// the inventory, which goes on from the record at every move (per user, 2026-11-01), else from the record. A melee
		/// weapon by its skill, 0 to 2; the fist for an empty hand, anything not a weapon and a missile weapon of class 0
		/// to 7; none (-1) for the other missile weapons. pbLefty the record's hand bit. Asked by the hand where
		/// adjust_weapon asks (UWWeaponStepsUw2.Tick).
		/// </summary>
		public int KindInHandUw2(UWObjectClassProperties pOClasses, out bool pbLefty)
		{
			UWPlayerFile lOFile = Record.FileUw2;

			pbLefty = lOFile != null && UWPlayerRecordUw2.LeftyBit(lOFile);

			int liSlot = UWWeaponStepsUw2.RightHandSlot - (pbLefty ? 1 : 0);
			int liId = -1;

			if (Inventory != null)
			{
				UWObject lOHeld = Inventory.GetEquipped(UWInventoryModel.FromSavegameSlot(liSlot));

				liId = lOHeld != null ? lOHeld.ID : -1;
			}
			else if (lOFile != null)
			{
				liId = UWPlayerRecordUw2.SlotItemId(lOFile, liSlot);
			}

			if (liId >= 0 && liId < 0x10)
			{
				if (pOClasses != null && pOClasses.TryGetMeleeWeapon(liId, out UWObjectClassProperties.MeleeWeapon lOWeapon))
				{
					int liSkill = System.Math.Min(System.Math.Max((int)lOWeapon.SkillType, UWWeaponStepsUw2.FirstSkill),
						UWWeaponStepsUw2.LastSkill);

					return liSkill - UWWeaponStepsUw2.FirstSkill;
				}
			}
			else if (liId >= 0x10 && liId < 0x20 && (liId & 0xF) > 7)
			{
				return -1;
			}

			return UWWeaponStepsUw2.FistKind;
		}

		/// <summary>
		/// THE VIEW'S PITCH as the look holds it (phase E step E2c), in the original's units - 0x10000 a circle,
		/// positive up: the original's own pitch of the player's view, kept in its data segment and never in the save
		/// (chg_plyp steps it by 0x400, up to 0x1000 either way); the modern scheme's free pitch rounded to a unit. 0 is
		/// straight ahead, as after every start and load. NOT what is drawn: the shake and the swimmer's view move the
		/// camera around it. The heading beside it is the motion's (Motion.CameraYaw).
		/// </summary>
		public int ViewPitch => Pitch.Units;

		/// <summary>The view's pitch with the original's look steps and the second game's swing (UWViewPitch, G-f2; UWPlayerLook
		/// kept it and handed a copy over until then). UWPlayerLook draws it; the modern free look writes its own in.</summary>
		public UWViewPitch Pitch { get; } = new UWViewPitch();

		/// <summary>The screen shake's rounds (G-d2, 2026-12-18; the camera component's until then): set_effect starts a
		/// channel, the session's frame steps them, the noise rule asks IsShaking, the camera draws Strength.</summary>
		public UWShakeRounds Shake { get; } = new UWShakeRounds();

		/// <summary>The second game's paralysis: the record's counter is not zero (G-f2; UWVitalsUw2.IsParalysed until then).
		/// False on the first game.</summary>
		public bool IsParalysedUw2 => Record.FileUw2 != null && UWPlayerRecordUw2.Paralysis(Record.FileUw2) != 0;

		/// <summary>
		/// THE SECOND GAME'S PARALYSIS (part E2, the tym rune): do_player_input gives no speed (PHYSICS.C:662), the view
		/// (mous_in_3d) and the right panel (mous_in_panel) take no click, fight cannot be chosen and no rune cast begins
		/// (RUNES.C:174). The current session's; false on the first game (UWVitalsUw2.PlayerParalysed until G-f2).
		/// </summary>
		public static bool CurrentParalysedUw2 => Current != null && Current.IsParalysedUw2;

		/// <summary>sleepbits and in_void (G6, the Void): the panel, the inventory and the fight are shut. The current session's
		/// (UWVitalsUw2.PlayerAsleepInVoid until G-f2).</summary>
		public static bool CurrentAsleepInVoidUw2 => Current != null && UWVoidRulesUw2.IsAsleepInVoid(Current.Record.FileUw2);

		/// <summary>The second game's paralysis running down (G-d2; UWVitalsUw2's until then).</summary>
		public UWParalysisClockUw2 ParalysisUw2 { get; } = new UWParalysisClockUw2();

		/// <summary>The player's heading in 256 steps, PlayerFacing &gt;&gt; 8 (the motion's camera yaw), -1 without a motion -
		/// what the compass, the heading strip, the minimap and the maps show (cleanup plan 2, G-c3, D125, 2026-12-18; until
		/// then the camera's drawn yaw).</summary>
		public int HeadingByte => Motion != null ? (Motion.CameraYaw >> 8) & 0xFF : -1;

		/// <summary>The player's square in the game (the motion's params &gt;&gt; 8), false without a motion.</summary>
		public bool TryGetSquare(out int piTileX, out int piTileY)
		{
			piTileX = Motion != null ? Motion.Params.X >> 8 : -1;
			piTileY = Motion != null ? Motion.Params.Y >> 8 : -1;

			return Motion != null;
		}

		public void TakeVitals(UWPlayerVitals pOVitals, UWArmourProtection.Status pOStatus)
		{
			if (Vitals != null)
				Vitals.ActiveSpellsChanged -= fOnActiveSpellsChanged;

			Vitals = pOVitals;
			Status = pOStatus;

			if (Vitals != null)
				Vitals.ActiveSpellsChanged += fOnActiveSpellsChanged;

			fLightFromPlayer();
		}

		public void TakeHost(UWPlayerHost pOHost)
		{
			if (Host != null)
				Host.StatusRefreshed -= fOnStatusRefreshed;

			Host = pOHost;

			if (Host != null)
				Host.StatusRefreshed += fOnStatusRefreshed;

			fLightFromPlayer();
		}

		/// <summary>
		/// THE INVENTORY TO THIS PLAYER (the first game's UWInventory hands its model over, the second game's is made here,
		/// MakeInventory): its carried light goes to this player's light from now on (G-f2; to UWLighting until then), and
		/// at once - the model may have told its light before it was handed over.
		/// </summary>
		public void TakeInventory(UWInventoryModel pOInventory)
		{
			if (Inventory != null)
				Inventory.CarriedLightChanged -= fOnCarriedLightChanged;

			Inventory = pOInventory;

			if (Inventory != null)
			{
				Inventory.CarriedLightChanged += fOnCarriedLightChanged;
				Inventory.ApplyCarriedLight();
			}
		}

		/// <summary>THE SECOND GAME'S WORKSPACE the inventory was made from (UWSessionInventoryUw2, cleanup plan 2 G-f4a; the
		/// session controller's until then): its records the carried things are in, and the record it was read from.</summary>
		public UWInventoryWorkspace Workspace { get; set; }

		/// <summary>The record the workspace was read from; another record makes a new inventory.</summary>
		public UWPlayerFile WorkspaceFile { get; set; }

		/// <summary>THE INVENTORY MODEL, made here at a game's start (the first game's since G-f4a, UWSessionStart) and in the
		/// second game whenever the record is another (G-f2; the session controller made it until then): over the game's data
		/// and the level, this player's from the start.</summary>
		public UWInventoryModel MakeInventory(System.Func<DataImport> pFData, System.Func<UWLevel> pFLevel)
		{
			UWInventoryModel lOInventory = new UWInventoryModel(pFData, pFLevel);

			TakeInventory(lOInventory);

			return lOInventory;
		}

		private void fOnCarriedLightChanged(UWInventoryModel.CarriedLight pOLight)
		{
			Light.TakeCarried(pOLight);
		}

		public void TakeMotion(UWPlayerMotion pOMotion)
		{
			Motion = pOMotion;
		}

		/// <summary>
		/// THE LIGHT AS THE PLAYER'S STATUS (phase E step E3g, 2026-12-05): the status pass's brightest light of class 0
		/// (a cast light or a worn enchantment) on every refresh of the status, in both games - each game's component
		/// wrote it into UWLighting from its own listener before (UWCharacter.fOnStatusRefreshed,
		/// UWVitalsUw2.fOnStatusRefreshed), and the first game marked the status stale while the light was not there yet.
		/// Now whichever comes last - the host, the vitals or the light - brings the light up to date at once.
		/// </summary>
		private void fOnStatusRefreshed(UWArmourProtection.Status pOStatus)
		{
			Light.MagicBrightness = pOStatus.Brightness;
		}

		/// <summary>
		/// ROAMING SIGHT LIGHTS THE VIEW AT LEVEL 6 (the original's WizEye, set_light(6) in FixPlayerEquips): from the
		/// vitals' active spells when they change, in both games. Until step E3g the first game's UWCharacter wrote it at
		/// once and the second game's UWVitalsUw2 at its next frame's end.
		/// </summary>
		private void fOnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
		{
			Light.RoamingSight = pbRoamingSight;
		}

		/// <summary>The light takes what the player's status and spells hold now - when the host or the vitals came.</summary>
		private void fLightFromPlayer()
		{
			UWArmourProtection.Status lOStatus = Host != null ? Host.Status : Status;

			if (lOStatus != null)
				Light.MagicBrightness = lOStatus.Brightness;

			if (Vitals != null)
				Light.RoamingSight = Vitals.HasRoamingSight;
		}

		/// <summary>
		/// THE DRAWN WEAPON (phase E step E5e): the record's bit (UWPlayerStore.IsWeaponDrawn), one truth for both games - the
		/// first game's fight mode (Interaction.IsCombatModeActive) and the second game's fight command
		/// (UWSessionControllerUw2.Current.Command) write it, the creatures' target, the conversations, the barter and the music read it.
		/// Until this step the first game kept it in its interaction component and the second game in the screen's static
		/// command, and the second game's conversations read the record's bit that nothing wrote. It is saved with the record,
		/// as the original's; a restore or a new game puts the weapon away (reset_game's punt_fightmode, UWSaveCodec).
		/// </summary>
		public bool IsWeaponDrawn => Record.IsWeaponDrawn;

		/// <summary>The weapon drawn or put away (pick_fightmode, punt_fightmode): the record's bit. What the picture and the
		/// music do with it stays the game's.</summary>
		public void DrawWeapon(bool pbDrawn)
		{
			Record.WriteWeaponDrawn(pbDrawn);
		}

		/// <summary>
		/// THE LOAD PUT A DRAWN WEAPON AWAY (hand test 365, 2026-12-09): the restored record had the weapon drawn, and the load
		/// cleared it (PutWeaponAwayOnLoad). The original's restore calls punt_fightmode (uw1 ui/OPTIONS.C, MAINMENU.C; uw2
		/// MAINMENU.C, WRAPPER.C), which does something only for a weapon the save had drawn - then the first game's
		/// set_random_walking_music starts a walking theme at once, whatever plays (the scene's start asks the music for it,
		/// UWLevelLoader). False for a new game and a save with the weapon put away.
		/// </summary>
		public bool WeaponPutAwayOnLoad { get; private set; }

		/// <summary>A restored or new game begins with the weapon put away (UWSaveCodec.Load); whether it was drawn is kept
		/// for the music (WeaponPutAwayOnLoad).</summary>
		public void PutWeaponAwayOnLoad()
		{
			WeaponPutAwayOnLoad = IsWeaponDrawn;
			DrawWeapon(false);
		}

		/// <summary>
		/// THE KIND OF THE PLAYER'S LAST WEAPON (phase E step E5e; UWAttackUw2.LastPlayerWeaponKind until then): the second
		/// game's player_weapon (uw2 combat/COMBAT.C:85), which GetPlayerWeapon sets when the player's swing begins - 0 the
		/// fist, 1 blunt, 2 edged, 3 a launcher with its ammunition, 4 without (UWCombatVariantUw2) - and do_damage takes for
		/// the sound of every hit on anything but the player, whoever strikes (IUWCombatVariant.OtherHitSound; sound audit
		/// point 4, 2026-11-18). The first game has none and never sets it. A global of the original, never in
		/// the save: the fist at a session's start, kept over the level change's scene (not cleared).
		/// </summary>
		public int LastWeaponKind { get; private set; } = UWCombatVariantUw2.FistWeapon;

		public void TakeWeaponKind(int piKind)
		{
			LastWeaponKind = piKind;
		}

		/// <summary>The scene that held the player is gone (UWLevelLoader.OnDestroy): nothing of it answers for the
		/// next scene's first moments, before its own session is current. The second game's record stays (Record).</summary>
		public void Clear()
		{
			if (Vitals != null)
				Vitals.ActiveSpellsChanged -= fOnActiveSpellsChanged;

			if (Host != null)
				Host.StatusRefreshed -= fOnStatusRefreshed;

			if (Inventory != null)
				Inventory.CarriedLightChanged -= fOnCarriedLightChanged;

			Vitals = null;
			Status = null;
			Host = null;
			Policy = null;
			Presenter = null;
			IsSecondGameStartDue = true;
			Inventory = null;
			Motion = null;
			mbSpotWaiting = false;
			miHeading = 0;
			Light = new UWPlayerLight { ObjectProperties = mOLightProperties };
			Pitch.Reset();
			Defender.WearOnCriticalHit = null;
		}
	}
}
