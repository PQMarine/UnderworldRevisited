using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE DEBUG TOOLS' LABELS IN THE WORLD: in full-bright mode every trap and trigger of the level is named at its
    /// position and each trigger has a line to its target tile (UWDebugTools.DrawInvisibleObjects). A pool of uGUI texts
    /// and thin images on a canvas of their own (UWUiSorting.DebugLabels) at screen pixels, each set only where something
    /// changed, and what a frame leaves unused hides. The look: gold text centred on its point, the line half
    /// see-through; the text a little larger with the window and with a shadow, so it reads on bright walls.
    /// </summary>
    internal sealed class UWDebugLabels
    {
        private static readonly Color s_labelColour = new Color(1f, 0.85f, 0.3f);

        private static readonly Color s_lineColour = new Color(1f, 0.85f, 0.3f, 0.5f);

        /// <summary>The IMGUI label's size and its rectangle round the point (180 x 32).</summary>
        private const int LabelSize = 11;

        private const float LabelWidth = 180f;

        private const float LabelHeight = 32f;

        private const float LineThickness = 2f;

        private readonly Transform _owner;

        private Canvas _canvas;

        /// <summary>The lines under the labels, as IMGUI drew each line before its label.</summary>
        private RectTransform _lineGroup;

        private RectTransform _labelGroup;

        private readonly List<Text> _labels = new List<Text>();

        private readonly List<Image> _lines = new List<Image>();

        private int _label;

        private int _line;

        public UWDebugLabels(Transform owner)
        {
            _owner = owner;
        }

        /// <summary>Starts a frame of labels; hidden, the canvas goes dark and nothing is drawn.</summary>
        public void Begin(bool shown)
        {
            _label = 0;
            _line = 0;

            if (!shown)
            {
                if (_canvas != null && _canvas.enabled)
                    _canvas.enabled = false;

                return;
            }

            if (_canvas == null)
            {
                _canvas = UWUiKit.CreateOverlayCanvas(_owner, "Debug Labels Canvas", UWUiSorting.DebugLabels);
                _lineGroup = UWUiKit.CreateStretchedGroup(_canvas.transform, "Lines");
                _labelGroup = UWUiKit.CreateStretchedGroup(_canvas.transform, "Labels");
            }

            if (!_canvas.enabled)
                _canvas.enabled = true;
        }

        /// <summary>A label centred on a screen point (pixels, y up).</summary>
        public void Label(Vector2 at, string text)
        {
            Text label;

            if (_label < _labels.Count)
                label = _labels[_label];
            else
            {
                label = UWUiKit.CreateText(_labelGroup, "Label", UWUiKit.BottomLeft, UWUiKit.Centre, TextAnchor.MiddleCenter, s_labelColour,
                    new UWUiKit.TextStyle { Font = UWUiKit.TextFontEnum.Interface, Effect = UWUiKit.TextEffectEnum.Shadow, KeepsItsFont = true });
                label.supportRichText = false;
                _labels.Add(label);
            }

            _label++;

            int fontSize = Mathf.Max(LabelSize, Mathf.RoundToInt(LabelSize * UWGuiTheme.Scale));
            Vector2 size = new Vector2(LabelWidth, LabelHeight) * Mathf.Max(1f, UWGuiTheme.Scale);

            if (!label.gameObject.activeSelf)
                label.gameObject.SetActive(true);

            if (label.text != text)
                label.text = text;

            if (label.fontSize != fontSize)
                label.fontSize = fontSize;

            if (label.rectTransform.anchoredPosition != at)
                label.rectTransform.anchoredPosition = at;

            if (label.rectTransform.sizeDelta != size)
                label.rectTransform.sizeDelta = size;
        }

        /// <summary>A line between two screen points (pixels, y up).</summary>
        public void Line(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;

            if (length < 1f)
                return;

            Image line;

            if (_line < _lines.Count)
                line = _lines[_line];
            else
            {
                line = UWUiKit.CreateImage(_lineGroup, "Line", UWUiKit.BottomLeft, new Vector2(0f, 0.5f), s_lineColour);
                _lines.Add(line);
            }

            _line++;

            if (!line.gameObject.activeSelf)
                line.gameObject.SetActive(true);

            RectTransform rect = line.rectTransform;

            rect.anchoredPosition = from;
            rect.sizeDelta = new Vector2(length, LineThickness);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        /// <summary>Ends the frame: the labels and lines it did not use hide.</summary>
        public void End()
        {
            for (int at = _label; at < _labels.Count; at++)
            {
                if (_labels[at].gameObject.activeSelf)
                    _labels[at].gameObject.SetActive(false);
            }

            for (int at = _line; at < _lines.Count; at++)
            {
                if (_lines[at].gameObject.activeSelf)
                    _lines[at].gameObject.SetActive(false);
            }
        }
    }
}
