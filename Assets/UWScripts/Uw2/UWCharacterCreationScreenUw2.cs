using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CHARACTER CREATION, as Underworld Exhumed's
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
    /// the session with that character (UWSessionStart.NewCharacter builds its PLAYER.DAT).
    ///
    /// The input, the name's typing, showing and hiding are UWCharacterCreationScreenBase's, shared with the first game;
    /// this class draws the book, lights the answers by drawopt's layout and shows the end.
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

        private RawImage _background;

        private RawImage _question;

        private RawImage _nameBox;

        private RawImage _namePrompt;

        private RawImage _nameTyped;

        private RawImage _sex;

        private RawImage _class;

        private RawImage _name;

        private RawImage _body;

        private readonly RawImage[] _attributeLabels = new RawImage[UWCharacterGeneration.AttributeLabelCount];

        private readonly RawImage[] _attributeValues = new RawImage[UWCharacterGeneration.AttributeLabelCount];

        private readonly RawImage[] _skillLabels = new RawImage[UWClassicLayoutUw2.Chargen.SkillRows];

        private readonly RawImage[] _skillValues = new RawImage[UWClassicLayoutUw2.Chargen.SkillRows];

        private RawImage _awakensName;

        private RawImage _awakens;

        private readonly List<Answer> _answers = new List<Answer>();

        private readonly Dictionary<int, Texture2D> _images = new Dictionary<int, Texture2D>();

        private UWChargenLayoutUw2.Arrangement _arrangement;

        private float _awakensTime = -1f;

        protected override int TextPalette => UWClassicLayoutUw2.Chargen.Palette;

        protected override int TextColourIndex => UWClassicLayoutUw2.Chargen.TextColour;

        protected override string CanvasName => "UW2 Character Creation";

        protected override string MissingDataWarning => "[Creation] CHRGEN.DAT or SKILLS.DAT of the second game is missing.";

        protected override int AnswerCount => _answers.Count;

        protected override RawImage AnswerImage(int answer) => _answers[answer].Image;

        protected override int Columns => _arrangement.Columns;

        /// <summary>pickopt reads no Escape in the name: the press is the name's and goes nowhere.</summary>
        protected override bool EscapeEndsName => false;

        /// <summary>No space before the first character (pickopt).</summary>
        protected override bool TakesLeadingSpace => false;

        protected override void OnOpening()
        {
            _awakensTime = -1f;
        }

        /// <summary>The name and "awakens . . ." stand for AwakensSeconds, then the game starts.</summary>
        protected override bool UpdateView()
        {
            if (_awakensTime < 0f)
                return false;

            if (Time.unscaledTime - _awakensTime >= AwakensSeconds)
                StartGame();

            return true;
        }

        protected override void Finish()
        {
            ShowAwakens();
        }

        /// <summary>The answer under the pointer by drawopt's layout.</summary>
        protected override int AnswerUnderPointer()
        {
            if (_arrangement.Count == 0 || !UWUiFit.TryGetFramePoint(Frame, Input.Pointer.Position, out float column, out float row))
                return -1;

            int x = Mathf.FloorToInt(column);
            int wholeRow = Mathf.FloorToInt(row);

            return UWChargenLayoutUw2.AnswerAt(_arrangement, x, UWScreenUi.ScreenHeight - 1 - wholeRow);
        }

        /// <summary>The book alone, the name and "awakens . . ." centred on the right page (gen_char's end),
        /// for AwakensSeconds.</summary>
        private void ShowAwakens()
        {
            ClearAnswers();
            ClearLeftPage();
            UWTextLabel.Hide(_question);
            _nameBox.enabled = false;
            UWTextLabel.Hide(_namePrompt);
            UWTextLabel.Hide(_nameTyped);

            string awakens = Data.GameData.Texts.Block(1, UWClassicLayoutUw2.Chargen.AwakensString + 1, string.Empty);
            int rightCentre = UWClassicLayoutUw2.Chargen.RightPage + (UWClassicLayoutUw2.Chargen.RightPage / 2);

            Text(_awakensName, Generation.Name, rightCentre - (Width(Generation.Name) / 2), UWClassicLayoutUw2.Chargen.AwakensY + Font.Height);
            Text(_awakens, awakens, rightCentre - (Width(awakens) / 2), UWClassicLayoutUw2.Chargen.AwakensY);

            _awakensTime = Time.unscaledTime;
        }

        private void StartGame()
        {
            Debug.Log(string.Format("[Creation] {0}, {1} {2}, Str {3} Dex {4} Int {5}, vitality {6}, mana {7} - starting the game.",
                Generation.Name, Generation.SexName, Generation.ClassName,
                Generation.Strength, Generation.Dexterity, Generation.Intelligence, Generation.MaxVitality, Generation.MaxMana));

            UWNewCharacter character = Generation.Result();
            _awakensTime = -1f;

            Hide();
            Scene.GameStart.StartNewCharacter(character);
        }

        // ------------------------------------------------- The name

        protected override void ShowTyped()
        {
            int y = NameBoxY() - UWClassicLayoutUw2.Chargen.TextDrop;

            Text(_nameTyped, Typed, UWCharacterGeneration.NameInputLeftX + Width(Generation.QuestionText), y);
        }

        /// <summary>
        /// The name box's top: drawopt's y for a question without answers (0x6B) - the middle of the right page, where the
        /// gamepad's letter grid stands. While the grid is shown the box goes up to the page's top, as the first game's
        /// name box stands, so that the grid does not cover the name; without the grid it is the original's.
        /// </summary>
        private int NameBoxY()
        {
            if (NameAboveGrid)
                return NameBoxTopAboveGrid;

            return UWChargenLayoutUw2.Arrange(0, 1, UWClassicLayoutUw2.Chargen.AnswerHeight, true).QuestionY;
        }

        /// <summary>The name box's top while the letter grid is shown: the first game's row 25 from the top
        /// (UWCharacterCreationScreen.NameBoxTop), as this page counts its y - UP from the bottom row (Row). 25 itself would put the
        /// box at the bottom, under the grid.</summary>
        private const int NameBoxTopAboveGrid = UWScreenUi.ScreenHeight - 1 - 25;

        /// <summary>The name box and its prompt at NameBoxY.</summary>
        protected override void PlaceNameBox()
        {
            int y = NameBoxY();

            Picture(_nameBox, UWClassicLayoutUw2.Chargen.NameBoxPicture, false, UWClassicLayoutUw2.Chargen.QuestionLeft, y);
            Text(_namePrompt, Generation.QuestionText, UWClassicLayoutUw2.Chargen.QuestionLeft + UWClassicLayoutUw2.Chargen.NamePromptIndent,
                y - UWClassicLayoutUw2.Chargen.TextDrop);
        }

        // ------------------------------------------------- Drawing

        // ------------------------------------------------- Drawing

        /// <summary>The left page as chosen so far and the right page's question (gen_char's loop; the light is the
        /// base's, UWCharacterCreationScreenBase.Refresh).</summary>
        protected override void Draw()
        {
            ClearAnswers();
            ShowLeftPage();

            UWCharacterGeneration.Stage stage = Generation.CurrentStage;

            _nameBox.enabled = false;
            UWTextLabel.Hide(_namePrompt);
            UWTextLabel.Hide(_nameTyped);
            UWTextLabel.Hide(_question);
            _arrangement = default(UWChargenLayoutUw2.Arrangement);

            if (stage == UWCharacterGeneration.Stage.Name)
            {
                // The name box (CHRBTNS.GR 6) where the question stands, "Name:" four columns in.
                PlaceNameBox();

                return;
            }

            if (stage == UWCharacterGeneration.Stage.Done)
                return;

            bool portraits = stage == UWCharacterGeneration.Stage.Portrait;
            int picture = portraits ? UWClassicLayoutUw2.Chargen.PortraitFrame : UWClassicLayoutUw2.Chargen.AnswerPicture;
            Texture2D plain = Image(picture, false);

            if (plain == null)
                return;

            bool question = !string.IsNullOrEmpty(Generation.QuestionText);

            _arrangement = UWChargenLayoutUw2.Arrange(Generation.Choices.Count, plain.width, plain.height, question);

            if (question)
                Text(_question, Generation.QuestionText,
                    UWClassicLayoutUw2.Chargen.QuestionLeft + ((UWClassicLayoutUw2.Chargen.QuestionWidth - Width(Generation.QuestionText)) / 2),
                    _arrangement.QuestionY - UWClassicLayoutUw2.Chargen.TextDrop);

            int firstPortrait = Generation.IsFemale ? UWClassicLayoutUw2.Chargen.FemalePortraits : UWClassicLayoutUw2.Chargen.MalePortraits;

            for (int at = 0; at < _arrangement.Count; at++)
            {
                UWChargenLayoutUw2.Place(_arrangement, at, out int x, out int y);

                Answer answer = new Answer { Image = UWUiKit.CreateRawImageAt(Frame, "Answer", x, Row(y)) };

                UWScreenUi.SetTexture(answer.Image, plain);

                if (portraits)
                {
                    answer.Portrait = UWUiKit.CreateRawImageAt(answer.Image.transform, "Face", 0, 0);
                    UWScreenUi.SetTexture(answer.Portrait, Image(firstPortrait + at, true));
                }
                else
                {
                    string text = Generation.Choices[at];

                    answer.Label = UWUiKit.CreateRawImageAt(answer.Image.transform, "Text",
                        (_arrangement.Width - Width(text)) / 2, UWClassicLayoutUw2.Chargen.TextDrop);
                    UWScreenUi.SetText(answer.Label, Font, text, TextColour, _arrangement.Width, false);
                }

                _answers.Add(answer);
            }
        }

        /// <summary>selopt: the old answer back to its plain picture, the new one lit.</summary>
        protected override void ShowLight(int old, int current)
        {
            bool portraits = Generation.CurrentStage == UWCharacterGeneration.Stage.Portrait;
            int picture = portraits ? UWClassicLayoutUw2.Chargen.PortraitFrame : UWClassicLayoutUw2.Chargen.AnswerPicture;

            if (old >= 0 && old < _answers.Count)
                UWScreenUi.SetTexture(_answers[old].Image, Image(picture, false));

            UWScreenUi.SetTexture(_answers[current].Image, Image(picture + UWClassicLayoutUw2.Chargen.LitPicture, false));
        }

        /// <summary>
        /// The left page (gen_char after each answer): the sex at the left of the top line and the class at
        /// its right, the attributes and vitality (show_atts), the skills held (show_skills, six at most), the
        /// body in its box, the name centred at the top.
        /// </summary>
        private void ShowLeftPage()
        {
            ClearLeftPage();

            UWCharacterGeneration.Stage stage = Generation.CurrentStage;

            if (stage > UWCharacterGeneration.Stage.Sex)
                Text(_sex, Generation.SexName, UWClassicLayoutUw2.Chargen.SexLeft, UWClassicLayoutUw2.Chargen.SexClassY);

            if (Generation.CharacterClass >= 0)
            {
                string className = Generation.ClassName;

                Text(_class, className, UWClassicLayoutUw2.Chargen.ClassRight - Width(className), UWClassicLayoutUw2.Chargen.SexClassY);

                int[] values = { Generation.Strength, Generation.Dexterity, Generation.Intelligence, Generation.MaxVitality };

                for (int at = 0; at < values.Length; at++)
                {
                    int y = UWClassicLayoutUw2.Chargen.AttributeY - (at * UWClassicLayoutUw2.Chargen.AttributeStep);
                    string value = values[at].ToString();

                    Text(_attributeLabels[at], Generation.GetAttributeLabel(at), UWClassicLayoutUw2.Chargen.AttributeLeft, y);
                    Text(_attributeValues[at], value, UWClassicLayoutUw2.Chargen.AttributeRight - Width(value), y);
                }

                int row = 0;

                for (int skill = 0; skill < UWCharacterGeneration.SkillNumberCount && row < UWClassicLayoutUw2.Chargen.SkillRows; skill++)
                {
                    int skillValue = Generation.GetSkill(skill);

                    if (skillValue == 0)
                        continue;

                    int y = UWClassicLayoutUw2.Chargen.SkillY - (row * UWClassicLayoutUw2.Chargen.SkillStep);
                    string valueText = skillValue.ToString();

                    Text(_skillLabels[row], Generation.GetSkillName(skill), UWClassicLayoutUw2.Chargen.SkillLeft, y);
                    Text(_skillValues[row], valueText, UWClassicLayoutUw2.Chargen.SkillRight - Width(valueText), y);
                    row++;
                }
            }

            if (stage > UWCharacterGeneration.Stage.Portrait)
            {
                Texture2D body = Image(UWClassicLayoutUw2.Chargen.FirstBody + ((Generation.IsFemale ? 1 : 0) * UWCharacterGeneration.PortraitCount)
                    + Generation.Body, true);

                if (body != null)
                {
                    UWScreenUi.SetTexture(_body, body);
                    UWScreenUi.Place(_body, UWClassicLayoutUw2.Chargen.BodyLeft + ((UWClassicLayoutUw2.Chargen.BodyWidth - body.width) / 2),
                        Row(UWClassicLayoutUw2.Chargen.BodyTop - ((UWClassicLayoutUw2.Chargen.BodyHeight - body.height) / 2)));
                }
            }

            if (!string.IsNullOrEmpty(Generation.Name))
                Text(_name, Generation.Name,
                    UWClassicLayoutUw2.Chargen.NameLeft + ((UWClassicLayoutUw2.Chargen.NameWidth - Width(Generation.Name)) / 2), UWClassicLayoutUw2.Chargen.NameY);
        }

        private void ClearLeftPage()
        {
            UWTextLabel.Hide(_sex);
            UWTextLabel.Hide(_class);
            UWTextLabel.Hide(_name);
            _body.enabled = false;

            for (int at = 0; at < _attributeLabels.Length; at++)
            {
                UWTextLabel.Hide(_attributeLabels[at]);
                UWTextLabel.Hide(_attributeValues[at]);
            }

            for (int at = 0; at < _skillLabels.Length; at++)
            {
                UWTextLabel.Hide(_skillLabels[at]);
                UWTextLabel.Hide(_skillValues[at]);
            }

            UWTextLabel.Hide(_awakensName);
            UWTextLabel.Hide(_awakens);
        }

        private void ClearAnswers()
        {
            foreach (Answer answer in _answers)
                Destroy(answer.Image.gameObject);

            _answers.Clear();
        }

        /// <summary>A text with its top left at x and y counted up (string_to_screen).</summary>
        private void Text(RawImage image, string text, int x, int y)
        {
            if (string.IsNullOrEmpty(text))
            {
                UWTextLabel.Hide(image);

                return;
            }

            UWScreenUi.Place(image, x, Row(y));
            UWScreenUi.SetText(image, Font, text, TextColour, Width(text) + 1, false);
        }

        private void Picture(RawImage image, int index, bool transparent, int x, int y)
        {
            UWScreenUi.SetTexture(image, Image(index, transparent));
            UWScreenUi.Place(image, x, Row(y));
        }

        /// <summary>A y counted up as the frame's row from the top.</summary>
        private static int Row(int y)
        {
            return UWScreenUi.ScreenHeight - 1 - y;
        }

        /// <summary>A CHRBTNS.GR picture, built once per picture and mode: the buttons opaque (show with
        /// Transparency 0), the portraits and bodies with index 0 clear (Transparency 1).</summary>
        private Texture2D Image(int index, bool zeroTransparent)
        {
            int key = (index * 2) + (zeroTransparent ? 1 : 0);

            if (_images.TryGetValue(key, out Texture2D texture))
                return texture;

            texture = Build(UWTexture.TextureTypes.CHRBTNS, index, zeroTransparent);
            _images[key] = texture;

            return texture;
        }

        /// <summary>
        /// A picture as the second game draws it (as UWHudPicturesUw2.Picture builds its own): every pixel
        /// opaque, or index 0 cleared where it is drawn transparent. The menu screens' builder
        /// (UWScreenUi.BuildTexture) takes each colour's alpha from the palette, which keeps the first game's
        /// transparent index - in the second game's art index 0 is black where a picture is drawn opaque (the
        /// buttons' outline), and parts of the book and the buttons showed the backdrop through them.
        /// </summary>
        private Texture2D Build(UWTexture.TextureTypes type, int index, bool zeroTransparent)
        {
            UWTexture picture;

            try
            {
                picture = Data.GameData.Textures != null ? Data.GameData.Textures.GetTextureByType(type, index) : null;
            }
            catch (System.ArgumentOutOfRangeException)
            {
                picture = null;
            }

            if (!UWTexture.IsUsable(picture))
                return null;

            byte[] rgba = UWUploadPixels.FromTexture(picture, UWColourVision.Filter);
            byte[] indices = picture.PaletteIndices;
            int width = picture.Width;
            int height = picture.Height;

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int pixelIndex = (row * width) + column;
                    bool clear = zeroTransparent && pixelIndex < indices.Length && indices[pixelIndex] == 0;

                    rgba[((((height - 1 - row) * width) + column) * UWUploadPixels.BytesPerPixel) + 3] = clear ? (byte)0 : (byte)255;
                }
            }

            return UWTextureFactory.Upload(rgba, width, height, Filter, TextureWrapMode.Clamp, "UW2 creation " + type + " " + index);
        }

        protected override void BuildScreen()
        {
            _background = UWUiKit.CreateRawImageAt(Frame, "Book", 0, 0);
            UWScreenUi.SetTexture(_background, Build(UWTexture.TextureTypes.CHARGEN, 0, false));

            _body = UWUiKit.CreateRawImageAt(Frame, "Body", 0, 0);
            _sex = UWUiKit.CreateRawImageAt(Frame, "Sex", 0, 0);
            _class = UWUiKit.CreateRawImageAt(Frame, "Class", 0, 0);
            _name = UWUiKit.CreateRawImageAt(Frame, "Name", 0, 0);

            for (int at = 0; at < _attributeLabels.Length; at++)
            {
                _attributeLabels[at] = UWUiKit.CreateRawImageAt(Frame, "Attribute", 0, 0);
                _attributeValues[at] = UWUiKit.CreateRawImageAt(Frame, "AttributeValue", 0, 0);
            }

            for (int at = 0; at < _skillLabels.Length; at++)
            {
                _skillLabels[at] = UWUiKit.CreateRawImageAt(Frame, "Skill", 0, 0);
                _skillValues[at] = UWUiKit.CreateRawImageAt(Frame, "SkillValue", 0, 0);
            }

            _question = UWUiKit.CreateRawImageAt(Frame, "Question", 0, 0);
            _nameBox = UWUiKit.CreateRawImageAt(Frame, "NameBox", 0, 0);
            _namePrompt = UWUiKit.CreateRawImageAt(Frame, "NamePrompt", 0, 0);
            _nameTyped = UWUiKit.CreateRawImageAt(Frame, "NameTyped", 0, 0);
            _awakensName = UWUiKit.CreateRawImageAt(Frame, "AwakensName", 0, 0);
            _awakens = UWUiKit.CreateRawImageAt(Frame, "Awakens", 0, 0);

            _nameBox.enabled = false;
            _body.enabled = false;
        }
    }
}
