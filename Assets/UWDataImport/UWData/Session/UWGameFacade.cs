#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME WITHOUT AN ENGINE: one object a front end drives - a game started from a save folder, a frame run with its
    /// real time and the movement's input, the lines said as events - over the session alone. The run without Unity
    /// (Tools/UWTraceRun) plays the session trace's script through it; a second front end would start here.
    ///
    /// WHAT A FRAME IS: what Unity's three slots do, in their order - the clock's feed (UWSessionClockFeed: BeginFrame with
    /// the holds and the talking, the program's timer), the movement's switches and input (UWPlayerMovement's part before
    /// its step: the original motion of 16 ticks the trace runs), the attack's input (none: a script writes
    /// UWRunScript.Attack), the tick and its late part (UWGameTickDriver) with no pictures joined.
    ///
    /// WITHOUT A SCENE: the world's, the traps' and the night's lines go to this facade (IUWPresentationPort), the attack
    /// takes the session's strike host; a cutscene asked is the session's sequence and lasts until someone ends it
    /// (UWSessionSequence.End).
    /// </summary>
    public sealed class UWGameFacade
    {
        /// <summary>The original motion's frame length the trace runs (UWUserSettings.OriginalFrameTicks there).</summary>
        public const int OriginalFrameTicks = 16;

        /// <summary>The precision mode's core step (UWPlayerMovement's _coreStepTicks).</summary>
        private const int SmoothStepTicks = 4;

        private readonly LineList _lines;

        private UWGameFacade(DataImport data)
        {
            Data = data;
            Session = data.Session;
            _lines = new LineList(this);
        }

        /// <summary>The game's data and the save it was started from.</summary>
        public DataImport Data { get; }

        /// <summary>The game's session, begun.</summary>
        public UWGameSession Session { get; }

        /// <summary>A line said: the message scroll's, the second game's scrolls, the night's - one list.</summary>
        public event Action<string>? LineSaid;

        /// <summary>
        /// A game started from a save folder (its LEV.ARK and PLAYER.DAT): the data read, the session begun with the
        /// seed given (null: the clock's), the rules of the original with its bugs fixed (the game window's defaults, no
        /// rules file), the level the save names built at the saved spot (UWSessionStart), the first game's restore line
        /// said (to lineSaid, which keeps listening: LineSaid). Null with error when the data or the save cannot be read.
        /// program: the program run the game is played in (the combat log's switch, the menus' time before); null: one of its own.
        /// </summary>
        public static UWGameFacade? Start(string dataPath, string saveFolder, IUWGameProfile game, int? seed, Action<string> lineSaid,
            out string? error, UWProgramRun? program = null)
        {
            if (string.IsNullOrEmpty(saveFolder) || !File.Exists(Path.Combine(saveFolder, "LEV.ARK")))
            {
                error = "no LEV.ARK in " + saveFolder;
                return null;
            }

            return Begin(dataPath, saveFolder, null, game, seed, lineSaid, out error, program);
        }

        /// <summary>
        /// A new game: the untouched world with the character create makes on its data (UWCharacterGeneration on the session),
        /// begun where a new character begins; else as Start.
        /// </summary>
        public static UWGameFacade? StartNew(string dataPath, IUWGameProfile game, Func<DataImport, UWNewCharacter> create, int? seed,
            Action<string> lineSaid, out string? error, UWProgramRun? program = null)
        {
            return Begin(dataPath, null, create, game, seed, lineSaid, out error, program);
        }

        private static UWGameFacade? Begin(string dataPath, string? saveFolder, Func<DataImport, UWNewCharacter>? create, IUWGameProfile game,
            int? seed, Action<string> lineSaid, out string? error, UWProgramRun? program)
        {
            error = null;
            program ??= new UWProgramRun();
            program.Script.Seed = seed;

            DataImport data;

            try
            {
                data = new DataImport(dataPath, saveFolder, null, game, null, program);
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return null;
            }

            UWGameFacade facade = new UWGameFacade(data);
            UWGameSession session = facade.Session;

            if (lineSaid != null)
                facade.LineSaid += lineSaid;

            session.Program.ClockHolds.ReleaseAll();
            session.ApplyRulesFile(null);

            if (create != null)
                session.Start.NewCharacter(create(data));

            session.Ports.Presentation = facade._lines;

            bool started = game.Save.Start(session, data);

            if (!started || !session.World.IsLevelBuilt)
            {
                error = "the save's game did not start";
                return null;
            }

            if (session.World.IsSavegame)
                facade.Say(session.Game.Facts.Save.RestoredLine(session.Texts));

            return facade;
        }

        /// <summary>
        /// One frame of seconds real time: the clock's feed, the movement's switches (the original motion) and input
        /// (input; null stands still), the tick and its late part. The attack reads a script's frame or nothing.
        /// </summary>
        public void Frame(float seconds, IUWMovementInput input)
        {
            UWGameSession session = Session;

            session.BeginFrame(new UWFrameInput(seconds, session.Program.ClockHolds.IsHeld, session.Program.ClockHolds.IsTalking));
            session.Program.TimerTicks += session.Clock.FrameRawTicks;

            session.Movement.Switches = new UWMovementSwitches
            {
                Smooth = false,
                Modern = false,
                SmoothStepTicks = SmoothStepTicks,
                OriginalFrameTicks = OriginalFrameTicks,
                ModernRampTicks = ModernRampTicks,
                SmoothRampTicks = SmoothRampTicks,
                InputBlocked = false
            };
            session.Movement.Input = input ?? _still;

            session.Attack.TakeNoInput();

            session.Tick();
            session.LateTick();
        }

        /// <summary>The game is left: the session ends, its holds go.</summary>
        public void End()
        {
            Session.Program.EndGame();
            Session.Ports.Presentation = null;
        }

        /// <summary>A line into the list as the message scroll takes it (UWMessageLog.AddMessage): an empty one is dropped.</summary>
        public void Say(string line)
        {
            if (!string.IsNullOrEmpty(line))
                LineSaid?.Invoke(line);
        }

        /// <summary>The settings' defaults of the two ramps (UWUserData: Modern at once, Smooth 8 ticks); the original motion
        /// reads neither.</summary>
        private const int ModernRampTicks = 0;

        private const int SmoothRampTicks = 8;

        private readonly StillInput _still = new StillInput();

        /// <summary>No movement: no key, no walk, no turn, no jump (the devices with nothing pressed).</summary>
        private sealed class StillInput : IUWMovementInput
        {
            public bool ReadEasyMovement()
            {
                return false;
            }

            public void BuildCommand(UWPlayerMotion motion, bool easyHeld, UWMotionStepper stepper)
            {
                if (!easyHeld)
                    motion.TurnInput = 0;
            }

            public void EndWalk()
            {
            }
        }

        /// <summary>
        /// THE PORT WITHOUT A SCENE (IUWPresentationPort): it says its lines to the facade as the message scroll takes them (a
        /// general message by its text, an empty one dropped), shows messages (the rules that only talk act), and draws, shakes
        /// and sounds nothing. With it the window's flash and the night's black run
        /// on the session's black: their time holds the game as in a scene.
        /// </summary>
        private sealed class LineList : IUWPresentationPort
        {
            private readonly UWGameFacade _facade;

            public LineList(UWGameFacade facade)
            {
                _facade = facade;
            }

            public bool ShowsMessages => true;

            public void AddMessage(string message)
            {
                _facade.Say(message);
            }

            public void AddGeneralMessage(int index)
            {
                string message = GetGeneralMessage(index);

                if (!string.IsNullOrWhiteSpace(message))
                    _facade.Say(message);
            }

            public string GetGeneralMessage(int index)
            {
                return _facade.Session.Texts.General(index);
            }

            public void PlaySoundAtPlayer(int effect, int volume = 0)
            {
            }

            public void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0)
            {
            }

            public void ShakeScreen(int duration)
            {
            }

            public void ChangeMusicTheme(int theme)
            {
            }

            public void StartMusicTheme(int theme)
            {
            }

            public void PlayFightMusic(UWFightChange change)
            {
            }

            public void ClearMessages()
            {
            }
        }
    }
}
