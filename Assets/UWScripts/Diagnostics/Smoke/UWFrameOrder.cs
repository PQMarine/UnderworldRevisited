using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// The order the rule loops run in, recorded: the loops that run rules are spread over some twenty Update and LateUpdate
    /// methods, and those without an execution order run in whatever order the engine gives them. The game tick gathers them
    /// in exactly the recorded order, so the smoke run records it: each rule loop marks itself at its first line, and over the
    /// run every pair of loops seen in one frame is counted - which came first, how often. If no pair was ever seen both ways
    /// round, the frames agree on ONE order and it is reported; else the pairs that disagree are.
    ///
    /// The session's tick marks its stages (UWProgramRun.MarkStage, in the recorded order), the presentation's late loops their
    /// own; while nothing is recorded nobody listens (UWProgramRun.StageMarked).
    /// </summary>
    internal sealed class UWFrameOrder
    {
        private readonly List<string> _names = new List<string>();

        private readonly Dictionary<string, int> _ids = new Dictionary<string, int>();

        /// <summary>The loops of the frame being recorded, each once, in the order of their first mark.</summary>
        private readonly List<int> _frameLoops = new List<int>();

        /// <summary>[a, b]: the frames in which a ran before b.</summary>
        private int[,] _before = new int[0, 0];

        /// <summary>The frames a loop ran in.</summary>
        private readonly List<int> _seen = new List<int>();

        private int _frame = -1;

        private int _frames;

        public void Begin()
        {
            _names.Clear();
            _ids.Clear();
            _frameLoops.Clear();
            _seen.Clear();
            _before = new int[0, 0];
            _frame = -1;
            _frames = 0;
        }

        /// <summary>A rule loop's first line: "Class.Method".</summary>
        public void Mark(string loop)
        {
            int now = Time.frameCount;

            if (now != _frame)
            {
                CloseFrame();
                _frame = now;
            }

            if (!_ids.TryGetValue(loop, out int id))
            {
                id = _names.Count;
                _names.Add(loop);
                _ids[loop] = id;
                _seen.Add(0);

                int[,] grown = new int[_names.Count, _names.Count];

                for (int a = 0; a < id; a++)
                    for (int b = 0; b < id; b++)
                        grown[a, b] = _before[a, b];

                _before = grown;
            }

            if (!_frameLoops.Contains(id))
                _frameLoops.Add(id);
        }

        private void CloseFrame()
        {
            if (_frameLoops.Count == 0)
                return;

            _frames++;

            for (int a = 0; a < _frameLoops.Count; a++)
            {
                _seen[_frameLoops[a]]++;

                for (int b = a + 1; b < _frameLoops.Count; b++)
                    _before[_frameLoops[a], _frameLoops[b]]++;
            }

            _frameLoops.Clear();
        }

        /// <summary>
        /// Ends the recording. oneOrder: no two loops were ever seen both ways round. The text is then the order (a loop
        /// before every loop it was seen before; two loops never seen in one frame stand as they were first met), each with
        /// the number of frames it ran in; else the pairs that disagree with their counts.
        /// </summary>
        public string End(out bool oneOrder, out int frames)
        {
            CloseFrame();
            frames = _frames;

            int count = _names.Count;
            StringBuilder text = new StringBuilder();

            oneOrder = true;

            for (int a = 0; a < count; a++)
            {
                for (int b = a + 1; b < count; b++)
                {
                    if (_before[a, b] == 0 || _before[b, a] == 0)
                        continue;

                    oneOrder = false;

                    if (text.Length > 0)
                        text.Append("; ");

                    text.Append(_names[a]).Append(" before ").Append(_names[b]).Append(" in ").Append(_before[a, b])
                        .Append(" frames, after it in ").Append(_before[b, a]);
                }
            }

            if (!oneOrder)
                return text.ToString();

            // One order: again and again the first loop met that no loop left stands before.
            List<int> left = new List<int>();

            for (int id = 0; id < count; id++)
                left.Add(id);

            while (left.Count > 0)
            {
                int next = -1;

                foreach (int candidate in left)
                {
                    bool free = true;

                    foreach (int other in left)
                    {
                        if (other != candidate && _before[other, candidate] > 0)
                        {
                            free = false;

                            break;
                        }
                    }

                    if (free)
                    {
                        next = candidate;

                        break;
                    }
                }

                // A ring through three or more loops, none of its pairs seen both ways: told, not sorted.
                if (next < 0)
                {
                    oneOrder = false;

                    return "the loops' order makes a ring without a pair seen both ways round";
                }

                left.Remove(next);

                if (text.Length > 0)
                    text.Append(", ");

                text.Append(_names[next]).Append(" (").Append(_seen[next]).Append(')');
            }

            return text.ToString();
        }
    }
}
