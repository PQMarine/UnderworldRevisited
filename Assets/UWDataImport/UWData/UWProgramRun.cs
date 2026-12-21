using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT ONLY THE ENGINE KNOWS, ASKED BY THE RULES (cleanup plan 2, phase C step 6): the player's choices that change a
	/// rule and the second game's armour at a body part. Until then each was a Func of its own on a static class
	/// (UWIceGrip.ModeSource, UWLizardWords.ModeSource, UWSkillRaise.ModeSource, UWCreaturePass.EnabledSource,
	/// UWCombatVariantUw2.PlayerArmour). The Unity layer's host is UWEngineGameHost; the self-check sets its own. Without
	/// a host every choice reads Off and the armour 0.
	/// </summary>
	public interface IUWGameHost
	{
		/// <summary>The ice grip (UWIceGrip).</summary>
		UWIceGripEnum IceGrip { get; }

		/// <summary>The lizardmen's words (UWLizardWords).</summary>
		UWLizardWordsEnum LizardWords { get; }

		/// <summary>The skill raises' pick (UWSkillRaise).</summary>
		UWSkillRaiseEnum SkillRaises { get; }

		/// <summary>Walking through peaceful people in the running game (UWCreaturePass; a switch per game).</summary>
		bool PassPeaceful { get; }

		/// <summary>The second game's armour on a part of the player (UWVitalsUw2); 0 where none is known.</summary>
		int ArmourAt(int piPart);
	}

	/// <summary>
	/// THE PROGRAM RUN (cleanup plan 2, phase C step 6): what lives as long as the program, not as long as one game.
	///
	/// - The original's statics that nothing resets, so a restored game still sees them: the critical flag of the last
	///   roll (frp_check's criti, UWAttackResolution.LastCritical), the rune shelf's "cast since the last rune"
	///   (UWRuneShelfModel) and the second game's first mushroom (ShroomsRelated, UWHallucinationState). Each was a
	///   static field of its own class until then; a game session would reset them at a restore, which the original
	///   does not do.
	/// - The program's timer and the time of the first game's last player tick (TimerTicks, LastPlayerTickTimer).
	/// - The engine's host (IUWGameHost) and the blow's callback for Altara's dagger (UWSpecialDeathsUw2).
	///
	/// One object, so a C++ twin has one place to mirror and a test one place to start afresh (Current = new).
	/// </summary>
	public sealed class UWProgramRun
	{
		/// <summary>The program's run; a test may put a fresh one in.</summary>
		public static UWProgramRun Current { get; set; } = new UWProgramRun();

		/// <summary>The engine's answers (null: every choice Off, no armour).</summary>
		public IUWGameHost Host;

		/// <summary>frp_check's criti, the last roll's critical flag (UWAttackResolution.LastCritical).</summary>
		public bool LastCritical;

		/// <summary>The rune shelf's flag: a spell was cast since the last rune was added (UWRuneShelfModel).</summary>
		public bool CastSinceLastRune;

		/// <summary>The second game's first mushroom effect of the run was shown (UWHallucinationState).</summary>
		public bool FirstScrambleShown;

		/// <summary>THE PROGRAM'S TIMER in PIT ticks, 256 a second, since the program started: every frame's real ticks,
		/// in the menus and between two games too (the engine's feed adds them, UWSessionClockFeed; phase E step E1b,
		/// 2026-12-04). The session clock's Raw is the same count for one session; this one outlives it.</summary>
		public long TimerTicks;

		/// <summary>TimerTicks when the first game's player tick last ran, 0 before the first. PlayerUpdateTick keeps the
		/// time of its last call in a global of the program, not in the save: restored during play the count goes on,
		/// loaded from the main menu the first call finds far more than a tick's length and ticks at once (UWCharacter's
		/// first frame of a scene; a static of UWCharacter in real seconds until step E1b).</summary>
		public long LastPlayerTickTimer;

		/// <summary>The engine's answers to the game tick (phase E step E4-0); null: no gate held.</summary>
		public IUWTickHost TickHost;

		/// <summary>The picture of the session's black (G-f3a): the running game's view surface, null without pictures.</summary>
		public IUWBlackPresentation BlackPresentation;

		/// <summary>THE STAGE HOOK (phase E step E4-0, 2026-12-06): each stage of the game's frame names itself here as it
		/// begins ("Class.Method", the names the loops had), so the engine can record the order (UWFrameOrder) while the
		/// stages move from the loops into the session's tick. Kept with the program, as the recording outlives a session.
		/// Null: nothing recorded.</summary>
		public Action<string> StageMarked;

		/// <summary>using_altaras_dagger: set while the player's strike with the jewelled dagger lands
		/// (UWSpecialDeathsUw2.AltarasDaggerStrike).</summary>
		public Action AltarasDaggerStrike;

		/// <summary>THE COMBAT LOG'S SWITCH (Todo 11.11, a modern option, off at first): on, the running game's log records
		/// (UWCombatLog.Recording); off, it records nothing. The engine sets it from the settings.</summary>
		public bool CombatLogOn;

		/// <summary>The combat log on whatever the settings say (the smoke run, Todo 11.11 CHECKS): the engine's copy of the
		/// setting into CombatLogOn keeps it on.</summary>
		public bool CombatLogForced;

		/// <summary>The name shown for a creature in the combat log in place of the game's (Todo 11.11 NAMES, for a later
		/// feature such as 11.12): by object id and master list index; null or an empty answer keeps the game's. The rules
		/// never see it.</summary>
		public Func<int, int, string> CombatShownName;

		/// <summary>The folder of the combat log's working files (CombatLogs beside settings.json, set by the engine); null:
		/// none written.</summary>
		public string CombatLogFolder;

		/// <summary>The game whose session the combat log started last, for the marker of a switch of game.</summary>
		public IUWGameProfile CombatLogGame;
	}
}
