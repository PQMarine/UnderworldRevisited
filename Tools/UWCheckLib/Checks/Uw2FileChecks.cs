using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S SMALLER FORMATS, held to what Underworld Exhumed measured on the same files (docs/FORMATS.md):
    /// SCD.ARK's 16 schedules (51, 78, 6 and 84 rows in blocks 0, 1, 14 and 15, none in the rest; each block rows x 16 +
    /// 0x144 long, its rows in time order, events from -11 to 11, two rows at time 0xFFFF), each block read and written
    /// back byte for byte, the DOS saves' schedules too (--uw2-saves); DL.DAT's 80 levels; every BYT.ARK screen in its
    /// palette (automap, character creation, conversation, game screen, main menu, the two logos, the two end screens);
    /// SOUNDS.DAT of both games (49 effects of 8 bytes and 24 of 5, the lengths high byte first: 0x40, 0x80, 0x180 and the
    /// like), every digital effect's VOC present; the music names of both games.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUw2Files(CheckContext context)
        {
            Check.Group("The second game's schedules, light, screens, sounds and music (UW2 plan, phase 1 step 4)");

            CheckMusicNames(context);

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2 files", "no second game here: skipped");

                return;
            }

            CheckSchedules(UWArk.Read(Path.Combine(data, "SCD.ARK"), UWArk.LayoutEnum.Uw2), "DATA", true);

            if (context.Uw2SavesPath != null)
            {
                foreach (string save in Directory.GetDirectories(context.Uw2SavesPath, "SAVE?"))
                {
                    string file = Path.Combine(save, "SCD.ARK");

                    if (File.Exists(file))
                        CheckSchedules(UWArk.Read(file, UWArk.LayoutEnum.Uw2), Path.GetFileName(save), false);
                }
            }

            // The conversations (phase 1 step 6): the first game's parser on the second game's decoded blocks.
            UWArk conversations = UWArk.Read(Path.Combine(data, "CNV.ARK"), UWArk.LayoutEnum.Uw2);
            UWStrings strings = new UWStrings(File.ReadAllBytes(Path.Combine(data, "STRINGS.PAK")));
            int conversationCount = 0;
            List<string> badConversations = new List<string>();

            for (int slot = 0; slot < conversations.BlockCount; slot++)
            {
                byte[] block = conversations.ReadBlock(slot);

                if (block.Length == 0)
                    continue;

                conversationCount++;

                UWConversations.Conversation conversation = UWConversations.Parse(block, 0, slot);

                if (!strings.Blocks.ContainsKey(conversation.StringBlock) || conversation.Imports.Count == 0 || conversation.Code.Length == 0)
                    badConversations.Add(slot.ToString());
            }

            Check.Str("conv: UW2's conversations parse, each with imports, code and its string block in STRINGS.PAK",
                conversationCount + " " + string.Join(" ", badConversations), "102 ");

            UWDarknessUw2 dark = new UWDarknessUw2(File.ReadAllBytes(Path.Combine(data, UWDarknessUw2.FileName)));
            int minimum = 0;

            for (int level = 0; level < UWDarknessUw2.LevelCount; level++)
                minimum += dark.IsMinimum(level) ? 1 : 0;

            Check.Str("dl: DL.DAT's 80 levels, the minimum lights, level 1's light and whether it is a minimum (as read)",
                new FileInfo(Path.Combine(data, UWDarknessUw2.FileName)).Length + " " + minimum + " " + dark.LightLevel(0) + " " + dark.IsMinimum(0),
                "80 23 4 True");

            List<string> missing = new List<string>();

            foreach (UWScreensUw2.ScreenEnum screen in System.Enum.GetValues(typeof(UWScreensUw2.ScreenEnum)))
            {
                UWPicture picture = UWScreensUw2.Screen(data, screen);

                if (picture == null || picture.Width != UWScreensUw2.ScreenWidth || picture.Height != UWScreensUw2.ScreenHeight)
                    missing.Add(screen.ToString());
            }

            Check.Str("screens: every BYT.ARK screen of the nine in its palette (the logos 5 and 6, character creation 3)", string.Join(" ", missing), string.Empty);

            string sound = Path.Combine(Path.GetDirectoryName(data), "SOUND");
            UWSoundsDat uw2Sounds = new UWSoundsDat(File.ReadAllBytes(Path.Combine(sound, "SOUNDS.DAT")), UWGame.Uw2);
            List<string> noVoc = new List<string>();
            int digital = 0;

            for (int at = 0; at < uw2Sounds.Effects.Count; at++)
            {
                if (uw2Sounds.Effects[at].Digital == 0)
                    continue;

                digital++;

                if (!File.Exists(Path.Combine(sound, UWSoundsDat.Uw2VocName(at) + ".VOC")))
                    noVoc.Add(UWSoundsDat.Uw2VocName(at));
            }

            Check.Str("sounds: UW2's SOUNDS.DAT (effects, their lengths high byte first, the digital ones)",
                uw2Sounds.Effects.Count + " " + Lengths(uw2Sounds) + " " + digital, "49 64,128,384,640,896,1408,6400 29");
            Check.Str("sounds: ... every digital effect's VOC is there (SPnn below 100, UWnn from 100)", string.Join(" ", noVoc), string.Empty);
            Check.Str("sounds: the VOC names (5, 48, 100, 101)", UWSoundsDat.Uw2VocName(5) + " " + UWSoundsDat.Uw2VocName(48) + " "
                + UWSoundsDat.Uw2VocName(100) + " " + UWSoundsDat.Uw2VocName(101), "SP05 SP48 UW00 UW01");

            if (context.DataPath != null)
            {
                string uw1Sound = Path.Combine(Path.GetDirectoryName(context.DataPath), "SOUND", "SOUNDS.DAT");

                if (File.Exists(uw1Sound))
                {
                    UWSoundsDat uw1Sounds = new UWSoundsDat(File.ReadAllBytes(uw1Sound), UWGame.Uw1);

                    Check.Str("sounds: UW1's SOUNDS.DAT read as the game reads it (effects, lengths high byte first)",
                        uw1Sounds.Effects.Count + " " + Lengths(uw1Sounds), "24 64,128,384,6400");
                }
            }
        }

        private static string Lengths(UWSoundsDat sounds)
        {
            SortedSet<int> lengths = new SortedSet<int>();

            foreach (UWSoundsDat.Effect effect in sounds.Effects)
                lengths.Add(effect.Length);

            return string.Join(",", lengths);
        }

        /// <summary>The 16 schedules: each read and written back; the shipped file also to UE's counts.</summary>
        private static void CheckSchedules(UWArk ark, string label, bool shipped)
        {
            List<string> bad = new List<string>();
            List<string> rows = new List<string>();
            int atEnd = 0;
            int lowest = 0;
            int highest = 0;

            for (int blockIndex = 0; blockIndex < ark.BlockCount; blockIndex++)
            {
                byte[] block = ark.ReadBlock(blockIndex);
                UWScheduleUw2 schedule = UWScheduleUw2.Read(block);

                if (schedule == null)
                {
                    bad.Add(blockIndex + " unread");

                    continue;
                }

                if (block.Length != UWScheduleUw2.HeaderSize + (schedule.Rows.Count * UWScheduleUw2.RowSize))
                    bad.Add(blockIndex + " length " + block.Length);

                if (!SameBytes(schedule.ToBytes(), block))
                    bad.Add(blockIndex + " written back differently");

                for (int rowIndex = 0; rowIndex < schedule.Rows.Count; rowIndex++)
                {
                    UWScheduleUw2.Row row = schedule.Rows[rowIndex];

                    if (rowIndex > 0 && row.Time < schedule.Rows[rowIndex - 1].Time)
                        bad.Add(blockIndex + " row " + rowIndex + " out of time order");

                    atEnd += row.Time == 0xFFFF ? 1 : 0;
                    lowest = System.Math.Min(lowest, row.Event);
                    highest = System.Math.Max(highest, row.Event);
                }

                if (schedule.Rows.Count > 0)
                    rows.Add(blockIndex + ":" + schedule.Rows.Count);
            }

            Check.Str("scd: " + label + " SCD.ARK's 16 schedules - each rows x 16 + 0x144 long, its rows in time order, read and written back",
                ark.BlockCount + " " + string.Join("; ", bad), "16 ");

            if (shipped)
                Check.Str("scd: the shipped schedules (block:rows), the rows at time 0xFFFF, the events from lowest to highest (UE: 51, 78, 6, 84; two; -11 to 11)",
                    string.Join(" ", rows) + " " + atEnd + " " + lowest + ".." + highest, "0:51 1:78 14:6 15:84 2 -11..11");
        }

        /// <summary>The music names of both games; the first game's as UWSound and UWMusicSelector name them.</summary>
        private static void CheckMusicNames(CheckContext context)
        {
            bool same = true;

            for (int theme = 0; theme < 64; theme++)
            {
                string number = UWMusicSelector.GetFileNumber(theme);

                same &= UWSoundsDat.MusicName(UWGame.Uw1, theme, true) == "UW" + number
                    && UWSoundsDat.MusicName(UWGame.Uw1, theme, false) == "AW" + number;
            }

            Check.Bool("music: the first game's names as UWSound and UWMusicSelector give them, themes 0 to 63", same, true);
            Check.Str("music: the second game's (theme 8 for the Roland card, 24 for the others)",
                UWSoundsDat.MusicName(UWGame.Uw2, 8, true) + " " + UWSoundsDat.MusicName(UWGame.Uw2, 24, false), "UWR10 UWA30");

            if (context.Uw2DataPath == null)
                return;

            string sound = Path.Combine(Path.GetDirectoryName(context.Uw2DataPath), "SOUND");
            int themes = 0;

            for (int theme = 0; theme < 64; theme++)
            {
                bool roland = File.Exists(Path.Combine(sound, UWSoundsDat.MusicName(UWGame.Uw2, theme, true) + ".XMI"));
                bool other = File.Exists(Path.Combine(sound, UWSoundsDat.MusicName(UWGame.Uw2, theme, false) + ".XMI"));

                if (roland != other)
                    themes = -1000;
                else if (roland)
                    themes++;
            }

            Check.Int("music: the second game's themes, each in both versions (UWA and UWR, 17 in SOUND)", themes, 17);
        }
    }
}
