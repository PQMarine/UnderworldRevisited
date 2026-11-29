namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SAVE GAME'S NAME TYPED IN THE CLASSIC OPTIONS, BOTH GAMES' (cleanup plan 2 phase B step 11, cluster 16
	/// part 2, 2026-11-29): the line starts with the slot's name (for an empty slot "&lt;not used yet&gt;", as the
	/// originals hand it over), cut to the most characters; the first typed character replaces it as a whole, Backspace
	/// edits it instead; typing stops at the limit. Until then the first game's panel (UWHudOptions) and the second
	/// game's classic screen (UWGameScreenUw2) each carried this line. What stays the callers' is the rest of the prompt:
	/// where the line is shown, the keys, the save and its outcome (the second game saves an empty name as " ").
	///
	/// THE ONE POLICY: the second game's line refuses a backslash, which would start a colour code in its scroll
	/// (RefusesBackslash); the first game's takes it, as it always has. The characters arrive through UWTextEntry's
	/// filter, which stays the callers'.
	/// </summary>
	public sealed class UWSaveNameLine
	{
		public UWSaveNameLine(int piMaxLength, bool pbRefusesBackslash)
		{
			MaxLength = piMaxLength;
			RefusesBackslash = pbRefusesBackslash;
		}

		/// <summary>The most characters the line takes (the originals cut off anything longer).</summary>
		public int MaxLength { get; }

		/// <summary>A backslash is not taken (the second game's scroll reads it as a colour code).</summary>
		public bool RefusesBackslash { get; }

		/// <summary>The name typed so far.</summary>
		public string Text { get; private set; } = string.Empty;

		/// <summary>The slot's name still stands whole: the next typed character replaces it.</summary>
		public bool IsFresh { get; private set; }

		/// <summary>The line starts with the slot's name, cut to the limit, as a whole to be replaced.</summary>
		public void Begin(string psSlotName)
		{
			string lsName = psSlotName ?? string.Empty;

			Text = lsName.Length > MaxLength ? lsName.Substring(0, MaxLength) : lsName;
			IsFresh = true;
		}

		/// <summary>A typed character: the first replaces the slot's name; false when nothing changed (a refused
		/// backslash, the limit reached).</summary>
		public bool Type(char pcChar)
		{
			if (RefusesBackslash && pcChar == '\\')
				return false;

			if (IsFresh)
			{
				Text = string.Empty;
				IsFresh = false;
			}

			if (Text.Length >= MaxLength)
				return false;

			Text += pcChar;

			return true;
		}

		/// <summary>Backspace: the last character goes, and the name no longer stands whole.</summary>
		public void Backspace()
		{
			IsFresh = false;

			if (Text.Length > 0)
				Text = Text.Substring(0, Text.Length - 1);
		}
	}
}
