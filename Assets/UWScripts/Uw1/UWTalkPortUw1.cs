using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>The first game's port of the talk (IUWTalkPort): the conversation screen (UWConversationScreen) and the look
    /// descriptions.</summary>
    public sealed class UWTalkPortUw1 : IUWTalkPort
    {
        private readonly UWSceneObjects _scene;

        public UWTalkPortUw1(UWSceneObjects scene)
        {
            _scene = scene;
        }

        public bool CanOpen => _scene.Conversation != null && !_scene.Screens.IsConversationOpen;

        /// <summary>newscr(4): the conversation screen with its holds (UWConversationScreen.Begin).</summary>
        public bool Open(UWNpc partner, int slot)
        {
            UWConversationScreen screen = _scene.Conversation;

            return screen != null && screen.Begin(partner, slot);
        }

        public string DescribeItem(UWObject item, int detail)
        {
            return item != null ? UWLookService.Of(_scene.Session).DescribeInventoryItem(item, detail) : null;
        }

        public bool ShowLookText(string text)
        {
            if (!_scene.Screens.IsConversationOpen)
                return false;

            _scene.Conversation.ShowLookText(text);

            return true;
        }
    }
}
