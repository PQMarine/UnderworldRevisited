using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S QUEST LOG (UWQuestTableUw2, GitHub issue 35): its table against its own data, the small gems and the
    /// lines of power under their worlds' names, how each task ends, and the deaths after which the game cannot be won. What
    /// both games share is checked with the first one's (QuestLogChecks).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int QuestAltara = 45;
        private const int QuestZoranthus = 96;
        private const int QuestBottleId = 278;
        private const int QuestSceptreId = 274;
        private const int QuestLinesCut = 128;
        private const int QuestGemsUsed = 130;

        private static void CheckQuestLogUw2(CheckContext context)
        {
            Check.Group("Quest log of the second game (UWQuestTableUw2 - GitHub issue 35)");

            if (context.Uw2DataPath == null)
            {
                Check.Pass("uw2", "no second game here: skipped");

                return;
            }

            UWGameData data = new UWGameData(context.Uw2DataPath, null, UWGameProfiles.Uw2);

            CheckQuestTable(data, 35);
            CheckQuestWorlds(data);
            CheckQuestStatesUw2(data);
            CheckQuestOlderSaveUw2(data);
            CheckQuestDeadEndsUw2(data);
        }

        private static UWPlayerRecordUw2 QuestFile(UWGameSession session) => session.PlayerState.Record.FileUw2;

        /// <summary>A new game's levels with a character who has done nothing yet.</summary>
        private static UWGameSession QuestSessionUw2(UWGameData data)
        {
            UWGameSession session = UWSaveCodec.Load(data, null);

            session.PlayerState.Record.Replace(UWPlayerRecordUw2.NewWithoutSave(), true);

            return session;
        }

        private static void CheckQuestWorlds(UWGameData data)
        {
            UWGameSession session = QuestSessionUw2(data);

            string Worlds(string id)
            {
                UWQuestLog.Entry entry = session.QuestLog.Entries(data.Texts).FirstOrDefault(one => one.Quest.Id == id);

                return entry == null ? "closed" : string.Join(", ", entry.Parts.Select(part => part.Label()));
            }

            Check.Str("worlds: a new game knows no task", string.Join(" ", session.QuestLog.Entries(data.Texts).Select(entry => entry.Quest.Id)), string.Empty);
            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 282);

            string had = Worlds("quest.gems");

            session.SawLine(3714, 130, "Nystul");
            Check.Str("worlds: a gem had opens nothing, then it stands with its world alone", had + " | " + Worlds("quest.gems"),
                "closed | The Ice Caverns (found)");
            session.SawLine(3587, 100, "Borne");
            Check.Str("worlds: a line of the tower tells of its gem", Worlds("quest.gems"), "The Prison Tower, The Ice Caverns (found)");
            QuestFile(session).SetQuest(QuestGemsUsed, 4 + 32);
            Check.Str("worlds: joined with the large one, the Pits by their own bit", Worlds("quest.gems"),
                "The Prison Tower, The Ice Caverns (joined with the great gem), The Pits of Carnage (joined with the great gem)");

            session.SawLine(3629, 206, "Altara");

            string none = Worlds("quest.lines");

            QuestFile(session).SetQuest(QuestLinesCut, 2 + 32);
            Check.Str("worlds: a line of power only once it is cut, the Tomb by another bit than its gem", none + " | " + Worlds("quest.lines"),
                " | Killorn Keep (severed), The Tomb of Praecor Loth (severed)");
            Check.Str("worlds: by this game's own numbers", string.Join(" ", GemBits(session)), "1 2 4 8 16 64 32 128");
        }

        /// <summary>The bit each small gem sets in the quest byte when it goes into the large one, by the rule itself
        /// (UWToolRulesUw2.UseKeyGem), in the order of the gems' ids.</summary>
        private static IEnumerable<int> GemBits(UWGameSession session)
        {
            for (int id = UWToolRulesUw2.FirstKeyGem; id <= UWToolRulesUw2.LastKeyGem; id++)
            {
                UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();

                session.ToolRulesUw2.UseKeyGem(new UWObject((ushort)id) { Owner = 1 }, UWToolRulesUw2.LargeBlackrockGem, false, file);

                yield return file.GetQuest(QuestGemsUsed);
            }
        }

        private static void CheckQuestStatesUw2(UWGameData data)
        {
            Check.Str("states: a new game has all tasks open", QuestStates(QuestSessionUw2(data)), string.Empty);

            (string Expected, Action<UWGameSession> Do)[] steps =
            {
                ("council:Done", session => QuestFile(session).SetQuest(109, 1)),
                ("sewers:Done", session => QuestFile(session).SetXClock(1, 2)),
                ("sewers:Done tory:Done", session => QuestFile(session).SetXClock(1, 13)),
                ("tory:Done", session => Kill(session, 140)),
                ("gems:Done dorstag:Done exam:Done shrine:Done", session => QuestFile(session).SetQuest(QuestGemsUsed, 255)),
                ("pearl:Done lines:Done", session => QuestFile(session).SetQuest(14, 1)),
                ("lady:Done", session => QuestFile(session).SetQuest(15, 1)),
                ("lady:Lost listener:Lost pearl:Lost mystell:Lost relk:Lost", session => Kill(session, QuestAltara)),
                ("lady:Done pearl:Lost mystell:Lost relk:Lost", session =>
                {
                    Kill(session, QuestAltara);
                    QuestFile(session).SetQuest(15, 1);
                }),
                ("listener:Done mystell:Lost", session => QuestFile(session).SetQuest(11, 1)),
                ("pearl:Done", session => LayDown(session, 0, new UWObject(QuestSceptreId))),
                ("spell:Done", session => QuestFile(session).SetQuest(120, 1)),
                ("horn:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 273)),
                ("breath:Done", session => QuestFile(session).SetQuest(105, 1)),
                ("zoranthus:Done", session => session.SawLine(3680, 1, "Zoranthus")),
                ("zoranthus:Lost seeker:Lost", session => Kill(session, QuestZoranthus)),
                ("zoranthus:Done seeker:Done", session => QuestFile(session).SetQuest(27, 1)),
                ("hour:Done", session => QuestFile(session).SetQuest(110, 1)),
                ("mors:Done", session => QuestFile(session).SetQuest(64, 1)),
                ("bishop:Done", session => QuestFile(session).SetQuest(1, 1)),
                ("bishop:Lost", session => QuestFile(session).SetQuest(4, 1)),
                ("dorstag:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 286)),
                ("talorus:Done", session => QuestFile(session).SetQuest(38, 1)),
                ("shrine:Done", session => session.SawLine(8, 246, null)),
                ("servants:Done", session => QuestFile(session).SetQuest(116, 1)),
                ("water:Done", session => QuestFile(session).SetQuest(141, 4)),
                ("freemis:Done", session => QuestFile(session).SetQuest(10, 1)),
                ("garg:Done", session => QuestFile(session).SetQuest(67, 1)),
                ("mystell:Done", session => QuestFile(session).SetQuest(16, 1)),
                ("relk:Done", session => session.SawLine(3629, 261, "Altara")),
                ("banner:Done", session => QuestFile(session).SetQuest(55, 1)),
                ("trilkhai:Done", session => session.SawLine(3637, 40, "Blackie")),
                ("josie:Done", session => QuestFile(session).SetQuest(61, 1)),
                ("helena:Lost", session => QuestFile(session).SetQuest(7, 1)),
                ("helena:Done", session => session.SawLine(3616, 54, "Praecor Loth")),
                ("trystero:Lost", session => Kill(session, 26)),
                ("trystero:Done", session => session.SawLine(3610, 33, "Trystero")),
                ("beatrice:Done", session => QuestFile(session).SetQuest(52, 1)),
                ("flam:Done", session => session.SawLine(3681, 39, "Zogith")),
                ("mokpo:Lost", session => QuestFile(session).SetQuest(53, 1)),
                ("mokpo:Done", session => session.SawLine(3656, 99, "Mokpo"))
            };
            List<string> wrong = new List<string>();

            foreach ((string expected, Action<UWGameSession> make) in steps)
            {
                UWGameSession session = QuestSessionUw2(data);

                make(session);

                if (QuestStates(session) != expected)
                    wrong.Add("[" + QuestStates(session) + "] for [" + expected + "]");
            }

            Check.Str("states: each by the game's own state", string.Join(", ", wrong), string.Empty);
            Check.Str("states: the tasks the player may tick off", string.Join(" ", data.Profile.QuestTable.Quests.Where(quest => quest.MayTick)
                .Select(quest => quest.Id.Substring("quest.".Length))), "relk trilkhai helena flam mokpo");
        }

        /// <summary>The council's quest tells that the speech was heard, in every save; what else is done is listed in an older
        /// one alone.</summary>
        private static void CheckQuestOlderSaveUw2(UWGameData data)
        {
            string Shown(bool isNew)
            {
                UWGameSession session = QuestSessionUw2(data);

                session.PlayerState.Record.Replace(UWPlayerRecordUw2.NewWithoutSave(), isNew);
                QuestFile(session).SetQuest(UWScheduleRulesUw2.CastleQuest, 1);
                QuestFile(session).SetQuest(15, 1);

                return string.Join(", ", session.QuestLog.Entries(data.Texts).Select(entry => entry.Quest.Id.Substring("quest.".Length) + " " + entry.State
                    + " " + entry.Quotes.Count + (entry.Quotes.Count > 0 ? " " + entry.Quotes[0].SourceText() : string.Empty)));
            }

            Check.Str("older save: the council's speech by its quest, a task done without a line", Shown(true) + " | " + Shown(false),
                "council Done 1 Lord British, gem Open 3 Lord British | council Done 1 Lord British, gem Open 3 Lord British, lady Done 0");
        }

        /// <summary>Takes every bottle with a daemon out of the levels; the original lays one in the Ethereal Void.</summary>
        private static int TakeBottles(UWGameSession session)
        {
            int taken = 0;

            foreach (UWLevel level in session.World.Levels.Where(one => one != null))
            {
                taken += level.InFlight.RemoveAll(flight => flight.Object?.ID == QuestBottleId);

                foreach (UWTile tile in level.TileData)
                    taken += tile.ObjectsInTile.RemoveAll(item => item.ID == QuestBottleId);
            }

            return taken;
        }

        private static void CheckQuestDeadEndsUw2(UWGameData data)
        {
            UWGameSession Dead(int whoami)
            {
                UWGameSession session = QuestSessionUw2(data);

                Kill(session, whoami);

                return session;
            }

            UWGameSession fallen = QuestSessionUw2(data);

            QuestFile(fallen).SetQuest(UWLevelHacksUw2.KeepCrashedQuest, 1);
            Check.Str("dead ends: none in a new game, nor with Killorn Keep fallen or others dead", DeadEnds(QuestSessionUw2(data)) + DeadEnds(fallen)
                + DeadEnds(Dead(6)) + DeadEnds(Dead(44)), string.Empty);

            UWGameSession altara = Dead(QuestAltara);
            string before = DeadEnds(altara);

            LayDown(altara, 4, new UWObject(QuestSceptreId));

            string made = DeadEnds(altara);

            altara = Dead(QuestAltara);
            QuestFile(altara).SetQuest(14, 1);
            Check.Str("dead ends: Altara, not with her sceptre made nor with every line cut", before + " [" + made + "] [" + DeadEnds(altara) + "]",
                "altara [] []");

            UWGameSession mage = Dead(QuestZoranthus);

            before = DeadEnds(mage);
            mage.SawLine(3680, 1, "Zoranthus");

            string met = DeadEnds(mage);
            int bottles = TakeBottles(mage);
            string bottleGone = DeadEnds(mage);

            QuestFile(mage).SetQuest(105, 1);
            Check.Str("dead ends: Zoranthus unmet; once met only when no bottle is left, until the daemon is taken in",
                before + " [" + met + "] " + bottles + " " + bottleGone + " [" + DeadEnds(mage) + "]", "zoranthus [] 1 zoranthus []");
        }
    }
}
