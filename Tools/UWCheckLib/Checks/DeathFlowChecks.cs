using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup plan 2 phase E2 step E10c (2026-12-12): the death once (UWDeathFlow) with each game's rows, run against a
    /// seat that writes down what it is asked, in order - the steps' order of player_is_dead as each game has it today
    /// (the net E10-0 left for this step), the session's dying mark, the experience and the return's numbers.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>A death seat that writes down every call; a cutscene and a black go on at once.</summary>
        private sealed class RecordingDeathSeat : IUWDeathSeat
        {
            public readonly List<string> Calls = new List<string>();

            public bool HasMenu = true;

            public bool CanBlack = true;

            /// <summary>The session's death step's facts (G-f3d-1), apart from the calls.</summary>
            public string DyingAt;

            public void Dying(UWGameSession pOSession, UWDeathFacts pOFacts) => DyingAt = "level " + pOFacts.Level + " of " + pOFacts.LevelCount;

            public void PutInJail(UWDeathFacts pOFacts) => Calls.Add("jail");

            public void WakeFromVoid() => Calls.Add("wake from the Void");

            public void DeathMusic() => Calls.Add("music");

            public void EndFight() => Calls.Add("fight off");

            public void DropCursorThing() => Calls.Add("cursor down");

            public void LeaveBones(int piObjectId) => Calls.Add("bones " + (piObjectId >= 0xC2 && piObjectId <= 0xC6 ? "0xC2-0xC6" : "0x" + piObjectId.ToString("X")));

            public void HoldClock() => Calls.Add("hold");

            public void ReleaseClock() => Calls.Add("release");

            public void PlayCutscene(int piCutscene, Action pfThen)
            {
                Calls.Add("cutscene 0x" + piCutscene.ToString("X"));
                pfThen();
            }

            public bool Black(Action pfAtBlack)
            {
                Calls.Add(CanBlack ? "black" : "no black");

                if (CanBlack)
                    pfAtBlack();

                return CanBlack;
            }

            public void Travel(UWTravelTarget pOPlace) => Calls.Add("travel " + pOPlace.Level + " " + pOPlace.TileX + "/" + pOPlace.TileY);

            public void AfterReturn(UWTravelTarget pOPlace) => Calls.Add("after the return");

            public bool LeaveToMenu()
            {
                Calls.Add(HasMenu ? "menu" : "no menu");

                return HasMenu;
            }
        }

        private static void fCheckDeathFlow()
        {
            Check.Group("Death flow (UWDeathFlow, IUWDeathVariant, IUWDeathSeat - cleanup plan 2 E10c)");

            int liTalismans = UWQuestFlags.Get(UWPlayerData.TalismanQuestFlag);
            int liTree = UWSilverTreeRules.TreeLevel;

            try
            {
                fCheckDeathFlowUw1();
                fCheckDeathFlowUw2();
            }
            finally
            {
                UWQuestFlags.Set(UWPlayerData.TalismanQuestFlag, liTalismans);
                UWSilverTreeRules.TreeLevel = liTree;
            }
        }

        /// <summary>One death through the flow: the seat's calls, the outcome, whether the session still marks it dying.</summary>
        private static string fRunDeath(IUWGameProfile pIGame, UWDeathFacts pOFacts, RecordingDeathSeat pOSeat)
        {
            UWGameSession lOSession = new UWGameSession(pIGame, 1);
            UWDeathFlow lOFlow = new UWDeathFlow(lOSession, pIGame.Death, pOSeat, pOFacts);

            lOFlow.Run();

            return lOFlow.Outcome + ": " + string.Join(", ", pOSeat.Calls) + (lOSession.Flow.IsDying ? " (dying)" : "");
        }

        private static void fCheckDeathFlowUw1()
        {
            // A level 2 with the silver tree at 5/7.
            UWLevel lOTreeLevel = new UWLevel(0);
            int liTreeAt = 7 * UWWorldScale.TilesPerAxis + 5;

            lOTreeLevel.TileData = new UWTile[UWLevArkLayout.TileCount];
            lOTreeLevel.TileData[liTreeAt] = new UWTile(liTreeAt, 0, new ushort[64]);
            lOTreeLevel.TileData[liTreeAt].ObjectsInTile.Add(new UWObject(UWSilverTreeRules.TreeObjectId));

            UWLevel lOBareLevel = new UWLevel(0);

            lOBareLevel.TileData = new UWTile[UWLevArkLayout.TileCount];

            UWDeathFacts Facts(UWLevel pOLevelTwo, UWPlayerVitals pOVitals) => new UWDeathFacts
            {
                Level = 3,
                LevelCount = 9,
                LevelAt = piIndex => piIndex == 1 ? pOLevelTwo : null,
                Vitals = pOVitals
            };

            // Spared: the last talisman gone, 4 hit points, nothing asked of the scene.
            UWQuestFlags.Set(UWPlayerData.TalismanQuestFlag, 0);
            UWSilverTreeRules.TreeLevel = 2;

            UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
            RecordingDeathSeat lOSeat = new RecordingDeathSeat();

            Check.Str("death flow, UW1: the last talisman gone spares the player with 4 hit points",
                fRunDeath(UWGameProfiles.Uw1, Facts(lOTreeLevel, lOVitals), lOSeat) + " hp " + lOVitals.CurrentHP, "Spared:  hp 4");

            // The return to the tree: the move, do_resurrect's rest, then the cutscene at the tree (E10f D51).
            UWQuestFlags.Set(UWPlayerData.TalismanQuestFlag, 8);
            lOVitals = fWoundedVitals(new FakeVitalsHost());
            lOVitals.ChangeExperience(800, 3);

            int liBefore = lOVitals.Experience;

            lOSeat = new RecordingDeathSeat();
            Check.Str("death flow, UW1: the return to the tree - its steps in order, the session no longer dying after it",
                fRunDeath(UWGameProfiles.Uw1, Facts(lOTreeLevel, lOVitals), lOSeat),
                "Return: music, fight off, cursor down, bones 0xC2-0xC6, hold, black, travel 2 5/7, after the return, cutscene 0x102, release");
            Check.Str("death flow, UW1: an eighth of the experience gone; the return's numbers (the maximum hp less 2 and 0-2, the "
                + "mana as do_resurrect, no poison)",
                (liBefore - lOVitals.Experience == liBefore / 8) + " hp " + (lOVitals.CurrentHP >= lOVitals.MaxHP - 4 && lOVitals.CurrentHP <= lOVitals.MaxHP - 2)
                + " mana " + (lOVitals.CurrentMana == UWDeathRules.ResurrectionMana(lOVitals.MaxMana)) + " poison " + lOVitals.Poison,
                "True hp True mana True poison 0");

            // The tree gone from its level: the end after the tree's cutscene.
            lOSeat = new RecordingDeathSeat();
            Check.Str("death flow, UW1: the tree gone from its level is the final death - its cutscene, the menu",
                fRunDeath(UWGameProfiles.Uw1, Facts(lOBareLevel, fWoundedVitals(new FakeVitalsHost())), lOSeat),
                "Return: music, fight off, cursor down, bones 0xC2-0xC6, hold, black, cutscene 0x103, menu (dying)");

            lOSeat = new RecordingDeathSeat { HasMenu = false };
            Check.Str("death flow, UW1: without a menu the world goes on, the clock let go, no longer dying",
                fRunDeath(UWGameProfiles.Uw1, Facts(lOBareLevel, fWoundedVitals(new FakeVitalsHost())), lOSeat),
                "Return: music, fight off, cursor down, bones 0xC2-0xC6, hold, black, cutscene 0x103, no menu, release");

            // Armageddon takes the first game's tree (MajorSpellClassB; UWMagicVariantUw1.AfterArmageddon since per-game ifs I2).
            UWSilverTreeRules.TreeLevel = 2;
            UWGameProfiles.Uw1.Magic.AfterArmageddon(null);
            Check.Int("death flow, UW1: Armageddon clears the planted tree", UWSilverTreeRules.TreeLevel, 0);

            // No tree planted: real_death(1).
            UWSilverTreeRules.TreeLevel = 0;
            lOSeat = new RecordingDeathSeat();
            Check.Str("death flow, UW1: no tree is the final death - its cutscene under the held clock, the menu",
                fRunDeath(UWGameProfiles.Uw1, Facts(lOTreeLevel, fWoundedVitals(new FakeVitalsHost())), lOSeat),
                "Final: music, fight off, cursor down, bones 0xC2-0xC6, hold, cutscene 0x103, menu (dying)");
        }

        private static void fCheckDeathFlowUw2()
        {
            UWPlayerFile NewFile() => UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter
            {
                Name = "Tester", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerData.SkillCount], MaxVitality = 35, MaxMana = 3
            });

            UWDeathFacts Facts(int piLevel, UWPlayerFile pOFile, UWPlayerVitals pOVitals) => new UWDeathFacts
            {
                Level = piLevel,
                LevelCount = 80,
                CurrentLevel = new UWLevel(0),
                LevelAt = piIndex => null,
                FileUw2 = pOFile,
                Vitals = pOVitals
            };

            // Below Britannia: the gem through the view's black, no clock held, no bones.
            UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());

            lOVitals.ChangeExperience(900, 33);

            int liBefore = lOVitals.Experience;
            RecordingDeathSeat lOSeat = new RecordingDeathSeat();
            string lsRun = fRunDeath(UWGameProfiles.Uw2, Facts(33, NewFile(), lOVitals), lOSeat);

            Check.Str("death flow, UW2: below Britannia the gem - through the black, the move to level 5, the session no longer dying",
                System.Text.RegularExpressions.Regex.Replace(lsRun, @"travel 5 \d+/\d+", "travel 5 near the gem"),
                "Return: music, fight off, cursor down, hold, black, travel 5 near the gem, after the return, release");
            Check.Bool("death flow, UW2: a ninth of the experience gone", liBefore - lOVitals.Experience == liBefore / 9, true);

            lOSeat = new RecordingDeathSeat { CanBlack = false };
            Check.Str("death flow, UW2: without a black the move is made at once",
                System.Text.RegularExpressions.Regex.Replace(fRunDeath(UWGameProfiles.Uw2, Facts(33, NewFile(), fWoundedVitals(new FakeVitalsHost())), lOSeat),
                    @"travel 5 \d+/\d+", "travel 5 near the gem"),
                "Return: music, fight off, cursor down, hold, no black, travel 5 near the gem, after the return, release");

            // In Britannia: real_death(1).
            lOSeat = new RecordingDeathSeat();
            Check.Str("death flow, UW2: in Britannia the final death - its cutscene under the held clock, the menu",
                fRunDeath(UWGameProfiles.Uw2, Facts(3, NewFile(), fWoundedVitals(new FakeVitalsHost())), lOSeat),
                "Final: music, fight off, cursor down, hold, cutscene 0x103, menu (dying)");

            // In the Void: punt_void, nothing else.
            UWPlayerFile lOVoid = NewFile();

            lOVoid.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.VoidBit;
            lOVitals = fWoundedVitals(new FakeVitalsHost());
            liBefore = lOVitals.Experience;
            lOSeat = new RecordingDeathSeat();
            Check.Str("death flow, UW2: a death in the Void wakes the player, no loss",
                fRunDeath(UWGameProfiles.Uw2, Facts(69, lOVoid, lOVitals), lOSeat) + " experience " + (lOVitals.Experience - liBefore),
                "Void: wake from the Void experience 0");
        }
    }
}
