#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Combination rules from "cmb.dat" (uw-formats.txt 6.4): which two items can be
    /// combined in the backpack into a third, e.g. pole and strong thread into a fishing
    /// pole.
    ///
    /// Three 16-bit words per rule - source 1, source 2, result. The lower 9 bits are
    /// the object id, the top bit of a source says whether that item is consumed in the
    /// process. At least one of the two is always consumed. Three zero words
    /// terminate the table.
    ///
    /// The order does not matter: the rule also applies when source 2 is used on
    /// source 1.
    /// </summary>
    public class UWObjectCombining
    {
        public struct Rule
        {
            public int FirstObjectId;

            public bool FirstIsConsumed;

            public int SecondObjectId;

            public bool SecondIsConsumed;

            public int ResultObjectId;
        }

        private const int ObjectIdMask = 0x1FF;

        private const int ConsumedFlag = 0x8000;

        private readonly List<Rule> _rules = new List<Rule>();

        public IReadOnlyList<Rule> Rules => _rules;

        public bool IsLoaded { get; private set; }

        public UWObjectCombining(string dataPath)
        {
            string file = Path.Combine(dataPath, "CMB.DAT");

            if (!File.Exists(file))
                return;

            byte[] data = File.ReadAllBytes(file);

            for (int offset = 0; offset + 5 < data.Length; offset += 6)
            {
                int first = data[offset] | (data[offset + 1] << 8);
                int second = data[offset + 2] | (data[offset + 3] << 8);
                int result = data[offset + 4] | (data[offset + 5] << 8);

                if (first == 0 && second == 0 && result == 0)
                    break;

                _rules.Add(new Rule
                {
                    FirstObjectId = first & ObjectIdMask,
                    FirstIsConsumed = (first & ConsumedFlag) != 0,
                    SecondObjectId = second & ObjectIdMask,
                    SecondIsConsumed = (second & ConsumedFlag) != 0,
                    ResultObjectId = result & ObjectIdMask
                });
            }

            IsLoaded = true;
        }

        /// <summary>Looks up the rule for two items, in any order.
        /// firstIsConsumed and secondIsConsumed refer to the order passed in,
        /// not to the order in the file.</summary>
        public bool TryCombine(int firstObjectId, int secondObjectId, out int resultObjectId,
            out bool firstIsConsumed, out bool secondIsConsumed)
        {
            foreach (Rule rule in _rules)
            {
                if (rule.FirstObjectId == firstObjectId && rule.SecondObjectId == secondObjectId)
                {
                    resultObjectId = rule.ResultObjectId;
                    firstIsConsumed = rule.FirstIsConsumed;
                    secondIsConsumed = rule.SecondIsConsumed;
                    return true;
                }

                if (rule.FirstObjectId == secondObjectId && rule.SecondObjectId == firstObjectId)
                {
                    resultObjectId = rule.ResultObjectId;
                    firstIsConsumed = rule.SecondIsConsumed;
                    secondIsConsumed = rule.FirstIsConsumed;
                    return true;
                }
            }

            resultObjectId = 0;
            firstIsConsumed = false;
            secondIsConsumed = false;
            return false;
        }
    }
}
