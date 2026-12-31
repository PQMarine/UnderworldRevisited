using System;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A 3D MODEL WHOSE COLOURS FOLLOW THE GAME: the large blackrock gem (UWBlackrockGemView) and the
    /// moongate (UWMoongateLook). Each vertex keeps a key of its face (the gem a colour register, the gate
    /// its record colour), and this repaints the vertices whenever the colour a key gets changes. Both paths of the model's
    /// solid faces are written: the palette renderer's second UV set (the raw index, its darkness kept) and the vertex colour
    /// of the plain one.
    /// </summary>
    public sealed class UWModelColourView : MonoBehaviour
    {
        private Mesh _mesh;

        private int[] _keys;

        private List<Vector2> _paletteData;

        private List<Color32> _colors;

        private DataImport _data;

        private Func<int, int> _colourOf;

        /// <summary>The colours last painted, by key; a repaint only when one of them changes.</summary>
        private readonly Dictionary<int, int> _painted = new Dictionary<int, int>();

        /// <summary>The game clock in the original's 1/256 s ticks (GAME_TIME): the scene's time, which stops with a paused game.</summary>
        public static long GameTime => (long)(Time.time * 256f);

        /// <summary>keys one per vertex (-1: not repainted), colourOf a key's colour now (-1: keep the built one).</summary>
        public void Init(Mesh mesh, List<int> keys, List<Vector2> paletteData, DataImport data, Func<int, int> colourOf)
        {
            _mesh = mesh;
            _keys = keys.ToArray();
            _paletteData = new List<Vector2>(paletteData);
            _colors = new List<Color32>();
            _mesh.GetColors(_colors);
            _data = data;
            _colourOf = colourOf;
        }

        private void Update()
        {
            if (_mesh == null || _keys == null || _colourOf == null)
                return;

            bool changed = false;

            foreach (int key in _keys)
            {
                if (key < 0)
                    continue;

                int colour = _colourOf(key);

                if (!_painted.TryGetValue(key, out int was) || was != colour)
                {
                    _painted[key] = colour;
                    changed = true;
                }
            }

            if (changed)
                Repaint();
        }

        private void Repaint()
        {
            UWPalette palette = _data != null ? _data.GameData.Palettes.GetPalette(0) : null;

            for (int at = 0; at < _keys.Length && at < _paletteData.Count; at++)
            {
                int key = _keys[at];

                if (key < 0 || !_painted.TryGetValue(key, out int colourIndex) || colourIndex < 0)
                    continue;

                // The darkness the build gave the vertex stays (the y of the palette data is it plus one).
                int darkness = Mathf.Max(0, (int)_paletteData[at].y - 1);

                _paletteData[at] = new Vector2(colourIndex, darkness + 1);

                if (palette != null && at < _colors.Count)
                {
                    int shaded = darkness > 0 && _data.GameData.LightLevels != null ? _data.GameData.LightLevels.Remap(darkness, colourIndex) : colourIndex;
                    UWColor32 colour = palette.GetUWColor(shaded);

                    _colors[at] = new Color32(colour.R, colour.G, colour.B, 255);
                }
            }

            _mesh.SetUVs(1, _paletteData);

            if (_colors.Count == _keys.Length)
                _mesh.SetColors(_colors);
        }
    }
}
