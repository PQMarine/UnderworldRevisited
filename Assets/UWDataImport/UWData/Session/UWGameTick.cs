#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A FRAME BRINGS TO THE GAME'S RULES: the frame's real time and
    /// the two gates the clock asks at its start - the game clock held (a menu, the map, a death) and a conversation open.
    /// The engine fills it once a frame (UWSessionClockFeed) and the session's frame begins with it
    /// (UWGameSession.BeginFrame).
    /// </summary>
    public readonly struct UWFrameInput
    {
        /// <summary>The real seconds since the last frame began (not the engine's scaled time).</summary>
        public readonly double RealSeconds;

        /// <summary>The game clock is held at the frame's start.</summary>
        public readonly bool IsHeld;

        /// <summary>A conversation is open at the frame's start.</summary>
        public readonly bool IsTalking;

        /// <summary>A mouse button is held at the frame's start (the session's question waits for the buttons that answered
        /// it, UWSessionPrompt).</summary>
        public readonly bool ButtonsHeld;

        public UWFrameInput(double realSeconds, bool held, bool talking, bool buttonsHeld = false)
        {
            RealSeconds = realSeconds;
            IsHeld = held;
            IsTalking = talking;
            ButtonsHeld = buttonsHeld;
        }
    }

    /// <summary>
    /// THE PORT OF THE ETHEREAL VOID as the screen shows it (the first game's level 9, UWGameSession.StepVoid): whether the view
    /// is shown, and the compass, which does not follow the view direction there (reference playerdatloop: UpdateCompass only
    /// outside level 9) - it stays where it was on entering and only jumps on an effect. The flash and the quake go through
    /// the session's presentation. Without a port the view counts as shown.
    /// </summary>
    public interface IUWVoidPort
    {
        /// <summary>The game's view and panel are shown (the effects rest while they are off: noclip, a cutscene).</summary>
        bool IsViewShown { get; }

        /// <summary>An effect threw the compass to this one of the 16 directions.</summary>
        void ShowCompassStep(int step);

        /// <summary>Every frame: whether the compass stands still, the player being in the Void.</summary>
        void FreezeCompass(bool frozen);
    }

    /// <summary>
    /// WHAT THE LATE TRIGGERS FIRE THROUGH: the scene's hosts for the trap rules and the
    /// runes, and the eye of Roaming Sight.
    /// </summary>
    public interface IUWLateTriggerHost
    {
        /// <summary>The second game's spell host a rune's touch casts through; null without the second game's vitals (the
        /// queued runes then go unfired, as before).</summary>
        IUWSpellHost? RuneSpells { get; }

        /// <summary>A firing of the second game as by the player, its lines to the second game's scroll.</summary>
        IUWTrapHost? ByPlayer();

        /// <summary>The host one of the player's own move triggers fires through (the movement's step): the first
        /// game's lines to the message scroll of the interaction, the second game's to its scroll; null without a world.</summary>
        IUWTrapHost? PlayerMoves();

        /// <summary>A firing of the second game by this creature, its lines to the scroll; null when its picture is no
        /// creature's.</summary>
        IUWTrapHost? ByCreature(UWCreatureActor actor);

        /// <summary>A move trigger's firing with its mover as the one struck: the creature (actor), a thing in flight
        /// (thing), or neither - each game's own host.</summary>
        IUWTrapHost? ByMover(UWCreatureActor? actor, int thing);

        /// <summary>The tile of Roaming Sight's eye while it runs (a second place to be near for the timers); Nowhere
        /// otherwise.</summary>
        UWTilePos RoamingEyeTile { get; }
    }

    /// <summary>What the last late-trigger step did (the E4-8 compare and the self-check).</summary>
    public struct UWLateTriggerReport
    {
        /// <summary>The runes on the queue when it ran; Dropped when there was no spell host to fire them.</summary>
        public int Runes;

        public bool RunesDropped;

        /// <summary>The second game's plates were followed.</summary>
        public bool Plates;

        /// <summary>The timers' animation steps due, and whether they ran (not while time is frozen).</summary>
        public int TimerSteps;

        public bool TimersRan;

        /// <summary>The other move triggers on the queue when it ran.</summary>
        public int Triggers;
    }

    /// <summary>
    /// THE LEVEL'S ANIMATIONS WITH FRAMES LEFT (UWAnimationOverlay.Fate): only a save made while such an effect ran
    /// brings one in, a hit's blood
    /// (put_effect, length 2) saved within a moment. Each ends when the session clock's running ticks reach its end (the
    /// frames' time, none while held or in a conversation), in the order they were put in.
    /// </summary>
    public sealed class UWAnimationExpiries
    {
        private struct Entry
        {
            public UWObject Object;

            public long EndAt;

            public bool Goes;
        }

        private readonly List<Entry> _pending = new List<Entry>();

        /// <summary>The animations the last step ended.</summary>
        public List<UWObject> Ended { get; } = new List<UWObject>();

        /// <summary>Of those, the ones that went and were in the world (IUWWorldObjects.Remove answered true).</summary>
        public HashSet<UWObject> Removed { get; } = new HashSet<UWObject>();

        public int Count => _pending.Count;

        /// <summary>An animation ends pitTicks of running time after now; goes when it leaves the world then.</summary>
        public void Add(UWObject obj, long now, int pitTicks, bool goes)
        {
            _pending.Add(new Entry { Object = obj, EndAt = now + pitTicks, Goes = goes });
        }

        /// <summary>Whether the animation is still running.</summary>
        public bool IsPending(UWObject obj)
        {
            foreach (Entry entry in _pending)
            {
                if (entry.Object == obj)
                    return true;
            }

            return false;
        }

        /// <summary>The ends due at now, in the list's order (UWGameSession.StepAnimationExpiry).</summary>
        public void RunDue(long now, IUWWorld? world)
        {
            Ended.Clear();
            Removed.Clear();

            for (int at = 0; at < _pending.Count; at++)
            {
                Entry entry = _pending[at];

                if (now < entry.EndAt)
                    continue;

                _pending.RemoveAt(at--);
                Ended.Add(entry.Object);

                if (!entry.Goes)
                {
                    UWLevel? level = world != null ? world.Level : null;

                    if (level != null)
                        level.Animations.Remove(entry.Object);
                }
                else if (world != null && world.Objects.Remove(entry.Object))
                {
                    Removed.Add(entry.Object);
                }
            }
        }
    }

    /// <summary>
    /// THE GAME TICK'S STEPS: each rule loop's rule part as a step of the session. A step asks
    /// its gates as it runs, where they are kept - the held clock and the open conversation (UWClockHolds), the world built and
    /// running (UWSessionWorld), the blink (UWSessionBlack), the teleports (UWLevelTravel) - so a conversation opened in a frame
    /// closes the gate for the stages after it in the same frame.
    /// </summary>
    public sealed partial class UWGameSession
    {
        /// <summary>
        /// THE DOORS' STEP: the frame's game
        /// time in fine ticks steps the moving doors on the original's grid (UWDoorActors.Advance); a held clock or an open
        /// conversation gives the frame none (UWSessionClock.FrameFineTicks), and without a level nothing is fed. Returns
        /// the fine ticks fed.
        /// </summary>
        public int StepDoors()
        {
            if (World.CurrentLevel == null)
                return 0;

            int fine = Clock.FrameFineTicks;

            World.Doors.Advance(fine);

            return fine;
        }

        /// <summary>
        /// THE FLASKS' STEP: the session's gauge
        /// (UWSessionPlayer.Flasks) moves by the frame's time while the world runs (none while held or talking, the engine's
        /// time scale 0). Its rolls are the game's: a run without
        /// pictures draws them as the game does. Returns whether the gauge stepped.
        /// </summary>
        public bool StepFlasks()
        {
            UWSessionPlayer player = PlayerState;
            float seconds = Clock.FrameRuns ? (float)FrameRealSeconds : 0f;

            player.FlasksMoved = false;

            UWPlayerVitals? vitals = player.Vitals;

            if (vitals == null)
                return false;

            player.FlasksMoved = player.Flasks.Step(Random, seconds, vitals.CurrentHP, vitals.MaxHP, vitals.CurrentMana, vitals.MaxMana);

            return true;
        }

        /// <summary>
        /// THE SECOND GAME'S MINIMUM LIGHT OF THE PLAYER'S TILE: change_GrSq on every new square (uw2 motion/PHYSICS.C:801-808)
        /// sets the level's minimum from DL.DAT and the tile's light bit (UWDarknessUw2.TileMinimum) into the session's
        /// light, which the rules read (UWPlayerLight.RuleLevel: the exploration's band) and the picture follows. Without
        /// DL.DAT the levels have no minimum.
        /// </summary>
        public bool StepLightMinimumUw2()
        {
            UWLevel? level = World.CurrentLevel;
            UWPlayerMotion? motion = PlayerState.Motion;

            if (!Game.Facts.Terrain.TileMinimumLight || level == null || motion == null)
                return false;

            UWDarknessUw2? darkness = DarknessUw2();

            if (darkness == null)
                return false;

            UWTilePos at = new UWTilePos(motion.TileX, motion.TileY);
            int tileIndex = at.IsOnMap ? at.Index : -1;

            if (World.LevelIndex == _lightLevel && tileIndex == _lightTile)
                return true;

            _lightLevel = World.LevelIndex;
            _lightTile = tileIndex;

            UWTile? tile = at.IsOnMap ? level.GetTile(at.X, at.Y) : null;
            bool bit = tile != null && UWDarknessUw2.TileLightBit(tile.RawTileData);

            PlayerState.Light.LevelMinimum = darkness.TileMinimum(World.LevelIndex, bit);

            return true;
        }

        private int _lightLevel = -1;

        private int _lightTile = -1;

        private UWDarknessUw2? _darknessUw2;

        private bool _darknessRead;

        /// <summary>DL.DAT of the session's data, read once; null without it.</summary>
        private UWDarknessUw2? DarknessUw2()
        {
            if (_darknessRead)
                return _darknessUw2;

            _darknessRead = true;

            string? data = World.Data != null ? World.Data.GameData.DataPath : null;
            string? file = data != null ? System.IO.Path.Combine(data, UWDarknessUw2.FileName) : null;

            if (file != null && System.IO.File.Exists(file))
                _darknessUw2 = new UWDarknessUw2(System.IO.File.ReadAllBytes(file));
            else
                UWLog.Warning("[Session] No " + UWDarknessUw2.FileName + " - the levels have no minimum light.");

            return _darknessUw2;
        }

        /// <summary>
        /// THE PLAYER'S STEP: the session's player host runs its frame on the session's clock (UWPlayerHost.RunFrame: the
        /// status, the game clock, the player ticks, the status pass; the noise is StepNoise's). The scene's gates before it -
        /// the first game's character not yet set up, the second game's record and level not there yet - stay with the loops.
        /// Returns whether a host ran.
        /// </summary>
        public bool StepPlayer()
        {
            UWPlayerHost? host = PlayerState.Host;

            if (host == null)
                return false;

            host.RunFrame(Clock);

            return true;
        }

        /// <summary>
        /// THE FIRST GAME'S WEAPON HAND, a step of the frame: drawing, sheathing and the swing's steps on the session clock's fine
        /// ticks, after the player's step (update_screen's adjust_weapon), the fight mode the session player's drawn
        /// weapon. Not while the attack's port holds the weapon (a conversation, a modal screen), nor before the hand has its
        /// steps.
        /// </summary>
        public bool StepWeaponSteps()
        {
            IUWAttackPort? port = Ports.Attack;

            if (!PlayerState.HasSwing || (port != null && port.HoldsWeapon))
                return false;

            PlayerState.Swing.Tick(Clock.FrameFineTicks, _weaponHand ?? (_weaponHand = new SessionWeaponHand(PlayerState)));

            return true;
        }

        private SessionWeaponHand? _weaponHand;

        /// <summary>
        /// THE FIRST GAME'S WEAPON IN HAND FOLLOWS THE EQUIPMENT: every frame with the weapon drawn, because the weapon can
        /// change in the middle of combat mode in the original (first the old one sheathed, then the new one drawn,
        /// UWWeaponSwing.SetWeaponType). A bow or a sling shows nothing (HasRangedWeapon); else the melee table's skill
        /// type picks the animation, an empty hand the fist of the main hand. Cheap: the swing only acts on a change.
        /// </summary>
        public bool StepWeaponInHand()
        {
            DataImport? data = World.Data;

            if (Game.Facts.Combat.StepAttack || data == null || !PlayerState.HasSwing || !Command.IsFight)
                return false;

            UWInventoryModel? inventory = PlayerState.Inventory;
            UWObject? weapon = inventory == null ? null : inventory.GetEquipped(inventory.MainHandSlot);
            int weaponId = weapon == null ? UWCombat.FistObjectId : weapon.ID;
            UWWeaponSwing swing = PlayerState.Swing;

            // What was in view a moment ago decides whether the change needs the two motions; with a bow nothing was.
            bool nothingWasVisible = swing.HasRangedWeapon;

            swing.HasRangedWeapon = PlayerRangedRules.TryGetAmmunitionId(weaponId, out _);

            if (swing.HasRangedWeapon)
                return true;

            WeaponTypes type = WeaponTypes.RightHandFist;
            bool leftHanded = inventory != null && inventory.IsLeftHanded;

            if (data.GameData.ObjectClassProperties.TryGetMeleeWeapon(weaponId, out UWObjectClassProperties.MeleeWeapon melee))
                type = UWCombat.GetWeaponTypeForWeapon(melee, leftHanded);
            else if (leftHanded)
                type = WeaponTypes.LeftHandFist;

            // An empty hand is the fist, not whatever was held before.
            swing.SetWeaponType(type, nothingWasVisible);

            return true;
        }

        /// <summary>The first game's hand asks for the fight mode: the session player's drawn weapon.</summary>
        private sealed class SessionWeaponHand : IUWWeaponHand
        {
            private readonly UWSessionPlayer _player;

            public SessionWeaponHand(UWSessionPlayer player)
            {
                _player = player;
            }

            public bool IsCombatModeActive => _player.IsWeaponDrawn;
        }

        /// <summary>
        /// THE SECOND GAME'S WEAPON HAND, a step of the frame (adjust_weapon steps each eighth of a second): the fight
        /// command draws it, leaving it sheathes it, the kind in the hand taken
        /// where adjust_weapon asks (UWSessionPlayer.KindInHandUw2); a modal screen of the front end stands the swing. The fight
        /// command is the session's (UWSessionCommand, the drawn weapon); the port may still put it away (the modern
        /// conversation) - without a port it is the session's alone, so the run without Unity draws the weapon too.
        /// </summary>
        public bool StepWeaponUw2()
        {
            if (World.Data == null)
                return false;

            IUWAttackPort? port = Ports.Attack;
            UWObjectClassProperties classes = World.Data.GameData.ObjectClassProperties;
            bool fight = Command.IsFight && (port == null || port.FightCommand);

            PlayerState.StepsUw2.Tick(Clock.FrameFineTicks, fight, port != null && port.IsModal,
                (out bool lefty) => PlayerState.KindInHandUw2(classes, out lefty));

            return true;
        }

        /// <summary>
        /// THE SECOND GAME'S PLAYER STEP: with the record and the game's data there, the vitals begin when the record is
        /// another or the player has none yet (UWSessionPlayer.BeginSecondGame from the session's data), then the player's
        /// step. False while the record or the data is missing.
        /// </summary>
        public bool StepVitalsUw2()
        {
            if (PlayerState.Record.FileUw2 == null || World.Data == null)
                return false;

            if (PlayerState.IsSecondGameStartDue)
                PlayerState.BeginSecondGame(World.Data);

            return StepPlayer();
        }

        /// <summary>
        /// THE PENDING MOVE CARRIED OUT (new_player_pos, the pass's first handler; both games): a
        /// teleport recorded a move (UWLevelTravel.Request), the rest of its frame ran on the old place, and the move is made
        /// at the next frame's start. Only in a frame whose world runs (a conversation, a menu or a prompt keep it waiting;
        /// the night's black holds the clock but carries the move the night asked for) and not while a death runs
        /// (its return moves the player). The carrying out is the travel seat's (UWSessionWorld.TravelSeat, which
        /// builds the level); without one the move stays pending. Returns whether a move was started.
        /// </summary>
        public bool StepNewPlayerPos()
        {
            if (!Travel.HasPending)
                return false;

            if ((!Clock.FrameRuns && !Program.ClockHolds.IsHeldOnlyBy(UWClockHolds.NightHold)) || Flow.IsDying)
                return false;

            // The session's seat, with or without a scene; a world to travel from.
            IUWTravelSeat? seat = World.LevelWorld != null ? World.TravelSeat : null;

            if (seat == null)
                return false;

            Travel.RunPending(seat);

            return true;
        }

        /// <summary>The player's Speed among the active spells halved the world's slot advances in the last walk
        /// (114998-115008); the creatures' and the flights' pictures read it for their step time.</summary>
        public bool PlayerHasSpeed { get; private set; }

        /// <summary>The walk's copy of the creature list: a creature may leave it in its own update.</summary>
        private readonly List<UWCreatureActor> _creatureWalk = new List<UWCreatureActor>();

        /// <summary>The creatures and flights the active list's walk stepped this pass.</summary>
        private readonly HashSet<UWCreatureActor> _walkedCreatures = new HashSet<UWCreatureActor>();

        private readonly HashSet<UWFlight> _walkedFlights = new HashSet<UWFlight>();

        /// <summary>More places than this in one walk is a list that keeps refilling itself: the walk stops (a guard, never
        /// seen; the list has at most 256 entries).</summary>
        private const int MobileWalkLimit = 4 * 256;

        /// <summary>
        /// THE CREATURES' STEP: the creatures' clock advances by
        /// the frame's game time (halved under the player's Speed, none under Freeze Time), and the mobiles run the updates
        /// they are due. Nothing walks while a conversation is open. Returns the clock's units.
        ///
        /// THE MOBILES' WALK: ONE walk over the level's active
        /// list (UWLevel.ActiveMobiles) as ProcessMobileObjects_seg007_1798_3868 walks it - creatures and things in flight
        /// mixed in the list's order, the live list: an entry taken out in a step gets the last one in its place, which is
        /// walked next, and an entry added in the walk (a creature a trap made, a missile fired) is walked in the same pass
        /// when due. A creature or flight without a place on the list (no free slot) runs after the walk.
        /// </summary>
        public int StepCreatures()
        {
            _talkingAtWalk = Program.ClockHolds.IsTalking;

            if (_talkingAtWalk)
                return 0;

            return WalkCreatures(Clock.FrameTicks, false);
        }

        /// <summary>A conversation was open as the frame's creatures' step began: the scheduler's gate takes it from there
        /// (the loop asked once for both, D28 keeps it so), the held clock it asks itself after the walk.</summary>
        private bool _talkingAtWalk;

        /// <summary>
        /// THE SCHEDULER'S STEP: what is
        /// due at the session clock's time runs (UWWorldScheduler.Run, on the ticks the clock's frame began with). The
        /// world runs where no conversation was open as the creatures' step began and the clock is not held now; else
        /// only the conversation waits count the frame. Returns whether the world ran.
        /// </summary>
        public bool StepScheduler()
        {
            bool worldRuns = !_talkingAtWalk && !Program.ClockHolds.IsHeld;

            Schedule.Run(worldRuns);

            return worldRuns;
        }

        /// <summary>
        /// THE VICTORY CHECK IS DUE (the original's change bit 0x400 of the 3D view, handler 10: check_victory):
        /// set by the last talisman's destruction (mob_to_static's editchng(0x400)), the end trap (EndGameMode,
        /// TRIGGER.C) and the full refresh a world's build is (editchng(0x7FFE): the start of a loaded or new game, a level
        /// change) - so a save with the counter at 0 still swirls into the void right after loading. A new session starts
        /// with it set. Not set (the original's full refresh does it too): the return from a conversation or another screen,
        /// which cannot bring the counter to 0.
        /// </summary>
        public bool VictoryCheckDue { get; private set; } = true;

        /// <summary>The end trap's mode (EndGameMode_dseg_1C8F, the trap's owner + 1): the check plays the victory.</summary>
        public int EndGameMode { get; private set; }

        /// <summary>What the last victory check found, for the scene's part after the stage.</summary>
        public UWVictoryOutcome LastVictory { get; private set; }

        /// <summary>editchng(0x400): the victory check runs at the next frame's start.</summary>
        public void FlagVictoryCheck()
        {
            VictoryCheckDue = true;
        }

        /// <summary>The end trap (TRIGGER.C, trap 0x3F): EndGameMode set and the check flagged; the victory plays there.</summary>
        public void FlagEndGame(int mode)
        {
            EndGameMode = mode;
            VictoryCheckDue = true;
        }

        /// <summary>
        /// THE FIRST GAME'S VICTORY CHECK (check_victory, game/SKILLS.C; ONLY WHEN FLAGGED and before the doors,
        /// as the original runs it as the 3D view's handler 10 after new_player_pos and before check_physics, and only
        /// for its change bit 0x400). On a running frame with the world
        /// built: the end trap's mode plays the victory (Win, PlayEnd), else the talisman counter at
        /// 0 with no launch under way starts the journey into the void (Launch, UWEndgameSequence via Endgame.Launch). The flag waits
        /// for a running frame and is spent by the check. Never in the second game.
        /// </summary>
        public UWVictoryOutcome StepVictory()
        {
            LastVictory = UWVictoryOutcome.None;

            if (!VictoryCheckDue)
                return LastVictory;

            if (!Game.End.ChecksVictory)
            {
                VictoryCheckDue = false;

                return LastVictory;
            }

            if (!Clock.FrameRuns || Program.ClockHolds.IsHeld || Program.ClockHolds.IsTalking || !World.HasWorld)
                return LastVictory;

            VictoryCheckDue = false;

            if (Flow.IsEnding)
                return LastVictory;

            if (EndGameMode != 0)
            {
                EndGameMode = 0;
                LastVictory = UWVictoryOutcome.Win;
            }
            else if (EndgameRules.AllTalismansGone() && !Endgame.IsLaunching)
                LastVictory = UWVictoryOutcome.Launch;

            return LastVictory;
        }

        /// <summary>
        /// THE VICTORY CHECK AND WHAT IT FOUND: the end trap's victory is the session's end (PlayEnd: the cutscene and the
        /// screens); the journey into the void is its sequence (Endgame.Launch) on the session's world and scheduler, the view
        /// taken through the front end's port (IUWMoongatePort) - without one the flight runs without a camera.
        /// </summary>
        public UWVictoryOutcome StepVictoryAndAct()
        {
            UWVictoryOutcome found = StepVictory();

            if (found == UWVictoryOutcome.Win)
                PlayEnd();
            else if (found == UWVictoryOutcome.Launch)
                Endgame.Launch(World.LevelWorld, Ports.Moongate, Schedule);

            return found;
        }

        /// <summary>THE EASY MOVE'S STEP (seg034_2F89_334): 64 ticks, four units, halved under Speed. Its gate (the first
        /// game's conversation) stays with the movement's caller.</summary>
        public int StepCreaturesFixed()
        {
            return WalkCreatures(0, true);
        }

        private int WalkCreatures(int ticks, bool fixedStep)
        {
            UWCritterClock clock = CritterClock;

            PlayerHasSpeed = ReadPlayerHasSpeed();

            bool frozen = PlayerState.IsTimeFrozen;
            int units = fixedStep ? clock.AdvanceFixedStep(PlayerHasSpeed, frozen) : clock.Advance(ticks, PlayerHasSpeed, frozen);

            if (units == 0)
                return 0;

            UWLevelActors actors = World.Actors;
            UWMobileWorld? flights = World.Motion != null ? World.Motion.Mobile : null;
            IUWWorld? walkWorld = World.LevelWorld;
            UWLevel? level = walkWorld != null ? walkWorld.Level : null;
            IReadOnlyList<int>? active = level != null ? level.ActiveMobiles : null;

            _walkedCreatures.Clear();
            _walkedFlights.Clear();

            WalkActiveList(active, index => StepMobile(index, actors, flights, clock));

            _creatureWalk.Clear();
            _creatureWalk.AddRange(actors.Active);

            for (int at = 0; at < _creatureWalk.Count; at++)
            {
                UWCreatureActor actor = _creatureWalk[at];

                if (actors.IsInWorld(actor) && !_walkedCreatures.Contains(actor))
                    actor.RunDueUpdates(clock);
            }

            UWSessionMotion? motion = World.Motion;

            if (flights != null && motion != null)
                flights.RunDue(motion.ObjectMotion, clock, motion.FlightStepped, _walkedFlights);

            return units;
        }

        /// <summary>
        /// ProcessMobileObjects' walk over the live active list: step for each entry in the list's order; an entry
        /// taken out in a step has the last one in its place (seg027_2861_A83), which is walked next (the original's p--),
        /// and an entry added in a step stands at the end and is walked in the same walk. Returns the steps made.
        /// </summary>
        public static int WalkActiveList(IReadOnlyList<int>? list, Action<int> step)
        {
            int visits = 0;

            if (list == null || step == null)
                return 0;

            for (int at = 0; at < list.Count && visits < MobileWalkLimit; visits++)
            {
                int index = list[at];

                step(index);

                if (at < list.Count && list[at] == index)
                    at++;
            }

            return visits;
        }

        /// <summary>The mobile at a place of the active list runs its due updates, once a walk: the creature of that index in
        /// the world, else the flight holding that slot. The player's own entry runs nothing here.</summary>
        private void StepMobile(int index, UWLevelActors actors, UWMobileWorld? flights, UWCritterClock clock)
        {
            if (index <= UWLevelActors.PlayerIndex)
                return;

            UWCreatureActor? actor = actors.AtIndex(index);

            if (actor != null && actors.IsInWorld(actor))
            {
                if (_walkedCreatures.Add(actor))
                    actor.RunDueUpdates(clock);

                return;
            }

            UWSessionMotion? motion = World.Motion;

            if (flights == null || motion == null)
                return;

            UWFlight? flight = flights.FlightInSlot(index);

            if (flight != null && _walkedFlights.Add(flight))
                flights.RunDueOne(flight, motion.ObjectMotion, clock, motion.FlightStepped);
        }

        /// <summary>The Speed effect among the player's active spells (class 11; UWMiscSpellRules.SpeedEffectMinor).</summary>
        private bool ReadPlayerHasSpeed()
        {
            UWPlayerVitals? vitals = PlayerState.Vitals;

            if (vitals == null || vitals.Spells.ActiveSpells == null)
                return false;

            foreach (UWActiveSpellEffect spell in vitals.Spells.ActiveSpells)
            {
                if (spell.MajorClass == UWMiscSpellRules.MajorClass && spell.MinorClass == UWMiscSpellRules.SpeedEffectMinor)
                    return true;
            }

            return false;
        }

        /// <summary>The player's death detected: the session player's vitals listened to, a pending death taken.</summary>
        public UWDeathWatch DeathWatch { get; } = new UWDeathWatch();

        /// <summary>
        /// THE DEATH'S DETECTION: listens to the
        /// session player's vitals and takes a pending death where the game's gates are open - in both games no death's
        /// flow running (Flow.IsDying); the first game also waits for the world and for its end to end (Flow.IsEnding), the
        /// second for a conversation (as each game's loop waited). Both games wait while a faded move is asked for or fades:
        /// the original's new_player_pos makes it inside one call, fadeout3d, the move, fadein3d, and no death is
        /// asked for in between, so no death is taken on the old level while the move waits (the second
        /// game's death in the Void). Returns whether the death is due (DeathWatch.DeathDue raised).
        /// </summary>
        public bool StepDeathDetection()
        {
            DeathWatch.Watch(PlayerState.Vitals);

            bool may = !Flow.IsDying && !Travel.IsFading && !(Travel.HasPending && Travel.Pending.Fade);

            may &= Game.Death.MayTakeDeath(Program.ClockHolds.IsTalking, Flow.IsEnding, World.HasWorld && PlayerState.Vitals != null);

            return DeathWatch.Take(may);
        }

        /// <summary>
        /// THE DEATH'S STEP: the detection, and a death due starts the core's flow (UWDeathFlow with the game's rows) with its facts
        /// from the session - the level and its number, the level count and the levels from the session's data, the second
        /// game's record, the vitals - over the session's death seat (UWSessionDeathSeat). WITHOUT A LEVEL THE DEATH WAITS: it is
        /// not taken, as nothing could carry it out. Returns whether a death was taken.
        /// </summary>
        public bool StepDeath()
        {
            DeathWatch.Watch(PlayerState.Vitals);

            if (World.LevelWorld == null)
                return false;

            if (!StepDeathDetection())
                return false;

            DataImport? data = World.Data;
            UWDeathSituation facts = new UWDeathSituation
            {
                Level = World.LevelIndex + 1,
                LevelCount = data != null && data.Session.World.Levels != null ? data.Session.World.Levels.Count : 0,
                CurrentLevel = World.CurrentLevel,
                LevelAt = index => data != null && data.Session.World.Levels != null && index >= 0 && index < data.Session.World.Levels.Count
                    ? data.Session.World.Levels[index] : null,
                FileUw2 = PlayerState.Record.FileUw2,
                Vitals = PlayerState.Vitals
            };

            IUWDeathSeat seat = World.DeathSeat;

            seat.Dying(facts);
            new UWDeathFlow(this, Game, seat, facts).Run();

            return true;
        }

        /// <summary>The frame the flights' touch step last ran in.</summary>
        private int _flightTouchFrame = -1;

        /// <summary>
        /// THE FLIGHTS' TOUCH AT THE LAUNCH: once a frame,
        /// every shown flight still touching the player since its launch lets go when he is out of its reach
        /// (UWMobileWorld.UpdatePlayerTouches). Any flight's picture may call it; the first in the frame runs it. Returns
        /// whether it ran.
        /// </summary>
        public bool StepFlightTouch()
        {
            if (_flightTouchFrame == Frame)
                return false;

            _flightTouchFrame = Frame;

            UWMobileWorld? flights = World.Motion != null ? World.Motion.Mobile : null;

            if (flights != null)
                flights.UpdatePlayerTouches();

            return true;
        }

        /// <summary>The frame the glowing rocks' step last ran in.</summary>
        private int _rockFrame = -1;

        /// <summary>The rocks near the player in the last step and in this one.</summary>
        private HashSet<UWObject> _rocksNear = new HashSet<UWObject>();

        private HashSet<UWObject> _rocksNearBefore = new HashSet<UWObject>();

        private readonly List<UWObject> _rockWalk = new List<UWObject>();

        private readonly List<UWTilePos> _rockTiles = new List<UWTilePos>();

        /// <summary>The feet's world point at the last step (the world's units: east, up, north).</summary>
        private float _rockFeetX;

        private float _rockFeetY;

        private float _rockFeetZ;

        private bool _rockHasFeet;

        /// <summary>The rocks the last step gathered (the E4-7b compare).</summary>
        public List<UWObject> RocksGathered { get; } = new List<UWObject>();

        /// <summary>
        /// THE GLOWING ROCKS GATHERED BY TOUCH: once a
        /// frame, in the first game, every glowing rock lying on the player's tile or a neighbour that the moving player
        /// touches (UWGlowingRockRules.Touches) joins the rock he carries (TryGather) and leaves the world (IUWWorldObjects.Remove).
        /// The player moves when his feet moved since the last step - a rock that was not near him then counts as moved over.
        /// THE PLACE IS THE MOTION CORE'S: the feet's fine point, not the
        /// body drawn between two steps; the rock's height its stored zpos. Any rock may call it; the first in the frame runs
        /// it. Returns whether it ran.
        /// </summary>
        public bool StepRockGather()
        {
            if (_rockFrame == Frame)
                return false;

            _rockFrame = Frame;
            RocksGathered.Clear();

            if (!Game.Facts.Objects.GathersGlowingRocks)
                return true;

            IUWWorld? world = World.LevelWorld;
            UWPlayerMotion? motion = PlayerState.Motion;
            UWInventoryModel? inventory = PlayerState.Inventory;
            UWLevel? level = world != null ? world.Level : null;

            if (world == null || level == null || PlayerState.Vitals == null || motion == null || inventory == null)
                return true;

            float x = (motion.FineX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
            float y = motion.FineZ * UWWorldScale.UnitsPerOriginalUnit;
            float z = (motion.FineY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
            float dx = x - _rockFeetX;
            float dy = y - _rockFeetY;
            float dz = z - _rockFeetZ;
            bool moved = !_rockHasFeet || (dx * dx) + (dy * dy) + (dz * dz)
                > UWGlowingRockRules.MoveThreshold * UWGlowingRockRules.MoveThreshold;

            _rockFeetX = x;
            _rockFeetY = y;
            _rockFeetZ = z;
            _rockHasFeet = true;

            HashSet<UWObject> swap = _rocksNearBefore;

            _rocksNearBefore = _rocksNear;
            _rocksNear = swap;
            _rocksNear.Clear();
            _rockWalk.Clear();
            _rockTiles.Clear();

            for (int tileY = motion.TileY - 1; tileY <= motion.TileY + 1; tileY++)
            {
                for (int tileX = motion.TileX - 1; tileX <= motion.TileX + 1; tileX++)
                {
                    UWTile? tile = tileX >= 0 && tileY >= 0 && tileX < 64 && tileY < 64 ? level.GetTile(tileX, tileY) : null;

                    if (tile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null || !UWGlowingRockRules.IsGatheredByTouch(obj.ID))
                            continue;

                        _rocksNear.Add(obj);
                        _rockWalk.Add(obj);
                        _rockTiles.Add(new UWTilePos(tileX, tileY));
                    }
                }
            }

            UWTileQueries tiles = world.Tiles;
            UWCommonObjectProperties? common = world.Data != null ? world.Data.GameData.CommonObjectProperties : null;
            int bodyHeightZ = UWGlowingRockRules.PlayerBodyHeightZ(common);

            for (int at = 0; at < _rockWalk.Count; at++)
            {
                UWObject rock = _rockWalk[at];

                if (!moved && _rocksNearBefore.Contains(rock))
                    continue;

                if (!UWGlowingRockRules.Touches(tiles, common, rock, _rockTiles[at], x, z, motion.FeetZPos, bodyHeightZ))
                    continue;

                if (!GlowingRockRules.TryGather(rock, level))
                    continue;

                world.Objects.Remove(rock);
                inventory.NotifyChanged();
                _rocksNear.Remove(rock);
                RocksGathered.Add(rock);
            }

            return true;
        }

        /// <summary>The level's animations with frames left, in the order they were put in.</summary>
        public UWAnimationExpiries Expiries { get; } = new UWAnimationExpiries();

        /// <summary>The frame the animation expiry's step last ran in.</summary>
        private int _expiryFrame = -1;

        /// <summary>
        /// THE ANIMATIONS' EXPIRY: once
        /// a frame, every animation on the list whose length the session clock's running ticks have passed ends -
        /// update_animobj's toast_animobj: one that goes leaves the world (IUWWorldObjects.Remove; Expiries.Removed says whether it
        /// was there), one of a class without the remove flag stays on its picture and leaves the level's animation list.
        /// What ended is in Expiries.Ended until the next step, for the pictures. Any expiry may call it; the first in the
        /// frame runs it. Returns whether it ran.
        /// </summary>
        public bool StepAnimationExpiry()
        {
            if (_expiryFrame == Frame)
                return false;

            _expiryFrame = Frame;
            Expiries.RunDue(Clock.RunTicks, World.LevelWorld);

            return true;
        }

        /// <summary>What the last late-trigger step did.</summary>
        public UWLateTriggerReport LastLateTriggers { get; private set; }

        /// <summary>
        /// THE LATE TRIGGERS: at the frame's end, after every step -
        /// the runes the movers met (UWRuneRulesUw2.Touch through the second game's spell host; without one the queue is
        /// emptied), in the second game the plates of the movers' changes of square (UWTrapRulesUw2.MoverMoved, PlayerSetUp)
        /// and the timers on the game clock (TickTimers: none while time is frozen; the player's floor tile and Roaming
        /// Sight's eye the places to be near), then the move triggers creatures and things met (each game's move trigger
        /// with the mover as the one struck). Nothing without the flights' world or before a level's hosts are there.
        /// </summary>
        public void StepLateTriggers()
        {
            UWLateTriggerReport report = default;
            UWMobileWorld? mobile = World.Motion != null ? World.Motion.Mobile : null;

            LastLateTriggers = report;

            if (mobile == null)
                return;

            IUWLateTriggerHost? triggers = World.Traps.LateTriggers;
            IUWWorld? world = World.LevelWorld;
            IUWTrapVariant traps = Game.Traps;

            // The runes.
            if (mobile.PendingRunes > 0 && triggers != null)
            {
                IUWSpellHost? spells = world != null ? triggers.RuneSpells : null;

                report.Runes = mobile.PendingRunes;

                if (spells == null)
                {
                    report.RunesDropped = true;
                    mobile.FireRunes(null);
                }
                else
                {
                    mobile.FireRunes((rune, actor, creature) =>
                    {
                        // The actor's own creature object.
                        UWObject? actorCreature = actor != null && actor.HasOwnData ? actor.Npc : null;

                        if (creature && actorCreature == null)
                            return;

                        RuneRulesUw2.Touch(rune, actorCreature, spells);
                    });
                }
            }

            UWLevel? level = world != null ? world.Level : null;

            // The plates and timers (the second game's; IUWTrapVariant.StepPlatesAndTimers).
            if (triggers != null && world != null && level != null)
                traps.StepPlatesAndTimers(mobile, world, level, triggers, Schedule.Now,
                    PlayerState.Vitals != null && PlayerState.Vitals.Spells.TimeIsFrozen, ref report);

            // The move triggers creatures and things met.
            if (mobile.PendingOtherTriggers > 0 && triggers != null)
            {
                report.Triggers = mobile.PendingOtherTriggers;
                mobile.FireOtherTriggers((trigger, actor, thing) =>
                    traps.FireMoveTrigger(this, trigger, triggers.ByMover(actor, thing)));
            }

            LastLateTriggers = report;
        }

        /// <summary>The player's movement: the stepper, the state before the last step, the held fall damage.</summary>
        public UWSessionMovement Movement { get; }

        /// <summary>
        /// THE MOVEMENT: the motion's switches, the frame's ticks,
        /// the player's values the motion reads, the command the input builds, the steps and their results
        /// (UWSessionMovement.Step). False when nothing ran (no motion, or the second game's blink). The picture writes the
        /// transform after it, and then StepMovementTriggers fires the move triggers the steps met.
        /// </summary>
        public bool StepMovement(in UWMovementSwitches switches, IUWMovementInput? input)
        {
            return Movement.Step(switches, input);
        }

        /// <summary>The player's move triggers the steps met, then the held fall damage (UWSessionMovement.StepTriggers).</summary>
        public void StepMovementTriggers()
        {
            Movement.StepTriggers();
        }

        /// <summary>One command of the easy movement (UWSessionMovement.EasyMove); true when it moved.</summary>
        public bool EasyMove(int command, bool inputBlocked)
        {
            return Movement.EasyMove(command, inputBlocked);
        }

        /// <summary>The ground under the player: swimming, lava, the swim counter, the second game's noise, the
        /// automap and the band.</summary>
        public UWSessionTerrain Terrain { get; }

        /// <summary>
        /// THE TERRAIN RULES: the core's contact decides swimming and
        /// lava, the swim counter follows it into the record, the lava rolls on the world's running time, the second game's
        /// make_noise runs at its twenty calls a second, and the automap and the original's render band read the motion
        /// core's tile, place and heading - UWSessionTerrain.Step. The view stays the picture's.
        /// </summary>
        public void StepTerrain()
        {
            Terrain.Step();
        }

        /// <summary>The player's noise for the creatures (make_noise, after parse_effect in move_physics):
        /// the session player's host on the clock's running frames (UWPlayerHost.TickNoise).</summary>
        public void StepNoise()
        {
            UWPlayerHost? host = PlayerState.Host;

            if (host != null)
                host.TickNoise(Clock);
        }

        /// <summary>An easy-movement step's footstep at once (make_noise with easy, both games, from the movement).</summary>
        public void EasyStepNoise()
        {
            Terrain.NoiseCall(true);
        }

        /// <summary>The vitals' SwimCheckDue on the player tick: the swim check and the drowning (UWSessionTerrain.RunSwimCheck).</summary>
        public void RunSwimCheck()
        {
            Terrain.RunSwimCheck(World.LevelWorld);
        }

        /// <summary>duration_check's Killorn countdown on the session's record (the second game): the step the scene shows
        /// (the shake, the crash).</summary>
        public UWVoidRulesUw2.CountdownEnum StepKillornCountdown(bool timeStopped)
        {
            return PlayerState.Record.FileUw2?.Void.KillornCountdown(timeStopped) ?? UWVoidRulesUw2.CountdownEnum.None;
        }

        /// <summary>duration_check's sleepbits on the session's record, one down (the second game):
        /// true when they reached 0 in the Void - punt_void is due.</summary>
        public bool StepSleepBits()
        {
            UWPlayerRecordUw2? file = PlayerState.Record.FileUw2;

            return file != null && file.Void.TickSleep();
        }

        /// <summary>The Void's count of its game ticks (fractions carried over).</summary>
        private readonly UWVoidRules _void = new UWVoidRules();

        /// <summary>The world's running time at the last Void step, in PIT ticks (UWWorldScheduler.RunTicks).</summary>
        private long _voidLastRunTicks;

        /// <summary>An effect of the Void came, raised after it was shown and before its drain.</summary>
        public event Action<UWVoidRules.Effect>? VoidEffectDue;

        /// <summary>The Void's game ticks the last step ran (0 when it rested).</summary>
        public int VoidTicks { get; private set; }

        /// <summary>
        /// THE ETHEREAL VOID'S EFFECTS: the first game's level 9 runs
        /// the Void's game ticks on the world's running time at the rule set's vitals.void.ticksPerSecond; each tick's roll
        /// (UWVoidRules.Tick, on the session player's hit points) shows the flash and the quake, throws the compass off
        /// (IUWVoidPort), and then takes the drain through the damage pipeline (UWDamageRequest.VoidDrain). The count starts
        /// afresh off level 9 and while the view is off; a frame without running time leaves it. In the Void the compass stands
        /// still. Returns whether the player is in the Void.
        /// </summary>
        public bool StepVoid()
        {
            bool inVoid = RunVoid();

            if (Game.Facts.Player.HasVoidDrain)
                Ports.Void?.FreezeCompass(inVoid);

            return inVoid;
        }

        private bool RunVoid()
        {
            long now = Schedule.RunTicks;

            // A new game or a loaded one starts its clock again: no time has passed.
            int pitTicks = now >= _voidLastRunTicks ? (int)Math.Min(int.MaxValue, now - _voidLastRunTicks) : 0;

            _voidLastRunTicks = now;
            VoidTicks = 0;

            if (!Game.Facts.Player.HasVoidDrain)
                return false;

            bool inVoid = World.LevelIndex == Rules.Levels.Void;
            bool shown = Ports.Void == null || Ports.Void.IsViewShown;

            if (!inVoid || pitTicks <= 0 || !shown)
            {
                if (!inVoid || !shown)
                    _void.Reset();

                return inVoid;
            }

            VoidTicks = _void.Advance(pitTicks, Rules.Vitals.Void.TicksPerSecond);

            for (int tick = 0; tick < VoidTicks; tick++)
            {
                UWPlayerVitals? vitals = PlayerState.Vitals;

                if (!UWVoidRules.Tick(Random, vitals != null ? vitals.CurrentHP : 0, out UWVoidRules.Effect effect))
                    continue;

                Presentation.FlashWindow(UWVoidRules.FlashColour, UWVoidRules.FlashSeconds);

                if (effect.QuakeTicks > 0)
                    Presentation.ShakeScreen(effect.QuakeTicks);

                Ports.Void?.ShowCompassStep(effect.CompassStep);
                VoidEffectDue?.Invoke(effect);

                if (vitals != null && effect.Drain > 0)
                    DamagePipeline.Apply(vitals, UWDamageRequest.VoidDrain(effect.Drain));
            }

            return inVoid;
        }
    }
}
