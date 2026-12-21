using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// The original's character creation - the display for UWCharacterGeneration.
///
/// CHARGEN.BYT (palette 3) is the book: on the left the page with name, sex and class
/// in the upper box, below that body and attributes, at the bottom the skills; on the right the
/// empty page for question and answers. The answers are buttons from CHRBTNS.GR (image
/// 0, 67x16, under the pointer the focus frame image 2 on top), the faces are frames (image 3,
/// focus image 5) with the portraits 7
/// to 16, the bodies images 17 to 26, the name box image 6. The font is
/// FONTCHAR.SYS.
///
/// THE LAYOUT OF THE PARTS comes from the reference scene (Underworld.tscn, 1280x800, so
/// divided by four) and its button formula (uimanager.CalculateChargenButtonPosition):
/// one column at x 212, two columns at 175 and 250, row pitch 17.5 around the centre 100;
/// the faces at x 212 with pitch 36 around the centre 75. The text colour is palette 3,
/// index 0x49 - the reference names a palette 9, which does not exist.
///
/// At the end comes "Keep this character?": Yes builds the PLAYER.DAT (UWPlayerData.BuildNewCharacter),
/// stores it statically here and restarts the scene - UWLevelLoader picks it up on
/// start and places the character in the starting room. No intro follows (per user,
/// 2026-09-14: the original does not play it after character creation).
/// No starts over. Escape goes back to the main menu.
///
/// The input, the name's typing, showing and hiding are UWCharacterCreationScreenBase's, shared with the second game
/// (twins Z2, 2026-12-16); this class draws the book and starts the game.
/// </summary>
public class UWCharacterCreationScreen : UWCharacterCreationScreenBase
{
    private const int ScreenPalette = 3;

    private const int TextColourIndexUw1 = 0x49;

    // CHRBTNS.GR
    //
    // THE FOCUS IS A FRAME, NOT A DIFFERENT IMAGE. Image 0 is the whole button, stone with
    // frame and black outline. Image 1 is the same frame alone, index 0 inside; image 2
    // a frame in other colours (4F/57/89 instead of 5C/5E), likewise index 0 inside. Shown
    // under the pointer is image 2 over the button, with a transparent interior - in the
    // user's photos of the original (DOSBox-Staging, 2026-09-11) barely visible, in the
    // old DOSBox more clearly. Until then we swapped to image 1 and got a
    // black box. The face frames the same way: 3 the frame, 5 the focus.
    private const int ButtonImage = 0;

    private const int ButtonFocusImage = 2;

    private const int PortraitFrameImage = 3;

    private const int PortraitFrameFocusImage = 5;

    private const int NameBoxImage = 6;

    private const int MalePortraitImage = 7;

    private const int FemalePortraitImage = 12;

    private const int MaleBodyImage = 17;

    private const int FemaleBodyImage = 22;

    /// <summary>The boxes of the texts are UWClassicFit.Creation's (translation 5.2), so the fit check
    /// (uwdump fit) measures against the very widths drawn here.</summary>
    private const int ButtonWidth = UWClassicFit.Creation.ButtonWidth;

    private const int ButtonHeight = 16;

    private const int PortraitSize = 35;

    // Layout (reference scene divided by four)
    private const int NameLeft = 23;

    private const int NameTop = 10;

    private const int SexLeft = 18;

    private const int ClassLeft = 88;

    private const int SexClassTop = 24;

    private const int BodyLeft = 33;

    private const int BodyTop = 44;

    private const int StatLabelLeft = 87;

    private const int StatValueLeft = 130;

    private const int StatTop = 49;

    private const int SkillLabelLeft = 18;

    private const int SkillValueLeft = 125;

    private const int SkillTop = 130;

    private const int NameBoxLeft = 167;

    /// <summary>
    /// THE NAME BOX WHERE THE ORIGINAL DRAWS IT (per user 2026-11-19, as in the second game): CHARGEN.C's y 0x6B, counted
    /// up from the bottom row - the middle of the right page, where the gamepad's letter grid stands. While the grid is
    /// shown the box goes up to row 25 (NameBoxTopAboveGrid), where it stood always from 2026-09-15 to 2026-11-19.
    /// </summary>
    private const int NameBoxTop = UWScreenUi.ScreenHeight - 1 - 0x6B;

    /// <summary>The name box's row while the letter grid is shown.</summary>
    private const int NameBoxTopAboveGrid = 25;

    /// <summary>The name box (its prompt and input are inside it) at the original's row, or above the letter grid.</summary>
    protected override void PlaceNameBox()
    {
        UWScreenUi.Place(mONameBox, NameBoxLeft, NameAboveGrid ? NameBoxTopAboveGrid : NameBoxTop);
    }

    private const int NamePromptLeft = 5;

    private const int NameInputLeft = 41;

    private const int NameTextTop = 4;

    private const int SingleColumnLeft = 212;

    private const int FirstColumnLeft = 175;

    private const int SecondColumnLeft = 250;

    private const float RowPitch = 17.5f;

    private const int RowCentre = 100;

    private const int PortraitPitch = 36;

    private const int PortraitCentre = 75;

    /// <summary>The question is centred above the column, as wide as the right page.</summary>
    private const int QuestionLeft = 176;

    private const int QuestionWidth = UWClassicFit.Creation.QuestionWidth;

    private const int LabelWidth = UWClassicFit.Creation.LabelWidth;

    /// <summary>Up to this many answers one column, above that two (reference).</summary>
    private const int SingleColumnLimit = 8;

    private static bool mbIntroRequested;

    /// <summary>Once after creation: the intro is due.</summary>
    public static bool TakeIntroRequest()
    {
        bool lbResult = mbIntroRequested;

        mbIntroRequested = false;

        return lbResult;
    }

    private class Button
    {
        public RawImage Image;

        public RawImage Label;

        public RawImage Portrait;

        /// <summary>The focus frame, topmost.</summary>
        public RawImage Focus;
    }

    private RawImage mOBackground;
    private RawImage mOQuestion;
    private RawImage mOName;
    private RawImage mOSex;
    private RawImage mOClass;
    private RawImage mOBody;
    private RawImage mOStatLabels;
    private RawImage mOStatValues;
    private RawImage mOSkillLabels;
    private RawImage mOSkillValues;
    private RawImage mONameBox;
    private RawImage mONamePrompt;
    private RawImage mONameInput;
    private readonly List<Button> mOButtons = new List<Button>();
    private readonly Dictionary<int, Texture2D> mOImages = new Dictionary<int, Texture2D>();

    /// <summary>The answers in a row of this question: two for a long list, else one (fBuildChoiceButtons).</summary>
    private int miColumns = 1;

    protected override int TextPalette => ScreenPalette;

    protected override int TextColourIndex => TextColourIndexUw1;

    protected override string CanvasName => "UW Character Creation";

    protected override string MissingDataWarning => "Character creation: CHRGEN.DAT or SKILLS.DAT is missing.";

    protected override int AnswerCount => mOButtons.Count;

    protected override RawImage AnswerImage(int piAnswer) => mOButtons[piAnswer].Image;

    protected override int Columns => miColumns;

    /// <summary>ESCAPE ENDS THE NAME AS ENTER DOES (cleanup plan 2, U17, 2026-11-27; uw1 CHARGEN.C:637-641: pickopt
    /// returns the typed text, which becomes the name when there is one). Until then it left the creation.</summary>
    protected override bool EscapeEndsName => true;

    protected override bool TakesLeadingSpace => true;

    protected override void OnOpening()
    {
        fTakeStart();
    }

    /// <summary>The lit answer: its focus frame on, the others off.</summary>
    protected override void ShowLight(int piOld, int piNew)
    {
        for (int liAt = 0; liAt < mOButtons.Count; liAt++)
        {
            if (mOButtons[liAt].Focus != null)
                mOButtons[liAt].Focus.enabled = liAt == piNew;
        }
    }

    protected override void Finish()
    {
        fStartGame();
    }

    /// <summary>
    /// WHERE THE NEW GAME STARTS, AS THE MODS STAND NOW (per user, 2026-11-09: an editor's package switched off in
    /// the Mods window still moved the start - the main menu ran on the data of the program's start, and the
    /// scene's restart after the creation came too late): the mod folder scanned and its packages pinned again,
    /// and the square the program holds (a randomizer may have moved it; UWStartSquare) and its floor's height
    /// (player_setup) read from the files the new game will load - UWSettings.DataPath, which applies them.
    /// </summary>
    private void fTakeStart()
    {
        UWGameData lOGameData = Data.GameData;

        if (lOGameData == null)
            return;

        UWMods.Rescan();
        UWMods.PinGameFiles(UnderworldRevisited.UWSettings.Game);

        IUWGameProfile lOProfile = lOGameData.Profile;
        string lsData = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.DataPath : null;

        if (string.IsNullOrEmpty(lsData))
            lsData = lOGameData.DataPath;

        bool lbProgram = UWGameData.TryReadStartSquare(lsData, lOProfile, out int liStartX, out int liStartY);

        Generation.ProgramStartX = lbProgram ? liStartX : -1;
        Generation.ProgramStartY = lbProgram ? liStartY : -1;
        Generation.StartHeight = (piX, piY) => UWGameData.TryReadStartHeight(lsData, lOProfile, piX, piY, out int liZ) ? liZ : (int?)null;
    }

    /// <summary>Yes at "Keep this character?": build the character, restart the scene - see class comment.</summary>
    private void fStartGame()
    {
        byte[] lyPlayerData = Generation.BuildPlayerData();

        // No intro after creating a character: in the original the game starts directly
        // (per user, 2026-09-14). The intro is only played from the main menu.
        mbIntroRequested = false;

        Debug.Log(string.Format("[Creation] {0}, {1} {2}, Str {3} Dex {4} Int {5} - rebuilding scene.",
            Generation.Name, Generation.SexName, Generation.ClassName,
            Generation.Strength, Generation.Dexterity, Generation.Intelligence));

        // Black already in THIS frame, before the rebuild - otherwise you see the
        // old world for one frame (see UWScreenUi.ShowLoadingCover).
        UWScreenUi.ShowLoadingCover();

        Hide();
        UWGameStart.StartNewCharacter(lyPlayerData);
    }

    // ------------------------------------------------------------------
    // Display
    // ------------------------------------------------------------------

    /// <summary>The typed name with its cursor.</summary>
    protected override void ShowTyped()
    {
        UWScreenUi.SetText(mONameInput, Font, Typed + "_", TextColour, LabelWidth, false);
    }

    /// <summary>Everything anew after each answer: left page and the question on the right (the light is the
    /// base's, UWCharacterCreationScreenBase.Refresh).</summary>
    protected override void Draw()
    {
        fClearButtons();

        UWCharacterGeneration.Stage leStage = Generation.CurrentStage;

        // Left page
        UWScreenUi.SetText(mOName, Font, Generation.Name, TextColour, LabelWidth, false);
        UWScreenUi.SetText(mOSex, Font, leStage > UWCharacterGeneration.Stage.Sex ? Generation.SexName : null,
            TextColour, UWClassicFit.Creation.SexClassWidth, false);
        UWScreenUi.SetText(mOClass, Font, Generation.ClassName, TextColour, UWClassicFit.Creation.SexClassWidth, false);

        if (leStage > UWCharacterGeneration.Stage.Portrait)
        {
            int liBody = (Generation.IsFemale ? FemaleBodyImage : MaleBodyImage) + Generation.Body;
            UWScreenUi.SetTexture(mOBody, fGetImage(liBody, true));
        }
        else
        {
            mOBody.enabled = false;
        }

        if (Generation.CharacterClass >= 0)
        {
            List<string> lOLabels = new List<string>();
            List<string> lOValues = new List<string>();

            for (int liAt = 0; liAt < 4; liAt++)
                lOLabels.Add(Generation.GetAttributeLabel(liAt));

            lOValues.Add(Generation.Strength.ToString());
            lOValues.Add(Generation.Dexterity.ToString());
            lOValues.Add(Generation.Intelligence.ToString());
            lOValues.Add(Generation.MaxVitality.ToString());

            UWScreenUi.SetText(mOStatLabels, Font, lOLabels, TextColour, UWClassicFit.Creation.StatLabelWidth, false);
            UWScreenUi.SetText(mOStatValues, Font, lOValues, TextColour, UWClassicFit.Creation.ValueWidth, false);

            List<string> lOSkillLabels = new List<string>();
            List<string> lOSkillValues = new List<string>();

            for (int liSkill = 0; liSkill < UWCharacterGeneration.SkillNumberCount; liSkill++)
            {
                int liValue = Generation.GetSkill(liSkill);

                if (liValue == 0)
                    continue;

                lOSkillLabels.Add(Generation.GetSkillName(liSkill));
                lOSkillValues.Add(liValue.ToString());
            }

            UWScreenUi.SetText(mOSkillLabels, Font, lOSkillLabels, TextColour, UWClassicFit.Creation.SkillLabelWidth, false);
            UWScreenUi.SetText(mOSkillValues, Font, lOSkillValues, TextColour, UWClassicFit.Creation.ValueWidth, false);
        }
        else
        {
            UWTextLabel.Hide(mOStatLabels);
            UWTextLabel.Hide(mOStatValues);
            UWTextLabel.Hide(mOSkillLabels);
            UWTextLabel.Hide(mOSkillValues);
        }

        // Right page
        mONameBox.enabled = false;
        UWTextLabel.Hide(mONamePrompt);
        UWTextLabel.Hide(mONameInput);

        switch (leStage)
        {
            case UWCharacterGeneration.Stage.Portrait:
                UWTextLabel.Hide(mOQuestion);
                fBuildPortraitButtons();
                break;

            case UWCharacterGeneration.Stage.Name:
                UWTextLabel.Hide(mOQuestion);
                UWScreenUi.SetTexture(mONameBox, fGetImage(NameBoxImage, false));
                PlaceNameBox();
                UWScreenUi.SetText(mONamePrompt, Font, Generation.QuestionText, TextColour, UWClassicFit.Creation.NamePromptWidth, false);

                // THE TYPED NAME STARTS WHERE THE PROMPT ENDS (2026-10-06, per user: "der Text ist
                // zu nah am Doppelpunkt"): the prompt string of the game is "Name: " with its own
                // trailing space, so the input goes right after the measured prompt - as if both
                // were one line, which is how the original draws them - instead of the fixed 41.
                UWScreenUi.Place(mONameInput,
                    NamePromptLeft + Width(Generation.QuestionText), NameTextTop);
                ShowTyped();
                break;

            case UWCharacterGeneration.Stage.Done:
                UWTextLabel.Hide(mOQuestion);
                break;

            default:
                fBuildChoiceButtons();
                break;
        }
    }

    private void fBuildChoiceButtons()
    {
        int liCount = Generation.Choices.Count;
        int liColumns = liCount <= SingleColumnLimit ? 1 : 2;

        miColumns = liColumns;
        int liRows = liCount <= SingleColumnLimit ? liCount : liCount / 2;

        for (int liAt = 0; liAt < liCount; liAt++)
        {
            int liLeft = liColumns == 1 ? SingleColumnLeft : (liAt % liColumns == 0 ? FirstColumnLeft : SecondColumnLeft);
            int liTop = fRowTop(liRows, liAt / liColumns);

            Button lOButton = fCreateButton(liLeft, liTop, ButtonImage);

            lOButton.Label = UWUiKit.CreateRawImageAt((RectTransform)lOButton.Image.transform, "Text",
                0, (ButtonHeight - Font.Height) / 2);
            UWScreenUi.SetText(lOButton.Label, Font, Generation.Choices[liAt], TextColour, ButtonWidth, true);

            fAddFocus(lOButton, ButtonFocusImage);
            mOButtons.Add(lOButton);
        }

        UWScreenUi.Place(mOQuestion, QuestionLeft, fRowTop(liRows, -1));
        UWScreenUi.SetText(mOQuestion, Font, Generation.QuestionText, TextColour, QuestionWidth, true);
    }

    /// <summary>The reference's row formula, rounded.</summary>
    private static int fRowTop(int piRows, int piRow)
    {
        return Mathf.RoundToInt(RowCentre - (((piRows / 2) - piRow) * RowPitch));
    }

    private void fBuildPortraitButtons()
    {
        int liFirst = Generation.IsFemale ? FemalePortraitImage : MalePortraitImage;

        miColumns = 1;

        for (int liAt = 0; liAt < UWCharacterGeneration.PortraitCount; liAt++)
        {
            int liTop = PortraitCentre - ((2 - liAt) * PortraitPitch);

            Button lOButton = fCreateButton(SingleColumnLeft, liTop, PortraitFrameImage);

            lOButton.Portrait = UWUiKit.CreateRawImageAt((RectTransform)lOButton.Image.transform, "Face", 0, 0);
            UWScreenUi.SetTexture(lOButton.Portrait, fGetImage(liFirst + liAt, true));

            fAddFocus(lOButton, PortraitFrameFocusImage);
            mOButtons.Add(lOButton);
        }
    }

    /// <summary>The button itself, opaque - the black outline is part of it.</summary>
    private Button fCreateButton(int piLeft, int piTop, int piImage)
    {
        Button lOButton = new Button
        {
            Image = UWUiKit.CreateRawImageAt(Frame, "Answer", piLeft, piTop)
        };

        UWScreenUi.SetTexture(lOButton.Image, fGetImage(piImage, false));

        return lOButton;
    }

    /// <summary>The focus frame as the last child, so it lies above text and face.
    /// Transparent inside, visible only under the pointer.</summary>
    private void fAddFocus(Button pOButton, int piImage)
    {
        pOButton.Focus = UWUiKit.CreateRawImageAt((RectTransform)pOButton.Image.transform, "Focus", 0, 0);
        UWScreenUi.SetTexture(pOButton.Focus, fGetImage(piImage, true));
        pOButton.Focus.enabled = false;
    }

    private void fClearButtons()
    {
        // The labels' texts go back to UWTextTextures with the labels (UWTextLabel.OnDestroy); the
        // service owns the textures, so they are not destroyed here (cleanup step 5.5, 2026-10-19).
        foreach (Button lOButton in mOButtons)
            Destroy(lOButton.Image.gameObject);

        mOButtons.Clear();
    }

    /// <summary>An image from CHRBTNS.GR, built once per image and mode - opaque, or with
    /// transparent index 0 (see UWScreenUi.BuildTexture).</summary>
    private Texture2D fGetImage(int piIndex, bool pbZeroTransparent)
    {
        int liKey = (piIndex * 2) + (pbZeroTransparent ? 1 : 0);
        Texture2D lOTexture;

        if (mOImages.TryGetValue(liKey, out lOTexture))
            return lOTexture;

        lOTexture = UWScreenUi.BuildTexture(Data.Textures, UWTexture.TextureTypes.CHRBTNS, piIndex, Filter, pbZeroTransparent);
        mOImages[liKey] = lOTexture;

        return lOTexture;
    }

    protected override void BuildScreen()
    {
        mOBackground = UWUiKit.CreateRawImageAt(Frame, "Book", 0, 0);
        UWScreenUi.SetTexture(mOBackground, UWScreenUi.BuildTexture(Data.Textures, UWTexture.TextureTypes.CHARGEN, 0, Filter));

        mOName = UWUiKit.CreateRawImageAt(Frame, "Name", NameLeft, NameTop);
        mOSex = UWUiKit.CreateRawImageAt(Frame, "Sex", SexLeft, SexClassTop);
        mOClass = UWUiKit.CreateRawImageAt(Frame, "Class", ClassLeft, SexClassTop);
        mOBody = UWUiKit.CreateRawImageAt(Frame, "Body", BodyLeft, BodyTop);
        mOStatLabels = UWUiKit.CreateRawImageAt(Frame, "Attributes", StatLabelLeft, StatTop);
        mOStatValues = UWUiKit.CreateRawImageAt(Frame, "AttributeValues", StatValueLeft, StatTop);
        mOSkillLabels = UWUiKit.CreateRawImageAt(Frame, "Skills", SkillLabelLeft, SkillTop);
        mOSkillValues = UWUiKit.CreateRawImageAt(Frame, "SkillValues", SkillValueLeft, SkillTop);

        mOQuestion = UWUiKit.CreateRawImageAt(Frame, "Question", QuestionLeft, 0);

        mONameBox = UWUiKit.CreateRawImageAt(Frame, "NameBox", NameBoxLeft, NameBoxTop);
        mONamePrompt = UWUiKit.CreateRawImageAt((RectTransform)mONameBox.transform, "Name:", NamePromptLeft, NameTextTop);
        mONameInput = UWUiKit.CreateRawImageAt((RectTransform)mONameBox.transform, "Input", NameInputLeft, NameTextTop);
    }
}
