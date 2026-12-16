using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S MAIN MENU, ITS OWN LINES (cleanup plan 2 phase F step F-f2, D78; until then inline in UWMainMenu,
/// which keeps the shared machinery - the screen, the buttons' pictures, the cutscenes, the version line, the switch to
/// the other game, the modes). Handed to the menu by the second game's front end (UWFrontEndUw2.TryStart,
/// UWMainMenu.InitWithPart). Its rules are in UWMainMenu's class comment (MAINMENU.C real_start, parse_start_input,
/// parse_start_mouse, do_journey): three or four buttons with one always lit, the save list and its reenter, the
/// work-in-progress line with its "i", the captions in the game's own colours, its pointer and its theme.
/// </summary>
internal sealed class UWMainMenuUw2
{
    internal UWMainMenuUw2(UWMainMenu pOMenu)
    {
        mOMenu = pOMenu;
    }

    /// <summary>The menu this part belongs to.</summary>
    private readonly UWMainMenu mOMenu;

    /// <summary>The buttons the main menu shows: Journey Onward is left out, as the original does
    /// without a saved game.</summary>
    private const int ButtonsWithoutSave = 3;

    /// <summary>ASKED ONCE WHEN THE BUTTONS SHOW (2026-12-05, file accesses reviewed per user): ShownButtons is asked
    /// several times a frame, and each ask looked for the saves on disk - the save folder worked out anew and up to four
    /// slots' LEV.ARK checked, every frame while the second game's menu showed.</summary>
    internal int ShownButtons => !mbSaveWhenShown ? ButtonsWithoutSave : UWMainMenu.ButtonCount;

    private bool mbSaveWhenShown;

    /// <summary>Whether the save folder holds a save of the running game (the main menu offers Journey
    /// Onward then, as the original with a saved game; UW2 plan phase 2 step 6).</summary>
    /// <summary>Has the second game a save (MAINMENU.C get_save_descs)? Also the opening's question
    /// (UWSplashSequence: do_intro_scene).</summary>
    internal static bool AnySave => fAnySave();

    private static bool fAnySave()
    {
        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        for (int liSlot = 1; liSlot <= UWSavegameSlots.SlotCount; liSlot++)
        {
            if (UWSavegameSlots.Exists(lsRoot, liSlot))
                return true;
        }

        return false;
    }

    /// <summary>The second game's creation (UW2 plan phase 3 step 5), made by the main menu when first asked.</summary>
    private UWCharacterCreationScreenUw2 mOCreation;

    /// <summary>The second game's lit button or description (parse_start_input's cur), the press it
    /// follows, the slots its list shows, the description drawn lit, and the save being re-entered.</summary>
    private int miLit;

    /// <summary>The buttons shown, counted once when they show (ShownButtons looks for saves on disk).</summary>
    private int miShown;

    /// <summary>A press of the pointer's button is held over the second game's buttons: the one under it is lit, and it
    /// chooses on the release (mousopt; the walk's press until cleanup plan 2 phase B step 10).</summary>
    private bool mbButtonPress;

    private readonly List<int> mOSlots = new List<int>();

    private int miDrawnLit = -1;

    private RawImage mOReenter;

    /// <summary>The second game's menu says that it is not done (per user, 2026-11-01).</summary>
    private RawImage mOWorkInProgress;

    /// <summary>Where that line stands, under the buttons at the screen's foot.</summary>
    private const int WorkInProgressTop = 186;

    /// <summary>
    /// THE "i" BEHIND THAT LINE (per user 2026-11-19: "playable alpha", the work-in-progress line stays): a click shows
    /// what the alpha holds and lacks (menu.uw2_alpha_info) in a box over the menu; any click or Escape closes it.
    /// </summary>
    private RawImage mOAlphaInfoButton;

    private Image mOAlphaInfoBox;

    private Text mOAlphaInfoText;

    /// <summary>The gap between the line and its "i", in the original's pixels.</summary>
    private const int AlphaInfoGap = 6;

    /// <summary>The box's width and height in the original's pixels (it is unsqueezed against the 4:3 pixel).</summary>
    private const int AlphaInfoWidth = 236;

    private const int AlphaInfoHeight = 84;

    /// <summary>The box's text size in the frame's units, as the version line's.</summary>
    private const int AlphaInfoFontSize = 7;

    private float mfReenterTime = -1f;

    private int miReenterSlot;

    /// <summary>How long "You reenter the Underworld . . ." stands before the session loads - the original
    /// shows it while it restores.</summary>
    public const float ReenterSeconds = 1.5f;
    /// <summary>The part's own pieces in the menu's frame (UWMainMenu.fEnsureCanvas).</summary>
    internal void Build(RectTransform pOFrame)
    {
        mOReenter = UWUiKit.CreateRawImageAt(pOFrame, "Reenter", 0, 0);
        mOReenter.gameObject.SetActive(false);

        mOWorkInProgress = UWUiKit.CreateRawImageAt(pOFrame, "Work in progress", 0, WorkInProgressTop);
        mOWorkInProgress.gameObject.SetActive(false);

        mOAlphaInfoButton = UWUiKit.CreateRawImageAt(pOFrame, "Alpha info button", 0, WorkInProgressTop);
        mOAlphaInfoButton.gameObject.SetActive(false);

        mOAlphaInfoBox = UWUiKit.CreateImage(pOFrame, "Alpha info", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Color(0.08f, 0.07f, 0.06f, 0.92f));
        mOAlphaInfoText = UWUiKit.CreateText(mOAlphaInfoBox.transform, "Alpha info text", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            TextAnchor.MiddleLeft, new Color(0.9f, 0.88f, 0.82f),
            new UWUiKit.TextStyle { KeepsItsFont = true, Wraps = true, Effect = UWUiKit.TextEffectEnum.None });
        mOAlphaInfoText.fontSize = AlphaInfoFontSize;
        mOAlphaInfoBox.gameObject.SetActive(false);
    }

    /// <summary>Whether a save is there, asked once as the buttons show (ShownButtons).</summary>
    internal void CountSaves()
    {
        mbSaveWhenShown = fAnySave();
    }

    /// <summary>The buttons shown: the work-in-progress line, one button lit from the start (real_start's sel).</summary>
    internal void ShowButtons()
    {
        fShowWorkInProgress();
        mOReenter.gameObject.SetActive(false);
        mfReenterTime = -1f;
        mbButtonPress = false;
        miShown = ShownButtons;
        miLit = miShown == UWMainMenu.ButtonCount ? UWClassicLayoutUw2.MainMenu.LitWithSaves : UWClassicLayoutUw2.MainMenu.LitWithoutSaves;
        fLightButtons();
    }

    /// <summary>The second game's own pointer over its menu, save list and creation (UWMenuPointerUw2, per user
    /// 2026-11-19), in place of the provisional system arrow.</summary>
    internal void ApplyPointer()
    {
        UWMenuPointerUw2.Apply(mOMenu.Data);
    }

    /// <summary>The menu's theme asked for again (MAINMENU.C:147): after each choice and after any sequence over it.</summary>
    internal void RequestTheme()
    {
        UWAudioService.MusicUw2?.RequestNow(UWMusicSelectorUw2.MenuTheme);
    }

    /// <summary>Whether its creation is up.</summary>
    internal bool IsCreationOpen => mOCreation != null && mOCreation.IsOpen;

    /// <summary>A button's caption over its picture, at piLeft/piTop of the button.</summary>
    internal void SetCaption(int piButton, bool pbLit, string psId, UWFont pOFont, int piLeft, int piTop)
    {
        // THE SECOND GAME'S CAPTIONS in its buttons' own colours (UWClassicLayoutUw2.MainMenu.Caption*, per user 2026-11-26:
        // they came out green in the first game's colours): dark grey idle with a light edge, lavender lit with a dark red
        // edge, the edge one and two pixels left and one row below, as OPBTN.GR paints them.
        const int liPalette = UWClassicLayoutUw2.MainMenu.Palette;
        Color32 lOInk = UWColourVision.Apply(UWScreenUi.GetColour(mOMenu.Data.Palettes, liPalette,
            pbLit ? UWClassicLayoutUw2.MainMenu.CaptionLitColour : UWClassicLayoutUw2.MainMenu.CaptionColour));
        Color32 lOEdge = UWColourVision.Apply(UWScreenUi.GetColour(mOMenu.Data.Palettes, liPalette,
            pbLit ? UWClassicLayoutUw2.MainMenu.CaptionLitEdge : UWClassicLayoutUw2.MainMenu.CaptionEdge));
        int[] liEdgeLeft = UWClassicLayoutUw2.MainMenu.CaptionEdgeLeft;

        // BROAD LETTERS (per user 2026-11-26, "sieht trotzdem seltsam aus"): the painted captions are broad with the
        // edge as a thin rim, FONTBIG's strokes one pixel wide - the lit lavender drowned in its red edge. The first
        // copy is the edge left and below, the second the ink again one pixel right, under the caption: every stroke
        // two pixels wide, the edge showing only at its left and lower side.
        for (int liShadow = 0; liShadow < UWMainMenu.CaptionShadowOffsets.Length; liShadow++)
        {
            RawImage lOShadow = mOMenu.CaptionShadows[piButton, liShadow];
            bool lbEdge = liShadow < liEdgeLeft.Length;

            UWScreenUi.SetText(lOShadow, pOFont, UWText.T(psId), lbEdge ? lOEdge : lOInk, UWScreenUi.ScreenWidth, true);
            UWScreenUi.Place(lOShadow, lbEdge ? piLeft - liEdgeLeft[liShadow] : piLeft + 1, lbEdge ? piTop + 1 : piTop);
        }

        UWScreenUi.SetText(mOMenu.Captions[piButton], pOFont, UWText.T(psId), lOInk, UWScreenUi.ScreenWidth, true);
        UWScreenUi.Place(mOMenu.Captions[piButton], piLeft, piTop);
    }

    private void fShowWorkInProgress()
    {
        UWFont lOFont = mOMenu.Data.Fonts.Get(UWFonts.FontType.Big);
        string lsText = UWDataImport.UWData.UWText.T("menu.work_in_progress");
        const string InfoMark = "(i)";
        int liWidth = fBigWidth(lOFont, lsText);
        int liInfoWidth = fBigWidth(lOFont, InfoMark);
        int liLeft = (UWScreenUi.ScreenWidth - (liWidth + AlphaInfoGap + liInfoWidth)) / 2;
        Color lOColour = UWColourVision.Apply(UWScreenUi.GetColour(mOMenu.Data.Palettes, UWClassicLayoutUw2.MainMenu.Palette,
            UWClassicLayoutUw2.MainMenu.ListLitColour));

        mOWorkInProgress.gameObject.SetActive(true);
        UWScreenUi.Place(mOWorkInProgress, liLeft, WorkInProgressTop);
        UWScreenUi.SetText(mOWorkInProgress, lOFont, lsText, lOColour, liWidth + 1, false);

        mOAlphaInfoButton.gameObject.SetActive(true);
        UWScreenUi.Place(mOAlphaInfoButton, liLeft + liWidth + AlphaInfoGap, WorkInProgressTop);
        UWScreenUi.SetText(mOAlphaInfoButton, lOFont, InfoMark, lOColour, liInfoWidth + 1, false);

        fShowAlphaInfo(false);
    }

    /// <summary>The alpha's box shown or hidden; unsqueezed against the frame's 4:3 pixel like the version line.</summary>
    private void fShowAlphaInfo(bool pbShow)
    {
        if (mOAlphaInfoBox == null)
            return;

        if (pbShow)
        {
            float lfFactor = UWClassicScreen.HorizontalPixelFactor;

            mOAlphaInfoBox.rectTransform.localScale = new Vector3(lfFactor > 0f ? 1f / lfFactor : 1f, 1f, 1f);
            mOAlphaInfoBox.rectTransform.sizeDelta = new Vector2(AlphaInfoWidth * (lfFactor > 0f ? lfFactor : 1f), AlphaInfoHeight);
            mOAlphaInfoText.rectTransform.sizeDelta = mOAlphaInfoBox.rectTransform.sizeDelta - new Vector2(16f, 10f);
            mOAlphaInfoText.text = UWDataImport.UWData.UWText.T("menu.uw2_alpha_info");
        }

        mOAlphaInfoBox.gameObject.SetActive(pbShow);
    }

    /// <summary>The "i" and its box while the second game's buttons show (true: the click or key is taken).</summary>
    internal bool UpdateAlphaInfo()
    {
        if (mOAlphaInfoBox == null || mOAlphaInfoButton == null || !mOAlphaInfoButton.gameObject.activeSelf)
            return false;

        if (mOAlphaInfoBox.gameObject.activeSelf)
        {
            if (UWPointer.LeftPressed || UWPointer.RightPressed
                || (UWInput.HasKeyboard && UWInput.Keyboard.escapeKey.wasPressedThisFrame))
                fShowAlphaInfo(false);

            return true;
        }

        if (!UWPointer.LeftPressed
            || !RectTransformUtility.RectangleContainsScreenPoint(mOAlphaInfoButton.rectTransform, UWPointer.Position, null))
            return false;

        fShowAlphaInfo(true);

        return true;
    }

    /// <summary>The second game's Create Character (UW2 plan phase 3 step 5): its own creation screen,
    /// whose "Yes" starts the session.</summary>
    private void fOpenCharacterCreation()
    {
        if (mOCreation == null)
        {
            mOCreation = mOMenu.GetComponent<UWCharacterCreationScreenUw2>();

            if (mOCreation == null)
                mOCreation = mOMenu.gameObject.AddComponent<UWCharacterCreationScreenUw2>();

            mOCreation.Init(mOMenu.Data);
        }

        mOMenu.MenuMode = UWMainMenu.Mode.CharacterCreation;
        mOCreation.Show();

        if (!mOCreation.IsOpen)
            mOMenu.ShowButtons();
    }

    /// <summary>The buttons: the pad, the keys and the pointer (fInput), the light, and what was chosen.</summary>
    internal void UpdateButtons()
    {
        mOMenu.StepByPad(mOMenu.Buttons, miShown);

        // The switch line one entry after the buttons for the keys (UWMainMenu.SetSwitchKeyLit, per user 2026-12-14).
        bool lbSwitch = mOMenu.HasSwitch;
        int liChosen = fInput(miShown + (lbSwitch ? 1 : 0), fButtonAt, false, out bool _);

        fLightButtons();
        mOMenu.SetSwitchKeyLit(lbSwitch && miLit == miShown);

        if (lbSwitch && liChosen == miShown)
            mOMenu.ChooseSwitch();
        else if (liChosen == UWMainMenu.CreateCharacterButton)
            fOpenCharacterCreation();
        else if (liChosen == UWMainMenu.JourneyOnwardButton)
            fShowSaveList();
        else if (liChosen == UWMainMenu.IntroductionButton)
            mOMenu.PlayCutscenes(UWMainMenu.IntroductionCutscene, IntroductionSecondCutscene);
        else if (liChosen == UWMainMenu.AcknowledgementsButton)
            mOMenu.PlayCutscenes(UWMainMenu.AcknowledgementsCutscene);
    }

    /// <summary>The second game's introduction is two cutscenes, 0 then 1 (MAINMENU.C:211-212, do_intro_scene).</summary>
    private const int IntroductionSecondCutscene = 1;

    private void fLightButtons()
    {
        for (int liAt = 0; liAt < UWMainMenu.ButtonCount; liAt++)
            mOMenu.SetButton(liAt, liAt == miLit);
    }

    private int fButtonAt()
    {
        for (int liAt = 0; liAt < miShown; liAt++)
        {
            if (UWScreenUi.IsMouseOver(mOMenu.Buttons[liAt]))
                return liAt;
        }

        return -1;
    }

    private int fSaveAt()
    {
        for (int liAt = 0; liAt < mOSlots.Count; liAt++)
        {
            if (UWScreenUi.IsMouseOver(mOMenu.SaveLabels[liAt]))
                return liAt;
        }

        return -1;
    }

    /// <summary>
    /// parse_start_input and parse_start_mouse over piCount entries: the light moved by the keys and kept
    /// inside them, a press followed (the entry under the pointer lit while held), and what was chosen -
    /// the entry let go on, or the lit one on Enter; -1 for none. pbBack: Escape or Alt+X in the list.
    /// </summary>
    private int fInput(int piCount, System.Func<int> pFUnderPointer, bool pbList, out bool pbBack)
    {
        pbBack = false;

        // The gamepad steps the pointer over the buttons (mOMenu.StepByPad): the light follows it, as the keys move it (per user
        // 2026-11-19: the pointer stood on one button and another stayed lit). The mouse lights only while pressed, as
        // the original's mousopt.
        if (UWGamepad.IsActive && !mbButtonPress)
        {
            int liUnderPad = pFUnderPointer();

            if (liUnderPad >= 0)
                miLit = liUnderPad;
        }

        // The buttons through UWPointer: the system mouse's and the gamepad's (A clicks; per user 2026-11-19 the pad
        // stepped through the menu but could not choose - Mouse.current is the system mouse alone).
        if (UWPointer.HasMouse)
        {
            if (!mbButtonPress && UWPointer.AnyPressed)
                mbButtonPress = true;

            if (mbButtonPress)
            {
                int liUnder = pFUnderPointer();

                if (liUnder >= 0)
                    miLit = liUnder;

                if (UWPointer.AnyHeld)
                    return -1;

                mbButtonPress = false;

                return liUnder;
            }
        }

        // The keys, parse_start_input's (UWMainMenu.StepByKeys, shared with the first game's menu since 2026-12-14).
        return UWMainMenu.StepByKeys(ref miLit, piCount, pbList, out pbBack) ? miLit : -1;
    }

    /// <summary>do_journey: the saves found, their descriptions in order, the first lit.</summary>
    private void fShowSaveList()
    {
        mOMenu.MenuMode = UWMainMenu.Mode.SaveList;
        mOMenu.ShowSwitch(false);
        mbButtonPress = false;
        miLit = 0;
        miDrawnLit = -1;

        for (int liAt = 0; liAt < UWMainMenu.ButtonCount; liAt++)
            mOMenu.Buttons[liAt].gameObject.SetActive(false);

        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        mOSlots.Clear();

        for (int liSlot = 1; liSlot <= UWSavegameSlots.SlotCount; liSlot++)
        {
            if (UWSavegameSlots.Exists(lsRoot, liSlot))
            {
                mOMenu.SaveNames[mOSlots.Count] = UWSavegameSlots.GetName(lsRoot, liSlot);
                mOSlots.Add(liSlot);
            }
        }

        for (int liAt = 0; liAt < mOMenu.SaveLabels.Length; liAt++)
            mOMenu.SaveLabels[liAt].gameObject.SetActive(liAt < mOSlots.Count);

        fDrawSaveLabels();
    }

    /// <summary>draw_start_buttons with text: each description cut to 0x13E columns, centred on x 0xA0 at
    /// y 100 - i * 0x16, the lit one in colour 7, the others in 0xCD.</summary>
    private void fDrawSaveLabels()
    {
        if (miDrawnLit == miLit)
            return;

        miDrawnLit = miLit;

        UWFont lOFont = mOMenu.Data.Fonts.Get(UWFonts.FontType.Big);
        Color32 lOLit = UWColourVision.Apply(UWScreenUi.GetColour(mOMenu.Data.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListLitColour));
        Color32 lOPlain = UWColourVision.Apply(UWScreenUi.GetColour(mOMenu.Data.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListColour));

        for (int liAt = 0; liAt < mOSlots.Count; liAt++)
        {
            string lsName = mOMenu.SaveNames[liAt] ?? string.Empty;

            while (lsName.Length > 0 && fBigWidth(lOFont, lsName) > UWClassicLayoutUw2.MainMenu.ListWidth)
                lsName = lsName.Substring(0, lsName.Length - 1);

            int liWidth = fBigWidth(lOFont, lsName);

            UWScreenUi.Place(mOMenu.SaveLabels[liAt], UWClassicLayoutUw2.MainMenu.ListCentre - (liWidth / 2),
                UWScreenUi.ScreenHeight - 1 - (UWClassicLayoutUw2.MainMenu.ListTop - (liAt * UWClassicLayoutUw2.MainMenu.ListStep)));
            UWScreenUi.SetText(mOMenu.SaveLabels[liAt], lOFont, lsName, liAt == miLit ? lOLit : lOPlain, liWidth + 1, false);
        }
    }

    private static int fBigWidth(UWFont pOFont, string psText)
    {
        return pOFont != null && !string.IsNullOrEmpty(psText) ? pOFont.MeasureText(psText, 0, UWFontRenderer.CharacterSpacing) : 0;
    }

    /// <summary>The save list: back, the light, the one chosen and its reenter.</summary>
    internal void UpdateSaveList()
    {
        if (mfReenterTime >= 0f)
        {
            if (Time.unscaledTime - mfReenterTime < ReenterSeconds)
                return;

            string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

            mfReenterTime = -1f;
            mOMenu.CloseForSession();
            UWGameStart.LoadSave(UWSavegameSlots.GetSlotPath(lsRoot, miReenterSlot));

            return;
        }

        mOMenu.StepByPad(mOMenu.SaveLabels, mOSlots.Count);

        int liChosen = fInput(mOSlots.Count, fSaveAt, true, out bool lbBack);

        if (lbBack)
        {
            mOMenu.ShowButtons();

            return;
        }

        fDrawSaveLabels();

        if (liChosen < 0)
            return;

        // do_journey: the screen alone again and the message, then the restore.
        miReenterSlot = mOSlots[liChosen];

        foreach (RawImage lOLabel in mOMenu.SaveLabels)
            lOLabel.gameObject.SetActive(false);

        UWFont lOFont = mOMenu.Data.Fonts.Get(UWFonts.FontType.Big);
        string lsReenter = UWText.Block(mOMenu.Data, 1, UWClassicLayoutUw2.MainMenu.ReenterString + 1, string.Empty);
        int liWidth = fBigWidth(lOFont, lsReenter);

        mOReenter.gameObject.SetActive(true);
        UWScreenUi.Place(mOReenter, ((UWScreenUi.ScreenWidth - liWidth) / 2) + UWClassicLayoutUw2.MainMenu.ReenterShift,
            UWScreenUi.ScreenHeight - 1 - UWClassicLayoutUw2.MainMenu.ReenterY);
        UWScreenUi.SetText(mOReenter, lOFont, lsReenter,
            UWColourVision.Apply(UWScreenUi.GetColour(mOMenu.Data.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListLitColour)),
            liWidth + 1, false);

        mfReenterTime = Time.unscaledTime;
    }
}
