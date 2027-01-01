#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE PLAYER HAS MARKED IN THE QUEST LOG (GitHub issue 35): the entries ticked off by hand and a note of their own to
    /// each, by the entry's id (UWQuest.Id). The game knows nothing of them. Kept with each save in our UWR.json (UWHelpNotes),
    /// whether the log is switched on or not; a new character begins with none.
    /// </summary>
    public sealed class UWQuestMarks
    {
        private readonly HashSet<string> _ticked = new HashSet<string>(StringComparer.Ordinal);

        private readonly Dictionary<string, string> _notes = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool IsTicked(string questId) => _ticked.Contains(questId);

        public void SetTicked(string questId, bool isTicked)
        {
            if (isTicked)
                _ticked.Add(questId);
            else
                _ticked.Remove(questId);
        }

        /// <summary>The note as it was typed, empty for none.</summary>
        public string NoteOf(string questId) => _notes.TryGetValue(questId, out string? note) ? note : string.Empty;

        /// <summary>There is something to read in the note, not blanks alone.</summary>
        public bool HasNote(string questId) => !string.IsNullOrWhiteSpace(NoteOf(questId));

        public void SetNote(string questId, string? note)
        {
            if (string.IsNullOrEmpty(note))
                _notes.Remove(questId);
            else
                _notes[questId] = note;
        }

        // ------------------------------------------------- Kept with the save

        /// <summary>The ids of the entries ticked, for UWR.json, in a fixed order.</summary>
        public string[] ExportTicks()
        {
            List<string> ids = new List<string>(_ticked);

            ids.Sort(StringComparer.Ordinal);

            return ids.ToArray();
        }

        /// <summary>The notes for UWR.json, each as its entry's id, a blank and the text; blank ones are left out.</summary>
        public string[] ExportNotes()
        {
            List<string> texts = new List<string>();

            foreach (KeyValuePair<string, string> note in _notes)
                if (HasNote(note.Key))
                    texts.Add(note.Key + " " + note.Value);

            texts.Sort(StringComparer.Ordinal);

            return texts.ToArray();
        }

        /// <summary>The marks of UWR.json; what cannot be read is left out.</summary>
        public static UWQuestMarks Import(string[]? ticks, string[]? notes)
        {
            UWQuestMarks marks = new UWQuestMarks();

            foreach (string id in ticks ?? new string[0])
                if (!string.IsNullOrWhiteSpace(id))
                    marks.SetTicked(id, true);

            foreach (string text in notes ?? new string[0])
            {
                string read = text ?? string.Empty;
                int blank = read.IndexOf(' ');

                if (blank > 0)
                    marks.SetNote(read.Substring(0, blank), read.Substring(blank + 1));
            }

            return marks;
        }
    }
}
