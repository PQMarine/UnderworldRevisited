using UnderworldRevisited.Shared;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BACKS OF THE MODERN INTERFACE'S PARTS: which shape, colour, pattern
    /// and border a part's generated back has (UWBackdropArt). Kept per part in the settings
    /// (UWUserSettings.ModernBacks, "part:shape:colour:pattern:border" by semicolons), so every part can
    /// have one; the layout editor's inspector offers it for every part. A part that was never given
    /// one has none - the Modern default stays as it is.
    ///
    /// FOR EVERY PART: the parts
    /// with their own leather (IsLeatherPart) get the back IN THE LEATHER'S PLACE - a rectangle in the
    /// colour and pattern, its border instead of the leather's; none keeps the leather. The others
    /// (compass, heading, vitals, messages, spells) get it BEHIND them, their own art staying on top.
    /// </summary>
    public static class UWModernBacks
    {
        public struct Back
        {
            public UWBackdropArt.ShapeEnum Shape;

            public UWBackdropArt.ColourEnum Colour;

            public UWBackdropArt.PatternEnum Pattern;

            public bool Border;

            /// <summary>A number per distinct back, for the parts' picture caches.</summary>
            public int Key => ((int)Shape * 1000) + ((int)Colour * 100) + ((int)Pattern * 10) + (Border ? 1 : 0);
        }

        /// <summary>Counts every change, for the parts' picture caches.</summary>
        public static int Version { get; private set; }

        /// <summary>The colour help and the backs together: changes when either does (both only grow).</summary>
        public static int ArtVersion => UWColourVision.Version + Version;

        /// <summary>The parts that have their own leather, which a back replaces.</summary>
        public static bool IsLeatherPart(UWModernLayout.ElementEnum element)
        {
            switch (element)
            {
                case UWModernLayout.ElementEnum.ActionBar:
                case UWModernLayout.ElementEnum.Minimap:
                case UWModernLayout.ElementEnum.Bags:
                case UWModernLayout.ElementEnum.CharacterPanel:
                case UWModernLayout.ElementEnum.RunePanel:
                case UWModernLayout.ElementEnum.Conversation:
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>The backs were set from outside (the layout editor's snapshot): built anew.</summary>
        public static void Reloaded()
        {
            Version++;
        }

        /// <summary>No back of its own.</summary>
        public static Back None => new Back { Shape = UWBackdropArt.ShapeEnum.None, Border = true };

        /// <summary>What a part shows: none, leather clouds with a border once a shape is chosen.</summary>
        public static Back Chosen(UWUserSettings settings, UWModernLayout.ElementEnum element)
        {
            Back back = None;

            foreach (string entry in (settings.ModernBacks ?? string.Empty).Split(';'))
            {
                string[] parts = entry.Split(':');

                if (parts.Length != 5 || !int.TryParse(parts[0], out int elementNumber) || elementNumber != (int)element)
                    continue;

                int.TryParse(parts[1], out int shape);
                int.TryParse(parts[2], out int colour);
                int.TryParse(parts[3], out int pattern);

                back.Shape = (UWBackdropArt.ShapeEnum)UnityEngine.Mathf.Clamp(shape, 0, 2);
                back.Colour = (UWBackdropArt.ColourEnum)UnityEngine.Mathf.Clamp(colour, 0, 3);
                back.Pattern = (UWBackdropArt.PatternEnum)UnityEngine.Mathf.Clamp(pattern, 0, 3);
                back.Border = parts[4] == "1";
            }

            return back;
        }

        public static void Set(UWUserSettings settings, UWModernLayout.ElementEnum element, Back back)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();

            foreach (string entry in (settings.ModernBacks ?? string.Empty).Split(';'))
            {
                string[] parts = entry.Split(':');

                if (parts.Length != 5 || !int.TryParse(parts[0], out int elementNumber) || elementNumber == (int)element)
                    continue;

                text.Append(entry).Append(';');
            }

            text.Append((int)element).Append(':').Append((int)back.Shape).Append(':').Append((int)back.Colour).Append(':')
                .Append((int)back.Pattern).Append(':').Append(back.Border ? "1" : "0");

            settings.ModernBacks = text.ToString();
            settings.Save();
            Version++;
        }
    }
}
