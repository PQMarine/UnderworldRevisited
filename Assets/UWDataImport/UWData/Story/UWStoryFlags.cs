#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The few pieces of world state that live neither in the level nor in the player's numbers but
    /// in PLAYER.DAT's flag bytes: the two endgame bits of 0x62, the Cup of Wonder, Key of Truth and
    /// orb bits of 0x60, the orb's mana of 0xB0 and the silver tree and moonstone nibbles of 0x5E.
    /// One set per session (UWGameSession.Story), seeded from a save
    /// game or a new character and read back by the save game writer.
    ///
    /// IN THE RECORD: while the session holds the first game's PLAYER.DAT record
    /// (UWPlayerStore.FileUw1) every flag reads and writes its bits there (UWPlayerRecordUw1); without one (the second
    /// game, a session before its player) the set keeps them itself.
    /// </summary>
    public sealed class UWStoryFlags
    {
        private readonly Func<UWPlayerRecordUw1?>? _record;

        private bool _talismansDestroyable;
        private bool _garamonBuried;
        private bool _cupOfWonderFound;
        private bool _keyOfTruthGiven;
        private bool _orbDestroyed;
        private int _orbManaBackup;
        private int _silverTreeLevel;
        private int _moonstoneLevel;

        /// <summary>A set that keeps its flags itself.</summary>
        public UWStoryFlags()
        {
        }

        /// <summary>A set over the record record gives while it gives one.</summary>
        public UWStoryFlags(Func<UWPlayerRecordUw1?> record)
        {
            _record = record;
        }

        private UWPlayerRecordUw1? Record() => _record != null ? _record() : null;

        private bool GetBit(int offset, int bit, bool own)
        {
            UWPlayerRecordUw1? record = Record();

            return record != null ? record.GetBit(offset, bit) : own;
        }

        /// <summary>Writes the bit into the record when there is one; returns whether there was.</summary>
        private bool SetBit(int offset, int bit, bool on)
        {
            UWPlayerRecordUw1? record = Record();

            if (record == null)
                return false;

            record.SetBit(offset, bit, on);

            return true;
        }

        /// <summary>PLAYER.DAT 0x62 bit 2: talismans can be destroyed in the volcano.</summary>
        public bool TalismansDestroyable
        {
            get { return GetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.TalismansDestroyableBit, _talismansDestroyable); }
            set
            {
                if (!SetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.TalismansDestroyableBit, value))
                    _talismansDestroyable = value;
            }
        }

        /// <summary>PLAYER.DAT 0x62 bit 3: Garamon is buried.</summary>
        public bool GaramonBuried
        {
            get { return GetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.GaramonBuriedBit, _garamonBuried); }
            set
            {
                if (!SetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.GaramonBuriedBit, value))
                    _garamonBuried = value;
            }
        }

        /// <summary>PLAYER.DAT 0x60 bit 7: the Cup of Wonder has appeared (see UWInstrumentPlayer).</summary>
        public bool CupOfWonderFound
        {
            get { return GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.CupOfWonderBit, _cupOfWonderFound); }
            set
            {
                if (!SetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.CupOfWonderBit, value))
                    _cupOfWonderFound = value;
            }
        }

        /// <summary>PLAYER.DAT 0x60 bit 6: the Key of Truth has been handed over at the shrine and is
        /// not given a second time (UWShrineRules, the FANLO mantra).</summary>
        public bool KeyOfTruthGiven
        {
            get { return GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.KeyOfTruthBit, _keyOfTruthGiven); }
            set
            {
                if (!SetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.KeyOfTruthBit, value))
                    _keyOfTruthGiven = value;
            }
        }

        /// <summary>PLAYER.DAT 0x60 bit 5: Tybal's orb is destroyed (UWTybalOrbRules).</summary>
        public bool OrbDestroyed
        {
            get { return GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.OrbDestroyedBit, _orbDestroyed); }
            set
            {
                if (!SetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.OrbDestroyedBit, value))
                    _orbDestroyed = value;
            }
        }

        /// <summary>PLAYER.DAT 0xB0: the maximum mana kept aside in Tybal's lair (UWTybalOrbRules).</summary>
        public int OrbManaBackup
        {
            get { return Record() is UWPlayerRecordUw1 record ? record.Record[UWPlayerRecordUw1.OrbManaOffset] : _orbManaBackup; }
            set
            {
                if (Record() is UWPlayerRecordUw1 record)
                    record.Record[UWPlayerRecordUw1.OrbManaOffset] = (byte)(value & 0xFF);
                else
                    _orbManaBackup = value;
            }
        }

        /// <summary>Dungeon level (1-based) of the planted silver tree, 0 for none - PLAYER.DAT 0x5E,
        /// upper nibble.</summary>
        public int SilverTreeLevel
        {
            get { return Record() is UWPlayerRecordUw1 record ? record.SilverTreeLevel : _silverTreeLevel; }
            set
            {
                if (Record() is UWPlayerRecordUw1 record)
                    record.SetSilverTreeLevel(value);
                else
                    _silverTreeLevel = value;
            }
        }

        /// <summary>Dungeon level (1-based) the moonstone lies on, 0 when unknown - PLAYER.DAT 0x5E,
        /// lower nibble (UWMoonstoneRules).</summary>
        public int MoonstoneLevel
        {
            get { return Record() is UWPlayerRecordUw1 record ? record.MoonstoneLevel : _moonstoneLevel; }
            set
            {
                if (Record() is UWPlayerRecordUw1 record)
                    record.SetMoonstoneLevel(value);
                else
                    _moonstoneLevel = value;
            }
        }
    }
}
