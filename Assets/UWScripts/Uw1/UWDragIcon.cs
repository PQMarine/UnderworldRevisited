using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE CLASSIC DRAG'S POINTER PICTURE: the thing's icon that hangs on the pointer while it is dragged or held in the
    /// use mode, and the hiding of the system pointer behind it. This class is the one owner of both for the drag and
    /// the use mode. The pointer's visibility is UWPointer.IsShown (the one writer of the Cursor).
    ///
    /// The other owners of the pointer's visibility keep theirs, each for its own reason: UWCountPrompt, the
    /// yes/no question and the mantra of UWPromptController, UWHudMap's note, UWHudOptions,
    /// UWIntroPlayer, UWControlScheme's holds and the modern bags' thing on the free pointer
    /// (UWModernPointer.ShowForBags).
    ///
    /// NO PER-FRAME WRITE: UWControlScheme applies its holds only when they change, so
    /// nothing shows the pointer again each frame; the one repeated call here is the use mode's
    /// KeepSystemPointerHidden, which writes only when the pointer did come back.
    /// </summary>
    public sealed class UWDragIcon
    {
        private UWInput Input => _gameUi.Scene.Input;

        // Must match UWGameUI.backpackSlotSize - in the original the icon is
        // exactly as large when dragging as in the backpack, no separate scale.
        private const float DragIconSize = 14f;

        private readonly UWGameUI _gameUi;

        private readonly GameObject _canvas;

        private readonly Image _icon;

        /// <summary>
        /// Separate overlay canvas, same CanvasScaler as UWGameUI (ScaleWithScreenSize,
        /// 320x200 reference resolution) instead of fixed screen pixels - otherwise the icon was tiny
        /// compared to the rest of the UI (which is scaled up to the actual
        /// resolution via the same scaler). RectTransform.position = the pointer's position
        /// still stays correct: the scaler only affects how sizes given in reference units
        /// are converted to pixels, not the world-position-to-pixel
        /// mapping of a screen space overlay canvas.
        /// </summary>
        public UWDragIcon(UWGameUI gameUi)
        {
            _gameUi = gameUi;

            // AT THE ROOT, NOT UNDER THE CAMERA: with a thing on the pointer, every turn of the view - pointer or keys -
            // would put the thing beside the pointer in the turn's direction, the faster the turn the farther.
            // UWItemDrag sits on the
            // camera; a canvas under it is turned with the player in the same frame, before Unity
            // drives it back to its screen pose, and a world position set from the mouse in that
            // moment is converted under the turned pose and stays wrong once the pose is restored.
            // An overlay canvas at the root is never moved by anyone; Destroy takes it down.
            // The same fitting as the frame, so the icon keeps its size in a narrow window (UWUiFit).
            _canvas = UWUiKit.CreateClassicCanvas(null, "Item Drag Canvas", UWUiSorting.ItemDrag).gameObject;

            _icon = UWUiKit.CreateImage(_canvas.transform, "DragIcon", UWUiKit.Centre, UWUiKit.Centre, Color.white);
            _icon.rectTransform.sizeDelta = new Vector2(DragIconSize, DragIconSize);
            _icon.enabled = false;
        }

        /// <summary>The drag canvas lives at the root and goes with UWItemDrag.</summary>
        public void Destroy()
        {
            if (_canvas != null)
                Object.Destroy(_canvas);
        }

        /// <summary>
        /// The thing goes onto the pointer - a drag begins, or the use mode. The normal pointer
        /// (movement direction arrows, see UWGameUI.Update) is replaced by the icon while dragging
        /// instead of showing both at once - UWGameUI only sets the cursor when the pointer is to be
        /// seen (UWPointer.IsShown), and leaves it alone when not.
        /// </summary>
        public void Hold(UWObject item)
        {
            Show(item);
            Input.Pointer.IsShown = false;
        }

        /// <summary>Another thing on the pointer, the system pointer stays as it is - a swap.</summary>
        public void Change(UWObject item)
        {
            Show(item);
        }

        /// <summary>Nothing on the pointer any more: the icon goes, the system pointer comes back.</summary>
        public void Release()
        {
            _icon.enabled = false;
            Input.Pointer.IsShown = true;
        }

        /// <summary>The icon onto this position (the pointer's, UWItemDrag.Update).</summary>
        public void MoveTo(Vector2 position)
        {
            _icon.rectTransform.position = position;
        }

        /// <summary>The use mode's re-hide (UWClassicUseMode.Update): hides the system pointer again if
        /// it came back while the thing is the pointer and mayHide - nothing else asks for it then.</summary>
        public void KeepSystemPointerHidden(bool mayHide)
        {
            if (Input.Pointer.IsShown && mayHide)
                Input.Pointer.IsShown = false;
        }

        /// <summary>
        /// THE ICON FOLLOWS THE POINTER AFTER EVERYONE ELSE HAS MOVED IT: with a thing on the pointer and a turn under way,
        /// it would drift ahead of the pointer in the turn's direction. During a cursor movement UWGameUI.Update clamps the
        /// pointer onto the view window's edge every frame (our own pointer, held there from the frame's
        /// start too); the pad moves it late in the frame. LateUpdate runs after every Update, so the
        /// icon ends the frame on the pointer the frame is drawn with. UWItemDrag.LateUpdate calls it.
        /// </summary>
        public void Follow()
        {
            if (_icon == null || !_icon.enabled || !Input.Pointer.HasMouse)
                return;

            _icon.rectTransform.position = PointerPosition;
        }

        /// <summary>The position the pointer is drawn at: UWPointer's in every case, since the clamp during a cursor
        /// movement holds the one position (UWPointer.ClampTo).</summary>
        private Vector2 PointerPosition => Input.Pointer.Position;

        private void Show(UWObject item)
        {
            UWTexture source = item?.Icon ?? item?.Texture;

            if (source == null)
            {
                _icon.enabled = false;
                return;
            }

            UWIconPalette.Apply(_icon);

            // Shared (UWIconCache), so the sprite of a drag does not stay behind.
            _icon.sprite = UWIconCache.Sprite(source, FilterMode.Point);

            // AT THE POINTER AT ONCE: otherwise the position would follow only in the next update, and for
            // one frame the icon would stand where the last drag or use had ended.
            if (Input.Pointer.HasMouse)
                _icon.rectTransform.position = PointerPosition;

            _icon.enabled = true;
            _icon.rectTransform.localScale = new Vector3(UWClassicScreen.HorizontalPixelFactor, 1f, 1f);
        }
    }
}
