using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE VIEW'S BLACK (cleanup plan 2 phase E2 step E10a, 2026-12-12): what the originals do with fadeout3d, fadein3d and
	/// fill_FB over the 3D view - the move's short black (new_player_pos with NewPlyFade 3), the night's black and the colour
	/// flash - as one service of the view. Until E10a each game had its own: the first game's UWHudPictures (a blink and a
	/// night on coroutines, the night on the scaled clock), the second game's UWSleepUw2 (both on its loop). The engine's one
	/// implementation is UWViewBlack; each game gives it only the surface it draws on. A flow waits on it by its callbacks
	/// (the travel's black, the second game's death); E10c's flows on the world scheduler take it from here.
	/// </summary>
	public interface IUWViewBlack
	{
		/// <summary>
		/// The move's black: the view fades out, pfAtBlack runs after one frame shown fully black, the view fades back,
		/// pfAtEnd runs; the world takes no input meanwhile. False when the black is taken (another blink's action or end
		/// waits, or a black this game does not ride) or nothing can be shown: the caller acts at once.
		/// </summary>
		bool Blink(Action pfAtBlack, Action pfAtEnd);

		/// <summary>The night's black for pfSeconds (each game's look: the first game's hard, the second's with its fades).</summary>
		void Night(float pfSeconds);

		/// <summary>The night's black ends at once (a dream's cutscene takes its place).</summary>
		void EndNight();

		/// <summary>fill_FB: the view in one palette colour for pfSeconds, input left alone.</summary>
		void Flash(int piPaletteIndex, float pfSeconds);

		/// <summary>A night's black lies over the view.</summary>
		bool IsNight { get; }

		/// <summary>A blink has not yet reached its black: its action still waits.</summary>
		bool IsBlinking { get; }

		/// <summary>A move waits before it starts its own black (the travel's BlackBusy): a blink's action or end waits, or a
		/// black or flash runs that this game's moves do not ride.</summary>
		bool IsBusy { get; }

		/// <summary>How black the view is now, 0 to 1 (the flash aside).</summary>
		float Alpha { get; }
	}
}
