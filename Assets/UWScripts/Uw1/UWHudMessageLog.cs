using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the message log in the lower frame box".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudMessageLog
    {
        private readonly UWGameUI _ui;

        internal UWHudMessageLog(UWGameUI ui)
        {
            _ui = ui;
        }

        // Message log in the lower frame box (measured by flood fill on the dark area in
        // Assets/UWExportedTextures/Main_0.png: X 16-304, Y 169-198) - shows
        // the message scroll (UWMessageLog.Lines), one line per
        // message, newest at the bottom. Original: only the last 5 (UWMessageLog).
        private const float MessageLogLeft = UWClassicLayout.MessageLog.Left;
        internal const float MessageLogTop = UWClassicLayout.MessageLog.Top;
        private const float MessageLogWidth = UWClassicLayout.MessageLog.Width;
        private const float MessageLogHeight = UWClassicLayout.MessageLog.Height;

        /// <summary>The log in the original font (font5x6p, the message font of the original).</summary>
        private RawImage _messageLogImage;

        // Decorated edges left/right of the message log (SCRLEDGE.GR, loaded in Init). Centred
        // pivot, since they flank the log box vertically centred instead of aligning to it.
        // The positions hold up against the original: seg043_37F0_11E draws at x 11 and x 306 on
        // EXE y 30, and since that y is the top counted from the bottom of the 200 line screen
        // (199 - 30), it is our 169 - exactly the top edge of the box. THEY ROLL, see
        // UWScrollEdgeRules and UWMessageLogModel.EdgeFrame.
        private const float ScrledgeLeft = UWClassicLayout.MessageLog.EdgeLeft;
        private const float ScrledgeRight = UWClassicLayout.MessageLog.EdgeRight;
        private const float ScrledgeTop = UWClassicLayout.MessageLog.EdgeCentreY;
        private const float ScrledgeWidth = UWClassicLayout.MessageLog.EdgeWidth;
        private const float ScrledgeHeight = UWClassicLayout.MessageLog.EdgeHeight;

        /// <summary>What the box shows: the wrapped lines, [MORE], the
        /// input box and the frame of the rolling edges, counted like dseg_5c99_A94 in the original: one
        /// step per scroll of the box, wrapping at UWScrollEdgeRules.MainFrames, never reset.</summary>
        private readonly UWMessageLogModel _model = new UWMessageLogModel();

        private UWFont Font()
        {
            return _ui._uwData != null ? _ui._uwData.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;
        }

        /// <summary>Original: message log in the lower frame box - one line per entry from
        /// the message scroll (UWMessageLog.Lines), newest at the bottom (the list itself already holds only the
        /// last 5). Only set anew on a real change, as with the
        /// icon refreshes.</summary>
        internal void Refresh()
        {
            if (_ui._uwData == null)
                return;

            // THE MODERN SCHEME'S BIG MAP shows the classic frame only for the map (UWGameUI): the
            // frame's scroll stays empty there, so lines of the moment (after a load
            // "Restoring Game ... Restore Game Complete.") do not show over the map; the
            // modern message box shows them again once the map is closed.
            if (_ui.Scene.UiScheme.Policy.ClassicScreenOnlyUnderMap
                && _ui.Map.IsMapVisible)
            {
                UWTextLabel.Hide(_messageLogImage);
                UWTextLabel.Hide(_moreMarkerImage);

                _model.Invalidate();

                return;
            }

            // In conversation the scroll belongs to the answers (see UWClassicConversationRenderer).
            // The key is cleared so that the log is redrawn afterwards.
            // A running input ("Move how many?") stands there too (UWMessageLog.SetPromptMessage).
            if (_ui.Conversation._conversationFrame)
            {
                UWTextLabel.Hide(_messageLogImage);
                UWTextLabel.Hide(_moreMarkerImage);

                _model.Invalidate();

                return;
            }

            UWFont font = Font();

            if (font == null)
                return;

            // The input box blinks at the one rate of both schemes (decision 17, UWMessageLogModel).
            bool cursor = _ui.Scene.Prompts.ShowsTextCursor && UWMessageLogModel.IsCursorOn(Time.unscaledTime);

            // The text cursor belongs only on the line currently running. It is therefore
            // not in the stored text but only in the model's comparison key - otherwise
            // the finished lines keep it. Drawn anew only on a real change.
            if (!_model.Update(font, _ui.Scene.Scroll.Lines, _ui.Scene.Scroll.ClassicWidth, _ui.Scene.Scroll.ClassicLineCount,
                    _ui.Scene.Scroll.IsWaitingForPage, cursor, _ui.Scene.Scroll.SaidCount, _ui.Scene.Scroll.ClearedCount))
                return;

            if (_model.Scrolled > 0)
                ApplyEdges();

            DrawMessageLog(font);
            DrawMoreMarker(font, _model.MoreShown);
        }

        /// <summary>
        /// The [MORE] hint on the last line of the box, as long as text is still pending.
        ///
        /// In WHITE, unlike the text itself, and with square brackets, as in the
        /// original. The text is not in the game data - in the original it comes
        /// from the program, hence fixed here.
        ///
        /// Left-aligned like the remaining text. The position in the line is measured, the alignment
        /// within it guessed.
        /// </summary>
        private void DrawMoreMarker(UWFont font, bool visible)
        {
            if (!visible)
            {
                UWTextLabel.Hide(_moreMarkerImage);

                return;
            }

            if (_moreMarkerImage == null)
            {
                GameObject markerObject = new GameObject("MessageLogMore", typeof(RectTransform), typeof(RawImage));
                markerObject.transform.SetParent(_ui._gameFrame, false);

                RectTransform rect = (RectTransform)markerObject.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);

                _moreMarkerImage = markerObject.GetComponent<RawImage>();
                _moreMarkerImage.raycastTarget = false;
            }

            // Set on every pass (the label keeps an unchanged line): a text id,
            // so a language switched while the game runs shows at once.
            string more = UWMessageLogModel.MoreMarkerText;

            UWTextLabel.Get(_moreMarkerImage).SetLine(font, more, UWTextRaster.TightWidth(font, more),
                Color.white, false, _ui.TextureFilterMode, FontStyle.Normal, UWTextLabel.MoreMarkerRaise);

            if (UWTextLabel.Get(_moreMarkerImage).Picture == null)
                return;

            int lineHeight = font.Height + UWFontRenderer.LineSpacing;

            // The scroll's last row (UWMessageLogModel.MoreRow), the one kept free of text.
            ((RectTransform)_moreMarkerImage.transform).anchoredPosition = new Vector2(
                MessageLogLeft, -(MessageLogTop + (_model.MoreRowShown * lineHeight)));

            UWTextLabel.Get(_moreMarkerImage).Show();
        }

        private RawImage _moreMarkerImage;

        /// <summary>
        /// Draws the log with the original font into a texture.
        ///
        /// Wrapping is done here, not by Unity - the renderer only sets finished lines.
        /// If more lines pile up than fit into the box, the NEWEST remain; previously
        /// Unity cut off at the bottom and the newest message disappeared. The lines, the width they
        /// were wrapped to and the input box come from the model (UWMessageLogModel.Update).
        /// </summary>
        private void DrawMessageLog(UWFont font)
        {
            BuildMessageLogImage();

            if (_messageLogImage == null)
                return;

            // The blinking box behind the running input is part of the picture asked for (in the colour
            // in effect at the last line's start; the modern font gets it as a character); the modern
            // font gets, per line, the colour that was in effect at the line start; the codes
            // themselves are removed by UWTextLabel. The pictures with and without the box both stay
            // with UWTextTextures while it blinks.
            UWTextLabel.Get(_messageLogImage).SetText(font, _model.ShownLines, _model.Width, GetLogColourTable(),
                UWTextRaster.ColoursEnum.Codes, false, _ui.TextureFilterMode, _model.CursorOn);
        }

        private Color32[] _logColourTable;

        private Color32[] GetLogColourTable()
        {
            return LogColourTable(_ui._uwData, ref _logColourTable);
        }

        /// <summary>The log's colours by code (UWMessageLogModel.ColourTable, the palette indices
        /// UWMessageLogModel.ColourIndices) as Unity colours. Only remembered in cache once the palette
        /// was there - otherwise the fallback colour would stay forever. The classic box and the modern
        /// scroll both draw with it.</summary>
        internal Color32[] LogColourTable(DataImport data, ref Color32[] cache)
        {
            if (cache != null)
                return cache;

            UWColor32[] table = UWMessageLogModel.ColourTable(data != null ? data.GameData.Palettes : null, _ui.Scene.Session.Game.Game,
                out bool fromPalette);
            Color32[] colours = new Color32[table.Length];

            for (int at = 0; at < colours.Length; at++)
                colours[at] = new Color32(table[at].R, table[at].G, table[at].B, table[at].A);

            if (fromPalette)
                cache = colours;

            return colours;
        }

        /// <summary>Own picture for the log, at the same spot as the old text.
        /// </summary>
        private void BuildMessageLogImage()
        {
            if (_messageLogImage != null || _ui._gameFrame == null)
                return;

            GameObject textObject = new GameObject("MessageLogText", typeof(RectTransform), typeof(RawImage));
            textObject.transform.SetParent(_ui._gameFrame, false);

            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(MessageLogLeft, -MessageLogTop);

            _messageLogImage = textObject.GetComponent<RawImage>();
            _messageLogImage.raycastTarget = false;
            _messageLogImage.enabled = false;
        }

        /// <summary>The message log in the lower frame box with its decorated edges (the edge sprites come in Init, see LoadSprites).</summary>
        internal void Build()
        {
            // Original colours: #8C6854 background, #3D1C08 text (the text
            // colour is UWClassicLayout.MessageLog.FallbackColour, used while no palette is loaded -
            // UWMessageLogModel.ColourTable).
            Color logBackgroundColor;
            ColorUtility.TryParseHtmlString("#8C6854", out logBackgroundColor);

            Image messageLogBackground = UWUiKit.CreateFrameImage(_ui._gameFrame, "MessageLogBackground", MessageLogLeft, -MessageLogTop, MessageLogWidth, MessageLogHeight, logBackgroundColor);

            UWClassicWide.Widened(messageLogBackground.rectTransform);

            // The strips themselves are set in Init and then with every scroll.
            _ui.Classic.CreateCenterPivotImage("ScrledgeLeft", ScrledgeLeft, ScrledgeTop, ScrledgeWidth, ScrledgeHeight);
            _ui.Classic.CreateCenterPivotImage("ScrledgeRight", ScrledgeRight, ScrledgeTop, ScrledgeWidth, ScrledgeHeight);
        }

        /// <summary>The rolling edges of the message log (SCRLEDGE.GR, left strip 0 to 4, right
        /// strip 5 to 9), loaded once in Init at frame zero.</summary>
        internal void LoadSprites()
        {
            ApplyEdges();
        }

        /// <summary>The strips at the model's frame: it turns them ONE STEP PER SCROLL, as in the
        /// original (UWMessageLogModel.Update, UWScrollEdgeRules).</summary>
        private void ApplyEdges()
        {
            if (_ui == null || _ui._gameFrame == null)
                return;

            _ui.Classic.SetStaticSprite(_ui._gameFrame.Find("ScrledgeLeft"), UWTexture.TextureTypes.SCRLEDGE,
                UWScrollEdgeRules.GetMainLeftImage(_model.EdgeFrame));
            _ui.Classic.SetStaticSprite(_ui._gameFrame.Find("ScrledgeRight"), UWTexture.TextureTypes.SCRLEDGE,
                UWScrollEdgeRules.GetMainRightImage(_model.EdgeFrame));
        }
    }
}
