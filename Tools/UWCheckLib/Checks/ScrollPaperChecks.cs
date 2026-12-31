using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE MODERN MESSAGE SCROLL'S PAPER (UWScrollPaperBuilder) over a
        /// grid of heights and edge frames, from MAIN.BYT and from Classic Wide's widened frame,
        /// hashed against Pins/scroll-paper-hashes.txt (its own file). The
        /// heights: the frame's own and some rows more or fewer, as the scroll's lines ask for (a
        /// line's height more or less per line from four; the rows are given, not taken from the
        /// font, which the GOG archive does not carry). The hashes are of our composed pictures, not
        /// of the game's art.
        /// </summary>
        private static void CheckScrollPaper(CheckContext context)
        {
            Check.Group("Scroll paper hashes (UWScrollPaperBuilder over heights and edge frames)");

            DataImport data = context.Data;
            UWTextures textures = data.GameData.Textures;
            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach ((string frame, int wideExtra) in new[] { ("main", -1), ("classic wide 1", 1), ("classic wide 100", 100), ("classic wide 480", 480) })
            {
                string wideLabel = frame;
                UWPicture wide = null;

                if (wideExtra >= 0)
                {
                    try
                    {
                        wide = UWClassicWideBuilder.Build(textures, wideExtra).Picture;
                    }
                    catch (Exception exception)
                    {
                        now["scroll paper: " + wideLabel] = "<threw " + exception.GetType().Name + ">";

                        continue;
                    }
                }

                foreach (int extra in new[] { -12, -6, 0, 6, 7, 12, 18, 24, 28 })
                {
                    for (int edge = 0; edge < UWScrollEdgeRules.MainFrames; edge++)
                    {
                        // Every edge frame at the frame's own height and one taller, the first elsewhere.
                        if (edge > 0 && extra != 0 && extra != 12)
                            continue;

                        string name = string.Format("scroll paper: {0} extra {1} edge {2}", wideLabel, extra, edge);

                        try
                        {
                            UWPicture paper = UWScrollPaperBuilder.Build(textures, wide, extra, edge);

                            now[name] = paper == null ? "null" : string.Format("{0}x{1} {2:X8}", paper.Width, paper.Height, Crc32(paper));
                        }
                        catch (Exception exception)
                        {
                            now[name] = "<threw " + exception.GetType().Name + ">";
                        }
                    }
                }
            }

            // NARROWER (issue 29): the paper's ends as the full one's, only the plain runs of the rims taken out.
            UWPicture full = UWScrollPaperBuilder.Build(textures, null, 0, 0);

            foreach (int less in new[] { 16, 82, 160, UWScrollPaperBuilder.MaxNarrow })
            {
                UWPicture narrow = UWScrollPaperBuilder.Build(textures, null, 0, 0, -less);
                bool same = full != null && narrow != null && narrow.Width == full.Width - less && narrow.Height == full.Height;

                for (int y = 0; same && y < full.Height; y++)
                {
                    for (int x = 0; x < 36; x++)
                        same &= narrow.Get(x, y).Equals(full.Get(x, y));

                    for (int x = 242; x < full.Width; x++)
                        same &= narrow.Get(x - less, y).Equals(full.Get(x, y));
                }

                ExpectBool("scroll paper: " + less + " columns narrower keeps both ends, rollers and edges", same, true);
            }

            ComparePins(context, "scroll-paper-hashes.txt", "scroll paper", now, name =>
            {
                int from = name.IndexOf(": ", StringComparison.Ordinal) + 2;
                int at = name.IndexOf(" extra", StringComparison.Ordinal);

                return at > from ? "from " + name.Substring(from, at - from) : name;
            });
        }
    }
}
