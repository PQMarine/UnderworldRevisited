using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHAT THE MODERN CONVERSATION STANDS ON, in both games: the running conversation's view (UWConversationScreen), the bags
    /// open and the panel on its Character tab for the trade, the pointer free meanwhile. The pictures and names are the game's
    /// (Art).
    /// </summary>
    public sealed class UWModernConversationHost
    {
        private static readonly string[] s_noChoices = new string[0];

        private readonly UWSceneObjects _scene;

        private UWModernUi Modern => _scene.Modern;

        private bool _freedPointer;

        private bool _openedBags;

        private bool _panelWasOpen;

        private UWModernPanel.TabEnum _panelTab;

        public UWModernConversationHost(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The session's data, null before a game's files are read.</summary>
        public DataImport Data => _scene.Session.World.Data;

        /// <summary>How the game's pictures are filtered, as the core says it (UWTextureFilter.ToUnity for a texture).</summary>
        public UWTextureLook.FilterEnum Filter => Modern.Session.Filter;

        public IUWModernConversationArt Art => _scene.Conversation.Game.ModernArt;

        /// <summary>A conversation runs and this scheme draws it.</summary>
        public bool IsTalking => Modern.IsTalking && OpenView != null;

        /// <summary>The conversation's view, null while none runs.</summary>
        public UWConversationView OpenView
        {
            get
            {
                UWConversationScreen screen = _scene.Conversation;

                return screen != null && screen.Session != null ? screen.View : null;
            }
        }

        /// <summary>How many of the view's Lines the history shows: what has come out of the waits.</summary>
        public int HistoryLines(UWConversationView view)
        {
            return view.LinesRevealed;
        }

        /// <summary>The answers that stand now, none while the text waits.</summary>
        public IReadOnlyList<string> ShownChoices(UWConversationView view)
        {
            return view.IsTextWaiting ? s_noChoices : view.Choices;
        }

        /// <summary>The room's right edge on the screen, left of what stands beside the conversation.</summary>
        public float RightEdge
        {
            get
            {
                float right = Screen.width;

                if (Modern.Panel != null && Modern.Panel.IsOpen)
                    right = Mathf.Min(right, Modern.Panel.LeftEdge);

                if (Modern.Bags != null)
                    right = Mathf.Min(right, Modern.Bags.LeftEdge);

                return right;
            }
        }

        /// <summary>The bags open, the panel on its Character tab, the pointer free - remembered, to
        /// give back at the end.</summary>
        public void Begin()
        {
            _freedPointer = !Modern.Pointer.IsFree;

            if (_freedPointer)
                Modern.Pointer.Free();

            UWModernBags bags = Modern.Bags;

            _openedBags = bags != null && !bags.IsOpen;

            if (_openedBags)
                bags.Open();

            UWModernPanel panel = Modern.Panel;

            if (panel != null)
            {
                _panelWasOpen = panel.IsOpen;
                _panelTab = panel.Tab;

                if (!panel.IsOpen || panel.Tab != UWModernPanel.TabEnum.Character)
                    panel.Open(UWModernPanel.TabEnum.Character);
            }
        }

        public void End()
        {
            UWModernBags bags = Modern.Bags;

            if (_openedBags && bags != null && bags.IsOpen)
                bags.Close();

            UWModernPanel panel = Modern.Panel;

            if (panel != null)
            {
                if (!_panelWasOpen && !_scene.Settings.ModernPanelPinned)
                    panel.Close();
                else if (_panelTab != UWModernPanel.TabEnum.Character)
                    panel.Open(_panelTab);
            }

            // Locked again only where the conversation freed it - the screen fades meanwhile and shows
            // the pointer until it is back (UWControlScheme.IsConversationOpen).
            if (_freedPointer)
                Modern.Pointer.Lock();

            _freedPointer = false;
            _openedBags = false;
        }
    }
}
