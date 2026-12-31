using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The death once (UWDeathFlow) with each game's rows, run against a
    /// seat that writes down what it is asked, in order - the steps' order of player_is_dead as each game has it,
    /// the session's dying mark, the experience and the return's numbers.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A death seat that writes down every call; a cutscene and a black go on at once.</summary>
        private sealed class RecordingDeathSeat : IUWDeathSeat
        {
            public readonly List<string> Calls = new List<string>();

            public bool HasMenu = true;

            public bool CanBlack = true;

            /// <summary>The session's death step's facts, apart from the calls.</summary>
            public string DyingAt;

            public void Dying(UWDeathSituation facts) => DyingAt = "level " + facts.Level + " of " + facts.LevelCount;

            public void PutInJail(UWDeathSituation facts) => Calls.Add("jail");

            public void WakeFromVoid() => Calls.Add("wake from the Void");

            public void DeathMusic() => Calls.Add("music");

            public void EndFight() => Calls.Add("fight off");

            public void DropCursorThing() => Calls.Add("cursor down");

            public void LeaveBones(int objectId) => Calls.Add("bones " + (objectId >= 0xC2 && objectId <= 0xC6 ? "0xC2-0xC6" : "0x" + objectId.ToString("X")));

            public void HoldClock() => Calls.Add("hold");

            public void ReleaseClock() => Calls.Add("release");

            public void PlayCutscene(int cutscene, Action then)
            {
                Calls.Add("cutscene 0x" + cutscene.ToString("X"));
                then();
            }

            public bool Black(Action atBlack)
            {
                Calls.Add(CanBlack ? "black" : "no black");

                if (CanBlack)
                    atBlack();

                return CanBlack;
            }

            public void Travel(UWTravelTarget place) => Calls.Add("travel " + place.Level + " " + place.TileX + "/" + place.TileY);

            public void AfterReturn(UWTravelTarget place) => Calls.Add("after the return");

            public bool LeaveToMenu()
            {
                Calls.Add(HasMenu ? "menu" : "no menu");

                return HasMenu;
            }
        }

        private void CheckDeathFlow()
        {
            Check.Group("Death flow (UWDeathFlow, IUWDeathVariant, IUWDeathSeat - cleanup plan 2 E10c)");

            int talismans = Session.Quests.Get(UWPlayerRecordUw1.TalismanQuestFlag);
            int tree = Session.Story.SilverTreeLevel;

            try
            {
                CheckDeathFlowUw1();
                CheckDeathFlowUw2();
            }
            finally
            {
                Session.Quests.Set(UWPlayerRecordUw1.TalismanQuestFlag, talismans);
                Session.Story.SilverTreeLevel = tree;
            }
        }

        /// <summary>One death through the flow: the seat's calls, the outcome, whether the session still marks it dying.</summary>
        private string RunDeath(IUWGameProfile game, UWDeathSituation facts, RecordingDeathSeat seat)
        {
            UWGameSession session = new UWGameSession(game, 1);

            // The story as the check set it, on the session that dies.
            session.Quests.Set(UWPlayerRecordUw1.TalismanQuestFlag, Session.Quests.Get(UWPlayerRecordUw1.TalismanQuestFlag));
            session.Story.SilverTreeLevel = Session.Story.SilverTreeLevel;

            UWDeathFlow flow = new UWDeathFlow(session, game, seat, facts);

            flow.Run();

            return flow.Outcome + ": " + string.Join(", ", seat.Calls) + (session.Flow.IsDying ? " (dying)" : "");
        }

        private void CheckDeathFlowUw1()
        {
            // A level 2 with the silver tree at 5/7.
            UWLevel treeLevel = new UWLevel(0);
            int treeAt = 7 * UWWorldScale.TilesPerAxis + 5;

            treeLevel.TileData = new UWTile[UWLevArkLayout.TileCount];
            treeLevel.TileData[treeAt] = new UWTile(treeAt, 0, new ushort[64]);
            treeLevel.TileData[treeAt].ObjectsInTile.Add(new UWObject(UWSilverTreeRules.TreeObjectId));

            UWLevel bareLevel = new UWLevel(0);

            bareLevel.TileData = new UWTile[UWLevArkLayout.TileCount];

            UWDeathSituation Facts(UWLevel levelTwo, UWPlayerVitals vitals) => new UWDeathSituation
            {
                Level = 3,
                LevelCount = 9,
                LevelAt = index => index == 1 ? levelTwo : null,
                Vitals = vitals
            };

            // Spared: the last talisman gone, 4 hit points, nothing asked of the scene.
            Session.Quests.Set(UWPlayerRecordUw1.TalismanQuestFlag, 0);
            Session.Story.SilverTreeLevel = 2;

            UWPlayerVitals wounded = WoundedVitals(new FakeVitalsHost());
            RecordingDeathSeat seat = new RecordingDeathSeat();

            Check.Str("death flow, UW1: the last talisman gone spares the player with 4 hit points",
                RunDeath(UWGameProfiles.Uw1, Facts(treeLevel, wounded), seat) + " hp " + wounded.CurrentHP, "Spared:  hp 4");

            // The return to the tree: the move, do_resurrect's rest, then the cutscene at the tree.
            Session.Quests.Set(UWPlayerRecordUw1.TalismanQuestFlag, 8);
            wounded = WoundedVitals(new FakeVitalsHost());
            wounded.Skills.ChangeExperience(800, 3);

            int before = wounded.Skills.Experience;

            seat = new RecordingDeathSeat();
            Check.Str("death flow, UW1: the return to the tree - its steps in order, the session no longer dying after it",
                RunDeath(UWGameProfiles.Uw1, Facts(treeLevel, wounded), seat),
                "Return: music, fight off, cursor down, bones 0xC2-0xC6, hold, black, travel 2 5/7, after the return, cutscene 0x102, release");
            Check.Str("death flow, UW1: an eighth of the experience gone; the return's numbers (the maximum hp less 2 and 0-2, the "
                + "mana as do_resurrect, no poison)",
                (before - wounded.Skills.Experience == before / 8) + " hp " + (wounded.CurrentHP >= wounded.MaxHP - 4 && wounded.CurrentHP <= wounded.MaxHP - 2)
                + " mana " + (wounded.CurrentMana == UWDeathRules.ResurrectionMana(wounded.MaxMana)) + " poison " + wounded.Poison,
                "True hp True mana True poison 0");

            // The tree gone from its level: the end after the tree's cutscene.
            seat = new RecordingDeathSeat();
            Check.Str("death flow, UW1: the tree gone from its level is the final death - its cutscene, the menu",
                RunDeath(UWGameProfiles.Uw1, Facts(bareLevel, WoundedVitals(new FakeVitalsHost())), seat),
                "Return: music, fight off, cursor down, bones 0xC2-0xC6, hold, black, cutscene 0x103, menu (dying)");

            seat = new RecordingDeathSeat { HasMenu = false };
            Check.Str("death flow, UW1: without a menu the world goes on, the clock let go, no longer dying",
                RunDeath(UWGameProfiles.Uw1, Facts(bareLevel, WoundedVitals(new FakeVitalsHost())), seat),
                "Return: music, fight off, cursor down, bones 0xC2-0xC6, hold, black, cutscene 0x103, no menu, release");

            // Armageddon takes the first game's tree (MajorSpellClassB; UWMagicVariantUw1.AfterArmageddon).
            Session.Story.SilverTreeLevel = 2;
            UWGameProfiles.Uw1.Magic.AfterArmageddon(new FakeSpellHost(new FakeWorld(_context), UWCastContext.ThePlayer));
            Check.Int("death flow, UW1: Armageddon clears the planted tree", Session.Story.SilverTreeLevel, 0);

            // No tree planted: real_death(1).
            Session.Story.SilverTreeLevel = 0;
            seat = new RecordingDeathSeat();
            Check.Str("death flow, UW1: no tree is the final death - its cutscene under the held clock, the menu",
                RunDeath(UWGameProfiles.Uw1, Facts(treeLevel, WoundedVitals(new FakeVitalsHost())), seat),
                "Final: music, fight off, cursor down, bones 0xC2-0xC6, hold, cutscene 0x103, menu (dying)");
        }

        private void CheckDeathFlowUw2()
        {
            UWPlayerRecordUw2 NewFile() => UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Tester", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerFile.SkillCount], MaxVitality = 35, MaxMana = 3
            });

            UWDeathSituation Facts(int level, UWPlayerRecordUw2 file, UWPlayerVitals vitals) => new UWDeathSituation
            {
                Level = level,
                LevelCount = 80,
                CurrentLevel = new UWLevel(0),
                LevelAt = index => null,
                FileUw2 = file,
                Vitals = vitals
            };

            // Below Britannia: the gem through the view's black, no clock held, no bones.
            UWPlayerVitals wounded = WoundedVitals(new FakeVitalsHost());

            wounded.Skills.ChangeExperience(900, 33);

            int before = wounded.Skills.Experience;
            RecordingDeathSeat seat = new RecordingDeathSeat();
            string run = RunDeath(UWGameProfiles.Uw2, Facts(33, NewFile(), wounded), seat);

            Check.Str("death flow, UW2: below Britannia the gem - through the black, the move to level 5, the session no longer dying",
                System.Text.RegularExpressions.Regex.Replace(run, @"travel 5 \d+/\d+", "travel 5 near the gem"),
                "Return: music, fight off, cursor down, hold, black, travel 5 near the gem, after the return, release");
            Check.Bool("death flow, UW2: a ninth of the experience gone", before - wounded.Skills.Experience == before / 9, true);

            seat = new RecordingDeathSeat { CanBlack = false };
            Check.Str("death flow, UW2: without a black the move is made at once",
                System.Text.RegularExpressions.Regex.Replace(RunDeath(UWGameProfiles.Uw2, Facts(33, NewFile(), WoundedVitals(new FakeVitalsHost())), seat),
                    @"travel 5 \d+/\d+", "travel 5 near the gem"),
                "Return: music, fight off, cursor down, hold, no black, travel 5 near the gem, after the return, release");

            // In Britannia: real_death(1).
            seat = new RecordingDeathSeat();
            Check.Str("death flow, UW2: in Britannia the final death - its cutscene under the held clock, the menu",
                RunDeath(UWGameProfiles.Uw2, Facts(3, NewFile(), WoundedVitals(new FakeVitalsHost())), seat),
                "Final: music, fight off, cursor down, hold, cutscene 0x103, menu (dying)");

            // In the Void: punt_void, nothing else.
            UWPlayerRecordUw2 voidFile = NewFile();

            voidFile.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.VoidBit;
            wounded = WoundedVitals(new FakeVitalsHost());
            before = wounded.Skills.Experience;
            seat = new RecordingDeathSeat();
            Check.Str("death flow, UW2: a death in the Void wakes the player, no loss",
                RunDeath(UWGameProfiles.Uw2, Facts(69, voidFile, wounded), seat) + " experience " + (wounded.Skills.Experience - before),
                "Void: wake from the Void experience 0");
        }
    }
}
