#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What a save keeps of the quest log (UWQuestLog.Export), as the lines of our UWR.json.</summary>
    public sealed class UWQuestLogRecord
    {
        public UWQuestLogRecord(string[]? seenLines, string[]? notes, string[]? ticks, string[]? texts, bool isFromStart = false)
        {
            SeenLines = seenLines;
            Notes = notes;
            Ticks = ticks;
            Texts = texts;
            IsFromStart = isFromStart;
        }

        /// <summary>UWSeenLines.Export.</summary>
        public string[]? SeenLines { get; }

        /// <summary>UWQuestNotes.Export.</summary>
        public string[]? Notes { get; }

        /// <summary>UWQuestMarks.ExportTicks.</summary>
        public string[]? Ticks { get; }

        /// <summary>UWQuestMarks.ExportNotes.</summary>
        public string[]? Texts { get; }

        /// <summary>UWQuestLog.IsFromStart; false in a file written before the log.</summary>
        public bool IsFromStart { get; }
    }
}
