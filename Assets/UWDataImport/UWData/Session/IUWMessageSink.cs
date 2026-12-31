#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE LINES FOR THE MESSAGE SCROLL GO: the three calls the game's places make, and the presentations and hosts declare in their own
    /// words. UWMessageLog keeps the list; a
    /// presentation (IUWPresentation) is a sink with sounds, effects and cutscenes on top; a silent
    /// scope (UWSilentPresentation) drops the lines.
    /// </summary>
    public interface IUWMessageSink
    {
        /// <summary>A composed line for the message scroll; an empty one is dropped.</summary>
        void AddMessage(string message);

        /// <summary>A line of string block 1, our numbering; a missing entry adds nothing.</summary>
        void AddGeneralMessage(int index);

        /// <summary>A line of string block 1 as text, for messages assembled from pieces. Empty for
        /// a number that does not exist, and in a silent scope.</summary>
        string GetGeneralMessage(int index);
    }
}
