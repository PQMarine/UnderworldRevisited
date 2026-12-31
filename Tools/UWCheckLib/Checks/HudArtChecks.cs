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
        /// EVERY COMPOSED HUD PICTURE (UWHudArt, UWBackdropArt) over a grid of sizes and options,
        /// hashed, against Pins/hud-art-hashes.txt. The user confirmed these pictures pixel by
        /// pixel (the cloud leather, the freed paperdoll, the stone shelf seams, the Classic Wide
        /// cuts, the compass disc), so the split of UWHudArt into builder classes had
        /// to keep every hash. The hashes are of our composed pictures, not of the game's art. The
        /// builders' Compose cores on synthetic pictures: the HudArtCompose group.
        /// </summary>
        private static void CheckHudArt(CheckContext context)
        {
            Check.Group("HUD art hashes (UWHudArt and UWBackdropArt over a grid of sizes)");

            DataImport data = context.Data;
            UWTextures textures = data.GameData.Textures;
            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            void Add(string name, UWPicture picture, string extra = null)
            {
                now[name] = picture == null
                    ? "null"
                    : string.Format("{0}x{1} {2:X8}{3}", picture.Width, picture.Height, Crc32(picture), extra != null ? " " + extra : "");
            }

            void AddMask(string name, bool[] mask)
            {
                now[name] = mask == null ? "null" : string.Format("{0} {1:X8}", mask.Length, Crc32(mask));
            }

            void Try(string name, Action build)
            {
                try
                {
                    build();
                }
                catch (Exception exception)
                {
                    now[name] = "<threw " + exception.GetType().Name + ">";
                }
            }

            (int W, int H)[] leatherSizes = { (1, 1), (8, 8), (9, 9), (20, 12), (44, 24), (85, 41), (100, 60), (160, 41), (236, 80), (300, 200), (320, 24) };

            foreach ((int width, int height) in leatherSizes)
                for (int variant = 0; variant < 3; variant++)
                {
                    string name = string.Format("leather: {0}x{1} v{2}", width, height, variant);

                    Try(name, () => Add(name, UWHudArt.BuildLeather(textures, width, height, variant)));
                }

            foreach ((int width, int height) in new[] { (20, 12), (85, 41), (236, 80) })
            {
                string name = string.Format("leather tab: {0}x{1}", width, height);

                Try(name, () => Add(name, UWHudArt.BuildLeatherTab(textures, width, height)));
            }

            foreach ((int width, int openHalf) in new[] { (44, 46), (120, 60), (200, 46), (320, 100) })
            {
                string name = string.Format("heading strip: {0} open {1}", width, openHalf);

                Try(name, () => Add(name, UWHudArt.BuildHeadingStrip(textures, width, openHalf)));
            }

            foreach (int width in new[] { 120, 320 })
            {
                string name = "heading strip: " + width + " brand centred";

                Try(name, () => Add(name, UWHudArt.BuildHeadingStripWithBrandAt(textures, width, UWHudArt.BrandCentredLeft(width))));
            }

            Try("slot: circle", () => Add("slot: circle", UWHudArt.BuildSlotCircle(textures)));
            Try("slot: ring plain", () => Add("slot: ring plain", UWHudArt.BuildSlotRing(textures)));
            Try("paperdoll: page", () => Add("paperdoll: page", UWHudArt.BuildPaperdollPage(textures)));
            Try("paperdoll: marks plain", () => Add("paperdoll: marks plain", UWHudArt.BuildPaperdollMarks(textures)));

            foreach (UWBackdropArt.ColourEnum colour in Enum.GetValues(typeof(UWBackdropArt.ColourEnum)))
            {
                UWBackdropArt.ColourEnum ringColour = colour;

                Try("slot: ring " + ringColour, () => Add("slot: ring " + ringColour, UWHudArt.BuildSlotRing(textures, UWBackdropArt.Ramp(textures, ringColour))));
                Try("paperdoll: marks " + ringColour, () => Add("paperdoll: marks " + ringColour, UWHudArt.BuildPaperdollMarks(textures, UWBackdropArt.Ramp(textures, ringColour))));
                Try("backdrop: ramp " + ringColour, () =>
                {
                    List<UWColor32> ramp = UWBackdropArt.Ramp(textures, ringColour);
                    UWPicture strip = new UWPicture(Math.Max(1, ramp.Count), 1);

                    for (int at = 0; at < ramp.Count; at++)
                        strip.Set(at, 0, ramp[at]);

                    Add("backdrop: ramp " + ringColour, strip);
                });
            }

            List<UWTexture> bodies = textures.GetTexturesByType(UWTexture.TextureTypes.BODIES);

            for (int body = 0; bodies != null && body < bodies.Count; body++)
            {
                int at = body;
                string name = "paperdoll: figure body " + at;

                Try(name, () =>
                {
                    UWPicture figure = UWHudArt.ComposePaperdoll(textures, at, new List<UWPicture>(), new List<(int X, int Y)>(), out int x, out int y);

                    Add(name, figure, string.Format("at {0},{1}", x, y));
                });

                if (at < 2)
                {
                    string free = "paperdoll: freed body " + at;

                    Try(free, () => Add(free, UWHudArt.FreeOnPage(textures, UWPicture.From(bodies[at]), UWHudArt.PaperdollBodyX, UWHudArt.PaperdollBodyY)));
                    Try(free + " all pieces", () => Add(free + " all pieces",
                        UWHudArt.FreeOnPage(textures, UWPicture.From(bodies[at]), UWHudArt.PaperdollBodyX, UWHudArt.PaperdollBodyY, false)));
                }
            }

            foreach (bool apart in new[] { false, true })
            {
                string name = "shelf: gem " + (apart ? "apart" : "on");

                Try(name, () =>
                {
                    UWPicture shelf = UWHudArt.BuildShelf(textures, out UWShelfBuilder.ShelfLayout layout, apart);

                    Add(name, shelf, string.Format("flasks {0},{1} {2},{3} gem {4},{5}", layout.HealthFlaskX, layout.HealthFlaskY,
                        layout.ManaFlaskX, layout.ManaFlaskY, layout.GemX, layout.GemY));
                });
            }

            Try("shelf: gem stand", () =>
            {
                UWPicture stand = UWHudArt.BuildGemStand(textures, out int gemX, out int gemY);

                Add("shelf: gem stand", stand, string.Format("gem {0},{1}", gemX, gemY));
            });

            foreach (int width in new[] { 1, 24, 25, 80, 81, 150, 250 })
            {
                string name = "stone shelf: " + width;

                Try(name, () => Add(name, UWHudArt.BuildStoneShelf(textures, width)));
            }

            foreach (int extraWidth in new[] { 0, 1, 2, 63, 100, 201, 480 })
            {
                string name = "classic wide: extra " + extraWidth;

                Try(name, () =>
                {
                    UWClassicWideBuilder.ClassicWideFrame frame = UWHudArt.BuildClassicWideFrame(textures, extraWidth);

                    Add(name, frame.Picture, string.Format("extra {0} left {1} hole {2},{3} {4}x{5}", frame.Extra, frame.Left,
                        frame.Hole.X, frame.Hole.Y, frame.Hole.Width, frame.Hole.Height));
                });
            }

            Try("conversation: header", () => Add("conversation: header", UWHudArt.BuildConversationHeader(textures)));
            Try("conversation: header padded", () => Add("conversation: header padded", UWHudArt.PadAndOutline(UWHudArt.BuildConversationHeader(textures), false)));
            Try("conversation: header outlined", () => Add("conversation: header outlined", UWHudArt.PadAndOutline(UWHudArt.BuildConversationHeader(textures), true)));

            foreach (int rows in new[] { 29, 89, 120 })
                foreach (bool knobs in new[] { false, true })
                {
                    string name = string.Format("conversation: parchment {0} rows{1}", rows, knobs ? " knobs" : "");

                    Try(name, () => Add(name, UWHudArt.BuildConversationParchment(textures, rows, knobs)));
                }

            foreach (bool outline in new[] { false, true })
            {
                string suffix = outline ? " outlined" : "";

                Try("rune hollow:" + suffix, () => Add("rune hollow:" + suffix, UWHudArt.BuildRuneHollow(textures, outline)));
                Try("compass: disc" + suffix, () => Add("compass: disc" + suffix, UWHudArt.BuildCompassDisc(textures, outline)));
            }

            List<UWTexture> compass = textures.GetTexturesByType(UWTexture.TextureTypes.COMPASS);

            for (int picture = 0; compass != null && picture < compass.Count && picture < 20; picture++)
            {
                int at = picture;
                string name = "compass: " + (at < 4 ? "cross mask " : "tip keeps ") + at;

                Try(name, () =>
                {
                    UWColor32[] pixels = compass[at].GetUWColor32();
                    bool[] keep;

                    if (at < 4)
                        keep = UWHudArt.CompassCrossMask(pixels, compass[at].Width, compass[at].Height);
                    else
                    {
                        keep = new bool[pixels.Length];

                        for (int pixel = 0; pixel < pixels.Length; pixel++)
                            keep[pixel] = UWHudArt.CompassTipKeeps(pixels[pixel]);
                    }

                    AddMask(name, keep);
                });
            }

            Try("flasks: mask", () => AddMask("flasks: mask", UWHudArt.BuildFlaskMask(data.GameData.Flasks)));
            Try("flasks: free mask", () => AddMask("flasks: free mask", UWHudArt.BuildFreeFlaskMask(data.GameData.Flasks)));
            Try("flasks: gem mask", () => AddMask("flasks: gem mask", UWHudArt.BuildGemMask(data.GameData.PowerGem)));

            foreach (UWBackdropArt.ShapeEnum shape in new[] { UWBackdropArt.ShapeEnum.Oval, UWBackdropArt.ShapeEnum.Rect })
                foreach (UWBackdropArt.ColourEnum colour in Enum.GetValues(typeof(UWBackdropArt.ColourEnum)))
                    foreach (UWBackdropArt.PatternEnum pattern in Enum.GetValues(typeof(UWBackdropArt.PatternEnum)))
                        foreach (bool border in new[] { false, true })
                        {
                            UWBackdropArt.ShapeEnum shapeAt = shape;
                            UWBackdropArt.ColourEnum colourAt = colour;
                            UWBackdropArt.PatternEnum patternAt = pattern;
                            bool borderAt = border;
                            string name = string.Format("backdrop: {0} {1} {2}{3}", shapeAt, colourAt, patternAt, borderAt ? " border" : "");

                            Try(name, () => Add(name, UWBackdropArt.Build(textures, 100, 60, shapeAt, colourAt, patternAt, borderAt)));
                        }

            Try("backdrop: none", () => Add("backdrop: none", UWBackdropArt.Build(textures, 100, 60, UWBackdropArt.ShapeEnum.None,
                UWBackdropArt.ColourEnum.Leather, UWBackdropArt.PatternEnum.Clouds, false)));

            // The pure functions, as sequences.
            Try("pure: classic wide shift", () =>
            {
                List<int> shifts = new List<int>();

                foreach (int extra in new[] { 0, 63, 480 })
                    for (int y = 0; y < 200; y += 7)
                        for (int x = 0; x < 320; x += 3)
                            shifts.Add(UWHudArt.ClassicWideShiftX(x, y, extra));

                now["pure: classic wide shift"] = string.Format("{0} {1:X8}", shifts.Count, Crc32(shifts.ToArray()));
            });

            Try("pure: page column to main", () =>
            {
                int[] columns = new int[UWHudArt.PaperdollPageWidth];

                for (int at = 0; at < columns.Length; at++)
                    columns[at] = UWHudArt.PageColumnToMain(at);

                now["pure: page column to main"] = string.Format("{0} {1:X8}", columns.Length, Crc32(columns));
            });

            Try("pure: compass disc arrows", () =>
            {
                List<int> arrows = new List<int>();

                for (int y = 0; y < 37; y++)
                    for (int x = 0; x < 65; x++)
                        arrows.Add(UWHudArt.CompassDiscArrowAt(x, y));

                now["pure: compass disc arrows"] = string.Format("{0} {1:X8}", arrows.Count, Crc32(arrows.ToArray()));
            });

            // The frame picture is decoded once and shared by every builder: after all
            // of them it is still MAIN.BYT as the file has it, and the same picture each call.
            UWTexture main = textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);

            Check.Bool("art: the kept frame picture is MAIN.BYT unchanged after every builder, and kept",
                Crc32(UWMainFrame.Picture(textures)) == Crc32(UWPicture.From(main))
                && ReferenceEquals(UWMainFrame.Picture(textures), UWMainFrame.Picture(textures)), true);

            ComparePins(context, "hud-art-hashes.txt", "art", now, name =>
            {
                int at = name.IndexOf(':');

                return at > 0 ? name.Substring(0, at) : name;
            });
        }
    }
}
