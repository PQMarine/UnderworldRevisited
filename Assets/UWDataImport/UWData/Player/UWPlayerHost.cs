#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S HOST, ONE FOR BOTH GAMES: what runs around the vitals - the worn
    /// status, made anew when it is stale and on the original's status pass (FixPlayerEquips) with the worn curse's
    /// strike, and the frame's order: the game clock, the player ticks that came due and the status pass (RunFrame).
    /// What differs between the games is the game's policy (IUWPlayerHostPolicy); where the status's motion goes is the
    /// game's around it, told by StatusRefreshed, and its light is the session's player's (UWSessionPlayer).
    ///
    /// MADE BY THE SESSION'S PLAYER with the vitals and the game's policy (UWSessionPlayer.BeginFirstGame, BeginSecondGame):
    /// one for each start of the vitals.
    /// </summary>
    public sealed class UWPlayerHost : IUWVitalsHost
    {
        /// <param name="startsStale">The status is made anew at the first frame (the first game); the second game's first
        /// status waits for its screen's inventory, its policy's.</param>
        /// <param name="tickPitTicks">The player tick's length in PIT ticks: 21 seconds in the first game
        /// (UWPlayerTick.PitTicks), 20 in the second (UWPlayerVariantUw2.TickPitTicks).</param>
        /// <param name="session">The session whose player this is the host of.</param>
        public UWPlayerHost(UWGameSession session, bool startsStale, int tickPitTicks)
        {
            _session = session;
            IsStatusStale = startsStale;
            _ticks = new UWPlayerTickCounter(tickPitTicks);
        }

        private readonly UWGameSession _session;

        /// <summary>The player tick, counted in PIT ticks of the session's clock.</summary>
        private readonly UWPlayerTickCounter _ticks;

        /// <summary>The PIT ticks handed to the player tick so far, for the smoke run's check against the clock.</summary>
        public long TicksFed => _ticks.Fed;

        /// <summary>The count starts with time already gone (the first game's first frame after a load,
        /// see UWPlayerPolicy).</summary>
        public void PreloadTicks(long ticks)
        {
            _ticks.Preload(ticks);
        }

        /// <summary>
        /// THE PLAYER'S FRAME, ONE ORDER FOR BOTH GAMES: what the game does first (the second game's guard of
        /// its record); the status when it is stale; the frame's game time onto the vitals' clock (none while the game is
        /// held or a conversation is open); the game's own after the clock (the first game's count preloaded after a load,
        /// the second game's record clock and paralysis); the player ticks that came due counted; the game's own after
        /// the count (the first game's timer of the last tick, the second game's first status); each tick run with the
        /// carried lights (UWPlayerHostRules.RunPlayerTicks); the status pass; the game's own after the ticks (the second
        /// game's spells, status and record). Until this step each game's component ran its own copy of this order. The noise
        /// on the frames' time was its last part until step E5e and is a call of its own since (TickNoise).
        /// </summary>
        public void RunFrame(UWSessionClock clock)
        {
            if (_policy == null)
                return;

            _policy.OnFrameStart();
            RefreshStatusIfStale();

            int frameTicks = _policy.TakeFrameTicks(clock);
            UWPlayerVitals? vitals = _policy.Vitals;

            // THE SAVED GAME TIME RUNS WITH THE CLOCK: the frame's game time onto the game clock, as check_physics
            // adds its delta.
            if (vitals != null)
                vitals.AdvanceClock(frameTicks);

            _policy.OnClockAdvanced(frameTicks);

            int ticks = _ticks.Advance(frameTicks);

            _policy.OnTicksCounted(ticks);

            // After the count: the second game's first status may have come with it, and its inventory is the screen's.
            _session.PlayerHostRules.RunPlayerTicks(ticks, _policy.Vitals, Status, _policy.WornInventory);

            // After the ticks: a spell that ended or a light that went out asks for a pass too.
            RunStatusPass();

            _policy.OnTicksRun(ticks);
        }

        /// <summary>The clock's running frames at the last frame, in PIT ticks (UWSessionClock.RunTicks).</summary>
        private long _lastNoiseTicks;

        /// <summary>
        /// THE NOISE ON THE GAME'S CLOCK: the running frames' PIT ticks since the last frame, handed to UWPlayerNoise.TickQuietness.
        /// The frames' time alone - an easy step is a call of its own (UWPlayerVitals.ReportEasyMovementStep), not its 0x40
        /// ticks; held frames and conversations bring none. A new or loaded game starts its clock again: no time has passed.
        /// IT IS ITS OWN CALL AT THE TERRAIN'S STAGE (UWGameSession.StepNoise), as move_physics runs
        /// make_noise after parse_effect and before display_scr's player_attack: the attack's noise (the held charge, the
        /// strike) is the frame's last word, as there.
        /// </summary>
        public void TickNoise(UWSessionClock clock)
        {
            UWPlayerVitals? vitals = _policy != null ? _policy.Vitals : null;

            if (clock == null || vitals == null)
                return;

            long now = clock.RunTicks;
            int ticks = now >= _lastNoiseTicks ? (int)Math.Min(int.MaxValue, now - _lastNoiseTicks) : 0;

            _lastNoiseTicks = now;
            vitals.Noise.TickQuietness(ticks);
        }

        private IUWPlayerHostPolicy? _policy;

        /// <summary>
        /// THE VITALS TO THE SESSION AND THEIR EVENTS WIRED, ONCE FOR BOTH GAMES. What both games do the same is here: the hand-over (the vitals, this host, the wear of a
        /// critical hit), the status pass, the level's share of the five-minute block, the swim check. What each
        /// game shows, plays or adds is its policy's row (IUWPlayerHostPolicy's On... members). Events only one game hears
        /// stay with its component: the first game's DamageRecorded (the debug overlay's stamp), the second game's
        /// DayStepDue. The hand-over comes first, then the events, before the vitals are initialised.
        /// </summary>
        public void Attach(UWSessionPlayer player, UWPlayerVitals vitals)
        {
            IUWPlayerHostPolicy policy = _policy ?? throw new InvalidOperationException("the host needs its game's policy first (Use)");

            player.TakeVitals(vitals, Status);
            player.TakeHost(this);
            player.Defender.WearOnCriticalHit = policy.WearOnCriticalHit;

            vitals.VitalsChanged += policy.OnVitalsChanged;
            vitals.StatusPassDue += RequestStatusPass;

            // The level's share of the five-minute block, in duration_check's order: the wandering monsters' roll, then
            // yearly_checkup (both games, uw2 PLAYTIME.C:139).
            vitals.FiveMinuteBlockDue += () => _session.PlayerHostRules.FiveMinuteBlock(policy.World);

            // The swim check on the player tick (the session's); the second game's duration_check goes on.
            vitals.SwimCheckDue += () =>
            {
                _session.RunSwimCheck();
                policy.OnSwimCheckRun();
            };

            vitals.Skills.IdentificationReset += policy.OnIdentificationReset;
            vitals.Damaged += policy.OnDamaged;
            vitals.CombatShakeDue += policy.OnCombatShake;
            vitals.Needs.UnsteadyShakeDue += policy.OnUnsteadyShake;
            vitals.Skills.MessageDue += policy.OnMessage;
            vitals.Skills.KillRewarded += policy.OnKill;
            vitals.Spells.ActiveSpellsChanged += policy.OnActiveSpellsChanged;
        }

        // ------------------------------------------------- IUWVitalsHost, once for both games
        //
        // WHAT THE VITALS ASK OF THE PLAYER: the session's motion, the session's movement and the status, the world and the
        // view's shake from the game (IUWPlayerHostPolicy). Both games' vitals are made with this host (UWPlayerVitals(IUWVitalsHost)).

        /// <summary>The session's player motion, null before a world runs.</summary>
        private UWPlayerMotion? Motion => _session.PlayerState.Motion;

        /// <summary>The level the player is on, for the orb's mana rule - 0-based, -1 without a world
        /// (IUWWorld.LevelIndex).</summary>
        public int DungeonLevelIndex => _policy != null && _policy.World != null ? _policy.World.LevelIndex : -1;

        /// <summary>The player's tile column for the second game's Academy mana: the motion core's, -1 without a world or a
        /// motion (one exists whenever a world runs).</summary>
        public int PlayerTileX => _policy != null && _policy.World != null && Motion != null ? Motion.TileX : -1;

        /// <summary>The regeneration bits of the worn equipment, for the tick (a Ring of Regeneration; UWWornRegeneration).</summary>
        public int WornRegeneration => Status.RegenerationBits;

        /// <summary>The player walks: the motion's speed is not zero (UWPlayerMovement.IsMoving, which both games asked).</summary>
        public bool IsMoving => Motion != null && Motion.Params.Speed > 0;

        /// <summary>How much of the full forward speed is made - the session movement's momentum.</summary>
        public float MovementFraction => _session.Movement.MomentumFraction;

        /// <summary>
        /// The original's motion_state is not zero - in the water (not water walking: UWPlayerMotion.IsInWater), on lava,
        /// floating with Levitate or Fly, or the view still shaking (the combat shake or the tremor). PLAYMOVE.C set_sound
        /// adds four for any of them. ONE SOURCE FOR BOTH GAMES (D93 (a)): the motion itself; the first game read the
        /// session terrain's flags (UWPlayerTerrain), which the terrain step takes from the same motion, the second game the
        /// movement's contact with a second water-walk test the motion's IsInWater has already.
        /// </summary>
        public bool IsInMotionState
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                if (motion != null && (motion.IsInWater || motion.Params.Contact == UWMotionTables.ContactLava
                    || motion.CurrentState == UWPlayerMotion.State.Levitating || motion.CurrentState == UWPlayerMotion.State.Flying))
                    return true;

                return _session.PlayerState.Shake.IsShaking;
            }
        }

        /// <summary>How much damage the armour absorbs at this body location.</summary>
        public int GetArmourAt(int part)
        {
            return part >= 0 && part < Status.Armour.Length ? Status.Armour[part] : 0;
        }

        /// <summary>The damage-type immunities of the worn status (UWArmourProtection.Status.DamageTypeProof).</summary>
        public int DamageTypeProof => Status.DamageTypeProof;

        /// <summary>The game whose player this runs: its vitals, what is worn and its data.</summary>
        public void Use(IUWPlayerHostPolicy policy)
        {
            _policy = policy;
        }

        /// <summary>What the last refresh made of the worn equipment and the active spells (UWArmourProtection.Compute):
        /// the session's player's status (UWSessionPlayer.Status).</summary>
        public UWArmourProtection.Status Status { get; } = new UWArmourProtection.Status();

        /// <summary>
        /// SOMETHING THE STATUS IS MADE OF CHANGED since the last refresh, and the next frame makes it anew (the first
        /// game: every inventory change, the quiet ones too, and a listener of StatusRefreshed that was not there yet). The second game marks nothing: it makes the status anew after a
        /// tick, on the status pass, before a creature's blow and after wear or a repair. NOTHING IS MISSED THAT WAY: a
        /// change without a status pass (a container opened, closed or scrolled, a light burning down a point) cannot change
        /// the status - UWArmourProtection.Compute reads the worn slots and the active spells only, and a light is in a
        /// shoulder slot; the first game's mark on such a change only computes the same status once more.
        /// </summary>
        public bool IsStatusStale { get; private set; }

        /// <summary>A status pass of the original is due: at the frame's end, once however often it was asked.</summary>
        public bool IsStatusPassDue { get; private set; }

        /// <summary>The status was made anew: the session's player takes the light from it, the game around the
        /// motion's abilities and the rest. A listener that could not deliver yet marks the status stale.</summary>
        public event Action<UWArmourProtection.Status>? StatusRefreshed;

        public void MarkStatusStale()
        {
            IsStatusStale = true;
        }

        /// <summary>The original runs FixPlayerEquips now: a spell began or ended, the mushroom, sleep, a mantra, an
        /// inventory change that is no quiet one, a level change or a load.</summary>
        public void RequestStatusPass()
        {
            IsStatusPassDue = true;
        }

        /// <summary>The status anew from what is worn and cast, its stealth on the vitals (UWPlayerHostRules.ComputeStatus;
        /// nothing without vitals), then told.</summary>
        public void RefreshStatus()
        {
            IsStatusStale = false;

            if (_policy != null)
                _session.PlayerHostRules.ComputeStatus(_policy.Vitals, _policy.WornInventory, _policy.Data, Status);

            StatusRefreshed?.Invoke(Status);
        }

        /// <summary>The status when it is stale - the frame's first look at it.</summary>
        public void RefreshStatusIfStale()
        {
            if (IsStatusStale)
                RefreshStatus();
        }

        /// <summary>
        /// THE ORIGINAL'S STATUS PASS, when one is due: the status anew, then the worn curses' summed dice through the
        /// damage pipeline (UWPlayerHostRules.StrikeWornCurse), at the original's timing.
        /// ONE STRIKE PER FRAME: everything that asked since the last frame strikes once - a single drag can raise
        /// several inventory changes in one frame.
        ///
        /// The worn curses strike TOGETHER with their summed dice (UWArmourProtection.Status.CurseDice): the original
        /// rolls each cursed item on its own, but backfire rolls before it looks at the hit points and leaves at least
        /// three, so the dice in the same order give the same hit points either way - only the flash would come twice.
        /// </summary>
        public void RunStatusPass()
        {
            if (!IsStatusPassDue)
                return;

            IsStatusPassDue = false;
            RefreshStatus();

            if (_policy != null)
                _session.PlayerHostRules.StrikeWornCurse(_policy.Vitals, Status);
        }
    }

    /// <summary>
    /// WHAT THE PLAYER'S HOST TAKES FROM THE GAME: the game's own objects, asked whenever the host needs them
    /// - the first game's inventory is its UWInventory's before the session has it, the second game's its screen's.
    /// </summary>
    public interface IUWPlayerHostPolicy
    {
        /// <summary>The player's vitals, null before the game made them.</summary>
        UWPlayerVitals? Vitals { get; }

        /// <summary>What the player wears and carries, as the game's inventory holds it; null before it is there.</summary>
        UWInventoryModel? WornInventory { get; }

        /// <summary>The game's data, for the armour's numbers.</summary>
        DataImport Data { get; }

        /// <summary>The world the player is in, null without one (the vitals' level).</summary>
        IUWWorld? World { get; }

        // The game's rows of the vitals' events (UWPlayerHost.Attach).

        /// <summary>The piece of a critically struck part wears down the game's way.</summary>
        void WearOnCriticalHit(int part);

        /// <summary>Health, mana or poison changed (the first game's flasks).</summary>
        void OnVitalsChanged();

        /// <summary>After the swim check (the second game's Killorn countdown and the Void's sleep).</summary>
        void OnSwimCheckRun();

        /// <summary>Better Lore: the level's lore tries cleared.</summary>
        void OnIdentificationReset();

        /// <summary>A damage request landed or not: the view's flash and the game's combat music.</summary>
        void OnDamaged(UWDamageRequest request, UWDamageOutcome outcome);

        /// <summary>The combat shake of a blow.</summary>
        void OnCombatShake(int level);

        /// <summary>The unsteady shake (a curse, the mushroom).</summary>
        void OnUnsteadyShake(int duration);

        /// <summary>A line for the message scroll.</summary>
        void OnMessage(string message);

        /// <summary>The player killed a creature.</summary>
        void OnKill(bool rewarded);

        /// <summary>The active spells changed.</summary>
        void OnActiveSpellsChanged(bool hastened, bool roamingSight, bool timeFrozen, bool telekinesis);

        /// <summary>The frame's game time in PIT ticks (UWSessionClock.FrameTicks: none while held or in a conversation):
        /// the first game the frame's own, the second game's what it missed too (UWRunTicksReader).</summary>
        int TakeFrameTicks(UWSessionClock clock);

        /// <summary>Before the status's first look of the frame.</summary>
        void OnFrameStart();

        /// <summary>After the frame's game time went onto the vitals' clock, before the ticks are counted.</summary>
        void OnClockAdvanced(int frameTicks);

        /// <summary>After the player ticks that came due were counted, before they run.</summary>
        void OnTicksCounted(int ticks);

        /// <summary>After the ticks ran and the status pass.</summary>
        void OnTicksRun(int ticks);
    }
}
