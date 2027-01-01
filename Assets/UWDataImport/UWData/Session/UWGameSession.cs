#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE RUNNING GAME: everything that belongs to the game being played rather than to the installation - quest flags,
    /// game variables, the story flags of PLAYER.DAT, the level the carried objects live in, the creatures' clock and
    /// kin alarm, the quirks the original keeps for a whole run (the lava flag, the cast pause), the light colours worked
    /// out so far and the diagnostics (trap log, writer warnings), the one random generator every rule draws from
    /// (UWSessionRandom) and the rule set (UWRules, with the player's rules.json applied at the start).
    ///
    /// A new game gets a new session, so nothing of the previous one can survive by construction, and two sessions share
    /// nothing (the self-check proves it).
    ///
    /// The rule classes that read the game's state are instances of the session (UWGameSession.Services). THE CORE KNOWS
    /// NO CURRENT SESSION: whoever runs a game holds its session and hands it on - the engine's host (UWRunningGame),
    /// UWGameFacade, a check. The self-check keeps it that way (CurrentSession).
    /// </summary>
    public sealed partial class UWGameSession : ICritterServices
    {
        /// <summary>A session on the data of a game, its generator seeded from the clock, as a game's is, or with a test
        /// run's seed (UWRunScript.Seed).</summary>
        public UWGameSession(UWGameData data, UWProgramRun? program = null)
            : this(data, program?.Script.Seed ?? UWSessionRandom.ClockSeed(), program)
        {
        }

        /// <summary>A session on the data of a game with a given seed - a test or a replay. Its game is the data's
        /// profile; the data must be there (a session without data names its game, below).</summary>
        public UWGameSession(UWGameData data, int seed, UWProgramRun? program = null)
            : this(data ?? throw new System.ArgumentNullException(nameof(data), "a session without data names its game"),
                data.Profile, seed, program)
        {
        }

        /// <summary>A session without data of the game game, seeded from the clock.</summary>
        public UWGameSession(IUWGameProfile game, UWProgramRun? program = null)
            : this(game, program?.Script.Seed ?? UWSessionRandom.ClockSeed(), program)
        {
        }

        /// <summary>
        /// A session without data of the game game with a given seed - a tool or a self-check group that needs no data.
        /// Its game is named.
        /// </summary>
        public UWGameSession(IUWGameProfile game, int seed, UWProgramRun? program = null)
            : this(null, game ?? throw new System.ArgumentNullException(nameof(game), "name the session's game"), seed, program)
        {
        }

        private UWGameSession(UWGameData? data, IUWGameProfile game, int seed, UWProgramRun? program)
        {
            Program = program ?? new UWProgramRun();
            Data = data;
            Game = game;
            CombatLog = new UWCombatLog(this);
            QuestLog = new UWQuestLog(this);
            PlayerState = new UWSessionPlayer(this);
            Terrain = new UWSessionTerrain(this);
            Movement = new UWSessionMovement(this);
            Travel = new UWLevelTravel(this);
            World = new UWSessionWorld(this);
            Attack = new UWSessionAttack(this);
            Hand = new UWSessionHand(this);
            Use = new UWSessionUse(this);
            Casting = new UWSessionCasting(this);
            Prompt = new UWSessionPrompt(this);
            Command = new UWSessionCommand(this);
            Look = new UWSessionLook(this);
            Talk = new UWSessionTalk(this);
            PlayerState.UseWorld(World);
            PlayerState.UseGameData(data);
            Random = new UWSessionRandom(seed);
            Schedule = new UWWorldScheduler(Clock);
            Quests = new UWSessionNumbers(UWSessionNumbers.NoMask, FirstGameRecord, UWPlayerRecordUw1.QuestCount,
                (record, quest) => record.GetQuest(quest), (record, quest, value) => record.SetQuest(quest, value));
            Variables = new UWSessionNumbers(UWPlayerRecordUw1.VariableMask, FirstGameRecord, UWPlayerRecordUw1.VariableCount,
                (record, variable) => record.GetVariable(variable), (record, variable, value) => record.SetVariable(variable, value));
            Story = new UWStoryFlags(FirstGameRecord);
            PresentationRandom = new UWSessionRandom(seed ^ PresentationSeedMask);

            // The game's original rule set: the first game's numbers, with the second game's motion for the second game;
            // Docs/UW2-PLAN.md lists the domains held to the second game's (UWGameProfileUw2.CreateOriginalRules).
            Rules = UWRules.CreateOriginal(Game);
        }

        /// <summary>
        /// THE PROGRAM RUN this game is played in, which outlives it (UWProgramRun): handed over by whoever makes the session,
        /// and by a load from the session it replaces. Without one the session has a run of its own - a tool or a check.
        /// </summary>
        public UWProgramRun Program { get; }

        /// <summary>The installation this game runs on; null in a session without data.</summary>
        public UWGameData? Data { get; }

        /// <summary>The game's own texts (UWGameData.Texts); without data every lookup gives its fallback.</summary>
        public UWGameTexts Texts => Data != null ? Data.Texts : UWGameTexts.None;

        /// <summary>The game being played (Docs/UW2-PLAN.md section 4.1): its data's profile, or the game a session without
        /// data was made for.</summary>
        public IUWGameProfile Game { get; }

        /// <summary>The one generator of this game (rules, loot, checks: every roll).</summary>
        public UWSessionRandom Random { get; }

        /// <summary>
        /// THE DRAWING'S OWN GENERATOR (what only changes a picture): the weapon's jitter, the swim view's Original
        /// roll, the second blood splat, the talisman flames. They run on real-time timers, so they must not draw from the
        /// rules' generator, or the rolls behind a hit would depend on the frame rate. Seeded from the session's seed, so a
        /// test with a fixed seed repeats its pictures too. No rule ever draws from it.
        /// </summary>
        public UWSessionRandom PresentationRandom { get; }

        /// <summary>The presentation generator's seed is the session's with these bits flipped, so the two sequences differ.</summary>
        private const int PresentationSeedMask = 0x5A5A;

        /// <summary>The rule set of this game: the original's numbers unless the host applied a rules.json at the session's
        /// start (ApplyRulesFile).</summary>
        public UWRules Rules { get; private set; }

        /// <summary>THE COMBAT LOG of this game: empty in a new session, a load puts the save's history in
        /// (UWCombatLog.ReplaceWith). It records only with the option on (UWCombatLog.IsOn).</summary>
        public UWCombatLog CombatLog { get; }

        /// <summary>What the last ApplyRulesFile found; null before one (the original's rules).</summary>
        public UWRulesReport? RulesReport { get; private set; }

        /// <summary>Puts a rule set in place of this session's - for a test or a host that builds the set
        /// itself.</summary>
        public void UseRules(UWRules rules)
        {
            Rules = rules;
        }

        /// <summary>
        /// The player's rule set for this game: the original's, with the keys of the file at path
        /// applied (UWRulesJson.ApplyFile). No file leaves the original's; a malformed one leaves them
        /// too and says why in the report. Starts from the original's every time, so a key taken out of
        /// the file goes back to its default with the next session.
        /// </summary>
        public UWRulesReport ApplyRulesFile(string? path, bool fixOriginalBugs = true, bool removeExploits = false)
        {
            UWRules rules = UWRules.CreateOriginal(Game);

            // The game window's options, before the file, whose keys still decide a single switch.
            rules.Deviations.SetOriginalBugFixes(fixOriginalBugs);
            rules.Deviations.SetExploitFixes(removeExploits);

            RulesReport = UWRulesJson.ApplyFile(rules, path);
            Rules = rules;

            return RulesReport;
        }

        /// <summary>The world of this game: levels, LEV.ARK, map notes, the level the player is on.</summary>
        public UWSessionWorld World { get; }

        /// <summary>What the front end answers and shows for this session.</summary>
        public UWSessionPorts Ports { get; } = new UWSessionPorts();

        /// <summary>What this session's rules show and play, through the front end's port.</summary>
        public UWSessionPresentation Presentation => _presentation ?? (_presentation = new UWSessionPresentation(this));

        private UWSessionPresentation? _presentation;

        /// <summary>THE PLAYER'S ATTACK: player_attack over the input the front end writes before the tick, the session
        /// player's hand and the session's world; what is the front end's comes through its port.</summary>
        public UWSessionAttack Attack { get; }

        /// <summary>The player's hand in the world: taking a thing and putting the pointer's thing down or throwing it, one
        /// path for both games.</summary>
        public UWSessionHand Hand { get; }

        /// <summary>The player's use of a thing in the world: player_3duse and UseObj's dispatch, one path for both
        /// games.</summary>
        public UWSessionUse Use { get; }

        /// <summary>The player's one way to cast, both games: the runes, a thing's spell, the track.</summary>
        public UWSessionCasting Casting { get; }

        /// <summary>The yes or no question with the game's stand.</summary>
        public UWSessionPrompt Prompt { get; }

        /// <summary>The lit icon of the command bar, the fight the drawn weapon.</summary>
        public UWSessionCommand Command { get; }

        /// <summary>The look in the world and in the pack.</summary>
        public UWSessionLook Look { get; }

        /// <summary>TalkTo, both games.</summary>
        public UWSessionTalk Talk { get; }

        /// <summary>The gargoyle's eyes above the view, both games'.</summary>
        public UWGargoyleEyes Eyes { get; } = new UWGargoyleEyes();

        /// <summary>The view's black: the move's blink, the night's black, the colour flash. Stepped at its stage of the tick
        /// (UWTickStage.Black).</summary>
        public UWSessionBlack Black => _black ?? (_black = new UWSessionBlack(this));

        private UWSessionBlack? _black;

        /// <summary>The real seconds of the frame begun last (BeginFrame): what the view's black counts.</summary>
        public double FrameRealSeconds { get; private set; }

        /// <summary>The player as the game runs him: the vitals, the inventory, the motion core and the light.</summary>
        public UWSessionPlayer PlayerState { get; }

        /// <summary>The memory of the conversations (BGLOBALS.DAT) - the former
        /// UWGameSession.ConversationMemory.</summary>
        public UWConversationGlobals? ConversationMemory { get; internal set; }

        /// <summary>The quest flags - the first game's in its record (FirstGameRecord).</summary>
        public UWSessionNumbers Quests { get; }

        /// <summary>The game variables, six bits each - the first game's in its record.</summary>
        public UWSessionNumbers Variables { get; }

        /// <summary>The story flags of PLAYER.DAT's flag bytes - the first game's in its record.</summary>
        public UWStoryFlags Story { get; }

        /// <summary>
        /// THE FIRST GAME'S RECORD: the session's PLAYER.DAT record while
        /// it holds the first game's (UWPlayerStore.FileUw1), else null. The quest flags, the variables and the story's flags
        /// read and write it (UWPlayerRecordUw1), as the second game's rules read and write its record; before a player and
        /// for the second game they keep their numbers themselves.
        /// </summary>
        private UWPlayerRecordUw1? FirstGameRecord() => PlayerState.Record.FileUw1;

        /// <summary>The 16-slot clock of the level's creatures - one per level, see
        /// ResetCritterServices.</summary>
        public UWCritterClock CritterClock { get; private set; } = new UWCritterClock();

        /// <summary>The kin alarm of the level (UWCritterBrain.OnDamaged writes it).</summary>
        public UWCritterAlarm CritterAlarm { get; private set; } = new UWCritterAlarm();

        /// <summary>The sixteen stored creature paths of the level (UWCritterPathSlots) - cleared with every level build,
        /// as init_level_creature_stuff does.</summary>
        public UWCritterPathSlots CritterPaths { get; } = new UWCritterPathSlots();

        /// <summary>What the world does later - after clock units, after a conversation, per frame
        /// of a sequence, per player tick. Per session and not per
        /// level, so a level change does not drop it (the void launch ends with one) and a new game
        /// does.</summary>
        public UWWorldScheduler Schedule { get; }

        /// <summary>The session's clock: the frame's real time enters here once, as the
        /// frame begins, in whole PIT ticks; the scheduler's counts are its. A new or loaded game starts at 0.</summary>
        public UWSessionClock Clock { get; } = new UWSessionClock();

        /// <summary>
        /// THE FRAME BEGINS: the frame's input enters the session once, before any rule;
        /// the clock makes its ticks of the real time and decides the frame's game time from the two gates
        /// (UWSessionClock.BeginFrame). The first stage of the game tick; the engine's feed calls it.
        /// </summary>
        public void BeginFrame(UWFrameInput input)
        {
            Frame++;
            FrameRealSeconds = input.RealSeconds;
            // A question answered in an earlier frame lets the game go, its buttons up.
            Prompt.FrameBegins(input.ButtonsHeld);
            Clock.BeginFrame(input.RealSeconds, input.IsHeld, input.IsTalking);

            // The screen shake's rounds on the frame's game time.
            PlayerState.Shake.Advance(Clock.FrameTicks);
        }

        /// <summary>The frames begun in this session (BeginFrame): a step that its callers may ask more than once a frame
        /// runs once in it.</summary>
        public int Frame { get; private set; }

        /// <summary>The player's move to another place: the request and the move that waits. A new or loaded game starts
        /// with none.</summary>
        public UWLevelTravel Travel { get; }

        /// <summary>The launch into the void (its running state).</summary>
        public UWEndgameSequence Endgame { get; } = new UWEndgameSequence();

        /// <summary>Whether a death's flow or the won game's end runs. A new or
        /// loaded game starts with neither.</summary>
        public UWSessionFlow Flow { get; } = new UWSessionFlow();

        /// <summary>What the original keeps for a whole run and we keep for a session.</summary>
        public UWSessionQuirks Quirks { get; } = new UWSessionQuirks();

        /// <summary>What the character has learned of the mantras and the hidden spells (UWKnowledge): ours, kept in the save's
        /// UWR.json (UWHelpNotes loads it into the session made for the save). A new session knows nothing.</summary>
        public UWKnowledge Knowledge { get; set; } = new UWKnowledge();

        /// <summary>The quest log and everything it keeps: ours, in the save's UWR.json as the knowledge is.</summary>
        public UWQuestLog QuestLog { get; }

        /// <summary>A line of the game was shown - said by who, or read (null): string number index of block block, our
        /// numbering. Kept for the quest log; in the first game it can teach a mantra or a spell (UWKnowledgeSources, whose
        /// numbers are that game's).</summary>
        public void SawLine(int block, int index, string? who)
        {
            QuestLog.SeenLines.Saw(block, index, World.LevelIndex + 1, who);

            if (!Game.Facts.Help.ShowsTeachers)
                Knowledge.SawString(block, index, who);
        }

        /// <summary>The second game's sleeper's feet (zpos) when the dream took him to the Void, -1 for none: ours, kept in the
        /// save's UWR.json as the knowledge is (UWVoidRulesUw2.WakesAtSleepHeightApplied); go_void sets it, punt_void takes it.
        /// A static of UWVoidRulesUw2.</summary>
        public int SleeperFeetZPos { get; set; } = -1;

        /// <summary>Records for the debug overlay and the save writer's report.</summary>
        public UWSessionDiagnostics Diagnostics { get; } = new UWSessionDiagnostics();

        /// <summary>The light colours worked out from the object images so far (UWObjectLightColour).
        /// Kept with the session so a new game starts with an empty cache, as phase 1 decided.</summary>
        public UWObjectLightColour.Cache LightColours { get; } = new UWObjectLightColour.Cache();

        /// <summary>A fresh clock and alarm for a newly built level, as init_level_creature_stuff
        /// clears crithit and typehit on entering one. Loading a save then brings the save's alarm
        /// back (UWCritterAlarm.RestoreFrom).</summary>
        public void ResetCritterServices()
        {
            CritterClock = new UWCritterClock();
            CritterAlarm = new UWCritterAlarm();
            CritterPaths.Clear();
        }

        // The creature minds' services (ICritterServices): the brain
        // draws, reads the clock, writes the alarm and stores its path through these, read anew at
        // every call, so a level build's fresh clock and alarm (ResetCritterServices) reach it. Their
        // rule set is the public Rules.

        IUWRandom ICritterServices.Random => Random;

        long ICritterServices.Clock => CritterClock.Clock;

        UWCritterAlarm ICritterServices.Alarm => CritterAlarm;

        UWCritterPathSlots ICritterServices.PathSlots => CritterPaths;
    }

    /// <summary>
    /// The original's run-long quirks and the deviation switches the host pushes, kept per session.
    /// </summary>
    public sealed class UWSessionQuirks
    {
        /// <summary>
        /// THE LAVA-PROOF QUIRK, one flag per handler block of the motion (UWCreatureMotion.Kind; NPCInitialProcessing
        /// 52618-52636; Exhumed critter_ai, AI.C): for a lava-proof creature the SELECTED static handler block loses the lava flag from its
        /// callback mask and its path cost mask and gains it in its ignore mask for the creature's
        /// own step; after the step the original SETS the flag in both masks and clears it from
        /// the ignore mask, rather than restoring the old values. The land block held the flag in
        /// both masks from the start, so it ends as it began: land creatures keep stopping at lava
        /// edges. The flier block (callback 0x700, cost 0) and the swimmer block (cost 0) did not:
        /// once a lava-proof flier (Tyball, 0x7B) has been updated, its block keeps the flag for
        /// the rest of the session - every flier's path then counts lava as costly terrain (the
        /// flier callback ignores the flag). No lava-proof swimmer stands in UW1. The quirk is kept
        /// for the session as in the original (a new game or a loaded one starts with a new session
        /// and so with the blocks as at program start); the self-check resets it. A QUIRK SWITCH (quirks.lavaProofSpreadsToKind, LavaProofSpreadsToKind): off,
        /// the blocks keep nothing.
        /// </summary>
        public readonly bool[] LavaFlagKept = new bool[UWCreatureMotion.KindCount];

        /// <summary>The handler blocks as at program start.</summary>
        public void ResetHandlers()
        {
            for (int at = 0; at < LavaFlagKept.Length; at++)
                LavaFlagKept[at] = false;
        }

        /// <summary>The game time of the last cast that set the pause, in PIT ticks, and the pause it
        /// set (UWSpellCasting; try_cast's lstime and spell_delay, both zero at the start as in the
        /// original).</summary>
        public long LastCastTicks;

        public int CastDelayTicks;

        /// <summary>nextSpellTime: the cast clock (UWThingSpellWait.Clock) before which the player casts nothing more from
        /// a thing; 0 at the start, as reset_times sets it on entering the game (uw1 game/UWEDIT.C:375, uw2 :359).</summary>
        public long NextThingSpellTicks;

        /// <summary>npp_func = set_me_inarena: the next arrival puts the player in the pits (UWArenaRulesUw2.InArenaOnArrival).</summary>
        public bool ArenaOnArrival;

        /// <summary>running_away: the player ran from a fight (UWArenaRulesUw2.RunningAway).</summary>
        public bool RunningAway;

        /// <summary>The castle plot stages courtyard_hacking has handled (its static "dried"), a bit each (UWTrapRulesUw2).</summary>
        public int CourtyardDried;

        /// <summary>The last night's comfort, sleepfactor (UWSleepRules.LastComfort).</summary>
        public int LastComfort;

        /// <summary>Why the last night's ambush came or did not (UWSleepRules.TryAmbush): every creature around the
        /// sleeper with what stopped it. For the log, one line a night; null before the first night.</summary>
        public string? LastAmbushReport;

        /// <summary>using_altaras_dagger (uw2 combat/COMBAT.C:625): set while the player's strike with the jewelled dagger
        /// lands, null otherwise; calling it breaks the dagger (UWSpecialDeathsUw2, the Listener's death_check).
        /// UWPlayerStrikeRules sets it around the blow.</summary>
        public System.Action? AltarasDaggerStrike;
    }

    /// <summary>
    /// THE WAIT BETWEEN TWO SPELLS FROM THINGS - a wand, a potion, a scroll, anything that casts when used (checkSpell with
    /// how set: uw1 obj/USEITEMS.C:1059-1063, uw2 obj/OBJUSE.C:362-367): nextSpellTime = game_clock + 0x2FD, about three
    /// seconds. Both games, on the session's clock.
    ///
    /// THE CLOCK is the original's game_clock: the scheduler's (UWWorldScheduler.Now - it stands in menus, the
    /// conversation, the options, as the original's does, and counts 0x40 for every easy step). The session owns the
    /// state, so a new or loaded game starts without a wait, as reset_times has it. Not saved, as the original keeps it
    /// in memory only.
    /// </summary>
    public sealed class UWThingSpellWait
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ThingSpellWait).</summary>
        public UWThingSpellWait(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>nextSpellTime's step: 0x2FD game clock ticks.</summary>
        public const int Wait = 0x2FD;

        private UWSessionQuirks Quirks => _session.Quirks;

        /// <summary>The original's game_clock as far as this wait reads it, in PIT ticks.</summary>
        public long Clock => _session.Schedule.Now;

        /// <summary>The last spell from a thing was too recent (player->game_clock &lt; nextSpellTime).</summary>
        public bool IsWaiting => IsWaitingAt(Clock);

        public bool IsWaitingAt(long clock) => clock < Quirks.NextThingSpellTicks;

        /// <summary>A spell from a thing was cast: the next waits Wait ticks.</summary>
        public void Start() => StartAt(Clock);

        public void StartAt(long clock)
        {
            Quirks.NextThingSpellTicks = clock + Wait;
        }

        /// <summary>nextSpellTime = 0 (the second game's UseFood around its cast).</summary>
        public void Clear()
        {
            Quirks.NextThingSpellTicks = 0;
        }
    }

    /// <summary>
    /// What the session records for the developer: the traps that fired last (the overlay) and the
    /// level writer's warnings.
    /// </summary>
    public sealed class UWSessionDiagnostics
    {
        /// <summary>The most recent fired traps, oldest first (UWTrapLog).</summary>
        public readonly List<UWTrapLog.Entry> TrapLog = new List<UWTrapLog.Entry>();

        /// <summary>The lines of chains on a test mark's square, oldest first (UWTrapLog, UWTestMarks).</summary>
        public readonly List<UWTrapLog.Entry> MarkedTrapLog = new List<UWTrapLog.Entry>();

        /// <summary>The trap kind's extra note for the line being recorded (UWTrapLog.Detail): a
        /// side channel cleared before every trap and read when the line is written.</summary>
        public string? TrapDetail;

        /// <summary>What the level writer could not write as asked (UWLevelWriter).</summary>
        public readonly List<string> WriterWarnings = new List<string>();

        /// <summary>The trap chain being run, for the trap log's lines (UWTrapLog.BeginChain), and how deep its calls
        /// nest.</summary>
        internal UWTrapLog.Chain TrapChain { get; set; }

        internal int TrapChainDepth { get; set; }

        /// <summary>How often a schedule row's closing doors ran (UWScheduleRulesUw2) - for the smoke's 'door arrival': since
        /// the schedules catch up before the arrival's search, as the original's ChangeLevel, a due row can shut the door
        /// do_level_hacks has just opened on the asked square (DoClosingDoors(0) spares no door), and the player then
        /// stands beside it.</summary>
        public int ClosingDoorsRuns;
    }
}
