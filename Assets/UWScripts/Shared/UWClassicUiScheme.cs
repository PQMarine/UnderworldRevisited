using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE CLASSIC SCHEME'S ANSWERS (IUWUiScheme): the original's screen -
    /// the frame with its view window, the paperdoll and the scroll (UWClassicHud) - and the pointer
    /// free in it as in 1992. Each answer is the code the asking place runs for the classic scheme.
    /// No state of its own: it reads the scene of its control scheme (UWControlScheme).
    /// </summary>
    public sealed class UWClassicUiScheme : IUWUiScheme
    {
        private readonly UWControlScheme _scheme;

        private readonly UWInput _input;

        /// <summary>scheme null: the answers without a scene (UWSceneObjects.UiScheme before there is one).</summary>
        public UWClassicUiScheme(UWControlScheme scheme, UWInput input)
        {
            _scheme = scheme;
            _input = input;
        }

        private UWSceneObjects Scene => _scheme != null ? _scheme.Scene : null;

        public UWUiSchemePolicy Policy => UWUiSchemePolicy.Classic;

        private UWGameUI Ui()
        {
            return Scene?.GameUi;
        }

        /// <summary>The classic box's own width.</summary>
        public int ShownLogWidth(int classicWidth) => classicWidth;

        /// <summary>The classic box: the pixel font at its width.</summary>
        public System.Collections.Generic.List<string> WrapShownLog(UWDataImport.UWData.UWFont font, string text, int classicWidth)
            => UWDataImport.UWData.UWMessageLogModel.WrapForPaging(font, text, classicWidth);

        /// <summary>The classic box's lines; the model's fallback without a scene.</summary>
        public int ShownLogLines => Scene != null ? Scene.Scroll.ClassicLineCount : UWMessageLogModel.FallbackCapacity;

        /// <summary>Never locked, so never freed.</summary>
        public bool IsPointerUnlocked => false;

        /// <summary>Outside the original's view window (UWClassicScreen.IsScreenPositionInGameArea).</summary>
        public bool IsPointerOverInterface(Vector2 at)
        {
            // The second game has its own screen and view window, tested as the first game's is.
            if (Scene != null && Scene.Game.IsSecondGameWorld)
                return Scene.Uw2.Screen != null && !Scene.Uw2.Screen.ClassicScreen.IsInViewWindow(at);

            UWGameUI ui = Ui();

            return ui != null && !ui.ClassicScreen.IsScreenPositionInGameArea(at);
        }

        /// <summary>Outside the view window: no world raycast from the backpack or the paperdoll
        /// panel (UWClassicWorldGesture). Without the second game's frame the view fills the screen.</summary>
        public bool IsPointerOutsideView(Vector2 at)
        {
            if (Scene != null && Scene.Game.IsSecondGameWorld)
                return Scene.Uw2.Screen != null && !Scene.Uw2.Screen.ClassicScreen.IsInView(at);

            UWGameUI ui = Ui();

            return ui != null && !ui.ClassicScreen.IsScreenPositionInGameArea(at);
        }

        /// <summary>The press in the view window (IUWAttackHost.PressAimed; without a UI
        /// anywhere).</summary>
        public bool PressAimsAtWorld(bool fromPad)
        {
            UWGameUI ui = Ui();

            return ui == null || ui.ClassicScreen.IsScreenPositionInGameArea(_input.Pointer.Position);
        }

        /// <summary>The pointer's third of the view window, and its column (UWAttackFrameInput.AimBy).</summary>
        public UWAttackKindSource AttackKindSource => UWAttackKindSource.PointerThirdsInView;

        /// <summary>
        /// Outside the view window you do not point into the world. The click on the
        /// backpack is evaluated by UWItemDrag (UWClassicPanelClick.TryResolveTargetSpell) - there, because
        /// it can also still have its usual effect there.
        ///
        /// IN THE VIEW WINDOW ONLY THE RIGHT BUTTON AIMS. With the left one you keep walking, and
        /// the waiting spell keeps waiting - this applies to target spells as well as
        /// projectile spells, as in the original. The walking itself is
        /// unchanged (see UWPlayerInput.IsCursorMovementInProgress).
        /// </summary>
        public bool TryGetSpellTargetPoint(bool rightPressed, bool leftPressed, out Vector2 at)
        {
            at = _input.Pointer.Position;

            UWGameUI ui = Ui();

            if (ui != null && !ui.ClassicScreen.IsScreenPositionInGameArea(at))
                return false;

            return rightPressed;
        }

        /// <summary>The classic scroll's answer lines (UWClassicConversationText).</summary>
        public IUWConversationChoiceRows ConversationChoiceRows
        {
            get
            {
                UWConversationScreen conversation = Scene?.Conversation;

                return conversation != null ? conversation.ClassicChoiceRows : null;
            }
        }

        /// <summary>The parchment pages with [MORE]; nothing scrolls with the stick.</summary>
        public Rect ConversationHistoryRect => default;
    }
}
