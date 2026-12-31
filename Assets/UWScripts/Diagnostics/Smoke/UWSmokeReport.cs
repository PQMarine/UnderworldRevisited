using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE SMOKE RUN'S REPORT: a line for each thing a step looked at (OK, FAIL, SKIP), the errors of the log, and how long
    /// each step took. The run has passed when nothing failed and the log holds no error.
    /// </summary>
    internal sealed class UWSmokeReport
    {
        private const int MostErrors = 30;

        private readonly List<string> _lines = new List<string>();

        private readonly List<string> _errors = new List<string>();

        private readonly List<string> _times = new List<string>();

        private int _failures;

        /// <summary>The errors the log got so far, those beyond the list too.</summary>
        public int ErrorCount { get; private set; }

        public bool HasPassed => _failures == 0 && _errors.Count == 0;

        public void Ok(string step, string detail)
        {
            _lines.Add("OK    " + step + (string.IsNullOrEmpty(detail) ? "" : " - " + detail));
            Debug.Log("[Smoke] OK " + step + " " + detail);
        }

        public void Fail(string step, string detail)
        {
            _failures++;
            _lines.Add("FAIL  " + step + (string.IsNullOrEmpty(detail) ? "" : " - " + detail));
            Debug.LogWarning("[Smoke] FAIL " + step + " " + detail);
        }

        public void Skip(string step, string why)
        {
            _lines.Add("SKIP  " + step + " - " + why);
        }

        /// <summary>What a step waited for in vain. No failure by itself: the step judges what it finds.</summary>
        public void Late(string step, string what, float seconds)
        {
            _lines.Add("LATE  " + step + " - " + what + ": not in " + seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s");
            Debug.LogWarning("[Smoke] LATE " + step + " " + what);
        }

        public void Shot(string name, string path)
        {
            _lines.Add("SHOT  " + name + " - " + path + " (" + Screen.width + "x" + Screen.height + ")");
        }

        /// <summary>How long a step of the plan took, in real seconds.</summary>
        public void Took(string step, float seconds)
        {
            _times.Add(seconds.ToString("0.0", CultureInfo.InvariantCulture).PadLeft(6) + " s  " + step);
        }

        /// <summary>A line of the log: errors, exceptions and failed assertions are kept, with the place the run was at.</summary>
        public void ReadLog(string text, string stack, LogType type, string place)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;

            ErrorCount++;

            if (_errors.Count < MostErrors)
                _errors.Add((place != null ? place + ": " : "") + type + ": " + text.Split('\n')[0] + (type == LogType.Exception ? " @ " + stack.Split('\n')[0] : ""));
            else if (_errors.Count == MostErrors)
                _errors.Add("(more errors left out)");
        }

        /// <summary>Written to a file; head is what stands above the result.</summary>
        public void Write(string path, string head, float seconds)
        {
            StringBuilder text = new StringBuilder(head);

            text.Append(string.Format("Result: {0} ({1} step(s) failed, {2} error(s) in the log, {3:F0} s)\n\n",
                HasPassed ? "PASSED" : "FAILED", _failures, _errors.Count, seconds));

            foreach (string line in _lines)
                text.Append(line).Append('\n');

            if (_errors.Count > 0)
            {
                text.Append("\nErrors in the log:\n");

                foreach (string error in _errors)
                    text.Append("  ").Append(error).Append('\n');
            }

            text.Append("\nTimes:\n");

            foreach (string time in _times)
                text.Append(time).Append('\n');

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text.ToString());
            }
            catch (Exception error)
            {
                Debug.LogError("[Smoke] The report could not be written: " + error.Message);
            }

            Debug.Log("[Smoke] Report: " + path);
        }
    }
}
