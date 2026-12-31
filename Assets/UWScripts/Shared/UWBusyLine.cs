using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE BUSY LINE ON THE BLACK COVER (UWBusy): what the port does while the screen is black, in the window
    /// font, low in the middle. It shows from the frame the cover went up with it; while the main thread is free (the start
    /// waiting for its worker) the dots move and the extraction's share counts up, while it loads in that thread the line
    /// stands as it was last drawn. Goes with the cover (UWLoadingCover.Hide).
    /// </summary>
    public sealed class UWBusyLine : MonoBehaviour
    {
        private Text _text;

        private UWBusy _busy;

        /// <summary>The line under cover, its text already set for the first frame.</summary>
        public static UWBusyLine Create(Transform cover, UWBusy busy)
        {
            GameObject busyLineObject = new GameObject("Busy line", typeof(RectTransform), typeof(Text));

            busyLineObject.transform.SetParent(cover, false);

            RectTransform rect = (RectTransform)busyLineObject.transform;
            rect.anchorMin = new Vector2(0f, 0.1f);
            rect.anchorMax = new Vector2(1f, 0.1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(0f, 80f);

            Text text = busyLineObject.GetComponent<Text>();
            text.font = UWInterfaceFont.Font;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.78f, 0.74f, 0.66f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            UWBusyLine line = busyLineObject.AddComponent<UWBusyLine>();

            line._text = text;
            line._busy = busy;
            line.Refresh(3);

            return line;
        }

        private void Update()
        {
            Refresh((int)(Time.unscaledTime * 2.5f) % 4);
        }

        private void Refresh(int dots)
        {
            if (_text == null)
                return;

            _text.fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height / 34f));
            _text.text = _busy.Text(dots);
        }
    }
}
