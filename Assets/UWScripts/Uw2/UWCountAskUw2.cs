using System;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// AskHowMany IN THE SECOND GAME (uw2 inv/INVPANEL.C:436): the first game's prompt (UWCountPrompt), its line in the scroll
    /// that is showing - the log's or a conversation's (UWMessageLog.SetPromptMessage). The count taken goes to what asked; Escape takes nothing. THE QUESTION
    /// IS THE SESSION'S (UWSessionPrompt.AskCount): the game and the input stand under it, as for the first game.
    /// </summary>
    public sealed class UWCountAskUw2
    {
        private UWInput Input => _screen.Scene.Input;

        private readonly UWGameScreenUw2 _screen;

        private readonly UWCountPrompt _prompt;

        /// <summary>The frame the prompt ended: the click that answered it does nothing else.</summary>
        private int _endedFrame = -1;

        public UWCountAskUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
            _prompt = new UWCountPrompt(screen.Scene);
        }

        private UWSceneUw2 Uw2 => _screen.Scene.Uw2;

        public bool IsAsking => _prompt.IsAsking;

        /// <summary>The prompt runs, or ended in this very frame: the game has no input.</summary>
        public bool IsBusy => _prompt.IsAsking || _endedFrame == Time.frameCount;

        /// <summary>
        /// Asks how many of a stack on the classic screen and gives the count taken to taken (a cancelled line answers nothing).
        /// False, with nothing asked, when a question stands already, for a single thing and on the modern scheme outside a
        /// conversation's trade: the bags have their own split box, E takes the whole.
        /// </summary>
        public bool Ask(UWObject item, Action<int> taken)
        {
            if (!(_screen.IsClassicShown || _screen.Scene.Screens.IsConversationOpen) || item == null || !item.IsStack)
                return false;

            _screen.Hud.MessageLog.StartCursor();

            return _prompt.Begin(item.StackCount, count =>
            {
                if (count > 0)
                    taken?.Invoke(count);
            });
        }

        /// <summary>Once a frame.</summary>
        public void Update()
        {
            if (!_prompt.IsAsking)
                return;

            UWCountPrompt.Outcome outcome = _prompt.Update();

            if (outcome == UWCountPrompt.Outcome.Running)
                return;

            _endedFrame = Time.frameCount;
            Input.Pointer.IsShown = true;
        }
    }
}
