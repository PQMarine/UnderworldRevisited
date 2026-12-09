using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace UWDataImport.UWData
{
	/// <summary>What a combat log line is about (Todo 11.11, WHAT): the view's filters choose by it.</summary>
	public enum UWCombatKind
	{
		/// <summary>A blow or a missile of the player: on a creature or a thing, with the target's death and the experience.</summary>
		PlayerBlow,

		/// <summary>A creature's blow or missile on the player.</summary>
		CreatureBlow,

		/// <summary>Any other damage: spells, explosions, traps, lava, falls, drowning, poison, on the player and on
		/// creatures; a creature's blow on another creature; a death nobody's blow caused.</summary>
		Other,

		/// <summary>A marker line: a new game, a load, a switch of game, a save's log left out.</summary>
		Marker
	}

	/// <summary>The check's answer for a blow (UWSkillCheck): a missile always hits.</summary>
	public enum UWCombatResult
	{
		None,
		Hit,
		Miss,
		Critical,
		Fumble
	}

	/// <summary>The marker lines (Todo 11.11, RECORDED ONCE and A LOG PER SAVE).</summary>
	public enum UWCombatMarker
	{
		None,

		/// <summary>A new game began.</summary>
		NewGame,

		/// <summary>A save was loaded; the note holds its slot.</summary>
		Loaded,

		/// <summary>The other game was started; the note holds its name.</summary>
		Switched,

		/// <summary>The loaded save's COMBAT.GZ did not belong to it (another program saved into the slot since) or could
		/// not be read: its history is left out. The note holds why.</summary>
		LeftOut
	}

	/// <summary>
	/// WHO TAKES PART in a line: the object's id, its index in the level's master list (the player's index for the player,
	/// 0 for a thing or nobody), its name by the game's own rule in English and the name shown for it - the game's, or
	/// one a later feature puts over it (UWProgramRun.CombatShownName, Todo 11.11 NAMES). Data only; the views make the
	/// words in the game's language from the id.
	/// </summary>
	public readonly struct UWCombatParty
	{
		/// <summary>Nobody: an empty column.</summary>
		public static readonly UWCombatParty None = new UWCombatParty(-1, 0, string.Empty, string.Empty);

		/// <summary>The object id, -1 for nobody.</summary>
		public readonly int Id;

		/// <summary>The index in the level's master list; the player's index for the player; 0 for a thing.</summary>
		public readonly int Index;

		/// <summary>The game's name in English ("goblin", "Bragit"; "player" for the player).</summary>
		public readonly string Name;

		/// <summary>The name shown: the game's unless a later feature puts another over it.</summary>
		public readonly string Shown;

		public UWCombatParty(int piId, int piIndex, string psName, string psShown)
		{
			Id = piId;
			Index = piIndex;
			Name = psName ?? string.Empty;
			Shown = psShown ?? string.Empty;
		}

		public bool IsNobody => Id < 0 && Index == 0;

		public bool IsPlayer => Index == UWCritterBrain.PlayerIndex;

		/// <summary>The same one: the same index for a creature or the player, the same id for a thing.</summary>
		public bool SameAs(in UWCombatParty pOOther)
		{
			return Index != 0 ? Index == pOOther.Index : (Id >= 0 && Id == pOOther.Id && pOOther.Index == 0);
		}
	}

	/// <summary>
	/// ONE LINE of the combat log as data (Todo 11.11, HOW): the kind, who and whom, the body part, the check's answer, the
	/// damage that landed, its source, the death and the experience, and the numbers behind them. An empty column is -1
	/// (a number), None or "" in memory. The words are the views'; the files hold the same columns (UWCombatLog.Columns).
	/// </summary>
	public sealed class UWCombatEntry
	{
		/// <summary>The game clock (UWPlayerVitals.ClockValue, 256 to a second: UWCombatLog.ClockPerSecond).</summary>
		public long Clock;

		public UWCombatKind Kind;

		public UWCombatParty Actor = UWCombatParty.None;

		public UWCombatParty Target = UWCombatParty.None;

		/// <summary>The body part (UWArmourProtection.PartBody ... PartHead), -1 none.</summary>
		public int Part = -1;

		public UWCombatResult Result;

		/// <summary>The damage that landed: after the armour, the resistances, the easy halving; -1 none.</summary>
		public int Damage = -1;

		/// <summary>Where it came from: UWBlowSource's or UWDamageSource's name ("PlayerBlow", "Missile", "Lava"...).</summary>
		public string Source = string.Empty;

		/// <summary>The target died of it (a creature's death began, the player's hit points reached 0).</summary>
		public bool Death;

		/// <summary>The experience the kill gave, -1 none.</summary>
		public int Experience = -1;

		/// <summary>The check's roll (0 to the rule's range), -1 without a check (a missile, a thing).</summary>
		public int Roll = -1;

		/// <summary>The attack score with the flank bonus, -1 without a check.</summary>
		public int Attack = -1;

		/// <summary>The defender's defence in the check, -1 without a check.</summary>
		public int Defence = -1;

		/// <summary>What the armour took off the rolled damage, -1 none.</summary>
		public int Armour = -1;

		/// <summary>The player's protection at the part in the check, -1 none.</summary>
		public int Protection = -1;

		/// <summary>The damage before a halving or a resistance changed it, -1 when nothing did.</summary>
		public int Halving = -1;

		/// <summary>The rolled damage before the armour, -1 none.</summary>
		public int Rolled = -1;

		/// <summary>The target's hit points left after it, -1 unknown.</summary>
		public int HitPointsLeft = -1;

		public UWCombatMarker Marker;

		/// <summary>A marker's argument (the slot, the game's name, why a log was left out).</summary>
		public string Note = string.Empty;

		/// <summary>The target's hit points have taken this line's blow (no second merge into it).</summary>
		internal bool Landed;
	}

	/// <summary>
	/// THE COMBAT LOG (Todo 11.11, specified 2026-12-08 per user; step L1): one game's fights as data lines, recorded where
	/// the rules already decide - UWAttackResolution's check and outcome, UWBlowRouting's landing, the creature's intake
	/// (UWCreatureActor.TakeBlow), the player's damage pipeline (UWDamagePipeline.Apply), the death with its experience
	/// (UWCreatureActor.OnDeathStarted). Engine-free, kept in the session (UWGameSession.CombatLog), so a new game starts
	/// an empty one by construction. NOTHING HERE FEEDS BACK INTO PLAY: no rule reads it, it draws no random number and
	/// calls no defender beyond what the rules read anyway.
	///
	/// RECORDED ONCE, FILTERED IN THE VIEW: with the option on (UWProgramRun.CombatLogOn, off at first) every kind is
	/// recorded; off records nothing. No limit. One blow is ONE LINE: the check and outcome open it, the landing fills in
	/// the damage that reached the hit points, the death and the experience - each only into the newest line, and only
	/// when it is about the same target from the same attacker; anything else is a line of its own.
	///
	/// THE FILES: TSV data lines in UTF-8 inside gzip - a comment line with the format's version (and for a save's
	/// COMBAT.GZ its game clock and PLAYER.DAT's hash), the column names, then one line per entry. The working file of
	/// the running play takes one gzip member per write (AppendTo), the entries since the last one.
	/// </summary>
	public sealed class UWCombatLog
	{
		/// <summary>The files' format.</summary>
		public const int FormatVersion = 1;

		/// <summary>The first word of a file's comment line.</summary>
		public const string Magic = "#UWCombatLog";

		/// <summary>The game clock's units in a second (UWGameClock.UnitsPerMinute / 60).</summary>
		public const int ClockPerSecond = UWGameClock.UnitsPerMinute / 60;

		/// <summary>A save's combat log beside its PLAYER.DAT (an 8.3 name; the original ignores it).</summary>
		public const string SaveFileName = "COMBAT.GZ";

		/// <summary>The columns of format 1, in their order.</summary>
		public static readonly string[] Columns =
		{
			"clock", "kind", "actor_id", "actor_index", "actor_name", "actor_shown", "target_id", "target_index", "target_name",
			"target_shown", "part", "result", "damage", "source", "death", "experience", "roll", "attack", "defence", "armour",
			"protection", "halving", "rolled", "hp_left", "marker", "note"
		};

		private readonly List<UWCombatEntry> mOEntries = new List<UWCombatEntry>();

		/// <summary>The check UWAttackResolution.Check made last, for the outcome that follows it.</summary>
		private bool mbCheckNoted;

		private int miCheckRoll;

		private int miCheckAttack;

		private int miCheckDefence;

		private int miCheckProtection;

		/// <summary>The blow UWBlowRouting is landing, while it does.</summary>
		private bool mbLanding;

		private UWDamageTarget mOLandingTarget;

		private UWBlow mOLandingBlow;

		/// <summary>Whether the log records at all: the program's option (Todo 11.11, THE SWITCH).</summary>
		public static bool IsOn => UWProgramRun.Current.CombatLogOn;

		/// <summary>The running game's log, recording or not.</summary>
		public static UWCombatLog Current => UWGameSession.Current.CombatLog;

		/// <summary>The running game's log when the option is on, else null - what every hook asks.</summary>
		public static UWCombatLog Recording => IsOn ? UWGameSession.Current.CombatLog : null;

		/// <summary>The lines so far, oldest first.</summary>
		public IReadOnlyList<UWCombatEntry> Entries => mOEntries;

		public int Count => mOEntries.Count;

		/// <summary>How many lines the working file holds already (AppendTo); a load or a new game starts it at 0.</summary>
		public int WrittenUpTo { get; private set; }

		/// <summary>A line was added or filled in (the window, step L2): the line and whether it is new.</summary>
		public event Action<UWCombatEntry, bool> Changed;

		/// <summary>The game clock of a new line; the session's player by default, a test may put its own.</summary>
		public Func<long> Clock;

		/// <summary>The creature at a master list index; the session's world by default, a test may put its own.</summary>
		public Func<int, UWCreatureActor> ActorAt;

		// ------------------------------------------------- The hooks (internal: only the rules feed it)

		/// <summary>UWAttackResolution.Check: the roll and the numbers it compared.</summary>
		internal void NoteCheck(int piRoll, int piAttack, int piDefence, int piProtection)
		{
			mbCheckNoted = true;
			miCheckRoll = piRoll;
			miCheckAttack = piAttack;
			miCheckDefence = piDefence;
			miCheckProtection = piProtection;
		}

		/// <summary>
		/// UWAttackResolution.Land or Missile: a blow's check and outcome open a line. The kind by who struck whom: the
		/// player's blow or missile, a creature's on the player, else Other. A hit's damage is the outcome's until the
		/// landing tells what reached the hit points.
		/// </summary>
		internal void Attack(int piAttacker, IUWAttackDefender pIDefender, int piTargetObjectId, in UWAttackOutcome pOOutcome)
		{
			UWDefenderKind leKind = pIDefender != null ? pIDefender.DefenderKind : UWDefenderKind.Object;
			UWCombatParty lOActor = PartyAt(piAttacker);
			UWCombatParty lOTarget = leKind == UWDefenderKind.Player ? fPlayerParty()
				: pIDefender is IUWCombatLogged lILogged && lILogged.LoggedActor != null ? PartyOf(lILogged.LoggedActor)
				: ThingParty(piTargetObjectId);

			UWCombatEntry lOEntry = fNew(lOActor.IsPlayer ? UWCombatKind.PlayerBlow
				: leKind == UWDefenderKind.Player && piAttacker > 0 ? UWCombatKind.CreatureBlow : UWCombatKind.Other);

			lOEntry.Actor = lOActor;
			lOEntry.Target = lOTarget;
			lOEntry.Part = pOOutcome.Part;
			lOEntry.Result = ResultOf(pOOutcome.Result);
			lOEntry.Source = pOOutcome.IsMissile ? nameof(UWBlowSource.Missile)
				: lOActor.IsPlayer ? nameof(UWBlowSource.PlayerBlow) : nameof(UWBlowSource.CreatureBlow);

			if (mbCheckNoted && !pOOutcome.IsMissile)
			{
				lOEntry.Roll = miCheckRoll;
				lOEntry.Attack = miCheckAttack;
				lOEntry.Defence = miCheckDefence;
				lOEntry.Protection = leKind == UWDefenderKind.Player ? miCheckProtection : -1;
			}

			mbCheckNoted = false;

			if (pOOutcome.Hit)
			{
				lOEntry.Rolled = pOOutcome.Rolled;
				lOEntry.Damage = pOOutcome.Damage;

				if (leKind == UWDefenderKind.Creature)
					lOEntry.Armour = pOOutcome.Rolled - pOOutcome.Damage;
			}

			fAdd(lOEntry);
		}

		/// <summary>UWBlowRouting.Land begins: the blow the intake and the pipeline then report. Returns what was landing
		/// before (a blow inside a blow), for EndLanding.</summary>
		internal bool BeginLanding(UWDamageTarget pOTarget, UWBlow pOBlow, out UWDamageTarget pOPreviousTarget,
			out UWBlow pOPreviousBlow)
		{
			bool lbWas = mbLanding;

			pOPreviousTarget = mOLandingTarget;
			pOPreviousBlow = mOLandingBlow;
			mbLanding = true;
			mOLandingTarget = pOTarget;
			mOLandingBlow = pOBlow;

			return lbWas;
		}

		internal void EndLanding(bool pbWas, UWDamageTarget pOPreviousTarget, UWBlow pOPreviousBlow)
		{
			mbLanding = pbWas;
			mOLandingTarget = pOPreviousTarget;
			mOLandingBlow = pOPreviousBlow;
		}

		/// <summary>
		/// UWCreatureActor.TakeBlow: what reached a creature's hit points (after its resistances), with the attacker the
		/// blow names and the hit points left. Fills the newest line when it is this creature's blow from this attacker
		/// and not landed yet (a miss lands with 0 and keeps its empty damage); else a line of its own.
		/// </summary>
		internal void CreatureDamaged(UWCreatureActor pOActor, int piAmount, int piAttacker, int piHitPointsLeft)
		{
			UWCombatParty lOTarget = PartyOf(pOActor);
			UWCombatEntry lOLast = fLast();
			int liBefore = mbLanding ? mOLandingBlow.Amount : -1;

			if (lOLast != null && !lOLast.Landed && lOLast.Kind != UWCombatKind.Marker && lOLast.Target.SameAs(lOTarget)
				&& lOLast.Actor.Index == piAttacker && lOLast.Clock == fClock())
			{
				lOLast.Landed = true;
				lOLast.HitPointsLeft = piHitPointsLeft;

				if (lOLast.Result == UWCombatResult.Hit || lOLast.Result == UWCombatResult.Critical)
				{
					if (liBefore >= 0 && liBefore != piAmount)
						lOLast.Halving = liBefore;

					lOLast.Damage = piAmount;
				}

				fChanged(lOLast);

				return;
			}

			UWCombatEntry lOEntry = fNew(piAttacker == UWCritterBrain.PlayerIndex && mbLanding
				&& (mOLandingBlow.Source == UWBlowSource.PlayerBlow || mOLandingBlow.Source == UWBlowSource.Missile)
				? UWCombatKind.PlayerBlow : UWCombatKind.Other);

			lOEntry.Actor = PartyAt(piAttacker);
			lOEntry.Target = lOTarget;
			lOEntry.Result = UWCombatResult.Hit;
			lOEntry.Damage = piAmount;
			lOEntry.Source = mbLanding ? mOLandingBlow.Source.ToString() : string.Empty;
			lOEntry.Halving = liBefore >= 0 && liBefore != piAmount ? liBefore : -1;
			lOEntry.HitPointsLeft = piHitPointsLeft;
			lOEntry.Landed = true;
			fAdd(lOEntry);
		}

		/// <summary>
		/// UWDamagePipeline.Apply: what the player took - after the armour, the easy halving and the proof - with its
		/// source, the death and the hit points left. A creature's blow or missile fills the newest line when it is that
		/// attacker's (nobody's too: a trap's arrow) on the player, not landed yet, in the same moment; anything else is a line of its own (Other). A miss is the check's
		/// line already.
		/// </summary>
		internal void PlayerDamaged(in UWDamageRequest pORequest, in UWDamageOutcome pOOutcome, int piHitPointsLeft)
		{
			int liAttacker = mbLanding ? mOLandingBlow.Attacker : 0;
			UWCombatEntry lOLast = fLast();

			// The open line of this blow: a check's or a missile's on the player by the same attacker (nobody's too, a
			// trap's arrow), not landed yet, in the same moment.
			bool lbOpen = lOLast != null && !lOLast.Landed && lOLast.Kind != UWCombatKind.Marker && lOLast.Result != UWCombatResult.None
				&& lOLast.Target.IsPlayer && lOLast.Actor.Index == liAttacker && lOLast.Clock == fClock();

			// A miss lands nothing: it closes the check's line with the hit points as they are.
			if (pORequest.Rule == UWDamageRule.Miss)
			{
				if (lbOpen)
				{
					lOLast.Landed = true;
					lOLast.HitPointsLeft = piHitPointsLeft;
					fChanged(lOLast);
				}

				return;
			}

			if (lbOpen)
			{
				lOLast.Landed = true;
				fFillPlayerDamage(lOLast, pOOutcome, piHitPointsLeft);
				fChanged(lOLast);

				return;
			}

			if (pORequest.Amount <= 0 && pOOutcome.Applied <= 0 && !pOOutcome.Died)
				return;

			UWCombatEntry lOEntry = fNew(UWCombatKind.Other);

			lOEntry.Actor = liAttacker > 0 ? PartyAt(liAttacker) : UWCombatParty.None;
			lOEntry.Target = fPlayerParty();
			lOEntry.Part = pORequest.BodyPart >= 0 ? pORequest.BodyPart : -1;
			lOEntry.Result = UWCombatResult.Hit;
			lOEntry.Source = pORequest.Source.ToString();
			lOEntry.Rolled = pORequest.Amount;
			lOEntry.Landed = true;
			fFillPlayerDamage(lOEntry, pOOutcome, piHitPointsLeft);
			fAdd(lOEntry);
		}

		private static void fFillPlayerDamage(UWCombatEntry pOEntry, in UWDamageOutcome pOOutcome, int piHitPointsLeft)
		{
			pOEntry.Damage = pOOutcome.Applied;
			pOEntry.Armour = pOOutcome.Requested != pOOutcome.AfterArmour ? pOOutcome.Requested - pOOutcome.AfterArmour : -1;
			pOEntry.Halving = pOOutcome.AfterEasy != pOOutcome.AfterArmour || pOOutcome.Applied != pOOutcome.AfterEasy
				? pOOutcome.AfterArmour : -1;
			pOEntry.Death = pOOutcome.Died;
			pOEntry.HitPointsLeft = piHitPointsLeft;
		}

		/// <summary>UWCreatureActor.OnDeathStarted: a creature's death began, with the experience a kill by the player gave
		/// (-1 none). Into the newest line when it is about this creature; else a line of its own.</summary>
		internal void CreatureDied(UWCreatureActor pOActor, bool pbByPlayer, int piExperience)
		{
			UWCombatParty lOTarget = PartyOf(pOActor);
			UWCombatEntry lOLast = fLast();

			if (lOLast != null && lOLast.Kind != UWCombatKind.Marker && !lOLast.Death && lOLast.Target.SameAs(lOTarget))
			{
				lOLast.Death = true;
				lOLast.Experience = piExperience;
				fChanged(lOLast);

				return;
			}

			UWCombatEntry lOEntry = fNew(pbByPlayer ? UWCombatKind.PlayerBlow : UWCombatKind.Other);

			lOEntry.Actor = pbByPlayer ? fPlayerParty() : UWCombatParty.None;
			lOEntry.Target = lOTarget;
			lOEntry.Death = true;
			lOEntry.Experience = piExperience;
			lOEntry.HitPointsLeft = pOActor != null ? pOActor.Record.HitPoints : -1;
			fAdd(lOEntry);
		}

		/// <summary>The sources of the second game's special weapons' powers (UWCombatVariantUw2.HealPower ... EveryHitPower,
		/// power n at n - 1; both door powers open).</summary>
		public static readonly string[] PowerSources =
		{
			"PowerHeal", "PowerWardUndead", "PowerFireball", "PowerHold", "PowerOpen", "PowerOpen"
		};

		/// <summary>
		/// A SPECIAL WEAPON'S POWER did its deed after the player's hit (UW2 player_attack's specweap, UWAttackUw2.WeaponPowerOnHit;
		/// hand test 351: the petrifying sword showed nothing): a line of its own, the player's, on the creature or the door;
		/// the hit points the heal gave in the note. Landed at once, so the damage of the power's own spell (the fireball)
		/// is a line of its own; a death it causes at once still comes into it.
		/// </summary>
		public void WeaponPower(int piPower, UWCombatParty pOTarget, int piHealed = -1)
		{
			if (piPower < 1 || piPower > PowerSources.Length)
				return;

			UWCombatEntry lOEntry = fNew(UWCombatKind.PlayerBlow);

			lOEntry.Actor = fPlayerParty();
			lOEntry.Target = pOTarget;
			lOEntry.Source = PowerSources[piPower - 1];
			lOEntry.Note = piHealed >= 0 ? piHealed.ToString(CultureInfo.InvariantCulture) : string.Empty;
			lOEntry.Landed = true;
			fAdd(lOEntry);
		}

		/// <summary>A marker line (a new game, a load, a switch, a log left out) at the game clock of a new line.</summary>
		public void Mark(UWCombatMarker peMarker, string psNote = null)
		{
			Mark(peMarker, psNote, fClock());
		}

		/// <summary>A marker line at a given game clock (a load's: the session's player has not started yet).</summary>
		public void Mark(UWCombatMarker peMarker, string psNote, long plClock)
		{
			UWCombatEntry lOEntry = fNew(UWCombatKind.Marker);

			lOEntry.Clock = plClock;

			lOEntry.Marker = peMarker;
			lOEntry.Note = psNote ?? string.Empty;
			lOEntry.Landed = true;
			fAdd(lOEntry);
		}

		// ------------------------------------------------- Parties

		/// <summary>Who is at a master list index: the player, a creature of the session's world, or nobody.</summary>
		public UWCombatParty PartyAt(int piIndex)
		{
			if (piIndex == UWCritterBrain.PlayerIndex)
				return fPlayerParty();

			if (piIndex <= 0)
				return UWCombatParty.None;

			UWCreatureActor lOActor = ActorAt != null ? ActorAt(piIndex) : fSessionActorAt(piIndex);

			return lOActor != null ? PartyOf(lOActor) : new UWCombatParty(-1, piIndex, string.Empty, string.Empty);
		}

		private static UWCreatureActor fSessionActorAt(int piIndex)
		{
			UWSessionWorld lOWorld = UWGameSession.Current.World;

			return lOWorld != null && lOWorld.Actors != null ? lOWorld.Actors.AtIndex(piIndex) : null;
		}

		/// <summary>A creature: its id, its index, its name by the look's rule (UWCombatNames) and the name shown.</summary>
		public static UWCombatParty PartyOf(UWCreatureActor pOActor)
		{
			if (pOActor == null || pOActor.Npc == null)
				return UWCombatParty.None;

			int liId = pOActor.Npc.ID;
			string lsName = UWCombatNames.GameName(fStrings(), pOActor.Npc);

			return new UWCombatParty(liId, pOActor.Index, lsName, UWCombatNames.Shown(liId, pOActor.Index, lsName));
		}

		/// <summary>A thing struck (a door, a barrel): its id and its name; -1 for none known.</summary>
		public static UWCombatParty ThingParty(int piObjectId)
		{
			if (piObjectId < 0)
				return UWCombatParty.None;

			string lsName = UWCombatNames.ThingName(fStrings(), piObjectId);

			return new UWCombatParty(piObjectId, 0, lsName, lsName);
		}

		private static UWStrings fStrings()
		{
			UWGameData lOData = UWGameSession.Current.Data;

			return lOData != null ? lOData.Strings : null;
		}

		private static UWCombatParty fPlayerParty()
		{
			return new UWCombatParty(UWCritterCombat.PlayerCritterObjectId, UWCritterBrain.PlayerIndex, UWCombatNames.PlayerName,
				UWCombatNames.PlayerName);
		}

		public static UWCombatResult ResultOf(UWSkillCheck.ResultEnum peResult)
		{
			switch (peResult)
			{
				case UWSkillCheck.ResultEnum.CriticalSuccess:
					return UWCombatResult.Critical;

				case UWSkillCheck.ResultEnum.Success:
					return UWCombatResult.Hit;

				case UWSkillCheck.ResultEnum.CriticalFailure:
					return UWCombatResult.Fumble;

				default:
					return UWCombatResult.Miss;
			}
		}

		// ------------------------------------------------- Lines

		private UWCombatEntry fNew(UWCombatKind peKind)
		{
			return new UWCombatEntry { Kind = peKind, Clock = fClock() };
		}

		private long fClock()
		{
			if (Clock != null)
				return Clock();

			UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

			return lOVitals != null ? lOVitals.ClockValue : 0;
		}

		private UWCombatEntry fLast()
		{
			return mOEntries.Count > 0 ? mOEntries[mOEntries.Count - 1] : null;
		}

		private void fAdd(UWCombatEntry pOEntry)
		{
			mOEntries.Add(pOEntry);
			Changed?.Invoke(pOEntry, true);
		}

		private void fChanged(UWCombatEntry pOEntry)
		{
			Changed?.Invoke(pOEntry, false);
		}

		/// <summary>Takes a loaded history in place of this log's lines (a save's COMBAT.GZ), the working file starting
		/// anew from them.</summary>
		public void ReplaceWith(IEnumerable<UWCombatEntry> pOEntries)
		{
			mOEntries.Clear();

			if (pOEntries != null)
				foreach (UWCombatEntry lOEntry in pOEntries)
				{
					lOEntry.Landed = true;
					mOEntries.Add(lOEntry);
				}

			WrittenUpTo = 0;
			mbCheckNoted = false;
		}

		// ------------------------------------------------- The sessions and the files they keep

		/// <summary>The working file of a game's running play: CombatLogs/current-uw1.gz in the folder the engine names
		/// (UWProgramRun.CombatLogFolder); null without one.</summary>
		public static string WorkingFileOf(IUWGameProfile pOGame)
		{
			string lsFolder = UWProgramRun.Current.CombatLogFolder;

			if (string.IsNullOrEmpty(lsFolder) || pOGame == null)
				return null;

			return Path.Combine(lsFolder, "current-" + pOGame.GameFolder.ToLowerInvariant() + ".gz");
		}

		/// <summary>
		/// THE WORKING FILE'S WRITE (Todo 11.11, IN INTERVALS): the session's lines since the last write appended to its
		/// game's working file. The engine calls it every two minutes of real time and on quitting; a new session calls it
		/// for the one it replaces (StartSession). Nothing with the option off or without a folder.
		/// </summary>
		public static bool FlushWorkingFile(UWGameSession pOSession)
		{
			if (!IsOn || pOSession == null)
				return false;

			string lsPath = WorkingFileOf(pOSession.Game);

			return lsPath != null && pOSession.CombatLog.AppendTo(lsPath, "game=" + pOSession.Game.GameFolder.ToLowerInvariant());
		}

		/// <summary>
		/// A SESSION BEGINS (UWSaveCodec.Load: a new game or a load). The session it replaces writes its last lines into
		/// its working file. A load takes the save's COMBAT.GZ as its history when the file names this PLAYER.DAT by its
		/// hash; one that does not fit (another program saved into the slot since) or cannot be read is left out, and a
		/// marker says so. Then the markers: the switch of game, the load (the slot's folder name) or the new game. The
		/// working file starts anew. psSavegamePath: the save's folder, null for a new game; plClock: the save's game clock.
		/// Nothing with the option off.
		/// </summary>
		public static void StartSession(UWGameSession pOPrevious, UWGameSession pONew, string psSavegamePath, long plClock)
		{
			if (!IsOn || pONew == null)
				return;

			if (pOPrevious != null && pOPrevious != pONew)
				FlushWorkingFile(pOPrevious);

			UWCombatLog lOLog = pONew.CombatLog;
			IUWGameProfile lOLast = UWProgramRun.Current.CombatLogGame;
			bool lbSwitched = lOLast != null && pONew.Game != null && lOLast.GameFolder != pONew.Game.GameFolder;
			string lsLeftOut = null;

			UWProgramRun.Current.CombatLogGame = pONew.Game;

			if (!string.IsNullOrEmpty(psSavegamePath))
			{
				string lsFile = Path.Combine(psSavegamePath, SaveFileName);

				if (File.Exists(lsFile))
				{
					if (!TryRead(lsFile, out Dictionary<string, string> lOHeader, out List<UWCombatEntry> lOEntries))
						lsLeftOut = "unreadable";
					else if (!lOHeader.TryGetValue("player-dat", out string lsHash)
						|| lsHash != HashOf(Path.Combine(psSavegamePath, PlayerDatName)))
						lsLeftOut = "saved-over";
					else
						lOLog.ReplaceWith(lOEntries);
				}
			}

			if (lbSwitched)
				lOLog.Mark(UWCombatMarker.Switched, pONew.Game.Title, string.IsNullOrEmpty(psSavegamePath) ? 0 : plClock);

			if (string.IsNullOrEmpty(psSavegamePath))
				lOLog.Mark(UWCombatMarker.NewGame, null, 0);
			else
			{
				lOLog.Mark(UWCombatMarker.Loaded, Path.GetFileName(psSavegamePath.TrimEnd('/', '\\')), plClock);

				if (lsLeftOut != null)
					lOLog.Mark(UWCombatMarker.LeftOut, lsLeftOut, plClock);
			}

			lOLog.RestartWorkingFile();
		}

		/// <summary>
		/// A SAVE WAS WRITTEN (UWSaveCodec.Save, SaveUw2): the session's whole log beside its PLAYER.DAT as COMBAT.GZ, with
		/// the save's game clock and the new PLAYER.DAT's hash. Nothing with the option off; a log that cannot be written
		/// leaves the save as it is (a COMBAT.GZ from before no longer fits it and is left out on loading).
		/// </summary>
		public static bool WriteForSave(UWGameSession pOSession, string psSlotPath, long plClock)
		{
			if (!IsOn || pOSession == null || string.IsNullOrEmpty(psSlotPath))
				return false;

			string lsHash = HashOf(Path.Combine(psSlotPath, PlayerDatName));

			return lsHash != null && pOSession.CombatLog.WriteSaveFile(Path.Combine(psSlotPath, SaveFileName), plClock, lsHash);
		}

		/// <summary>The character's file a save's log is bound to.</summary>
		public const string PlayerDatName = "PLAYER.DAT";

		// ------------------------------------------------- The files

		/// <summary>The comment line: the magic, the format's version and further key=value fields.</summary>
		public static string HeaderLine(params string[] pasFields)
		{
			StringBuilder lOLine = new StringBuilder(Magic).Append('\t').Append("version=").Append(FormatVersion);

			if (pasFields != null)
				foreach (string lsField in pasFields)
					if (!string.IsNullOrEmpty(lsField))
						lOLine.Append('\t').Append(fClean(lsField));

			return lOLine.ToString();
		}

		/// <summary>The column names' line.</summary>
		public static string ColumnLine()
		{
			return string.Join("\t", Columns);
		}

		/// <summary>One entry as its data line (no line break).</summary>
		public static string ToLine(UWCombatEntry pOEntry)
		{
			string[] lasCells =
			{
				pOEntry.Clock.ToString(CultureInfo.InvariantCulture),
				KindWord(pOEntry.Kind),
				fNumber(pOEntry.Actor.Id),
				fNumber(pOEntry.Actor.Index, 0),
				fClean(pOEntry.Actor.Name),
				fClean(pOEntry.Actor.Shown),
				fNumber(pOEntry.Target.Id),
				fNumber(pOEntry.Target.Index, 0),
				fClean(pOEntry.Target.Name),
				fClean(pOEntry.Target.Shown),
				PartWord(pOEntry.Part),
				ResultWord(pOEntry.Result),
				fNumber(pOEntry.Damage),
				fClean(pOEntry.Source),
				pOEntry.Death ? "1" : string.Empty,
				fNumber(pOEntry.Experience),
				fNumber(pOEntry.Roll),
				fNumber(pOEntry.Attack),
				fNumber(pOEntry.Defence),
				fNumber(pOEntry.Armour),
				fNumber(pOEntry.Protection),
				fNumber(pOEntry.Halving),
				fNumber(pOEntry.Rolled),
				fNumber(pOEntry.HitPointsLeft),
				MarkerWord(pOEntry.Marker),
				fClean(pOEntry.Note)
			};

			return string.Join("\t", lasCells);
		}

		/// <summary>Writes the header (when asked) and the lines from piFrom to piTo (excluded).</summary>
		public void WriteLines(TextWriter pOWriter, int piFrom, int piTo, string psHeaderLine)
		{
			if (psHeaderLine != null)
			{
				pOWriter.Write(psHeaderLine);
				pOWriter.Write('\n');
				pOWriter.Write(ColumnLine());
				pOWriter.Write('\n');
			}

			for (int liIndex = Math.Max(0, piFrom); liIndex < Math.Min(piTo, mOEntries.Count); liIndex++)
			{
				pOWriter.Write(ToLine(mOEntries[liIndex]));
				pOWriter.Write('\n');
			}
		}

		/// <summary>The whole log as text with its header - the window's export, a test.</summary>
		public string ToText(params string[] pasHeaderFields)
		{
			using (StringWriter lOWriter = new StringWriter(CultureInfo.InvariantCulture))
			{
				WriteLines(lOWriter, 0, mOEntries.Count, HeaderLine(pasHeaderFields));

				return lOWriter.ToString();
			}
		}

		/// <summary>
		/// A SAVE'S LOG (Todo 11.11, A LOG PER SAVE): the whole log, gzip-compressed, with the save's game clock and its
		/// PLAYER.DAT's hash in the header. Written beside the file and moved over the old one, so a failed write leaves
		/// the old one. False when it could not be written (the save stands without it).
		/// </summary>
		public bool WriteSaveFile(string psPath, long plSaveClock, string psPlayerDatHash)
		{
			string lsTemp = psPath + ".tmp";

			try
			{
				using (FileStream lOFile = new FileStream(lsTemp, FileMode.Create, FileAccess.Write))
					fWriteMember(lOFile, 0, mOEntries.Count,
						HeaderLine("clock=" + plSaveClock.ToString(CultureInfo.InvariantCulture), "player-dat=" + psPlayerDatHash));

				if (File.Exists(psPath))
					File.Delete(psPath);

				File.Move(lsTemp, psPath);

				return true;
			}
			catch (Exception)
			{
				try
				{
					if (File.Exists(lsTemp))
						File.Delete(lsTemp);
				}
				catch (Exception)
				{
				}

				return false;
			}
		}

		/// <summary>
		/// THE WORKING FILE (Todo 11.11, IN INTERVALS): the lines since the last write as one more gzip member at the end
		/// of the file; the first member carries the header. Nothing new writes nothing. piHeaderFields for the first
		/// member. False when it could not be written (the lines stay to be written next time).
		/// </summary>
		public bool AppendTo(string psPath, params string[] pasHeaderFields)
		{
			// A line still open (its landing to come) is written next time, so a line is written once and whole: the
			// newest line waits until it has landed.
			int liUpTo = mOEntries.Count;

			if (liUpTo > 0 && !mOEntries[liUpTo - 1].Landed)
				liUpTo--;

			if (liUpTo <= WrittenUpTo)
				return true;

			// A session that has played nothing yet (its markers and a loaded history only - the main menu's world, a
			// load without a fight) leaves the file as it is: the last play's lines stay readable.
			if (WrittenUpTo == 0 && liUpTo <= miOwnFrom)
				return true;

			try
			{
				string lsFolder = Path.GetDirectoryName(psPath);

				if (!string.IsNullOrEmpty(lsFolder))
					Directory.CreateDirectory(lsFolder);

				bool lbNew = WrittenUpTo == 0 || !File.Exists(psPath);

				using (FileStream lOFile = new FileStream(psPath, lbNew ? FileMode.Create : FileMode.Append, FileAccess.Write))
					fWriteMember(lOFile, lbNew ? 0 : WrittenUpTo, liUpTo, lbNew ? HeaderLine(pasHeaderFields) : null);

				WrittenUpTo = liUpTo;

				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>Starts the working file anew: the next AppendTo writes the header and every line from the first - once
		/// a line of this session's own play follows the lines there are now.</summary>
		public void RestartWorkingFile()
		{
			WrittenUpTo = 0;
			miOwnFrom = mOEntries.Count;
		}

		/// <summary>The first line of the session's own play (RestartWorkingFile); before it, nothing is written.</summary>
		private int miOwnFrom;

		private void fWriteMember(Stream pOStream, int piFrom, int piTo, string psHeaderLine)
		{
			using (GZipStream lOZip = new GZipStream(pOStream, CompressionMode.Compress, true))
			using (StreamWriter lOWriter = new StreamWriter(lOZip, new UTF8Encoding(false)))
				WriteLines(lOWriter, piFrom, piTo, psHeaderLine);
		}

		/// <summary>The header's key=value fields and the lines of a log file (gzip). False when it cannot be read or is no
		/// combat log; lines of a later format are read by their column names, unknown columns left out.</summary>
		public static bool TryRead(string psPath, out Dictionary<string, string> pOHeader, out List<UWCombatEntry> pOEntries)
		{
			pOHeader = new Dictionary<string, string>();
			pOEntries = new List<UWCombatEntry>();

			try
			{
				using (FileStream lOFile = new FileStream(psPath, FileMode.Open, FileAccess.Read))
				using (GZipStream lOZip = new GZipStream(lOFile, CompressionMode.Decompress))
				using (StreamReader lOReader = new StreamReader(lOZip, new UTF8Encoding(false)))
					return TryParse(lOReader, pOHeader, pOEntries);
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>Reads a log's text (see TryRead).</summary>
		public static bool TryParse(TextReader pOReader, Dictionary<string, string> pOHeader, List<UWCombatEntry> pOEntries)
		{
			string lsLine = pOReader.ReadLine();

			if (lsLine == null || !lsLine.StartsWith(Magic + "\t", StringComparison.Ordinal))
				return false;

			foreach (string lsField in lsLine.Split('\t'))
			{
				int liEquals = lsField.IndexOf('=');

				if (liEquals > 0)
					pOHeader[lsField.Substring(0, liEquals)] = lsField.Substring(liEquals + 1);
			}

			string lsColumns = pOReader.ReadLine();

			if (lsColumns == null)
				return false;

			Dictionary<string, int> lOAt = new Dictionary<string, int>();
			string[] lasNames = lsColumns.Split('\t');

			for (int liIndex = 0; liIndex < lasNames.Length; liIndex++)
				lOAt[lasNames[liIndex]] = liIndex;

			if (!lOAt.ContainsKey("clock") || !lOAt.ContainsKey("kind"))
				return false;

			while ((lsLine = pOReader.ReadLine()) != null)
			{
				if (lsLine.Length == 0 || lsLine[0] == '#')
					continue;

				string[] lasCells = lsLine.Split('\t');

				string fCell(string psName) => lOAt.TryGetValue(psName, out int liAt) && liAt < lasCells.Length ? lasCells[liAt] : string.Empty;

				int fInt(string psName, int piEmpty = -1) =>
					int.TryParse(fCell(psName), NumberStyles.Integer, CultureInfo.InvariantCulture, out int liValue) ? liValue : piEmpty;

				UWCombatEntry lOEntry = new UWCombatEntry
				{
					Clock = long.TryParse(fCell("clock"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long llClock) ? llClock : 0,
					Kind = fKindOf(fCell("kind")),
					Actor = new UWCombatParty(fInt("actor_id"), fInt("actor_index", 0), fCell("actor_name"), fCell("actor_shown")),
					Target = new UWCombatParty(fInt("target_id"), fInt("target_index", 0), fCell("target_name"), fCell("target_shown")),
					Part = fPartOf(fCell("part")),
					Result = fResultOf(fCell("result")),
					Damage = fInt("damage"),
					Source = fCell("source"),
					Death = fCell("death") == "1",
					Experience = fInt("experience"),
					Roll = fInt("roll"),
					Attack = fInt("attack"),
					Defence = fInt("defence"),
					Armour = fInt("armour"),
					Protection = fInt("protection"),
					Halving = fInt("halving"),
					Rolled = fInt("rolled"),
					HitPointsLeft = fInt("hp_left"),
					Marker = fMarkerOf(fCell("marker")),
					Note = fCell("note"),
					Landed = true
				};

				pOEntries.Add(lOEntry);
			}

			return true;
		}

		/// <summary>The hash a save's log names its PLAYER.DAT by: SHA-256 of the file's bytes, lower-case hex; null when
		/// the file cannot be read.</summary>
		public static string HashOf(string psPlayerDat)
		{
			try
			{
				byte[] labBytes = File.ReadAllBytes(psPlayerDat);

				using (System.Security.Cryptography.SHA256 lOHash = System.Security.Cryptography.SHA256.Create())
				{
					byte[] labHash = lOHash.ComputeHash(labBytes);
					StringBuilder lOText = new StringBuilder(labHash.Length * 2);

					foreach (byte lbByte in labHash)
						lOText.Append(lbByte.ToString("x2", CultureInfo.InvariantCulture));

					return lOText.ToString();
				}
			}
			catch (Exception)
			{
				return null;
			}
		}

		// ------------------------------------------------- Words of the files (English, fixed)

		public static string KindWord(UWCombatKind peKind)
		{
			switch (peKind)
			{
				case UWCombatKind.PlayerBlow:
					return "player-blow";

				case UWCombatKind.CreatureBlow:
					return "creature-blow";

				case UWCombatKind.Marker:
					return "marker";

				default:
					return "other";
			}
		}

		public static string ResultWord(UWCombatResult peResult)
		{
			switch (peResult)
			{
				case UWCombatResult.Hit:
					return "hit";

				case UWCombatResult.Miss:
					return "miss";

				case UWCombatResult.Critical:
					return "critical";

				case UWCombatResult.Fumble:
					return "fumble";

				default:
					return string.Empty;
			}
		}

		public static string PartWord(int piPart)
		{
			switch (piPart)
			{
				case UWArmourProtection.PartBody:
					return "body";

				case UWArmourProtection.PartHands:
					return "hands";

				case UWArmourProtection.PartLegs:
					return "legs";

				case UWArmourProtection.PartHead:
					return "head";

				default:
					return string.Empty;
			}
		}

		public static string MarkerWord(UWCombatMarker peMarker)
		{
			switch (peMarker)
			{
				case UWCombatMarker.NewGame:
					return "new-game";

				case UWCombatMarker.Loaded:
					return "loaded";

				case UWCombatMarker.Switched:
					return "switched";

				case UWCombatMarker.LeftOut:
					return "left-out";

				default:
					return string.Empty;
			}
		}

		private static UWCombatKind fKindOf(string psWord)
		{
			foreach (UWCombatKind leKind in new[] { UWCombatKind.PlayerBlow, UWCombatKind.CreatureBlow, UWCombatKind.Marker })
				if (KindWord(leKind) == psWord)
					return leKind;

			return UWCombatKind.Other;
		}

		private static UWCombatResult fResultOf(string psWord)
		{
			foreach (UWCombatResult leResult in new[] { UWCombatResult.Hit, UWCombatResult.Miss, UWCombatResult.Critical, UWCombatResult.Fumble })
				if (ResultWord(leResult) == psWord)
					return leResult;

			return UWCombatResult.None;
		}

		private static int fPartOf(string psWord)
		{
			for (int liPart = 0; liPart < UWArmourProtection.PartCount; liPart++)
				if (PartWord(liPart) == psWord)
					return liPart;

			return -1;
		}

		private static UWCombatMarker fMarkerOf(string psWord)
		{
			foreach (UWCombatMarker leMarker in new[] { UWCombatMarker.NewGame, UWCombatMarker.Loaded, UWCombatMarker.Switched, UWCombatMarker.LeftOut })
				if (MarkerWord(leMarker) == psWord)
					return leMarker;

			return UWCombatMarker.None;
		}

		private static string fNumber(int piValue, int piEmptyAt = -1)
		{
			return piValue == piEmptyAt ? string.Empty : piValue.ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>A cell without the separators: tabs and line breaks become spaces.</summary>
		private static string fClean(string psText)
		{
			if (string.IsNullOrEmpty(psText))
				return string.Empty;

			return psText.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0 ? psText
				: psText.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
		}
	}

	/// <summary>A defender the combat log can name: the creature behind it (UWCreatureActor, the Unity view's UWCritter).</summary>
	public interface IUWCombatLogged
	{
		UWCreatureActor LoggedActor { get; }
	}

	/// <summary>
	/// THE ONE NAMING PLACE of the combat log (Todo 11.11, NAMES): a creature's name by the look's rule
	/// (UWItemDescriptions.DescribeCreature, CritterLook) without the attitude word - its conversation name when it has
	/// one, else its kind - in the game's own English, whatever language the game shows; and the name shown for it, which
	/// a later feature may put over the game's (UWProgramRun.CombatShownName) while the rules never see it.
	/// </summary>
	public static class UWCombatNames
	{
		/// <summary>The player's name in the files.</summary>
		public const string PlayerName = "player";

		/// <summary>A creature's English name: its conversation name (block 7, whoami + 0x10) when it has one, else its kind
		/// (block 4, bare), else the nameless kind's string of the game (the second game's Void creatures).</summary>
		public static string GameName(UWStrings pOStrings, UWNpc pONpc)
		{
			if (pONpc == null)
				return string.Empty;

			UWStrings lOStrings = pOStrings;

			if (lOStrings == null)
				return string.Empty;

			int liWho = pONpc.NPCwhoami;

			if (liWho > 0)
			{
				string lsName = fTrim(lOStrings.Original(UWConversations.PartnerNameStringBlock, UWConversations.GetPartnerNameIndex(liWho)));

				if (lsName != null)
					return lsName;
			}

			return ThingName(pOStrings, pONpc.ID, pONpc);
		}

		/// <summary>A thing's or a creature kind's English name (block 4, bare: "goblin", "door").</summary>
		public static string ThingName(UWStrings pOStrings, int piObjectId, UWNpc pONpc = null)
		{
			UWStrings lOStrings = pOStrings;

			if (lOStrings == null)
				return string.Empty;

			string lsRaw = fTrim(lOStrings.Original(UWText.ObjectNameBlock, piObjectId + 1));

			if (lsRaw != null)
				return UWObjectDescriptionFormatter.FormatBareItemName(lsRaw);

			int liKindString = pONpc != null && UWGameSession.Current.Game != null
				? UWGameSession.Current.Game.Objects.NamelessCreatureKindString(pONpc) : -1;

			return liKindString >= 0 ? fTrim(lOStrings.Original(1, liKindString)) ?? string.Empty : string.Empty;
		}

		/// <summary>The name shown for a creature: the later feature's (UWProgramRun.CombatShownName) or the game's.</summary>
		public static string Shown(int piObjectId, int piIndex, string psGameName)
		{
			Func<int, int, string> lFOverride = UWProgramRun.Current.CombatShownName;
			string lsShown = lFOverride != null ? lFOverride(piObjectId, piIndex) : null;

			return string.IsNullOrEmpty(lsShown) ? psGameName : lsShown;
		}

		private static string fTrim(string psText)
		{
			string lsText = psText != null ? psText.Trim() : null;

			return string.IsNullOrEmpty(lsText) ? null : lsText;
		}
	}
}
