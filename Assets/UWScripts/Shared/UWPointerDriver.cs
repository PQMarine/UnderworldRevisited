using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE POINTER'S FRAME: runs UWPointer once a frame before every other
    /// script (UWUpdateOrder.Pointer) - the capture, the move by the mouse's counts, the classic walk's
    /// clamp - and in LateUpdate, after every script has moved or hidden the pointer and chosen its
    /// picture, draws our pointer while captured: UWPointerCursor's picture at the frame's scale (the
    /// pictures come scaled), its hotspot on the position, on a canvas of its own over everything
    /// (UWUiSorting.Pointer). Free, Unity draws the system pointer
    /// and this picture stays hidden. Made once by the program's start (UWProgramStart) and kept across scene loads.
    /// </summary>
    [DefaultExecutionOrder(UWUpdateOrder.Pointer)]
    public class UWPointerDriver : UWSceneBehaviour
    {
        private UWInputFrame _input;

        private RawImage _image;

        protected override void Entered()
        {
            Input.Pointer.Start();
            _input = new UWInputFrame(Scene);
        }

        private void OnDestroy()
        {
            Input.Stop();
            Input.Pointer.Stop();
        }

        private void Update()
        {
            Input.Pointer.Tick();
            _input.BeginPointer();

            // The pad's pointer, decided once a frame before anyone asks: whether it drives and has its
            // buttons, the PadPointer context.
            Input.PadPointer.DecideFrame();
            _input.Begin();
        }

        private void LateUpdate()
        {
            if (!Input.Pointer.IsDrawn)
            {
                if (_image != null && _image.enabled)
                    _image.enabled = false;

                return;
            }

            if (_image == null)
            {
                // One canvas unit per screen pixel (UWUiKit.CreateOverlayCanvas): the pictures come at the
                // size they are to be drawn.
                Canvas canvas = UWUiKit.CreateOverlayCanvas(transform, "Pointer Canvas", UWUiSorting.Pointer);

                _image = UWUiKit.CreateRawImage(canvas.transform, "Pointer", UWUiKit.BottomLeft, UWUiKit.BottomLeft);
            }

            Texture2D picture = Input.Pointer.Picture;
            Vector2 hotspot = Input.Pointer.Hotspot;
            RectTransform rect = _image.rectTransform;

            if (_image.texture != picture)
                _image.texture = picture;

            // The hotspot counts from the top-left corner (as Cursor.SetCursor takes it), the canvas from the
            // bottom-left: the picture hangs from the position as the system pointer did, on whole pixels
            // (the speed moves the position by fractions).
            Vector2 at = Input.Pointer.Position;

            rect.sizeDelta = new Vector2(picture.width, picture.height);
            rect.anchoredPosition = new Vector2(Mathf.Round(at.x - hotspot.x), Mathf.Round(at.y - (picture.height - hotspot.y)));

            if (!_image.enabled)
                _image.enabled = true;
        }
    }
}
