using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>THE SECOND GAME'S PART OF A CONVERSATION (IUWConversationGame), after uw2 conv/CONVERSE.C's strt_converse and
    /// free_converse: a walking theme, the right panel held on its inventory, and at the end the schedules, the doors, the
    /// teleport and the cutscene the script left.</summary>
    public sealed class UWConversationUw2 : IUWConversationGame
    {
        private readonly UWSceneObjects _scene;

        public UWConversationUw2(UWSceneObjects scene)
        {
            UWClassicConversationRendererUw2 picture = new UWClassicConversationRendererUw2(scene);

            _scene = scene;
            Picture = picture;
            ModernArt = new UWConversationArtUw2(scene, picture);
        }

        public IUWConversationPicture Picture { get; }

        public IUWModernConversationArt ModernArt { get; }

        /// <summary>None: the picture reads the name and the head from the second game's record.</summary>
        public UWPlayerFile Player => null;

        public bool ReturnsWithEmptyScroll => false;

        public void Opened()
        {
            // The world's first walking theme while talking (strt_converse, CONVERSE.C:172; UW2 plan phase 5 part A).
            _scene.Audio.MusicUw2?.Walking(UWMusicSelectorUw2.PickFirst, true);

            // The game and the input stand (newscr(4)); the screen's loop lets them go the frame after the end.
            _scene.Controller.HoldForConversation(true);
        }

        /// <summary>free_converse: the music here, the rest the core (UWConversationEndUw2).</summary>
        public void Ended(UWConversationSession session, UWNpc partner)
        {
            // A walking theme by chance afterwards (free_converse, CONVERSE.C:235).
            _scene.Audio.MusicUw2?.Walking(UWMusicSelectorUw2.PickRandom);

            foreach (string call in session.RulesToCome)
                Debug.Log("[Session] The conversation called " + call + " (its rules come in phase 4).");

            foreach (string call in session.MissingFunctions)
                Debug.Log("[Session] The conversation called " + call + ", which is not built.");

            _scene.Session.ConversationEndUw2.Run(session, partner);
        }
    }
}
