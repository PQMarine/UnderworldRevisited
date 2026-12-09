using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// The few pieces of world state that live neither in the level nor in the player's numbers but
	/// in PLAYER.DAT's flag bytes: the two endgame bits of 0x62, the Cup of Wonder, Key of Truth and
	/// orb bits of 0x60, the orb's mana of 0xB0 and the silver tree and moonstone nibbles of 0x5E.
	/// One set per session (UWGameSession.Story; cleanup step 2.7, 2026-10-14), seeded from a save
	/// game or a new character and read back by the save game writer. UWGameFlags forwards to the
	/// current session's set.
	///
	/// IN THE RECORD (phase E step E11a-3, 2026-12-05, D24 a): while the session holds the first game's PLAYER.DAT record
	/// (UWPlayerStore.FileUw1) every flag reads and writes its bits there (UWPlayerRecordUw1); without one (the second
	/// game, a session before its player) the set keeps them itself as before.
	/// </summary>
	public sealed class UWStoryFlags
	{
		private readonly Func<byte[]> mFRecord;

		private bool mbTalismansDestroyable;
		private bool mbGaramonBuried;
		private bool mbCupOfWonderFound;
		private bool mbKeyOfTruthGiven;
		private bool mbOrbDestroyed;
		private int miOrbManaBackup;
		private int miSilverTreeLevel;
		private int miMoonstoneLevel;

		/// <summary>A set that keeps its flags itself.</summary>
		public UWStoryFlags()
		{
		}

		/// <summary>A set over the record pFRecord gives while it gives one.</summary>
		public UWStoryFlags(Func<byte[]> pFRecord)
		{
			mFRecord = pFRecord;
		}

		private byte[] fRecord() => mFRecord != null ? mFRecord() : null;

		private bool fGetBit(int piOffset, int piBit, bool pbOwn)
		{
			byte[] lyRecord = fRecord();

			return lyRecord != null ? UWPlayerRecordUw1.GetBit(lyRecord, piOffset, piBit) : pbOwn;
		}

		/// <summary>Writes the bit into the record when there is one; returns whether there was.</summary>
		private bool fSetBit(int piOffset, int piBit, bool pbOn)
		{
			byte[] lyRecord = fRecord();

			if (lyRecord == null)
				return false;

			UWPlayerRecordUw1.SetBit(lyRecord, piOffset, piBit, pbOn);

			return true;
		}

		/// <summary>PLAYER.DAT 0x62 bit 2: talismans can be destroyed in the volcano.</summary>
		public bool TalismansDestroyable
		{
			get { return fGetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.TalismansDestroyableBit, mbTalismansDestroyable); }
			set
			{
				if (!fSetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.TalismansDestroyableBit, value))
					mbTalismansDestroyable = value;
			}
		}

		/// <summary>PLAYER.DAT 0x62 bit 3: Garamon is buried.</summary>
		public bool GaramonBuried
		{
			get { return fGetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.GaramonBuriedBit, mbGaramonBuried); }
			set
			{
				if (!fSetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.GaramonBuriedBit, value))
					mbGaramonBuried = value;
			}
		}

		/// <summary>PLAYER.DAT 0x60 bit 7: the Cup of Wonder has appeared (see UWInstrumentPlayer).</summary>
		public bool CupOfWonderFound
		{
			get { return fGetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.CupOfWonderBit, mbCupOfWonderFound); }
			set
			{
				if (!fSetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.CupOfWonderBit, value))
					mbCupOfWonderFound = value;
			}
		}

		/// <summary>PLAYER.DAT 0x60 bit 6: the Key of Truth has been handed over at the shrine and is
		/// not given a second time (UWShrineRules, the FANLO mantra).</summary>
		public bool KeyOfTruthGiven
		{
			get { return fGetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.KeyOfTruthBit, mbKeyOfTruthGiven); }
			set
			{
				if (!fSetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.KeyOfTruthBit, value))
					mbKeyOfTruthGiven = value;
			}
		}

		/// <summary>PLAYER.DAT 0x60 bit 5: Tybal's orb is destroyed (UWTybalOrbRules).</summary>
		public bool OrbDestroyed
		{
			get { return fGetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.OrbDestroyedBit, mbOrbDestroyed); }
			set
			{
				if (!fSetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.OrbDestroyedBit, value))
					mbOrbDestroyed = value;
			}
		}

		/// <summary>PLAYER.DAT 0xB0: the maximum mana kept aside in Tybal's lair (UWTybalOrbRules).</summary>
		public int OrbManaBackup
		{
			get { return fRecord() is byte[] lyRecord ? lyRecord[UWPlayerRecordUw1.OrbManaOffset] : miOrbManaBackup; }
			set
			{
				if (fRecord() is byte[] lyRecord)
					lyRecord[UWPlayerRecordUw1.OrbManaOffset] = (byte)(value & 0xFF);
				else
					miOrbManaBackup = value;
			}
		}

		/// <summary>Dungeon level (1-based) of the planted silver tree, 0 for none - PLAYER.DAT 0x5E,
		/// upper nibble.</summary>
		public int SilverTreeLevel
		{
			get { return fRecord() is byte[] lyRecord ? UWPlayerRecordUw1.SilverTreeLevel(lyRecord) : miSilverTreeLevel; }
			set
			{
				if (fRecord() is byte[] lyRecord)
					UWPlayerRecordUw1.SetSilverTreeLevel(lyRecord, value);
				else
					miSilverTreeLevel = value;
			}
		}

		/// <summary>Dungeon level (1-based) the moonstone lies on, 0 when unknown - PLAYER.DAT 0x5E,
		/// lower nibble (UWMoonstoneRules).</summary>
		public int MoonstoneLevel
		{
			get { return fRecord() is byte[] lyRecord ? UWPlayerRecordUw1.MoonstoneLevel(lyRecord) : miMoonstoneLevel; }
			set
			{
				if (fRecord() is byte[] lyRecord)
					UWPlayerRecordUw1.SetMoonstoneLevel(lyRecord, value);
				else
					miMoonstoneLevel = value;
			}
		}

		/// <summary>From a loaded save game or a new character; null clears everything.</summary>
		public void SeedFrom(UWPlayerData pOPlayer)
		{
			TalismansDestroyable = pOPlayer != null && pOPlayer.TalismansDestroyable;
			GaramonBuried = pOPlayer != null && pOPlayer.GaramonBuried;
			CupOfWonderFound = pOPlayer != null && pOPlayer.CupOfWonderFound;
			KeyOfTruthGiven = pOPlayer != null && pOPlayer.KeyOfTruthGiven;
			OrbDestroyed = pOPlayer != null && pOPlayer.OrbDestroyed;
			OrbManaBackup = pOPlayer != null ? pOPlayer.OrbManaBackup : 0;
			SilverTreeLevel = pOPlayer != null ? pOPlayer.SilverTreeLevel : 0;
			MoonstoneLevel = pOPlayer != null ? pOPlayer.MoonstoneLevel : 0;
		}
	}
}
