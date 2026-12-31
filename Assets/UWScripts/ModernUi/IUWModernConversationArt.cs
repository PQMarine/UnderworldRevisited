using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// ONE GAME'S PICTURES AND NAMES FOR THE MODERN CONVERSATION (UWModernConversation, through UWModernConversationHost):
    /// UWConversationArtUw1 and UWConversationArtUw2, made with the game's part of the conversation (IUWConversationGame).
    /// </summary>
    public interface IUWModernConversationArt
    {
        /// <summary>The trade's places on a side.</summary>
        int TradeSlots { get; }

        /// <summary>Whether portraits and things go through the palette shader (UWIconPalette).</summary>
        bool UsesIconPalette { get; }

        /// <summary>Changes when a portrait changed during the conversation.</summary>
        int PortraitVersion { get; }

        /// <summary>The player's name for the layout editor's preview ("Avatar" without one), and the portrait that
        /// goes with the character.</summary>
        string PreviewPlayerName { get; }

        int PreviewPlayerPortrait { get; }

        /// <summary>The preview's partner: its name and its head in CHARHEAD.GR (the first game's Shak at his forge, the
        /// second game's Lord British).</summary>
        string PreviewPartnerName { get; }

        int PreviewPartnerPortrait { get; }

        string PartnerName(UWConversationView view);

        string PlayerName(UWConversationView view);

        Texture2D Portrait(UWConversationView view, bool player);

        /// <summary>The head for a change of speaker in the history (switch_pic's number), null for none.</summary>
        Texture2D SpeakerPortrait(int picture);

        /// <summary>A thing's picture on a trade slot, null for none.</summary>
        Texture2D ItemPicture(UWObject item);

        /// <summary>A panel's back; variant keeps the large panels' clouds apart.</summary>
        Texture2D Leather(int width, int height, int variant);

        Texture2D SlotPicture();
    }
}
