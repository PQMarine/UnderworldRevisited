using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>THE FIRST GAME'S PART OF A CONVERSATION (IUWConversationGame): CONV.BYT as the frame, "Maps & Legends", and a level
    /// theme again afterwards.</summary>
    public sealed class UWConversationUw1 : IUWConversationGame
    {
        private readonly UWSceneObjects _scene;

        public UWConversationUw1(UWSceneObjects scene)
        {
            _scene = scene;
            ModernArt = new UWConversationArtUw1(scene);
        }

        private UWHudConversation Frame => _scene.GameUi.Conversation;

        public IUWConversationPicture Picture => Frame.Picture;

        public IUWModernConversationArt ModernArt { get; }

        public UWPlayerFile Player => _scene.Session.PlayerState.Record.FileUw1;

        public bool ReturnsWithEmptyScroll => true;

        public void Opened()
        {
            // THE WORLD STANDS STILL: in the original the conversation is a modal loop and the game
            // loop does not run until it returns - the palette cycling of the spell icons stops, the
            // water, the creatures, the weapon. One hold on the
            // game clock does all of that; the conversation runs on the unscaled clock.
            _scene.Holds.Hold(UWClockHolds.ConversationHold);
            Frame.SetConversationFrame(true);

            // Pointer free, movement and look off - but the inventory stays usable, as in the
            // original (trading). Without the lock the player would keep walking down the corridor
            // during the conversation.
            if (_scene.Scheme != null)
                _scene.Scheme.IsConversationOpen = true;

            // "Maps & Legends" plays during conversations (reference: conversationinitialisation).
            _scene.Audio.MusicUw1?.Request(UWMusicSelector.MapsAndLegendsTheme);
        }

        public void Ended(UWConversationSession session, UWNpc partner)
        {
            _scene.Holds.Release(UWClockHolds.ConversationHold);

            // Afterwards a level theme again (reference: conversationvm, end of conversation).
            _scene.Audio.MusicUw1?.PickLevelTheme();

            if (_scene.Scheme != null)
                _scene.Scheme.IsConversationOpen = false;

            Frame.SetConversationFrame(false);
        }
    }
}
