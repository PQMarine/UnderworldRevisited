#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S QUEST LOG (UWQuestTable): its tasks and the deaths after which it cannot be won.
    /// </summary>
    public sealed class UWQuestTableUw2 : UWQuestTable
    {
        private const int Books = 3;
        private const int Writings = 8;

        /// <summary>The string block that names the worlds, and their numbers in it.</summary>
        private const int Places = 1;
        private const int PrisonTowerName = 77;
        private const int KillornName = 78;
        private const int IceCavernsName = 79;
        private const int TalorusName = 80;
        private const int AcademyName = 81;
        private const int TombName = 82;
        private const int PitsName = 83;
        private const int VoidName = 84;

        /// <summary>The conversations by their string block. Some people have one in the castle or in their own world and
        /// another in the Ethereal Void, where the player meets their dreams.</summary>
        private const int Borne = 3587;
        private const int Garg = 3588;
        private const int Armorer = 3589;
        private const int Bishop = 3590;
        private const int Felix = 3592;
        private const int Janar = 3601;
        private const int Helena = 3609;
        private const int Trystero = 3610;
        private const int TrysteroAtRest = 3611;
        private const int Lethe = 3613;
        private const int Loth = 3616;
        private const int Silanus = 3618;
        private const int Ogri = 3627;
        private const int Mystell = 3628;
        private const int Altara = 3629;
        private const int Wisp = 3632;
        private const int Relk = 3633;
        private const int Thibris = 3634;
        private const int Blackie = 3637;
        private const int Josie = 3638;
        private const int Beauty = 3639;
        private const int Trilkhai = 3643;
        private const int Mokpo = 3656;
        private const int Beatrice = 3657;
        private const int DreamMokpo = 3664;
        private const int DreamMystell = 3666;
        private const int DreamIolo = 3668;
        private const int DreamBlog = 3669;
        private const int Elster = 3672;
        private const int Zoranthus = 3680;
        private const int Zogith = 3681;
        private const int Zaria = 3682;
        private const int Dorstag = 3683;
        private const int Krilner = 3684;
        private const int Blog = 3685;
        private const int Warrior = 3686;
        private const int Fissif = 3712;
        private const int Nystul = 3714;
        private const int Charles = 3715;
        private const int Dupre = 3716;
        private const int Geoffrey = 3717;
        private const int Iolo = 3718;
        private const int Julia = 3719;
        private const int Miranda = 3720;
        private const int Nanna = 3721;
        private const int Nell = 3722;
        private const int Patterson = 3724;
        private const int LadyTory = 3725;
        private const int LordBritish = 3726;
        private const int BliySkup = 3738;
        private const int DataIntegrator = 3739;
        private const int Historian = 3740;
        private const int Futurian = 3741;
        private const int Dialogician = 3743;

        /// <summary>Lord British's speech to the council, the first and the last of its lines.</summary>
        private const int FirstSpeechLine = 11;
        private const int LastSpeechLine = 17;

        /// <summary>The things of the second game's story, by object id: the small gems of the eight worlds, Praecor Loth's
        /// horn, Altara's sceptre and the daemon's bottle.</summary>
        private const int TowerGem = 280;
        private const int KillornGem = 281;
        private const int IceGem = 282;
        private const int TalorusGem = 283;
        private const int AcademyGem = 284;
        private const int TombGem = 285;
        private const int PitsGem = 286;
        private const int VoidGem = 287;
        private const int Horn = UWToolRulesUw2.Horn;
        private const int Sceptre = UWObjectVariantUw2.AltarasRod;
        private const int DaemonBottle = UWDjinnRulesUw2.BottleId;

        /// <summary>The quest numbers the conversations, the deaths and the schedule set. Garg's release stands in the first
        /// of his two until the next talk with him, then in the other.</summary>
        private const int GargReleasedQuest = 0;
        private const int BishopFreeQuest = 1;
        private const int BishopKilledQuest = 3;
        private const int BishopDeadQuest = 4;
        private const int FreemisDeadQuest = 10;
        private const int ListenerDeadQuest = 11;
        public const int DaggerGivenQuest = 15;
        private const int MystellProofQuest = 16;
        private const int SceptreAskedQuest = 26;
        private const int SceptreGivenQuest = 27;
        private const int TalorusFreeQuest = 38;
        private const int MokpoDeadQuest = 53;
        private const int BannerQuest = 55;
        private const int JosieQuest = 61;
        private const int GothaDeadQuest = 64;
        private const int MystellDeadQuest = 66;
        private const int GargTalkedQuest = 67;
        private const int HornShownQuest = 107;
        private const int HourKnownQuest = 110;
        private const int ServantsQuest = 116;
        private const int SpellBookQuest = 120;

        /// <summary>The quest bytes with a bit for each world. The gems and the lines of power count the Tomb and the Pits
        /// the other way round.</summary>
        private const int GemsUsed = 128 + UWTrapRulesUw2.GemsUsedQuestByte;
        private const int WorldsVisited = 128 + UWTrapRulesUw2.WorldsVisitedQuestByte;
        private const int LinesCut = UWPlayerRecordUw2.LinesOfPowerQuest;
        private const int TowerBit = 1;
        private const int KillornBit = 2;
        private const int IceBit = 4;
        private const int TalorusBit = 8;
        private const int AcademyBit = 16;
        private const int PitsGemBit = 32;
        private const int TombGemBit = 64;
        private const int TombLineBit = 32;
        private const int PitsLineBit = 64;
        private const int VoidBit = 128;
        private const int AllGems = 255;

        /// <summary>Stages of the castle's clock: another world was entered, Zoranthus was met, the murderer is
        /// dead.</summary>
        private const int OtherWorldStage = 2;
        private const int ZoranthusMetStage = 11;
        private const int MurdererDeadStage = 13;

        private static readonly UWQuest.Line[] s_none = Array.Empty<UWQuest.Line>();

        public UWQuestTableUw2()
            : base(s_quests, s_deadEnds, s_notedThings)
        {
        }

        /// <summary>Altara before her sceptre is made, which alone cuts the lines of power: she also leaves for good late in
        /// the castle's story. Zoranthus before the first talk, which moves the castle's story on and has no substitute
        /// (Miranda speaks at exactly the eleventh stage), or with the daemon still bottled and no bottle left - he would
        /// replace a lost one, and another lies in the Ethereal Void. The fall of Killorn Keep is none: its gem, its line of
        /// power and the book stay where they are, and the large gem still leads there.</summary>
        private static readonly DeadEnd[] s_deadEnds =
        {
            new DeadEnd("help.quests.dead.altara", facts => !facts.IsSet(UWPlayerRecordUw2.AllLinesCutQuest) && IsSceptreOutOfReach(facts)),
            new DeadEnd("help.quests.dead.zoranthus", facts => facts.IsDead(Zoranthus)
                && ((facts.CastleClock() < ZoranthusMetStage && !HasMetZoranthus(facts)) || IsDaemonOutOfReach(facts)))
        };

        /// <summary>Lord British's speech to the council: his conversation runs through it without a choice and sets the quest
        /// right after.</summary>
        internal override bool IsToldBySave(UWQuestFacts facts, UWQuest.Line line)
        {
            return line.Block == LordBritish && line.Index >= FirstSpeechLine && line.Index <= LastSpeechLine
                && facts.IsSet(UWScheduleRulesUw2.CastleQuest);
        }

        private static bool IsSceptreOutOfReach(UWQuestFacts facts) => facts.IsDead(Altara) && !facts.Exists(Sceptre);

        private static bool HasMetZoranthus(UWQuestFacts facts)
        {
            return facts.HasSpoken(Zoranthus) || facts.IsSet(SceptreAskedQuest) || facts.IsSet(SceptreGivenQuest) || facts.IsRemembered(Zoranthus);
        }

        private static bool IsDaemonOutOfReach(UWQuestFacts facts)
        {
            return !facts.IsSet(UWDjinnRulesUw2.DaemonHeldQuest) && facts.IsDead(Zoranthus) && !facts.Exists(DaemonBottle);
        }

        /// <summary>This world's small gem was had, or has gone into the large one.</summary>
        private static bool HadGem(UWQuestFacts facts, int gem, int bit) => facts.Had(gem) || facts.HasBit(GemsUsed, bit);

        private static UWQuest.Line World(int name) => new UWQuest.Line(Places, name);

        /// <summary>A world's small gem, under the world's name: listed once a line of that world has told of it or it was
        /// had.</summary>
        private static UWQuest.Part Gem(int worldName, int gem, int bit, params UWQuest.Line[] lines)
        {
            return new UWQuest.Part(new[] { gem }, lines, facts => facts.Had(gem), facts => facts.HasBit(GemsUsed, bit), World(worldName),
                goneTextId: "help.quests.joined");
        }

        /// <summary>A world's line of power, no object: listed once it is cut, as Miranda reads them out.</summary>
        private static UWQuest.Part PowerLine(int worldName, int bit)
        {
            return new UWQuest.Part(Array.Empty<int>(), s_none, null, facts => facts.HasBit(LinesCut, bit), World(worldName),
                goneTextId: "help.quests.severed");
        }

        private static readonly int[] s_notedThings =
        {
            TowerGem, KillornGem, IceGem, TalorusGem, AcademyGem, TombGem, PitsGem, VoidGem, Horn, Sceptre
        };

        /// <summary>
        /// The tasks, written as the first game's are (UWQuestTableUw1): first the castle and the Guardian, then the worlds,
        /// then what people ask on the side.
        /// </summary>
        private static readonly UWQuest[] s_quests =
        {
            new UWQuest("quest.council",
                s_none,
                // The speech itself too, for one who goes there without a word from the others.
                UWQuest.Join(UWQuest.Of(Books, 9), UWQuest.Of(Nystul, 9), UWQuest.Of(Miranda, 9), UWQuest.Of(Nanna, 12),
                    UWQuest.Of(Nell, 7), UWQuest.Of(LordBritish, 11)),
                s_none,
                facts => facts.IsSet(UWScheduleRulesUw2.CastleQuest),
                null),
            new UWQuest("quest.gem",
                s_none,
                UWQuest.Of(LordBritish, 11, 16, 17),
                UWQuest.Of(Nystul, 153, 156),
                // Open to the last: only the ending breaks the gem, and the game ends with it.
                null,
                null),
            new UWQuest("quest.sewers",
                s_none,
                UWQuest.Join(UWQuest.Of(Dupre, 44), UWQuest.Of(Iolo, 54)),
                UWQuest.Join(UWQuest.Of(Dupre, 48), UWQuest.Of(Iolo, 58), UWQuest.Of(Nystul, 109, 113)),
                facts => facts.CastleClock() >= OtherWorldStage,
                null),
            new UWQuest("quest.gems",
                s_none,
                UWQuest.Join(UWQuest.Of(Nystul, 130), UWQuest.Of(Books, 33, 38), UWQuest.Of(Borne, 100), UWQuest.Of(Josie, 48),
                    UWQuest.Of(Historian, 57)),
                UWQuest.Join(UWQuest.Of(Bishop, 88), UWQuest.Of(Nystul, 133, 139, 211, 223, 226, 228, 159),
                    UWQuest.Of(Miranda, 68), UWQuest.Of(Relk, 33, 36, 46), UWQuest.Of(Historian, 89, 91)),
                facts => facts.QuestNumber(GemsUsed) == AllGems,
                null,
                Gem(PrisonTowerName, TowerGem, TowerBit, UWQuest.Join(UWQuest.Of(Books, 33), UWQuest.Of(Borne, 100), UWQuest.Of(Bishop, 88))),
                Gem(KillornName, KillornGem, KillornBit, UWQuest.Join(UWQuest.Of(Josie, 48), UWQuest.Of(Books, 38))),
                // Nobody tells of those of the Ice Caverns, the Academy and the Tomb.
                Gem(IceCavernsName, IceGem, IceBit),
                Gem(TalorusName, TalorusGem, TalorusBit, UWQuest.Of(Historian, 57)),
                Gem(AcademyName, AcademyGem, AcademyBit),
                Gem(PitsName, PitsGem, PitsGemBit, UWQuest.Join(UWQuest.Of(Krilner, 47), UWQuest.Of(Warrior, 112), UWQuest.Of(Dorstag, 24))),
                Gem(TombName, TombGem, TombGemBit),
                Gem(VoidName, VoidGem, VoidBit, UWQuest.Of(DreamBlog, 21))),
            new UWQuest("quest.lady",
                s_none,
                UWQuest.Of(Bishop, 72),
                s_none,
                facts => facts.IsSet(DaggerGivenQuest) || facts.Seen(Altara, 169),
                facts => facts.IsDead(Altara)),
            new UWQuest("quest.listener",
                s_none,
                UWQuest.Of(Altara, 169, 172, 175, 178),
                UWQuest.Of(Altara, 186),
                facts => facts.IsSet(ListenerDeadQuest),
                facts => facts.IsDead(Altara) && !facts.IsSet(DaggerGivenQuest)),
            new UWQuest("quest.pearl",
                s_none,
                UWQuest.Of(Altara, 191, 194),
                UWQuest.Of(Altara, 197, 200, 227, 204),
                facts => facts.Exists(Sceptre) || facts.IsSet(UWPlayerRecordUw2.AllLinesCutQuest),
                facts => IsSceptreOutOfReach(facts)),
            new UWQuest("quest.lines",
                s_none,
                UWQuest.Of(Altara, 206, 209),
                UWQuest.Of(Altara, 224, 229, 241),
                facts => facts.IsSet(UWPlayerRecordUw2.AllLinesCutQuest),
                null,
                PowerLine(PrisonTowerName, TowerBit),
                PowerLine(KillornName, KillornBit),
                PowerLine(IceCavernsName, IceBit),
                PowerLine(TalorusName, TalorusBit),
                PowerLine(AcademyName, AcademyBit),
                PowerLine(PitsName, PitsLineBit),
                PowerLine(TombName, TombLineBit),
                PowerLine(VoidName, VoidBit)),
            new UWQuest("quest.tory",
                s_none,
                UWQuest.Join(UWQuest.Of(LordBritish, 61, 62), UWQuest.Of(Nanna, 106), UWQuest.Of(Dupre, 80, 81),
                    UWQuest.Of(Geoffrey, 56), UWQuest.Of(Miranda, 86), UWQuest.Of(Charles, 98), UWQuest.Of(Julia, 34)),
                UWQuest.Join(UWQuest.Of(Geoffrey, 62, 63), UWQuest.Of(Miranda, 90, 91), UWQuest.Of(LordBritish, 63),
                    UWQuest.Of(Miranda, 97), UWQuest.Of(Charles, 101)),
                facts => facts.IsDead(Patterson) || facts.CastleClock() >= MurdererDeadStage,
                null),
            new UWQuest("quest.spell",
                s_none,
                UWQuest.Of(Nystul, 249, 252),
                UWQuest.Join(UWQuest.Of(Nystul, 129, 142, 144, 147, 85, 21, 24), UWQuest.Of(Miranda, 38),
                    UWQuest.Of(Blackie, 42, 43, 44), UWQuest.Of(Books, 39, 50)),
                facts => facts.IsSet(SpellBookQuest),
                null),
            new UWQuest("quest.horn",
                s_none,
                UWQuest.Join(UWQuest.Of(Thibris, 37), UWQuest.Of(Lethe, 29), UWQuest.Of(Silanus, 22, 33),
                    UWQuest.Of(Nystul, 155, 14)),
                UWQuest.Join(UWQuest.Of(Thibris, 41, 42), UWQuest.Of(Silanus, 36, 48, 52, 58, 62), UWQuest.Of(Loth, 51, 52),
                    UWQuest.Of(Miranda, 101, 23, 27), UWQuest.Of(Writings, 217)),
                facts => facts.Had(Horn) || facts.IsSet(HornShownQuest),
                null),
            new UWQuest("quest.breath",
                s_none,
                UWQuest.Of(Nystul, 158),
                UWQuest.Join(UWQuest.Of(Zoranthus, 90, 93, 97, 101, 105, 108, 68, 71, 87), UWQuest.Of(Books, 42),
                    UWQuest.Of(Beatrice, 76, 79), UWQuest.Of(DreamIolo, 35), UWQuest.Of(DreamMystell, 8, 9),
                    UWQuest.Of(Nystul, 157)),
                facts => facts.IsSet(UWDjinnRulesUw2.DaemonHeldQuest),
                facts => IsDaemonOutOfReach(facts)),
            new UWQuest("quest.zoranthus",
                s_none,
                UWQuest.Join(UWQuest.Of(Books, 35), UWQuest.Of(Zogith, 77), UWQuest.Of(Zaria, 27), UWQuest.Of(Warrior, 95, 131)),
                s_none,
                facts => HasMetZoranthus(facts),
                facts => facts.IsDead(Zoranthus)),
            new UWQuest("quest.seeker",
                s_none,
                UWQuest.Of(Zoranthus, 49),
                UWQuest.Join(UWQuest.Of(Zoranthus, 53, 72, 79, 85), UWQuest.Of(DreamIolo, 34), UWQuest.Of(Mokpo, 79)),
                facts => facts.IsSet(SceptreGivenQuest),
                facts => facts.IsDead(Zoranthus)),
            new UWQuest("quest.hour",
                s_none,
                UWQuest.Of(Nystul, 160, 168, 177),
                UWQuest.Join(UWQuest.Of(Nell, 51, 48, 49, 43), UWQuest.Of(Fissif, 64)),
                facts => facts.IsSet(HourKnownQuest),
                null),
            new UWQuest("quest.mors",
                s_none,
                UWQuest.Of(Nystul, 13),
                UWQuest.Of(LordBritish, 22),
                facts => facts.IsSet(GothaDeadQuest),
                null),
            new UWQuest("quest.bishop",
                s_none,
                UWQuest.Of(Bishop, 22, 25, 40, 43),
                UWQuest.Join(UWQuest.Of(Bishop, 35, 47, 52, 62, 73, 76, 79), UWQuest.Of(Borne, 53, 61, 68, 69, 78, 95),
                    UWQuest.Of(Armorer, 113), UWQuest.Of(Felix, 65, 69, 75)),
                facts => facts.IsSet(BishopFreeQuest),
                facts => facts.IsSet(BishopKilledQuest) || facts.IsSet(BishopDeadQuest)),
            new UWQuest("quest.dorstag",
                s_none,
                UWQuest.Join(UWQuest.Of(Krilner, 47), UWQuest.Of(Warrior, 112), UWQuest.Of(Dorstag, 24, 45)),
                UWQuest.Join(UWQuest.Of(Zoranthus, 17), UWQuest.Of(Dorstag, 13, 43, 51, 52, 56), UWQuest.Of(Krilner, 50, 52, 32),
                    UWQuest.Of(Blog, 41, 55, 138, 162)),
                facts => HadGem(facts, PitsGem, PitsGemBit),
                null),
            new UWQuest("quest.talorus",
                s_none,
                UWQuest.Of(Historian, 70, 73),
                UWQuest.Join(UWQuest.Of(Historian, 45, 64, 67, 78, 84, 87),
                    UWQuest.Of(Futurian, 51, 32, 40, 43, 46, 54, 58, 80, 81, 94),
                    UWQuest.Of(DataIntegrator, 44, 45, 48, 55, 60, 64), UWQuest.Of(Dialogician, 53, 59), UWQuest.Of(Books, 97, 98),
                    UWQuest.Of(BliySkup, 28)),
                facts => facts.IsSet(TalorusFreeQuest),
                null),
            new UWQuest("quest.exam",
                s_none,
                UWQuest.Of(Elster, 24, 29, 36, 71),
                UWQuest.Join(UWQuest.Of(Elster, 86, 89), UWQuest.Of(Books, 132, 133, 134),
                    UWQuest.Of(Writings, 173, 174, 175, 176, 177, 178, 179, 180, 182, 183)),
                facts => HadGem(facts, AcademyGem, AcademyBit),
                null),
            new UWQuest("quest.shrine",
                s_none,
                UWQuest.Join(UWQuest.Of(DreamIolo, 16, 19, 33), UWQuest.Of(DreamMokpo, 45)),
                UWQuest.Join(UWQuest.Of(DreamMokpo, 42, 58, 61, 72), UWQuest.Of(DreamBlog, 20, 21, 64), UWQuest.Of(Mokpo, 15, 78),
                    UWQuest.Of(Writings, 246)),
                // Its own stones tell: a second gem of the Void lies elsewhere.
                facts => facts.Seen(Writings, 246) || facts.HasBit(GemsUsed, VoidBit),
                null),
            new UWQuest("quest.servants",
                s_none,
                UWQuest.Join(UWQuest.Of(Nanna, 78, 54, 83, 84, 41), UWQuest.Of(Charles, 21, 37, 43), UWQuest.Of(Nell, 25, 30, 36),
                    UWQuest.Of(Nystul, 15), UWQuest.Of(LordBritish, 73)),
                UWQuest.Join(UWQuest.Of(Nanna, 48, 51, 64, 73, 53), UWQuest.Of(Nystul, 20), UWQuest.Of(Miranda, 67),
                    UWQuest.Of(LordBritish, 85, 95, 94), UWQuest.Of(Charles, 9), UWQuest.Of(Nell, 9)),
                facts => facts.IsSet(ServantsQuest),
                null),
            new UWQuest("quest.water",
                s_none,
                UWQuest.Join(UWQuest.Of(Charles, 68, 72, 73), UWQuest.Of(Miranda, 69)),
                UWQuest.Join(UWQuest.Of(Charles, 75, 79), UWQuest.Of(Dupre, 54, 74, 63, 96), UWQuest.Of(LadyTory, 64)),
                // The large gem opened on the Ice Caverns lets their water in.
                facts => facts.HasBit(WorldsVisited, IceBit),
                null),
            new UWQuest("quest.freemis",
                s_none,
                UWQuest.Of(Felix, 82, 86, 92),
                UWQuest.Of(Felix, 89, 18, 96, 94, 9),
                facts => facts.IsSet(FreemisDeadQuest),
                facts => facts.IsDead(Felix)),
            new UWQuest("quest.garg",
                s_none,
                UWQuest.Of(Garg, 45, 57),
                UWQuest.Join(UWQuest.Of(Garg, 33, 39, 54, 55, 62), UWQuest.Of(Borne, 105, 110), UWQuest.Of(Janar, 85, 92)),
                facts => facts.IsSet(GargReleasedQuest) || facts.IsSet(GargTalkedQuest),
                facts => facts.IsDead(Garg)),
            new UWQuest("quest.mystell",
                s_none,
                UWQuest.Of(Mystell, 69),
                UWQuest.Of(Mystell, 20, 65, 73, 76, 86, 90, 91),
                facts => facts.IsSet(MystellProofQuest),
                facts => facts.IsSet(MystellDeadQuest) || facts.IsDead(Mystell) || facts.IsDead(Altara)
                    || facts.IsSet(ListenerDeadQuest)),
            new UWQuest("quest.relk",
                UWQuest.Of(Altara, 246),
                UWQuest.Of(Altara, 267, 261),
                UWQuest.Of(Altara, 261),
                facts => facts.IsDead(Altara)),
            new UWQuest("quest.banner",
                s_none,
                UWQuest.Of(Ogri, 48),
                UWQuest.Join(UWQuest.Of(Ogri, 63, 67, 73, 76, 79), UWQuest.Of(Thibris, 32, 55)),
                facts => facts.IsSet(BannerQuest),
                facts => facts.IsDead(Ogri)),
            new UWQuest("quest.trilkhai",
                UWQuest.Of(Blackie, 25),
                UWQuest.Join(UWQuest.Of(Blackie, 29, 35, 38, 40), UWQuest.Of(Trilkhai, 5), UWQuest.Of(Josie, 28),
                    UWQuest.Of(Wisp, 44)),
                UWQuest.Of(Blackie, 40),
                facts => facts.IsDead(Blackie)),
            new UWQuest("quest.josie",
                s_none,
                UWQuest.Join(UWQuest.Of(Josie, 33), UWQuest.Of(Beauty, 28)),
                UWQuest.Join(UWQuest.Of(Josie, 36, 41), UWQuest.Of(Beauty, 27)),
                facts => facts.IsSet(JosieQuest),
                facts => facts.IsDead(Josie)),
            new UWQuest("quest.helena",
                UWQuest.Of(Helena, 38, 41),
                UWQuest.Join(UWQuest.Of(Helena, 70, 35, 46, 50), UWQuest.Of(Loth, 54)),
                UWQuest.Of(Loth, 54),
                facts => facts.IsSet(UWLevelHacksUw2.LothDeadQuest)),
            new UWQuest("quest.trystero",
                s_none,
                UWQuest.Of(Trystero, 21, 10),
                UWQuest.Of(Trystero, 15, 18, 24, 33),
                facts => facts.IsAlive(TrysteroAtRest) || facts.Seen(Trystero, 33),
                facts => facts.IsDead(Trystero) && facts.IsDead(TrysteroAtRest)),
            new UWQuest("quest.beatrice",
                s_none,
                UWQuest.Of(Beatrice, 85, 90, 93),
                UWQuest.Of(Beatrice, 82, 54, 61, 64, 70, 73, 4),
                facts => facts.IsSet(UWPlayerRecordUw2.IceLineCutQuest) || facts.HasBit(LinesCut, IceBit),
                null),
            new UWQuest("quest.flam",
                UWQuest.Of(Zogith, 36, 50),
                UWQuest.Of(Zogith, 32, 61, 39, 42, 43),
                UWQuest.Of(Zogith, 39),
                facts => facts.IsDead(Zogith)),
            new UWQuest("quest.mokpo",
                UWQuest.Of(Mokpo, 31, 94, 21, 91),
                UWQuest.Of(Mokpo, 115, 62, 66, 70, 73, 99, 101, 108, 11),
                UWQuest.Of(Mokpo, 99, 108),
                facts => facts.IsSet(MokpoDeadQuest) || facts.IsDead(Mokpo))
        };
    }
}
