#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A TEST RUN SETS IN THE GAME, in one place (UWProgramRun.Script): the smoke run, the session trace, the trace without
    /// the engine. Nothing of it is set in play, and the game only reads it. What a run puts in place of the mouse, the keys and
    /// the gamepad is the engine's side of it (UWInputScript).
    /// </summary>
    public sealed class UWRunScript
    {
        /// <summary>The seed every new session takes in place of the clock's, and the maps' colour steps with it: the same run
        /// twice. Null for the clock.</summary>
        public int? Seed;

        /// <summary>The real time every frame counts, in seconds; 0 for the frame's own.</summary>
        public float FrameSeconds;

        /// <summary>
        /// The run's own clock in seconds, set frame by frame; null for the real time. Two things go by it. THE MESSAGES: when a
        /// line was written and how far it has faded, so the pictures catch the box at the same stage of the fade in every run.
        /// THE MUSIC'S PIECES: a piece counts as playing for as long as it plays on the device, run through to its end, from its
        /// start on this clock, unless the game stops or changes it before. The sound thread ends a piece in real time, and the
        /// run's frames go at their own rate: the director's next theme, which also takes a roll of the game's generator, would
        /// come a second apart from run to run. (A piece that never ends would not do: the first game's director holds some
        /// themes while they play, and the death's theme would never come; nor a fixed length: its roll would move every line
        /// after it.)
        /// </summary>
        public float? Seconds;

        /// <summary>The attack's frame in place of the devices: while set, both games read it, every frame the same until the run
        /// changes or clears it.</summary>
        public UWAttackFrameInput? Attack;

        /// <summary>The combat log records whatever the settings say.</summary>
        public bool KeepsCombatLog;

        /// <summary>The combat log's window shows its title bar wherever the pointer is.</summary>
        public bool ShowsCombatLogTitle;

        /// <summary>The minimap's tiles are built every frame, so a picture shows the map of its frame: the minimap's own half
        /// second goes by real time, and two runs' maps would differ by when it fell.</summary>
        public bool BuildsMinimapEveryFrame;

        /// <summary>graphics.json is neither read nor written: the graphics are what a first start without a file gets, the
        /// palette mode. The pictures would otherwise follow the mode the player chose last. To be set before the scene's start
        /// reads the file.</summary>
        public bool IgnoresGraphicsFile;

        /// <summary>The folder of SAVE1 to SAVE4 in place of the player's, so nothing goes into their slots.</summary>
        public string? SavegameRoot;
    }
}
