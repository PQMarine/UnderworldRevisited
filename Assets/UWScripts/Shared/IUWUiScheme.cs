using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE INTERFACE SCHEME THE GAME LOGIC TALKS TO: one object through
    /// which the input order (UWWorldInputLoop), the prompts, the conversation, the waiting spell, the weapon, the item drag
    /// and the world use ask what the interface in force does - instead of testing the scheme
    /// themselves (UWSceneObjects.IsModernScheme) and branching. UWClassicUiScheme
    /// answers as the original's screen does, UWModernUiScheme as the modern HUD does; UWControlScheme
    /// swaps them on a scheme change (UWSceneObjects.UiScheme) and keeps the hand-over of an open menu.
    ///
    /// The decisions that need no engine are a table, UWUiSchemePolicy (engine-free, pinned by the
    /// self-check); the members here are the questions whose answer lies in the running interface -
    /// what is open, where the pointer is, what the scheme's windows take. Screen points and rects are
    /// Unity's (Vector2, Rect), as the parts they come from; everything else is a plain type, so a
    /// third front end (Unreal, SDL) implements the same questions.
    /// </summary>
    public interface IUWUiScheme
    {
        /// <summary>The scheme's decisions that need no engine (UWUiSchemePolicy.Classic or Modern).</summary>
        UWUiSchemePolicy Policy { get; }

        /// <summary>The lines of the message scroll in use now, which a long text pages by (UWMessageLogModel.TakePage):
        /// the classic box's five, the modern scroll's paper (UWModernScrollSize.Rows, three to nine), the modern message box's
        /// five (UWModernLayout.MessageLines).</summary>
        int ShownLogLines { get; }

        /// <summary>
        /// The width a long text is wrapped to for paging, in the font's pixels: the scroll in use now (a narrowed modern
        /// scroll would otherwise wrap each line again and a page would grow past it, its first lines scrolled away unread).
        /// classicWidth: the classic box's of the running game.
        /// </summary>
        int ShownLogWidth(int classicWidth);

        /// <summary>
        /// A long text wrapped as the scroll in use now shows it, for paging: the pixel font at ShownLogWidth - or, the modern
        /// message box shown, the box's own font and width (UWModernMessageBox.WrapForBox), because a page wrapped in the
        /// pixel font would grow to more rows in the box, which wraps again in its
        /// font. font and classicWidth: the running game's scroll font and classic box width.
        /// </summary>
        System.Collections.Generic.List<string> WrapShownLog(UWDataImport.UWData.UWFont font, string text, int classicWidth);

        /// <summary>The pointer was freed from the mouse look (UWModernPointer: the right button, R3,
        /// the bags); the classic scheme has no lock, its pointer was never freed.</summary>
        bool IsPointerUnlocked { get; }

        /// <summary>Whether a screen point lies on the interface rather than on the world: outside the
        /// classic view window, or on a window of the modern UI (UWModernUi.IsOverUi).</summary>
        bool IsPointerOverInterface(Vector2 at);

        /// <summary>Whether a screen point lies outside the world's view, where no world raycast is
        /// made: outside the classic view window; never in the modern scheme, whose view fills the
        /// screen (a window over it is IsPointerOverInterface's question).</summary>
        bool IsPointerOutsideView(Vector2 at);

        /// <summary>Whether the weapon button's press aims at the world: in the classic view window;
        /// in the modern scheme from the pad, or with the mouse acting in the world
        /// (UWModernWorldInput.MouseInWorld - not on a window of its UI, so a drag from a bag onto the world
        /// does not strike).</summary>
        bool PressAimsAtWorld(bool fromPad);

        /// <summary>What the kind of a blow is read from when the button goes down
        /// (UWAttackFrameInput.AimBy).</summary>
        UWAttackKindSource AttackKindSource { get; }

        /// <summary>
        /// The click that gives a waiting spell its target this frame (UWPendingSpell.UpdateTargeting):
        /// the screen point the target spell is applied to or the projectile flies towards, or false
        /// while the spell keeps waiting. The classic scheme takes the right button in the view
        /// window; the modern one the left button under the free pointer or through the crosshair, not
        /// on a window of its UI.
        /// </summary>
        bool TryGetSpellTargetPoint(bool rightPressed, bool leftPressed, out Vector2 at);

        /// <summary>The answer rows a click chooses from: the classic scroll's lines or the modern
        /// conversation's (UWConversationScreen); null while no conversation shows them.</summary>
        IUWConversationChoiceRows ConversationChoiceRows { get; }

        /// <summary>The conversation history the walk stick scrolls while the pad's pointer is on it
        /// (UWPadEntryStepper); an empty rect where the history does not scroll.</summary>
        Rect ConversationHistoryRect { get; }
    }
}
