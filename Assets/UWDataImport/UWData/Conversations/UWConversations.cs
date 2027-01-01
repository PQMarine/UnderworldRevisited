#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The conversations from "cnv.ark" (uw-formats.txt chapter 7). Each conversation is
    /// not a dialogue tree but a PROGRAM: bytecode for a 16-bit machine with
    /// base pointer, stack pointer and a result register. Branches, loops,
    /// subroutines and calls into the game world are perfectly ordinary instructions in it.
    ///
    /// This class loads and disassembles the programs. It does NOT execute them - that would
    /// need the machine plus the roughly 40 built-in functions (see
    /// uw-formats.txt 7.6), which is a separate step. The benefit even without execution:
    /// one sees which conversation touches which game variables and functions - and
    /// exactly through those run things like the portcullis at the goblins, which in the original
    /// opens during a conversation.
    ///
    /// In uw1 the file is uncompressed; only the .ark files of uw2 are packed.
    /// </summary>
    public class UWConversations
    {
        public class Import
        {
            public string Name = string.Empty;

            /// <summary>For functions the call id, for variables the memory address.</summary>
            public int IdOrAddress;

            /// <summary>0x010F variable, 0x0111 imported function.</summary>
            public int ImportType;

            /// <summary>0x0000 no return value, 0x0129 number, 0x012B string.</summary>
            public int ReturnType;

            public bool IsFunction => ImportType == FunctionImportType;

            public override string ToString()
            {
                return string.Format("{0} {1} = {2}", IsFunction ? "func" : "var", Name, IdOrAddress);
            }
        }

        public class Conversation
        {
            /// <summary>The game whose cnv.ark it comes from: the slots mean other partners in each.</summary>
            public UWGame Game = UWGame.Uw1;

            /// <summary>Slot in cnv.ark, zero-based.</summary>
            public int Slot;

            /// <summary>String block the spoken texts come from.</summary>
            public int StringBlock;

            /// <summary>Memory slots for variables, including imported and
            /// private globals.</summary>
            public int MemorySlots;

            public List<Import> Imports = new List<Import>();

            /// <summary>The bytecode, one word per instruction or operand.</summary>
            public ushort[] Code = Array.Empty<ushort>();
        }

        public const int VariableImportType = 0x010F;

        public const int FunctionImportType = 0x0111;

        /// <summary>The names of the conversation partners are in string block 7.</summary>
        public const int PartnerNameStringBlock = 7;

        /// <summary>The docs give 16 as the offset. Here it is 17, because of the same
        /// offset that applies throughout the project: our parsed string blocks are one
        /// entry above the game's numbering (see GetObjectDescription with ObjectId + 1).
        /// Cross-check against the data: block 7 holds trade phrases up to index 17 ("an excellent
        /// deal..."), names start at 18 - Corby, Shak, Goldthirst. With 16, slot 1 lands on
        /// the phrase, with 17 on Corby.</summary>
        public const int PartnerNameOffset = 17;

        private readonly byte[] _data = Array.Empty<byte>();

        private readonly int[] _offsets = Array.Empty<int>();

        /// <summary>The second game's CNV.ARK (null for the first game's): its blocks compressed, each
        /// decoded when its conversation is first asked for.</summary>
        private readonly UWArk? _ark;

        private readonly Dictionary<int, Conversation> _cache = new Dictionary<int, Conversation>();

        public int SlotCount => _ark != null ? _ark.BlockCount : _offsets.Length;

        public bool IsLoaded { get; private set; }

        /// <summary>Size of the private variable area per conversation slot, from
        /// "babglobs.dat". These variables outlive the conversation - in them an
        /// NPC remembers what it has already said or what the player has promised it. On
        /// saving they end up in "bglobals.dat".</summary>
        private readonly Dictionary<int, int> _privateGlobalSizes = new Dictionary<int, int>();

        public int GetPrivateGlobalSize(int slot)
        {
            return _privateGlobalSizes.TryGetValue(slot, out int size) ? size : 0;
        }

        public int PrivateGlobalSlotCount => _privateGlobalSizes.Count;

        private void LoadPrivateGlobalSizes(string dataPath)
        {
            string file = Path.Combine(dataPath, "BABGLOBS.DAT");

            if (!File.Exists(file))
                return;

            byte[] data = File.ReadAllBytes(file);

            // Pairs of slot number and size. The values themselves are only in the
            // save game file, explicitly not here.
            for (int offset = 0; offset + 3 < data.Length; offset += 4)
            {
                int slot = data[offset] | (data[offset + 1] << 8);
                int size = data[offset + 2] | (data[offset + 3] << 8);

                _privateGlobalSizes[slot] = size;
            }
        }

        private readonly UWGame _game;

        /// <summary>The conversations of either game: the second
        /// game's CNV.ARK through UWArk (its layout, the blocks compressed), each block one conversation
        /// in the first game's format (Parse).</summary>
        public UWConversations(string dataPath, UWGame game)
        {
            _game = game;

            LoadPrivateGlobalSizes(dataPath);

            string file = Path.Combine(dataPath, "CNV.ARK");

            if (!File.Exists(file))
                return;

            if (game == UWGame.Uw2)
            {
                _ark = UWArk.Read(file, UWArk.LayoutEnum.Uw2);
                IsLoaded = true;

                return;
            }

            _data = File.ReadAllBytes(file);

            if (_data.Length < 2)
                return;

            int count = UWBinary.Read16OrZero(_data, 0);
            _offsets = new int[count];

            for (int index = 0; index < count; index++)
                _offsets[index] = (int)UWBinary.Read32OrZero(_data, 2 + (index * 4));

            IsLoaded = true;
        }

        /// <summary>Whether this slot is occupied at all - an offset of 0 means "no
        /// conversation".</summary>
        public bool HasConversation(int slot)
        {
            if (_ark != null)
                return slot >= 0 && slot < _ark.BlockCount && _ark.IsPresent(slot) && _ark.StoredLength(slot) > 0;

            return IsLoaded && slot >= 0 && slot < _offsets.Length && _offsets[slot] != 0;
        }

        /// <summary>String index of the partner name in string block 7.</summary>
        public static int GetPartnerNameIndex(int slot)
        {
            return slot + PartnerNameOffset;
        }

        public Conversation? GetConversation(int slot)
        {
            if (!HasConversation(slot))
                return null;

            if (_cache.TryGetValue(slot, out Conversation cached))
                return cached;

            Conversation result = Load(slot);
            _cache[slot] = result;

            return result;
        }

        private Conversation Load(int slot)
        {
            Conversation result = _ark != null ? Parse(_ark.ReadBlock(slot), 0, slot) : Parse(_data, _offsets[slot], slot);

            result.Game = _game;

            return result;
        }

        /// <summary>
        /// A conversation from its block at start in data: the first game's CNV.ARK read in place,
        /// or the second game's block decoded by UWArk (start 0; UW2 plan phase 1 step 6). Both games
        /// share the header and the code (Underworld Exhumed, docs/FORMATS.md "CNV.ARK").
        /// </summary>
        public static Conversation Parse(byte[] data, int start, int slot)
        {
            int cursor = start;

            Conversation result = new Conversation
            {
                Slot = slot
            };

            // 0x0000 and 0x0002 are unknown and constant according to the docs (0x0828 / 0x0000).
            int codeSize = UWBinary.Read16OrZero(data, cursor + 4);
            result.StringBlock = UWBinary.Read16OrZero(data, cursor + 10);
            result.MemorySlots = UWBinary.Read16OrZero(data, cursor + 12);
            int importCount = UWBinary.Read16OrZero(data, cursor + 14);

            cursor += 16;

            for (int index = 0; index < importCount; index++)
            {
                int nameLength = UWBinary.Read16OrZero(data, cursor);
                cursor += 2;

                StringBuilder name = new StringBuilder();

                for (int charIndex = 0; charIndex < nameLength; charIndex++)
                {
                    byte letter = data[cursor + charIndex];

                    if (letter != 0)
                        name.Append((char)letter);
                }

                cursor += nameLength;

                result.Imports.Add(new Import
                {
                    Name = name.ToString(),
                    IdOrAddress = UWBinary.Read16OrZero(data, cursor),
                    // cursor + 2 is always 1 according to the docs.
                    ImportType = UWBinary.Read16OrZero(data, cursor + 4),
                    ReturnType = UWBinary.Read16OrZero(data, cursor + 6)
                });

                cursor += 8;
            }

            result.Code = new ushort[codeSize];

            for (int index = 0; index < codeSize; index++)
                result.Code[index] = (ushort)UWBinary.Read16OrZero(data, cursor + (index * 2));

            return result;
        }
    }
}
