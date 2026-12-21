using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SESSION'S QUESTIONS (cleanup plan 2 G-f3e-4a, D174 (a); the count and the typed text since G-f3e-4b, D174 (b)):
	/// the original's blocking loops - wyorn, the yes or no question (the trap found on a look, the repair on the anvil),
	/// and wdialog, the typed answer ("Move how many?", AskHowMany; "Chant the mantra: ", mantra_advance). One stands at a
	/// time. The question, what follows the answer and the game's stand are the session's, in both games: an Ask opens it
	/// and holds the clock (UWClockHolds.QuestionHold), its answer closes it and hands the answer to the asker.
	///
	/// ONE RULE FOR THE PRESS THAT ANSWERED (G-f3e-4b, per user at the test of G-f3e-4a: after the count the second game
	/// swallowed the next click, the first game not): HoldsInput stands while a question is up, through the frame of its
	/// answer, and - when a mouse button answered - until every button is up (FrameBegins' pbButtonsHeld), so the press,
	/// its hold and its release do nothing more in the game, and the next press acts as any. The clock goes with it, at the
	/// first frame after. Until this step the first game's mantra held its input until the buttons were up, its count and
	/// question a frame long, and the second game's count and question held the input a frame long under their own names.
	///
	/// The windows only show the questions: the first game's prompt line, the second game's scroll and the modern boxes
	/// read the keys, buttons and pad presses (UWYesNoPrompt, UWCountPrompt, the mantra's UWPromptController) and answer
	/// here.
	/// </summary>
	public sealed class UWSessionPrompt
	{
		private readonly UWGameSession mOSession;

		/// <summary>The clock stands for a question (QuestionHold).</summary>
		private bool mbHeld;

		/// <summary>The session's frame the last question was answered in.</summary>
		private int miAnsweredFrame = -1;

		/// <summary>A mouse button answered the last question: the input stays held until every button is up.</summary>
		private bool mbWaitsForButtons;

		private Action<int> mFCounted;

		private Action<string> mFTyped;

		public UWSessionPrompt(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		// ------------------------------------------------- The yes or no question (wyorn)

		/// <summary>The question with its shown answer.</summary>
		public UWYesNoQuestion Question { get; } = new UWYesNoQuestion();

		/// <summary>A yes or no question stands.</summary>
		public bool IsAskingYesNo => Question.IsOpen;

		/// <summary>Asks: "Yes" preset, the game standing until the answer; pFAnswered gets it. False when a question is
		/// up already (the trap search and the repair ask only while none stands).</summary>
		public bool Ask(string psQuestion, Action<bool> pFAnswered)
		{
			if (IsAsking)
				return false;

			fHold();
			Question.Ask(psQuestion, pFAnswered);

			return true;
		}

		/// <summary>The answer: the question closes, then the asker runs (it may ask again at once). pbByButton: a mouse
		/// button gave it.</summary>
		public void Answer(bool pbYes, bool pbByButton = false)
		{
			if (!Question.IsOpen)
				return;

			fAnswered(pbByButton);
			Question.Answer(pbYes);
		}

		// ------------------------------------------------- The count (AskHowMany)

		/// <summary>The count typed: "Move how many?" with its number (the classic prompt's rules, UWCountInput).</summary>
		public UWCountInput Count { get; } = new UWCountInput(UWCountInput.ClassicPrompt);

		/// <summary>"Move how many?" stands.</summary>
		public bool IsCounting => Count.IsOpen;

		/// <summary>Asks how many of a stack of piMaximum ("1" preset); pFCounted gets the count taken, 0 for nothing.
		/// False when a question is up already.</summary>
		public bool AskCount(int piMaximum, Action<int> pFCounted)
		{
			if (IsAsking)
				return false;

			fHold();
			mFCounted = pFCounted;
			Count.Begin(piMaximum);

			return true;
		}

		/// <summary>The count's answer: piCount above 0 takes that many (at most the stack), 0 or less takes nothing (the
		/// cancel, a typed 0). The count closes, then the asker gets what was taken.</summary>
		public void AnswerCount(int piCount, bool pbByButton = false)
		{
			if (!Count.IsOpen)
				return;

			fAnswered(pbByButton);

			if (piCount > 0)
				Count.Commit(piCount);
			else
				Count.Cancel();

			int liTaken = piCount > 0 ? Count.TakenCount : 0;
			Action<int> lFCounted = mFCounted;

			mFCounted = null;
			lFCounted?.Invoke(liTaken);
		}

		// ------------------------------------------------- The typed text (wdialog: the mantra)

		/// <summary>A text is being typed.</summary>
		public bool IsTyping { get; private set; }

		/// <summary>The words before the typed text ("Chant the mantra: ").</summary>
		public string TextPrompt { get; private set; } = string.Empty;

		/// <summary>The text typed so far.</summary>
		public string Text { get; private set; } = string.Empty;

		/// <summary>The most letters the text takes.</summary>
		public int TextLimit { get; private set; }

		/// <summary>Asks for a text of at most piLimit letters after psPrompt; pFTyped gets it. False when a question is up
		/// already.</summary>
		public bool AskText(string psPrompt, int piLimit, Action<string> pFTyped)
		{
			if (IsAsking)
				return false;

			fHold();
			mFTyped = pFTyped;
			TextPrompt = psPrompt ?? string.Empty;
			TextLimit = piLimit;
			Text = string.Empty;
			IsTyping = true;

			return true;
		}

		/// <summary>A letter typed: kept while the text has room.</summary>
		public void Type(char pcLetter)
		{
			if (IsTyping && Text.Length < TextLimit)
				Text += pcLetter;
		}

		/// <summary>Backspace: the last letter goes.</summary>
		public void Backspace()
		{
			if (IsTyping && Text.Length > 0)
				Text = Text.Substring(0, Text.Length - 1);
		}

		/// <summary>The text's answer: pbEmpty answers with nothing typed (the classic Escape, which the original answers
		/// with the empty text); the asker gets the text. pbByButton: a mouse button ended it.</summary>
		public void AnswerText(bool pbEmpty = false, bool pbByButton = false)
		{
			if (!IsTyping)
				return;

			if (pbEmpty)
				Text = string.Empty;

			string lsText = Text;
			Action<string> lFTyped = mFTyped;

			fEndText(pbByButton);
			lFTyped?.Invoke(lsText);
		}

		/// <summary>The text dropped: the asker hears nothing (the modern box's Cancel).</summary>
		public void DropText(bool pbByButton = false)
		{
			if (IsTyping)
				fEndText(pbByButton);
		}

		private void fEndText(bool pbByButton)
		{
			fAnswered(pbByButton);
			IsTyping = false;
			mFTyped = null;
			Text = string.Empty;
		}

		// ------------------------------------------------- One question, one hold

		/// <summary>A question stands, of whatever kind.</summary>
		public bool IsAsking => Question.IsOpen || Count.IsOpen || IsTyping;

		/// <summary>The game's input is the question's: while one stands, through the frame of its answer, and after an
		/// answer given by a mouse button until every button is up.</summary>
		public bool HoldsInput => IsAsking || mOSession.Frame == miAnsweredFrame || mbWaitsForButtons;

		/// <summary>The mouse buttons are still the answer's (the press that answered is held or not yet let go).</summary>
		public bool WaitsForButtons => mbWaitsForButtons;

		private void fHold()
		{
			if (mbHeld)
				return;

			mbHeld = true;
			UWClockHolds.Hold(UWClockHolds.QuestionHold);
		}

		private void fAnswered(bool pbByButton)
		{
			miAnsweredFrame = mOSession.Frame;

			if (pbByButton)
				mbWaitsForButtons = true;
		}

		/// <summary>A frame begins (UWGameSession.BeginFrame): with every button up an answer's buttons are let go; a hold
		/// whose question was answered in an earlier frame and whose buttons are up goes.</summary>
		internal void FrameBegins(bool pbButtonsHeld)
		{
			if (mbWaitsForButtons && !pbButtonsHeld)
				mbWaitsForButtons = false;

			if (mbHeld && !IsAsking && mOSession.Frame > miAnsweredFrame && !mbWaitsForButtons)
			{
				mbHeld = false;
				UWClockHolds.Release(UWClockHolds.QuestionHold);
			}
		}
	}
}
