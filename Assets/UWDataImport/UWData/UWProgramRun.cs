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

		/// <summary>using_altaras_dagger: set while the player's strike with the jewelled dagger lands
		/// (UWSpecialDeathsUw2.AltarasDaggerStrike).</summary>
		public Action AltarasDaggerStrike;
	}
}
