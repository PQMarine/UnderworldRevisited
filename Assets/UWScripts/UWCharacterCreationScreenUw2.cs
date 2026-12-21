using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S CHARACTER CREATION (UW2 plan phase 3 step 5, 2026-10-29), as Underworld Exhumed's
/// uw2 game/CHARGEN.C draws it: BYT.ARK's screen 1 in palette 3, the question and its answers on the right
/// page (CHRBTNS.GR 0, lit 1; the portraits in frame 3, lit 4), laid out by drawopt's rule
/// (UWChargenLayoutUw2), what has been chosen on the left page (sex and class on one line, the
/// attributes, up to six skills, the body, the name), FONTCHAR.SYS in colour 0xC4. The questions and the
/// dice are the first game's model (UWCharacterGeneration): both games share CHRGEN.DAT byte for byte and
/// SKILLS.DAT's form, and add_to_skill, roll_stats and player_compute are the same rules (SKILLS.C,
/// CHARGEN.C). The second game's handedness answers are Right, Left, and it stores lefty = 1 - choice
/// (CHARGEN.C:591) - the model's IsLeftHanded, which is choice 0, is that bit.
///
/// The input as pickopt and mousopt: a press follows the pointer and lights the answer under it, letting
/// go on one chooses it; the cursor keys move the light (up and down by a row), Home and Page Up to the
/// first, End and Page Down to the last, Enter chooses; Escape (Alt+X) starts again from the first
/// question, or leaves for the main menu from there. The name takes printable characters up to 29 while
/// they fit the box, no leading space, Backspace, Enter with a name - no Escape, no cursor (pickopt
/// draws none). "Yes" to keeping the character shows its name and "awakens . . ." on the book and starts
/// the session with that character (part B: UWSaveCodec.StartNewCharacterUw2 builds its PLAYER.DAT).
///
/// The input, the name's typing, showing and hiding are UWCharacterCreationScreenBase's, shared with the first game
/// (twins Z2, 2026-12-16); this class draws the book, lights the answers by drawopt's layout and shows the end.
/// </summary>
public class UWCharacterCreationScreenUw2 : UWCharacterCreationScreenBase
{
    /// <summary>How long the book shows the name and "awakens . . ." before the session loads - the original
    /// shows it while it loads the level.</summary>
    public const float AwakensSeconds = 1.5f;

    private class Answer
    {
        public RawImage Image;

        public RawImage Label;

        public RawImage Portrait;
    }

    private RawImage mOBackground;

    private RawImage mOQuestion;

    private RawImage mONameBox;

    private RawImage mONamePrompt;

    private RawImage mONameTyped;

    private RawImage mOSex;

    private RawImage mOClass;

    private RawImage mOName;

    private RawImage mOBody;

    private readonly RawImage[] mOAttributeLabels = new RawImage[UWCharacterGeneration.AttributeLabelCount];

    private readonly RawImage[] mOAttributeValues = new RawImage[UWCharacterGeneration.AttributeLabelCount];

    private readonly RawImage[] mOSkillLabels = new RawImage[UWClassicLayoutUw2.Chargen.SkillRows];

    private readonly RawImage[] mOSkillValues = new RawImage[UWClassicLayoutUw2.Chargen.SkillRows];

    private RawImage mOAwakensName;

    private RawImage mOAwakens;

    private readonly List<Answer> mOAnswers = new List<Answer>();

    private readonly Dictionary<int, Texture2D> mOImages = new Dictionary<int, Texture2D>();

    private UWChargenLayoutUw2.Arrangement mOArrangement;

    private float mfAwakensTime = -1f;

    protected override int TextPalette => UWClassicLayoutUw2.Chargen.Palette;

    protected override int TextColourIndex => UWClassicLayoutUw2.Chargen.TextColour;

    protected override string CanvasName => "UW2 Character Creation";

    protected override string MissingDataWarning => "[Creation] CHRGEN.DAT or SKILLS.DAT of the second game is missing.";

    protected override int AnswerCount => mOAnswers.Count;

    protected override RawImage AnswerImage(int piAnswer) => mOAnswers[piAnswer].Image;

    protected override int Columns => mOArrangement.Columns;

    /// <summary>pickopt reads no Escape in the name: the press is the name's and goes nowhere.</summary>
    protected override bool EscapeEndsName => false;

    /// <summary>No space before the first character (pickopt).</summary>
    protected override bool TakesLeadingSpace => false;

    protected override void OnOpening()
    {
        mfAwakensTime = -1f;
    }

    /// <summary>The name and "awakens . . ." stand for AwakensSeconds, then the game starts.</summary>
    protected override bool UpdateView()
    {
        if (mfAwakensTime < 0f)
            return false;

        if (Time.unscaledTime - mfAwakensTime >= AwakensSeconds)
            fStartGame();

        return true;
    }

    protected override void Finish()
    {
        fShowAwakens();
    }

    /// <summary>The answer under the pointer by drawopt's layout.</summary>
    protected override int AnswerUnderPointer()
    {
        if (mOArrangement.Count == 0 || !UWUiFit.TryGetFramePoint(Frame, UWPointer.Position, out float lfColumn, out float lfRow))
            return -1;

        int liX = Mathf.FloorToInt(lfColumn);
        int liRow = Mathf.FloorToInt(lfRow);

        return UWChargenLayoutUw2.AnswerAt(mOArrangement, liX, UWScreenUi.ScreenHeight - 1 - liRow);
    }

    /// <summary>The book alone, the name and "awakens . . ." centred on the right page (gen_char's end),
    /// for AwakensSeconds.</summary>
    private void fShowAwakens()
    {
        fClearAnswers();
        fClearLeftPage();
        UWTextLabel.Hide(mOQuestion);
        mONameBox.enabled = false;
        UWTextLabel.Hide(mONamePrompt);
        UWTextLabel.Hide(mONameTyped);

        string lsAwakens = UWText.Block(Data, 1, UWClassicLayoutUw2.Chargen.AwakensString + 1, string.Empty);
        int liRightCentre = UWClassicLayoutUw2.Chargen.RightPage + (UWClassicLayoutUw2.Chargen.RightPage / 2);

        fText(mOAwakensName, Generation.Name, liRightCentre - (Width(Generation.Name) / 2), UWClassicLayoutUw2.Chargen.AwakensY + Font.Height);
        fText(mOAwakens, lsAwakens, liRightCentre - (Width(lsAwakens) / 2), UWClassicLayoutUw2.Chargen.AwakensY);

        mfAwakensTime = Time.unscaledTime;
    }

    private void fStartGame()
    {
        Debug.Log(string.Format("[Creation] {0}, {1} {2}, Str {3} Dex {4} Int {5}, vitality {6}, mana {7} - starting the game.",
            Generation.Name, Generation.SexName, Generation.ClassName,
            Generation.Strength, Generation.Dexterity, Generation.Intelligence, Generation.MaxVitality, Generation.MaxMana));

        UWPlayerData.NewCharacter lOCharacter = Generation.Result();
        mfAwakensTime = -1f;

        Hide();
        UWGameStart.StartNewCharacter(lOCharacter);
    }

    // ------------------------------------------------- The name

    protected override void ShowTyped()
    {
        int liY = fNameBoxY() - UWClassicLayoutUw2.Chargen.TextDrop;

        fText(mONameTyped, Typed, UWCharacterGeneration.NameInputLeftX + Width(Generation.QuestionText), liY);
    }

    /// <summary>
    /// The name box's top: drawopt's y for a question without answers (0x6B) - the middle of the right page, where the
    /// gamepad's letter grid stands. While the grid is shown the box goes up to the page's top, as the first game's
    /// name box stands (per user 2026-11-19: the grid covered the name); without the grid it is the original's.
    /// </summary>
    private int fNameBoxY()
    {
        if (NameAboveGrid)
            return NameBoxTopAboveGrid;

        return UWChargenLayoutUw2.Arrange(0, 1, UWClassicLayoutUw2.Chargen.AnswerHeight, true).QuestionY;
    }

    /// <summary>The name box's top while the letter grid is shown: the first game's row 25 from the top
    /// (UWCharacterCreationScreen.NameBoxTop), as this page counts its y - UP from the bottom row (fRow). 25 itself put the
    /// box at the bottom, under the grid (per user 2026-11-19, with a picture).</summary>
    private const int NameBoxTopAboveGrid = UWScreenUi.ScreenHeight - 1 - 25;

    /// <summary>The name box and its prompt at fNameBoxY.</summary>
    protected override void PlaceNameBox()
    {
        int liY = fNameBoxY();

        fPicture(mONameBox, UWClassicLayoutUw2.Chargen.NameBoxPicture, false, UWClassicLayoutUw2.Chargen.QuestionLeft, liY);
        fText(mONamePrompt, Generation.QuestionText, UWClassicLayoutUw2.Chargen.QuestionLeft + UWClassicLayoutUw2.Chargen.NamePromptIndent,
            liY - UWClassicLayoutUw2.Chargen.TextDrop);
    }

    // ------------------------------------------------- Drawing

    // ------------------------------------------------- Drawing

    /// <summary>The left page as chosen so far and the right page's question (gen_char's loop; the light is the
    /// base's, UWCharacterCreationScreenBase.Refresh).</summary>
    protected override void Draw()
    {
        fClearAnswers();
        fShowLeftPage();

        UWCharacterGeneration.Stage leStage = Generation.CurrentStage;

        mONameBox.enabled = false;
        UWTextLabel.Hide(mONamePrompt);
        UWTextLabel.Hide(mONameTyped);
        UWTextLabel.Hide(mOQuestion);
        mOArrangement = default(UWChargenLayoutUw2.Arrangement);

        if (leStage == UWCharacterGeneration.Stage.Name)
        {
            // The name box (CHRBTNS.GR 6) where the question stands, "Name:" four columns in.
            PlaceNameBox();

            return;
        }

        if (leStage == UWCharacterGeneration.Stage.Done)
            return;

        bool lbPortraits = leStage == UWCharacterGeneration.Stage.Portrait;
        int liPicture = lbPortraits ? UWClassicLayoutUw2.Chargen.PortraitFrame : UWClassicLayoutUw2.Chargen.AnswerPicture;
        Texture2D lOPlain = fImage(liPicture, false);

        if (lOPlain == null)
            return;

        bool lbQuestion = !string.IsNullOrEmpty(Generation.QuestionText);

        mOArrangement = UWChargenLayoutUw2.Arrange(Generation.Choices.Count, lOPlain.width, lOPlain.height, lbQuestion);

        if (lbQuestion)
            fText(mOQuestion, Generation.QuestionText,
                UWClassicLayoutUw2.Chargen.QuestionLeft + ((UWClassicLayoutUw2.Chargen.QuestionWidth - Width(Generation.QuestionText)) / 2),
                mOArrangement.QuestionY - UWClassicLayoutUw2.Chargen.TextDrop);

        int liFirstPortrait = Generation.IsFemale ? UWClassicLayoutUw2.Chargen.FemalePortraits : UWClassicLayoutUw2.Chargen.MalePortraits;

        for (int liAt = 0; liAt < mOArrangement.Count; liAt++)
        {
            UWChargenLayoutUw2.Place(mOArrangement, liAt, out int liX, out int liY);

            Answer lOAnswer = new Answer { Image = UWUiKit.CreateRawImageAt(Frame, "Answer", liX, fRow(liY)) };

            UWScreenUi.SetTexture(lOAnswer.Image, lOPlain);

            if (lbPortraits)
            {
                lOAnswer.Portrait = UWUiKit.CreateRawImageAt(lOAnswer.Image.transform, "Face", 0, 0);
                UWScreenUi.SetTexture(lOAnswer.Portrait, fImage(liFirstPortrait + liAt, true));
            }
            else
            {
                string lsText = Generation.Choices[liAt];

                lOAnswer.Label = UWUiKit.CreateRawImageAt(lOAnswer.Image.transform, "Text",
                    (mOArrangement.Width - Width(lsText)) / 2, UWClassicLayoutUw2.Chargen.TextDrop);
                UWScreenUi.SetText(lOAnswer.Label, Font, lsText, TextColour, mOArrangement.Width, false);
            }

            mOAnswers.Add(lOAnswer);
        }
    }

    /// <summary>selopt: the old answer back to its plain picture, the new one lit.</summary>
    protected override void ShowLight(int piOld, int piNew)
    {
        bool lbPortraits = Generation.CurrentStage == UWCharacterGeneration.Stage.Portrait;
        int liPicture = lbPortraits ? UWClassicLayoutUw2.Chargen.PortraitFrame : UWClassicLayoutUw2.Chargen.AnswerPicture;

        if (piOld >= 0 && piOld < mOAnswers.Count)
            UWScreenUi.SetTexture(mOAnswers[piOld].Image, fImage(liPicture, false));

        UWScreenUi.SetTexture(mOAnswers[piNew].Image, fImage(liPicture + UWClassicLayoutUw2.Chargen.LitPicture, false));
    }

    /// <summary>
    /// The left page (gen_char after each answer): the sex at the left of the top line and the class at
    /// its right, the attributes and vitality (show_atts), the skills held (show_skills, six at most), the
    /// body in its box, the name centred at the top.
    /// </summary>
    private void fShowLeftPage()
    {
        fClearLeftPage();

        UWCharacterGeneration.Stage leStage = Generation.CurrentStage;

        if (leStage > UWCharacterGeneration.Stage.Sex)
            fText(mOSex, Generation.SexName, UWClassicLayoutUw2.Chargen.SexLeft, UWClassicLayoutUw2.Chargen.SexClassY);

        if (Generation.CharacterClass >= 0)
        {
            string lsClass = Generation.ClassName;

            fText(mOClass, lsClass, UWClassicLayoutUw2.Chargen.ClassRight - Width(lsClass), UWClassicLayoutUw2.Chargen.SexClassY);

            int[] liValues = { Generation.Strength, Generation.Dexterity, Generation.Intelligence, Generation.MaxVitality };

            for (int liAt = 0; liAt < liValues.Length; liAt++)
            {
                int liY = UWClassicLayoutUw2.Chargen.AttributeY - (liAt * UWClassicLayoutUw2.Chargen.AttributeStep);
                string lsValue = liValues[liAt].ToString();

                fText(mOAttributeLabels[liAt], Generation.GetAttributeLabel(liAt), UWClassicLayoutUw2.Chargen.AttributeLeft, liY);
                fText(mOAttributeValues[liAt], lsValue, UWClassicLayoutUw2.Chargen.AttributeRight - Width(lsValue), liY);
            }

            int liRow = 0;

            for (int liSkill = 0; liSkill < UWCharacterGeneration.SkillNumberCount && liRow < UWClassicLayoutUw2.Chargen.SkillRows; liSkill++)
            {
                int liValue = Generation.GetSkill(liSkill);

                if (liValue == 0)
                    continue;

                int liY = UWClassicLayoutUw2.Chargen.SkillY - (liRow * UWClassicLayoutUw2.Chargen.SkillStep);
                string lsValue = liValue.ToString();

                fText(mOSkillLabels[liRow], Generation.GetSkillName(liSkill), UWClassicLayoutUw2.Chargen.SkillLeft, liY);
                fText(mOSkillValues[liRow], lsValue, UWClassicLayoutUw2.Chargen.SkillRight - Width(lsValue), liY);
                liRow++;
            }
        }

        if (leStage > UWCharacterGeneration.Stage.Portrait)
        {
            Texture2D lOBody = fImage(UWClassicLayoutUw2.Chargen.FirstBody + ((Generation.IsFemale ? 1 : 0) * UWCharacterGeneration.PortraitCount)
                + Generation.Body, true);

            if (lOBody != null)
            {
                UWScreenUi.SetTexture(mOBody, lOBody);
                UWScreenUi.Place(mOBody, UWClassicLayoutUw2.Chargen.BodyLeft + ((UWClassicLayoutUw2.Chargen.BodyWidth - lOBody.width) / 2),
                    fRow(UWClassicLayoutUw2.Chargen.BodyTop - ((UWClassicLayoutUw2.Chargen.BodyHeight - lOBody.height) / 2)));
            }
        }

        if (!string.IsNullOrEmpty(Generation.Name))
            fText(mOName, Generation.Name,
                UWClassicLayoutUw2.Chargen.NameLeft + ((UWClassicLayoutUw2.Chargen.NameWidth - Width(Generation.Name)) / 2), UWClassicLayoutUw2.Chargen.NameY);
    }

    private void fClearLeftPage()
    {
        UWTextLabel.Hide(mOSex);
        UWTextLabel.Hide(mOClass);
        UWTextLabel.Hide(mOName);
        mOBody.enabled = false;

        for (int liAt = 0; liAt < mOAttributeLabels.Length; liAt++)
        {
            UWTextLabel.Hide(mOAttributeLabels[liAt]);
            UWTextLabel.Hide(mOAttributeValues[liAt]);
        }

        for (int liAt = 0; liAt < mOSkillLabels.Length; liAt++)
        {
            UWTextLabel.Hide(mOSkillLabels[liAt]);
            UWTextLabel.Hide(mOSkillValues[liAt]);
        }

        UWTextLabel.Hide(mOAwakensName);
        UWTextLabel.Hide(mOAwakens);
    }

    private void fClearAnswers()
    {
        foreach (Answer lOAnswer in mOAnswers)
            Destroy(lOAnswer.Image.gameObject);

        mOAnswers.Clear();
    }

    /// <summary>A text with its top left at x and y counted up (string_to_screen).</summary>
    private void fText(RawImage pOImage, string psText, int piX, int piY)
    {
        if (string.IsNullOrEmpty(psText))
        {
            UWTextLabel.Hide(pOImage);

            return;
        }

        UWScreenUi.Place(pOImage, piX, fRow(piY));
        UWScreenUi.SetText(pOImage, Font, psText, TextColour, Width(psText) + 1, false);
    }

    private void fPicture(RawImage pOImage, int piIndex, bool pbTransparent, int piX, int piY)
    {
        UWScreenUi.SetTexture(pOImage, fImage(piIndex, pbTransparent));
        UWScreenUi.Place(pOImage, piX, fRow(piY));
    }

    /// <summary>A y counted up as the frame's row from the top.</summary>
    private static int fRow(int piY)
    {
        return UWScreenUi.ScreenHeight - 1 - piY;
    }

    /// <summary>A CHRBTNS.GR picture, built once per picture and mode: the buttons opaque (show with
    /// Transparency 0), the portraits and bodies with index 0 clear (Transparency 1).</summary>
    private Texture2D fImage(int piIndex, bool pbZeroTransparent)
    {
        int liKey = (piIndex * 2) + (pbZeroTransparent ? 1 : 0);

        if (mOImages.TryGetValue(liKey, out Texture2D lOTexture))
            return lOTexture;

        lOTexture = fBuild(UWTexture.TextureTypes.CHRBTNS, piIndex, pbZeroTransparent);
        mOImages[liKey] = lOTexture;

        return lOTexture;
    }

    /// <summary>
    /// A picture as the second game draws it (as UWGameScreenUw2.fPicture builds its own): every pixel
    /// opaque, or index 0 cleared where it is drawn transparent. The menu screens' builder
    /// (UWScreenUi.BuildTexture) takes each colour's alpha from the palette, which keeps the first game's
    /// transparent index - in the second game's art index 0 is black where a picture is drawn opaque (the
    /// buttons' outline), and parts of the book and the buttons showed the backdrop through them.
    /// </summary>
    private Texture2D fBuild(UWTexture.TextureTypes peType, int piIndex, bool pbZeroTransparent)
    {
        UWTexture lOPicture;

        try
        {
            lOPicture = Data.Textures != null ? Data.Textures.GetTextureByType(peType, piIndex) : null;
        }
        catch (System.ArgumentOutOfRangeException)
        {
            lOPicture = null;
        }

        if (!UWTexture.IsUsable(lOPicture))
            return null;

        byte[] lyRgba = UWUploadPixels.FromTexture(lOPicture, UWColourVision.Filter);
        byte[] lyIndices = lOPicture.PaletteIndices;
        int liWidth = lOPicture.Width;
        int liHeight = lOPicture.Height;

        for (int liRow = 0; liRow < liHeight; liRow++)
        {
            for (int liColumn = 0; liColumn < liWidth; liColumn++)
            {
                int liIndex = (liRow * liWidth) + liColumn;
                bool lbClear = pbZeroTransparent && liIndex < lyIndices.Length && lyIndices[liIndex] == 0;

                lyRgba[((((liHeight - 1 - liRow) * liWidth) + liColumn) * UWUploadPixels.BytesPerPixel) + 3] = lbClear ? (byte)0 : (byte)255;
            }
        }

        return UWTextureFactory.Upload(lyRgba, liWidth, liHeight, Filter, TextureWrapMode.Clamp, "UW2 creation " + peType + " " + piIndex);
    }

    protected override void BuildScreen()
    {
        mOBackground = UWUiKit.CreateRawImageAt(Frame, "Book", 0, 0);
        UWScreenUi.SetTexture(mOBackground, fBuild(UWTexture.TextureTypes.CHARGEN, 0, false));

        mOBody = UWUiKit.CreateRawImageAt(Frame, "Body", 0, 0);
        mOSex = UWUiKit.CreateRawImageAt(Frame, "Sex", 0, 0);
        mOClass = UWUiKit.CreateRawImageAt(Frame, "Class", 0, 0);
        mOName = UWUiKit.CreateRawImageAt(Frame, "Name", 0, 0);

        for (int liAt = 0; liAt < mOAttributeLabels.Length; liAt++)
        {
            mOAttributeLabels[liAt] = UWUiKit.CreateRawImageAt(Frame, "Attribute", 0, 0);
            mOAttributeValues[liAt] = UWUiKit.CreateRawImageAt(Frame, "AttributeValue", 0, 0);
        }

        for (int liAt = 0; liAt < mOSkillLabels.Length; liAt++)
        {
            mOSkillLabels[liAt] = UWUiKit.CreateRawImageAt(Frame, "Skill", 0, 0);
            mOSkillValues[liAt] = UWUiKit.CreateRawImageAt(Frame, "SkillValue", 0, 0);
        }

        mOQuestion = UWUiKit.CreateRawImageAt(Frame, "Question", 0, 0);
        mONameBox = UWUiKit.CreateRawImageAt(Frame, "NameBox", 0, 0);
        mONamePrompt = UWUiKit.CreateRawImageAt(Frame, "NamePrompt", 0, 0);
        mONameTyped = UWUiKit.CreateRawImageAt(Frame, "NameTyped", 0, 0);
        mOAwakensName = UWUiKit.CreateRawImageAt(Frame, "AwakensName", 0, 0);
        mOAwakens = UWUiKit.CreateRawImageAt(Frame, "Awakens", 0, 0);

        mONameBox.enabled = false;
        mOBody.enabled = false;
    }
}
