using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S DATA THROUGH WHAT IS GENERIC ALREADY: UW2's DATA folder, extracted from the same game.gog as the
    /// first game's (CheckContext.Uw2DataPath), read by the readers that know no game - the strings of STRINGS.PAK, the
    /// palettes, every .GR file's pictures (UWTextures.ReadImageFile) and the archives with their LZSS blocks (UWArk). What
    /// is not generic is said, not read: the critters' pages have a format of their own (AS.AN, CR.AN, PG.MP, CRxx.y beside
    /// UW1's ASSOC.ANM and CRxxPAGE.Nyy), and the first game's critter reader must find nothing there.
    /// Skipped without the second game (no image, or an image without it).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A level's bridges disguised as their floor (UWItemDescriptions.BridgeLooksLikeItsFloor) as "x/y", "-" for none.</summary>
        private static string DisguisedBridges(DataImport data, int level)
        {
            SortedSet<string> squares = new SortedSet<string>();

            foreach (UWObject obj in data.Session.World.Levels[level].Masterlist)
            {
                if (obj != null && UWItemDescriptions.BridgeLooksLikeItsFloor(obj, data.Session.World.Levels[level]))
                    squares.Add(obj.TileX + "/" + obj.TileY);
            }

            return squares.Count == 0 ? "-" : string.Join(" ", squares);
        }

        /// <summary>A level's bridges with flags of 2 and up as "flags:name", each name once.</summary>
        private static string BridgeNames(DataImport data, int level)
        {
            SortedSet<string> names = new SortedSet<string>();

            foreach (UWObject obj in data.Session.World.Levels[level].Masterlist)
            {
                if (obj == null || obj.ID != UWObjectIds.Bridge || obj.Flags < 2)
                    continue;

                int stringNumber = UWItemDescriptions.BridgeTextureDescription(obj);

                names.Add(obj.Flags + ":" + (stringNumber >= 0 ? data.GameData.GetTextureDescription(stringNumber) : "-"));
            }

            return string.Join(", ", names);
        }

        private static void CheckUw2Data(CheckContext context)
        {
            Check.Group("The second game's data, read where the readers are generic (UW2 plan, phase 0 step 6)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2", "no second game here (a DATA folder given directly, or an image without UW2): skipped");

                return;
            }

            UWStrings strings = new UWStrings(File.ReadAllBytes(Path.Combine(data, "STRINGS.PAK")));
            int stringCount = 0;

            foreach (UWStringBlock block in strings.Blocks.Values)
                stringCount += block.Strings.Count;

            Check.Str("uw2: STRINGS.PAK's blocks and strings", strings.Blocks.Count + " " + stringCount, "136 13319");

            // THE SECOND GAME'S PIECES OF A FRAME (UWTextFragments): the first and the last string of each use, and a string of
            // one game is no piece in the other.
            List<string> pieces = new List<string>();

            foreach (UWTextFragments.Use use in UWTextFragments.Uses)
            {
                if (use.Game == UWGame.Uw2)
                    pieces.Add(strings.Blocks[use.Block].Strings[use.First].Trim() + (use.Last != use.First
                        ? ".." + strings.Blocks[use.Block].Strings[use.Last].Trim() : string.Empty));
            }

            Check.Str("uw2: the pieces of the frames (repair, level-up, taste, estimate, theft)", string.Join(" | ", pieces),
                "You destroy the..You damage the | Your attempt has no effect on the..You fully repair the"
                + " | Congratulations! You've reached experience level | tasted putrid...tasted great. | You think it will be | to repair the"
                + " | Make an attempt? | trivial..very difficult | is angered by your action...notes your action.");
            Check.Str("uw2: 1:141 a piece in the first game only, 1:155 in the second only",
                (UWTextFragments.Find(1, 141, UWGame.Uw1) != null) + " " + (UWTextFragments.Find(1, 141, UWGame.Uw2) != null) + " "
                + (UWTextFragments.Find(1, 155, UWGame.Uw1) != null) + " " + (UWTextFragments.Find(1, 155, UWGame.Uw2) != null), "True False False True");
            Check.Str("uw2: the first object names of block 4 (an object's name at its id + 1, as in the first game)",
                string.Join("|", strings.Blocks[4].Strings.GetRange(0, 4)), "|a_hand axe|a_battle axe|an_axe");

            // THE TRACK SKILL'S LINES: the kind known by a critical success has its own; the first kind counts as none.
            UWGameTexts texts = new UWGameTexts(strings, UWGameProfiles.Uw2);

            Check.Str("uw2: what tracking says, a kind known, the first kind, none",
                DetectionLines(texts, UWTextVariantUw2.Facts, 0x41) + " / " + DetectionLines(texts, UWTextVariantUw2.Facts, UWObjectIds.FirstCreature)
                + " / " + DetectionLines(texts, UWTextVariantUw2.Facts, 0) + " / " + texts.General(UWTextVariantUw2.Facts.NoCreatureDetectedMessage).Trim(),
                "You detect a few creatures to the East.|You detect a cave bat to the East. / You detect a few creatures to the East."
                + " / You detect a few creatures to the East. / You detect no monster activity.");

            // A NAMELESS KIND BY ITS SEQUENCE: in the original the Void's eye on level 69, 0x7C with goal 11 and sequence 7, is
            // "an eyeball". The string the second game's rule names, the first game none.
            UWNpc eye = new UWNpc(0x7C) { Goal = 11, Sequence = 7 };
            int eyeString = new UWObjectVariantUw2().NamelessCreatureKindString(eye);
            UWNpc wandering = new UWNpc(0x7C) { Goal = 2 };

            Check.Str("uw2: the Void creature's kind by sequence (goal 11, sequence 7), other goals, the first game",
                strings.Blocks[1].Strings[eyeString] + " | " + new UWObjectVariantUw2().NamelessCreatureKindString(wandering)
                + " | " + new UWObjectVariantUw1().NamelessCreatureKindString(eye), "an_eyeball | -1 | -1");

            // NO TALISMANS IN THE SECOND GAME: an identified copper ring 0x37 must not read as the first game's shield of Valor
            // (block 1 string 267 there).
            Check.Str("uw2: talismans in the first game, none in the second; the second game's 0x37 and its block 1 string 267",
                UWObjectVariantUw1.Facts.HasTalismans + " " + UWObjectVariantUw2.Facts.HasTalismans + " | " + strings.Blocks[4].Strings[0x37 + 1]
                + " | " + strings.Blocks[1].Strings[267].Trim(), "True False | a_copper ring | You put the instrument away.");

            // A BRIDGE NAMED AFTER ITS FLOOR: in the original the plank in UW2 level 49 tile 55/46, flags 8, is "a trapdoor", not
            // "a bridge". The level's bridges with flags of 2 and up, each by the texture it wears.
            // The first game's plate over the Wine of Compassion (level 6, 27/50, flags 2) stays "a marble floor".
            Check.Str("uw2: level 49's bridges with a floor texture, named after it (flags:name); uw1 level 6's",
                BridgeNames(new DataImport(data, null, null, UWGameProfiles.Uw2), 48) + " | "
                + BridgeNames(new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1), 5), "8:a trapdoor | 2:a marble floor, 8:a marble floor");

            // A BRIDGE DISGUISED AS ITS FLOOR has no crosshair label: the first game's level 6 squares with such a bridge (the
            // plate over the Wine of Compassion), the second game's level 49 none.
            Check.Str("bridges in their own square's floor texture: uw1 level 6 | uw2 level 49",
                DisguisedBridges(new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1), 5) + " | "
                + DisguisedBridges(new DataImport(data, null, null, UWGameProfiles.Uw2), 48), "27/50 5/31 6/31 7/31 | -");

            // The crosshair's label for it (IUWGrammar.ChunkLabel): the bare name without its article, as UWGameTexts.ObjectName names a
            // thing (the second game's HUD capitalises it).
            Check.Str("bare names of block 10 names: a trapdoor, an ankh, outer space",
                UWGrammar.English.ChunkLabel("a trapdoor") + " | " + UWGrammar.English.ChunkLabel("an ankh") + " | "
                + UWGrammar.English.ChunkLabel("outer space"), "trapdoor | ankh | outer space");

            UWPalettes palettes = new UWPalettes(data);
            int paletteCount = 0;

            while (HasPalette(palettes, paletteCount))
                paletteCount++;

            Check.Int("uw2: PALS.DAT's palettes (8448 bytes of 768)", paletteCount, 11);

            // The portcullis's stripes (UWPortcullisLook): the first game's measured 106 to 110 are light levels of its model
            // colour 104; the same levels of the second game's grey 202 - not its slots 106 to 110.
            Check.Str("portcullis stripes: UW1 from 104 as measured, UW2 from 202 in its own light table",
                string.Join(",", UWPortcullisLook.StripeIndices(UWPortcullisLook.FirstGameBase, new UWLightLevels(context.DataPath))) + " | "
                + string.Join(",", UWPortcullisLook.StripeIndices(202, new UWLightLevels(data))),
                "106,107,108,109,110 | 204,205,206,207,207");

            int files = 0;
            int pictureCount = 0;
            int absent = 0;
            List<string> bad = new List<string>();

            // PANELS.GR is not generic: its pictures have no header (the first game reads its own with ImportPanels, the second's
            // are of another size).
            foreach (string file in Directory.GetFiles(data, "*.GR"))
            {
                string name = Path.GetFileName(file);

                if (name.Equals("PANELS.GR", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                byte[] fileBytes = File.ReadAllBytes(file);
                List<UWTexture> pictures = UWTextures.ReadImageFile(fileBytes, name, palettes, 0, UWTexture.TextureTypes.OBJECTS);

                files++;

                for (int at = 0; at < pictures.Count; at++)
                {
                    // An entry whose offset is the file's end is absent (WEAP.GR's last 18, GENHEAD.GR's 4).
                    if (System.BitConverter.ToInt32(fileBytes, 3 + (4 * at)) >= fileBytes.Length)
                    {
                        absent++;

                        continue;
                    }

                    UWTexture picture = pictures[at];

                    pictureCount++;

                    if (picture.Width <= 0 || picture.Height <= 0 || !picture.HasPixels
                        || picture.PaletteIndices.Length < picture.Width * picture.Height)
                        bad.Add(name + "#" + at);
                }
            }

            Check.Str("uw2: every .GR file's pictures read but PANELS.GR's (files, pictures, absent entries)", files + " " + pictureCount + " " + absent, "34 1717 28");
            Check.Str("uw2: ... each with a size and its pixels", string.Join(" ", bad), string.Empty);

            // Rogwump (whoami 147) has no head of his own: the load fails and the class's stands in.
            List<UWTexture> heads = UWTextures.ReadImageFile(File.ReadAllBytes(Path.Combine(data, "CHARHEAD.GR")), "CHARHEAD.GR", palettes, 0,
                UWTexture.TextureTypes.CHARHEAD);

            Check.Str("uw2: CHARHEAD.GR, Feridwyn's head is there, Rogwump's entry empty", heads[142].IsEmptyEntry + " " + heads[146].IsEmptyEntry, "False True");

            // LEV.ARK: 80 levels of four blocks (map, textures, automap, notes); CNV.ARK: 102 conversations
            // of 320 slots; BYT.ARK: 11 screens, 3 and 10 empty; SCD.ARK never compressed (FORMATS.md).
            Dictionary<string, string> expected = new Dictionary<string, string>
            {
                { "LEV.ARK", "320 75 " }, { "CNV.ARK", "320 102 " }, { "BYT.ARK", "11 9 " }, { "SCD.ARK", "16 0 " }
            };

            foreach (string archive in expected.Keys)
            {
                UWArk ark = UWArk.Read(Path.Combine(data, archive), UWArk.LayoutEnum.Uw2);
                int compressed = 0;
                List<string> wrong = new List<string>();

                for (int blockIndex = 0; blockIndex < ark.BlockCount; blockIndex++)
                {
                    if (!ark.IsCompressed(blockIndex))
                        continue;

                    byte[] blockBytes = ark.ReadBlock(blockIndex);

                    if (blockBytes.Length == 0)
                        continue;

                    compressed++;

                    if (blockBytes.Length != ark.DeclaredLength(blockIndex))
                        wrong.Add(blockIndex + ":" + blockBytes.Length + "/" + ark.DeclaredLength(blockIndex));
                }

                Check.Str("uw2: " + archive + "'s blocks and compressed blocks, each decoding to its declared length",
                    ark.BlockCount + " " + compressed + " " + string.Join(" ", wrong), expected[archive]);
            }

            string crit = Path.Combine(Path.GetDirectoryName(data), "CRIT");

            Check.Bool("uw2: the critters' own files are there (AS.AN, CR.AN, PG.MP), not the first game's ASSOC.ANM",
                File.Exists(Path.Combine(crit, "AS.AN")) && File.Exists(Path.Combine(crit, "CR.AN")) && File.Exists(Path.Combine(crit, "PG.MP"))
                && !File.Exists(Path.Combine(crit, "ASSOC.ANM")), true);
            Check.Bool("uw2: ... so the first game's critter reader finds nothing there (phase 1 reads them)", new UWCritterAnimations(data).IsLoaded, false);

            CheckUw2Teachers(data);
        }

        /// <summary>The second game's teachers as the help reads them from the scripts (UWTrainersUw2), and a met teacher
        /// kept through UWR.json's lines (UWKnowledge).</summary>
        private static void CheckUw2Teachers(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            List<string> teachers = new List<string>();

            foreach (KeyValuePair<int, List<int>> teacher in import.GameData.TrainersUw2.All)
                teachers.Add(teacher.Key + ":" + string.Join(",", teacher.Value));

            // Only reachable code: Dupre (132) has an unused sword lesson, 4,5 not 4,5,3.
            Check.Str("uw2 teachers: the conversations that advance a skill for a skill point (x_skills above 10000) and their skills",
                string.Join(" ", teachers),
                "4:2 41:3 43:8 45:9,7 102:4,5 128:16,13,10,17 130:7,9 132:4,5 133:0,1 134:6,19,18 135:10,16,14 139:8,11 140:15 141:15 144:12 168:3,2");

            UWKnowledge known = new UWKnowledge();

            known.MetTeacher(133, 1, "Geoffrey");
            known.MetTeacher(133, 5, "Other");
            UWKnowledge back = UWKnowledge.Import(known.Export());

            Check.Str("uw2 teachers: the first meeting kept, through UWR.json's lines",
                (back.HasMetTeacher(133, out UWKnowledge.Met met) ? met.Level + " " + met.Who : "none") + " " + back.HasMetTeacher(4, out _),
                "1 Geoffrey False");
        }

        private static bool HasPalette(UWPalettes palettes, int index)
        {
            try
            {
                return palettes.GetPalette(index) != null;
            }
            catch (System.ArgumentOutOfRangeException)
            {
                return false;
            }
        }
    }
}
