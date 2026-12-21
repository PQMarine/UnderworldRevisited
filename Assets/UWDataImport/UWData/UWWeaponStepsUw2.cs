using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S WEAPON HAND (adjust_weapon, uw2 ui/PANELS.C), engine-free since cleanup plan 2 phase E2 step E5a
	/// (2026-12-09; UWGameScreenUw2's fields and fUpdateWeapon until then, moved one to one): drawing - steps 2, 1 and 0 from
	/// the ready step 0x1B, then ready -, sheathing - 0, 1 and 2, then hidden -, another kind in the hand sheathing the
	/// ready weapon to draw the new one, and the swing over WEAP.DAT's steps: a step each 32 ticks of the session clock,
	/// one at a time so the strike's step is never skipped, the hold's step (0x40) stopping it until the button comes up,
	/// a let-go in the lead-in going on to the next step it can stop on. player_attack reads SwingFlag; the screen draws
	/// ShownStep's picture of the kind and hand. THE SESSION PLAYER'S since cleanup plan 2 phase G step G-f3d-2
	/// (2026-12-19; UWSessionPlayer.StepsUw2 - the screen's until then) and the attack's swing itself (IUWSwingView; the
	/// screen answered for it until then): the session steps it at the screen's late stage (UWGameSession.StepWeaponUw2).
	/// </summary>
	public sealed class UWWeaponStepsUw2 : IUWSwingView
	{
		/// <summary>What the hand holds now (the screen's PLAYDATA.C reading): the kind, 0 to 2 a melee weapon by its skill,
		/// the fist's kind, or -1 for none; pbLefty the record's hand bit read with it.</summary>
		public delegate int KindInHand(out bool pbLefty);

		public enum StateEnum
		{
			Hidden,
			Drawing,
			Ready,
			Sheathing,

			/// <summary>A blow: 0 to 2 in setting[8].</summary>
			Swinging
		}

		/// <summary>A step each 32 PIT ticks: uw2 ui/PANELS.C:287 update_screen, the fast elements when now &gt;&gt; 5 changes.</summary>
		public const int StepPitTicks = UWStepGrid.StepPitTicks;

		/// <summary>One step's fine ticks of the session clock.</summary>
		public const int StepFineTicks = StepPitTicks * UWSessionClock.FineTicksPerTick;

		/// <summary>Records per hand in WEAP.DAT: uw2 ui/PANELS.C:569 off = ((1 - player-&gt;lefty) * 4 + weapid) * 0x61.</summary>
		public const int KindsPerHand = 4;

		/// <summary>The ready step: uw2 ui/PANELS.C:865-868 get_wfr, f + 0x1B drawing and sheathing, 0x1B ready.</summary>
		public const int ReadyStep = 0x1B;

		/// <summary>The draw's steps: uw2 ui/PANELS.C:624, 639 weap_frame = 3 to draw, sheathed at &gt;= 3.</summary>
		public const int DrawSteps = 3;

		/// <summary>What a step means to the blow: uw2 combat/COMBAT.C:722 frame &amp; 0xE0.</summary>
		public const int SwingFlagMask = 0xE0;

		/// <summary>A step the weapon may leave a swing on for ready: uw2 ui/PANELS.C:629.</summary>
		public const int LeadInFlag = 0x20;

		/// <summary>The hold's step, the charge runs: uw2 combat/COMBAT.C:731.</summary>
		public const int HoldFlag = 0x40;

		/// <summary>The step the blow lands: uw2 combat/COMBAT.C:779.</summary>
		public const int StrikeFlag = 0x80;

		/// <summary>A swing's steps in its row: uw2 ui/PANELS.C:862-870 get_wfr, setting[8] * 9 + f.</summary>
		public const int StepsPerSwing = 9;

		/// <summary>The fist's kind: uw2 game/PLAYDATA.C:381-384 load_weapon(3).</summary>
		public const int FistKind = 3;

		/// <summary>The melee skills that make kinds 0 to 2: uw2 game/PLAYDATA.C:376-379, the skill clamped to 3..5.</summary>
		public const int FirstSkill = 3;

		public const int LastSkill = 5;

		/// <summary>The hand's slot, Inventory[8 - lefty]: uw2 game/PLAYDATA.C:371.</summary>
		public const int RightHandSlot = 8;

		/// <summary>The gem's full step: uw2 ui/PANELS.C:445, p == 9 pulses between 9 and 10.</summary>
		public const int FullPowerStep = 9;

		/// <summary>The steps of a swing when the hand's kind has no pictures, a bow's, in every row: uw2 ui/PANELS.C:550
		/// idle[9], load_weapon(-1).</summary>
		public static readonly int[] IdleSteps = { 0x20, 0x21, 0x42, 0x63, 0x64, 0x65, 0x86, 0xA7, 0xE8 };

		private readonly IReadOnlyList<UWWeaponAnimations.Uw2Record> mORecords;

		public UWWeaponStepsUw2(IReadOnlyList<UWWeaponAnimations.Uw2Record> pORecords)
		{
			mORecords = pORecords;
		}

		public StateEnum State { get; private set; } = StateEnum.Hidden;

		/// <summary>weap_frame: the step within drawing, sheathing or the swing.</summary>
		public int Frame { get; private set; }

		/// <summary>The fine ticks gathered towards drawing's or sheathing's next step.</summary>
		public int FineTicks { get; private set; }

		/// <summary>The swing's steps on the original's 32-tick grid (UWStepGrid; cleanup plan 2 E5b, D32 - until then 32
		/// ticks counted from the press, the first step at once).</summary>
		private readonly UWStepGrid mOGrid = new UWStepGrid();

		/// <summary>The swing starts or goes on this frame: its steps from the grid's next border.</summary>
		private bool mbRestart;

		/// <summary>The kind the weapon was drawn with (do_weapload's weapid), -1 for none.</summary>
		public int Kind { get; private set; } = -1;

		/// <summary>The hand it was drawn with (lefty).</summary>
		public bool Lefty { get; private set; }

		/// <summary>The swing's row of steps: 0 slash, 1 bash, 2 stab (swing_kind, get_wfr).</summary>
		public int SwingRow { get; private set; }

		/// <summary>The swing stands at its hold until the button comes up.</summary>
		public bool IsHeld { get; private set; }

		/// <summary>Let go in the lead-in: on to the next step it can stop on, then ready.</summary>
		public bool IsGoingBack { get; private set; }

		public bool IsReady => State == StateEnum.Ready;

		public bool IsHidden => State == StateEnum.Hidden;

		public bool IsSwinging => State == StateEnum.Swinging;

		/// <summary>The flag bits of the swing's step (wframe[n] &amp; 0xE0), what player_attack reads; 0 before the first.</summary>
		public int SwingFlag
		{
			get
			{
				if (Frame < 0)
					return 0;

				if (Kind < 0)
				{
					int[] liIdle = IdleSteps;

					return liIdle[Frame < liIdle.Length - 1 ? Frame : liIdle.Length - 1] & SwingFlagMask;
				}

				UWWeaponAnimations.Uw2Record lORecord = SwingRecord;

				return lORecord != null ? lORecord.Steps[SwingStep] & SwingFlagMask : 0;
			}
		}

		/// <summary>The swing's step in the record: its row's nine, then the frame.</summary>
		public int SwingStep => (SwingRow * StepsPerSwing) + Frame;

		/// <summary>The record of the kind and hand drawn, null for none.</summary>
		public UWWeaponAnimations.Uw2Record SwingRecord
		{
			get
			{
				int liRecord = ((Lefty ? 0 : 1) * KindsPerHand) + Kind;

				return mORecords == null || Kind < 0 || liRecord >= mORecords.Count ? null : mORecords[liRecord];
			}
		}

		/// <summary>The step whose picture shows: the swing's, the ready one (also a swing's before its first step, get_wfr's
		/// 'f &lt; 0'), or drawing's and sheathing's from it.</summary>
		public int ShownStep => State == StateEnum.Swinging && Frame >= 0 ? SwingStep
			: State == StateEnum.Ready || State == StateEnum.Swinging ? ReadyStep
			: ReadyStep + (Frame > 0 ? Frame : 0);

		/// <summary>Where the swing stands by the step's flags (IUWSwingView): below the hold's the lead-in, 0x40 the hold,
		/// 0x80 the blow, the rest on the way.</summary>
		public UWSwingPoint Point
		{
			get
			{
				if (!IsSwinging)
					return UWSwingPoint.None;

				int liFlag = SwingFlag;

				return liFlag < HoldFlag ? UWSwingPoint.LeadIn
					: liFlag == HoldFlag ? UWSwingPoint.Hold
					: liFlag == StrikeFlag ? UWSwingPoint.Strike
					: UWSwingPoint.Release;
			}
		}

		/// <summary>The gem's step the attack shows (set_screen_frame(3, n)): 0 dark, the charge in steps, 9 full - the
		/// screen draws it, the full one pulsing (UWGameScreenUw2.PowerFrame).</summary>
		public int Power { get; private set; }

		public void ShowPower(int piStep)
		{
			Power = piStep < 0 ? 0 : piStep > FullPowerStep ? FullPowerStep : piStep;
		}

		/// <summary>The steps of the swing; a kind of none has the idle ones (load_weapon(-1)).</summary>
		private int fSwingTotal(UWWeaponAnimations.Uw2Record pORecord)
		{
			return Kind < 0 ? IdleSteps.Length : pORecord.FrameTotals[SwingRow];
		}

		/// <summary>A swing of this kind begins: the kind's row of steps.</summary>
		public void BeginSwing(AttackTypes peKind)
		{
			SwingRow = (int)peKind;
			Frame = -1;
			mbRestart = true;
			IsHeld = false;
			IsGoingBack = false;
			State = StateEnum.Swinging;
		}

		/// <summary>The swing ends here and the weapon stands ready.</summary>
		public void StopSwing()
		{
			if (State == StateEnum.Swinging)
				State = StateEnum.Ready;
		}

		/// <summary>The button came up on the hold: the swing goes on to its blow.</summary>
		public void ResumeSwing()
		{
			IsHeld = false;
			mbRestart = true;
		}

		/// <summary>Let go during the lead-in: the weapon goes on to the next step it can stop on, then ready.</summary>
		public void CancelSwing()
		{
			IsGoingBack = true;
			IsHeld = false;
		}

		/// <summary>
		/// One frame of the hand: piFineTicks of the session clock, pbFight the fight command wanted (drawn), pbModal a
		/// screen of its own in front (the swing stands), pfKindInHand asked only where adjust_weapon asks - when the hidden
		/// weapon is drawn, and while the ready one stands with the fight command (another kind sheathes it).
		/// </summary>
		public void Tick(int piFineTicks, bool pbFight, bool pbModal, KindInHand pfKindInHand)
		{
			mOGrid.Add(piFineTicks);

			if (mbRestart)
			{
				mOGrid.Restart();
				mbRestart = false;
			}

			if (State == StateEnum.Swinging)
			{
				fTickSwing(pbModal);

				return;
			}

			if (State == StateEnum.Hidden)
			{
				if (pbFight)
				{
					Kind = pfKindInHand(out bool lbLefty);
					Lefty = lbLefty;
					State = StateEnum.Drawing;
					Frame = DrawSteps;
					FineTicks = StepFineTicks;
				}
			}
			else if (State == StateEnum.Ready && (!pbFight || fOtherKind(pfKindInHand)))
			{
				State = StateEnum.Sheathing;
				Frame = -1;
				FineTicks = StepFineTicks;
			}

			FineTicks += piFineTicks;

			while (FineTicks >= StepFineTicks && (State == StateEnum.Drawing || State == StateEnum.Sheathing))
			{
				FineTicks -= StepFineTicks;

				if (State == StateEnum.Drawing && --Frame < 0)
					State = StateEnum.Ready;
				else if (State == StateEnum.Sheathing && ++Frame >= DrawSteps)
					State = StateEnum.Hidden;
			}

			if (State == StateEnum.Ready || State == StateEnum.Hidden)
				FineTicks = 0;
		}

		/// <summary>Another kind in the hand than the one drawn (the record's hand bit taken with it, as the screen did).</summary>
		private bool fOtherKind(KindInHand pfKindInHand)
		{
			int liKind = pfKindInHand(out bool lbLefty);

			Lefty = lbLefty;

			return liKind != Kind;
		}

		/// <summary>A step at each border of the grid, one at a time so that the strike's step is never skipped. The hold's
		/// step stops the weapon until the button comes up (fast_adjust cleared at the 0x40 step). It stands while a screen
		/// of its own is up, as the original's swing does in a conversation, and goes on at the next border after it.</summary>
		private void fTickSwing(bool pbModal)
		{
			UWWeaponAnimations.Uw2Record lORecord = SwingRecord;

			if (lORecord == null && Kind >= 0)
			{
				State = StateEnum.Ready;

				return;
			}

			if (pbModal)
			{
				mbRestart = true;

				return;
			}

			if (IsHeld || !mOGrid.Take())
				return;

			if (IsGoingBack && SwingFlag == LeadInFlag)
			{
				State = StateEnum.Ready;

				return;
			}

			Frame++;

			if (Frame > 0 && Frame >= fSwingTotal(lORecord))
			{
				State = StateEnum.Ready;

				return;
			}

			if (SwingFlag == HoldFlag)
			{
				if (IsGoingBack)
					State = StateEnum.Ready;
				else
					IsHeld = true;
			}
		}
	}
}
