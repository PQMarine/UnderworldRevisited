using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's line under a learned mantra or spell: where the character learned it (UWKnowledge,
    /// GitHub issue 19).</summary>
    public static class UWHelpKnowledge
    {
        public static string SourceText(UWKnowledge.Entry entry)
        {
            switch (entry.Source)
            {
                case UWKnowledge.SourceEnum.Book: return UWText.T("help.knowledge.from_book");
                case UWKnowledge.SourceEnum.Writing: return UWText.T("help.knowledge.from_writing");
                case UWKnowledge.SourceEnum.Talk:
                    // The talking door, a brilliant mage once ("Door" is accepted as well).
                    if (entry.Who == UWKnowledgeSources.DoorWho || entry.Who == "Door")
                        return UWText.T("help.knowledge.from_door");

                    return string.IsNullOrEmpty(entry.Who) ? UWText.T("help.knowledge.from_talk") : UWText.F("help.knowledge.from_named", entry.Who);
                case UWKnowledge.SourceEnum.Chant: return UWText.T("help.knowledge.from_chant");
                case UWKnowledge.SourceEnum.Cast: return UWText.T("help.knowledge.from_cast");
                default: return string.Empty;
            }
        }
    }
}
