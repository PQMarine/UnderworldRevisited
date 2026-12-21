namespace UWDataImport.UWData
{
	/// <summary>What the kind of a blow - overhead bash, slash, thrust - is read from when the
	/// weapon button goes down (IUWUiScheme.AttackKindSource; in the rules core since cleanup plan 2 E5d).</summary>
	public enum UWAttackKindSource
	{
		/// <summary>The pointer's third of the view window, and its column (the original's ninths).</summary>
		PointerThirdsInView,

		/// <summary>The view's pitch: looking up a bash, down a thrust, straight a slash.</summary>
		ViewPitch,

		/// <summary>The pointer's third of the whole screen (the view fills it).</summary>
		PointerThirdsOnScreen
	}

	/// <summary>
	/// WHAT THE ATTACK BUTTON DID THIS FRAME, the one input both games' attack reads (cleanup plan 2 phase E2, step E5-0,
	/// D34 per user 2026-12-09). Each game's input layer fills it from the devices (UWAttackScene.WriteInput into
	/// UWSessionAttack since G-f3d-2, over each game's seat) with the answers its attack asked the devices and the scheme for until then, one to one; the
	/// smoke run and the session trace fill it themselves (UWAttackFrameScript) to strike a real blow - the press, the charge, the
	/// release and the hit frame - which no automatic run could before. What the frame does with it stays each game's
	/// state (a conversation, a page of text, the cursor's item, the fight command); E5c gives both one controller over it.
	/// </summary>
	public struct UWAttackFrameInput
	{
		/// <summary>Column for 'no clicked column': the kind's middle one (UWPlayerAttackState.SetKind).</summary>
		public const int NoColumn = -1;

		/// <summary>The button went down this frame.</summary>
		public bool WentDown;

		/// <summary>The button is down.</summary>
		public bool Held;

		/// <summary>The button came up this frame.</summary>
		public bool WentUp;

		/// <summary>The press came from the pad (and not as the pad's pointer); read when it went down.</summary>
		public bool FromPad;

		/// <summary>Where the press went down aims at the world - the view window, or the modern world and not one of its
		/// windows; read when it went down.</summary>
		public bool AimsAtWorld;

		/// <summary>The pointer stands where a shot may go off on the release (the first game asks the scheme for a mouse
		/// press there, the second game's modern scheme anywhere).</summary>
		public bool PointerAimsAtWorld;

		/// <summary>The mouse buttons act in the world now (the first game's begin with the mouse).</summary>
		public bool PointerInWorld;

		/// <summary>The kind a blow begun now takes, by the scheme's source (the pointer's third or the view's pitch).</summary>
		public AttackTypes Kind;

		/// <summary>The clicked column (UWPlayerAttackState.ColumnOfThird), NoColumn where the scheme keeps the middle.</summary>
		public int Column;

		/// <summary>
		/// THE KIND AND THE COLUMN BY THE SCHEME'S SOURCE, once for both games (cleanup plan 2 E5d; each game's reader until
		/// then): the classic pointer's third of the view and its column - the original's ninths, the right column a third
		/// higher (resolve_attack's towhere / 3, combat C6); the modern free pointer's third of the screen (per user
		/// 2026-10-04; the second game took the view's pitch there until E5 candidate 4); the modern locked view's pitch
		/// (per user 2026-10-03), the session player's (UWSessionPlayer.ViewPitch). Fractions 0 the bottom or the left.
		/// </summary>
		public void AimBy(UWAttackKindSource peSource, float pfUpInView, float pfAcrossInView, float pfUpOnScreen, int piViewPitch)
		{
			Column = NoColumn;

			switch (peSource)
			{
				case UWAttackKindSource.PointerThirdsOnScreen:
					Kind = UWPlayerAttackState.KindOfThird(pfUpOnScreen);
					break;

				case UWAttackKindSource.ViewPitch:
					Kind = UWPlayerAttackState.KindOfViewPitch(piViewPitch);
					break;

				default:
					Kind = UWPlayerAttackState.KindOfThird(pfUpInView);
					Column = UWPlayerAttackState.ColumnOfThird(pfAcrossInView);
					break;
			}
		}
	}

	/// <summary>
	/// THE FRAME A RUN SCRIPTS in place of the devices (the smoke run, the session trace; E5-0): while set, both games read
	/// it instead of the devices, every frame the same until the run changes or clears it. Null in play. A class of its
	/// own: a static Nullable of the struct inside the struct does not load in the runtime.
	/// </summary>
	public static class UWAttackFrameScript
	{
		public static UWAttackFrameInput? Scripted;
	}
}
