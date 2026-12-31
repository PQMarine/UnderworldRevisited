using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S LEV.ARK READ BY OUR READERS: UWArk, UWLevArkFile.Uw2, UWLevelBlock, UWTextureMapUw2, UWTerrainUw2
    /// and UWAutomapCode on the shipped file, held to what Underworld Exhumed measured on the same file (docs/FORMATS.md
    /// "LEV.ARK", "The automap and map notes", "TERRAIN.DAT"): 42 level and 42 texture blocks, every level block 0x7E08
    /// long, every texture block 0x86; automaps of levels 1, 74 and 79 in blocks 160, 233 and 238, their notes in 240, 313
    /// and 318 (14, 51 and 30 notes); stairs on ice on level 79's map; the floors' terrain words. Our own counts of the
    /// lists, overlays and timers are pinned as read, with their ranges checked.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUw2Levels(CheckContext context)
        {
            Check.Group("The second game's levels in LEV.ARK (UW2 plan, phase 1 step 2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2 levels", "no second game here: skipped");

                return;
            }

            UWLevArkFile file = UWGameProfiles.Uw2.LevArk;
            UWArk ark = UWArk.Read(Path.Combine(data, "LEV.ARK"), UWGameProfiles.Uw2.ArchiveLayout);
            UWTerrainUw2 terrain = new UWTerrainUw2(File.ReadAllBytes(Path.Combine(data, "TERRAIN.DAT")));

            Check.Int("uw2 levels: LEV.ARK declares the game's blocks", ark.BlockCount, file.DeclaredBlockCount);

            int levels = 0;
            int textureMaps = 0;
            int overlayCount = 0;
            int timers = 0;
            List<string> bad = new List<string>();
            SortedSet<int> floorWords = new SortedSet<int>();

            for (int level = 0; level < file.LevelCount; level++)
            {
                byte[] map = ark.ReadBlock(file.MapBlock(level));
                byte[] textures = ark.ReadBlock(file.TextureMapBlock(level));

                if (textures.Length > 0)
                {
                    textureMaps++;

                    if (textures.Length != file.TextureMapSize)
                        bad.Add("texture map " + (level + 1) + " is " + textures.Length);
                }

                if (map.Length == 0)
                    continue;

                levels++;

                if (map.Length != file.BlockSize)
                {
                    bad.Add("level " + (level + 1) + " is " + map.Length);

                    continue;
                }

                UWLevelBlock block = UWLevelBlock.Read(map, file);

                if (!block.HasMagic)
                    bad.Add("level " + (level + 1) + " has no magic word");

                foreach (int slot in block.MobileFreeList)
                {
                    if (slot < UWLevArkLayout.FirstFreeMobileSlot || slot >= UWLevArkLayout.MobileCount)
                        bad.Add("level " + (level + 1) + " frees mobile " + slot);
                }

                foreach (int slot in block.StaticFreeList)
                {
                    if (slot < UWLevArkLayout.MobileCount || slot >= UWLevArkLayout.ObjectCount)
                        bad.Add("level " + (level + 1) + " frees static " + slot);
                }

                UWAnimationOverlay overlays = block.Overlays;

                overlayCount += overlays.Entries.Count;
                timers += block.Timers.Count;

                foreach (UWAnimationOverlay.Entry entry in overlays.Entries)
                {
                    if (entry.ObjectIndex >= UWLevArkLayout.ObjectCount || entry.TileX > 63 || entry.TileY > 63)
                        bad.Add("level " + (level + 1) + " overlay of object " + entry.ObjectIndex);
                }

                // The floors' terrain: a floor index names an entry of the texture map (TxmID), the entry a
                // T64.TR texture, the texture a TERRAIN.DAT word.
                UWTextureMapUw2 textureMap = UWTextureMapUw2.Read(textures);

                for (int tile = 0; textureMap != null && tile < UWLevArkLayout.TileCount; tile++)
                {
                    if (block.TileType(tile) == 0)
                        continue;

                    int word = terrain.Word(textureMap.Textures[block.FloorTexture(tile)]);

                    if (word != 0)
                        floorWords.Add(word);
                }
            }

            Check.Str("uw2 levels: level and texture blocks (UE measured 42 and 42)", levels + " " + textureMaps, "42 42");
            Check.Str("uw2 levels: every level block 0x7E08 with the magic word, every texture map 0x86, the free lists in range",
                string.Join("; ", bad), string.Empty);
            Check.Str("uw2 levels: animation overlays and timers over all levels (as read)", overlayCount + " " + timers, "169 109");

            // UE's list is of the class and flow bits (3-7); a floor with only a mark in bits 0-2 is listed apart:
            // 0x05, a "blackness" texture (bits 0-2 = 5) on a floor.
            List<string> classWords = new List<string>();
            List<string> markWords = new List<string>();

            foreach (int word in floorWords)
                ((word & 0xF8) != 0 ? classWords : markWords).Add("0x" + word.ToString("X2"));

            Check.Str("uw2 levels: the floors' terrain words with class or flow bits (UE: 0x40, 0x48, 0x50, 0x58, 0x60, 0x80, 0xC0, 0xE8, 0xF8)",
                string.Join(" ", classWords), "0x40 0x48 0x50 0x58 0x60 0x80 0xC0 0xE8 0xF8");
            Check.Str("uw2 levels: ... and with a mark only (as read)", string.Join(" ", markWords), "0x05");

            // The automaps and notes the shipped file has: levels 1, 74, 79.
            List<string> automaps = new List<string>();
            List<string> notes = new List<string>();

            for (int level = 0; level < file.LevelCount; level++)
            {
                int automapBlock = file.AutomapBlock(level);
                int noteBlock = file.MapNoteBlock(level);

                if (ark.ReadBlock(automapBlock).Length > 0)
                    automaps.Add(automapBlock + ":" + ark.ReadBlock(automapBlock).Length);

                if (ark.ReadBlock(noteBlock).Length > 0)
                    notes.Add(noteBlock + ":" + (ark.ReadBlock(noteBlock).Length / UWLevArkLayout.MapNoteRecordSize));
            }

            Check.Str("uw2 levels: automap blocks (block:length) of levels 1, 74, 79", string.Join(" ", automaps), "160:4096 233:4096 238:4096");
            Check.Str("uw2 levels: note blocks (block:notes), UE 14, 51 and 30", string.Join(" ", notes), "240:14 313:51 318:30");

            byte[] automap79 = ark.ReadBlock(file.AutomapBlock(78));
            bool stairsOnIce = false;

            foreach (byte automapCode in automap79)
            {
                if (UWAutomapCode.Kind(automapCode, UWGame.Uw2) == UWAutomapCode.KindStairs && UWAutomapCode.Terrain(automapCode, UWGame.Uw2) == UWTerrainUw2.ClassIce)
                    stairsOnIce = true;
            }

            Check.Bool("uw2 levels: level 79's automap has stairs on ice (UE: a byte 0xF_), read the second game's way", stairsOnIce, true);
            Check.Str("automap: one byte read each game's way (0x9B: type, kind, terrain)",
                UWAutomapCode.TileType(0x9B) + " " + UWAutomapCode.Kind(0x9B, UWGame.Uw1) + " " + UWAutomapCode.Terrain(0x9B, UWGame.Uw1) + " "
                + UWAutomapCode.Kind(0x9B, UWGame.Uw2) + " " + UWAutomapCode.Terrain(0x9B, UWGame.Uw2), "11 2 1 1 2");
        }
    }
}
