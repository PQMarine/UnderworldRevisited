#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S QUEST LOG (UWQuestTable): its tasks, the deaths after which it cannot be won, and its dreams.
    /// </summary>
    public sealed class UWQuestTableUw1 : UWQuestTable
    {
        /// <summary>The first and the last string block of the dreams (cutscenes 0x18 to 0x21).</summary>
        private const int FirstDream = UWQuestLog.FirstCutsceneBlock + UWSleepRules.FirstDreamCutscene;
        private const int LastDream = 0xC21;

        /// <summary>The cutscenes by their speech's string block: the opening, Tyball's end, Arial freed and
        /// Garamon's dreams.</summary>
        private const int Opening = 0xC00;
        private const int TyballsEnd = 0xC02;
        private const int ArialFree = 0xC03;
        private const int TalismanDream = 0xC19;
        private const int BonesDream = 0xC1A;
        private const int BurialDream = 0xC1B;
        private const int BrotherDream = 0xC1D;
        private const int HasteDream = 0xC1E;
        private const int TyballDream = 0xC21;

        private const int Books = 3;
        private const int Writings = 8;
        private const int CrystalBalls = UWGameData.LevelMessageBlock;

        /// <summary>The conversations by their string block.</summary>
        private const int Corby = 3585;
        private const int Shak = 3586;
        private const int Goldthirst = 3587;
        private const int Shanklick = 3588;
        private const int Eyesnack = 3589;
        private const int Marrowsuck = 3590;
        private const int Ketchaval = 3591;
        private const int Vernix = 3593;
        private const int Lanugo = 3594;
        private const int Dorna = 3596;
        private const int Morlock = 3597;
        private const int Owl = 3598;
        private const int Ishtass = 3600;
        private const int Sethar = 3601;
        private const int Lakshi = 3602;
        private const int Hagbard = 3603;
        private const int Golem = 3606;
        private const int Judy = 3607;
        private const int Garamon = 3611;
        private const int Zak = 3612;
        private const int Brawnclan = 3672;
        private const int Hewstone = 3673;
        private const int Ironwit = 3674;
        private const int HeadBandit = 3697;
        private const int Linnet = 3721;
        private const int Derek = 3722;
        private const int Trisch = 3723;
        private const int Ree = 3724;
        private const int Feznor = 3725;
        private const int Biden = 3727;
        private const int Rawstag = 3728;
        private const int Doris = 3730;
        private const int Anjor = 3745;
        private const int Kneenibble = 3746;
        private const int Delanrey = 3768;
        private const int Nilpont = 3769;
        private const int Illomo = 3771;
        private const int Gralwart = 3772;
        private const int Bronus = 3774;
        private const int Ranthru = 3775;
        private const int Fyrgen = 3776;
        private const int Louvnon = 3777;
        private const int Dominus = 3778;
        private const int Cardon = 3792;
        private const int OuterGuard = 3793;
        private const int Naruto = 3794;
        private const int Dantes = 3795;
        private const int Kallistan = 3796;
        private const int Bolinard = 3798;
        private const int Smonden = 3799;
        private const int Gurstang = 3801;
        private const int Griffle = 3802;
        private const int InnerGuard = 3803;
        private const int WestGuard = 3804;
        private const int Imp = 3805;
        private const int SouthGuard = 3806;
        private const int Tyball = 3815;
        private const int Carasso = 3816;
        private const int MountainFolk = 3860;
        private const int GrayLizardman = 3865;
        private const int Outcast = 3866;
        private const int Seer = 3879;

        /// <summary>The things of the first game's story, by object id: the Talismans, the parts of the Key of Infinity and what two
        /// of them make.</summary>
        private const int Sword = 10;
        private const int Ring = 54;
        private const int Shield = 55;
        private const int Taper = 147;
        private const int LitTaper = 151;
        private const int Cup = 174;
        private const int Wine = 191;
        private const int KeyOfTruth = UWObjectIds.KeyOfTruth;
        private const int KeyOfLove = 226;
        private const int KeyOfCourage = 227;
        private const int KeyTruthCourage = 228;
        private const int KeyLoveCourage = 229;
        private const int KeyTruthLove = 230;
        private const int KeyOfInfinity = 231;
        private const int Standard = 287;
        private const int BookOfHonesty = 310;

        /// <summary>The Knights' quest byte (conversation 12): 3 with the writ of Lorne brought, 4 with the golden plate.</summary>
        private const int KnightsQuestFlag = 32;
        private const int KnightsWritBrought = 3;
        private const int KnightsPlateBrought = 4;

        private static readonly UWQuest.Line[] s_none = Array.Empty<UWQuest.Line>();

        public UWQuestTableUw1()
            : base(s_quests, s_deadEnds, s_notedThings)
        {
        }

        internal override bool IsDream(int block) => block >= FirstDream && block <= LastDream;

        /// <summary>The dreams by quest flag 37 (UWSleepRules.WasDreamt). One skipped counts too, as the opening does.</summary>
        internal override bool IsToldBySave(UWQuestFacts facts, UWQuest.Line line)
        {
            int stage = line.Block - FirstDream;

            return stage >= 0 && stage < UWSleepRules.ShownDreamCount
                && UWSleepRules.WasDreamt(facts.Quest(UWPlayerRecordUw1.DreamQuestFlag), stage, facts.IsDead(Tyball));
        }

        /// <summary>Only Judy's conversation makes the Key of Love, none lies in the levels.</summary>
        private static bool IsKeyOfLoveMade(UWQuestFacts facts)
        {
            return facts.Seen(Judy, 69) || facts.IsVolcanoOpen() || facts.Exists(KeyOfLove, KeyLoveCourage, KeyTruthLove, KeyOfInfinity);
        }

        /// <summary>The player has had the Key of Love: it appears out in the lava, and Judy does not say so.</summary>
        private static bool HadKeyOfLove(UWQuestFacts facts)
        {
            return facts.Had(KeyOfLove) || facts.IsVolcanoOpen() || facts.Exists(KeyLoveCourage, KeyTruthLove, KeyOfInfinity);
        }

        private static bool HadKeyOfCourage(UWQuestFacts facts)
        {
            return facts.Had(KeyOfCourage, KeyTruthCourage, KeyLoveCourage, KeyOfInfinity) || facts.IsVolcanoOpen();
        }

        /// <summary>Only Shak's conversation makes the sword out of its halves, none lies in the levels.</summary>
        private static bool IsSwordWhole(UWQuestFacts facts) => facts.Seen(Shak, 61, 124) || facts.Exists(Sword);

        /// <summary>Judy before the Key of Love, Shak before the sword is whole (not when a Talisman burned unnoted, it may have
        /// been the sword), Garamon's ghost while Talismans are left - his death takes their end from them (UWSpecialDeaths), and
        /// his bones are used up.</summary>
        private static readonly DeadEnd[] s_deadEnds =
        {
            EndsGame("help.quests.dead.judy", facts => facts.IsDead(Judy) && !IsKeyOfLoveMade(facts)),
            EndsGame("help.quests.dead.shak", facts => facts.IsDead(Shak) && !IsSwordWhole(facts) && !facts.HasBurnedUnnoted()),
            EndsGame("help.quests.dead.garamon", facts => facts.Story().GaramonBuried && !facts.Story().TalismansDestroyable)
        };

        /// <summary>A death that ends the game only while Talismans are left: once all have burned nobody is needed any
        /// more.</summary>
        private static DeadEnd EndsGame(string textId, Func<UWQuestFacts, bool> isReached)
        {
            return new DeadEnd(textId, facts => facts.TalismansLeft() > 0 && isReached(facts));
        }

        private static bool CannotBeWon(UWQuestFacts facts)
        {
            foreach (DeadEnd end in s_deadEnds)
                if (end.IsReached(facts))
                    return true;

            return false;
        }

        /// <summary>A Talisman: known by the name only the Lore check or a line gives it, and burned in the volcano in the
        /// end.</summary>
        private static UWQuest.Part Talisman(int nameString, int[] objectIds, UWQuest.Line[] lines, Func<UWQuestFacts, bool>? isPlainlyFound = null)
        {
            return new UWQuest.Part(objectIds, lines, isPlainlyFound, facts => facts.HasBurned(objectIds),
                new UWQuest.Line(UWTalismans.NameStringBlock, nameString), needsLore: true, opensEntry: true);
        }

        /// <summary>A part of the Key of Infinity, a thing under its object's own name. The lines that name it do not make the
        /// entry appear.</summary>
        private static UWQuest.Part Key(int objectId, Func<UWQuestFacts, bool> isPlainlyFound, params UWQuest.Line[] lines)
        {
            return new UWQuest.Part(new[] { objectId }, lines, isPlainlyFound);
        }

        private static readonly int[] s_notedThings =
        {
            Sword, Ring, Shield, Taper, LitTaper, Cup, Wine, KeyOfLove, KeyOfCourage, KeyTruthCourage, KeyLoveCourage, KeyTruthLove,
            KeyOfInfinity, Standard, BookOfHonesty
        };

        /// <summary>
        /// The tasks, each with the lines it stands with from the start, those that make it appear and those that only
        /// add to it. A title tells no more than each of the lines that make its entry appear: one that would be told too much
        /// by it only adds (the head bandit's stolen candles to the Taper of Sacrifice). The ways to a place stand with the
        /// task that needs them: the Maze of Silas and the lever door with the Knights' plate, the Puzzle of the Bullfrog with
        /// Garamon's grave.
        ///
        /// After the lines: when the task is done, and when it no longer can be. A line that decides it is only said on the way
        /// that takes the thing or hands out the reward, and is quoted too where it stands without a placeholder. The rows
        /// without lines from the start and with closing lines in place of the question are those whose end the save does not
        /// tell; nothing at all tells when the tombs are cleansed. Only these the player may tick off (UWQuest.MayTick).
        /// </summary>
        private static readonly UWQuest[] s_quests =
        {
            new UWQuest("quest.arial",
                UWQuest.Of(Opening, 36, 38),
                UWQuest.Join(UWQuest.Of(Outcast, 6, 10), UWQuest.Of(Hagbard, 18, 19), UWQuest.Of(MountainFolk, 8),
                    UWQuest.Of(Brawnclan, 7), UWQuest.Of(Shanklick, 26, 27, 96, 99), UWQuest.Of(Linnet, 14, 15, 16, 27),
                    UWQuest.Of(Ree, 26), UWQuest.Of(Seer, 16), UWQuest.Of(Tyball, 7, 8)),
                s_none,
                facts => facts.IsArialFree(),
                null),
            new UWQuest("quest.wizard",
                s_none,
                UWQuest.Join(UWQuest.Of(Shanklick, 96, 99), UWQuest.Of(Ree, 26), UWQuest.Of(Illomo, 39),
                    UWQuest.Of(Cardon, 20), UWQuest.Of(Naruto, 23), UWQuest.Of(Dantes, 35, 38), UWQuest.Of(Griffle, 8),
                    UWQuest.Of(BrotherDream, 1, 2, 3, 4)),
                UWQuest.Join(UWQuest.Of(Ree, 30), UWQuest.Of(Griffle, 11, 33), UWQuest.Of(Gurstang, 19),
                    UWQuest.Of(Lakshi, 31), UWQuest.Of(HasteDream, 1), UWQuest.Of(TyballDream, 2)),
                facts => facts.IsDead(Tyball),
                null),
            new UWQuest("quest.medallion",
                s_none,
                UWQuest.Join(UWQuest.Of(Cardon, 26, 28), UWQuest.Of(OuterGuard, 2, 5, 9), UWQuest.Of(InnerGuard, 2, 9),
                    UWQuest.Of(SouthGuard, 6)),
                UWQuest.Join(UWQuest.Of(OuterGuard, 11), UWQuest.Of(InnerGuard, 11), UWQuest.Of(WestGuard, 10),
                    UWQuest.Of(SouthGuard, 8)),
                facts => facts.Seen(OuterGuard, 11) || facts.Seen(InnerGuard, 11)
                    || facts.Seen(WestGuard, 10) || facts.Seen(SouthGuard, 8) || facts.IsDead(Tyball),
                null),
            new UWQuest("quest.maze",
                s_none,
                UWQuest.Join(UWQuest.Of(Naruto, 5, 9), UWQuest.Of(Imp, 29)),
                UWQuest.Of(Imp, 6, 19, 43, 55),
                facts => facts.HasSpoken(Tyball) || facts.IsDead(Tyball),
                null),
            new UWQuest("quest.orb",
                s_none,
                UWQuest.Join(UWQuest.Of(Seer, 18), UWQuest.Of(Cardon, 23), UWQuest.Of(Naruto, 17, 20)),
                UWQuest.Of(Naruto, 26, 29, 31, 40),
                facts => facts.Story().OrbDestroyed,
                null),
            new UWQuest("quest.bones",
                s_none,
                UWQuest.Of(BonesDream, 6, 7, 8),
                UWQuest.Join(UWQuest.Of(BurialDream, 4), UWQuest.Of(Feznor, 15, 21), UWQuest.Of(Shanklick, 118),
                    UWQuest.Of(Books, 113)),
                facts => facts.Story().GaramonBuried,
                null),
            new UWQuest("quest.demon",
                s_none,
                UWQuest.Join(UWQuest.Of(Fyrgen, 2, 6, 9, 12), UWQuest.Of(Tyball, 8), UWQuest.Of(TyballsEnd, 2, 10, 12),
                    UWQuest.Of(ArialFree, 1, 3), UWQuest.Of(BonesDream, 3), UWQuest.Of(Garamon, 2)),
                UWQuest.Join(UWQuest.Of(BonesDream, 5), UWQuest.Of(Garamon, 5, 7, 13, 22, 29, 30, 37, 38, 44),
                    UWQuest.Of(Carasso, 15)),
                // The crystal ball on level 1, 58/13: the green path is the way through the Void.
                new UWQuest.LateLines(facts => facts.IsInVoid(), UWQuest.Of(CrystalBalls, 2)),
                // Open to the last: only the green moongate of the Void ends it, and the game with it.
                null,
                facts => CannotBeWon(facts)),
            new UWQuest("quest.infinity",
                s_none,
                UWQuest.Join(UWQuest.Of(Garamon, 47), UWQuest.Of(Smonden, 18)),
                UWQuest.Of(Carasso, 18, 28),
                facts => facts.Had(KeyOfInfinity) || facts.IsVolcanoOpen(),
                null,
                Key(KeyOfTruth, facts => facts.Story().KeyOfTruthGiven, UWQuest.Join(UWQuest.Of(Illomo, 27, 39, 60), UWQuest.Of(Gurstang, 5, 22))),
                // Nobody names it, only the key itself.
                Key(KeyOfLove, facts => HadKeyOfLove(facts)),
                Key(KeyOfCourage, facts => HadKeyOfCourage(facts), UWQuest.Of(Smonden, 5, 27, 30))),
            new UWQuest("quest.truth",
                s_none,
                UWQuest.Join(UWQuest.Of(Illomo, 27, 29, 39), UWQuest.Of(Gurstang, 5, 8, 9)),
                UWQuest.Join(UWQuest.Of(Illomo, 33, 35, 57), UWQuest.Of(Books, 172)),
                facts => facts.Story().KeyOfTruthGiven,
                null),
            new UWQuest("quest.courage",
                s_none,
                UWQuest.Of(Smonden, 5, 27, 30),
                UWQuest.Join(UWQuest.Of(Smonden, 8, 10, 18), UWQuest.Of(Writings, 147)),
                facts => HadKeyOfCourage(facts),
                null),
            new UWQuest("quest.judy",
                s_none,
                UWQuest.Of(Judy, 9, 13, 33),
                UWQuest.Join(UWQuest.Of(Judy, 14, 36, 39, 53, 69), UWQuest.Of(Bolinard, 18), UWQuest.Of(Writings, 146)),
                facts => HadKeyOfLove(facts),
                facts => facts.IsDead(Judy) && !IsKeyOfLoveMade(facts)),
            new UWQuest("quest.talismans",
                s_none,
                UWQuest.Join(UWQuest.Of(TalismanDream, 2, 3), UWQuest.Of(Corby, 20), UWQuest.Of(Shak, 50),
                    UWQuest.Of(Vernix, 45), UWQuest.Of(Dorna, 38, 58), UWQuest.Of(HeadBandit, 45), UWQuest.Of(Trisch, 13),
                    UWQuest.Of(Garamon, 38, 44)),
                UWQuest.Of(Corby, 16),
                facts => facts.TalismansLeft() == 0,
                facts => CannotBeWon(facts),
                Talisman(262, new[] { BookOfHonesty }, UWQuest.Join(UWQuest.Of(Books, 173), UWQuest.Of(Dorna, 58), UWQuest.Of(Morlock, 49, 78), UWQuest.Of(Dominus, 41))),
                Talisman(263, new[] { Taper, LitTaper }, UWQuest.Join(UWQuest.Of(Dorna, 58, 59, 60), UWQuest.Of(Trisch, 12, 13, 35, 60), UWQuest.Of(Dominus, 37, 38))),
                Talisman(265, new[] { Wine }, UWQuest.Join(UWQuest.Of(Dorna, 58), UWQuest.Of(Owl, 36, 39, 58, 61), UWQuest.Of(Dominus, 40))),
                Talisman(266, new[] { Standard }, UWQuest.Join(UWQuest.Of(Dorna, 58, 59, 60, 99), UWQuest.Of(Trisch, 13), UWQuest.Of(Dominus, 42))),
                Talisman(267, new[] { Shield }, UWQuest.Join(UWQuest.Of(Shak, 53, 68, 69), UWQuest.Of(Dorna, 58), UWQuest.Of(Golem, 2, 10, 16), UWQuest.Of(Dominus, 36))),
                // Only Mardin's song brings the cup: whoever has it knows what it is.
                Talisman(268, new[] { Cup }, UWQuest.Join(UWQuest.Of(Dorna, 58), UWQuest.Of(Dominus, 39)), facts => facts.Story().CupOfWonderFound),
                Talisman(269, new[] { Sword }, UWQuest.Join(UWQuest.Of(Shak, 57), UWQuest.Of(Dorna, 58), UWQuest.Of(HeadBandit, 45), UWQuest.Of(Dominus, 34))),
                Talisman(270, new[] { Ring }, UWQuest.Join(UWQuest.Of(Dorna, 58), UWQuest.Of(Derek, 22), UWQuest.Of(Dominus, 35)))),
            new UWQuest("quest.caliburn",
                s_none,
                UWQuest.Join(UWQuest.Of(HeadBandit, 45), UWQuest.Of(Shak, 57, 59, 25, 112, 83, 61), UWQuest.Of(Dominus, 34)),
                UWQuest.Join(UWQuest.Of(Ishtass, 27, 37, 66), UWQuest.Of(Shanklick, 114, 118), UWQuest.Of(Books, 67),
                    UWQuest.Of(Writings, 142), UWQuest.Of(Shak, 124)),
                facts => IsSwordWhole(facts),
                facts => facts.IsDead(Shak)),
            new UWQuest("quest.golem",
                s_none,
                UWQuest.Join(UWQuest.Of(Nilpont, 8, 9), UWQuest.Of(Ree, 12, 19), UWQuest.Of(Golem, 7, 10)),
                UWQuest.Join(UWQuest.Of(Ree, 21), UWQuest.Of(Shak, 53), UWQuest.Of(Golem, 16)),
                facts => facts.Had(Shield) || facts.Seen(Golem, 2, 16),
                null),
            new UWQuest("quest.taper",
                s_none,
                UWQuest.Join(UWQuest.Of(Trisch, 13, 60, 61), UWQuest.Of(Dorna, 59, 60)),
                UWQuest.Join(UWQuest.Of(Trisch, 27, 56, 63, 39), UWQuest.Of(HeadBandit, 40), UWQuest.Of(Delanrey, 8),
                    UWQuest.Of(Zak, 45)),
                facts => facts.Had(Taper, LitTaper),
                null),
            new UWQuest("quest.murgo",
                UWQuest.Of(Owl, 29, 39),
                UWQuest.Join(UWQuest.Of(Owl, 36, 58), UWQuest.Of(HeadBandit, 33, 37), UWQuest.Of(GrayLizardman, 26)),
                UWQuest.Of(Owl, 58),
                facts => facts.IsDead(Owl)),
            new UWQuest("quest.morlock",
                UWQuest.Of(Bronus, 2),
                UWQuest.Join(UWQuest.Of(Bronus, 10, 13, 26), UWQuest.Of(Morlock, 7, 11, 49, 52, 59, 76, 78, 16)),
                UWQuest.Of(Morlock, 16),
                facts => facts.IsDead(Morlock) || facts.Seen(Bronus, 26)),
            new UWQuest("quest.song",
                s_none,
                UWQuest.Of(Eyesnack, 28),
                UWQuest.Of(Eyesnack, 10, 31, 38),
                facts => facts.Story().CupOfWonderFound,
                null),
            new UWQuest("quest.mantra",
                s_none,
                UWQuest.Of(Louvnon, 13),
                UWQuest.Join(UWQuest.Of(Louvnon, 10), UWQuest.Of(Fyrgen, 9)),
                facts => facts.Happened(UWShrineRules.CupMantraEvent) || facts.Story().CupOfWonderFound,
                null),
            new UWQuest("quest.derek",
                UWQuest.Of(Derek, 12, 16),
                UWQuest.Of(Derek, 22, 23),
                UWQuest.Of(Derek, 22),
                facts => facts.IsDead(Derek)),
            new UWQuest("quest.rodrick",
                s_none,
                UWQuest.Join(UWQuest.Of(Linnet, 22), UWQuest.Of(Dorna, 133), UWQuest.Of(Biden, 2, 17, 18),
                    UWQuest.Of(Doris, 49)),
                UWQuest.Join(UWQuest.Of(Lakshi, 21, 35), UWQuest.Of(Dorna, 99, 137), UWQuest.Of(Biden, 4, 6, 42)),
                facts => facts.Quest(UWSpecialDeaths.RodricQuestFlag) != 0,
                null),
            new UWQuest("quest.mines",
                s_none,
                UWQuest.Join(UWQuest.Of(MountainFolk, 13), UWQuest.Of(Goldthirst, 48, 52, 56),
                    UWQuest.Of(Hewstone, 14, 16, 17)),
                UWQuest.Of(Writings, 106),
                facts => facts.Quest(UWSpecialDeaths.GazerQuestFlag) != 0,
                null),
            new UWQuest("quest.ironwit",
                UWQuest.Of(Ironwit, 2, 6, 17),
                UWQuest.Of(Ironwit, 20, 21, 33),
                UWQuest.Of(Ironwit, 33),
                facts => facts.IsDead(Ironwit)),
            new UWQuest("quest.ossikka",
                UWQuest.Of(Ishtass, 34, 37),
                UWQuest.Join(UWQuest.Of(Ishtass, 54, 59), UWQuest.Of(Books, 68)),
                UWQuest.Of(Ishtass, 59),
                facts => facts.IsDead(Ishtass)),
            new UWQuest("quest.knights",
                s_none,
                UWQuest.Join(UWQuest.Of(Doris, 2, 3), UWQuest.Of(Ree, 34), UWQuest.Of(Dorna, 13, 19)),
                UWQuest.Join(UWQuest.Of(Dorna, 34, 53, 84), UWQuest.Of(Doris, 40), UWQuest.Of(Lakshi, 26),
                    UWQuest.Of(Books, 102, 104)),
                facts => facts.Quest(KnightsQuestFlag) >= KnightsWritBrought,
                facts => facts.IsDead(Dorna)),
            new UWQuest("quest.plate",
                s_none,
                UWQuest.Of(Dorna, 116),
                UWQuest.Join(UWQuest.Of(Feznor, 15, 23, 27, 28), UWQuest.Of(Doris, 49), UWQuest.Of(Books, 103, 105),
                    UWQuest.Of(Dorna, 94)),
                facts => facts.Quest(KnightsQuestFlag) >= KnightsPlateBrought,
                facts => facts.IsDead(Dorna)),
            new UWQuest("quest.rawstag",
                UWQuest.Of(Rawstag, 32, 35),
                UWQuest.Join(UWQuest.Of(Lakshi, 16, 26), UWQuest.Of(Rawstag, 40, 51, 52)),
                UWQuest.Of(Rawstag, 51, 52),
                null),
            new UWQuest("quest.stew",
                UWQuest.Of(Sethar, 11, 21, 22),
                UWQuest.Join(UWQuest.Of(Sethar, 15, 18, 33), UWQuest.Of(Lanugo, 34), UWQuest.Of(Books, 258)),
                UWQuest.Of(Sethar, 33),
                facts => facts.IsDead(Sethar)),
            new UWQuest("quest.boots",
                UWQuest.Of(Marrowsuck, 26, 27),
                UWQuest.Join(UWQuest.Of(Marrowsuck, 35, 39, 44, 53), UWQuest.Of(Ketchaval, 30), UWQuest.Of(Sethar, 18)),
                UWQuest.Of(Marrowsuck, 53),
                facts => facts.IsDead(Marrowsuck)),
            new UWQuest("quest.zanium",
                UWQuest.Of(Anjor, 15, 29),
                UWQuest.Join(UWQuest.Of(Anjor, 5, 19, 23, 26, 55, 78), UWQuest.Of(Kneenibble, 13, 19, 25, 47, 50)),
                UWQuest.Of(Anjor, 78),
                facts => facts.IsDead(Anjor)),
            new UWQuest("quest.vilus",
                UWQuest.Of(Ranthru, 26),
                UWQuest.Of(Ranthru, 14, 17, 19, 37, 38),
                UWQuest.Of(Ranthru, 38),
                facts => facts.IsDead(Ranthru)),
            new UWQuest("quest.vas",
                s_none,
                UWQuest.Of(Gralwart, 9),
                UWQuest.Of(Gralwart, 10),
                facts => facts.HasRune(UWRune.Vas),
                null),
            new UWQuest("quest.candelabra",
                UWQuest.Of(Delanrey, 6, 7, 8),
                UWQuest.Of(Delanrey, 2),
                UWQuest.Of(Delanrey, 7),
                facts => facts.IsDead(Delanrey)),
            new UWQuest("quest.tombs",
                UWQuest.Of(Kallistan, 51, 54, 60, 63),
                UWQuest.Join(UWQuest.Of(Kallistan, 57), UWQuest.Of(Dantes, 10, 13, 22)),
                s_none,
                null)
        };
    }
}
