using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's port of the talk (IUWTalkPort): the conversation screen (UWConversationScreen) and the trade
    /// slot's look.</summary>
    public sealed class UWTalkPortUw2 : IUWTalkPort
    {
        private readonly UWSceneObjects _scene;

        public UWTalkPortUw2(UWSceneObjects scene)
        {
            _scene = scene;
        }

        public bool CanOpen => _scene.Conversation != null && !_scene.Screens.IsConversationOpen && _scene.Uw2.Screen != null;

        /// <summary>newscr(4): the conversation screen, and the game holds for it (UWConversationScreen.Begin).</summary>
        public bool Open(UWNpc partner, int slot)
        {
            UWConversationScreen screen = _scene.Conversation;

            return screen != null && screen.Begin(partner, slot);
        }

        /// <summary>
        /// A LOOK AT A THING IN THE TRADE AREA (BARTER.C: LookAt(obj, lore), with 1 + the Lore roll the session made): the look
        /// sentence at that detail, SpecialLook's line and a book's or scroll's reading (BookLook), said straight into the answer
        /// scroll, so they stand together there and nothing is left to return - the conversation prints nothing more. No
        /// checkTrap: BARTER.C does not search, inv_look does.
        /// </summary>
        public string DescribeItem(UWObject item, int detail)
        {
            if (item == null)
                return null;

            UWGameSession session = _scene.Session;

            _scene.Scroll.AddMessage(UWLookService.Of(session).DescribeInventoryItem(item, detail));

            string special = session.ItemDescriptions.SpecialLookLine(item);

            if (special != null)
                _scene.Scroll.AddMessage(special);

            session.CarriedUseUw2.ShowReading(session.Ports.Use, item, UWReadRulesUw2.Look(item));

            return null;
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
