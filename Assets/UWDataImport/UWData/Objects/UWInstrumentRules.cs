#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE NOTES OF AN INSTRUMENT AND THE CUP OF WONDER, per UW.EXE (SpawnCupOfWonder_seg014_14C3; play_instrument
    /// and play_cup_tune, UnderworldExhumed sound/SOUND.C):
    ///   Notes      keys 1-9 and 0 from the table at dseg_166: 60 62 64 65 67 69 71 72 74 76 (C D E F G A B C D E)
    ///   Memory     every note goes into a ring of 16 places, starting from the first note
    ///   Cup        only with the flute, on level 3, at most 2 tiles away from 24/45, as long as the cup has not appeared
    ///              yet: the first nine notes equal "@CA&gt;@GHGC" (64 67 65 62 64 71 72 71 67, keys 3 5 4 2 3 7 8 7 5). Then
    ///              the cup lies in the hand, "An object appears in the air and falls into your hand...", and PLAYER.DAT 0x60
    ///              bit 7 is set
    ///
    /// The second game keeps the ring too, but nothing reads it. The front end plays the sounds and reads the keys.
    /// </summary>
    public sealed class UWInstrumentRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.InstrumentRules).</summary>
        public UWInstrumentRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>String block 1 (our export; UW.EXE is one lower): "You play the instrument. ...".</summary>
        public const int StartMessage = 251;

        /// <summary>"You put the instrument down."</summary>
        public const int EndMessage = 252;

        /// <summary>"An object appears in the air and falls into your hand..."</summary>
        public const int CupMessage = 137;

        private const int CupRange = 2;

        private const int RingSize = 16;

        private static readonly int[] s_notes = { 60, 62, 64, 65, 67, 69, 71, 72, 74, 76 };

        private static readonly int[] s_cupMelody = { 64, 67, 65, 62, 64, 71, 72, 71, 67 };

        private readonly int[] _ring = new int[RingSize];

        private int _ringAt;

        private int _instrumentId;

        /// <summary>The note of a digit key: key 1 is the first, key 0 the tenth.</summary>
        public static int NoteOfDigit(int digit)
        {
            return s_notes[digit == 0 ? s_notes.Length - 1 : digit - 1];
        }

        /// <summary>An instrument is taken up: the notes begin anew.</summary>
        public void Begin(int instrumentId)
        {
            _instrumentId = instrumentId;
            _ringAt = 0;
            Array.Clear(_ring, 0, _ring.Length);
        }

        /// <summary>A note played goes into the ring.</summary>
        public void Play(int note)
        {
            _ring[_ringAt] = note;
            _ringAt = (_ringAt + 1) % RingSize;
        }

        /// <summary>
        /// The first game's instrument is put down: the cup's line stands alone (play_instrument returns before 0xFB when it
        /// appears), else "You put the instrument down.".
        /// </summary>
        public void End()
        {
            if (!TryCupOfWonder())
                _session.Presentation.AddGeneralMessage(EndMessage);
        }

        private bool TryCupOfWonder()
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (_instrumentId != UWItemUse.FluteObjectId || _session.Story.CupOfWonderFound
                || _session.World.LevelIndex != _session.Rules.Levels.CupOfWonder || motion == null)
                return false;

            if (Math.Abs((motion.Params.X >> 8) - _session.Rules.Story.Cup.TileX) > CupRange
                || Math.Abs((motion.Params.Y >> 8) - _session.Rules.Story.Cup.TileY) > CupRange)
                return false;

            for (int at = 0; at < s_cupMelody.Length; at++)
            {
                if (_ring[at] != s_cupMelody[at])
                    return false;
            }

            // CreateObj's fresh object with its picture, as place_new makes the cup (play_cup_tune, SOUND.C).
            UWObject? cup = _session.Data?.ObjectFactory.CreatePictured(UWObjectIds.CupOfWonder);

            if (cup == null)
                return false;

            cup.WasSpawned = true;

            // The pointer, else the backpack, else the feet, as every gift (IUWWorldObjects.GiveToHand).
            if (!_session.World.OwnWorld.Objects.GiveToHand(cup, false))
                return false;

            _session.Story.CupOfWonderFound = true;
            _session.Presentation.AddGeneralMessage(CupMessage);

            return true;
        }
    }
}
