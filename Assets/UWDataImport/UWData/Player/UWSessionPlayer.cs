#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER OF A SESSION, his live state (UWGameSession.PlayerState): the vitals with the worn status, the inventory,
    /// the motion core and the light - the objects the game runs on, where the core can reach them without a scene.
    /// UWGameSession.Player beside it is the character as PLAYER.DAT held him when the game began.
    ///
    /// WHY: the session's player is the one answer for both games, so no reader chooses between the first game's UWCharacter
    /// and UWInventory and the second game's UWVitalsUw2 and UWGameScreenUw2. The core's avatar and the save as a snapshot
    /// are built on it.
    ///
    /// THE VITALS AND THEIR HOST ARE MADE HERE, with the game's policy (UWPlayerPolicyUw1, UWPlayerPolicyUw2): the first
    /// game's when its front end sets the character up (BeginFirstGame), the second game's whenever the record is another
    /// (BeginSecondGame). The front end's port only shows them (IUWPlayerPort). MADE BY THE COMPONENTS: the inventory its
    /// callbacks, the motion its world - handed over when they are made or when the session becomes current
    /// (UWRunningGame.Begin). Null before that - a main menu's session has no motion, the second game's none of them until its
    /// first frame.
    /// </summary>
    public sealed class UWSessionPlayer
    {
        /// <param name="session">The session whose player this is.</param>
        public UWSessionPlayer(UWGameSession session)
        {
            Session = session;
            Defender = new UWPlayerDefender(this);
            RuneShelf = new UWRuneShelfModel(Record, session.Game.Game, session.Program);
            Record.Replaced += () => IsSecondGameStartDue = true;
        }

        /// <summary>The session whose player this is.</summary>
        public UWGameSession Session { get; }

        /// <summary>FREEZE TIME among this player's active spells: no creature moves, animates or talks. Read by every creature
        /// in its own frame.</summary>
        public bool IsTimeFrozen => Vitals != null && Vitals.Spells.TimeIsFrozen;

        /// <summary>The second game's policy, null in the first game or before the vitals began.</summary>
        public UWPlayerPolicyUw2? PolicyUw2 => Policy as UWPlayerPolicyUw2;

        /// <summary>The game's part of the host: the rows of the vitals' events and the frame's hooks. Null before the
        /// vitals began.</summary>
        public UWPlayerPolicy? Policy { get; private set; }

        /// <summary>
        /// THE FIRST GAME'S VITALS BEGIN: a host whose status is made at the first frame, the first game's policy, new vitals
        /// with the events wired (UWPlayerHost.Attach). Their numbers come with Initialise, which the caller runs once the
        /// inventory is the session's - seeding the active spells makes the status, which reads it.
        /// </summary>
        public UWPlayerVitals BeginFirstGame(DataImport data)
        {
            UWPlayerHost host = new UWPlayerHost(Session, true, UWPlayerTick.PitTicks);

            return Begin(host, UWGameProfiles.Uw1.CreatePlayerPolicy(this, host, data));
        }

        /// <summary>The second game's record is another (a load, a new character) or this player has none of its vitals yet
        /// (a new scene): BeginSecondGame is due once the game's data is there.</summary>
        public bool IsSecondGameStartDue { get; private set; } = true;

        /// <summary>
        /// THE SECOND GAME'S VITALS BEGIN FROM THE RECORD: a host whose first status waits for the inventory, the second game's
        /// policy over the record, new vitals with the events wired and the day's step, initialised from the record.
        /// False without a second game's record.
        /// </summary>
        public bool BeginSecondGame(DataImport data)
        {
            UWPlayerRecordUw2? file = Record.FileUw2;

            if (file == null)
                return false;

            IsSecondGameStartDue = false;

            UWPlayerHost host = new UWPlayerHost(Session, false, UWPlayerVariantUw2.TickPitTicks);
            UWPlayerPolicyUw2 policy = (UWPlayerPolicyUw2)UWGameProfiles.Uw2.CreatePlayerPolicy(this, host, data);

            UWPlayerVitals vitals = Begin(host, policy);

            vitals.DayStepDue += policy.StepDay;
            vitals.Initialise(UWPlayerVitals.StartValues.Default, file);

            return true;
        }

        /// <summary>The host runs the policy, the vitals are made on the host and handed over with their events wired.</summary>
        private UWPlayerVitals Begin(UWPlayerHost host, UWPlayerPolicy policy)
        {
            Policy = policy;
            host.Use(policy);

            UWPlayerVitals vitals = new UWPlayerVitals(host, Session);

            host.Attach(this, vitals);

            return vitals;
        }

        /// <summary>The player as a blow's or a missile's defender, over what this holds. One for the
        /// session; the game around it gives the wear of a critical hit (UWPlayerDefender.WearOnCriticalHit).</summary>
        public UWPlayerDefender Defender { get; }

        /// <summary>The player's blow from the press to the hit frame (press, kind, ninth, charge, what the release kept): the
        /// game's, both games' - the front end's ports ask the current session's each time. Kept
        /// through Clear: it is no scene component's.</summary>
        public UWPlayerAttackState Attack { get; } = new UWPlayerAttackState();

        /// <summary>A spell waiting for its target (UWPendingSpellState): the game's as the attack state; UWPendingSpell
        /// asks the current session's each time.</summary>
        public UWPendingSpellState PendingSpell { get; } = new UWPendingSpellState();

        /// <summary>Health, mana, attributes, skills, experience, hunger, poison, the game clock and the active spells.</summary>
        public UWPlayerVitals? Vitals { get; private set; }

        /// <summary>What the last status pass made of the worn equipment and the active spells: armour and protection
        /// per body part, the immunities, the weapon skill of the defence, the stealth and motion bits. The vitals'
        /// companion - handed over with them.</summary>
        public UWArmourProtection.Status? Status { get; private set; }

        /// <summary>What the player wears and carries. Its carried light is this player's light's (TakeInventory).</summary>
        public UWInventoryModel? Inventory { get; private set; }

        /// <summary>PLAYER.DAT's record behind its store, both games (step E3e for the second, E11a-1 for the first; the
        /// second game's rules read FileUw2). Outlives the scene: not cleared.</summary>
        public UWPlayerStore Record { get; } = new UWPlayerStore();

        /// <summary>What runs the player around the vitals - the status, its pass. Its Status is this one's.</summary>
        public UWPlayerHost? Host { get; private set; }

        /// <summary>THE FLASKS' SHOWN LEVELS AND BUBBLES: one gauge for both games, stepped by the session's tick
        /// (UWGameSession.StepFlasks) - its rolls are the game's rand(), the original's update_screen draws them in its main
        /// loop. The first game's UWFlaskView and the second game's screens read it.</summary>
        public UWFlaskGauge Flasks { get; } = new UWFlaskGauge();

        /// <summary>The flasks' step this frame moved a level or a bubble (the pictures redraw).</summary>
        public bool FlasksMoved { get; internal set; }

        /// <summary>The spot ahead of the player (UWViewerSpotRules.Ahead) by his motion core, and his feet's zpos
        /// (OBJ_Z(ThePlayer)); false without one.</summary>
        public bool TrySpotAhead(out UWTilePos at, out int feetZPos)
        {
            at = new UWTilePos(-1, -1);
            feetZPos = 0;

            if (Motion == null)
                return false;

            at = UWViewerSpotRules.Ahead(new UWTilePos(Motion.Params.X >> 5, Motion.Params.Y >> 5), Motion.CameraYaw >> 8);
            feetZPos = Motion.FeetZPos;

            return true;
        }

        /// <summary>The motion core: the place, the heading and the motion's state. Made by the level build (MakeMotion), anew
        /// when the motion's world changes.</summary>
        public UWPlayerMotion? Motion { get; private set; }

        /// <summary>
        /// THE MOTION BY THE BUILD: the level build makes the player's motion on its world, or keeps the one it has on the same
        /// world (a level change keeps the motion, a new scene's world makes a new one). A placement or a heading handed before
        /// (PlaceAt, SetHeading) is taken at once - the spot waits here, never in a transform. Returns whether the motion is new.
        /// </summary>
        public bool MakeMotion(IUWMotionWorld world, UWCommonObjectProperties properties)
        {
            if (Motion != null && ReferenceEquals(Motion.World, world))
                return false;

            Motion = new UWPlayerMotion(world, properties);

            if (_spotWaiting)
            {
                _spotWaiting = false;
                Motion.PlaceAt(_spotX, _spotY, _spotZ, _heading);
            }
            else
            {
                Motion.CameraYaw = _heading;
                Motion.MotionYaw = _heading;
            }

            return true;
        }

        /// <summary>
        /// THE PLACEMENT: the feet's spot in the original's units (fine x/y 0 to 0x3FFF, fine z 0 to 0x3FF), with the heading the
        /// motion has, or the one last set - a level entry, a loaded save, a teleport. Without a motion yet the spot waits for the
        /// build (MakeMotion).
        /// </summary>
        public void PlaceAt(int x, int y, int fineZ)
        {
            x = x < 0 ? 0 : x > 0x3FFF ? 0x3FFF : x;
            y = y < 0 ? 0 : y > 0x3FFF ? 0x3FFF : y;
            fineZ = fineZ < 0 ? 0 : fineZ > 0x3FF ? 0x3FF : fineZ;

            if (Motion != null)
            {
                Motion.PlaceAt(x, y, fineZ, Motion.CameraYaw);

                return;
            }

            _spotWaiting = true;
            _spotX = x;
            _spotY = y;
            _spotZ = fineZ;
        }

        /// <summary>The heading of a placement (a loaded save, a teleport, a new game), in the original's units: onto the motion's
        /// two yaws as a placement sets them, or kept for the motion still to come.</summary>
        public void SetHeading(int angle)
        {
            _heading = angle & 0xFFFF;

            if (Motion != null)
            {
                Motion.CameraYaw = _heading;
                Motion.MotionYaw = _heading;
            }
        }

        /// <summary>The spot waiting for the motion (PlaceAt before MakeMotion).</summary>
        private bool _spotWaiting;
        private int _spotX;
        private int _spotY;
        private int _spotZ;

        /// <summary>The heading last set, for a motion still to come.</summary>
        private int _heading;

        /// <summary>The rune shelf, the runes in the casting hollow, both games'. The session holds it, so a cast that clears
        /// it (Armageddon, UWPlayerCaster) clears it whether or not a screen draws it; the record has every change at
        /// once.</summary>
        public UWRuneShelfModel RuneShelf { get; }

        /// <summary>What the player sees by, made here: the carried source from the inventory (TakeInventory), its status's part -
        /// the cast or worn light, Roaming Sight - from this player's host and vitals (LightFromPlayer). UWLighting draws it and
        /// writes what only the scene knows (the place's minimum, the crystal ball, the debug's brightness). A fresh one when
        /// the scene ends (Clear).</summary>
        public UWPlayerLight Light { get; private set; } = new UWPlayerLight();

        /// <summary>OBJECTS.DAT's light sources for the light's carried brightness, null in a session without data.</summary>
        private UWObjectProperties? _lightProperties;

        /// <summary>The session's world (UWGameSession's constructor): the world the player's rules ask
        /// (UWPlayerPolicy.World).</summary>
        public UWSessionWorld? SessionWorld { get; private set; }

        internal void UseWorld(UWSessionWorld world)
        {
            SessionWorld = world;
        }

        /// <summary>The session's data (UWGameSession's constructor): the light's sources, the weapon hands' steps (the
        /// first game's hand begins sheathed with the axe; the weapon in hand follows the equipment once drawn,
        /// UWGameSession.StepWeaponInHand).</summary>
        internal void UseGameData(UWGameData? data)
        {
            _lightProperties = data != null ? data.ObjectProperties : null;
            Light.ObjectProperties = _lightProperties;
            _weaponAnimations = data != null ? data.WeaponAnimations : null;

            if (data != null && !data.Profile.Facts.Combat.StepAttack)
                Swing.Init(data.WeaponAnimations, data.PowerGem, WeaponTypes.RightHandAxe);
        }

        // ------------------------------------------------- The weapon hands

        /// <summary>WEAP.DAT's steps, null in a session without data.</summary>
        private UWWeaponAnimations? _weaponAnimations;

        /// <summary>
        /// THE FIRST GAME'S WEAPON HAND (UWWeaponSwing): drawing, sheathing, the swing's steps, the gem. The session steps it at
        /// the weapon's late stage (UWGameSession.StepWeaponSteps) and the attack swings it (UWSessionAttack.Hand); the scene's
        /// UWWeaponView turns its frames into pictures.
        /// </summary>
        public UWWeaponSwing Swing { get; } = new UWWeaponSwing();

        /// <summary>Whether the first game's hand has its pictures' steps (UseGameData, UWWeaponView.Init).</summary>
        public bool HasSwing => Swing.IsInitialised;

        private UWWeaponStepsUw2? _stepsUw2;

        /// <summary>THE SECOND GAME'S WEAPON HAND (UWWeaponStepsUw2), made on first use with WEAP.DAT's records: stepped at the
        /// screen's late stage (UWGameSession.StepWeaponUw2), swung by the attack.</summary>
        public UWWeaponStepsUw2 StepsUw2
        {
            get
            {
                if (_stepsUw2 == null)
                    _stepsUw2 = new UWWeaponStepsUw2(_weaponAnimations != null ? _weaponAnimations.Uw2Records : null);

                return _stepsUw2;
            }
        }

        /// <summary>
        /// What the second game's hand holds now (the game's PLAYDATA.C): read from the inventory, which goes on from the record
        /// at every move, else from the record. A melee weapon by its skill, 0 to 2; the fist for an empty hand, anything not a
        /// weapon and a missile weapon of class 0 to 7; none (-1) for the other missile weapons. lefty the record's hand bit.
        /// Asked by the hand where adjust_weapon asks (UWWeaponStepsUw2.Tick).
        /// </summary>
        public int KindInHandUw2(UWObjectClassProperties classes, out bool lefty)
        {
            UWPlayerRecordUw2? file = Record.FileUw2;

            lefty = file != null && file.LeftyBit;

            int slot = UWWeaponStepsUw2.RightHandSlot - (lefty ? 1 : 0);
            int id = -1;

            if (Inventory != null)
            {
                UWObject? held = Inventory.GetEquipped(UWInventoryModel.FromSavegameSlot(slot));

                id = held != null ? held.ID : -1;
            }
            else if (file != null)
            {
                id = file.SlotItemId(slot);
            }

            if (id >= 0 && id < 0x10)
            {
                if (classes.TryGetMeleeWeapon(id, out UWObjectClassProperties.MeleeWeapon weapon))
                {
                    int skill = System.Math.Min(System.Math.Max((int)weapon.SkillType, UWWeaponStepsUw2.FirstSkill),
                        UWWeaponStepsUw2.LastSkill);

                    return skill - UWWeaponStepsUw2.FirstSkill;
                }
            }
            else if (id >= 0x10 && id < 0x20 && (id & 0xF) > 7)
            {
                return -1;
            }

            return UWWeaponStepsUw2.FistKind;
        }

        /// <summary>
        /// THE VIEW'S PITCH as the look holds it, in the original's units - 0x10000 a circle, positive up: the original's own
        /// pitch of the player's view, kept in its data segment and never in the save (chg_plyp steps it by 0x400, up to 0x1000
        /// either way); the modern scheme's free pitch rounded to a unit. 0 is straight ahead, as after every start and load.
        /// NOT what is drawn: the shake and the swimmer's view move the camera around it. The heading beside it is the motion's
        /// (Motion.CameraYaw).
        /// </summary>
        public int ViewPitch => Pitch.Units;

        /// <summary>The view's pitch with the original's look steps and the second game's swing (UWViewPitch). UWPlayerLook draws
        /// it; the modern free look writes its own in.</summary>
        public UWViewPitch Pitch { get; } = new UWViewPitch();

        /// <summary>The screen shake's rounds: set_effect starts a channel, the session's frame steps them, the noise rule asks
        /// IsShaking, the camera draws Strength.</summary>
        public UWShakeRounds Shake { get; } = new UWShakeRounds();

        /// <summary>
        /// THE SECOND GAME'S PARALYSIS (the tym rune): do_player_input gives no speed (PHYSICS.C:662), the view
        /// (mous_in_3d) and the right panel (mous_in_panel) take no click, fight cannot be chosen and no rune cast begins
        /// (RUNES.C:174). The record's counter is not zero; false on the first game.
        /// </summary>
        public bool IsParalysedUw2 => Record.FileUw2 != null && Record.FileUw2.Paralysis != 0;

        /// <summary>sleepbits and in_void (the Void): the panel, the inventory and the fight are shut.</summary>
        public bool IsAsleepInVoidUw2 => Record.FileUw2?.Void.IsAsleepInVoid == true;

        /// <summary>The second game's paralysis running down.</summary>
        public UWParalysisClockUw2 ParalysisUw2 { get; } = new UWParalysisClockUw2();

        /// <summary>The player's heading in 256 steps, PlayerFacing &gt;&gt; 8 (the motion's camera yaw), -1 without a motion -
        /// what the compass, the heading strip, the minimap and the maps show.</summary>
        public int HeadingByte => Motion != null ? (Motion.CameraYaw >> 8) & 0xFF : -1;

        /// <summary>The player's square in the game (the motion's params &gt;&gt; 8), false without a motion.</summary>
        public bool TryGetSquare(out int tileX, out int tileY)
        {
            tileX = Motion != null ? Motion.Params.X >> 8 : -1;
            tileY = Motion != null ? Motion.Params.Y >> 8 : -1;

            return Motion != null;
        }

        public void TakeVitals(UWPlayerVitals vitals, UWArmourProtection.Status status)
        {
            if (Vitals != null)
                Vitals.Spells.ActiveSpellsChanged -= OnActiveSpellsChanged;

            Vitals = vitals;
            Status = status;

            if (Vitals != null)
                Vitals.Spells.ActiveSpellsChanged += OnActiveSpellsChanged;

            LightFromPlayer();
        }

        public void TakeHost(UWPlayerHost host)
        {
            if (Host != null)
                Host.StatusRefreshed -= OnStatusRefreshed;

            Host = host;

            Host.StatusRefreshed += OnStatusRefreshed;

            LightFromPlayer();
        }

        /// <summary>
        /// THE INVENTORY TO THIS PLAYER (the first game's UWInventory hands its model over, the second game's is made here,
        /// MakeInventory): its carried light goes to this player's light from now on, and at once - the model may have told its
        /// light before it was handed over.
        /// </summary>
        public void TakeInventory(UWInventoryModel inventory)
        {
            StopFollowingInventory();

            Inventory = inventory;

            if (Inventory != null)
            {
                Inventory.CarriedLightChanged += OnCarriedLightChanged;
                Inventory.InventoryChanged += OnInventoryChanged;
                Inventory.ApplyCarriedLight();
            }
        }

        private void StopFollowingInventory()
        {
            if (Inventory == null)
                return;

            Inventory.CarriedLightChanged -= OnCarriedLightChanged;
            Inventory.InventoryChanged -= OnInventoryChanged;
        }

        /// <summary>AN INVENTORY CHANGE IS A STATUS PASS in the original (pick up, drop, equip, move, use up): every one except
        /// opening, closing and scrolling a container and a light that only burned down a point
        /// (UWInventoryModel.IsQuietChange). The status is stale after every change, a quiet one too.</summary>
        private void OnInventoryChanged()
        {
            Session.QuestLog.NoteCarried();

            if (Host == null)
                return;

            Host.MarkStatusStale();

            if (Inventory != null && !Inventory.IsQuietChange)
                Host.RequestStatusPass();
        }

        /// <summary>THE SECOND GAME'S WORKSPACE the inventory was made from (UWSessionInventoryUw2): its records the carried
        /// things are in, and the record it was read from.</summary>
        public UWInventoryWorkspace? Workspace { get; set; }

        /// <summary>The record the workspace was read from; another record makes a new inventory.</summary>
        public UWPlayerRecordUw2? WorkspaceFile { get; set; }

        /// <summary>THE INVENTORY MODEL, made here at a game's start (the first game's in UWSessionStart) and in the second game
        /// whenever the record is another: over the game's data and the level, this player's from the start.</summary>
        public UWInventoryModel MakeInventory(System.Func<DataImport?> data, System.Func<UWLevel?> level)
        {
            UWInventoryModel inventory = new UWInventoryModel(data, level, Session);

            TakeInventory(inventory);

            return inventory;
        }

        private void OnCarriedLightChanged(UWInventoryModel.CarriedLight light)
        {
            Light.TakeCarried(light);
        }

        public void TakeMotion(UWPlayerMotion motion)
        {
            Motion = motion;
        }

        /// <summary>
        /// THE LIGHT AS THE PLAYER'S STATUS: the status pass's brightest light of class 0 (a cast light or a worn enchantment) on
        /// every refresh of the status, in both games. Whichever comes last - the host, the vitals or the light - brings the
        /// light up to date at once.
        /// </summary>
        private void OnStatusRefreshed(UWArmourProtection.Status status)
        {
            Light.MagicBrightness = status.Brightness;
        }

        /// <summary>
        /// ROAMING SIGHT LIGHTS THE VIEW AT LEVEL 6 (the original's WizEye, set_light(6) in FixPlayerEquips): from the
        /// vitals' active spells when they change, in both games. Until step E3g the first game's UWCharacter wrote it at
        /// once and the second game's UWVitalsUw2 at its next frame's end.
        /// </summary>
        private void OnActiveSpellsChanged(bool hastened, bool roamingSight, bool timeFrozen, bool telekinesis)
        {
            Light.RoamingSight = roamingSight;
        }

        /// <summary>The light takes what the player's status and spells hold now - when the host or the vitals came.</summary>
        private void LightFromPlayer()
        {
            UWArmourProtection.Status? status = Host != null ? Host.Status : Status;

            if (status != null)
                Light.MagicBrightness = status.Brightness;

            if (Vitals != null)
                Light.RoamingSight = Vitals.Spells.HasRoamingSight;
        }

        /// <summary>
        /// THE DRAWN WEAPON: the record's bit (UWPlayerStore.IsWeaponDrawn), one truth for both games - the fight command (UWSessionCommand) writes
        /// it, the creatures' target, the conversations, the barter and the music read it. It is saved with the record, as the
        /// original's; a restore or a new game puts the weapon away (reset_game's punt_fightmode, UWSaveCodec).
        /// </summary>
        public bool IsWeaponDrawn => Record.IsWeaponDrawn;

        /// <summary>The weapon drawn or put away (pick_fightmode, punt_fightmode): the record's bit. What the picture and the
        /// music do with it stays the game's.</summary>
        public void DrawWeapon(bool drawn)
        {
            Record.WriteWeaponDrawn(drawn);
        }

        /// <summary>
        /// THE LOAD PUT A DRAWN WEAPON AWAY: the restored record had the weapon drawn, and the load cleared it
        /// (PutWeaponAwayOnLoad). The original's restore calls punt_fightmode (uw1 ui/OPTIONS.C, MAINMENU.C; uw2 MAINMENU.C,
        /// WRAPPER.C), which does something only for a weapon the save had drawn - then the first game's
        /// set_random_walking_music starts a walking theme at once, whatever plays (the scene's start asks the music for it,
        /// UWFrontEndUw1.ShowWorld). False for a new game and a save with the weapon put away.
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
        /// THE KIND OF THE PLAYER'S LAST WEAPON: the second game's player_weapon (uw2 combat/COMBAT.C:85), which GetPlayerWeapon
        /// sets when the player's swing begins - 0 the fist, 1 blunt, 2 edged, 3 a launcher with its ammunition, 4 without
        /// (UWCombatVariantUw2) - and do_damage takes for the sound of every hit on anything but the player, whoever strikes
        /// (IUWCombatVariant.OtherHitSound). The first game has none and never sets it. A global of the original, never in
        /// the save: the fist at a session's start, kept over the level change's scene (not cleared).
        /// </summary>
        public int LastWeaponKind { get; private set; } = UWCombatVariantUw2.FistWeapon;

        public void TakeWeaponKind(int kind)
        {
            LastWeaponKind = kind;
        }

        /// <summary>The scene that held the player is gone (UWSceneStart.OnDestroy): nothing of it answers for the
        /// next scene's first moments, before its own session is current. The second game's record stays (Record).</summary>
        public void Clear()
        {
            if (Vitals != null)
                Vitals.Spells.ActiveSpellsChanged -= OnActiveSpellsChanged;

            if (Host != null)
                Host.StatusRefreshed -= OnStatusRefreshed;

            StopFollowingInventory();

            Vitals = null;
            Status = null;
            Host = null;
            Policy = null;
            IsSecondGameStartDue = true;
            Inventory = null;
            Motion = null;
            _spotWaiting = false;
            _heading = 0;
            Light = new UWPlayerLight { ObjectProperties = _lightProperties };
            Pitch.Reset();
            Defender.WearOnCriticalHit = null;
        }
    }
}
