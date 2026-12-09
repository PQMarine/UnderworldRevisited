using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// THE BUSY LINE ON THE BLACK COVER (UWBusy, 2026-12-06): what the port does while the screen is black, in the window
/// font, low in the middle. It shows from the frame the cover went up with it; while the main thread is free (the start
/// waiting for its worker) the dots move and the extraction's share counts up, while it loads in that thread the line
/// stands as it was last drawn. Goes with the cover (UWScreenUi.HideLoadingCover).
/// </summary>
public sealed class UWBusyLine : MonoBehaviour
{
    private Text mOText;

    /// <summary>The line under pOCover, its text already set for the first frame.</summary>
    public static UWBusyLine Create(Transform pOCover)
    {
        GameObject lOObject = new GameObject("Busy line", typeof(RectTransform), typeof(Text));

        lOObject.transform.SetParent(pOCover, false);

        RectTransform lORect = (RectTransform)lOObject.transform;
        lORect.anchorMin = new Vector2(0f, 0.1f);
        lORect.anchorMax = new Vector2(1f, 0.1f);
        lORect.pivot = new Vector2(0.5f, 0.5f);
        lORect.sizeDelta = new Vector2(0f, 80f);

        Text lOText = lOObject.GetComponent<Text>();
        lOText.font = UWInterfaceFont.Font;
        lOText.alignment = TextAnchor.MiddleCenter;
        lOText.color = new Color(0.78f, 0.74f, 0.66f);
        lOText.raycastTarget = false;
        lOText.horizontalOverflow = HorizontalWrapMode.Overflow;
        lOText.verticalOverflow = VerticalWrapMode.Overflow;

        UWBusyLine lOLine = lOObject.AddComponent<UWBusyLine>();

        lOLine.mOText = lOText;
        lOLine.fRefresh(3);

        return lOLine;
    }

    private void Update()
    {
        fRefresh((int)(Time.unscaledTime * 2.5f) % 4);
    }

    private void fRefresh(int piDots)
    {
        if (mOText == null)
            return;

        mOText.fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height / 34f));
        mOText.text = UWBusy.Text(piDots);
    }
}
