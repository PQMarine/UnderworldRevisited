using UnderworldRevisited.ModernUi;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHAT ONE GAME BRINGS TO THE CONVERSATION (UWConversationScreen runs it for both): its classic picture, the modern
    /// window's art, what goes with the opening and the end, and the few rules in which the two games differ. Made by the
    /// game's front end (IUWGameFrontEnd.CreateConversation).
    /// </summary>
    public interface IUWConversationGame
    {
        IUWConversationPicture Picture { get; }

        /// <summary>The modern window's pictures and names (UWModernConversation).</summary>
        IUWModernConversationArt ModernArt { get; }

        /// <summary>The player file the view takes the player's name and head from; null where the picture brings them.</summary>
        UWPlayerFile Player { get; }

        /// <summary>After the end the message scroll is empty, and the controls stay off until the game's picture is back.</summary>
        bool ReturnsWithEmptyScroll { get; }

        /// <summary>The conversation opens: the music, the game's stand, the frame.</summary>
        void Opened();

        /// <summary>The conversation is over, its picture gone: what the game does then.</summary>
        void Ended(UWConversationSession session, UWNpc partner);
    }
}
