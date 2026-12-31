using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE CLASSIC PICTURE OF A CONVERSATION, one per game (UWClassicConversationRenderer, UWClassicConversationRendererUw2):
    /// what the original's conversation screen shows of the view UWConversationScreen runs, and where its trade slots lie. The
    /// texts on it are drawn alike for both (Text). It is drawn in the modern scheme too, unseen, so a change of the scheme
    /// shows it as it stands.
    /// </summary>
    public interface IUWConversationPicture
    {
        /// <summary>A conversation opens: the screen (built once), the portraits, the names and the trade slots.</summary>
        void Open(DataImport data, UWConversationView view, UWNpc partner, int slot);

        /// <summary>The conversation is over: the screen goes.</summary>
        void Close();

        /// <summary>The history and the answers' scroll of the conversation open.</summary>
        UWClassicConversationText Text { get; }

        /// <summary>The vine edges at the view's frame.</summary>
        void ApplyEdges(UWConversationView view);

        /// <summary>The trade's version the slots show, -1 for none.</summary>
        int TradeVersionShown { get; }

        /// <summary>The traded things, their counts and the marks.</summary>
        void DrawTrade(UWConversationView view);

        /// <summary>The trade slot under a screen point, the partner's (npc) or the player's.</summary>
        bool TryGetTradeSlotAt(Vector2 pointer, out bool npc, out int slot);

        /// <summary>switch_pic: another partner's portrait and name (UWConversationView.PendingPicture).</summary>
        void SwitchPartner(int portrait);
    }
}
