using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// WHAT BOTH GAMES' CHARACTER CREATIONS DO ALIKE (twins Z2, 2026-12-16): one controller over a per-game view. The two
/// screens (UWCharacterCreationScreen, UWCharacterCreationScreenUw2) ran the same model (UWCharacterGeneration: both
/// games share CHRGEN.DAT and the rules of gen_char) with the same input written twice: pickopt's keys, mousopt's press,
/// the gamepad's stepping, Escape (gen_char's choice -1), the name's typing, showing and hiding with the clock's hold.
/// That is here now; each game keeps what differs: the book's drawing and layout, how an answer is lit, where the
/// pointer finds an answer, the name box, and the end (the first game rebuilds the scene at once, the second shows
/// "awakens . . ." first). Two rules of the name stay per game, as each CHARGEN.C has them: the first game's Escape
/// ends the name as Enter does and the name is trimmed, the second game's pickopt reads no Escape and takes no leading
/// space (EscapeEndsName, TakesLeadingSpace).
///
/// One game runs at a time, so the open and typing flags are one pair for both (IsAnyOpen, IsTypingName).
/// </summary>
public abstract class UWCharacterCreationScreenBase : MonoBehaviour
{
    /// <summary>Is a character creation shown? See UWScreenUi.IsScreenMenuOpen.</summary>
    public static bool IsAnyOpen { get; private set; }

    /// <summary>Is the player typing the name? Then Escape and the letter keys are the name's (UWBack, UWLetterGrid,
    /// UWTextEntryState).</summary>
    public static bool IsTypingName { get; private set; }

    public bool IsOpen { get; private set; }

    protected DataImport Data { get; private set; }

    protected UWCharacterGeneration Generation { get; private set; }

    protected Canvas ScreenCanvas { get; private set; }

    protected RectTransform Frame { get; private set; }

    protected UWFont Font { get; private set; }

    protected Color32 TextColour { get; private set; }

    protected FilterMode Filter { get; private set; } = FilterMode.Point;

    /// <summary>The lit answer, -1 for none.</summary>
    protected int Selected { get; private set; } = -1;

    /// <summary>What has been typed of the name.</summary>
    protected string Typed { get; private set; } = string.Empty;

    private bool mbPress;

    private UWCharacterGeneration.Stage meLitStage;

    private bool mbNameAboveGrid;

    private UWTextEntry mONameEntry;

    private UWControlScheme mOControls;

    private readonly UWPadEntryStepper mOPadStepper = new UWPadEntryStepper();

    private readonly List<Rect> mOPadRects = new List<Rect>();

    private string msSteppedStage;

    // ------------------------------------------------- What each game gives

    /// <summary>The palette and index of the book's text colour.</summary>
    protected abstract int TextPalette { get; }

    protected abstract int TextColourIndex { get; }

    /// <summary>The canvas's name in the scene.</summary>
    protected abstract string CanvasName { get; }

    /// <summary>The warning when CHRGEN.DAT or SKILLS.DAT is missing.</summary>
    protected abstract string MissingDataWarning { get; }

    /// <summary>The book and its fixed parts on Frame (the canvas is made; it is hidden afterwards).</summary>
    protected abstract void BuildScreen();

    /// <summary>After the model's Begin, before the first drawing (the first game reads the start square).</summary>
    protected virtual void OnOpening()
    {
    }

    /// <summary>Before any input each frame; true when the frame is the view's (the second game's "awakens").</summary>
    protected virtual bool UpdateView()
    {
        return false;
    }

    /// <summary>The left page and the question with its answers, drawn anew for the model's stage; the answers
    /// unlit. The name box is the view's at the name's stage (PlaceNameBox).</summary>
    protected abstract void Draw();

    /// <summary>The answers on the right page.</summary>
    protected abstract int AnswerCount { get; }

    /// <summary>An answer's picture, for the gamepad's stepping and the pointer.</summary>
    protected abstract RawImage AnswerImage(int piAnswer);

    /// <summary>The answers in a row: the arrows move by one or by a row.</summary>
    protected abstract int Columns { get; }

    /// <summary>The lit answer moves: the old one back to plain (-1 for none), the new one lit.</summary>
    protected abstract void ShowLight(int piOld, int piNew);

    /// <summary>The answer under the pointer, -1 for none: by default the answer whose picture is under it.</summary>
    protected virtual int AnswerUnderPointer()
    {
        for (int liAt = 0; liAt < AnswerCount; liAt++)
        {
            if (UWScreenUi.IsMouseOver(AnswerImage(liAt)))
                return liAt;
        }

        return -1;
    }

    /// <summary>"Yes" to keeping the character: the game starts (at once or after a last picture).</summary>
    protected abstract void Finish();

    /// <summary>The name box and its prompt, at the original's row or above the letter grid (NameAboveGrid).</summary>
    protected abstract void PlaceNameBox();

    /// <summary>The typed name drawn (Typed).</summary>
    protected abstract void ShowTyped();

    /// <summary>The first game's Escape ends the name as Enter does (uw1 CHARGEN.C:637-641); the second game's pickopt
    /// reads none.</summary>
    protected abstract bool EscapeEndsName { get; }

    /// <summary>A space as the name's first character: the first game takes it and trims the name at the end, the
    /// second game's pickopt refuses it.</summary>
    protected abstract bool TakesLeadingSpace { get; }

    // ------------------------------------------------- Showing

    public void Init(DataImport pOData)
    {
        // Static, so it survives the scene restart - freshly loaded, nothing is open.
        IsAnyOpen = false;
        IsTypingName = false;

        Data = pOData;
        Generation = new UWCharacterGeneration(pOData.Strings, pOData.MiscDataFiles);
        TextColour = UWScreenUi.GetColour(pOData.Palettes, TextPalette, TextColourIndex);

        if (UnderworldRevisited.UWSettings.Instance != null)
            Filter = UnderworldRevisited.UWSettings.Instance.TextureFilterMode;
    }

    public void Show()
    {
        if (Data == null || Generation == null || !Generation.IsLoaded)
        {
            Debug.LogWarning(MissingDataWarning);
            return;
        }

        fEnsureCanvas();

        // The start of the LAST new game is long done by now. The flag is static and survives the scene restart on
        // purpose (UWMainMenu.WillAutoShow), but left standing it made the main menu believe that this creation, too,
        // had started a game when Escape closed it (per user, 2026-09-23).
        UWGameStart.CreationOpened();

        // The bonus points dealt by hand when chosen (the first game's deviation, per user 2026-10-01).
        Generation.ManualAttributes = UWUserSettings.ManualAttributes;
        Generation.Begin();
        OnOpening();

        ScreenCanvas.gameObject.SetActive(true);
        IsOpen = true;
        IsAnyOpen = true;
        Selected = -1;

        fSetModal(true);
        UWGameClock.Hold(UWGameClock.CharacterCreationHold);

        Refresh();
    }

    public void Hide()
    {
        fEndTyping();

        IsOpen = false;
        IsAnyOpen = false;

        if (ScreenCanvas != null)
            ScreenCanvas.gameObject.SetActive(false);

        // The main menu takes over the lock and the time again right away, if it is still there.
        fSetModal(false);
        UWGameClock.Release(UWGameClock.CharacterCreationHold);
    }

    // ------------------------------------------------- Input

    private void Update()
    {
        if (!IsOpen || UpdateView())
            return;

        if (Generation.CurrentStage == UWCharacterGeneration.Stage.Name)
        {
            fUpdateTyping();
            return;
        }

        if (IsTypingName)
            fEndTyping();

        Keyboard lOKeys = UWInput.Keyboard;

        // B as Escape (the chain, UWBack), Alt+X too.
        if (UWBack.Takes(UWBackOwner.CharacterCreation) || (lOKeys != null && lOKeys.altKey.isPressed && lOKeys.xKey.wasPressedThisFrame))
        {
            fBack();
            return;
        }

        fStepByPad();

        if (fFollowPress())
            return;

        // PICKOPT'S KEYS (uw1 game/CHARGEN.C:419-519, the second game's the same): the arrows move the light by one or
        // by a row, Home and Page Up to the first answer, End and Page Down to the last, Enter chooses the lit one.
        int liCount = AnswerCount;

        if (lOKeys == null || liCount == 0)
            return;

        int liSelected = Selected;

        if (lOKeys.downArrowKey.wasPressedThisFrame)
            liSelected = fMove(Columns);
        else if (lOKeys.upArrowKey.wasPressedThisFrame)
            liSelected = fMove(-Columns);
        else if (lOKeys.rightArrowKey.wasPressedThisFrame)
            liSelected = fMove(1);
        else if (lOKeys.leftArrowKey.wasPressedThisFrame)
            liSelected = fMove(-1);
        else if (lOKeys.homeKey.wasPressedThisFrame || lOKeys.pageUpKey.wasPressedThisFrame)
            liSelected = 0;
        else if (lOKeys.endKey.wasPressedThisFrame || lOKeys.pageDownKey.wasPressedThisFrame)
            liSelected = liCount - 1;
        else if (UWTextEntry.EnterPressed && Selected >= 0)
        {
            fChoose(Selected);
            return;
        }

        Light(liSelected);
    }

    private int fMove(int piStep)
    {
        int liSelected = Selected + piStep;

        return liSelected < 0 ? 0 : liSelected >= AnswerCount ? AnswerCount - 1 : liSelected;
    }

    /// <summary>selopt: the answer lit, the one lit before back to plain.</summary>
    protected void Light(int piAnswer)
    {
        if (piAnswer < 0 || piAnswer >= AnswerCount || piAnswer == Selected)
            return;

        int liOld = Selected;

        Selected = piAnswer;
        ShowLight(liOld, piAnswer);
    }

    /// <summary>
    /// MOUSOPT (uw1 CHARGEN.C:376-413): any button's press lights the answer under the pointer while it is held - the
    /// last one lit stays lit off the answers - and letting go over an answer chooses it. True while a press is followed.
    /// The system mouse's buttons and the gamepad's (A) through UWPointer.
    /// </summary>
    private bool fFollowPress()
    {
        if (!UWPointer.HasMouse)
            return false;

        if (!mbPress && UWPointer.AnyPressed)
            mbPress = true;

        if (!mbPress)
            return false;

        int liAnswer = AnswerUnderPointer();

        if (liAnswer >= 0)
            Light(liAnswer);

        if (UWPointer.AnyHeld)
            return true;

        mbPress = false;

        if (liAnswer >= 0)
            fChoose(liAnswer);

        return true;
    }

    /// <summary>
    /// THE GAMEPAD (UWPadEntryStepper, per user 2026-10-08 and 2026-11-19: as in the other menus): the d-pad and the
    /// walk stick put the pointer onto the answers and A chooses. A new question snaps onto its first answer - not the
    /// manual dealing of the points, whose plus and minus are pressed again and again: its answers change with every
    /// point, the pointer stays where it is. While the pad drives the pointer the lit answer follows it.
    /// </summary>
    private void fStepByPad()
    {
        mOPadRects.Clear();

        for (int liAt = 0; liAt < AnswerCount; liAt++)
        {
            Rect lORect = UWScreenUi.ScreenRectOf(AnswerImage(liAt));

            if (lORect.width > 0f)
                mOPadRects.Add(lORect);
        }

        string lsStage = Generation.CurrentStage == UWCharacterGeneration.Stage.Attributes
            ? Generation.CurrentStage.ToString()
            : Generation.CurrentStage + "|" + string.Join("|", Generation.Choices);

        if (lsStage != msSteppedStage)
        {
            msSteppedStage = lsStage;
            mOPadStepper.Opened();
            return;
        }

        mOPadStepper.Update(mOPadRects);

        if (UWGamepad.IsActive && !mbPress)
            Light(AnswerUnderPointer());
    }

    /// <summary>Escape (gen_char's choice -1, CHARGEN.C:573-578): from the first question back to the main menu, from
    /// any other the creation starts again.</summary>
    private void fBack()
    {
        if (Generation.CurrentStage == UWCharacterGeneration.Stage.Sex)
        {
            Hide();
            return;
        }

        Generation.Begin();
        Refresh();
    }

    private void fChoose(int piChoice)
    {
        UWCharacterGeneration.Stage leBefore = Generation.CurrentStage;

        Generation.Choose(piChoice);

        if (leBefore == UWCharacterGeneration.Stage.Confirm && Generation.CurrentStage == UWCharacterGeneration.Stage.Done)
        {
            Finish();
            return;
        }

        Refresh();
    }

    // ------------------------------------------------- The name

    /// <summary>Whether the name box stands above the letter grid (placed so by PlaceNameBox).</summary>
    protected bool NameAboveGrid => mbNameAboveGrid;

    private void fUpdateTyping()
    {
        if (!IsTypingName)
        {
            IsTypingName = true;
            Typed = string.Empty;
            fNameEntry().Begin();
            ShowTyped();
        }

        // The letter grid shown or gone: the box moves above it or back.
        if (UWLetterGrid.IsShown != mbNameAboveGrid)
        {
            mbNameAboveGrid = UWLetterGrid.IsShown;
            PlaceNameBox();
            ShowTyped();
        }

        // Escape: the first game's ends the name as Enter does, without a name typed it stays here (the original
        // would go on with the old name, ours has none); the second game's press is the name's and goes nowhere.
        bool lbEscape = UWBack.Takes(UWBackOwner.CharacterName);

        if ((lbEscape && EscapeEndsName) || UWTextEntry.EnterPressed)
        {
            string lsName = TakesLeadingSpace ? Typed.Trim() : Typed;

            if (lsName.Length == 0)
                return;

            fEndTyping();
            Generation.SetName(lsName);
            Refresh();
            return;
        }

        if (UWTextEntry.BackspacePressed && Typed.Length > 0)
        {
            Typed = Typed.Substring(0, Typed.Length - 1);
            ShowTyped();
        }

        // Where no text events arrive (Linux), the keys themselves (UWTypedKeys).
        fNameEntry().ReadKeys();
    }

    /// <summary>The name's typing (UWTextEntry): printable ASCII and the language's letters a save keeps (the German
    /// umlauts and sharp s as their Latin-1 byte in PLAYER.DAT; the letter grid offers them).</summary>
    private UWTextEntry fNameEntry()
    {
        if (mONameEntry == null)
            mONameEntry = new UWTextEntry(fOnTyped, UWTextEntry.IsTypeableAndStorable);

        return mONameEntry;
    }

    /// <summary>A typed character (pickopt): up to 29 while the pen stays inside the box, the prompt's and the typed
    /// text's width as the original pen moves (UWCharacterGeneration.AcceptsNameCharacter).</summary>
    private void fOnTyped(char pcChar)
    {
        if (!IsTypingName || (!TakesLeadingSpace && Typed.Length == 0 && char.IsWhiteSpace(pcChar)))
            return;

        if (!UWCharacterGeneration.AcceptsNameCharacter(Typed.Length, Width(Generation.QuestionText + Typed)))
            return;

        Typed += pcChar;
        ShowTyped();
    }

    private void fEndTyping()
    {
        IsTypingName = false;

        if (mONameEntry != null)
            mONameEntry.End();
    }

    // ------------------------------------------------- Drawing

    /// <summary>Everything anew after each answer (gen_char's loop): the view draws, then the first answer is lit -
    /// pickopt's selopt(opt, 0) - except in the manual dealing of the points, which keeps its light from point to
    /// point.</summary>
    protected void Refresh()
    {
        UWCharacterGeneration.Stage leStage = Generation.CurrentStage;
        bool lbKeepLight = leStage == UWCharacterGeneration.Stage.Attributes && meLitStage == leStage;
        int liKept = Selected;

        meLitStage = leStage;
        mbPress = false;
        Selected = -1;

        if (leStage == UWCharacterGeneration.Stage.Name)
            mbNameAboveGrid = UWLetterGrid.IsShown;

        Draw();

        if (AnswerCount > 0)
            Light(lbKeepLight && liKept >= 0 ? Mathf.Min(liKept, AnswerCount - 1) : 0);
    }

    /// <summary>A text's width in the creation's font.</summary>
    protected int Width(string psText)
    {
        return Font != null && !string.IsNullOrEmpty(psText) ? Font.MeasureText(psText, 0, UWFontRenderer.CharacterSpacing) : 0;
    }

    private void fSetModal(bool pbModal)
    {
        if (mOControls == null)
            mOControls = GetComponentInParent<UWControlScheme>();

        if (mOControls == null)
            mOControls = UWScene.ControlScheme;

        if (mOControls != null)
            mOControls.SetUiModal("character creation", pbModal);

        if (pbModal)
            UWPointer.IsShown = true;
    }

    private void fEnsureCanvas()
    {
        if (ScreenCanvas != null)
            return;

        Font = Data.Fonts.Get(UWFonts.FontType.CharacterGeneration);
        ScreenCanvas = UWScreenUi.CreateCanvas(transform, CanvasName, UWUiSorting.CharacterCreation, out RectTransform lOFrame);
        Frame = lOFrame;

        BuildScreen();
        ScreenCanvas.gameObject.SetActive(false);
    }
}
