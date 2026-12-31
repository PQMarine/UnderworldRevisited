using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S QUESTION BOX (every question there alike, as the
    /// split box): a yes/no question of the game (UWSessionPrompt.Ask - the anvil's repair, the
    /// trap found on a look) shows in a leather box in the middle of the screen, its text - the
    /// repair's estimate - and OK and Cancel. The left button on a button answers, the right button
    /// cancels; Enter, Y or J say OK, Escape or N cancel. The question and its answer still go into
    /// the messages.
    ///
    /// WHILE IT STANDS THE WORLD STANDS (nobody walks away meanwhile): the
    /// game clock is held and everything else is locked as under the game menu (UWClockHolds,
    /// UWControlScheme.HoldUiModal - which also shows the pointer). The click that answers does
    /// nothing else - neither switches the pointer nor strikes (IsBlocking).
    ///
    /// THE MANTRA likewise: "Chant the mantra:" with a field of the typed
    /// text, OK and Cancel - the typing stays UWPromptController's (ten characters,
    /// Backspace, Enter, Escape); the mouse takes only the buttons here, the original's any-button
    /// end would send a stray click's text.
    /// </summary>
    public class UWModernQuestion : UWSceneBehaviour
    {
        /// <summary>The box takes the mouse - also in the frame it closed, so its click and its right
        /// button do nothing more (UWModernPointer).</summary>
        public bool IsBlocking => _shown || _closedFrame == Time.frameCount;

        /// <summary>The layout in original pixels.</summary>
        private const int BoxWidth = 150;

        private const int Pad = 8;

        private const int ButtonWidth = 34;

        private const int ButtonHeight = 11;

        private const int ButtonGap = 10;

        /// <summary>The mantra's field.</summary>
        private const int InputWidth = 80;

        private const int InputHeight = 10;

        private UWControlScheme _scheme;

        private Canvas _canvas;

        private RawImage _back;

        private Text _question;

        private RawImage[] _buttons;

        private Text[] _buttonTexts;

        /// <summary>The box's leather (for its height) and the buttons', built for the colours
        /// (UWVersionedTexture).</summary>
        private readonly UWVersionedTexture _backArt = new UWVersionedTexture();

        private readonly UWVersionedTexture _buttonArt = new UWVersionedTexture();

        private const string Hold = "modern question";

        /// <summary>Lock the pointer once answered - for the anvil, whose use mode freed it and would
        /// otherwise lock it the moment before the box frees it again (UWModernBags.CancelUse).</summary>
        private bool _lockAfter;

        public void LockWhenAnswered()
        {
            _lockAfter = true;
        }

        private bool _shown;

        private int _closedFrame = -1;

        private int _shownFrame = -1;

        private Rect _rect;

        private readonly Rect[] _buttonRects = new Rect[2];

        private void OnDestroy()
        {
            _backArt.Release();
            _buttonArt.Release();
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.ModernQuestion, () => _shown && !_mantra);
            JoinPointer(UWPointerLayer.ModernQuestion, Contains);
        }

        private void Start()
        {
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        /// <summary>Whether a screen point lies on the box.</summary>
        public bool Contains(Vector2 pointer)
        {
            return _shown && _rect.Contains(pointer);
        }

        private bool IsAsking()
        {
            return IsModernShowing() && Modern.Session.Messages.IsAskingYesNo;
        }

        private bool IsMantra()
        {
            return IsModernShowing() && Modern.Session.Messages.IsChanting;
        }

        private bool IsModernShowing()
        {
            return _scheme != null && Modern.IsActive && Modern.IsShowing;
        }

        private bool _mantra;

        private Image _inputBack;

        private Text _inputText;

        private void Update()
        {
            _mantra = IsMantra();

            bool asking = IsAsking() || _mantra;

            if (asking && !_shown)
            {
                _shown = true;
                _shownFrame = Time.frameCount;
                Scene.Holds.Hold(Hold);
                _scheme.HoldUiModal(Hold);
            }

            // Answered by key, or the scheme changed.
            if (!asking && _shown)
                Close();

            if (!_shown || _scheme.Controls == null || Time.frameCount == _shownFrame)
                return;

            // The keys - the world's input is held, so the message scroll's question reads none now.
            // The mantra's typing stays UWPromptController's (it reads before the hold).
            Keyboard keyboard = Input.Keyboard;

            if (keyboard != null && !_mantra)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                    || keyboard.yKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame)
                {
                    Answer(true);
                    return;
                }

                if (Scene.InputLayers.Takes(UWInputLayer.ModernQuestion) || keyboard.nKey.wasPressedThisFrame)
                {
                    Answer(false);
                    return;
                }
            }

            if (!Input.Pointer.HasMouse || !Scene.PointerLayers.Reaches(UWPointerLayer.ModernQuestion))
                return;

            UWControls controls = _scheme.Controls;
            Vector2 pointer = Input.Pointer.Position;

            if (controls.Player.Interact.WasPressedThisFrame())
                Answer(false);
            else if (controls.Player.CursorDrag.WasPressedThisFrame() && _buttonRects[0].Contains(pointer))
                Answer(true);
            else if (controls.Player.CursorDrag.WasPressedThisFrame() && _buttonRects[1].Contains(pointer))
                Answer(false);
        }

        private void Answer(bool yes)
        {
            if (_mantra)
                Modern.Session.Messages.FinishMantra(!yes);
            else
                Modern.Session.Messages.AnswerYesNo(yes);

            Close();
        }

        /// <summary>The box goes, and the world runs again.</summary>
        private void Close()
        {
            _shown = false;
            _closedFrame = Time.frameCount;
            Scene.Holds.Release(Hold);

            if (_scheme != null)
                _scheme.ReleaseUiModal(Hold);

            if (_lockAfter)
            {
                _lockAfter = false;
                Modern.Pointer.Lock();
            }
        }

        private void OnDisable()
        {
            if (_shown)
                Close();
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            if (!_shown)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                _rect = Rect.zero;
                _buttonRects[0] = Rect.zero;
                _buttonRects[1] = Rect.zero;
                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;

            float scale = Modern.PixelScale;

            UWArtStamp buttonStamp = UWVersionedTexture.Colours();

            if (!_buttonArt.IsCurrent(buttonStamp))
            {
                _buttonArt.Set(buttonStamp, UWModernHudArt.BuildLeather(Modern.Data.GameData.Textures, ButtonWidth, ButtonHeight, Modern.Filter));

                foreach (RawImage button in _buttons)
                    button.texture = _buttonArt.Texture;
            }

            // The question, wrapped to the box's width; the box as tall as it needs.
            float inner = (BoxWidth - (2 * Pad)) * scale;

            _question.text = _mantra ? Modern.Session.Messages.MantraPrompt.Trim() : (Modern.Session.Messages.YesNoQuestion ?? string.Empty).Trim();
            _question.fontSize = Mathf.Max(10, Mathf.RoundToInt(4.4f * scale));
            _question.rectTransform.sizeDelta = new Vector2(inner, 10f);

            int textRows = Mathf.CeilToInt(_question.preferredHeight / scale);
            int inputRows = _mantra ? InputHeight + 4 : 0;
            int baseHeight = Pad + textRows + 6 + inputRows + ButtonHeight + Pad;

            UWArtStamp backStamp = UWVersionedTexture.Colours(baseHeight);

            if (!_backArt.IsCurrent(backStamp))
                _back.texture = _backArt.Set(backStamp, UWModernHudArt.BuildLeather(Modern.Data.GameData.Textures, BoxWidth, baseHeight, Modern.Filter));

            float width = BoxWidth * scale;
            float height = baseHeight * scale;
            float x = Mathf.Round((Screen.width - width) * 0.5f);
            float y = Mathf.Round((Screen.height * 0.55f) - (height * 0.5f));

            _rect = new Rect(x, y, width, height);
            UWUiKit.SetRect(_back.rectTransform, x, y, width, height);
            UWUiKit.SetRect(_question.rectTransform, x + (Pad * scale), y + height - ((Pad + textRows) * scale), inner, textRows * scale);

            // The mantra's field below the prompt, with a blinking caret.
            _inputBack.enabled = _mantra;
            _inputText.enabled = _mantra;

            if (_mantra)
            {
                float inputY = y + height - ((Pad + textRows + 4 + InputHeight) * scale);
                float inputWidth = InputWidth * scale;
                float inputX = x + ((width - inputWidth) * 0.5f);
                // At the one rate of both schemes (UWMessageLogModel.IsCursorOn).
                bool caret = UWMessageLogModel.IsCursorOn(Time.unscaledTime);

                UWUiKit.SetRect(_inputBack.rectTransform, inputX, inputY, inputWidth, InputHeight * scale);
                _inputText.text = (Modern.Session.Messages.MantraText ?? string.Empty) + (caret ? "_" : " ");
                _inputText.fontSize = Mathf.Max(10, Mathf.RoundToInt(4.6f * scale));
                UWUiKit.SetRect(_inputText.rectTransform, inputX + (3 * scale), inputY + (0.5f * scale), inputWidth - (6 * scale),
                    InputHeight * scale);
            }

            // OK and Cancel side by side at the bottom.
            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            float buttonsWidth = ((2 * ButtonWidth) + ButtonGap) * scale;
            float buttonX = x + ((width - buttonsWidth) * 0.5f);
            float buttonY = y + (Pad * scale);

            for (int buttonIndex = 0; buttonIndex < 2; buttonIndex++)
            {
                Rect button = new Rect(Mathf.Round(buttonX + (buttonIndex * (ButtonWidth + ButtonGap) * scale)), buttonY,
                    ButtonWidth * scale, ButtonHeight * scale);

                _buttonRects[buttonIndex] = button;
                UWUiKit.SetRect(_buttons[buttonIndex].rectTransform, button.x, button.y, button.width, button.height);
                UWUiKit.SetRect(_buttonTexts[buttonIndex].rectTransform, button.x, button.y + (0.5f * scale), button.width, button.height);
                _buttonTexts[buttonIndex].text = UWText.T(buttonIndex == 0 ? "hud.question.ok" : "hud.question.cancel");
                _buttonTexts[buttonIndex].fontSize = Mathf.Max(10, Mathf.RoundToInt(4.4f * scale));
                _buttonTexts[buttonIndex].color = button.Contains(pointer) ? UWModernPalette.LightText : UWModernPalette.Gold;
            }
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern question", UWUiSorting.ModernQuestion);

            RectTransform rootRect = (RectTransform)_canvas.transform;

            _back = UWUiKit.CreateRawImage(rootRect, "Leather", true);
            UWPixelArtUI.Apply(_back);

            _question = UWUiKit.CreateText(rootRect, "Question", TextAnchor.UpperCenter, UWModernPalette.Text);
            _question.horizontalOverflow = HorizontalWrapMode.Wrap;

            _inputBack = UWUiKit.CreateImage(rootRect, "Mantra field", UWModernPalette.InputFill);

            _inputText = UWUiKit.CreateText(rootRect, "Mantra", TextAnchor.MiddleLeft, UWModernPalette.Text);

            _buttons = new RawImage[2];
            _buttonTexts = new Text[2];

            string[] buttons = { "OK", "Cancel" };
            string[] buttonTextIds = { "hud.question.ok", "hud.question.cancel" };

            for (int button = 0; button < 2; button++)
            {
                _buttons[button] = UWUiKit.CreateRawImage(rootRect, buttons[button], true);
                UWPixelArtUI.Apply(_buttons[button]);
                _buttonTexts[button] = UWUiKit.CreateText(rootRect, buttons[button] + " text", TextAnchor.MiddleCenter, UWModernPalette.Gold);
                _buttonTexts[button].text = UWText.T(buttonTextIds[button]);
            }
        }
    }
}
