using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S ANSWERS (IUWUiScheme): the view filling the
    /// screen, the modern HUD, bags and panels (UWModernUi) and the pointer locked for the mouse look
    /// unless freed (UWModernPointer). The presets Classic Wide and Classic Modular are this scheme
    /// with the classic frame's picture (UWModernClassicFrame). No state of its
    /// own: it reads the scene of its control scheme (UWControlScheme).
    /// </summary>
    public sealed class UWModernUiScheme : IUWUiScheme
    {
        private readonly UWControlScheme _scheme;

        private UWModernUi Modern => _scheme.Scene.Modern;

        private UWInput Input => _scheme.Scene.Input;

        public UWModernUiScheme(UWControlScheme scheme)
        {
            _scheme = scheme;
        }

        public UWUiSchemePolicy Policy => UWUiSchemePolicy.Modern;

        /// <summary>The modern scroll's paper while it is shown (UWModernScrollSize.Rows), else the
        /// modern message box's lines (UWModernLayout.MessageLines).</summary>
        public int ShownLogLines => Modern.Layout.IsScrollShown ? Modern.ScrollSize.Rows : Modern.Layout.MessageLines;

        /// <summary>The modern scroll's paper while it is shown (UWModernScrollSize.TextWidth: the game's, widened or narrowed),
        /// else the classic box's width, as the message box's lines always were.</summary>
        public int ShownLogWidth(int classicWidth) => Modern.Layout.IsScrollShown ? Modern.ScrollSize.TextWidth : classicWidth;

        /// <summary>The modern scroll: the pixel font at its paper's width; the message box: its own font and width.</summary>
        public System.Collections.Generic.List<string> WrapShownLog(UWDataImport.UWData.UWFont font, string text, int classicWidth)
        {
            if (!Modern.Layout.IsScrollShown)
            {
                System.Collections.Generic.List<string> boxLines = Modern.WrapForBox(text);

                if (boxLines != null)
                    return boxLines;
            }

            return UWDataImport.UWData.UWMessageLogModel.WrapForPaging(font, text, ShownLogWidth(classicWidth));
        }

        /// <summary>The pointer hold of UWModernPointer, the bags and whatever else freed it
        /// (UWControlScheme.IsPointerFree).</summary>
        public bool IsPointerUnlocked
        {
            get
            {
                UWControlScheme scheme = _scheme.Scene.ControlScheme;

                return scheme != null && scheme.IsPointerFree;
            }
        }

        /// <summary>A window of the modern UI (UWModernUi.IsOverUi).</summary>
        public bool IsPointerOverInterface(Vector2 at)
        {
            return Modern.IsOverUi(at);
        }

        /// <summary>The view fills the screen: nothing lies outside it.</summary>
        public bool IsPointerOutsideView(Vector2 at)
        {
            return false;
        }

        /// <summary>The modern scheme: on the world, not on a window of its UI (a drag from a bag onto
        /// the world must not strike).</summary>
        public bool PressAimsAtWorld(bool fromPad)
        {
            return fromPad || (Modern.Session != null && Modern.Session.World.IsMouseInWorld);
        }

        /// <summary>
        /// THE MODERN SCHEME takes the view's height for the pointer's third (the mouse movement while winding up
        /// turns the view, so the kind would come out unreliably): looking up an overhead bash, down a thrust, straight a slash,
        /// fixed when the button goes down, as in the original.
        ///
        /// WITH THE POINTER FREE the original's thirds again, of the screen - the modern view fills
        /// it: upper third an overhead bash, lower a thrust, between a slash.
        /// </summary>
        public UWAttackKindSource AttackKindSource
        {
            get
            {
                return Modern.Session != null && Modern.Session.World.IsPointerFree && Input.Pointer.HasMouse
                    ? UWAttackKindSource.PointerThirdsOnScreen
                    : UWAttackKindSource.ViewPitch;
            }
        }

        /// <summary>
        /// THE MODERN SCHEME: the right button switches the pointer there,
        /// so the LEFT button gives the target - through the crosshair, or under the free pointer;
        /// on a window of the modern UI the window has the click (a bag slot takes an item target,
        /// UWModernBags). See UWPendingSpell.AfterModernCast.
        /// </summary>
        public bool TryGetSpellTargetPoint(bool rightPressed, bool leftPressed, out Vector2 at)
        {
            at = default;

            if (!leftPressed)
                return false;

            bool free = Modern.Session != null && Modern.Session.World.IsPointerFree && Input.Pointer.HasMouse;

            at = free ? Input.Pointer.Position : Modern.ClassicArea.ViewCentre;

            if (free && Modern.IsOverUi(at))
                return false;

            return true;
        }

        /// <summary>The modern conversation's rows (UWModernConversation).</summary>
        public IUWConversationChoiceRows ConversationChoiceRows => Modern.Conversation;

        /// <summary>The modern history scrolls with the stick while the pointer is on it (UWPadEntryStepper).</summary>
        public Rect ConversationHistoryRect => Modern.Conversation != null
            ? Modern.Conversation.HistoryScreenRect
            : default;
    }
}
