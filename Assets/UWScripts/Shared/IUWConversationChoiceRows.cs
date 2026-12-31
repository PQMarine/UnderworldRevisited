using System.Collections.Generic;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The answers' click rows of a conversation's picture, in screen pixels: the classic scroll's (UWClassicConversationText) or
    /// the modern rows (UWModernConversation) - for the gamepad's stepping and the click that chooses.
    /// </summary>
    public interface IUWConversationChoiceRows
    {
        /// <summary>The answers' screen rectangles in their order; empty while none stand there.</summary>
        void GetChoiceRects(List<Rect> rects);

        /// <summary>The answer under a screen point, 1 for the first; 0 for none.</summary>
        int ChoiceAt(Vector2 pointer);
    }
}
