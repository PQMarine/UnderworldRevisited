#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE QUEST LOG NEEDS TO KNOW AND THE GAME DOES NOT KEEP (UWQuestFacts, GitHub issue 35): that a thing of the story was
    /// carried once, recognised or destroyed, and the events without a trace. By number alone; kept with each save in our
    /// UWR.json as the lines seen are (UWSeenLines), whether the log is switched on or not.
    /// </summary>
    public sealed class UWQuestNotes
    {
        public enum KindEnum
        {
            /// <summary>A thing carried once, by its object id.</summary>
            Held,

            /// <summary>A thing of the story destroyed as it should be (a Talisman burned in the volcano), by its object id.</summary>
            Destroyed,

            /// <summary>An event without a trace, by its number in the game's list (UWShrineRules.CupMantraEvent).</summary>
            Event,

            /// <summary>A thing the game has called by a name of its own, by its object id: the Lore check succeeded
            /// (UWLoreCheck), until then the Ring of Humility is an iron ring.</summary>
            Recognised
        }

        private readonly HashSet<(KindEnum Kind, int Number)> _notes = new HashSet<(KindEnum Kind, int Number)>();

        public bool Has(KindEnum kind, int number) => _notes.Contains((kind, number));

        public void Note(KindEnum kind, int number) => _notes.Add((kind, number));

        public int Count(KindEnum kind)
        {
            int count = 0;

            foreach ((KindEnum Kind, int Number) note in _notes)
                if (note.Kind == kind)
                    count++;

            return count;
        }

        /// <summary>The notes for UWR.json, each as "Held 10", in a fixed order.</summary>
        public string[] Export()
        {
            List<(KindEnum Kind, int Number)> notes = new List<(KindEnum Kind, int Number)>(_notes);

            notes.Sort();

            return notes.ConvertAll(note => note.Kind + " " + note.Number.ToString(CultureInfo.InvariantCulture)).ToArray();
        }

        /// <summary>The notes of UWR.json; what cannot be read is left out.</summary>
        public static UWQuestNotes Import(string[]? texts)
        {
            UWQuestNotes notes = new UWQuestNotes();

            foreach (string text in texts ?? new string[0])
            {
                string[] parts = (text ?? string.Empty).Split(' ');

                if (parts.Length == 2 && Enum.TryParse(parts[0], out KindEnum kind) && Enum.IsDefined(typeof(KindEnum), kind)
                    && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                    notes.Note(kind, number);
            }

            return notes;
        }
    }
}
