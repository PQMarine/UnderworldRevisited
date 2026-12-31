using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// The modern interface's view of the message scroll and its questions (IUWModernMessages), one for both games: the scene's
    /// scroll (UWMessageLog) and prompts (UWPromptController).
    /// </summary>
    public sealed class UWModernMessages : IUWModernMessages
    {
        private readonly UWSceneObjects _scene;

        public UWModernMessages(UWSceneObjects scene)
        {
            _scene = scene;
        }

        public IReadOnlyList<string> Lines => _scene.Scroll.Lines;

        public IReadOnlyList<float> LineTimes => _scene.Scroll.LineTimes;

        public float Now => _scene.Scroll.Now;

        public long LinesSaid => _scene.Scroll.SaidCount;

        public long LinesCleared => _scene.Scroll.ClearedCount;

        /// <summary>[MORE] stands (the scroll's pending lines), not the input held until the buttons are up after the last page
        /// (UWMessageLog.HoldsInput): with that the modern scroll would keep [MORE] and a line less after the last
        /// page and show the text's end only on the release, which looks like a second page.</summary>
        public bool IsWaitingForPage => _scene.Scroll.IsWaitingForPage;

        public int PromptLine => _scene.Scroll.PromptLine;

        public bool ShowsPromptCursor => _scene.Prompts.ShowsTextCursor;

        public bool IsAskingYesNo => _scene.Prompts.IsAskingYesNo;

        public string YesNoQuestion => _scene.Prompts.YesNoQuestion;

        public void AnswerYesNo(bool yes)
        {
            _scene.Prompts.AnswerYesNo(yes);
        }

        /// <summary>Only the first game has shrines to chant at; the second game's session never asks for a mantra.</summary>
        public bool IsChanting => _scene.Prompts.IsChanting;

        public string MantraPrompt => _scene.Session.Prompt.TextPrompt;

        public string MantraText => _scene.Prompts.MantraText;

        public void FinishMantra(bool cancel)
        {
            _scene.Prompts.FinishMantra(cancel);
        }

        public bool IsPromptActive => _scene.Scroll.IsPromptActive;

        public void Say(string message)
        {
            _scene.Scroll.AddMessage(message);
        }

        /// <summary>A general sentence by the first game's number, which the windows name: the running game's own place of
        /// the same sentence (IUWTextVariant.GeneralMessage), nothing for one that has none there.</summary>
        public void SayGeneral(int index)
        {
            _scene.Scroll.AddMessage(General(index));
        }

        public string General(int index)
        {
            int own = _scene.Session.Game.Texts.GeneralMessage(index);

            return own >= 0 ? _scene.Session.Texts.General(own) : string.Empty;
        }
    }
}
