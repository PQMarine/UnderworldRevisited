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
	/// STILL MADE BY THE COMPONENTS: the vitals need their host and the listeners of their events, the inventory
	/// its callbacks, the motion its world. Each is handed over when it is made or when the session becomes current
	/// (UWLevelLoader), and the second game hands new ones when a save replaced the record. Null before that - a
	/// main menu's session has no motion, the second game's none of them until its first frame.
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
		}

		/// <summary>The player as a blow's or a missile's defender, over what this holds (step E3a). One for the
		/// session; the game around it gives the wear of a critical hit (UWPlayerDefender.WearOnCriticalHit).</summary>
		public UWPlayerDefender Defender { get; }

		/// <summary>Health, mana, attributes, skills, experience, hunger, poison, the game clock and the active spells.</summary>
		public UWPlayerVitals Vitals { get; private set; }

		/// <summary>What the last status pass made of the worn equipment and the active spells: armour and protection
		/// per body part, the immunities, the weapon skill of the defence, the stealth and motion bits. The vitals'
		/// companion - handed over with them.</summary>
		public UWArmourProtection.Status Status { get; private set; }

		/// <summary>What the player wears and carries.</summary>
		public UWInventoryModel Inventory { get; private set; }

		/// <summary>PLAYER.DAT's record behind its store, both games (step E3e for the second, E11a-1 for the first; the
		/// second game's rules read FileUw2). Outlives the scene: not cleared.</summary>
		public UWPlayerStore Record { get; } = new UWPlayerStore();

		/// <summary>What runs the player around the vitals - the status, its pass (step E3c). Its Status is this one's.</summary>
		public UWPlayerHost Host { get; private set; }

		/// <summary>The motion core: the place, the heading and the motion's state. Made anew when the motion's world
		/// changes.</summary>
		public UWPlayerMotion Motion { get; private set; }

		/// <summary>What the player sees by. Its status's part - the cast or worn light, Roaming Sight - follows this
		/// player's host and vitals (step E3g, fLightFromPlayer).</summary>
		public UWPlayerLight Light { get; private set; }

		/// <summary>
		/// THE VIEW'S PITCH as the look holds it (phase E step E2c), in the original's units - 0x10000 a circle,
		/// positive up: the original's own pitch of the player's view, kept in its data segment and never in the save
		/// (chg_plyp steps it by 0x400, up to 0x1000 either way); the modern scheme's free pitch rounded to a unit. 0 is
		/// straight ahead, as after every start and load. NOT what is drawn: the shake and the swimmer's view move the
		/// camera around it. The heading beside it is the motion's (Motion.CameraYaw).
		/// </summary>
		public int ViewPitch { get; private set; }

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

		public void TakeInventory(UWInventoryModel pOInventory)
		{
			Inventory = pOInventory;
		}

		public void TakeMotion(UWPlayerMotion pOMotion)
		{
			Motion = pOMotion;
		}

		public void TakeLight(UWPlayerLight pOLight)
		{
			Light = pOLight;
			fLightFromPlayer();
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
			if (Light != null)
				Light.MagicBrightness = pOStatus.Brightness;
		}

		/// <summary>
		/// ROAMING SIGHT LIGHTS THE VIEW AT LEVEL 6 (the original's WizEye, set_light(6) in FixPlayerEquips): from the
		/// vitals' active spells when they change, in both games. Until step E3g the first game's UWCharacter wrote it at
		/// once and the second game's UWVitalsUw2 at its next frame's end.
		/// </summary>
		private void fOnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
		{
			if (Light != null)
				Light.RoamingSight = pbRoamingSight;
		}

		/// <summary>The light takes what the player's status and spells hold now - when the light, the host or the vitals
		/// came, in whatever order the scene hands them over.</summary>
		private void fLightFromPlayer()
		{
			if (Light == null)
				return;

			UWArmourProtection.Status lOStatus = Host != null ? Host.Status : Status;

			if (lOStatus != null)
				Light.MagicBrightness = lOStatus.Brightness;

			if (Vitals != null)
				Light.RoamingSight = Vitals.HasRoamingSight;
		}

		public void TakeViewPitch(int piPitch)
		{
			ViewPitch = piPitch;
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

			Vitals = null;
			Status = null;
			Host = null;
			Inventory = null;
			Motion = null;
			Light = null;
			ViewPitch = 0;
			Defender.WearOnCriticalHit = null;
		}
	}
}
