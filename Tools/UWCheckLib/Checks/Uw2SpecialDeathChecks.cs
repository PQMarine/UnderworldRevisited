using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S PLOT DEATHS (UWSpecialDeathsUw2, UW2 plan G6 part 2): death_check's two modes on the castle's
    /// level 1 - the castle's people who cannot die and the guards called out from their post, Lady Tory after castle plot
    /// 8, a loner - and the named cases on a creature given their whoami: the hordling guard, Patterson's talk and castle
    /// clock, Krilner's yield, the Listener and Altara's dagger, Loth's liches, Mors Gotha in and out of Killorn Keep, the
    /// counted one, the bloodworms, race 0xB and the pit record's best.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2SpecialDeaths(CheckContext context)
        {
            Check.Group("UW2 plot deaths: death_check, stop_and_talk, call_out_the_guards, genocide");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2 plot deaths", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            FakeTrapHost traps = new FakeTrapHost(_context, import, 0);
            FakeWorld world = traps.Fake;
            UWObjectClassProperties props = import.GameData.ObjectClassProperties;
            FakeScheduleHost host = new FakeScheduleHost { World = world, Traps = traps, Properties = props, LevelNumber = 1 };
            UWLevel level = world.Level;
            List<UWNpc> npcs = level.Masterlist.OfType<UWNpc>().Where(n => UWObjectIds.IsCreature(n.ID)).ToList();

            // Creatures of the active list (gronk_race and genocide walk it), for the race cases.
            List<UWNpc> active = level.ActiveMobiles.Select(i => level.Masterlist[i] as UWNpc).Where(n => n != null && UWObjectIds.IsCreature(n.ID)).ToList();

            UWCreatureRef Ref(UWNpc npc) => new UWCreatureRef(npc, npc, new UWTilePos(npc.TileX, npc.TileY), false);
            bool Run(UWNpc npc, int mode, out System.Action after) => Session.SpecialDeathsUw2.Check(Ref(npc), mode, host, out after);

            // A. Charles (whoami 0x83): mode 0 refuses, a third of the table's hit points less one, and the ten scheduled
            // triggers of the guards' post 15/29 fire with their guard templates sent to his home, goal 1, temporary, strong.
            UWNpc charles = npcs.First(n => n.WhoAmI == 0x83);
            props.TryGetCritter(charles.ID, out UWObjectClassProperties.Critter row);
            UWObject postTrigger = level.GetTile(UWSpecialDeathsUw2.GuardPostX, UWSpecialDeathsUw2.GuardPostY).ObjectsInTile.First(o => UWTrapRulesUw2.IsTrigger(o.ID));
            UWNpc template = (UWNpc)UWObjectMechanics.GetLinkedObject(UWObjectMechanics.GetLinkedObject(postTrigger, level.Masterlist), level.Masterlist);

            world.Log.Clear();
            bool charlesResult = Run(charles, 0, out System.Action none);

            Check.Str("a castle person: refused | hit points avghit/3-1 | spawns | the first template's home, goal, temporary, strong",
                charlesResult + " | " + (charles.HitPoints == ((row.Vitality / 3 - 1) & 0xFF)) + " | "
                + world.Log.Count(l => l.StartsWith("spawn")) + " | " + template.HomeX + "/" + template.HomeY + " "
                + template.Goal + " " + template.IsTemporary + " " + template.IsStrong,
                "False | True | 10 | " + charles.HomeX + "/" + charles.HomeY + " 1 True True");

            // B. Lady Tory dies once the castle plot reached 8; a loner of the castle dies too.
            UWNpc tory = npcs.First(n => n.WhoAmI == UWSpecialDeathsUw2.ToryWhoAmI);
            host.Record.SetXClock(1, 7);
            bool toryAt7 = Run(tory, 0, out none);
            host.Record.SetXClock(1, 8);
            bool toryAt8 = Run(tory, 0, out none);
            charles.AttitudeLocked = true;
            bool loner = Run(charles, 0, out none);

            Check.Str("Lady Tory at castle plot 7, at 8; a loner of the castle", toryAt7 + " " + toryAt8 + " " + loner, "False True True");

            // The rest on a creature of level 1 given the whoami (the rat).
            UWNpc subject = npcs.First(n => n.WhoAmI == 0);
            int subjectId = subject.ID;

            // C. The guard 0x4B turns into a hordling the first time (0x5C hit points, goal 5, redrawn) and dies the second.
            subject.WhoAmI = UWSpecialDeathsUw2.HordlingGuardWhoAmI;
            world.Log.Clear();
            bool first = Run(subject, 0, out none);
            string hordling = first + " 0x" + subject.ID.ToString("X") + " " + subject.HitPoints + " " + subject.Goal + " "
                + world.Log.Contains("redraw " + UWSpecialDeathsUw2.HordlingId);
            bool second = Run(subject, 0, out none);

            Check.Str("the guard 0x4B: refused as a hordling (id, hit points, goal, redrawn); then dies", hordling + " | " + second,
                "False 0x5E 92 5 True | True");

            subject.ID = (ushort)subjectId;

            // D. Patterson at his death: he talks, the body waits; after the talk the castle plot goes to 0xD, to 0xE after
            // the djinn's sixth step, and never back.
            subject.WhoAmI = UWSpecialDeathsUw2.PattersonWhoAmI;
            string patterson = "";

            foreach ((int before, int djinn) in new[] { (9, 0), (9, 6), (15, 0) })
            {
                host.Record.SetXClock(1, before);
                host.Record.SetXClock(UWPlayerRecordUw2.DjinnClock, djinn);
                world.Log.Clear();
                bool dies = Run(subject, 1, out System.Action after);
                bool talked = world.Log.Contains("talk " + subject.ID) && after != null;

                after?.Invoke();
                patterson += dies + " " + talked + " " + host.Record.XClock(1) + ", ";
            }

            Check.Str("Patterson at his death: dies, talks first; castle plot after the talk from 9, from 9 with the djinn at 6, from 15",
                patterson, "True True 13, True True 14, True True 15, ");

            // E. Krilner yields once (50 tenths of experience, the talk, attitude 2 goal 8), the second time he dies; with
            // quest 28 at once.
            subject.WhoAmI = UWSpecialDeathsUw2.KrilnerWhoAmI;
            subject.TileState = 0;
            int expBefore = world.Body.Numbers.Skills.Experience;
            bool yieldResult = Run(subject, 0, out System.Action yieldAfterTalk);
            string yieldText = yieldResult + " " + (yieldAfterTalk != null) + " " + (world.Body.Numbers.Skills.Experience > expBefore) + " "
                + subject.Attitude + "/" + subject.Goal + " " + world.Body.CombatModeLeft;
            bool again = Run(subject, 0, out none);
            subject.TileState = 0;
            host.Record.SetQuest(28, 1);
            bool withQuest = Run(subject, 0, out none);

            Check.Str("Krilner: yields (talk, experience, 2/8, the fight left) | the second time | with quest 28",
                yieldText + " | " + again + " | " + withQuest, "False True True 2/8 True | True | True");

            // F. The Listener: without Altara's dagger 1 hit point and goal 5; with it the dagger breaks, castle plot + 1, quest 11.
            subject.WhoAmI = UWSpecialDeathsUw2.ListenerWhoAmI;
            host.Record.SetXClock(1, 9);
            bool noDagger = Run(subject, 0, out none);
            string noDaggerText = noDagger + " " + subject.HitPoints + " " + subject.Goal;
            int broken = 0;

            Session.Quirks.AltarasDaggerStrike = () => broken++;
            bool dagger;

            try
            {
                dagger = Run(subject, 0, out none);
            }
            finally
            {
                Session.Quirks.AltarasDaggerStrike = null;
            }

            Check.Str("the Listener without the dagger (refused, hit points, goal) | with it (dies, broken, castle plot, quest 11)",
                noDaggerText + " | " + dagger + " " + broken + " " + host.Record.XClock(1) + " " + host.Record.GetQuest(11),
                "False 1 5 | True 1 10 1");

            // G. Praecor Loth: every lich of the level dies (genocide 0x17), quest 7. Two creatures made liches.
            int lichId = Enumerable.Range(0x40, 0x40).First(i => props.TryGetCritter(i, out UWObjectClassProperties.Critter c) && c.GeneralType == UWSpecialDeathsUw2.LichRace);
            List<UWNpc> others = active.Where(n => n != subject).Take(2).ToList();
            List<int> otherIds = others.Select(n => (int)n.ID).ToList();

            others.ForEach(n => n.ID = (ushort)lichId);
            subject.WhoAmI = UWSpecialDeathsUw2.LothWhoAmI;
            world.Log.Clear();
            Run(subject, 1, out none);
            Check.Str("Loth: his liches die, quest 7", world.Log.Count(l => l == "kill " + lichId) + " " + host.Record.GetQuest(7), "2 1");

            for (int at = 0; at < others.Count; at++)
                others[at].ID = (ushort)otherIds[at];

            // H. Mors Gotha: outside Killorn Keep she talks and dies, quest 64 and XC_CHANGED after the talk; in Killorn Keep
            // (world 2) she talks and lives, after the crash (quest 54) she is taken away.
            subject.WhoAmI = UWSpecialDeathsUw2.GothaWhoAmI;
            int changed = host.Record.XClock(UWScheduleRulesUw2.ChangedClock);
            bool gotha = Run(subject, 0, out System.Action gothaAfterTalk);
            string beforeTalk = host.Record.GetQuest(64).ToString();
            gothaAfterTalk?.Invoke();
            string outside = gotha + " " + beforeTalk + host.Record.GetQuest(64) + " "
                + (host.Record.XClock(UWScheduleRulesUw2.ChangedClock) - changed);
            host.LevelNumber = 17;
            bool killorn = Run(subject, 0, out System.Action killornAfterTalk);
            host.Record.SetQuest(54, 1);
            world.Log.Clear();
            bool crashed = Run(subject, 0, out none);
            host.LevelNumber = 1;

            Check.Str("Mors Gotha outside (dies, quest 64 before/after the talk, XC_CHANGED) | in Killorn Keep | after the crash",
                outside + " | " + killorn + " " + (killornAfterTalk != null) + " | " + crashed + " " + world.Log.Contains("remove " + subject.ID),
                "True 01 1 | False True | False True");

            // I. The counted one (0x3A) as the original counts: the second death sets quest 50, shakes the screen by 0x58 and parks
            // the count at 0x18.
            Session.Rules.Deviations.KeepFallsWithLastBrain = false;
            subject.WhoAmI = UWSpecialDeathsUw2.CountedWhoAmI;
            world.Log.Clear();
            Run(subject, 1, out none);
            string once = host.Record.GetQuest(50).ToString();
            Run(subject, 1, out none);

            Check.Str("the counted one: quest 50 after the first, after the second; the shake; the count",
                once + host.Record.GetQuest(50) + " " + world.Shown.Log.Contains("shake 88") + " "
                + host.Record.GetQuest(UWSpecialDeathsUw2.CountedQuest), "01 True 24");

            // Two of them, and a guard's password (5) or none in the count's byte: with the fix the keep falls with the last one,
            // the byte stays the password until then and is raised from 0 to 1 only.
            Session.Rules.Deviations.KeepFallsWithLastBrain = false;
            string original = FallsWith(5) + " " + FallsWith(0);
            Session.Rules.Deviations.KeepFallsWithLastBrain = true;
            string ours = FallsWith(5) + " " + FallsWith(0);

            Check.Str("the two brains, quest 50 and the count after each, with password 5 and without one: original | ours",
                original + " | " + ours, "1/24,1/24 0/1,1/24 | 0/5,1/24 0/1,1/24");

            string FallsWith(int password)
            {
                UWNpc second = active.First(n => n != subject && n.WhoAmI != UWSpecialDeathsUw2.CountedWhoAmI);
                int secondWho = second.WhoAmI;

                host.Record.SetQuest(50, 0);
                host.Record.SetQuest(UWSpecialDeathsUw2.CountedQuest, password);
                second.WhoAmI = UWSpecialDeathsUw2.CountedWhoAmI;
                subject.WhoAmI = UWSpecialDeathsUw2.CountedWhoAmI;
                Run(subject, 1, out _);
                string first = host.Record.GetQuest(50) + "/" + host.Record.GetQuest(UWSpecialDeathsUw2.CountedQuest);

                // The first body goes before the second one dies.
                subject.WhoAmI = 0;
                Run(second, 1, out _);
                second.WhoAmI = (byte)secondWho;

                return first + "," + host.Record.GetQuest(50) + "/" + host.Record.GetQuest(UWSpecialDeathsUw2.CountedQuest);
            }

            // J. Bloodworms on level 4 count (quest byte 7), elsewhere not; the pit record's best goes into X clock 14.
            subject.WhoAmI = 0;
            subject.ID = UWSpecialDeathsUw2.BloodwormId;
            Run(subject, 1, out none);
            host.LevelNumber = UWSpecialDeathsUw2.WormLevel;
            Run(subject, 1, out none);
            Run(subject, 1, out none);
            host.LevelNumber = 1;
            subject.ID = (ushort)subjectId;
            host.Record.SetQuest(UWSpecialDeathsUw2.PitRecordQuest, 5);
            Run(subject, 1, out none);

            Check.Str("bloodworms killed on level 4 (one elsewhere, two there); the pit record 5 as the best",
                host.Record.GetQuest(UWSpecialDeathsUw2.WormsKilledQuest) + " " + host.Record.XClock(UWSpecialDeathsUw2.PitKillsClock),
                "2 5");

            // K. A creature of race 0xB dying turns the others of its race hostile (loners not).
            int raceId = Enumerable.Range(0x40, 0x40).First(i => props.TryGetCritter(i, out UWObjectClassProperties.Critter c) && c.GeneralType == UWSpecialDeathsUw2.HostileRace);
            List<UWNpc> kin = active.Where(n => n != subject && !n.AttitudeLocked).Take(2).ToList();
            List<int> kinIds = kin.Select(n => (int)n.ID).ToList();

            kin.ForEach(n => { n.ID = (ushort)raceId; n.Attitude = 3; });
            kin[1].AttitudeLocked = true;
            subject.ID = (ushort)raceId;
            Run(subject, 1, out none);

            Check.Str("race 0xB: a kinsman turns hostile, a loner does not", string.Join(" ", kin.Select(n => n.Attitude)), "0 3");

            kin[1].AttitudeLocked = false;

            for (int at = 0; at < kin.Count; at++)
                kin[at].ID = (ushort)kinIds[at];

            subject.ID = (ushort)subjectId;

            CheckUw2PlayerDeath(level, props, npcs);
        }

        /// <summary>
        /// G6 PART 3, THE PLAYER'S DEATH (UWDeathRulesUw2): jail for a killer of the castle (not a loner, level 1 only),
        /// the time it passes, pass_time, the escape test of do_teleport, the guards calmed with quest 112, Lord British's
        /// new home, the pit fighters standing down, and the blow's attacker becoming the player's last_hit.
        /// </summary>
        private void CheckUw2PlayerDeath(UWLevel level, UWObjectClassProperties props, List<UWNpc> npcs)
        {
            UWNpc guard = npcs.First(n => n.WhoAmI == 0x81 && !n.AttitudeLocked);
            UWNpc rat = npcs.First(n => n.WhoAmI == 0);
            string decide = Session.DeathRulesUw2.Decide(1, guard) + " " + Session.DeathRulesUw2.Decide(1, rat) + " " + Session.DeathRulesUw2.Decide(2, guard)
                + " " + Session.DeathRulesUw2.Decide(9, guard) + " " + Session.DeathRulesUw2.Decide(1, null);
            guard.AttitudeLocked = true;
            decide += " " + Session.DeathRulesUw2.Decide(1, guard);
            guard.AttitudeLocked = false;

            Check.Str("the player's death: a castle guard on level 1, a rat, the guard on level 2 and 9, nobody, the guard a loner",
                decide, "Jail Final Final Gem Final Final");

            // The time in jail: (40 - minute % 20) minutes less 60..149 seconds; pass_time moves the clock and the day clock.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            string seconds = UWDeathRulesUw2.JailSeconds(0, 0) + " " + UWDeathRulesUw2.JailSeconds(0, 89) + " " + UWDeathRulesUw2.JailSeconds(0x3C00 * 5, 0);
            UWBinary.Write32(file.Record, UWPlayerRecordUw2.GameClockOffset, 0);
            file.PassTime(2340);

            Check.Str("jail time in seconds (minute 0 roll 0, roll 89, minute 5); pass_time 2340 s: the clock and the day clock",
                seconds + " | " + file.GameClock + " " + file.XClock(0), "2340 2251 2040 | 599040 1");

            // do_teleport's escape: in the cell (42 and 43 of row 38, level 0 or 1) not, elsewhere quest 112 off and 124 on.
            file.SetQuest(UWDeathRulesUw2.JailedQuest, 1);
            string escape = Session.DeathRulesUw2.CheckEscape(file, 1, 0x2A, 0x26) + " " + Session.DeathRulesUw2.CheckEscape(file, 0, 0x2B, 0x26) + " "
                + Session.DeathRulesUw2.CheckEscape(file, 2, 0x2A, 0x26) + " " + file.GetQuest(112) + file.GetQuest(124)
                + " " + Session.DeathRulesUw2.CheckEscape(file, 1, 0x20, 0x20);

            Check.Str("the escape: the cell, the cell's other square, the cell's square on level 2 (quests 112/124 after), then without quest 112",
                escape, "False False True 01 False");

            // The guards calmed: every non-loner of race 0x1C attitude 2 and goal 1, quest 112.
            List<UWNpc> guards = Session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.ByRace | (UWDeathRulesUw2.GuardRace << 8), props);
            guards.ForEach(g => { g.Attitude = 0; g.Goal = 5; });
            UWPlayerRecordUw2 jail = UWPlayerRecordUw2.NewWithoutSave();
            Session.DeathRulesUw2.CalmTheGuards(level, props, jail);
            UWNpc british = UWDeathRulesUw2.FindBritish(level);
            Session.DeathRulesUw2.SendBritishHome(british);

            Check.Str("the guards calmed (how many, attitudes, goals), quest 112; Lord British's home and goal",
                (guards.Count > 0) + " " + string.Join(",", guards.Select(g => g.Attitude).Distinct()) + " "
                + string.Join(",", guards.Select(g => g.Goal).Distinct()) + " " + jail.GetQuest(112)
                + " | " + british.HomeX + "/" + british.HomeY + " " + british.Goal,
                "True 2 1 1 | 40/39 1");

            // The pits lost: the listed fighters stand down (attitude 1, no attacker, goal 1).
            UWPlayerRecordUw2 pits = UWPlayerRecordUw2.NewWithoutSave();
            int ratIndex = level.Masterlist.IndexOf(rat);
            pits.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.PitsBit;
            pits.Record[UWPlayerRecordUw2.PitFightersOffset + 2] = (byte)ratIndex;
            rat.Attitude = 0;
            rat.Attacker = 1;
            rat.Goal = 5;
            int stood = Session.DeathRulesUw2.PitFightersStandDown(level, pits);

            Check.Str("the pits lost: fighters found, attitude, attacker, goal", stood + " " + rat.Attitude + " " + rat.Attacker + " " + rat.Goal,
                "1 1 0 1");

            // The blow's attacker: a creature's blow on the player names it, a trap's does not.
            FakeWorld world = new FakeWorld(_context);
            Session.BlowRouting.Land(world, UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(3, 0), 7));
            Session.BlowRouting.Land(world, UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(3, 0)));
            UWPlayerRecordUw2 struck = UWPlayerRecordUw2.NewWithoutSave();
            struck.SetPlayerLastHit(7);

            Check.Str("the player struck: by creature 7, then by a trap (no attacker); last_hit kept in the player object",
                string.Join(",", world.BlowLines.Where(b => b.StartsWith("player struck"))) + " | " + struck.PlayerLastHit,
                "player struck by 7 | 7");
        }
    }
}
