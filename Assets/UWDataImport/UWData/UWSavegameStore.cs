using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// Writes a savegame slot from a snapshot of the game (P2 of the engine separation,
	/// 2026-09-17). The host (UWSavegameWriter) reads the camera position and the components into a
	/// Snapshot; everything that touches files lives here.
	///
	/// WHAT GOES IN
	///
	///   DESC           the typed-in name, raw ASCII text
	///   PLAYER.DAT     the session's record (quest flags, game variables, story flags, runes, vitals,
	///                  clock, spells) with the save's moment (attributes, skills, shelf, sound,
	///                  the kin alarm), position, heading, level and the inventory including contents
	///   LEV.ARK        the levels (tiles and objects), map notes and automap
	///   BGLOBALS.DAT   the memory of the conversations
	///
	/// INTO AN EMPTY SLOT the loaded savegame is copied first and then overwritten - the same base as
	/// when saving into its own slot. A NEWLY CREATED CHARACTER has no savegame: then LEV.ARK from the
	/// data folder and the PLAYER.DAT from character creation are the base, and the slot becomes the
	/// loaded state.
	///
	/// BACKUPS: the first write into a slot creates .bak copies. The slots are the original game's
	/// savegames.
	///
	/// SINCE 2026-10-14 (cleanup step 2.9) the writing itself is UWSaveCodec.Save, on the session;
	/// this class keeps the Snapshot the host fills, the description's encoding and Write as the
	/// entry for callers that hold a DataImport.
	/// </summary>
	public static class UWSavegameStore
	{
		public const int MaxDescriptionLength = 30;

		/// <summary>A folder name of a save: SAVE and what follows (SAVE1 to SAVE4, SAVE0, the names
		/// MoveSaveFolders gives a slot it could not put in its place). No folder of the image starts so.</summary>
		public static bool IsSaveFolderName(string psName)
		{
			return !string.IsNullOrEmpty(psName) && psName.StartsWith("SAVE", System.StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// THE SAVES OUT OF A FOLDER THAT IS MADE AGAIN (2026-12-06, a forum report of the second game started
		/// without an installation of its own): until then such a game's saves went into the extraction cache
		/// (GameData/UW2, or GameData/UW2-mods with packages), and the next extraction or package copy deleted the
		/// whole folder. Moves every save folder (IsSaveFolderName) of psFrom into psTo, nothing overwritten: a slot
		/// already there keeps its place and the moved one gets the name SAVEn-moved, SAVEn-moved2 and so on. Both
		/// folders lie on one drive (the user folder's, or the cache's own). Returns the names moved, as
		/// "SAVE1" or "SAVE1 -> SAVE1-moved".
		/// </summary>
		public static List<string> MoveSaveFolders(string psFrom, string psTo)
		{
			List<string> lOMoved = new List<string>();

			if (string.IsNullOrEmpty(psFrom) || string.IsNullOrEmpty(psTo) || !System.IO.Directory.Exists(psFrom))
				return lOMoved;

			foreach (string lsFolder in System.IO.Directory.GetDirectories(psFrom))
			{
				string lsName = System.IO.Path.GetFileName(lsFolder);

				if (!IsSaveFolderName(lsName))
					continue;

				System.IO.Directory.CreateDirectory(psTo);

				string lsTarget = System.IO.Path.Combine(psTo, lsName);
				string lsShown = lsName;

				for (int liTry = 1; System.IO.Directory.Exists(lsTarget) || System.IO.File.Exists(lsTarget); liTry++)
				{
					lsShown = lsName + "-moved" + (liTry > 1 ? liTry.ToString() : string.Empty);
					lsTarget = System.IO.Path.Combine(psTo, lsShown);
				}

				System.IO.Directory.Move(lsFolder, lsTarget);
				lOMoved.Add(lsShown == lsName ? lsName : lsName + " -> " + lsShown);
			}

			return lOMoved;
		}

		/// <summary>Everything the host collects before writing.</summary>
		public sealed class Snapshot
		{
			/// <summary>Zero-based index of the level the character is on.</summary>
			public int LevelIndex;

			/// <summary>Tile in the upper byte, position within the tile (0-255) in the lower one.</summary>
			public int PositionX;

			public int PositionY;

			/// <summary>Eighths of a zpos step, from the floor below the character.</summary>
			public int PositionZ;

			/// <summary>Full circle in 16 bits, 0 north, clockwise.</summary>
			public int Heading;

			/// <summary>The save's moment for the first game's record (phase E step E11a-5): the save writes the session's
			/// record with it (UWSavedStateUw1.WriteMoment, UWPlayerData.BuildSavedFile).</summary>
			public UWSavedStateUw1.Moment Moment;
		}

		/// <summary>Returns null on success, otherwise an error message. Since 2026-10-14 (cleanup
		/// step 2.9) the write is UWSaveCodec.Save on the game's session.</summary>
		public static string Write(DataImport pOData, string psSlotPath, Snapshot pOSnapshot, string psDescription)
		{
			if (pOData == null)
				return "No level loaded.";

			return UWSaveCodec.Save(pOData.Session, psSlotPath, new UWSaveCodecUw1(pOSnapshot), psDescription);
		}

		/// <summary>As in the original: printable ASCII only, at most thirty characters, no
		/// terminator - and since translation wave 2 (2026-10-26) the Latin-1 letters a language's save
		/// name may hold (UWLevel.IsLatin1Letter; the German umlauts and sharp s), as their byte. The
		/// original has no glyph for them (its fonts end at 0x7E) and shows such a name differently;
		/// an English name is written as before.</summary>
		public static byte[] EncodeDescription(string psDescription)
		{
			List<byte> lyResult = new List<byte>();

			if (!string.IsNullOrEmpty(psDescription))
			{
				foreach (char lcChar in psDescription)
				{
					if (lyResult.Count >= MaxDescriptionLength)
						break;

					if ((lcChar >= 0x20 && lcChar <= 0x7E) || UWLevel.IsLatin1Letter(lcChar))
						lyResult.Add((byte)lcChar);
				}
			}

			return lyResult.ToArray();
		}
	}
}
