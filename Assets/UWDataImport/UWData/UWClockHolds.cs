using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE WORLD'S HOLDS (cleanup plan 2, phase G step G-d1, 2026-12-18; decision D126 (a)): the named reasons the game
	/// world stands still, one engine-free set for the whole process - the main menu and the character creation hold
	/// before any session exists, and a scene start lets them all go (ReleaseAll). Until G-d1 the set was the Unity
	/// side's (UWGameClock), which still is the one writer: it forwards every Hold and Release here and lets the engine's
	/// time scale follow. The session's frame and tick (read here directly since G-f3a), the night's gates and the audio read it
	/// here.
	///
	/// Every pause is a named hold. The world stands while any hold exists and runs again when the last one is released -
	/// the paging hold ending under an open options panel leaves the world frozen.
	///
	/// TALKING sits beside the holds: a conversation is a modal loop in the original (the game loop stands until it
	/// returns), and its screen being open is a gate of its own the tick asks for - set by the two
	/// games' conversation screens as they open and close (until G-d1 two static flags of those screens).
	/// </summary>
	public static class UWClockHolds
	{
		public const string PagingHold = "paging";

		public const string OptionsHold = "options";

		public const string MainMenuHold = "main menu";

		public const string CharacterCreationHold = "character creation";

		public const string DeathHold = "death";

		/// <summary>The won game's end, in both games (the first game's victory, the second game's ending since E10b, which
		/// held DeathHold until then): the world is left (IsOutsideTheWorld).</summary>
		public const string VictoryHold = "victory";

		/// <summary>A conversation is a modal loop in the original: the game loop, and with it the palette cycling of the
		/// spell icons, the water, the creatures and the weapon, stands still until it returns (per user on the original,
		/// 2026-09-18).</summary>
		public const string ConversationHold = "conversation";

		/// <summary>Held from the scene start until a game is started - the player has no floor to stand on yet.</summary>
		public const string NoWorldHold = "no world";

		/// <summary>The session's questions (UWSessionPrompt): the yes or no question since cleanup plan 2 G-f3e-4a (D174
		/// (a)), "Move how many?" and the mantra since G-f3e-4b (D174 (b)) - wyorn's and wdialog's blocking loops, in both
		/// games (uw1 SCROLLIO.C:505-675); it goes at the first frame after the answer and once the buttons that gave it
		/// are up. The first game's prompts held "prompt" (U16, 2026-11-27) and the second game's its own "uw2 yes/no" and
		/// "uw2 count" until then.</summary>
		public const string QuestionHold = "question";

		/// <summary>The first game's full-screen map: the original's automap is a screen of its own whose dispatch row runs
		/// only AutoMap and automap_scr, not check_physics - no creature, door, flight or clock moves while it lies open
		/// (UnderworldExhumed uw1 game/UWEDIT.C:118-121; found in cleanup plan 2 W9, fixed on main 2026-12-02 per user).
		/// The second game's map holds the clock since its screen was built.</summary>
		public const string MapHold = "map";

		/// <summary>The black of a move to another place (new_player_pos with NewPlyFade 3: fadeout3d, the move, fadein3d,
		/// all inside the one call - the world stands for it; cleanup plan 2 E8c, D44). Held from the fade's start to its
		/// end (IUWTravelSeat.Black).</summary>
		public const string TravelHold = "travel";

		/// <summary>The night's black: the original's dream waits 0x180 ticks in a busy loop when no dream comes, and
		/// fadeout3d and fadein3d block as well (uw1 game/SKILLS.C:482-484, 540, 618-621) - the world stands for the whole
		/// black (cleanup plan 2 E10f, D53). Held exactly while a night's black runs, so it is also the night's gate (a
		/// second sleep is refused in it; G-d1, in place of asking the picture).</summary>
		public const string NightHold = "night";

		private static readonly HashSet<string> msHolds = new HashSet<string>();

		/// <summary>Whether any hold stands: the world does not run.</summary>
		public static bool IsHeld => msHolds.Count > 0;

		/// <summary>Whether a conversation's screen is open (the tick's IsTalking).</summary>
		public static bool IsTalking { get; private set; }

		/// <summary>Whether this hold stands.</summary>
		public static bool IsHeldBy(string psReason)
		{
			return msHolds.Contains(psReason);
		}

		/// <summary>Whether this hold and no other stands (the night's black lets a move it carries go on).</summary>
		public static bool IsHeldOnlyBy(string psReason)
		{
			return msHolds.Count == 1 && msHolds.Contains(psReason);
		}

		/// <summary>The holds standing, for a report.</summary>
		public static string HoldsText => string.Join(", ", msHolds);

		/// <summary>A screen outside the world is up - the main menu, the character creation, the victory, or no game yet:
		/// the world behind it stands, and what it keeps sounding (the water's rushing) goes quiet. The conversation, the
		/// options, a page and a prompt are modal loops inside the game and do not count.</summary>
		public static bool IsOutsideTheWorld => msHolds.Contains(MainMenuHold) || msHolds.Contains(CharacterCreationHold)
			|| msHolds.Contains(VictoryHold) || msHolds.Contains(NoWorldHold);

		/// <summary>A hold was taken or let go: the engine's time scale follows (UWGameClock). Since G-f3a the session's black
		/// holds the night here itself.</summary>
		public static event System.Action Changed;

		public static void Hold(string psReason)
		{
			msHolds.Add(psReason);
			Changed?.Invoke();
		}

		public static void Release(string psReason)
		{
			msHolds.Remove(psReason);
			Changed?.Invoke();
		}

		/// <summary>A fresh start: nothing from before may keep the world frozen. The talking flag stays the screens'
		/// (they clear it as they close or go with the scene).</summary>
		public static void ReleaseAll()
		{
			msHolds.Clear();
			Changed?.Invoke();
		}

		/// <summary>A conversation's screen opens or closes.</summary>
		public static void SetTalking(bool pbTalking)
		{
			IsTalking = pbTalking;
		}
	}
}
