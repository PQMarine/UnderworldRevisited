using System.Globalization;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// THE COMBAT LOG'S WINDOW IN THE MODERN SCHEME (Todo 11.11, WHERE (a); step L2): a window on the kit like the other modern
/// windows, over the view, opened from the game menu (UWModernGameMenu's Combat log) and closed by its own X; ITS KEY IS
/// GONE since 2026-12-08 (per user, after a day without the menu entry: the game menu is its one way in); NOT by Escape or the pad's B (hand test 353: it stays open while playing, so it is no link of UWModernUi's
/// closable chain). Its settings fold away under the button left of the X: the filters and the Background, the ground's
/// strength in percent (UWUserSettings.CombatLogOpacity, the text stays whole). THE TITLE BAR, ITS BUTTONS, THE GRIP AND
/// THE SCROLL BAR SHOW ONLY UNDER THE POINTER (per user: hand test 357 found the window too loud, 358 added the scroll
/// bar; a switch for it was built and taken out again, it is always so). It shows only while the combat log
/// is switched on (UWUserSettings.CombatLog), the modern HUD is shown, the game menu is shut and the interface is not
/// hidden; the classic scheme has no window on the game screen (its log is the help's Combat tab; a classic window
/// was built and taken out again on 2026-12-08, per user: it fits nowhere on the original's screen).
///
/// ITS TITLE BAR MOVES IT and the grip in its lower right corner sizes it; the place and size are kept in the settings
/// (UWUserSettings.CombatLogWindow) when the button is let go, and the window stays on the screen when the screen
/// shrinks. Its clicks need the free pointer (UWModernPointer), as the bags'; with the pointer locked it is only read.
/// Over it the world takes no click (UWModernUi.IsOverUi). What it draws is UWCombatLogView, the help tab's view.
/// </summary>
public sealed class UWModernCombatLog : MonoBehaviour
{
    /// <summary>The one window of the scene, for the menu, the chain and the pointer's test.</summary>
    public static UWModernCombatLog Instance { get; private set; }

    // ------------------------------------------------- Measures, in UWGuiTheme's layout units

    private const float DefaultWidth = 560f;

    private const float DefaultHeight = 250f;

    /// <summary>Half the first window's (per user after hand test 357: it may be a narrow strip).</summary>
    private const float MinWidth = 160f;

    private const float MinHeight = 140f;

    private const float TitleHeight = 26f;

    private const float Pad = 8f;

    private const float Grip = 14f;

    private const float Margin = 4f;

    /// <summary>The title bar's square buttons (the settings, the X) and the gap between them.</summary>
    private const float ButtonGap = 4f;

    /// <summary>The Background's step in percent.</summary>
    private const int OpacityStep = 10;

    private UWKitRows mOKit;

    private readonly UWCombatLogView mOView = new UWCombatLogView();

    private bool mbOpen;

    /// <summary>The window's rectangle in layout units; zero until it is first placed.</summary>
    private Rect mOWindow;

    /// <summary>The place and size were changed by a drag not yet kept in the settings.</summary>
    private bool mbMoved;

    /// <summary>The title bar, its buttons and the grip were drawn last frame (kept while a drag holds the button).</summary>
    private bool mbChrome;

    /// <summary>The window stands on the screen this frame.</summary>
    public bool IsShown { get; private set; }

    /// <summary>Its title bar shows this frame (the pointer on the window, or ShowTitleForShot).</summary>
    public bool IsTitleShown => IsShown && mbChrome;

    /// <summary>The smoke's shot of the bar: its pointer may be anywhere.</summary>
    public bool ShowTitleForShot { get; set; }

    /// <summary>Where it stands, in screen pixels with y up (as the pointer reports it).</summary>
    public Rect ScreenRect { get; private set; }

    public bool IsOpen => mbOpen;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        fKeepPlace();

        if (Instance == this)
            Instance = null;

        if (mOKit != null)
            mOKit.Dispose();
    }

    public void Close()
    {
        mbOpen = false;
        fKeepPlace();
    }

    /// <summary>Opens it, or closes it when it is open (the game menu's entry).</summary>
    public void Toggle()
    {
        if (mbOpen)
        {
            Close();

            return;
        }

        mbOpen = true;
        mOView.OnShown();
    }

    /// <summary>Whether a screen point lies on the window.</summary>
    public bool Contains(Vector2 pOPointer)
    {
        return IsShown && ScreenRect.Contains(pOPointer);
    }

    /// <summary>Whether the window is offered at all: the combat log on, the modern scheme.</summary>
    public static bool IsOffered => UWCombatLog.IsOn && UWModernUi.IsActive;

    private void LateUpdate()
    {
        bool lbShown = mbOpen && IsOffered && UWModernUi.IsShowing && !UWModernUi.IsMenuOpen && !UWInterfaceHide.IsHidden;

        if (mOKit == null)
        {
            if (!lbShown)
                return;

            mOKit = new UWKitRows(transform, UWUiSorting.ModernCombatLog);
        }

        mOKit.Begin(lbShown, false, false, false);
        IsShown = lbShown;

        if (!lbShown)
        {
            ScreenRect = default;

            return;
        }

        // Its clicks only with the free pointer and not through the help lying over it.
        mOKit.PointerWithheld = !UWModernPointer.IsFree || UWModernUi.IsHelpUnderPointer;

        fPlace();

        // THE TITLE BAR UNDER THE POINTER ONLY (per user after hand tests 357 and 358): without the pointer on the window it
        // draws no bar, buttons, grip or scroll bar, and the ground starts below the bar's place, so the lines do not
        // move when the bar comes; a drag keeps it while the button is held.
        float lfScale = UWGuiTheme.Scale;

        ScreenRect = new Rect(mOWindow.x * lfScale, Screen.height - (mOWindow.yMax * lfScale), mOWindow.width * lfScale, mOWindow.height * lfScale);

        bool lbHover = !mOKit.PointerWithheld && UWPointer.HasMouse && ScreenRect.Contains(UWPointer.Position);

        mbChrome = ShowTitleForShot || lbHover || (mbChrome && UWPointer.LeftHeld);

        float lfOpacity = UWUserSettings.CombatLogOpacity / 100f;
        float lfButton = TitleHeight - 6f;
        Rect lOClose = new Rect(mOWindow.xMax - Pad - lfButton, mOWindow.y + 3f, lfButton, lfButton);
        Rect lOSettings = new Rect(lOClose.x - ButtonGap - lfButton, lOClose.y, lfButton, lfButton);
        bool lbSettings = UWUserSettings.CombatLogSettingsOpen;

        // The help's see-through ground at the player's strength: the view stays in sight behind the lines.
        mOKit.Ground(mbChrome ? mOWindow : new Rect(mOWindow.x, mOWindow.y + TitleHeight, mOWindow.width, mOWindow.height - TitleHeight),
            UWWindowGroundEnum.Overlay, lfOpacity);

        if (mbChrome)
            fChrome(lOSettings, lOClose, ref lbSettings);

        // After the bar: a drag there moved or sized the window this frame.
        Rect lOBody = new Rect(mOWindow.x + Pad, mOWindow.y + TitleHeight + 4f, mOWindow.width - (2f * Pad),
            mOWindow.height - TitleHeight - 4f - Pad - (Grip / 2f));

        if (lbSettings)
        {
            float lfUsed = mOView.DrawFilters(mOKit, lOBody) + 2f;

            lfUsed += fBackgroundRow(new Rect(lOBody.x, lOBody.y + lfUsed, lOBody.width, UWCombatLogView.RowHeight)) + 6f;
            lOBody.yMin = Mathf.Min(lOBody.yMax, lOBody.y + lfUsed);
        }

        mOView.DrawLines(mOKit, lOBody, mbChrome);

        mOKit.End();

        if (mbMoved && !UWPointer.LeftHeld)
            fKeepPlace();
    }

    /// <summary>The title bar with its title, the settings' button and the X, the moving and the grip.</summary>
    private void fChrome(Rect pOSettings, Rect pOClose, ref bool pbSettings)
    {
        float lfOpacity = UWUserSettings.CombatLogOpacity / 100f;

        Rect lOTitle = new Rect(mOWindow.x, mOWindow.y, pOSettings.x - mOWindow.x - ButtonGap, TitleHeight);
        Vector2 lOMax = new Vector2(Mathf.Max(0f, mOKit.Width - mOWindow.width), Mathf.Max(0f, UWGuiTheme.ReferenceHeight - mOWindow.height));
        Vector2 lOAt = mOKit.Drag(lOTitle, mOWindow.position, Vector2.zero, lOMax);

        if (lOAt != mOWindow.position)
        {
            mOWindow.position = lOAt;
            mbMoved = true;
        }

        Color lOBar = UWGuiTheme.Panel;

        lOBar.a *= lfOpacity;
        mOKit.Fill(new Rect(mOWindow.x, mOWindow.y, mOWindow.width, TitleHeight), lOBar);

        UWKitRows.HelpLook lOTitleLook = UWHelpKitFlow.Look(UWHelpLookEnum.SubHeading);

        lOTitleLook.Anchor = TextAnchor.MiddleLeft;
        lOTitleLook.Wraps = false;

        // A narrow window takes the lines' size for its title, so it does not run under the buttons.
        string lsTitle = UWText.T("combat.window.title");

        if (mOKit.HelpTextWidth(lsTitle, lOTitleLook) > lOTitle.width - Pad)
            lOTitleLook.Size = UWCombatLogView.TextSize;

        mOKit.HelpText(new Rect(mOWindow.x + Pad, mOWindow.y, lOTitle.width - Pad, TitleHeight), lsTitle, lOTitleLook);

        if (fSettingsButton(pOSettings, pbSettings))
        {
            pbSettings = !pbSettings;
            UWUserSettings.CombatLogSettingsOpen = pbSettings;
            UWUserSettings.Save();
        }

        if (fCloseButton(pOClose))
            Close();

        Rect lOGrip = new Rect(mOWindow.xMax - Grip, mOWindow.yMax - Grip, Grip, Grip);
        Vector2 lOCorner = mOKit.Drag(lOGrip, lOGrip.position,
            new Vector2(mOWindow.x + MinWidth - Grip, mOWindow.y + MinHeight - Grip),
            new Vector2(mOKit.Width - Grip, UWGuiTheme.ReferenceHeight - Grip));

        if (lOCorner != lOGrip.position)
        {
            mOWindow.size = lOCorner + new Vector2(Grip, Grip) - mOWindow.position;
            mbMoved = true;
        }

        mOKit.Fill(new Rect(mOWindow.xMax - Grip + 4f, mOWindow.yMax - 4f, Grip - 6f, 2f), UWGuiTheme.DimText);
        mOKit.Fill(new Rect(mOWindow.xMax - 4f, mOWindow.yMax - Grip + 4f, 2f, Grip - 6f), UWGuiTheme.DimText);
    }

    /// <summary>The X: the bold cross on the title bar, lit under the pointer.</summary>
    private bool fCloseButton(Rect pORect)
    {
        UWKitRows.HelpLook lOLook = UWHelpKitFlow.Look(UWHelpLookEnum.Text);

        lOLook.Size = Mathf.RoundToInt(pORect.height * 0.8f);
        lOLook.Bold = true;
        lOLook.Anchor = TextAnchor.MiddleCenter;
        lOLook.Wraps = false;
        lOLook.Rich = false;

        return mOKit.HelpButton(pORect, "\u00D7", lOLook, Color.clear, UWGuiTheme.ButtonHover, UWGuiTheme.Text);
    }

    /// <summary>The settings' button: three bars, in the accent colour while the settings are unfolded.</summary>
    private bool fSettingsButton(Rect pORect, bool pbOpen)
    {
        UWKitRows.HelpLook lOLook = UWHelpKitFlow.Look(UWHelpLookEnum.Text);
        bool lbClicked = mOKit.HelpButton(pORect, string.Empty, lOLook, pbOpen ? UWGuiTheme.Hover : Color.clear, UWGuiTheme.ButtonHover,
            UWGuiTheme.Text);
        Color lOBars = pbOpen ? UWGuiTheme.Accent : UWGuiTheme.Text;
        float lfWidth = Mathf.Round(pORect.width * 0.6f);
        float lfX = Mathf.Round(pORect.x + ((pORect.width - lfWidth) / 2f));
        float lfTop = Mathf.Round(pORect.y + (pORect.height / 2f)) - 6f;

        for (int liBar = 0; liBar < 3; liBar++)
            mOKit.Fill(new Rect(lfX, lfTop + (liBar * 5f), lfWidth, 2f), lOBars);

        return lbClicked;
    }

    /// <summary>The Background row: its name, a minus, the percent, a plus; a change is kept at once. Returns its height.</summary>
    private float fBackgroundRow(Rect pORow)
    {
        UWKitRows.HelpLook lOLook = UWHelpKitFlow.Look(UWHelpLookEnum.Text);

        lOLook.Size = UWCombatLogView.TextSize;
        lOLook.Anchor = TextAnchor.MiddleLeft;
        lOLook.Wraps = false;
        lOLook.Rich = false;

        string lsName = UWText.T("combat.window.background");
        float lfX = pORow.x;
        float lfButton = pORow.height;
        int liPercent = UWUserSettings.CombatLogOpacity;
        int liNew = liPercent;

        UWKitRows.HelpLook lOSign = lOLook;

        lOSign.Anchor = TextAnchor.MiddleCenter;
        lOSign.Bold = true;

        float lfName = mOKit.HelpTextWidth(lsName, lOLook);
        float lfValue = mOKit.HelpTextWidth("100 %", lOSign) + 6f;
        float lfY = pORow.y;
        float lfHeight = pORow.height;

        mOKit.HelpText(new Rect(lfX, lfY, lfName + 2f, pORow.height), lsName, lOLook);
        lfX += lfName + 10f;

        // A narrow window (MinWidth) puts the minus, the percent and the plus under the name.
        if (lfX + (2f * lfButton) + lfValue + 8f > pORow.xMax)
        {
            lfX = pORow.x;
            lfY += pORow.height + 2f;
            lfHeight += pORow.height + 2f;
        }

        if (mOKit.HelpButton(new Rect(lfX, lfY, lfButton, lfButton), "-", lOSign, UWGuiTheme.Panel, UWGuiTheme.ButtonHover, UWGuiTheme.Text))
            liNew = Mathf.Max(0, liPercent - OpacityStep);

        lfX += lfButton + 4f;

        string lsValue = liPercent.ToString(CultureInfo.InvariantCulture) + " %";

        mOKit.HelpText(new Rect(lfX, lfY, lfValue, pORow.height), lsValue, lOSign);
        lfX += lfValue + 4f;

        if (mOKit.HelpButton(new Rect(lfX, lfY, lfButton, lfButton), "+", lOSign, UWGuiTheme.Panel, UWGuiTheme.ButtonHover, UWGuiTheme.Text))
            liNew = Mathf.Min(100, liPercent + OpacityStep);

        if (liNew != liPercent)
        {
            UWUserSettings.CombatLogOpacity = liNew;
            UWUserSettings.Save();
        }

        return lfHeight;
    }

    /// <summary>The window's place: the kept one, else lower right above the bags' row; kept on the screen.</summary>
    private void fPlace()
    {
        if (mOWindow.width <= 0f && !fTryRead(UWUserSettings.CombatLogWindow, out mOWindow))
            mOWindow = new Rect(mOKit.Width - DefaultWidth - 16f, UWGuiTheme.ReferenceHeight - DefaultHeight - 200f, DefaultWidth, DefaultHeight);

        float lfScreenWidth = mOKit.Width;
        float lfScreenHeight = UWGuiTheme.ReferenceHeight;

        mOWindow.width = Mathf.Clamp(mOWindow.width, MinWidth, Mathf.Max(MinWidth, lfScreenWidth - (2f * Margin)));
        mOWindow.height = Mathf.Clamp(mOWindow.height, MinHeight, Mathf.Max(MinHeight, lfScreenHeight - (2f * Margin)));
        mOWindow.x = Mathf.Clamp(mOWindow.x, 0f, Mathf.Max(0f, lfScreenWidth - mOWindow.width));
        mOWindow.y = Mathf.Clamp(mOWindow.y, 0f, Mathf.Max(0f, lfScreenHeight - mOWindow.height));
    }

    /// <summary>The place and size into the settings, when a drag changed them.</summary>
    private void fKeepPlace()
    {
        if (!mbMoved)
            return;

        mbMoved = false;
        UWUserSettings.CombatLogWindow = string.Join(" ",
            Mathf.RoundToInt(mOWindow.x).ToString(CultureInfo.InvariantCulture),
            Mathf.RoundToInt(mOWindow.y).ToString(CultureInfo.InvariantCulture),
            Mathf.RoundToInt(mOWindow.width).ToString(CultureInfo.InvariantCulture),
            Mathf.RoundToInt(mOWindow.height).ToString(CultureInfo.InvariantCulture));
        UWUserSettings.Save();
    }

    /// <summary>"x y w h" as kept; false for an empty or broken text.</summary>
    private static bool fTryRead(string psText, out Rect pORect)
    {
        pORect = default;

        if (string.IsNullOrEmpty(psText))
            return false;

        string[] lsParts = psText.Split(' ');
        float[] laValues = new float[4];

        if (lsParts.Length != 4)
            return false;

        for (int liAt = 0; liAt < 4; liAt++)
            if (!float.TryParse(lsParts[liAt], NumberStyles.Float, CultureInfo.InvariantCulture, out laValues[liAt]))
                return false;

        pORect = new Rect(laValues[0], laValues[1], laValues[2], laValues[3]);

        return pORect.width > 0f && pORect.height > 0f;
    }
}
