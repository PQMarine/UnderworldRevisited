#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE PLAYER'S CHOICES that change a rule: the ice grip, the lizard words, the skill raises, the creature pass.
    /// They are the program's, not one game's (UWProgramRun.Choices); the player's settings answer it (UWUserSettings). Without a port every choice reads Off (UWProgramRun.IceGrip
    /// and the others).
    /// </summary>
    public interface IUWChoicesPort
    {
        /// <summary>The ice grip (UWIceGrip).</summary>
        UWIceGripEnum IceGrip { get; }

        /// <summary>The lizardmen's words (UWLizardWords).</summary>
        UWLizardWordsEnum LizardWords { get; }

        /// <summary>The skill raises' pick (UWSkillRaise).</summary>
        UWSkillRaiseEnum SkillRaises { get; }

        /// <summary>Walking through peaceful people in a game (UWCreaturePass; a switch per game).</summary>
        bool PassesPeaceful(UWGame game);
    }

    /// <summary>
    /// THE PROGRAM RUN: what lives as long as the program, not as long as one game.
    ///
    /// - The original's statics that nothing resets, so a restored game still sees them: the critical flag of the last
    ///   roll (frp_check's criti, UWAttackResolution.LastCritical), the rune shelf's "cast since the last rune"
    ///   (UWRuneShelfModel) and the second game's first mushroom (ShroomsRelated, UWHallucinationState). A game session
    ///   does not reset them at a restore, as the original does not.
    /// - The program's timer and the time of the first game's last player tick (TimerTicks, LastPlayerTickTimer).
    /// - The port of the player's choices (IUWChoicesPort) and the world's holds (UWClockHolds).
    ///
    /// NOTHING STATIC GIVES IT: whoever starts the program makes one and hands it to every session it makes
    /// (UWGameSession.Program), where the rules read it. A session made without one gets a run of its own - a tool or a check.
    /// </summary>
    public sealed class UWProgramRun
    {
        /// <summary>The world's holds (UWClockHolds): one set for the whole process, so the main menu's and the character
        /// creation's hold stand before any session exists.</summary>
        public readonly UWClockHolds ClockHolds = new UWClockHolds();

        /// <summary>The player's choices (null: every one Off).</summary>
        public IUWChoicesPort? Choices;

        /// <summary>The ice grip in force (UWIceGrip).</summary>
        public UWIceGripEnum IceGrip => Choices != null ? Choices.IceGrip : UWIceGripEnum.Off;

        /// <summary>The lizard words' setting in force (UWLizardWords).</summary>
        public UWLizardWordsEnum LizardWords => Choices != null ? Choices.LizardWords : UWLizardWordsEnum.Off;

        /// <summary>The skill raises' setting in force (UWSkillRaise).</summary>
        public UWSkillRaiseEnum SkillRaises => Choices != null ? Choices.SkillRaises : UWSkillRaiseEnum.Off;

        /// <summary>Whether the player and peaceful people pass through each other in a game (UWCreaturePass).</summary>
        public bool PassesPeaceful(UWGame game) => Choices != null && Choices.PassesPeaceful(game);

        /// <summary>What a test run sets in the game; nothing of it is set in play.</summary>
        public UWRunScript Script { get; } = new UWRunScript();

        /// <summary>frp_check's criti, the last roll's critical flag (UWAttackResolution.LastCritical).</summary>
        public bool LastCritical;

        /// <summary>The rune shelf's flag, each game its own as each original is a program of its own: a spell was cast since
        /// the last rune was added (UWRuneShelfModel).</summary>
        private readonly HashSet<UWGame> _castSinceLastRune = new HashSet<UWGame>();

        /// <summary>A spell was cast in this game since the last rune was added.</summary>
        public bool CastSinceLastRune(UWGame game) => _castSinceLastRune.Contains(game);

        public void NoteCastSinceLastRune(UWGame game, bool cast)
        {
            if (cast)
                _castSinceLastRune.Add(game);
            else
                _castSinceLastRune.Remove(game);
        }

        private uint? _mapSeed;

        /// <summary>THE SEED OF THE MAPS' SMALL COLOUR STEPS, ONE FOR BOTH GAMES (UWAutomapView.Random): taken from the tick
        /// count at the first ask, or a test run's fixed one (UWRunScript.Seed).</summary>
        public uint MapSeed => _mapSeed ??= Script.Seed is int seed ? unchecked((uint)seed) : MapSeedFrom(Environment.TickCount);

        /// <summary>The maps' seed from a tick count.</summary>
        public static uint MapSeedFrom(int tickCount)
        {
            return unchecked((uint)tickCount * 2654435761u);
        }

        /// <summary>The second game's first mushroom effect of the run was shown (UWHallucinationState).</summary>
        public bool FirstScrambleShown;

        /// <summary>THE PROGRAM'S TIMER in PIT ticks, 256 a second, since the program started: every frame's real ticks,
        /// in the menus and between two games too (the engine's feed adds them, UWSessionClockFeed).
        /// The session clock's Raw is the same count for one session; this one outlives it.</summary>
        public long TimerTicks;

        /// <summary>TimerTicks when the first game's player tick last ran, 0 before the first. PlayerUpdateTick keeps the
        /// time of its last call in a global of the program, not in the save: restored during play the count goes on,
        /// loaded from the main menu the first call finds far more than a tick's length and ticks at once (UWCharacter's
        /// first frame of a scene).</summary>
        public long LastPlayerTickTimer;

        /// <summary>THE STAGE HOOK: each stage of the game's frame names itself here as it
        /// begins ("Class.Method"), so a test run can record the order.
        /// Kept with the program, as the recording outlives a session.
        /// Null: nothing recorded.</summary>
        public Action<string>? StageMarked;

        /// <summary>A stage of the frame names itself.</summary>
        public void MarkStage(string stage)
        {
            StageMarked?.Invoke(stage);
        }

        /// <summary>THE COMBAT LOG'S SWITCH: on, the running game's log records
        /// (UWCombatLog.IsOn); off, it records nothing. The engine sets it from the settings.</summary>
        public bool CombatLogOn;

        /// <summary>The name shown for a creature in the combat log in place of the game's (for a later
        /// feature such as 11.12): by object id and master list index; null or an empty answer keeps the game's. The rules
        /// never see it.</summary>
        public Func<int, int, string>? CombatShownName;

        /// <summary>The folder of the combat log's working files (CombatLogs beside settings.json, set by the engine); null:
        /// none written.</summary>
        public string? CombatLogFolder;

        /// <summary>The game whose session the combat log started last, for the marker of a switch of game.</summary>
        public IUWGameProfile? CombatLogGame;

        /// <summary>A game is left (a load, a new character, the main menu, a switch, a new folder): the program's holds of
        /// the world and the talking flag go with it (UWClockHolds).</summary>
        public void EndGame()
        {
            ClockHolds.ReleaseAll();
            ClockHolds.SetTalking(false);
        }
    }
}
