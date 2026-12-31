#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S READABLES AND SMALL USES: UseBook (uw2
    /// obj/USEITEMS.C:451) and BookLook (obj/LOOK.C:232) for books and scrolls, UseWatch (USEITEMS.C:63) and UseCrystal
    /// (USEITEMS.C:89). Engine-free: what a read shows, which quest it sets, which cutscene it plays; the screens say it.
    ///
    /// A READABLE is 0x130 to 0x13A (MAJOR_SPEC minor 3, index up to 0xA; the map and the bit of a map are the caller's,
    /// they open the map). Its text number is its link's low nine bits (the quantity field 0x200 plus the number, as in
    /// the first game; UWObjectMechanics.GetBookStringIndex). Index 0xB to 0xF of the class (the dead plants, the bottle,
    /// the stick, the resilient sphere) do nothing on use.
    /// </summary>
    public static class UWReadRulesUw2
    {
        public const int FirstReadable = 0x130;

        /// <summary>The class's last index UseBook reads (OBJ_INCLASS(obj) &gt; 0xA returns).</summary>
        public const int LastReadable = 0x13A;

        public const int BitOfAMap = 0x139;

        public const int Map = 0x13A;

        /// <summary>"You unroll your map." (uw2 obj/USEITEMS.C:467 game_sprint(0x8E)).</summary>
        public const int UnrollString = 0x8E;

        /// <summary>The first of the pages a bit of a map's quality counts from (UseBook: OBJ_QUALITY(obj) + 0x47).</summary>
        public const int ScrapFirstLevel = 0x47;

        /// <summary>The link's low byte: the sections a bit of a map still has to give.</summary>
        public const int ScrapSectionsMask = 0xFF;

        /// <summary>A bit of a map once copied (LINK_SPECIAL).</summary>
        public const int ScrapCopiedLink = 0x200;

        /// <summary>"You copy the map scrap to your map." (game_sprint(9)).</summary>
        public const int ScrapCopiedString = 9;

        /// <summary>"You do not have your map." (game_sprint(0xA)).</summary>
        public const int NoMapString = 0xA;

        /// <summary>The text whose reading sets quests[26] bit 2 (quest 106 in get_quest's numbering, four bits to a long).</summary>
        public const int QuestText = 6;

        public const int QuestOfText = 106;

        /// <summary>Text numbers from 0x100 on: UseBook calls the empty make_stew, BookLook prints the text alone.</summary>
        public const int HeaderlessText = 0x100;

        /// <summary>show_cutscene(0x100 + text) for a readable with ID_FLAG10 (none in the shipped data).</summary>
        public const int FirstBookCutscene = 0x100;

        /// <summary>"The watch reads " and the full stop after the time (0x60). UseWatch asks get_string(0x227): block 1
        /// (0x200) string 0x27 - not string 0x227, which does not exist.</summary>
        public const int WatchString = 0x27;

        public const int FullStopString = 0x60;

        /// <summary>"You \"read\" the crystal's signature: " (0x160).</summary>
        public const int CrystalString = 0x160;

        public const int Pocketwatch = 0xAF;

        public const int StorageCrystal = 0xA1;

        /// <summary>game_clock ticks in a minute and in an hour (256 a second).</summary>
        public const int TicksPerMinute = 0x3C00;

        public const int TicksPerHour = 0xE1000;

        public static bool IsReadable(int id) => id >= FirstReadable && id <= LastReadable;

        /// <summary>What reading shows.</summary>
        public enum ReadEnum
        {
            /// <summary>Nothing (an index above 0xA, a bit of a map looked at, an enchanted scroll looked at, make_stew).</summary>
            Nothing,

            /// <summary>A cutscene (Cutscene).</summary>
            Cutscene,

            /// <summary>"You read the &lt;name&gt;..." and the text (Text; QuestOfText set when SetsQuest).</summary>
            HeaderAndText,

            /// <summary>The text alone (a number from 0x100 on, looked at).</summary>
            TextAlone,

            /// <summary>An enchanted scroll used: its traps, its spell, used up when cast.</summary>
            Spell
        }

        public struct Reading
        {
            public ReadEnum Kind;

            /// <summary>The text's number in block 3 (0-based, the original's).</summary>
            public int Text;

            public int Cutscene;

            public bool SetsQuest;
        }

        /// <summary>The text number: the link's low nine bits (the quantity field holds 0x200 plus it).</summary>
        public static int TextNumber(UWObject book) => book.Quantity & 0x1FF;

        /// <summary>ID_FLAG10, word 0 bit 10 (Flags bit 1).</summary>
        public static bool PlaysCutscene(UWObject book) => (book.Flags & UWObjectMechanics.BookCutsceneFlag) != 0;

        /// <summary>
        /// UseBook from the pack (how 1; in the world it does nothing, and UseObj runs no traps after it). The map and the
        /// bit of a map are not asked here. Not enchanted: ID_FLAG10 plays 0x100 + the text, a number below 0x100 is read
        /// with its header (text 6 sets quest 106), a higher one calls the empty make_stew. Enchanted: the spell.
        /// </summary>
        public static Reading Use(UWObject book, bool carried)
        {
            if (!carried || !IsReadable(book.ID))
                return new Reading { Kind = ReadEnum.Nothing };

            if (book.IsEnchanted)
                return new Reading { Kind = ReadEnum.Spell };

            return Read(book, false);
        }

        /// <summary>BookLook with print 1 or more (LookAt's SpecialLook, which asks it for index below 10 only, so the map
        /// is never asked and BookLook's map line never shows): a bit of a map and an enchanted scroll nothing, ID_FLAG10
        /// the cutscene, a number above 0xFF the text alone, else the header and the text (text 6 sets quest 106 here
        /// too).</summary>
        public static Reading Look(UWObject book)
        {
            if (book.ID < FirstReadable || book.ID >= Map)
                return new Reading { Kind = ReadEnum.Nothing };

            if (book.ID == BitOfAMap || book.IsEnchanted)
                return new Reading { Kind = ReadEnum.Nothing };

            return Read(book, true);
        }

        private static Reading Read(UWObject book, bool look)
        {
            int text = TextNumber(book);

            if (PlaysCutscene(book))
                return new Reading { Kind = ReadEnum.Cutscene, Text = text, Cutscene = FirstBookCutscene + text };

            if (text >= HeaderlessText)
                return new Reading { Kind = look ? ReadEnum.TextAlone : ReadEnum.Nothing, Text = text };

            return new Reading { Kind = ReadEnum.HeaderAndText, Text = text, SetsQuest = text == QuestText };
        }

        /// <summary>UseWatch: the time on a 12-hour dial after "The watch reads ", e.g. "7:05" or "12:00".</summary>
        public static string WatchTime(int gameClock)
        {
            uint clock = (uint)gameClock;
            int hours = (int)(clock / TicksPerHour % 12);
            int minutes = (int)(clock / TicksPerMinute % 60);

            if (hours == 0)
                hours = 12;

            return hours + ":" + (minutes / 10) + (minutes % 10);
        }

        /// <summary>UseCrystal: four characters, letter digit letter digit, from the quality.</summary>
        public static string CrystalSignature(int quality)
        {
            char[] label = new char[4];
            int value = (0x49 - quality) * 2;

            for (int at = 0; at < 4; at++)
            {
                label[at] = (at & 1) != 0 ? (char)('0' + Mod(value, 10)) : (char)('A' + Mod(value, 26));
                value += quality + 0x1E;
            }

            return new string(label);
        }

        /// <summary>C's remainder (the quality is 0 to 63, so the value stays positive; kept in range regardless).</summary>
        private static int Mod(int value, int by)
        {
            int rest = value % by;

            return rest < 0 ? rest + by : rest;
        }
    }
}
