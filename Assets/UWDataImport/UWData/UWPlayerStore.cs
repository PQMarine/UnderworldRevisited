using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER STORE OF BOTH GAMES (cleanup plan 2 phase E step E11a-1, 2026-12-05; the second game's alone since step
	/// E3e, UWPlayerStoreUw2): PLAYER.DAT's record as the session holds it - the save's truth for everything the vitals do
	/// not run, and where the vitals' numbers are written back. Held by the session's player (UWSessionPlayer.Record), one
	/// for the session; File is null in a second-game session begun without a save until a character is made.
	///
	/// THE SECOND GAME: its record of 0x37D bytes is the truth for the quests, the X clocks, the automap's state, the
	/// Void, the moonstones, the death's record; its named readers and writers (UWPlayerRecordUw2 and the rules over it)
	/// take FileUw2. THE FIRST GAME (E11a-1): its record of 0xD2 bytes with the workspace, made from the UWPlayerData the
	/// session's player is (TakeFirstGame - a save's, the data folder's, a new character's); nothing reads it yet - the
	/// first game's live truth moves onto it in E11a-2 and E11a-3, and its save writes it in E11a-5. FileUw2 is null
	/// there, so no rule of the second game reads the first game's bytes.
	///
	/// WHAT IT ADDS TO THE RECORD: one owner that says when the record is another one (Replace, TakeFirstGame), so the
	/// vitals start anew from the announcement and need not compare the record every frame; and the character as the
	/// rules read one, once for a record.
	///
	/// NOT CLEARED WITH THE SCENE (UWSessionPlayer.Clear): the record outlives the level change's scene.
	/// </summary>
	public sealed class UWPlayerStore
	{
		/// <summary>The record, null without one - either game's.</summary>
		public UWPlayerFile File { get; private set; }

		/// <summary>The record when it is the second game's, else null: what the second game's rules read.</summary>
		public UWPlayerFile FileUw2 => File != null && File.Game == UWGame.Uw2 ? File : null;

		/// <summary>File when it is the first game's record, else null (phase E step E11a-3): the quest flags, variables and
		/// story flags of UWGameSession live in it.</summary>
		public UWPlayerFile FileUw1 => File != null && File.Game == UWGame.Uw1 ? File : null;

		/// <summary>The record is another one (not raised for the same record handed in again).</summary>
		public event Action Replaced;

		/// <summary>The record from now on: a save's, a new character's, or the one a save without a record made.</summary>
		public void Replace(UWPlayerFile pOFile)
		{
			if (pOFile == File)
				return;

			File = pOFile;
			mOCharacter = null;
			Replaced?.Invoke();
		}

		/// <summary>
		/// THE FIRST GAME'S CHARACTER AND RECORD (E11a-1): the session's player is pOPlayer (a save's, the data folder's,
		/// a new character's - UWGameSession.Player), and the record is made from the bytes it was read from
		/// (UWPlayerData.PlainBytes, enciphered with the key the game writes). Nothing without a player or its bytes.
		/// </summary>
		public void TakeFirstGame(UWPlayerData pOPlayer)
		{
			if (pOPlayer == null)
				return;

			CharacterUw1 = pOPlayer;

			byte[] lyPlain = pOPlayer.PlainBytes;

			Replace(lyPlain != null ? UWPlayerFile.Read(UWPlayerData.Encrypt(lyPlain, UWPlayerData.KeyFor(lyPlain)), UWGame.Uw1) : null);

			// What the game changes on the character during play is the record's from now on (E11a-2).
			pOPlayer.UseRecord(File);
		}

		/// <summary>
		/// THE FIRST GAME'S CHARACTER (phase E step E11a-2, in place of DataImport.Session.PlayerState.Record.CharacterUw1): the session's UWPlayerData
		/// - a save's, the data folder's, a new character's -, null in the second game. Its rune bag, incense counter and
		/// load's limit are the live record's (UWPlayerData.UseRecord); the name, the class, the body and the sex are read
		/// from it, as the second game's from Character.
		/// </summary>
		public UWPlayerData CharacterUw1 { get; private set; }

		private UWPlayerData mOCharacter;

		/// <summary>The character as the record held it when first asked after a Replace - the name, the class, the body
		/// and the numbers the sheets show beside the live vitals: the first game's the session's UWPlayerData itself, the
		/// second game's UWPlayerData.FromSecondGame; an empty one without a record. Read once for a record.</summary>
		public UWPlayerData Character => CharacterUw1 ?? mOCharacter ?? (mOCharacter = ReadCharacter());

		/// <summary>The character as the record holds it now, read anew - what the vitals start from.</summary>
		public UWPlayerData ReadCharacter()
		{
			if (File != null && File.Game == UWGame.Uw1)
				return UWPlayerData.FromPlain(UWPlayerData.Decrypt(File.ToBytes()));

			return UWPlayerData.FromSecondGame(File);
		}

		/// <summary>
		/// THE DRAWN WEAPON (cleanup plan 2, phase E step E5e): the record's bit, as the original keeps it (player->drawn - the
		/// first game's bit 1 of byte 0x5F, the second game's bit 0 of 0x60), which pick_fightmode and punt_fightmode set and
		/// the creatures, the conversations (play_drawn) and the barter read. False without a record.
		/// </summary>
		public bool IsWeaponDrawn
		{
			get
			{
				if (FileUw1 != null)
					return UWPlayerRecordUw1.IsWeaponDrawn(FileUw1.Record);

				return FileUw2 != null && UWPlayerRecordUw2.IsWeaponDrawn(FileUw2);
			}
		}

		/// <summary>The weapon drawn or put away in the record (nothing without one).</summary>
		public void WriteWeaponDrawn(bool pbDrawn)
		{
			if (FileUw1 != null)
				UWPlayerRecordUw1.WriteWeaponDrawn(FileUw1.Record, pbDrawn);
			else if (FileUw2 != null)
				UWPlayerRecordUw2.WriteWeaponDrawn(FileUw2, pbDrawn);
		}

		/// <summary>The current session's second-game record, null without a session, a record or in the first game - the
		/// second game's readers' one way to it.</summary>
		public static UWPlayerFile CurrentFileUw2
		{
			get
			{
				UWGameSession lOSession = UWGameSession.Current;

				return lOSession != null ? lOSession.PlayerState.Record.FileUw2 : null;
			}
		}
	}
}
