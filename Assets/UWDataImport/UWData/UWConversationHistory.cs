using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE MODERN CONVERSATION'S HISTORY AS RICH TEXT IN PARTS, engine-free (cleanup plan 2 step F-i, 2026-12-15,
	/// D75 (a); until then UWModernConversation.fHistoryParts, which now gives the colours, a head's room and the heads
	/// and measures the parts): each speaker in its colour, the player's answers indented, a little room between the
	/// entries, the original's page marks gone (UWConversationLayout.WithoutPageBreaks) and what rich text would read as
	/// a tag escaped (UWRichText.Escape, B31). Built when lines came, the size or the look changed, not every frame.
	///
	/// THE PARTS (a player's report and screenshot, measured 2026-11-01): a text's mesh holds under 65000 vertices and
	/// the outline makes 30 of a letter, so one text ends at 2166 letters. Past them VertexHelper.FillMesh throws at every
	/// rebuild and the last mesh stays: nothing new showed for the rest of the conversation, and the scroll could not
	/// reach it (Vernix by his longest way: 1744 letters stood, 2449 did not). So a new part begins between two entries
	/// before PartLetters are passed. An entry has 395 at most, which the pseudo language makes about 1100.
	///
	/// A CHANGE OF SPEAKER (the second game's switch_pic) has no text: the new speaker's head instead, on a line of its
	/// height (the head's room the caller gives, by the face), counted as HeadLetters, its text following on the same
	/// part. A mark says in which part and after which text the head stands.
	/// </summary>
	public static class UWConversationHistory
	{
		/// <summary>A new part begins before this many letters would be passed.</summary>
		public const int PartLetters = 1500;

		/// <summary>The letters counted for a head: its text follows on the same part.</summary>
		public const int HeadLetters = 500;

		/// <summary>Where a head stands: its part and the part's text before it (line ends at its end trimmed).</summary>
		public struct Mark<THead>
		{
			public int Part;

			public string TextBefore;

			public THead Head;
		}

		/// <summary>The room between two entries at this text size: a line of a third of the size.</summary>
		public static string Gap(int piFontSize)
		{
			return "\n<size=" + Math.Max(2, piFontSize / 3) + "> </size>\n";
		}

		/// <summary>The letters of a text that count for a part's size: all but white space.</summary>
		public static int Letters(string psText)
		{
			int liLetters = 0;

			foreach (char lcChar in psText)
			{
				if (!char.IsWhiteSpace(lcChar))
					liLetters++;
			}

			return liLetters;
		}

		/// <summary>
		/// The first piLines of the lines as parts of rich text. pOHeadOf gives a picture's head (null: none, the change
		/// of speaker is left out), psHeadRoom the unseen line a head stands on, pOHexOf a line's colour ("#RRGGBB");
		/// pOMarks gets the heads' places, cleared first.
		/// </summary>
		public static List<string> Parts<THead>(IReadOnlyList<UWConversationSession.Line> pOLines, int piLines, int piFontSize,
			Func<int, THead> pOHeadOf, string psHeadRoom, Func<UWConversationSession.Line, string> pOHexOf, List<Mark<THead>> pOMarks)
			where THead : class
		{
			List<string> lOParts = new List<string>();
			StringBuilder lOText = new StringBuilder();
			string lsGap = Gap(piFontSize);
			bool lbUnderHead = false;
			int liLetters = 0;

			pOMarks.Clear();

			for (int liLine = 0; liLine < piLines && liLine < pOLines.Count; liLine++)
			{
				UWConversationSession.Line lOLine = pOLines[liLine];

				if (lOLine.Picture != 0)
				{
					THead lOHead = pOHeadOf(lOLine.Picture);

					if (lOHead != null)
					{
						fNextEntry(lOParts, lOText, ref liLetters, HeadLetters, lsGap);
						pOMarks.Add(new Mark<THead> { Part = lOParts.Count, TextBefore = lOText.ToString().TrimEnd('\n'), Head = lOHead });
						// An unseen letter, not a space: a last line of spaces does not count for the text's height,
						// and the newest head stood below the view until its text came.
						lOText.Append(psHeadRoom);
						lbUnderHead = true;
					}

					continue;
				}

				if (lOLine.Text == null)
					continue;

				string lsText = UWRichText.Escape(UWConversationLayout.WithoutPageBreaks(lOLine.Text));

				if (lsText.Length == 0)
					continue;

				int liEntry = Letters(lsText);

				if (lbUnderHead)
					lOText.Append('\n');
				else
					fNextEntry(lOParts, lOText, ref liLetters, liEntry, lsGap);

				liLetters += liEntry;
				lbUnderHead = false;

				string lsHex = pOHexOf(lOLine);

				if (lOLine.IsPlayer)
					lsText = "    " + lsText.Replace("\n", "\n    ");

				lOText.Append("<color=").Append(lsHex).Append('>').Append(lsText).Append("</color>");
			}

			lOParts.Add(lOText.ToString());

			return lOParts;
		}

		/// <summary>Before an entry: the gap to the last one, or a new part where it would pass PartLetters.</summary>
		private static void fNextEntry(List<string> pOParts, StringBuilder pOText, ref int piLetters, int piEntry, string psGap)
		{
			if (pOText.Length == 0)
				return;

			if (piLetters + piEntry <= PartLetters)
			{
				pOText.Append(psGap);

				return;
			}

			pOParts.Add(pOText.ToString());
			pOText.Clear();
			piLetters = 0;
		}
	}
}
