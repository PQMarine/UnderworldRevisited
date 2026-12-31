using System;
using System.Collections.Generic;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE HUD ART BUILDERS' COMPOSE CORES ON SYNTHETIC PICTURES, no
        /// game data: every builder under Presentation/HudArt composes from a made-up frame picture (a hashed
        /// pattern without black, its view's hole black), and the checks hold what the builders promise
        /// whatever the pictures - the sizes, the alpha (opaque, or keyed only where the masks say), the
        /// outlines black and only around what is there, the same bytes twice, the inputs untouched -
        /// plus the shared helpers (UWMask, UWMaskText, UWPixelOps, UWSeededRandom, UWNoise) and the
        /// hand-made masks against their places. The pictures of the real data are pinned by the HudArt
        /// group (Pins/hud-art-hashes.txt).
        /// </summary>
        private static void CheckHudArtCompose()
        {
            Check.Group("HUD art builders on synthetic pictures (the Compose cores and the pixel helpers)");

            CheckArtHelpers();
            CheckArtMasks();

            UWPicture main = ArtPattern(UWClassicLayout.Screen.Width, UWClassicLayout.Screen.Height, 1);

            UWPixelOps.Fill(main, UWClassicLayout.ClassicWide.Hole, UWPixelOps.Transparent);

            uint mainBefore = Crc32(main);

            CheckArtLeather();
            CheckArtSlotAndPage(main);
            CheckArtPageFreer(main);
            CheckArtShelves(main);
            CheckArtClassicWide(main);
            CheckArtConversation(main);
            CheckArtCompass(main);
            CheckArtScrollPaper(main);

            Check.Bool("compose: the frame picture given is not changed", Crc32(main) == mainBefore, true);
        }

        /// <summary>A made-up picture: every pixel's colour hashed from its place, opaque, never near
        /// black (each channel 20 or more).</summary>
        private static UWPicture ArtPattern(int width, int height, int seed)
        {
            UWPicture picture = new UWPicture(width, height);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    uint hash = unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ (seed * 83492791)));

                    hash ^= hash >> 13;
                    hash = unchecked(hash * 0x5bd1e995u);
                    hash ^= hash >> 15;

                    picture.Set(x, y, new UWColor32((byte)(40 + (hash & 0x7F)), (byte)(30 + ((hash >> 8) & 0x7F)),
                        (byte)(20 + ((hash >> 16) & 0x7F)), 255));
                }
            }

            return picture;
        }

        /// <summary>Whether every pixel's alpha is 0 or 255.</summary>
        private static bool ArtAlphaKeyed(UWPicture picture)
        {
            foreach (UWColor32 colour in picture.Pixels)
            {
                if (colour.A != 0 && colour.A != 255)
                    return false;
            }

            return true;
        }

        private static int ArtVisible(UWPicture picture)
        {
            int count = 0;

            foreach (UWColor32 colour in picture.Pixels)
                count += colour.A > 0 ? 1 : 0;

            return count;
        }

        private static string ArtSize(UWPicture picture)
        {
            return picture == null ? "null" : picture.Width + "x" + picture.Height;
        }

        /// <summary>Whether every pixel of after that differs from the padded before (one pixel of
        /// room all round) is opaque black - an outline adds nothing else.</summary>
        private static bool ArtOnlyBlackAdded(UWPicture before, UWPicture after, int left, int top)
        {
            for (int y = 0; y < after.Height; y++)
            {
                for (int x = 0; x < after.Width; x++)
                {
                    int beforeX = x - left;
                    int beforeY = y - top;
                    UWColor32 was = beforeX >= 0 && beforeY >= 0 && beforeX < before.Width && beforeY < before.Height ? before.Get(beforeX, beforeY) : UWPixelOps.Transparent;
                    UWColor32 now = after.Get(x, y);

                    if (was.A == 0 && now.A == 0)
                        continue;

                    if (!UWPixelRules.Same(was, now) && !UWPixelRules.Same(now, UWPixelOps.Black))
                        return false;
                }
            }

            return true;
        }

        // ------------------------------------------------- The helpers

        private static void CheckArtHelpers()
        {
            UWSeededRandom random = new UWSeededRandom(1u);

            Check.Seq("helpers: UWSeededRandom is xorshift32 (13, 17, 5)", new[] { (int)random.Next(), (int)random.Next(), (int)random.Next() },
                new[] { 270369, 67634689, unchecked((int)2647435461u) });
            Check.Int("helpers: UWSeededRandom.Below is the remainder", new UWSeededRandom(1u).Below(1000), 270369 % 1000);

            bool noise = true;

            for (int at = 0; at < 500; at++)
            {
                float hash = UWNoise.Hash(at * 7, at * 13 - 900, at % 5);
                float clouds = UWNoise.Clouds(at * 11, at * 3, 0);

                noise &= hash >= 0f && hash < 1f && clouds >= 0f && clouds <= 1f
                    && hash == UWNoise.Hash(at * 7, at * 13 - 900, at % 5) && clouds == UWNoise.Clouds(at * 11, at * 3, 0);
            }

            Check.Bool("helpers: UWNoise in 0 to 1 and the same for the same point", noise, true);

            // Costs 5 7 5 2 9 2 offered as candidates 0 to 5: the cheapest three, of equal costs the
            // one found first ahead; the pick one of them by the sequence.
            long[] bestCosts = new long[UWTextureSynth.Best];
            int[] best = new int[UWTextureSynth.Best];
            int found = 0;
            long[] offered = { 5, 7, 5, 2, 9, 2 };

            for (int at = 0; at < offered.Length; at++)
                UWTextureSynth.PickBest3(bestCosts, best, ref found, offered[at], at);

            Check.Seq("helpers: UWTextureSynth.PickBest3 keeps the three cheapest, ties in the order found",
                new[] { best[0], best[1], best[2], found }, new[] { 3, 5, 0, 6 });
            Check.Int("helpers: UWTextureSynth.PickOne by the sequence", UWTextureSynth.PickOne(best, found, new UWSeededRandom(1u)),
                best[270369 % 3]);

            // A pixel against itself costs nothing (all 24 neighbours compared); against its neighbour
            // something; with nothing known or nothing to draw from it is no match.
            UWPicture synth = ArtPattern(7, 7, 9);
            UWMask all = new UWMask(7, 7);
            UWMask none = new UWMask(7, 7);

            for (int at = 0; at < all.Bits.Length; at++)
                all.Bits[at] = true;

            bool self = UWTextureSynth.MatchCost(synth, all, 3, 3, 0, 7, synth, all, 0, 3, 3, 24, out long selfCost);
            bool other = UWTextureSynth.MatchCost(synth, all, 3, 3, 0, 7, synth, all, 0, 4, 3, 4, out long otherCost);

            Check.Bool("helpers: UWTextureSynth.MatchCost (itself 0, a neighbour more, nothing known or usable no match)",
                self && selfCost == 0 && other && otherCost > 0
                && !UWTextureSynth.MatchCost(synth, none, 3, 3, 0, 7, synth, all, 0, 3, 3, 1, out _)
                && !UWTextureSynth.MatchCost(synth, all, 3, 3, 0, 7, synth, none, 0, 3, 3, 1, out _), true);

            // A wall across a 7 x 5 mask: the flood from the left stays left of it.
            UWMask wall = new UWMask(7, 5);

            for (int y = 0; y < 5; y++)
                wall[3, y] = true;

            UWMask flood = UWMask.Flood(7, 5, new[] { 0 }, (x, y) => !wall[x, y]);
            int flooded = 0;

            foreach (bool bit in flood.Bits)
                flooded += bit ? 1 : 0;

            Check.Bool("helpers: UWMask.Flood stops at the wall (15 pixels, none right of it)", flooded == 15 && !flood[4, 2] && flood[2, 4], true);

            // Two pieces of 3 (first found wins) and one of 4 diagonally joined (8-connected only).
            UWMask pieces = new UWMask(6, 4);

            foreach ((int pieceX, int pieceY) in new[] { (0, 0), (1, 0), (2, 0), (5, 0), (5, 1), (5, 2), (0, 2), (1, 3), (2, 2), (3, 3) })
                pieces[pieceX, pieceY] = true;

            UWMask largest4 = pieces.Largest(false);
            UWMask largest8 = pieces.Largest(true);

            Check.Bool("helpers: UWMask.Largest - of equal pieces the first, 8-connected joins diagonals",
                largest4[0, 0] && largest4[2, 0] && !largest4[5, 0] && largest8[0, 2] && largest8[3, 3] && !largest8[0, 0], true);
            Check.Int("helpers: UWMask.CountAround", pieces.CountAround(1, 1), 5);

            UWMask full = new UWMask(4, 4);

            for (int at = 0; at < full.Bits.Length; at++)
                full.Bits[at] = true;

            UWMask eroded = full.Eroded();

            Check.Bool("helpers: UWMask.Eroded keeps the inside only", eroded[1, 1] && eroded[2, 2] && !eroded[0, 1] && !eroded[3, 3], true);

            Check.Bool("helpers: UWMaskText refuses a ragged row, a stray character, a wrong place",
                ArtThrows(() => new UWMaskText(new[] { "..", "." }, ".X", new UWRectInt(0, 0, 2, 2)))
                && ArtThrows(() => new UWMaskText(new[] { "..", ".Y" }, ".X", new UWRectInt(0, 0, 2, 2)))
                && ArtThrows(() => new UWMaskText(new[] { "..", ".X" }, ".X", new UWRectInt(0, 0, 3, 2))), true);

            UWMaskText text = new UWMaskText(new[] { ".X.", "XFX" }, ".XF", new UWRectInt(5, 6, 3, 2));
            UWMask xs = text.Where('X');

            Check.Bool("helpers: UWMaskText reads its rows", text.Is(1, 1, 'F') && text.At(0, 1) == 'X' && xs[1, 0] && !xs[1, 1]
                && text.Place.X == 5, true);

            UWPicture dot = new UWPicture(5, 5);

            dot.Set(2, 2, new UWColor32(200, 100, 50, 255));

            UWPicture shape = UWPixelOps.Copy(dot);

            UWPixelOps.Outline(dot, (x, y) => shape.Get(x, y).A == 0,
                (x, y) => x >= 0 && y >= 0 && x < 5 && y < 5 && shape.Get(x, y).A != 0, UWPixelOps.Black);
            Check.Bool("helpers: UWPixelOps.Outline rings the dot in black, nothing beyond", ArtVisible(dot) == 9
                && UWPixelRules.Same(dot.Get(1, 1), UWPixelOps.Black) && dot.Get(0, 0).A == 0, true);

            UWPicture padded = UWPixelOps.Pad(shape, 1, 2, 3, 4);

            Check.Bool("helpers: UWPixelOps.Pad", ArtSize(padded) == "9x11" && padded.Get(3, 4).A == 255, true);

            UWPicture tiled = UWPixelOps.MirrorTile(ArtPattern(3, 2, 7), 9, 4, true, true);

            Check.Bool("helpers: UWPixelOps.MirrorTile flips every second copy",
                UWPixelRules.Same(tiled.Get(3, 0), tiled.Get(2, 0)) && UWPixelRules.Same(tiled.Get(6, 0), tiled.Get(0, 0))
                && UWPixelRules.Same(tiled.Get(0, 2), tiled.Get(0, 1)), true);
            Check.Bool("helpers: the three blacks named in order (pure, edge, outline)",
                UWPixelRules.PureBlackSum < UWPixelRules.EdgeBlackSum && UWPixelRules.EdgeBlackSum < UWPixelRules.OutlineBlackSum, true);
        }

        private static bool ArtThrows(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                return true;
            }

            return false;
        }

        private static void CheckArtMasks()
        {
            UWRectInt screen = new UWRectInt(0, 0, UWClassicLayout.Screen.Width, UWClassicLayout.Screen.Height);
            List<string> problems = new List<string>();

            foreach ((string name, UWMaskText mask) in new[] { ("gargoyle", UWHudMasks.GargoyleHead), ("gem stand", UWHudMasks.GemStand),
                ("compass disc", UWHudMasks.CompassDisc), ("uw2 gargoyle", UWHudMasks.GargoyleHeadUw2),
                ("uw2 compass recess", UWHudMasks.CompassRecessUw2) })
            {
                UWRectInt place = mask.Place;

                if (mask.Width != place.Width || mask.Height != place.Height || place.X < screen.X || place.Y < screen.Y
                    || place.X + place.Width > screen.Width || place.Y + place.Height > screen.Height)
                    problems.Add(name);
            }

            Check.Str("masks: each the size of its place, inside MAIN.BYT", string.Join(", ", problems), string.Empty);

            // The second game's head (UW2 plan part U4d step 1): the first game's size, so the strip's brand, its margins
            // and the eyes' place on it hold for both.
            Check.Bool("masks: the second game's head the first game's size",
                UWHudMasks.GargoyleHeadUw2.Width == UWHudMasks.GargoyleHead.Width && UWHudMasks.GargoyleHeadUw2.Height == UWHudMasks.GargoyleHead.Height
                && UWHudMasks.GargoyleHeadUw2.Width == UWLeatherBuilder.BrandWidth, true);

            foreach (IUWClassicLayout layout in new[] { UWClassicLayout.Instance, UWClassicLayoutUw2.Instance })
            {
                Check.Bool("masks: the eyes' place on the head is the strip's, " + layout.Game,
                    layout.Eyes.X - layout.GargoyleHead.Place.X == UWLeatherBuilder.EyesLeftInBrand
                    && layout.Eyes.Y - layout.GargoyleHead.Place.Y == UWLeatherBuilder.EyesTopInBrand, true);
            }

            // THE SECOND GAME'S RECESSES (UW2 plan stage U6 step 1): the compass's recess bevelled at its top corners and
            // straight below, the face (0x5E/0x33, 0x34 x 0x10) and the gem (0x71/0x30) inside it; the hollow's three
            // runes (rune_x at 0x32, 16 x 16) inside the right recess.
            UWMaskText recess = UWHudMasks.CompassRecessUw2;
            int firstRow = 0;
            int lastRow = 0;

            for (int x = 0; x < recess.Width; x++)
            {
                firstRow += recess.Is(x, 0, 'X') ? 1 : 0;
                lastRow += recess.Is(x, recess.Height - 1, 'X') ? 1 : 0;
            }

            Check.Str("masks: the second game's compass recess, its rim's top row and its straight bottom", firstRow + " " + lastRow, "60 72");

            UWRectInt face = new UWRectInt(UWClassicLayoutUw2.Compass.Left, UWClassicLayoutUw2.Compass.Top, 0x34, 0x10);
            UWRectInt gem = new UWRectInt(UWClassicLayoutUw2.PowerGem.Left, UWClassicLayoutUw2.PowerGem.Top, 1, 1);
            UWRectInt hollow = UWClassicLayoutUw2.RuneHollow.Place;

            Check.Bool("uw2 recesses: the face and the gem inside the compass's recess",
                Inside(face, recess.Place) && Inside(gem, recess.Place), true);
            Check.Bool("uw2 recesses: the three runes inside the hollow, as the frame's rune_x",
                Inside(new UWRectInt(UWClassicLayoutUw2.Runes.ShelfX[0], 199 - UWClassicLayoutUw2.Runes.ShelfY, 16, 16), hollow)
                && Inside(new UWRectInt(UWClassicLayoutUw2.Runes.ShelfX[2], 199 - UWClassicLayoutUw2.Runes.ShelfY, 16, 16), hollow)
                && UWClassicLayoutUw2.RuneHollow.RuneLeft == UWClassicLayoutUw2.Runes.ShelfX[0]
                && UWClassicLayoutUw2.RuneHollow.RuneLeft + (2 * UWClassicLayoutUw2.RuneHollow.RunePitch) == UWClassicLayoutUw2.Runes.ShelfX[2], true);
            Check.Bool("uw2 recesses: the compass's geometry without arrows, with the gem, whole on the disc; the first game's as before",
                !UWCompassGeometry.Uw2.HasArrows && UWCompassGeometry.Uw2.HasGem && !UWCompassGeometry.Uw2.IsFreedOnDisc
                && UWCompassGeometry.Uw1.HasArrows && !UWCompassGeometry.Uw1.HasGem && UWCompassGeometry.Uw1.IsFreedOnDisc, true);

            UWCompassGeometry.Uw1.CrossOnDisc(null, out int crossX, out int crossY);

            Check.Str("uw1: the cross on the disc where the modern compass laid it",
                crossX + "," + crossY, (UWClassicLayout.Compass.Left - UWHudArt.CompassDiscX) + "," + (UWClassicLayout.Compass.Top - UWHudArt.CompassDiscY));
        }

        private static bool Inside(UWRectInt inner, UWRectInt outer)
        {
            return inner.X >= outer.X && inner.Y >= outer.Y && inner.X + inner.Width <= outer.X + outer.Width
                && inner.Y + inner.Height <= outer.Y + outer.Height;
        }

        /// <summary>
        /// CLASSIC WIDE ON THE SECOND GAME'S FRAME (UW2 plan stage U7 step 1): the geometry per game (the first game's the
        /// table's numbers as before), the bands and cuts in order, the view's cuts at the hole's edges, every band's second
        /// cut left of the right block; widened, the right block moved whole and the left edge kept, the hole clear in the
        /// camera's area only, its black ring and the gargoyle's teeth opaque, the ledge's grown marble without the hollows'
        /// black lines, the same picture every time.
        /// </summary>
        private static void CheckUw2ClassicWide(CheckContext context)
        {
            Check.Group("Classic Wide on the second game's frame (UW2 plan stage U7 step 1)");

            UWClassicWideGeometry first = UWClassicWideGeometry.Of(null);
            Check.Bool("classic wide: the first game's geometry is the table's",
                ReferenceEquals(first, UWClassicWideGeometry.Uw1) && SameCuts(first.Cuts, UWClassicLayout.ClassicWide.Cuts)
                && first.TopRows == UWClassicLayout.ClassicWide.TopRows && first.HoleBlack < 0 && first.CoversBakedNeedle, true);
            Check.Str("classic wide: the columns put in shared among the cuts (2 of 106 at 1, 4 of 106 at 1 to 3, 4 of 240)",
                UWClassicWideGeometry.Share(106, 1, 2) + " " + UWClassicWideGeometry.Share(106, 1, 4) + "/" + UWClassicWideGeometry.Share(106, 2, 4)
                + "/" + UWClassicWideGeometry.Share(106, 3, 4) + " " + UWClassicWideGeometry.Share(240, 1, 4), "53 26/53/79 60");

            UWClassicWideGeometry geo = UWClassicWideGeometry.Uw2;
            bool order = 0 < geo.TopRows && geo.TopRows < geo.LedgeTop && geo.LedgeTop < geo.ScrollTop
                && geo.ScrollTop < UWClassicLayout.Screen.Height && geo.Cuts.Length == 4 && geo.Sources.Length == 4;

            for (int band = 0; band < 4; band++)
            {
                int[] cuts = geo.Cuts[band];

                order &= cuts.Length >= 2 && 0 < cuts[0] && cuts[cuts.Length - 1] < UWClassicLayoutUw2.Panel.Left;

                for (int at = 1; at < cuts.Length; at++)
                    order &= cuts[at - 1] < cuts[at];
            }

            Check.Bool("classic wide uw2: bands and cuts ascend, every last cut left of the right block", order, true);
            Check.Str("classic wide uw2: the cuts a band (the ledge four, per user)",
                geo.Cuts[0].Length + "" + geo.Cuts[1].Length + geo.Cuts[2].Length + geo.Cuts[3].Length, "2242");
            Check.Str("classic wide: dragons, the weapon's row and the projection's centre row, first and second game",
                UWClassicWideGeometry.Uw1.HasDragons + " " + UWClassicWideGeometry.Uw1.WeaponRow + " " + UWClassicWideGeometry.Uw1.ProjectionCentreRow
                + " / " + geo.HasDragons + " " + geo.WeaponRow + " " + geo.ProjectionCentreRow,
                "True 131 " + UWClassicLayout.Frame.ProjectionCentreRow + " / False 144 81.5");

            // The second game's command bar and flask area, the rules its classic screen and Classic Wide share.
            int bar = UWClassicLayoutUw2.Commands.Left;
            int barTop = UWClassicLayoutUw2.Commands.Top;
            Check.Str("classic wide uw2: the command bar's icons (fight, use, talk, outside left, above)",
                UWClickAreasUw2.CommandIconAtUw2(bar + 1, barTop + 1) + " " + UWClickAreasUw2.CommandIconAtUw2(bar + 27, barTop + 1) + " "
                + UWClickAreasUw2.CommandIconAtUw2(bar + 1, barTop + 16) + " " + UWClickAreasUw2.CommandIconAtUw2(UWClassicLayoutUw2.Commands.AreaLeft - 1, barTop + 1)
                + " " + UWClickAreasUw2.CommandIconAtUw2(bar + 1, barTop - 2), "0 1 3 -1 -1");
            Check.Str("classic wide uw2: the flask area (chain above, chain below, vitality, mana, above the words)",
                UWClickAreasUw2.FlaskAtUw2(0x17, 11) + " " + UWClickAreasUw2.FlaskAtUw2(0x17, 5) + " " + UWClickAreasUw2.FlaskAtUw2(5, 10) + " "
                + UWClickAreasUw2.FlaskAtUw2(0x30, 10) + " " + UWClickAreasUw2.FlaskAtUw2(5, 0x1F), "Chain None Vitality Mana None");
            Check.Bool("classic wide uw2: the flask area's corners",
                UWClickAreasUw2.IsInFlasksUw2(UWClassicLayoutUw2.FlaskClicks.Left, UWClassicLayoutUw2.FlaskClicks.BottomY)
                && UWClickAreasUw2.IsInFlasksUw2(UWClassicLayoutUw2.FlaskClicks.Right, UWClassicLayoutUw2.FlaskClicks.TopY)
                && !UWClickAreasUw2.IsInFlasksUw2(UWClassicLayoutUw2.FlaskClicks.Left - 1, UWClassicLayoutUw2.FlaskClicks.BottomY), true);

            // THE SECOND GAME'S SLIDE: twenty frames, the old page out eight columns a frame, the new one in from the
            // right, the flip on the eleventh, the chain's pictures 0 to 3 on frames 1, 4, 13 and 16; a frame more ends it.
            UWPanelTurn slide = new UWPanelTurn { Slides = true };
            System.Text.StringBuilder offsets = new System.Text.StringBuilder();
            System.Text.StringBuilder chains = new System.Text.StringBuilder();
            int flipAt = -1;
            int frames = 0;

            slide.Begin(UWPanelTurn.SideEnum.Stats);

            for (int guard = 0; guard < 40; guard++)
            {
                UWPanelTurn.Frame step = slide.Advance();

                if (step.Finished)
                    break;

                frames++;
                offsets.Append(step.Offset).Append(' ');

                if (step.ChainFrame >= 0)
                    chains.Append(frames).Append(':').Append(step.ChainFrame).Append(' ');

                if (step.Flipped)
                    flipAt = frames;
            }

            Check.Str("classic wide uw2: the slide's frames, offsets, flip and chain pictures",
                frames + " | " + offsets.ToString().Trim() + " | flip " + flipAt + " | " + chains.ToString().Trim() + " | " + slide.Side + " " + slide.IsTurning,
                "20 | 8 16 24 32 40 48 56 64 72 80 72 64 56 48 40 32 24 16 8 0 | flip 11 | 1:0 4:1 13:2 16:3 | Stats False");
            Check.Int("classic wide: the first game's turn still eight steps", new UWPanelTurn().StepCount, UWPanelTurn.Steps);

            Check.Bool("classic wide uw2: the view's cuts at the hole's edges, the hole the camera's area",
                geo.Cuts[1][0] == geo.Hole.X && geo.Cuts[1][1] == geo.Hole.X + geo.Hole.Width
                && geo.CameraLeft == geo.Hole.X && geo.CameraRight == geo.Hole.X + geo.Hole.Width
                && geo.CameraTop == geo.Hole.Y && geo.CameraBottom == geo.Hole.Y + geo.Hole.Height, true);

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2", "no second game here: skipped");

                return;
            }

            UWTextures textures = new UWTextures(data, new UWPalettes(data), UWGame.Uw2);
            Check.Bool("classic wide uw2: the second game's textures give its geometry", ReferenceEquals(UWClassicWideGeometry.Of(textures), geo), true);

            const int Extra = 106;
            UWPicture main = UWMainFrame.Picture(textures);
            UWClassicWideBuilder.ClassicWideFrame wide = UWClassicWideBuilder.Build(textures, Extra);
            UWPicture picture = wide.Picture;
            int rightBlock = UWClassicLayoutUw2.Panel.Left - 9;
            int blockWrong = 0;
            int leftWrong = 0;
            int clearOutside = 0;
            int leftEdge = main.Width;

            foreach (int[] bandCuts in geo.Cuts)
                leftEdge = Math.Min(leftEdge, bandCuts[0]);

            for (int y = 0; y < main.Height; y++)
            {
                for (int x = rightBlock; x < main.Width; x++)
                    blockWrong += Same(picture.Get(x + Extra, y), main.Get(x, y)) ? 0 : 1;

                for (int x = 0; x < leftEdge; x++)
                    leftWrong += Same(picture.Get(x, y), main.Get(x, y)) ? 0 : 1;

                for (int x = 0; x < picture.Width; x++)
                {
                    bool inCamera = x >= geo.CameraLeft && x < geo.CameraRight + Extra && y >= geo.CameraTop && y < geo.CameraBottom;

                    clearOutside += !inCamera && picture.Get(x, y).A == 0 ? 1 : 0;
                }
            }

            Check.Str("classic wide uw2: the widened picture's size", picture.Width + "x" + picture.Height, (320 + Extra) + "x200");
            Check.Int("classic wide uw2: the right block (panel, flasks, command bar) moved whole", blockWrong, 0);
            Check.Int("classic wide uw2: the left edge kept (left of every band's first cut)", leftWrong, 0);
            Check.Int("classic wide uw2: nothing clear outside the camera's area", clearOutside, 0);

            // The hole's middle clear, its black ring (rows 15 and 144) opaque, the teeth over its first rows opaque.
            int middleX = geo.Hole.X + ((geo.Hole.Width + Extra) / 2);
            int teeth = 0;

            for (int x = UWClassicLayoutUw2.ViewOverlay.TeethX; x < UWClassicLayoutUw2.ViewOverlay.TeethX + 20; x++)
            {
                if (!geo.IsHolePixel(main.Get(x, geo.Hole.Y)))
                    teeth += picture.Get(x + (Extra / 2), geo.Hole.Y).A != 0 ? 1 : -1000;
            }

            Check.Bool("classic wide uw2: the hole's middle clear, its black ring opaque",
                picture.Get(middleX, geo.Hole.Y + (geo.Hole.Height / 2)).A == 0
                && picture.Get(middleX, geo.Hole.Y - 1).A != 0 && picture.Get(middleX, geo.Hole.Y + geo.Hole.Height).A != 0, true);
            Check.Bool("classic wide uw2: the gargoyle's teeth over the view opaque, moved with the middle", teeth > 0, true);

            // The ledge's grown marble (the columns put in at its four cuts) without the hollows' black top lines - below
            // the bevels' rows at the ends (black above them down to row 149); and each hollow where its share puts it.
            int blackGrown = 0;
            int[] ledgeCuts = geo.Cuts[2];

            for (int cut = 0; cut < ledgeCuts.Length; cut++)
            {
                int before = UWClassicWideGeometry.Share(Extra, cut, ledgeCuts.Length);
                int after = UWClassicWideGeometry.Share(Extra, cut + 1, ledgeCuts.Length);

                for (int y = UWClassicLayoutUw2.SpellHollow.Top; y < UWClassicLayoutUw2.Ledge.Top + UWClassicLayoutUw2.Ledge.Height; y++)
                {
                    for (int x = before; x < after; x++)
                        blackGrown += geo.IsHolePixel(picture.Get(ledgeCuts[cut] + x, y)) ? 1 : 0;
                }
            }

            Check.Int("classic wide uw2: the ledge's grown marble without black", blackGrown, 0);
            Check.Str("classic wide uw2: the spells' hollow, the compass recess and the rune hollow moved a quarter, half, three quarters",
                geo.ShiftX(UWClassicLayoutUw2.SpellHollow.Left, UWClassicLayoutUw2.SpellHollow.Top, Extra) + " "
                + geo.ShiftX(UWClassicLayoutUw2.CompassRecess.Left, UWClassicLayoutUw2.CompassRecess.Top, Extra) + " "
                + geo.ShiftX(UWClassicLayoutUw2.RuneHollow.Left, UWClassicLayoutUw2.RuneHollow.Top, Extra), "26 53 79");
            Check.Bool("classic wide uw2: the spells' hollow moved whole in the picture",
                Same(picture.Get(UWClassicLayoutUw2.SpellHollow.Left + 26 + 5, UWClassicLayoutUw2.SpellHollow.Top + 5),
                    main.Get(UWClassicLayoutUw2.SpellHollow.Left + 5, UWClassicLayoutUw2.SpellHollow.Top + 5)), true);
            Check.Bool("classic wide uw2: the same picture every time", Crc32(picture) == Crc32(UWClassicWideBuilder.Build(textures, Extra).Picture), true);
            Check.Str("classic wide uw2: unwidened, the frame's size and the hole the camera's area",
                UWClassicWideBuilder.Build(textures, 0).Picture.Width + " " + wide.Hole.X + "/" + wide.Hole.Y + " " + wide.Hole.Width + "x" + wide.Hole.Height,
                "320 16/16 " + (208 + Extra) + "x128");
        }

        /// <summary>
        /// THE SECOND GAME'S CONVERSATION PIECES (UW2 plan stage U7 step 3a): the sizes; the top's portrait boxes black
        /// inside (not cleared through the edge), its corner clear; the parchment's paper opaque, the black round it
        /// clear, lower and taller ones keeping both rims; the answers' scroll at any width with both knobs opaque; the
        /// same pictures every time.
        /// </summary>
        private static void CheckUw2ConversationPieces(CheckContext context)
        {
            Check.Group("The second game's conversation pieces (UW2 plan stage U7 step 3a)");

            // THE LOOK PER GAME: the first game's places as the constants the conversation kept before; the
            // second game's inside its pieces.
            UWConversationLook one = UWConversationLook.Of(null);
            Check.Str("conversation look: the first game's places as before (block, parchment, answers, history, names, portraits, first slots)",
                one.Width + "x" + one.HeaderRows + " " + one.ParchmentX + "/" + one.ParchmentTop + "/" + one.ParchmentRows + " "
                + one.AnswersX + "/" + one.AnswersTop + "/" + one.AnswersRows + "/" + one.AnswerTextTop + "/" + one.AnswerBottom + " "
                + one.TextX + "/" + one.TextTop + "/" + one.TextWidth + "/" + one.TextRows + " "
                + one.NameX[0] + "," + one.NameX[1] + "/" + one.NameWidth + " " + one.PortraitX[0] + "," + one.PortraitX[1] + "/" + one.PortraitTop + " "
                + one.Slots.Length + ":" + one.Slots[0].X + "/" + one.Slots[0].Y + "," + one.Slots[4].X + "/" + one.Slots[4].Y + " " + one.SlotSize,
                "190x47 -1/47/89 -1/134/52/141/8 16/53/159/78 5,101/88 2,154/11 8:48/11,105/11 16");

            UWConversationLook two = UWConversationLook.Uw2;
            bool inside = two.TextX >= two.ParchmentX && two.TextX + two.TextWidth <= two.ParchmentX + two.Width
                && two.TextTop >= two.ParchmentTop && two.TextTop + two.TextRows <= two.ParchmentTop + two.ParchmentRows
                && two.AnswerTextX + two.AnswerTextWidth <= two.Width && two.AnswersTop == two.ParchmentTop + two.ParchmentRows;

            foreach ((int X, int Y) slot in two.Slots)
                inside &= slot.X >= 0 && slot.X + two.SlotSize <= two.Width && slot.Y + two.SlotSize <= two.HeaderRows;

            Check.Bool("conversation look: the second game's texts, answers and slots inside their pieces", inside, true);
            Check.Str("conversation look: the second game's slots (first, second, third of each side), names and portraits",
                two.Slots.Length + ": " + two.Slots[0].X + "/" + two.Slots[0].Y + " " + two.Slots[1].X + "/" + two.Slots[1].Y + " "
                + two.Slots[2].X + "/" + two.Slots[2].Y + " " + two.Slots[6].X + "/" + two.Slots[6].Y + " | "
                + two.NameX[0] + "/" + two.NameTop[0] + " " + two.NameX[1] + "/" + two.NameTop[1] + " " + two.NameRight[1] + " | "
                + two.PortraitX[0] + "," + two.PortraitX[1] + "/" + two.PortraitTop,
                "12: 75/13 94/13 75/31 124/13 | 71/69 72/1 True | 2,168/3");

            // The block in Classic Wide (variant b): the parchment lower so the block fits the frame's 200 rows, the
            // history shorter by as much, the answers right under it at the block's height; nothing else changed.
            UWConversationLook wideLook = UWConversationLook.Uw2Wide;
            Check.Str("conversation look: the second game's Classic Wide block (parchment, history, answers, height, width)",
                wideLook.ParchmentTop + "+" + wideLook.ParchmentRows + " text " + wideLook.TextTop + "+" + wideLook.TextRows + " answers " + wideLook.AnswersTop
                + "+" + wideLook.AnswersRows + " text " + wideLook.AnswerTextTop + " | " + (wideLook.AnswersTop + wideLook.AnswersRows) + " rows, " + wideLook.Width + " wide | "
                + (wideLook.Slots.Length == two.Slots.Length && wideLook.AnswerTextWidth == two.AnswerTextWidth),
                "77+70 text 81+63 answers 147+52 text 150 | 199 rows, 234 wide | True");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2", "no second game here: skipped");

                return;
            }

            UWTextures textures = new UWTextures(data, new UWPalettes(data), UWGame.Uw2);
            UWPicture header = UWConversationArtBuilder.BuildHeaderUw2(textures);
            UWPicture parchment = UWConversationArtBuilder.BuildParchmentUw2(textures, UWClassicLayoutUw2.Conversation.Parchment.Height);
            UWPicture low = UWConversationArtBuilder.BuildParchmentUw2(textures, 52);
            UWPicture answers = UWConversationArtBuilder.BuildAnswersUw2(textures, header.Width);
            UWPicture wide = UWConversationArtBuilder.BuildAnswersUw2(textures, 400);

            Check.Str("uw2 conversation: the pieces' sizes (top, parchment, lower, answers narrow and wide)",
                header.Width + "x" + header.Height + " " + parchment.Width + "x" + parchment.Height + " " + low.Height + " "
                + answers.Width + "x" + answers.Height + " " + wide.Width, "234x77 206x85 52 234x33 400");

            // The portraits' boxes: black inside, opaque; the portraits are drawn there.
            int npc = UWClassicLayoutUw2.Conversation.NpcPortraitLeft;
            int player = UWClassicLayoutUw2.Conversation.PlayerPortraitLeft;
            int boxRow = 30;
            int clearInHeader = 0;

            for (int y = 0; y < header.Height; y++)
                for (int x = 0; x < header.Width; x++)
                    clearInHeader += header.Get(x, y).A == 0 ? 1 : 0;

            Check.Int("uw2 conversation: the top a closed rectangle, nothing clear (the black between the grids too)", clearInHeader, 0);
            Check.Bool("uw2 conversation: both portrait boxes black and opaque inside",
                header.Get(npc + 20, boxRow).A != 0 && header.Get(npc + 20, boxRow).R + header.Get(npc + 20, boxRow).G < 16
                && header.Get(player + 20, boxRow).A != 0 && header.Get(player + 20, boxRow).R + header.Get(player + 20, boxRow).G < 16, true);

            UWColor32 paper = parchment.Get(parchment.Width / 2, parchment.Height / 2);
            Check.Bool("uw2 conversation: the parchment's paper opaque, its top-left corner and top row's black clear",
                paper.A != 0 && paper.R > paper.B && parchment.Get(0, 0).A == 0, true);

            int rimWrong = 0;

            for (int y = 0; y < UWClassicLayoutUw2.Conversation.ParchmentRim; y++)
            {
                for (int x = 0; x < low.Width; x++)
                {
                    rimWrong += Same(low.Get(x, y), parchment.Get(x, y)) ? 0 : 1;
                    rimWrong += Same(low.Get(x, low.Height - 1 - y), parchment.Get(x, parchment.Height - 1 - y)) ? 0 : 1;
                }
            }

            Check.Int("uw2 conversation: a lower parchment keeps both rims", rimWrong, 0);

            int knobsWrong = 0;

            foreach (UWPicture scroll in new[] { answers, wide })
            {
                for (int y = 0; y < scroll.Height; y++)
                {
                    for (int x = 0; x < UWClassicLayoutUw2.Conversation.AnswersNarrowFrom; x++)
                    {
                        UWPicture full = UWConversationArtBuilder.BuildAnswersUw2(textures, UWClassicLayoutUw2.Conversation.AnswersScroll.Width);

                        knobsWrong += Same(scroll.Get(x, y), full.Get(x, y)) ? 0 : 1;
                        knobsWrong += Same(scroll.Get(scroll.Width - 1 - x, y), full.Get(full.Width - 1 - x, y)) ? 0 : 1;
                    }
                }
            }

            Check.Int("uw2 conversation: the answers' scroll keeps both ends at any width", knobsWrong, 0);
            Check.Bool("uw2 conversation: the same pieces every time",
                Crc32(header) == Crc32(UWConversationArtBuilder.BuildHeaderUw2(textures))
                && Crc32(parchment) == Crc32(UWConversationArtBuilder.BuildParchmentUw2(textures, UWClassicLayoutUw2.Conversation.Parchment.Height)), true);
        }

        private static bool SameCuts(int[][] rows, int[,] table)
        {
            if (rows.Length != table.GetLength(0))
                return false;

            for (int row = 0; row < rows.Length; row++)
            {
                if (rows[row].Length != table.GetLength(1))
                    return false;

                for (int at = 0; at < rows[row].Length; at++)
                {
                    if (rows[row][at] != table[row, at])
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// THE SECOND GAME'S COMPASS AND HOLLOW from its files (UW2 plan stage U6 step 1): the box of its faces and needles,
        /// where it lies on the recess and the gem on it, the disc's and the hollow's sizes; each step's compass the box's
        /// size, the freed one with fewer pixels than the whole one.
        /// </summary>
        private static void CheckUw2CompassPieces(CheckContext context)
        {
            Check.Group("The second game's compass, gem and hollow (UW2 plan stage U6 step 1)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2", "no second game here: skipped");

                return;
            }

            UWTextures textures = new UWTextures(data, new UWPalettes(data), UWGame.Uw2);
            UWRectInt box = UWCompassDiscBuilder.Uw2CompassBox(textures);

            UWCompassGeometry.Uw2.CrossOnDisc(textures, out int crossX, out int crossY);
            UWCompassGeometry.Uw2.GemOnCross(textures, out int gemX, out int gemY);

            Check.Str("uw2: the faces' and needles' box (a needle a column left of the face)",
                box.X + "," + box.Y + " " + box.Width + "x" + box.Height, "93,148 53x16");
            Check.Str("uw2: the compass on the disc and the gem on the compass", crossX + "," + crossY + " " + gemX + "," + gemY, "10,4 20,3");

            UWPicture disc = UWCompassDiscBuilder.Build(textures, true);
            UWPicture hollow = UWFrameCutBuilder.BuildRuneHollow(textures, false);

            UWFrameCutBuilder.RuneHollowRunes(textures, out int runeX, out int runeY, out int pitch);
            Check.Str("uw2: the disc with its outline's room, the hollow, its runes",
                disc.Width + "x" + disc.Height + " " + hollow.Width + "x" + hollow.Height + " " + runeX + "," + runeY + "+" + pitch,
                "74x23 50x18 5,1+14");

            int wrong = 0;

            for (int step = 0; step < 16; step++)
            {
                UWPicture whole = UWCompassDiscBuilder.ComposeUw2Compass(textures, step, false);
                UWPicture freed = UWCompassDiscBuilder.ComposeUw2Compass(textures, step, true);

                if (whole == null || freed == null || whole.Width != box.Width || whole.Height != box.Height
                    || OpaqueCount(freed) == 0 || OpaqueCount(freed) >= OpaqueCount(whole))
                    wrong++;
            }

            Check.Int("uw2: every step's compass the box's size, the freed one less than the whole", wrong, 0);

            // THE LEDGE AS THE STONE SHELF (stage U6 step 2a): the ledge's rows, its two ends as they are, the same shelf
            // every time, a wider one the narrower one and more on the right - but for the right end and the two columns grown
            // against it (their surroundings take the end in).
            UWPicture main = UWMainFrame.Picture(textures);
            UWPicture ledge = main.Crop(UWClassicLayoutUw2.Ledge.Place);
            UWPicture narrow = UWStoneShelfBuilder.Build(textures, 1);
            UWPicture shelf = UWStoneShelfBuilder.Build(textures, 140);
            UWPicture wider = UWStoneShelfBuilder.Build(textures, 200);
            int endsWrong = 0;
            int growsWrong = 0;

            for (int y = 0; y < ledge.Height; y++)
            {
                for (int x = 0; x < UWClassicLayoutUw2.Ledge.LeftCap; x++)
                    endsWrong += Same(shelf.Get(x, y), UWPixelOps.Opaque(ledge.Get(x, y))) ? 0 : 1;

                for (int x = 0; x < UWClassicLayoutUw2.Ledge.RightCap; x++)
                    endsWrong += Same(shelf.Get(shelf.Width - 1 - x, y), UWPixelOps.Opaque(ledge.Get(ledge.Width - 1 - x, y))) ? 0 : 1;

                for (int x = 0; x < shelf.Width - UWClassicLayoutUw2.Ledge.RightCap - 2; x++)
                    growsWrong += Same(shelf.Get(x, y), wider.Get(x, y)) ? 0 : 1;
            }

            Check.Str("uw2 ledge: the shelf's sizes (the narrowest its ends and four columns)",
                narrow.Width + "x" + narrow.Height + " " + shelf.Width + "x" + shelf.Height, UWStoneShelfBuilder.Uw2MinWidth + "x21 140x21");
            Check.Int("uw2 ledge: both ends as the ledge has them", endsWrong, 0);
            Check.Int("uw2 ledge: a wider shelf grows on the right", growsWrong, 0);
            Check.Bool("uw2 ledge: the same shelf every time", Crc32(shelf) == Crc32(UWStoneShelfBuilder.Build(textures, 140)), true);

            // THE SCROLL (stage U6 step 2b): knob to knob, the first game's rows; the paper in its colour from column 8, the
            // ground between the knobs clear, the knobs opaque; taller, wider and narrower by the first game's rules.
            UWPicture scroll = UWScrollPaperBuilder.Build(textures, null, 0, 0, 0);
            UWPicture taller = UWScrollPaperBuilder.Build(textures, null, 12, 2, 0);
            UWPicture wideScroll = UWScrollPaperBuilder.Build(textures, null, 0, 0, 64);
            UWPicture narrowScroll = UWScrollPaperBuilder.Build(textures, null, 0, 0, -96);
            UWColor32 paper = UWPixelOps.Opaque(new UWPalettes(data).GetPalette(0).GetUWColor(UWClassicLayoutUw2.MessageLog.PaperColour));
            Check.Str("uw2 scroll: its sizes, taller, wider, narrower",
                scroll.Width + "x" + scroll.Height + " " + taller.Width + "x" + taller.Height + " " + wideScroll.Width + " " + narrowScroll.Width,
                "224x33 224x45 288 128");
            Check.Bool("uw2 scroll: the paper in its colour from column 8 and row 2, the ground clear, the knob opaque",
                Same(scroll.Get(UWScrollPaperBuilder.Uw2PaperLeft + 10, 12), paper)
                && scroll.Get(2, 13).A == 0 && scroll.Get(1, 4).A != 0, true);
            // THE BACKS (stage U6 step 2d): six shades each from the second game's own frame, the leather and the bronze warm,
            // the marble bluish, the stone grey; the patterns its walls 209, 62, 88.
            string ramps = string.Empty;

            foreach (UWBackdropArt.ColourEnum colour in new[] { UWBackdropArt.ColourEnum.Leather, UWBackdropArt.ColourEnum.Marble,
                UWBackdropArt.ColourEnum.Stone, UWBackdropArt.ColourEnum.Bronze })
            {
                List<UWColor32> ramp = UWBackdropArt.Ramp(textures, colour);
                UWColor32 light = ramp.Count > 0 ? ramp[ramp.Count - 1] : default;
                string kind = light.R > light.B + 30 ? "warm" : light.B > light.R ? "blue" : "grey";

                ramps += colour + " " + ramp.Count + " " + kind + ";";
            }

            Check.Str("uw2 backs: the ramps from its own frame", ramps, "Leather 6 warm;Marble 6 blue;Stone 6 grey;Bronze 6 warm;");
            Check.Str("uw2 backs: the patterns' walls", string.Join(",", UWClassicLayoutUw2.BackSources.PatternWalls), "-1,209,62,88");
            Check.Str("uw2 scroll: the log's colours its own (font_color 0x76, spec_col)",
                string.Join(",", UWMessageLogModel.ColourIndicesOf(UWGame.Uw2)) + " " + string.Join(",", UWMessageLogModel.ColourIndicesOf(UWGame.Uw1)),
                "118,104,1,2,33,80,72 46,38,241,96,180,196,212");
        }

        private static int OpaqueCount(UWPicture picture)
        {
            int count = 0;

            foreach (UWColor32 pixel in picture.Pixels)
                count += pixel.A != 0 ? 1 : 0;

            return count;
        }

        // ------------------------------------------------- The builders

        private static void CheckArtLeather()
        {
            UWPicture source = ArtPattern(83, 41, 2);
            uint before = Crc32(source);
            UWPicture leather = UWLeatherBuilder.Compose(source, 100, 60, 1);
            UWPicture small = UWLeatherBuilder.Compose(source, 1, 1, 0);
            UWPicture tab = UWLeatherBuilder.ComposeTab(source, 20, 12);
            UWPicture closed = UWLeatherBuilder.ComposeHeadingStrip(source, null, 200, 60);
            UWPicture strip = UWLeatherBuilder.ComposeHeadingStrip(source, ArtPattern(24, 18, 3), 200, 60);

            Check.Str("leather: sizes (any size; at least the frame and a pixel; the tab; the strip)",
                ArtSize(leather) + " " + ArtSize(small) + " " + ArtSize(tab) + " " + ArtSize(strip),
                "100x60 8x8 20x12 200x" + UWLeatherBuilder.StripHeight);
            Check.Bool("leather: opaque, its frame the source's corners", ArtVisible(leather) == 100 * 60
                && UWPixelRules.Same(leather.Get(0, 0), source.Get(0, 0)) && UWPixelRules.Same(leather.Get(99, 59), source.Get(82, 40)), true);
            Check.Bool("leather: the inside only the source's shades (UWLeatherBuilder.CloudColours)",
                ArtOnlyShades(leather, UWLeatherBuilder.CloudColours(source)), true);
            Check.Bool("leather: the same bytes twice, the source untouched",
                Crc32(leather) == Crc32(UWLeatherBuilder.Compose(source, 100, 60, 1)) && Crc32(source) == before, true);

            int differs = 0;

            for (int at = 0; at < strip.Pixels.Length; at++)
                differs += UWPixelRules.Same(strip.Pixels[at], closed.Pixels[at]) ? 0 : 1;

            Check.Bool("leather: the gargoyle's head only on the strip's inside, at most its mask's pixels",
                differs > 0 && differs <= 24 * 18 && ArtStripFrameKept(strip, closed), true);
        }

        private static bool ArtOnlyShades(UWPicture leather, List<UWColor32> shades)
        {
            for (int y = UWLeatherBuilder.LeatherTop; y < leather.Height - UWLeatherBuilder.LeatherBottom; y++)
            {
                for (int x = UWLeatherBuilder.LeatherLeft; x < leather.Width - UWLeatherBuilder.LeatherRight; x++)
                {
                    UWColor32 colour = leather.Get(x, y);

                    if (!shades.Exists(shade => UWPixelRules.Same(shade, colour)))
                        return false;
                }
            }

            return true;
        }

        private static bool ArtStripFrameKept(UWPicture strip, UWPicture closed)
        {
            for (int y = 0; y < strip.Height; y++)
            {
                for (int x = 0; x < strip.Width; x++)
                {
                    bool inside = x >= UWLeatherBuilder.LeatherLeft && y >= UWLeatherBuilder.LeatherTop
                        && x < strip.Width - UWLeatherBuilder.LeatherRight && y < strip.Height - UWLeatherBuilder.LeatherBottom;

                    if (!inside && !UWPixelRules.Same(strip.Get(x, y), closed.Get(x, y)))
                        return false;
                }
            }

            return true;
        }

        private static void CheckArtSlotAndPage(UWPicture main)
        {
            UWPicture circle = UWSlotBuilder.ComposeCircle(main);
            UWPicture ring = UWSlotBuilder.ComposeRing(main);
            List<UWColor32> carve = new List<UWColor32> { new UWColor32(10, 20, 30, 255), new UWColor32(200, 210, 220, 255) };
            UWPicture carved = UWSlotBuilder.ComposeRing(main, carve);
            int middle = UWSlotBuilder.SlotSize / 2;
            bool carvedInShades = true;

            foreach (UWColor32 colour in carved.Pixels)
                carvedInShades &= colour.A == 0 || UWPixelRules.Same(colour, UWHudTuning.Slot.Hollow) || carve.Exists(shade => UWPixelRules.Same(shade, colour));

            Check.Bool("slot: the circle cut round (corners transparent, the middle the frame's)", ArtSize(circle) == "17x17"
                && circle.Get(0, 0).A == 0 && UWPixelRules.Same(circle.Get(middle, middle),
                    main.Get(UWMainFrame.SlotCircle.X + middle, UWMainFrame.SlotCircle.Y + middle)), true);
            Check.Bool("slot: the ring's middle is the hollow, carved only in the back's shades",
                UWPixelRules.Same(ring.Get(middle, middle), UWHudTuning.Slot.Hollow) && ring.Get(0, 0).A == 0 && carvedInShades, true);

            UWPicture page = UWPaperdollBuilder.ComposePage(main);
            UWPicture marks = UWPaperdollBuilder.ComposeMarks(main, carve);
            bool columns = true;

            for (int column = 0; column < UWPaperdollBuilder.PaperdollPageWidth; column++)
            {
                int mainColumn = UWPaperdollBuilder.PageColumnToMain(column);

                columns &= mainColumn >= UWPaperdollBuilder.PaperdollPage.X && mainColumn < UWPaperdollBuilder.PaperdollPage.X + UWPaperdollBuilder.PaperdollPage.Width
                    && UWPixelRules.Same(page.Get(column, 5), main.Get(mainColumn, UWPaperdollBuilder.PaperdollPage.Y + 5));
            }

            Check.Bool("paperdoll page: widened to 86, every column a column of the page", ArtSize(page) == UWPaperdollBuilder.PaperdollPageWidth
                + "x" + UWPaperdollBuilder.PaperdollPage.Height && columns, true);
            Check.Bool("paperdoll marks: the page's size, keyed, the hollows in the large circles", ArtSize(marks) == ArtSize(page)
                && UWPixelRules.Same(marks.Get((int)UWMainFrame.PageCircles[0, 0] + UWPaperdollBuilder.PaperdollShift, (int)UWMainFrame.PageCircles[0, 1]),
                    UWHudTuning.Slot.Hollow), true);
        }

        private static void CheckArtPageFreer(UWPicture main)
        {
            // A square in a black ring painted on a piece of the page: the page around it goes, the
            // ring and the square stay.
            int x0 = UWPaperdollBuilder.PaperdollBodyX;
            int y0 = UWPaperdollBuilder.PaperdollBodyY;
            UWPicture body = main.Crop(new UWRectInt(x0, y0, 30, 30));

            UWPixelOps.Fill(body, new UWRectInt(8, 8, 14, 14), UWPixelOps.Black);
            UWPixelOps.Fill(body, new UWRectInt(9, 9, 12, 12), new UWColor32(200, 60, 60, 255));

            UWPicture freed = UWPageFreer.Free(main, body, x0, y0);

            Check.Bool("page freer: the page goes, the outlined square stays", ArtVisible(freed) == 14 * 14 && freed.Get(0, 0).A == 0
                && UWPixelRules.Same(freed.Get(15, 15), new UWColor32(200, 60, 60, 255)) && UWPixelRules.Same(freed.Get(8, 8), UWPixelOps.Black), true);

            UWPicture figure = UWPaperdollBuilder.ComposeFigure(main, body, 0, null, 0, 0, new List<UWPicture>(), new List<(int X, int Y)>(),
                out int figureX, out int figureY);

            Check.Bool("paperdoll figure: without a silhouette the body freed by its colours, at the body's place",
                ArtVisible(figure) == 14 * 14 && figureX == x0 && figureY == y0, true);
        }

        private static void CheckArtShelves(UWPicture main)
        {
            UWPicture shelf = UWShelfBuilder.Compose(main, out UWShelfBuilder.ShelfLayout layout, false);
            UWPicture apart = UWShelfBuilder.Compose(main, out UWShelfBuilder.ShelfLayout apartLayout, true);

            Check.Bool("shelf: its layout its size; the gem on it, or apart (no gem place)", ArtSize(shelf) == layout.Width + "x" + layout.Height
                && layout.Height == UWMainFrame.ShelfBottom - UWMainFrame.ShelfTop && layout.GemX >= 0 && apartLayout.GemX == -1
                && ArtSize(apart) == apartLayout.Width + "x" + apartLayout.Height && ArtAlphaKeyed(shelf), true);

            // A picture with a backdrop border: the keep mask is its inside.
            UWPicture flask = ArtPattern(10, 12, 4);

            for (int at = 0; at < flask.Pixels.Length; at++)
            {
                if (at % 10 == 0 || at % 10 == 9 || at < 10 || at >= 110)
                    flask.Pixels[at] = UWPixelOps.Transparent;
            }

            bool[] keep = UWShelfBuilder.ComposeKeepMask(new[] { flask });
            int kept = 0;

            foreach (bool bit in keep)
                kept += bit ? 1 : 0;

            Check.Bool("shelf masks: the keep mask is what the border's backdrop does not reach", kept == 8 * 10 && !keep[0] && keep[11], true);

            UWPicture stand = UWFrameCutBuilder.ComposeGemStand(main, out int gemX, out int gemY);
            bool standMatches = ArtSize(stand) == UWHudMasks.GemStand.Width + "x" + UWHudMasks.GemStand.Height;

            for (int y = 0; standMatches && y < stand.Height; y++)
            {
                for (int x = 0; x < stand.Width; x++)
                    standMatches &= stand.Get(x, y).A == (UWHudMasks.GemStand.Is(x, y, 'X') ? 255 : 0);
            }

            Check.Bool("gem stand: opaque exactly on its mask, the gem inside", standMatches && gemX >= 0 && gemY >= 0 && gemX < stand.Width, true);

            UWPicture hollow = UWFrameCutBuilder.ComposeRuneHollow(main, false);
            UWPicture framed = UWFrameCutBuilder.ComposeRuneHollow(main, true);

            Check.Bool("rune hollow: opaque; the outline a black pixel all round", ArtVisible(hollow) == hollow.Pixels.Length
                && framed.Width == hollow.Width + 2 && framed.Height == hollow.Height + 2 && ArtOnlyBlackAdded(hollow, framed, 1, 1)
                && UWPixelRules.Same(framed.Get(0, 0), UWPixelOps.Black), true);

            UWPicture narrow = UWStoneShelfBuilder.Compose(main, 1);
            UWPicture stone = UWStoneShelfBuilder.Compose(main, 100);
            UWPicture wider = UWStoneShelfBuilder.Compose(main, 150);
            bool grows = true;

            for (int y = 0; y < stone.Height; y++)
            {
                for (int x = 0; x < 40; x++)
                    grows &= UWPixelRules.Same(stone.Get(x, y), wider.Get(x, y));
            }

            Check.Bool("stone shelf: at least its narrowest, the ledge's rows, opaque, the same twice",
                ArtSize(narrow) == UWStoneShelfBuilder.StoneShelfMinWidth + "x" + UWMainFrame.StoneLedge.Height
                && ArtSize(stone) == "100x" + UWMainFrame.StoneLedge.Height && ArtVisible(stone) == stone.Pixels.Length
                && Crc32(stone) == Crc32(UWStoneShelfBuilder.Compose(main, 100)), true);
            Check.Bool("stone shelf: a wider shelf only grows on the right (its first 40 columns the same)", grows, true);
        }

        private static void CheckArtClassicWide(UWPicture main)
        {
            List<string> problems = new List<string>();

            foreach (int extra in new[] { 0, 33, 120 })
            {
                UWClassicWideBuilder.ClassicWideFrame frame = UWClassicWideBuilder.Compose(main, null, extra);
                UWPicture wide = frame.Picture;
                int holeWidth = UWClassicLayout.ClassicWide.Hole.Width + extra;
                int clear = wide.Pixels.Length - ArtVisible(wide);

                if (ArtSize(wide) != (UWClassicLayout.Screen.Width + extra) + "x" + UWClassicLayout.Screen.Height || !ArtAlphaKeyed(wide))
                    problems.Add(extra + ": size or alpha");

                if (clear != holeWidth * UWClassicLayout.ClassicWide.Hole.Height || frame.Hole.Width != holeWidth
                    || wide.Get(frame.Hole.X, frame.Hole.Y).A != 0 || wide.Get(frame.Hole.X + holeWidth - 1, frame.Hole.Y + frame.Hole.Height - 1).A != 0)
                    problems.Add(extra + ": the hole");

                // Every original pixel where ClassicWideShiftX puts it (rows of each band, outside the hole).
                foreach ((int x, int y) in new[] { (10, 5), (150, 5), (300, 5), (20, 60), (310, 100), (60, 150), (150, 150), (290, 150), (50, 190), (200, 190) })
                {
                    UWColor32 was = main.Get(x, y);
                    UWColor32 now = wide.Get(x + UWClassicWideBuilder.ClassicWideShiftX(x, y, extra), y);

                    if (!UWPixelRules.SameRgb(was, now))
                        problems.Add(extra + ": pixel " + x + "," + y);
                }

                if (Crc32(wide) != Crc32(UWClassicWideBuilder.Compose(main, null, extra).Picture))
                    problems.Add(extra + ": not the same twice");
            }

            Check.Str("classic wide: size, keyed alpha, the hole exactly the view's widened, every pixel shifted, the same twice",
                string.Join("; ", problems), string.Empty);
        }

        private static void CheckArtConversation(UWPicture main)
        {
            UWPicture conv = ArtPattern(UWClassicLayout.Screen.Width, UWClassicLayout.Screen.Height, 5);
            uint before = Crc32(conv);
            UWPicture header = UWConversationArtBuilder.ComposeHeader(conv);
            UWPicture parchment = UWConversationArtBuilder.ComposeParchment(conv, null, 89);
            UWPicture answers = UWConversationArtBuilder.ComposeParchment(conv, main, 40, true);
            UWPicture low = UWConversationArtBuilder.ComposeParchment(conv, null, 3);

            Check.Bool("conversation: sizes (the header, the parchment at its rows, at least its rims), keyed alpha, CONV.BYT untouched",
                ArtSize(header) == UWConversationArtBuilder.ConversationHeader.Width + "x" + UWConversationArtBuilder.ConversationHeader.Height
                && ArtSize(parchment) == UWConversationArtBuilder.ConversationParchment.Width + "x89" && answers.Height == 40
                && low.Height == 29 && ArtAlphaKeyed(header) && ArtAlphaKeyed(parchment) && ArtAlphaKeyed(answers)
                && Crc32(conv) == before, true);

            UWPicture off = UWConversationArtBuilder.PadAndOutline(parchment, false);
            UWPicture on = UWConversationArtBuilder.PadAndOutline(parchment, true);

            Check.Bool("conversation: PadAndOutline a pixel larger; off takes away only, on adds only black",
                on.Width == parchment.Width + 2 && off.Height == parchment.Height + 2 && ArtVisible(off) <= ArtVisible(parchment)
                && ArtOnlyBlackAdded(parchment, on, 1, 1), true);
        }

        private static void CheckArtCompass(UWPicture main)
        {
            UWPicture disc = UWCompassDiscBuilder.Compose(main, null, false);
            UWPicture outlined = UWCompassDiscBuilder.Compose(main, null, true);
            UWMaskText mask = UWHudMasks.CompassDisc;
            int left = UWMainFrame.CompassMaskX - UWCompassDiscBuilder.CompassDiscX;
            bool maskMatches = ArtSize(disc) == (mask.Width + 2) + "x" + (mask.Height + 1);

            for (int y = 0; maskMatches && y < mask.Height; y++)
            {
                for (int x = 0; x < mask.Width; x++)
                    maskMatches &= disc.Get(left + x, y).A == (mask.Is(x, y, '.') ? 0 : 255);
            }

            Check.Bool("compass disc: opaque exactly on its mask, a pixel of room; the outline only black, the same twice",
                maskMatches && ArtOnlyBlackAdded(disc, outlined, 0, 0) && ArtVisible(outlined) > ArtVisible(disc)
                && Crc32(disc) == Crc32(UWCompassDiscBuilder.Compose(main, null, false)), true);

            bool arrows = true;

            for (int y = 0; y < disc.Height; y++)
            {
                for (int x = 0; x < disc.Width; x++)
                {
                    int arrow = UWCompassDiscBuilder.CompassDiscArrowAt(x, y);

                    arrows &= arrow >= -1 && arrow < UWClickRules.EasyArrows.Length;
                }
            }

            Check.Bool("compass disc: the arrows' map only knows the original's arrows", arrows, true);

            // A warm square in a pure black frame and a smaller warm blob apart, on grey stone.
            UWColor32[] pixels = new UWColor32[12 * 8];
            UWColor32 warm = new UWColor32(200, 150, 60, 255);

            for (int at = 0; at < pixels.Length; at++)
                pixels[at] = new UWColor32(90, 90, 100, 255);

            for (int y = 1; y <= 5; y++)
            {
                for (int x = 1; x <= 5; x++)
                    pixels[(y * 12) + x] = x == 1 || y == 1 || x == 5 || y == 5 ? new UWColor32(0, 0, 0, 255) : warm;
            }

            pixels[(2 * 12) + 9] = warm;
            pixels[(2 * 12) + 10] = warm;

            bool[] crossMask = UWCompassDiscBuilder.CompassCrossMask(pixels, 12, 8);
            int cross = 0;

            foreach (bool bit in crossMask)
                cross += bit ? 1 : 0;

            Check.Bool("compass cross: the largest warm piece and the pure black around it, not the stone nor the smaller piece",
                cross == 25 && crossMask[(3 * 12) + 3] && crossMask[(1 * 12) + 1] && !crossMask[(2 * 12) + 9] && !crossMask[0], true);
            Check.Bool("compass tips: red and pure black kept, stone not", UWCompassDiscBuilder.CompassTipKeeps(new UWColor32(220, 40, 40, 255))
                && UWCompassDiscBuilder.CompassTipKeeps(new UWColor32(0, 0, 0, 255)) && !UWCompassDiscBuilder.CompassTipKeeps(new UWColor32(90, 90, 100, 255)), true);
        }

        private static void CheckArtScrollPaper(UWPicture main)
        {
            // An edge strip 4 x 29 with one transparent pixel; the frame's dark ground at one place.
            UWPicture edge = ArtPattern(4, 29, 6);
            UWPicture frame = UWPixelOps.Copy(main);
            int top = UWScrollPaperBuilder.PaperTop - UWScrollPaperBuilder.SourceTop;

            edge.Set(1, 0, UWPixelOps.Transparent);
            frame.Set(200, UWScrollPaperBuilder.SourceTop, new UWColor32(0, 0, 4, 255));

            uint edgeCrc = Crc32(edge);
            UWPicture plain = UWScrollPaperBuilder.Compose(frame, null, null, 0);
            UWPicture edged = UWScrollPaperBuilder.Compose(frame, edge, edge, 0);
            UWPicture taller = UWScrollPaperBuilder.Compose(frame, edge, edge, 14);
            UWPicture lower = UWScrollPaperBuilder.Compose(frame, null, null, -7);
            bool paper = true;

            for (int y = top; y < top + 30; y++)
            {
                for (int x = UWScrollPaperBuilder.PaperLeft; x < UWScrollPaperBuilder.PaperLeft + UWScrollPaperBuilder.PaperWidth; x++)
                    paper &= UWPixelRules.Same(plain.Get(x, y), UWScrollPaperBuilder.Paper);
            }

            Check.Bool("scroll paper: the frame's rows, the paper filled, the ground alone transparent, the same twice",
                ArtSize(plain) == UWClassicLayout.Screen.Width + "x" + UWScrollPaperBuilder.SourceRows && paper
                && ArtVisible(plain) == plain.Pixels.Length - 1 && plain.Get(200, 0).A == 0
                && UWPixelRules.Same(plain.Get(20, 0), frame.Get(20, UWScrollPaperBuilder.SourceTop))
                && Crc32(plain) == Crc32(UWScrollPaperBuilder.Compose(frame, null, null, 0)), true);

            // Taller or lower by rows: the bottom rows are the frame's bottom rows, the edges grow with
            // the paper; an edge's transparent pixel leaves what lies under it.
            bool bottom = true;

            for (int x = 0; x < plain.Width; x++)
            {
                bottom &= UWPixelRules.Same(taller.Get(x, taller.Height - 1), edged.Get(x, edged.Height - 1))
                    && UWPixelRules.Same(lower.Get(x, lower.Height - 1), plain.Get(x, plain.Height - 1));
            }

            Check.Bool("scroll paper: taller and lower by rows, the bottom kept; the edges laid on, their gaps what lay under them; the edge untouched",
                taller.Height == UWScrollPaperBuilder.SourceRows + 14 && lower.Height == UWScrollPaperBuilder.SourceRows - 7 && bottom
                && UWPixelRules.Same(edged.Get(11, top), UWPixelOps.Opaque(edge.Get(0, 0)))
                && UWPixelRules.Same(edged.Get(12, top), plain.Get(12, top))
                && UWPixelRules.Same(taller.Get(306 + 3, top + 28 + 14), UWPixelOps.Opaque(edge.Get(3, 28)))
                && Crc32(edge) == edgeCrc, true);

            // Classic Wide's frame: the paper as much wider.
            UWPicture wide = UWClassicWideBuilder.Compose(main, null, 33).Picture;
            UWPicture widePaper = UWScrollPaperBuilder.Compose(wide, null, null, 0);

            Check.Bool("scroll paper: from Classic Wide's frame as wide, the paper as much wider",
                widePaper.Width == UWClassicLayout.Screen.Width + 33
                && UWPixelRules.Same(widePaper.Get(UWScrollPaperBuilder.PaperLeft + UWScrollPaperBuilder.PaperWidth + 32, top), UWScrollPaperBuilder.Paper)
                && !UWPixelRules.Same(widePaper.Get(UWScrollPaperBuilder.PaperLeft + UWScrollPaperBuilder.PaperWidth + 33, top), UWScrollPaperBuilder.Paper),
                true);
        }
    }
}
