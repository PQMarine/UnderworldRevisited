using System;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Pictures the rules decide: the grime tint, the palette renderer's light sources, the
    /// scroll edges and the power gem.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>UWGrimeTint: no tone leaves every index as it is; a tone maps the
        /// ordinary colours to ordinary colours - never to a rotating water or lava index, never to
        /// 0 or the top sixteen - and does change some.</summary>
        private static void CheckGrimeTint(DataImport data)
        {
            UWPalette palette = data.GameData.Palettes != null ? data.GameData.Palettes.GetPalette(0) : null;

            if (palette == null)
                return;

            byte[] none = UWGrimeTint.Build(palette, data.GameData.Profile.Game, UWGrimeTint.ToneEnum.None);
            bool identity = true;

            for (int at = 0; at < none.Length; at++)
                identity &= none[at] == at;

            ExpectBool("grime tint: none leaves every index", identity, true);

            byte[] dirt = UWGrimeTint.Build(palette, data.GameData.Profile.Game, UWGrimeTint.ToneEnum.Dirt);
            bool clean = true;
            int changed = 0;

            for (int at = 1; at < 240; at++)
            {
                if (UWPaletteRotation.IsRotatingIndex(data.GameData.Profile.Game, at))
                    continue;

                int to = dirt[at];

                clean &= to >= 1 && to < 240 && !UWPaletteRotation.IsRotatingIndex(data.GameData.Profile.Game, to);

                if (to != at)
                    changed++;
            }

            ExpectBool("grime tint: dirt stays on ordinary colours", clean, true);
            ExpectBool("grime tint: dirt changes colours (" + changed + ")", changed > 20, true);
        }

        /// <summary>UWPaletteLightMap, the palette renderer's light sources: a source
        /// falls off by the SHADES.DAT row of its light level, and a solid tile between it and a
        /// point leaves the point dark. On level 1, a tile with a solid one east of it and an open
        /// one beyond.</summary>
        private static void CheckPaletteLightMap(DataImport data)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null || data.GameData.Shades == null || !data.GameData.Shades.IsLoaded)
                return;

            UWPaletteLightMap map = new UWPaletteLightMap();

            map.SetLevel(level, data.GameData.Shades);

            byte[] row = data.GameData.Shades.GetShadeTable(3);

            ExpectInt("light map: light level 3 at its source", (int)Math.Round(map.LevelAt(3f, 0f)), row[0]);
            ExpectInt("light map: light level 3 two tiles off", (int)Math.Round(map.LevelAt(3f, 2f)), row[2]);

            for (int y = 1; y < 63; y++)
            {
                for (int x = 1; x < 61; x++)
                {
                    if (level.GetTile(x, y).TileType != UWTile.TileTypeEnum.open
                        || level.GetTile(x + 1, y).TileType != UWTile.TileTypeEnum.solid
                        || level.GetTile(x + 2, y).TileType != UWTile.TileTypeEnum.open)
                        continue;

                    UWPaletteLightMap.Source[] sources =
                    {
                        new UWPaletteLightMap.Source { X = x, Y = y, LightLevel = 3f }
                    };

                    map.BuildStatic(sources);
                    map.Compose(sources);

                    int per = UWPaletteLightMap.TexelsPerTile;
                    int centre = (y * per) + (per / 2);

                    ExpectBool(string.Format("light map: the source's own tile {0}/{1} lit", x, y),
                        map.Map[(centre * UWPaletteLightMap.Size) + (x * per) + (per / 2)] < UWPaletteLightMap.Dark, true);
                    ExpectBool(string.Format("light map: behind the wall at {0}/{1} dark", x + 2, y),
                        map.Map[(centre * UWPaletteLightMap.Size) + ((x + 2) * per) + (per / 2)] == UWPaletteLightMap.Dark, true);
                    return;
                }
            }

            Fail("light map", "no tile with a wall east of it on level 1");
        }

        /// <summary>
        /// THE ROLLING EDGES beside the text (UWScrollEdgeRules). Checks the four strips of
        /// SCRLEDGE.GR against the file, the two loop lengths, and how a scroll is counted.
        /// </summary>
        private static void CheckScrollEdges(DataImport data)
        {
            Check.Group("Scroll edges");

            // Four strips, and they have to be there.
            ExpectInt("edges: the main screen starts at image 0",
                UWScrollEdgeRules.MainLeftFirstImage, 0);
            ExpectInt("edges: its right strip five later",
                UWScrollEdgeRules.MainRightFirstImage, 5);
            ExpectInt("edges: the main loop runs five frames", UWScrollEdgeRules.MainFrames, 5);
            ExpectInt("edges: the conversation starts at image 10",
                UWScrollEdgeRules.ConversationLeftFirstImage, 10);
            ExpectInt("edges: its right strip six later",
                UWScrollEdgeRules.ConversationRightFirstImage, 16);
            ExpectInt("edges: the conversation loop runs six frames",
                UWScrollEdgeRules.ConversationFrames, 6);

            // The two groups differ in height: 29 on the main screen, 27 in the conversation.
            int mainHeight = GetScrledgeHeight(data, UWScrollEdgeRules.MainLeftFirstImage);
            int convHeight = GetScrledgeHeight(data, UWScrollEdgeRules.ConversationLeftFirstImage);

            ExpectInt("edges: the main strip is 29 pixels high", mainHeight, 29);
            ExpectInt("edges: the conversation strip is 27", convHeight, 27);
            ExpectInt("edges: SCRLEDGE.GR holds 22 images",
                data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.SCRLEDGE).Count, 22);

            // Both loops close: one step past the last frame is the first again.
            ExpectInt("edges: the main loop closes",
                UWScrollEdgeRules.GetMainLeftImage(UWScrollEdgeRules.MainFrames),
                UWScrollEdgeRules.MainLeftFirstImage);
            ExpectInt("edges: the conversation loop closes",
                UWScrollEdgeRules.GetConversationRightImage(UWScrollEdgeRules.ConversationFrames),
                UWScrollEdgeRules.ConversationRightFirstImage);
            ExpectInt("edges: four steps stay inside the main strip",
                UWScrollEdgeRules.GetMainRightImage(4), 9);

            // How we notice a scroll: how far the visible window has moved.
            string[] full = { "a", "b", "c", "d", "e" };
            ExpectInt("edges: nothing moved is no scroll",
                UWScrollEdgeRules.GetScrollAmount(full, full), 0);
            ExpectInt("edges: one line out at the top is one scroll",
                UWScrollEdgeRules.GetScrollAmount(full, new[] { "b", "c", "d", "e", "f" }), 1);
            ExpectInt("edges: three lines at once count three",
                UWScrollEdgeRules.GetScrollAmount(full, new[] { "d", "e", "f", "g", "h" }), 3);
            ExpectInt("edges: a box still filling up does not scroll",
                UWScrollEdgeRules.GetScrollAmount(new[] { "a", "b" }, new[] { "a", "b", "c" }), 0);
            ExpectInt("edges: a cleared box does not turn the strip",
                UWScrollEdgeRules.GetScrollAmount(full, new string[0]), 0);
        }

        private static int GetScrledgeHeight(DataImport data, int index)
        {
            UWTexture texture = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.SCRLEDGE, index);

            return texture == null ? 0 : texture.Height;
        }

        /// <summary>
        /// The power gem while a blow is charged: one plus the charge over twelve, and with a
        /// RANGED weapon no charge at all - frame 9, the first green one, the moment the
        /// crosshair comes up (seg022_230E_1276 and 1294).
        /// </summary>
        private static void CheckPowerGem()
        {
            Check.Group("Power gem");

            ExpectInt("gem: an uncharged blow is the red frame 1", UWPowerGem.GetFrame(0), 1);
            ExpectInt("gem: the first yellow starts at twelve", UWPowerGem.GetFrame(12), 2);
            ExpectInt("gem: just before it is still red", UWPowerGem.GetFrame(11), 1);
            ExpectInt("gem: the last yellow is frame 8", UWPowerGem.GetFrame(84), 8);
            ExpectInt("gem: green begins at 96", UWPowerGem.GetFrame(96), 9);
            ExpectInt("gem: a full charge is green too", UWPowerGem.GetFrame(UWCombat.FullCharge), 9);

            ExpectInt("gem: a ranged weapon is red until the crosshair",
                UWPowerGem.GetRangedFrame(false), 1);
            ExpectInt("gem: and green from then on, with no yellow in between",
                UWPowerGem.GetRangedFrame(true), 9);
            ExpectInt("gem: which is the same frame a full charge reaches",
                UWPowerGem.GetRangedFrame(true), UWPowerGem.GetFrame(UWCombat.FullCharge));
        }
    }
}
