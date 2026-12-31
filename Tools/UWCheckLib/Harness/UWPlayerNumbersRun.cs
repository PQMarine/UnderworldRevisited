using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A PLAYER'S NUMBERS THROUGH EVERY RULE THAT MOVES THEM: a record given to a session of its game, its vitals begun as
    /// the game begins them, and a fixed row of steps with fixed dice - damage, mana, poison, drink, food, spells, ticks,
    /// experience, skills, sleep, a conversation, the clock. After each step what the vitals say and the bytes of the
    /// record. For the pins (PlayerNumbers) and for a look at whole folders of saves.
    /// </summary>
    public static class UWPlayerNumbersRun
    {
        private const int Seed = 4711;

        /// <summary>One line per step: its name, the vitals' numbers, the record's and the workspace's hash.</summary>
        public static List<string> Of(DataImport data, UWPlayerFile file)
        {
            bool isUw1 = file is UWPlayerRecordUw1;
            UWGameSession session = new UWGameSession(isUw1 ? UWGameProfiles.Uw1 : UWGameProfiles.Uw2, Seed);
            UWSessionPlayer player = session.PlayerState;
            List<string> lines = new List<string>();

            player.Record.Replace(file);

            if (isUw1)
                player.BeginFirstGame(data).Initialise(UWPlayerVitals.StartValues.Default, file);
            else
                player.BeginSecondGame(data);

            UWPlayerVitals vitals = player.Vitals;
            int deaths = 0;
            int changes = 0;

            vitals.Died += () => deaths++;
            vitals.VitalsChanged += () => changes++;

            void Step(string name, Action act)
            {
                act();
                lines.Add(name + " | " + Numbers(vitals) + " | died " + deaths + " told " + changes + " | " + Hash(WithoutEndedSpells(file)) + " "
                    + Hash(file.Workspace));
            }

            void Hurt(UWDamageRequest request) => session.DamagePipeline.Apply(vitals, request);

            void Ticks(int count)
            {
                for (int at = 0; at < count; at++)
                    vitals.RunGameTick(0);
            }

            Step("begin", () => { });
            Step("trap 7", () => Hurt(UWDamageRequest.Trap(7)));
            Step("drain 2", () => Hurt(UWDamageRequest.VoidDrain(2)));
            Step("heal 5", () => vitals.Heal(5));
            Step("heal 300", () => vitals.Heal(300));
            Step("mana -3", () => vitals.SpendMana(3));
            Step("mana +2", () => vitals.AddMana(2));
            Step("mana -500", () => vitals.SpendMana(500));
            Step("mana spell 3", () => vitals.RestoreManaFromSpell(3));
            Step("mana +300", () => vitals.AddMana(300));
            Step("mana cap", vitals.CapManaOnLevelChange);
            Step("poison 6", () => vitals.ApplyPoison(6));
            Step("poison 3", () => vitals.ApplyPoison(3));
            Step("minute", () => Ticks(4));
            Step("poison 20", () => vitals.ApplyPoison(20));
            Step("toadstool", vitals.PoisonFromToadstool);
            Step("cure", vitals.CurePoison);
            Step("drink 8", () => vitals.Needs.Drink(8));
            Step("drink 60", () => vitals.Needs.Drink(60));
            Step("sober 20", () => vitals.Needs.ReduceIntoxication(20));
            Step("mushroom", vitals.Needs.AddHallucination);
            Step("hallucination", vitals.Needs.StartHallucination);
            Step("levitate", () => vitals.Spells.TryAddActiveSpell(1, 3, 30));
            Step("light", () => vitals.Spells.TryAddActiveSpell(0, 5, 9));
            Step("speed", () => vitals.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.SpeedEffectMinor, 200));
            Step("fourth", () => vitals.Spells.TryAddActiveSpell(3, 1, 12));
            Step("half cycle", () => Ticks(13));
            Step("end levitate", () => vitals.Spells.CancelActiveSpell(0));
            Step("tick", () => Ticks(1));
            Step("fly", () => vitals.Spells.TryAddActiveSpell(1, 5, 2));
            Step("ticks 5", () => Ticks(5));
            Step("end speed", () => vitals.Spells.EndSpellEffect(UWMiscSpellRules.MajorClass, UWMiscSpellRules.SpeedEffectMinor));
            Step("missile ward", () => vitals.Spells.TryAddActiveSpell(3, 1, 0));
            Step("ticks 60", () => Ticks(60));
            Step("end all", vitals.Spells.EndAllSpells);
            Step("eat 30", () => vitals.Needs.ChangeHunger(30));
            Step("starve", () => vitals.Needs.ChangeHunger(-300));
            Step("eat 100", () => vitals.Needs.ChangeHunger(100));
            Step("too full", () => vitals.Needs.ChangeHunger(250));
            Step("ticks 900", () => Ticks(900));
            Step("experience 3000", () => vitals.Skills.ChangeExperience(3000, 5));
            Step("experience -500", () => vitals.Skills.ChangeExperience(-500, 5));
            Step("experience 60000", () => vitals.Skills.ChangeExperience(60000, 8));

            for (int skill = 0; skill < UWPlayerSkills.SkillNumberCount; skill++)
            {
                int number = skill;

                Step("raise skill " + number, () => vitals.Skills.TryIncreaseSkill(number));
            }

            Step("spend point", vitals.Skills.SpendSkillPoint);
            Step("advance combat", () => vitals.Skills.GrantSkillAdvance(UWPlayerSkills.CombatSkillGroup));
            Step("advance magic", () => vitals.Skills.GrantSkillAdvance(UWPlayerSkills.MagicSkillGroup));
            Step("advance others", () => vitals.Skills.GrantSkillAdvance(UWPlayerSkills.OtherSkillGroup));
            Step("set skill 9", () => vitals.Skills.SetSkillByNumber(9, 27));
            Step("set skill 0", () => vitals.Skills.SetSkillByNumber(0, 99));
            Step("orb", () => vitals.SetMana(10, 20));
            Step("maxima", vitals.RecomputeMaxima);
            Step("sleep", () => vitals.RegenerateOnSleep(4, 3));
            Step("rest 5", () => vitals.Needs.ReduceFatigue(5));
            Step("rested", vitals.Needs.ClearFatigue);
            Step("clock 77", () => vitals.AdvanceClock(77));
            Step("clock hours", () => vitals.AdvanceClockHours(9));
            Step("clock minutes", () => vitals.AdvanceClockMinutes(35));
            Step("easy step", vitals.ReportEasyMovementStep);
            Step("talk", () => vitals.ApplyConversationValues(200, 11, 9, 5));
            Step("talk above", () => vitals.ApplyConversationValues(256 + 40, 300, 299, 19));
            Step("level again", vitals.RecomputeMaxima);
            Step("hurt above", () => Hurt(UWDamageRequest.Trap(3)));
            Step("restore", vitals.Restore);
            Step("feed", () => vitals.Needs.FeedTo(300));
            Step("mushrooms 2", () => vitals.Needs.SetHallucination(2));
            Step("death", () => Hurt(UWDamageRequest.Trap(400)));
            Step("dead ticks", () => Ticks(31));
            Step("heal fully", vitals.HealFully);
            Step("talk to death", () => vitals.ApplyConversationValues(1, 0, 0, 0));
            Step("vitality", vitals.HealFully);

            player.Clear();

            return lines;
        }

        private static string Numbers(UWPlayerVitals vitals)
        {
            List<string> numbers = new List<string>
            {
                vitals.CurrentHP + "/" + vitals.MaxHP, vitals.CurrentMana + "/" + vitals.MaxMana,
                vitals.Skills.Strength + " " + vitals.Skills.Dexterity + " " + vitals.Skills.Intelligence, "exp " + vitals.Skills.Experience + " " + vitals.Skills.Level
                    + " " + vitals.Skills.SkillPoints + " " + vitals.Skills.SkillPointsTotal,
                "hunger " + vitals.Needs.Hunger + " " + vitals.Needs.Fatigue + " " + vitals.Needs.MealHealCounter + " " + vitals.Needs.Counter3C,
                "drink " + vitals.Needs.Intoxication + " " + vitals.Needs.Hallucination + " poison " + vitals.Poison, "clock " + vitals.ClockValue,
                vitals.IsEasyDifficulty ? "easy" : "standard"
            };
            List<string> skills = new List<string>();

            for (int skill = 0; skill < UWPlayerSkills.SkillNumberCount; skill++)
                skills.Add(vitals.Skills.GetSkillByNumber(skill).ToString());

            numbers.Add("skills " + string.Join(" ", skills));

            foreach (UWActiveSpellEffect spell in vitals.Spells.ActiveSpells)
                numbers.Add("spell " + spell.MajorClass + "/" + spell.MinorClass + " " + spell.Stability);

            return string.Join(", ", numbers);
        }

        /// <summary>The record with the spells' slots past the count emptied: what ended spells leave there is nothing.</summary>
        private static byte[] WithoutEndedSpells(UWPlayerFile file)
        {
            byte[] record = (byte[])file.Record.Clone();

            for (int slot = file.ActiveSpellCount; slot < UWPlayerFile.MaxActiveSpells; slot++)
                UWBinary.Write16(record, UWPlayerRecordLayout.ActiveSpells + (2 * slot), 0);

            return record;
        }

        private static string Hash(byte[] bytes)
        {
            uint hash = 2166136261u;

            foreach (byte dataByte in bytes)
                hash = (hash ^ dataByte) * 16777619u;

            return hash.ToString("X8");
        }
    }
}
