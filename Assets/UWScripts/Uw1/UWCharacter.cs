using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using System.Collections;
using UWDataImport.UWData;
using UWDataImport;

namespace UnderworldRevisited.Uw1
{
    // Before the movement: the frame moves with this frame's abilities (UWUpdateOrder).
    [DefaultExecutionOrder(UWUpdateOrder.Character)]
    /// <summary>
    /// THE FIRST GAME'S PLAYER AS THE SCENE SHOWS HIM: the weapon hand, the paper doll, the flasks, Roaming Sight's view. What
    /// the rules tell the screen of him comes through the player's port (UWPlayerPortUw1). The vitals, the host and the rules of
    /// their events are the session's player's (UWSessionPlayer, UWPlayerPolicyUw1); this component only shows them.
    /// </summary>
    public class UWCharacter : UWSceneBehaviour, IUWTickLoop
    {
        public FilterMode TextureFilterMode = FilterMode.Point;

        public int CharIndex = 9;

        public bool IsMale
        {
            get { return CharIndex < 5 ? true : false; }
        }


        /// <summary>
        /// The weapon hand and the power gem in the view window (UWWeaponView, its swing engine-free
        /// in UWWeaponSwing).
        /// </summary>
        public UWWeaponView Weapon => _weapon ??= new UWWeaponView(this);

        private UWWeaponView _weapon;

        /// <summary>
        /// The paper doll - the body and the five armour slots (UWPaperdollView, the pictures chosen by
        /// UWPaperdollRules).
        /// </summary>
        public UWPaperdollView Paperdoll => _paperdoll;

        private readonly UWPaperdollView _paperdoll = new UWPaperdollView();

        private DataImport _uwData;
        /// <summary>Init has run: the game's data is there.</summary>
        private bool _isInitialised;
        private UWInventory _inventory;

        /// <summary>
        /// The health and mana flasks (UWFlaskView, the shown levels and the bubbling in the engine-free
        /// UWFlaskGauge).
        /// </summary>
        public UWFlaskView Flasks => _flasks ??= new UWFlaskView(this);

        private UWFlaskView _flasks;

        // The switch for the original's dead resistance nibble (UWArmourProtection.ResistBlowsAddsArmour)
        // is the rule set's combat.resistBlowsAddsArmour, which the session's rules.json sets at its start.

        // THE CURSE STRIKES ON THE ORIGINAL'S STATUS PASS (UnderworldExhumed PLAYDATA.C FixPlayerEquips ->
        // player_affected_by class 9 -> SPELLS.C backfire): whenever the original runs
        // it - equipping, picking up, dropping, any move in the inventory, using something up, a spell beginning or ending,
        // a light going out, the mushroom, sleep, a mantra, a level change or load -, and then every time, with the 0xA8
        // flash. Standing still with a cursed crown costs nothing. Both games' host runs the status pass once a frame
        // (UWPlayerHost.RunStatusPass).

        public void Init(DataImport uwData)
        {
            _uwData = uwData;

            // THE FIRST GAME'S PLAYER: its front end calls this (UWFrontEndUw1.InitialiseUi), after
            // its session became current. The second game's world takes this component out of its scene
            // (UWFrontEndUw2.RemoveFirstGameCharacter). The vitals, their host and the rows of their events are the
            // session player's; this component shows them.
            UWSessionPlayer player = Scene.Session.PlayerState;

            // A game's start began them on the session (UWSessionStart.StartFirstGame), with their numbers; the launch's
            // main menu has no start, and they begin here.
            bool begun = player.Vitals != null;
            UWPlayerVitals vitals = begun ? player.Vitals : player.BeginFirstGame(_uwData);

            // The debug overlay's stamp of the last hit.
            vitals.DamageRecorded += OnDamageRecorded;

            // The session's hand shown (UWWeaponView); the session began it sheathed with the axe (UWSessionPlayer.UseGameData).
            Weapon.Init(_uwData, TextureFilterMode);

            // The body picture from the save game, if one is loaded (UWPaperdollRules.GetBodyIndex);
            // the Inspector's value otherwise.
            UWPlayerFile loaded = _uwData != null ? _uwData.Session.PlayerState.Record.FileUw1 : null;

            CharIndex = loaded != null
                ? UWPaperdollRules.GetBodyIndex(loaded.Body, loaded.IsFemale)
                : UWPaperdollRules.ValidBodyIndex(CharIndex);

            // No manual wiring in the scene needed - same self-creation pattern
            // as UWInventory in UWGameUI.Awake().
            _inventory = GetComponent<UWInventory>();

            if (_inventory == null)
                _inventory = gameObject.AddComponent<UWInventory>();

            _inventory.TakeSessionModel();

            // The paper doll follows the inventory (UWPaperdollView).
            _paperdoll.Init(_uwData, CharIndex, TextureFilterMode, _inventory);

            // After the inventory is the session's: seeding the active spells runs the status pass, which needs it. The
            // numbers come from the record (a save game, a created character or PLAYER.DAT).
            _inventory.HandToSession();
            vitals.Skills.LogExperience = Scene.Tuning != null && Scene.Tuning.LogExperience;

            if (!begun)
                vitals.Initialise(_uwData, UWPlayerVitals.StartValues.Default);

            Flasks.Init(uwData.GameData.Flasks, TextureFilterMode, vitals);

            _isInitialised = true;
        }

        private void OnDestroy()
        {
            _paperdoll.Detach();
            _paperdoll.Release();
        }

        public float LastDamageTime { get; private set; } = -1f;

        /// <summary>The vitals' DamageRecorded: a hit or a curse was recorded - stamp the time.</summary>
        public void OnDamageRecorded()
        {
            LastDamageTime = Time.time;
        }

        /// <summary>The level of the last combat shake (0 to 3) and when it came, for the F1
        /// overlay - so a test can see whether a hit shook and how hard.</summary>
        public int LastShakeLevel { get; private set; } = -1;

        public float LastShakeTime { get; private set; } = -1f;

        /// <summary>A blow shook the view at this level.</summary>
        public void StampShake(int combatLevel)
        {
            LastShakeLevel = combatLevel;
            LastShakeTime = Time.time;
        }

        // ------------------------------------------------- Active spells

        // Freeze Time is the session's player's (Scene.Session.PlayerState.IsTimeFrozen).

        /// <summary>
        /// Applies or withdraws the detached view of Roaming Sight.
        ///
        /// HERE AND ONLY HERE, because all endings converge in the vitals' spell pass: expiry,
        /// clicking the icon away, sleep and loading a save game. So there can be
        /// no state in which the spell is still running and the camera is already back.
        ///
        /// The component sits on THIS object, i.e. on the player camera. The world position
        /// of the view, however, comes from the BODY: UWCharacter itself hangs on the camera and moves
        /// with its pitch motion.
        /// </summary>
        public void ShowRoamingSight(bool active)
        {
            // One start for both games (UWRoamingSight.Start); the classic screen's pointer cell.
            if (active)
                UWRoamingSight.Start(Scene, gameObject, false, null);
            else if (Scene.RoamingSight != null)
                Scene.RoamingSight.Stop();
        }

        /// <summary>The feet in zpos steps - the height the original keeps in the player object,
        /// from the motion core (UWPlayerMovement.FeetZPos: the params'
        /// height over eight, as phys_affect_player writes it). The rules that count on the tile grid measure from
        /// here (UWReachRules, UWArmourProtection.PickBodyPart).</summary>
        public int GetFeetZPos()
        {
            UWPlayerMovement movement = Scene.PlayerMovement;

            return movement != null ? movement.FeetZPos : UWUnits.WorldToZPos(transform.position.y);
        }

        /// <summary>The body's height in zpos steps, from COMOBJ.DAT for the adventurer (23) - what
        /// the original adds to the feet for the top of the body.</summary>
        public int GetBodyHeightZ()
        {
            return Scene.Session.World.Creatures.PlayerBodyHeightZ;
        }


        // ---------- The game tick

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.Character, UWTickStage.Weapon, UWTickStage.WeaponSteps);
        }

        /// <summary>
        /// THE CHARACTER'S STAGE OF THE GAME TICK. Not initialised: no game data was found and the setup
        /// screen is up (UWSetupMenu). Then the session's player step (UWGameSession.StepPlayer): the status when stale, the
        /// game clock, the player ticks, the status pass and the noise, both games' host. The weapon is a stage of its own
        /// after the physics (the original's player_attack in display_scr, after check_physics).
        /// </summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return _isInitialised;
        }

        /// <summary>After the player's step the flasks; after the hand's step its pictures (the attack and the hand's steps
        /// are the session's: UWSessionAttack.Run, UWGameSession.StepWeaponSteps; they are held by the conversation and the
        /// modal screens, which the attack's port answers).</summary>
        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
            if (stage == UWTickStage.Weapon)
                return;

            if (stage == UWTickStage.WeaponSteps)
            {
                Weapon.Sync();

                return;
            }

            // The flasks: the redraw of what the session's step moved (UWGameSession.StepFlasks) and
            // of the fill (UWFlaskView).
            Flasks.Tick();

        }
    }
}
