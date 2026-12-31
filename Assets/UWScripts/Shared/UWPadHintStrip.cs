using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAMEPAD'S HINT STRIP: one row above the action bar with what the pad's buttons do right now - glyph and a word each,
    /// as under the letter grid. By the situation: the pointer locked shows how to free it (and the
    /// cast with the rune panel open); free, what the buttons do where it lies - on the world, on the
    /// bags or the character panel, on the rune panel -, and the context menu's and the split box's
    /// own. One place instead of a line at every window, which move as bags open. Not under the game
    /// menu, in a conversation, over the map or the letter grid; only while the pad is in use and the
    /// hints are on (UWUserSettings.ShowsPadHints).
    /// </summary>
    public class UWPadHintStrip : UWSceneBehaviour
    {
        private const int MaxItems = 6;

        private Canvas _canvas;

        private Image _back;

        private readonly RawImage[] _glyphs = new RawImage[MaxItems];

        private readonly Text[] _texts = new Text[MaxItems];

        private readonly List<Texture2D> _itemGlyphs = new List<Texture2D>();

        private readonly List<string> _itemTexts = new List<string>();

        private void LateUpdate()
        {
            Gather();

            // Hidden with the interface (H, UWInterfaceHide) too.
            if (_itemTexts.Count == 0 || Modern.InterfaceHide.IsHidden)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;
            Layout();
        }

        /// <summary>The items for now; none when the strip stays away.</summary>
        private void Gather()
        {
            _itemGlyphs.Clear();
            _itemTexts.Clear();

            UWControlScheme scheme = Scene.ControlScheme;

            // The conversation and the map through the running game's session.
            if (!Input.Pad.ShowsHints || scheme == null || !Modern.IsActive
                || !Modern.IsShowing || Modern.IsMenuOpen || Modern.IsConversationOpen
                || Input.Letters.IsShown || Modern.IsMapOpen || Scene.HelpBlocksGameKeys)
                return;

            if (Modern.IsBagSplitOpen)
            {
                Add(UWGlyphs.Tiles(UWGlyphs.DpadHorizontalTile), UWText.T("pad.hint.count"));
                // A and B as they are bound (the split box reads them so).
                Add(Input.Names.PadGlyph("PadClick", 0), UWText.T("pad.hint.take"));
                Add(Input.Names.PadGlyph("PadBack", 0), UWText.T("pad.hint.cancel"));
                return;
            }

            if (Modern.IsBagMenuOpen)
            {
                Add(UWGlyphs.Tiles(UWGlyphs.DpadVerticalTile), UWText.T("pad.hint.step"));
                Add(Input.Names.PadGlyph("PadClick", 0), UWText.T("pad.hint.choose"));
                Add(Input.Names.PadGlyph("PadBack", 0), UWText.T("pad.hint.cancel"));
                return;
            }

            UWModernRunePanel runes = Modern.Runes;

            if (!scheme.IsPointerFree)
            {
                Add(Input.Names.PadGlyph("PadPointer", 0), UWText.T("pad.hint.pointer"));

                if (runes != null && runes.IsOpen)
                    Add(Input.Names.PadGlyph("PadCast", 0), UWText.T("pad.hint.cast"));

                return;
            }

            Vector2 at = Input.Pointer.HasMouse ? Input.Pointer.Position : Vector2.zero;
            UWPointerLayer? under = Scene.PointerLayers.At(at.x, at.y);
            UWModernPanel panel = Modern.Panel;

            if (runes != null && runes.IsOpen && under == UWPointerLayer.RunePanel)
            {
                Add(Input.Names.PadGlyph("PadClick", 0), UWText.T("pad.hint.choose"));
                Add(Input.Names.PadGlyph("PadContext", 0), UWText.T("pad.hint.look"));
                Add(Input.Names.PadGlyph("PadBack", 0), UWText.T("pad.hint.close"));
            }
            else if (under == UWPointerLayer.ModernBags || (panel != null && panel.IsOpen && under == UWPointerLayer.CharacterPanel))
            {
                Add(Input.Names.PadGlyph("PadClick", 0), UWText.T("pad.hint.take_put"));
                Add(Input.Names.PadGlyph("PadContext", 0), UWText.T("pad.hint.menu"));
                Add(Input.Names.PadGlyph("PadBack", 0), UWText.T("pad.hint.close"));
            }
            else
            {
                Add(Input.Names.PadGlyph("PadClick", 0), UWText.T("pad.hint.menu"));
            }

            Add(Input.Names.PadGlyph("PadPointer", 0), UWText.T("pad.hint.look"));
        }

        private void Add(Texture2D glyph, string text)
        {
            if (_itemTexts.Count >= MaxItems)
                return;

            _itemGlyphs.Add(glyph);
            _itemTexts.Add(text);
        }

        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Pad hints", UWUiSorting.PadHints);

            _back = UWUiKit.CreateImage(_canvas.transform, "Back", new Color(0.08f, 0.06f, 0.04f, 0.72f));

            for (int item = 0; item < MaxItems; item++)
            {
                _glyphs[item] = UWUiKit.CreateRawImage(_canvas.transform, "Glyph", true);
                _texts[item] = UWUiKit.CreateText(_canvas.transform, "Text", TextAnchor.MiddleLeft, UWModernPalette.Text, UWUiKit.PadHintText);
            }
        }

        /// <summary>Centred above the action bar - above its slot hint, which stands over the bar - and
        /// moved with it; below it where the bar stands at the top edge.</summary>
        private void Layout()
        {
            int fontSize = Modern.FontSize;
            float glyph = Mathf.Round(fontSize * 1.5f);
            float gap = Mathf.Round(glyph * 0.2f);
            float space = glyph;
            float pad = Mathf.Round(glyph * 0.3f);
            float total = 0f;

            for (int item = 0; item < MaxItems; item++)
            {
                bool used = item < _itemTexts.Count;

                _glyphs[item].enabled = used && _itemGlyphs[item] != null;
                _texts[item].enabled = used;

                if (!used)
                    continue;

                _texts[item].fontSize = fontSize;
                _texts[item].text = _itemTexts[item];
                _glyphs[item].texture = _itemGlyphs[item];

                total += (item > 0 ? space : 0f) + (_itemGlyphs[item] != null ? glyph + gap : 0f)
                    + _texts[item].preferredWidth;
            }

            UWModernActionBar bar = Modern.ActionBar;
            float bottom = bar != null && bar.ScreenRect.height > 0f
                ? bar.ScreenRect.yMax + (bar.ScreenRect.height * 0.55f)
                : fontSize * 2f;
            // The bar moved to the top edge (the layout editor): below it then, the strip follows the bar
            // and is not placed on its own.
            if (bar != null && bar.ScreenRect.height > 0f && bottom + glyph + pad > Screen.height)
                bottom = bar.ScreenRect.yMin - glyph - (2f * pad);

            float x = Mathf.Round((Screen.width - total) * 0.5f);

            UWUiKit.SetRect(_back.rectTransform, x - pad, bottom - pad, total + (2f * pad), glyph + (2f * pad));

            for (int item = 0; item < _itemTexts.Count; item++)
            {
                if (item > 0)
                    x += space;

                if (_itemGlyphs[item] != null)
                {
                    UWUiKit.SetRect(_glyphs[item].rectTransform, x, bottom, glyph, glyph);
                    x += glyph + gap;
                }

                float width = _texts[item].preferredWidth;

                UWUiKit.SetRect(_texts[item].rectTransform, x, bottom, width + 2f, glyph);
                x += width;
            }
        }
    }
}
