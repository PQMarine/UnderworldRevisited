#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The memory of conversations: per conversation slot the words its
    /// memory starts with - the imported game globals AND the private variables in which
    /// an NPC remembers what it has already said or what it was promised.
    ///
    /// DATA/BABGLOBS.DAT only gives the size per slot (slot, size, one word each), the
    /// savegame keeps the same sequence including values in BGLOBALS.DAT (slot, size, then
    /// size words). A new game starts with zeros.
    ///
    /// The reference (conversationvariables.ImportVariables) copies the words at the start
    /// of a conversation to addresses 0 through size minus one and then places the
    /// imported globals on top; at the end it writes the same addresses back.
    /// UWConversationSession does the same, so an NPC does not greet you as if for the first time.
    /// </summary>
    public class UWConversationGlobals
    {
        private readonly List<int> _order = new List<int>();

        private readonly Dictionary<int, int[]> _words = new Dictionary<int, int[]>();

        public bool IsLoaded { get; private set; }

        /// <summary>savegamePath null: a new game, everything zero.</summary>
        public UWConversationGlobals(string dataPath, string? savegamePath)
        {
            string? save = string.IsNullOrEmpty(savegamePath) ? null : Path.Combine(savegamePath, "BGLOBALS.DAT");

            if (save != null && File.Exists(save))
            {
                Load(File.ReadAllBytes(save), true);
                IsLoaded = _order.Count > 0;
            }

            if (_order.Count == 0)
            {
                string sizes = Path.Combine(dataPath, "BABGLOBS.DAT");

                if (File.Exists(sizes))
                {
                    Load(File.ReadAllBytes(sizes), false);
                    IsLoaded = _order.Count > 0;
                }
            }
        }

        private void Load(byte[] data, bool withValues)
        {
            int at = 0;

            while (at + 3 < data.Length)
            {
                int slot = data[at] | (data[at + 1] << 8);
                int size = data[at + 2] | (data[at + 3] << 8);

                at += 4;

                int[] words = new int[size];

                if (withValues)
                {
                    for (int index = 0; index < size && at + 1 < data.Length; index++, at += 2)
                        words[index] = data[at] | (data[at + 1] << 8);
                }

                if (!_words.ContainsKey(slot))
                    _order.Add(slot);

                _words[slot] = words;
            }
        }

        /// <summary>The words of a slot - the array itself, changes persist. Null
        /// if the slot has no memory.</summary>
        public int[]? GetWords(int slot)
        {
            int[] words;

            return _words.TryGetValue(slot, out words) ? words : null;
        }

        /// <summary>BGLOBALS.DAT as the original writes it: slot, size, words.</summary>
        public byte[] Serialize()
        {
            List<byte> bytes = new List<byte>();

            foreach (int slot in _order)
            {
                int[] words = _words[slot];

                UWBinary.Write16(bytes, slot);
                UWBinary.Write16(bytes, words.Length);

                foreach (int word in words)
                    UWBinary.Write16(bytes, word);
            }

            return bytes.ToArray();
        }
    }
}
