using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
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
    /// At the end comes "Keep this character?": Yes hands the character to UWGameStart
    /// and restarts the scene - UWSceneStart picks it up on
    /// start and places the character in the starting room. No intro follows (the original does
    /// not play it after character creation).
    /// No starts over. Escape goes back to the main menu.
    ///
    /// The input, the name's typing, showing and hiding are UWCharacterCreationScreenBase's, shared with the second game;
    /// this class draws the book and starts the game.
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
        // original barely visible in DOSBox-Staging, more clearly in the old DOSBox. Swapping to
        // image 1 would give a black box. The face frames the same way: 3 the frame, 5 the focus.
        private const int ButtonImage = 0;

        private const int ButtonFocusImage = 2;

        private const int PortraitFrameImage = 3;

        private const int PortraitFrameFocusImage = 5;

        private const int NameBoxImage = 6;

        private const int MalePortraitImage = 7;

        private const int FemalePortraitImage = 12;

        private const int MaleBodyImage = 17;

        private const int FemaleBodyImage = 22;

        /// <summary>The boxes of the texts are UWClassicFit.Creation's, so the fit check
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
        /// THE NAME BOX WHERE THE ORIGINAL DRAWS IT (as in the second game): CHARGEN.C's y 0x6B, counted
        /// up from the bottom row - the middle of the right page, where the gamepad's letter grid stands. While the grid is
        /// shown the box goes up to row 25 (NameBoxTopAboveGrid).
        /// </summary>
        private const int NameBoxTop = UWScreenUi.ScreenHeight - 1 - 0x6B;

        /// <summary>The name box's row while the letter grid is shown.</summary>
        private const int NameBoxTopAboveGrid = 25;

        /// <summary>The name box (its prompt and input are inside it) at the original's row, or above the letter grid.</summary>
        protected override void PlaceNameBox()
        {
            UWScreenUi.Place(_nameBox, NameBoxLeft, NameAboveGrid ? NameBoxTopAboveGrid : NameBoxTop);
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

        private class Button
        {
            public RawImage Image;

            public RawImage Label;

            public RawImage Portrait;

            /// <summary>The focus frame, topmost.</summary>
            public RawImage Focus;
        }

        private RawImage _background;
        private RawImage _question;
        private RawImage _name;
        private RawImage _sex;
        private RawImage _class;
        private RawImage _body;
        private RawImage _statLabels;
        private RawImage _statValues;
        private RawImage _skillLabels;
        private RawImage _skillValues;
        private RawImage _nameBox;
        private RawImage _namePrompt;
        private RawImage _nameInput;
        private readonly List<Button> _buttons = new List<Button>();
        private readonly Dictionary<int, Texture2D> _images = new Dictionary<int, Texture2D>();

        /// <summary>The answers in a row of this question: two for a long list, else one (BuildChoiceButtons).</summary>
        private int _columns = 1;

        protected override int TextPalette => ScreenPalette;

        protected override int TextColourIndex => TextColourIndexUw1;

        protected override string CanvasName => "UW Character Creation";

        protected override string MissingDataWarning => "Character creation: CHRGEN.DAT or SKILLS.DAT is missing.";

        protected override int AnswerCount => _buttons.Count;

        protected override RawImage AnswerImage(int answer) => _buttons[answer].Image;

        protected override int Columns => _columns;

        /// <summary>ESCAPE ENDS THE NAME AS ENTER DOES (uw1 CHARGEN.C:637-641: pickopt
        /// returns the typed text, which becomes the name when there is one).</summary>
        protected override bool EscapeEndsName => true;

        protected override bool TakesLeadingSpace => true;

        protected override void OnOpening()
        {
            TakeStart();
        }

        /// <summary>The lit answer: its focus frame on, the others off.</summary>
        protected override void ShowLight(int old, int lit)
        {
            for (int at = 0; at < _buttons.Count; at++)
            {
                if (_buttons[at].Focus != null)
                    _buttons[at].Focus.enabled = at == lit;
            }
        }

        protected override void Finish()
        {
            StartGame();
        }

        /// <summary>
        /// WHERE THE NEW GAME STARTS, AS THE MODS STAND NOW: an editor's package switched off in
        /// the Mods window must move the start too, so the mod folder is scanned and its packages pinned again,
        /// and the square the program holds (a randomizer may have moved it; UWStartSquare) and its floor's height
        /// (player_setup) are read from the files the new game will load - UWInstallation.DataPath, which applies them.
        /// </summary>
        private void TakeStart()
        {
            UWGameData gameData = Data.GameData;

            if (gameData == null)
                return;

            Scene.Mods.Rescan();
            Scene.Mods.PinGameFiles(Scene.Installation.Game);

            IUWGameProfile profile = gameData.Profile;
            string data = Scene.Installation.DataPath;

            if (string.IsNullOrEmpty(data))
                data = gameData.DataPath;

            bool program = UWGameData.TryReadStartSquare(data, profile, out int startX, out int startY);

            Generation.ProgramStartX = program ? startX : -1;
            Generation.ProgramStartY = program ? startY : -1;
            Generation.StartHeight = (x, y) => UWGameData.TryReadStartHeight(data, profile, x, y, out int z) ? z : (int?)null;
        }

        /// <summary>Yes at "Keep this character?": build the character, restart the scene - see class comment.</summary>
        private void StartGame()
        {
            UWNewCharacter character = Generation.Result();

            // No intro after creating a character: in the original the game starts directly.
            // The intro is only played from the main menu.
            Debug.Log(string.Format("[Creation] {0}, {1} {2}, Str {3} Dex {4} Int {5} - rebuilding scene.",
                Generation.Name, Generation.SexName, Generation.ClassName,
                Generation.Strength, Generation.Dexterity, Generation.Intelligence));

            // Black already in THIS frame, before the rebuild - otherwise you see the
            // old world for one frame (see UWLoadingCover.Show).
            Scene.Cover.Show();

            Hide();
            Scene.GameStart.StartNewCharacter(character);
        }

        // ------------------------------------------------------------------
        // Display
        // ------------------------------------------------------------------

        /// <summary>The typed name with its cursor.</summary>
        protected override void ShowTyped()
        {
            UWScreenUi.SetText(_nameInput, Font, Typed + "_", TextColour, LabelWidth, false);
        }

        /// <summary>Everything anew after each answer: left page and the question on the right (the light is the
        /// base's, UWCharacterCreationScreenBase.Refresh).</summary>
        protected override void Draw()
        {
            ClearButtons();

            UWCharacterGeneration.Stage stage = Generation.CurrentStage;

            // Left page
            UWScreenUi.SetText(_name, Font, Generation.Name, TextColour, LabelWidth, false);
            UWScreenUi.SetText(_sex, Font, stage > UWCharacterGeneration.Stage.Sex ? Generation.SexName : null,
                TextColour, UWClassicFit.Creation.SexClassWidth, false);
            UWScreenUi.SetText(_class, Font, Generation.ClassName, TextColour, UWClassicFit.Creation.SexClassWidth, false);

            if (stage > UWCharacterGeneration.Stage.Portrait)
            {
                int body = (Generation.IsFemale ? FemaleBodyImage : MaleBodyImage) + Generation.Body;
                UWScreenUi.SetTexture(_body, GetImage(body, true));
            }
            else
            {
                _body.enabled = false;
            }

            if (Generation.CharacterClass >= 0)
            {
                List<string> labels = new List<string>();
                List<string> values = new List<string>();

                for (int at = 0; at < 4; at++)
                    labels.Add(Generation.GetAttributeLabel(at));

                values.Add(Generation.Strength.ToString());
                values.Add(Generation.Dexterity.ToString());
                values.Add(Generation.Intelligence.ToString());
                values.Add(Generation.MaxVitality.ToString());

                UWScreenUi.SetText(_statLabels, Font, labels, TextColour, UWClassicFit.Creation.StatLabelWidth, false);
                UWScreenUi.SetText(_statValues, Font, values, TextColour, UWClassicFit.Creation.ValueWidth, false);

                List<string> skillLabels = new List<string>();
                List<string> skillValues = new List<string>();

                for (int skill = 0; skill < UWCharacterGeneration.SkillNumberCount; skill++)
                {
                    int value = Generation.GetSkill(skill);

                    if (value == 0)
                        continue;

                    skillLabels.Add(Generation.GetSkillName(skill));
                    skillValues.Add(value.ToString());
                }

                UWScreenUi.SetText(_skillLabels, Font, skillLabels, TextColour, UWClassicFit.Creation.SkillLabelWidth, false);
                UWScreenUi.SetText(_skillValues, Font, skillValues, TextColour, UWClassicFit.Creation.ValueWidth, false);
            }
            else
            {
                UWTextLabel.Hide(_statLabels);
                UWTextLabel.Hide(_statValues);
                UWTextLabel.Hide(_skillLabels);
                UWTextLabel.Hide(_skillValues);
            }

            // Right page
            _nameBox.enabled = false;
            UWTextLabel.Hide(_namePrompt);
            UWTextLabel.Hide(_nameInput);

            switch (stage)
            {
                case UWCharacterGeneration.Stage.Portrait:
                    UWTextLabel.Hide(_question);
                    BuildPortraitButtons();
                    break;

                case UWCharacterGeneration.Stage.Name:
                    UWTextLabel.Hide(_question);
                    UWScreenUi.SetTexture(_nameBox, GetImage(NameBoxImage, false));
                    PlaceNameBox();
                    UWScreenUi.SetText(_namePrompt, Font, Generation.QuestionText, TextColour, UWClassicFit.Creation.NamePromptWidth, false);

                    // THE TYPED NAME STARTS WHERE THE PROMPT ENDS: the prompt string of the game is "Name: " with its own
                    // trailing space, so the input goes right after the measured prompt - as if both
                    // were one line, which is how the original draws them - instead of a fixed 41.
                    UWScreenUi.Place(_nameInput,
                        NamePromptLeft + Width(Generation.QuestionText), NameTextTop);
                    ShowTyped();
                    break;

                case UWCharacterGeneration.Stage.Done:
                    UWTextLabel.Hide(_question);
                    break;

                default:
                    BuildChoiceButtons();
                    break;
            }
        }

        private void BuildChoiceButtons()
        {
            int count = Generation.Choices.Count;
            int columns = count <= SingleColumnLimit ? 1 : 2;

            _columns = columns;
            int rows = count <= SingleColumnLimit ? count : count / 2;

            for (int at = 0; at < count; at++)
            {
                int left = columns == 1 ? SingleColumnLeft : (at % columns == 0 ? FirstColumnLeft : SecondColumnLeft);
                int top = RowTop(rows, at / columns);

                Button button = CreateButton(left, top, ButtonImage);

                button.Label = UWUiKit.CreateRawImageAt((RectTransform)button.Image.transform, "Text",
                    0, (ButtonHeight - Font.Height) / 2);
                UWScreenUi.SetText(button.Label, Font, Generation.Choices[at], TextColour, ButtonWidth, true);

                AddFocus(button, ButtonFocusImage);
                _buttons.Add(button);
            }

            UWScreenUi.Place(_question, QuestionLeft, RowTop(rows, -1));
            UWScreenUi.SetText(_question, Font, Generation.QuestionText, TextColour, QuestionWidth, true);
        }

        /// <summary>The reference's row formula, rounded.</summary>
        private static int RowTop(int rows, int row)
        {
            return Mathf.RoundToInt(RowCentre - (((rows / 2) - row) * RowPitch));
        }

        private void BuildPortraitButtons()
        {
            int first = Generation.IsFemale ? FemalePortraitImage : MalePortraitImage;

            _columns = 1;

            for (int at = 0; at < UWCharacterGeneration.PortraitCount; at++)
            {
                int top = PortraitCentre - ((2 - at) * PortraitPitch);

                Button button = CreateButton(SingleColumnLeft, top, PortraitFrameImage);

                button.Portrait = UWUiKit.CreateRawImageAt((RectTransform)button.Image.transform, "Face", 0, 0);
                UWScreenUi.SetTexture(button.Portrait, GetImage(first + at, true));

                AddFocus(button, PortraitFrameFocusImage);
                _buttons.Add(button);
            }
        }

        /// <summary>The button itself, opaque - the black outline is part of it.</summary>
        private Button CreateButton(int left, int top, int image)
        {
            Button button = new Button
            {
                Image = UWUiKit.CreateRawImageAt(Frame, "Answer", left, top)
            };

            UWScreenUi.SetTexture(button.Image, GetImage(image, false));

            return button;
        }

        /// <summary>The focus frame as the last child, so it lies above text and face.
        /// Transparent inside, visible only under the pointer.</summary>
        private void AddFocus(Button button, int image)
        {
            button.Focus = UWUiKit.CreateRawImageAt((RectTransform)button.Image.transform, "Focus", 0, 0);
            UWScreenUi.SetTexture(button.Focus, GetImage(image, true));
            button.Focus.enabled = false;
        }

        private void ClearButtons()
        {
            // The labels' texts go back to UWTextTextures with the labels (UWTextLabel.OnDestroy); the
            // service owns the textures, so they are not destroyed here.
            foreach (Button button in _buttons)
                Destroy(button.Image.gameObject);

            _buttons.Clear();
        }

        /// <summary>An image from CHRBTNS.GR, built once per image and mode - opaque, or with
        /// transparent index 0 (see UWScreenUi.BuildTexture).</summary>
        private Texture2D GetImage(int index, bool zeroTransparent)
        {
            int key = (index * 2) + (zeroTransparent ? 1 : 0);
            Texture2D texture;

            if (_images.TryGetValue(key, out texture))
                return texture;

            texture = UWScreenUi.BuildTexture(Data.GameData.Textures, UWTexture.TextureTypes.CHRBTNS, index, Filter, zeroTransparent);
            _images[key] = texture;

            return texture;
        }

        protected override void BuildScreen()
        {
            _background = UWUiKit.CreateRawImageAt(Frame, "Book", 0, 0);
            UWScreenUi.SetTexture(_background, UWScreenUi.BuildTexture(Data.GameData.Textures, UWTexture.TextureTypes.CHARGEN, 0, Filter));

            _name = UWUiKit.CreateRawImageAt(Frame, "Name", NameLeft, NameTop);
            _sex = UWUiKit.CreateRawImageAt(Frame, "Sex", SexLeft, SexClassTop);
            _class = UWUiKit.CreateRawImageAt(Frame, "Class", ClassLeft, SexClassTop);
            _body = UWUiKit.CreateRawImageAt(Frame, "Body", BodyLeft, BodyTop);
            _statLabels = UWUiKit.CreateRawImageAt(Frame, "Attributes", StatLabelLeft, StatTop);
            _statValues = UWUiKit.CreateRawImageAt(Frame, "AttributeValues", StatValueLeft, StatTop);
            _skillLabels = UWUiKit.CreateRawImageAt(Frame, "Skills", SkillLabelLeft, SkillTop);
            _skillValues = UWUiKit.CreateRawImageAt(Frame, "SkillValues", SkillValueLeft, SkillTop);

            _question = UWUiKit.CreateRawImageAt(Frame, "Question", QuestionLeft, 0);

            _nameBox = UWUiKit.CreateRawImageAt(Frame, "NameBox", NameBoxLeft, NameBoxTop);
            _namePrompt = UWUiKit.CreateRawImageAt((RectTransform)_nameBox.transform, "Name:", NamePromptLeft, NameTextTop);
            _nameInput = UWUiKit.CreateRawImageAt((RectTransform)_nameBox.transform, "Input", NameInputLeft, NameTextTop);
        }
    }
}
