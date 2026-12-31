using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ONE PLACE WHERE TEXT IN THE ORIGINAL FONTS BECOMES A UNITY TEXTURE. The pixels are drawn
    /// engine-free (UWTextRaster, so that the interface does not hang on Unity) and only uploaded
    /// here, through UWTextureFactory.
    ///
    /// A TEXT IS ASKED FOR BY WHAT IT SHOWS (font, lines, width, colours, alignment, filter, input
    /// box) and handed out as a Handle, counted: labels showing the same text share one texture, and
    /// the texture of a text nobody shows any more is kept among the last few idle ones (a stats value
    /// going back and forth, the blinking input box) and destroyed once more than IdleKept wait. THE
    /// SERVICE OWNS the textures: nobody destroys one it handed out, and a texture handed out is
    /// never changed afterwards - the input box is part of what is asked for, not drawn into a
    /// finished texture.
    ///
    /// Labels hold their text through a Slot (UWTextLabel does, and the modern scroll and the
    /// minimap's notes): it compares what is asked with what it holds without allocating, so a text
    /// set every frame (the weight, the stack counts) costs a comparison and no key string. A Slot is
    /// released when its owner goes (UWTextLabel.OnDestroy), so a scene reload leaves nothing behind.
    ///
    /// Static like UWIconCache rather than a member of UWGameUI: the main menu, the character creation
    /// and the cutscenes show text in the original fonts as well.
    /// </summary>
    public static class UWTextTextures
    {
        /// <summary>How many textures of texts nobody shows are kept for a quick return.</summary>
        private const int IdleKept = 32;

        /// <summary>One text's texture, never changed after it is made.</summary>
        public sealed class Handle
        {
            internal readonly UWFont _font;

            internal readonly string[] _lines;

            internal readonly Color32[] _colours;

            internal readonly int _width;

            internal readonly UWTextRaster.ColoursEnum _colourMode;

            internal readonly bool _centred;

            internal readonly FilterMode _filter;

            internal readonly bool _cursor;

            internal readonly (UWFont, string) _key;

            internal int _refs;

            internal Handle(UWFont font, string[] lines, Color32[] colours, int width, UWTextRaster.ColoursEnum colourMode,
                bool centred, FilterMode filter, bool cursor, (UWFont, string) key)
            {
                _font = font;
                _lines = lines;
                _colours = colours;
                _width = width;
                _colourMode = colourMode;
                _centred = centred;
                _filter = filter;
                _cursor = cursor;
                _key = key;
            }

            /// <summary>The picture; its size is what the label takes as its own.</summary>
            public Texture2D Texture { get; internal set; }

            /// <summary>The lines drawn.</summary>
            public IReadOnlyList<string> Lines => _lines;

            /// <summary>The colour at the start of each line - the modern font colours its lines with it.</summary>
            public List<Color32> LineColours { get; } = new List<Color32>();

            /// <summary>Whether this is the text asked for (compared field by field, nothing allocated).</summary>
            public bool Matches(UWFont font, IReadOnlyList<string> lines, int width, Color32[] colours,
                UWTextRaster.ColoursEnum colourMode, bool centred, FilterMode filter, bool cursor)
            {
                if (!ReferenceEquals(_font, font) || _width != width || _colourMode != colourMode || _centred != centred
                    || _filter != filter || _cursor != cursor || lines == null || lines.Count != _lines.Length
                    || (colours?.Length ?? 0) != _colours.Length)
                    return false;

                for (int at = 0; at < _colours.Length; at++)
                {
                    Color32 mine = _colours[at];
                    Color32 asked = colours[at];

                    if (mine.r != asked.r || mine.g != asked.g || mine.b != asked.b || mine.a != asked.a)
                        return false;
                }

                for (int at = 0; at < _lines.Length; at++)
                {
                    if (!string.Equals(_lines[at], lines[at] ?? string.Empty))
                        return false;
                }

                return true;
            }
        }

        /// <summary>
        /// The text one label shows: Set asks the service only when the text changed, releases the one
        /// it held, and says whether it changed; Release lets go of it (when the label goes).
        /// </summary>
        public sealed class Slot
        {
            public Handle Current { get; private set; }

            public Handle Set(UWFont font, IReadOnlyList<string> lines, int width, Color32[] colours,
                UWTextRaster.ColoursEnum colourMode, bool centred, FilterMode filter, bool cursor, out bool changed)
            {
                if (Current != null && Current.Texture != null
                    && Current.Matches(font, lines, width, colours, colourMode, centred, filter, cursor))
                {
                    changed = false;

                    return Current;
                }

                Handle acquired = Acquire(font, lines, width, colours, colourMode, centred, filter, cursor);

                UWTextTextures.Release(Current);
                Current = acquired;
                changed = true;

                return acquired;
            }

            public void Release()
            {
                UWTextTextures.Release(Current);
                Current = null;
            }
        }

        private static readonly Dictionary<(UWFont, string), Handle> s_handles = new Dictionary<(UWFont, string), Handle>();

        /// <summary>The handles nobody holds, the longest unused first.</summary>
        private static readonly List<Handle> s_idle = new List<Handle>();

        /// <summary>Texts held by at least one label.</summary>
        public static int HeldCount => s_handles.Count - s_idle.Count;

        /// <summary>Texts nobody shows, kept for a quick return.</summary>
        public static int IdleCount => s_idle.Count;

        /// <summary>
        /// The texture of a text, counted once more (give it back with Release), or null when there is
        /// nothing to draw. colours: the code table (Codes) or a colour per line (PerLine), see
        /// UWTextRaster; null or empty draws white.
        /// </summary>
        public static Handle Acquire(UWFont font, IReadOnlyList<string> lines, int width, Color32[] colours,
            UWTextRaster.ColoursEnum colourMode, bool centred, FilterMode filter, bool cursor = false)
        {
            if (font == null || !font.IsLoaded || lines == null || lines.Count == 0 || width <= 0)
                return null;

            string[] copiedLines = new string[lines.Count];

            for (int at = 0; at < copiedLines.Length; at++)
                copiedLines[at] = lines[at] ?? string.Empty;

            Color32[] copiedColours = colours != null ? (Color32[])colours.Clone() : new Color32[0];
            (UWFont, string) key = (font, Key(copiedLines, width, copiedColours, colourMode, centred, filter, cursor));

            if (!s_handles.TryGetValue(key, out Handle handle))
            {
                handle = new Handle(font, copiedLines, copiedColours, width, colourMode, centred, filter, cursor, key);
                s_handles[key] = handle;
            }

            // A texture destroyed behind the service's back (none should be) is drawn anew.
            if (handle.Texture == null && !Draw(handle))
            {
                s_handles.Remove(key);
                s_idle.Remove(handle);

                return null;
            }

            if (handle._refs == 0)
                s_idle.Remove(handle);

            handle._refs++;

            return handle;
        }

        /// <summary>Gives a text back; the last one to let go puts it among the idle ones.</summary>
        public static void Release(Handle handle)
        {
            if (handle == null || handle._refs <= 0)
                return;

            handle._refs--;

            if (handle._refs > 0)
                return;

            s_idle.Add(handle);

            while (s_idle.Count > IdleKept)
            {
                Handle oldest = s_idle[0];

                s_idle.RemoveAt(0);
                s_handles.Remove(oldest._key);

                if (oldest.Texture != null)
                    Object.Destroy(oldest.Texture);

                oldest.Texture = null;
            }
        }

        private static bool Draw(Handle handle)
        {
            UWColor32[] colours = new UWColor32[handle._colours.Length];

            for (int at = 0; at < colours.Length; at++)
            {
                Color32 colour = handle._colours[at];

                colours[at] = new UWColor32(colour.r, colour.g, colour.b, colour.a);
            }

            List<UWColor32> lineColours = new List<UWColor32>();
            UWPicture picture = UWTextRaster.Render(handle._font, handle._lines, handle._width, colours, handle._colourMode,
                handle._centred, handle._cursor, lineColours);

            if (picture == null)
                return false;

            // The text's colours are its own: no colour help here (the callers pick them, as before).
            handle.Texture = UWTextureFactory.Upload(
                UWUploadPixels.FromColours(picture.Pixels, picture.Width, picture.Height, null, UWUploadPixels.TransparentEnum.Keep),
                picture.Width, picture.Height, handle._filter, TextureWrapMode.Clamp, "UWTextTextures " + handle._lines[0]);

            handle.LineColours.Clear();

            foreach (UWColor32 colour in lineColours)
                handle.LineColours.Add(new Color32(colour.R, colour.G, colour.B, colour.A));

            return true;
        }

        private static string Key(string[] lines, int width, Color32[] colours, UWTextRaster.ColoursEnum colourMode, bool centred,
            FilterMode filter, bool cursor)
        {
            StringBuilder key = new StringBuilder();

            // The language's font (UWFont.FallbackVersion): a text drawn with another
            // language's font is another picture.
            key.Append(width).Append('|').Append((int)colourMode).Append(centred ? 'C' : 'L').Append((int)filter)
                .Append(cursor ? 'I' : '-').Append('|').Append(UWFont.FallbackVersion).Append('|');

            foreach (Color32 colour in colours)
                key.Append(((colour.r << 24) | (colour.g << 16) | (colour.b << 8) | colour.a).ToString("X8")).Append(',');

            key.Append('|').Append(lines.Length);

            foreach (string line in lines)
                key.Append('\0').Append(line);

            return key.ToString();
        }
    }
}
