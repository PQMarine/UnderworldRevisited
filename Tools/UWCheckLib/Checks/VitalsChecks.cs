using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The reference audit of vitals and player data: the rules of UWPlayerVitals and UWPlayerFile
    /// that follow the original (UnderworldExhumed), each with the function it follows.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckVitals(UWDataImport.DataImport data)
        {
            Check.Group("Vitals and player data (reference audit 2026-10-12)");

            CheckNameLength(data);

            CheckSpellDuration();
            CheckPlayerDataRoundTrip();
            CheckCurseFloor();
            CheckFlaskSteps();
            CheckTrainerMana();
            CheckSkillRaiseModes();
            CheckPlayerCompute();
            CheckLoreReset();
            CheckLeeches(data);
            CheckMotionStateNoise();
            CheckPoisonMinute();
            CheckStatusPassEvents();
            CheckCombatShake();

            Check.Group("Vitals: what they tell, as events (cleanup step 3.6)");

            CheckVitalsEvents();
        }

        /// <summary>
        /// The callbacks of IUWVitalsHost are events on UWPlayerVitals: each is raised where the callback
        /// was called, in the same order, and nobody listening is what no host was.
        /// </summary>
        private void CheckVitalsEvents()
        {
            System.Collections.Generic.List<string> told = new System.Collections.Generic.List<string>();
            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            vitals.VitalsChanged += () => told.Add("vitals");
            vitals.DamageRecorded += () => told.Add("damage");
            vitals.Skills.MessageDue += line => told.Add("message");
            vitals.Needs.UnsteadyShakeDue += ticks => told.Add("unsteady " + ticks);
            vitals.StatusPassDue += () => told.Add("status pass");
            vitals.Spells.ActiveSpellsChanged += (haste, roaming, frozen, telekinesis) => told.Add("spells");

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(3, UWDamageTypes.None));
            ExpectInt("vitals events: a hit is recorded, then the flasks change",
                IndexOfSequence(told, "damage", "vitals"), 0);

            told.Clear();
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(0, UWDamageTypes.None));
            ExpectInt("vitals events: no damage, nothing told", told.Count, 0);

            int level = vitals.Skills.Level;

            vitals.Skills.ChangeExperience(100000, 1);
            ExpectBool("vitals events: a level-up is a message (level " + level + " -> " + vitals.Skills.Level + ")",
                vitals.Skills.Level > level && told.Contains("message"), true);

            told.Clear();
            vitals.Needs.ShakeAfterPassingOut();
            ExpectBool("vitals events: waking from a drink shakes 10 plus intoxication / 6",
                told.Count == 1 && told[0] == "unsteady " + (10 + (vitals.Needs.Intoxication / 6)), true);

            told.Clear();
            vitals.RequestStatusPass();
            ExpectBool("vitals events: the status pass is asked for", told.Contains("status pass"), true);

            told.Clear();
            vitals.Spells.EndAllSpells();
            ExpectBool("vitals events: clearing the spells tells the active spells", told.Contains("spells"), true);

            // Nobody listening: nothing is told and nothing breaks.
            UWPlayerVitals alone = new UWPlayerVitals(null, Session);

            alone.Initialise(null, UWPlayerVitals.StartValues.Default);
            Session.DamagePipeline.Apply(alone, UWDamageRequest.Plain(3, UWDamageTypes.None));
            alone.Needs.ShakeAfterPassingOut();
            alone.Skills.ChangeExperience(100000, 1);
            ExpectBool("vitals events: without listeners the vitals still change", alone.CurrentHP < alone.MaxHP, true);
        }

        /// <summary>COMBAT.C do_damage: only a blow or a missile shakes, level from the damage
        /// before the Easy halving / 4, at most 3, none when nothing was dealt.</summary>
        private void CheckCombatShake()
        {
            CountingVitalsHost host = new CountingVitalsHost();
            UWPlayerVitals vitals = host.Watch(new UWPlayerVitals(host, Session));

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(12, UWDamageTypes.Physical));
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(8, UWDamageTypes.Poison));
            ExpectInt("shake: plain damage (fall, poison, lava, trap) does not shake", host.Shakes, 0);

            // The blows go through the damage pipeline, on Easy.
            UWPlayerVitals.StartValues easy = UWPlayerVitals.StartValues.Default;

            easy.EasyDifficulty = true;

            UWPlayerVitals easyVitals = host.Watch(new UWPlayerVitals(host, Session));

            easyVitals.Initialise(null, easy);

            Session.DamagePipeline.Apply(easyVitals, Session.DamagePipeline.CreatureBlow(14, 0, false));
            ExpectInt("shake: a blow of 14, 7 on Easy, shakes at level 3", host.LastShakeLevel, 3);

            Session.DamagePipeline.Apply(easyVitals, Session.DamagePipeline.CreatureBlow(5, 0, false));
            ExpectInt("shake: a blow of 5 sets level 1 (overwriting)", host.LastShakeLevel, 1);

            Session.DamagePipeline.Apply(easyVitals, Session.DamagePipeline.CreatureBlow(1, 0, false));
            ExpectInt("shake: nothing dealt, no shake", host.Shakes, 2);
        }

        /// <summary>
        /// PLAYTIME.C duration_check and set_curmagic, USEITEMS.C UseFood: the status pass where a
        /// worn curse strikes comes when a spell begins or ends or the mushroom changes, never
        /// on a quiet tick.
        /// </summary>
        private void CheckStatusPassEvents()
        {
            CountingVitalsHost host = new CountingVitalsHost();
            UWPlayerVitals vitals = host.Watch(new UWPlayerVitals(host, Session));

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            host.StatusPasses = 0;

            for (int tick = 0; tick < 30; tick++)
                vitals.RunGameTick(0);

            ExpectInt("status pass: thirty quiet ticks run none (no curse while standing still)", host.StatusPasses, 0);

            vitals.Spells.TryAddActiveSpell(3, 1, 2);
            ExpectInt("status pass: a spell begins (set_curmagic)", host.StatusPasses, 1);

            vitals.RunGameTick(0);
            ExpectInt("status pass: a tick that only counts down runs none", host.StatusPasses, 1);

            vitals.RunGameTick(0);
            ExpectInt("status pass: the spell ends (duration_check)", host.StatusPasses, 2);

            vitals.Needs.AddHallucination();
            ExpectInt("status pass: the mushroom eaten (UseFood)", host.StatusPasses, 3);

            vitals.RunGameTick(0);
            ExpectInt("status pass: the mushroom wearing off", host.StatusPasses, 4);
        }

        /// <summary>PLAYTIME.C duration_check: the poison works on the global plyregen[1] % 3.</summary>
        private void CheckPoisonMinute()
        {
            UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());

            vitals.RunGameTick(0);
            vitals.ApplyPoison(5);
            vitals.RunGameTick(0);
            ExpectInt("poison: poisoned after tick 1, nothing on tick 2", (int)vitals.CurrentHP, 10);
            vitals.RunGameTick(0);
            ExpectInt("poison: tick 3 is the minute and hurts 5", (int)vitals.CurrentHP, 5);
            ExpectInt("poison: and drops to 4", vitals.Poison, 4);
        }

        /// <summary>PLAYMOVE.C set_sound: four more for any motion_state bit, also standing.</summary>
        private void CheckMotionStateNoise()
        {
            CountingVitalsHost host = new CountingVitalsHost { IsInMotionState = true };
            UWPlayerVitals vitals = host.Watch(new UWPlayerVitals(host, Session));

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            vitals.Noise.TickQuietness(UWPlayerTick.PitTicksPerSecond);
            ExpectInt("noise: standing in a motion state (floating, lava, shaking) is 4", vitals.Noise.Quietness,
                UWCritterRules.PlayerNoiseWater);

            CountingVitalsHost quiet = new CountingVitalsHost();
            UWPlayerVitals still = new UWPlayerVitals(quiet, Session);

            still.Initialise(null, UWPlayerVitals.StartValues.Default);
            still.Noise.TickQuietness(UWPlayerTick.PitTicksPerSecond);
            ExpectInt("noise: standing without one is 0", still.Noise.Quietness, 0);
        }

        /// <summary>USEITEMS.C UseMagic, the leeches: poison cleared, backfire(2), and line 0xE0
        /// (our 225) every time.</summary>
        private void CheckLeeches(UWDataImport.DataImport data)
        {
            UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);
            UWObject leeches = new UWObject((ushort)UWItemUse.LeechObjectId);
            RecordingUsePort port = new RecordingUsePort();
            UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());

            port.Register(Session);
            inventory.Backpack[2] = leeches;

            ExpectBool("leeches: used", Session.ItemUse.TryUseImmediately(leeches, data, vitals, inventory, UWUsedFrom.Pack), true);
            ExpectBool("leeches: the line comes without poison too", port.Log.Contains("say 225"), true);
            ExpectBool("leeches: they bite, at least 3 left", vitals.CurrentHP >= 3 && vitals.CurrentHP < 10, true);
            ExpectBool("leeches: used up", inventory.Backpack[2] == null, true);

            UWPlayerVitals weak = WoundedVitals(new FakeVitalsHost());
            UWObject more = new UWObject((ushort)UWItemUse.LeechObjectId);

            Session.DamagePipeline.Apply(weak, UWDamageRequest.Plain(7, UWDamageTypes.None));
            weak.ApplyPoison(5);
            inventory.Backpack[2] = more;
            Session.ItemUse.TryUseImmediately(more, data, weak, inventory, UWUsedFrom.Pack);
            RecordingUsePort.Remove(Session);
            ExpectInt("leeches: at 3 hit points they do not bite", (int)weak.CurrentHP, 3);
            ExpectInt("leeches: and still take the poison", weak.Poison, 0);
        }

        /// <summary>SKILLS.C get_skill clears the lore tries for Lore whatever the result;
        /// WORLDEV.C clear_loretry leaves the mobile objects themselves alone.</summary>
        private void CheckLoreReset()
        {
            CountingVitalsHost host = new CountingVitalsHost();
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.Intelligence = 1;

            UWPlayerVitals vitals = host.Watch(new UWPlayerVitals(host, Session));

            vitals.Initialise(null, start);

            int lore = UWPlayerSkills.FirstNamedSkillNumber + (int)UWSkill.Lore;

            vitals.Skills.SetSkillByNumber(lore, 5);
            ExpectBool("lore: a raise above twice Intelligence fails", vitals.Skills.TryIncreaseSkill(lore), false);
            ExpectInt("lore: and still clears the lore tries", host.Resets, 1);
            ExpectInt("lore: and notes the skill for level 1 (player->lore[1], 0xC3)", vitals.Record.LoreAt(1), 5);
            ExpectInt("lore: other levels untouched", vitals.Record.LoreAt(2), 0);

            System.Collections.Generic.List<UWObject> list = new System.Collections.Generic.List<UWObject>();

            for (int slot = 0; slot < UWLevArkLayout.MobileCount + 2; slot++)
                list.Add(new UWObject(1) { Heading = 6 });

            UWLoreCheck.ResetAttempts(list, null);
            ExpectInt("lore: a mobile slot keeps its heading (a creature's facing)", list[5].Heading, 6);
            ExpectInt("lore: a static slot forgets the attempt", list[UWLevArkLayout.MobileCount + 1].Heading, 2);
        }

        /// <summary>player.h name[0x1E], CHARGEN.C pickopt: 29 characters survive the player
        /// record, and the input stops at the box's edge - the widest name it takes still fits the
        /// creation screen's 120-pixel name label (UWCharacterCreationScreen.LabelWidth).</summary>
        private void CheckNameLength(UWDataImport.DataImport data)
        {
            string longName = "Bartholomew Smith of Britain1";

            ExpectInt("name: 29 characters", UWCharacterGeneration.MaxNameLength, 29);
            ExpectBool("name: 29 characters survive the player record",
                UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = longName }).Name == longName, true);
            ExpectBool("name: a 30th is cut",
                UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = longName + "X" }).Name == longName, true);

            UWFont font = data != null && data.GameData.Fonts != null ? data.GameData.Fonts.Get(UWFonts.FontType.CharacterGeneration) : null;

            if (font == null || !font.IsLoaded)
            {
                // The GOG archive the check unpacks carries no FONT*.SYS.
                Check.Pass("name: the widest name fits the label", "FONTCHAR.SYS not in this data folder, not measured");

                return;
            }

            const string Prompt = "Name: ";
            int spacing = UWTextLayout.CharacterSpacing;
            char widest = 'A';

            for (char ch = ' '; ch <= '~'; ch++)
            {
                if (font.MeasureText(ch.ToString(), 0, spacing) > font.MeasureText(widest.ToString(), 0, spacing))
                    widest = ch;
            }

            string typed = string.Empty;

            while (UWCharacterGeneration.AcceptsNameCharacter(typed.Length, font.MeasureText(Prompt + typed, 0, spacing)))
                typed += widest;

            int width = font.MeasureText(typed, 0, spacing);

            Check.Bool("name: the widest name the input takes fits the 120-pixel label ("
                + typed.Length + " x '" + widest + "', " + width + " px)", width <= 120, true);
        }

        /// <summary>
        /// THE SETTING SkillRaises: Highest always gives the chance point where it can
        /// come; Fixed rolls it from what loading cannot change, so the same raise ends the same way whatever
        /// the random stands at, and keeps the original's odds; Off rolls as before.
        /// </summary>
        private void CheckSkillRaiseModes()
        {
            IUWChoicesPort old = Session.Program.Choices;

            try
            {
                // Mana from 10 under Intelligence 14: 11 (half the attribute is not above), and the chance
                // point in 3 of Intelligence's range of 10 (14 - 11).
                int Raise(UWSkillRaiseEnum mode, int randomBefore)
                {
                    Session.Program.Choices = new FakeChoicesPort { SkillRaises = mode };

                    for (int i = 0; i < randomBefore; i++)
                        Session.Random.Next(100);

                    UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

                    start.Intelligence = 14;

                    UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost { DungeonLevelIndex = 0 }, Session);

                    vitals.Initialise(null, start);
                    vitals.Skills.SetSkillByNumber(UWPlayerSkills.ManaSkillNumber, 10);
                    vitals.Skills.TryIncreaseSkill(UWPlayerSkills.ManaSkillNumber);

                    return vitals.Skills.GetSkillByNumber(UWPlayerSkills.ManaSkillNumber);
                }

                ExpectInt("skill raises: Highest takes the chance point (10 to 12)", Raise(UWSkillRaiseEnum.Highest, 0), 12);
                ExpectInt("skill raises: ... wherever the random stands", Raise(UWSkillRaiseEnum.Highest, 7), 12);

                System.Collections.Generic.HashSet<int> fixedRaises = new System.Collections.Generic.HashSet<int>();

                for (int before = 0; before < 12; before++)
                    fixedRaises.Add(Raise(UWSkillRaiseEnum.Fixed, before));

                ExpectInt("skill raises: Fixed ends the same raise the same way, whatever the random (12 tries)", fixedRaises.Count, 1);

                System.Collections.Generic.HashSet<int> off = new System.Collections.Generic.HashSet<int>();

                for (int before = 0; before < 40; before++)
                    off.Add(Raise(UWSkillRaiseEnum.Off, before));

                ExpectBool("skill raises: Off still rolls (11 and 12 both come in 40 tries)", off.Contains(11) && off.Contains(12), true);

                // The fixed roll spreads evenly: over many characters and raises, the share below k is k / range.
                int range = 30;
                int below = 0;
                int count = 0;

                foreach (string name in new[] { "", "PQMarine", "asd", "Avatar", "Murgo" })
                {
                    for (int skill = 0; skill < 20; skill++)
                    {
                        for (int value = 0; value < 30; value++)
                        {
                            if (UWSkillRaise.FixedRoll(range, name, 15 + skill % 5, 20, 12 + value % 7, skill, value) < 10)
                                below++;

                            count++;
                        }
                    }
                }

                double share = below / (double)count;

                ExpectBool("skill raises: the fixed roll below 10 of 30 about a third of the time (" + share.ToString("0.000") + ")",
                    share > 0.30 && share < 0.37, true);
                // A group mantra's pick (Combat: three of the seven from attack) is fixed as well under Fixed,
                // and still rolled under Off. AdvanceGroup is private: called as Chant calls it.
                System.Reflection.MethodInfo group = typeof(UWShrineRules).GetMethod("AdvanceGroup",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                string ChantCombat(UWSkillRaiseEnum mode, int randomBefore)
                {
                    Session.Program.Choices = new FakeChoicesPort { SkillRaises = mode };

                    for (int i = 0; i < randomBefore; i++)
                        Session.Random.Next(100);

                    UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

                    start.Strength = 20;
                    start.Dexterity = 20;
                    start.Intelligence = 20;

                    UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost { DungeonLevelIndex = 0 }, Session);

                    vitals.Initialise(null, start);

                    for (int skill = 0; skill < 7; skill++)
                        vitals.Skills.SetSkillByNumber(skill, 5);

                    group.Invoke(Session.ShrineRules, new object[] { 3, vitals, (Action<int>)(index => { }), (Action<string>)(line => { }) });

                    System.Text.StringBuilder values = new System.Text.StringBuilder();

                    for (int skill = 0; skill < 7; skill++)
                        values.Append(vitals.Skills.GetSkillByNumber(skill)).Append(' ');

                    return values.ToString();
                }

                System.Collections.Generic.HashSet<string> groupFixed = new System.Collections.Generic.HashSet<string>();
                System.Collections.Generic.HashSet<string> groupOff = new System.Collections.Generic.HashSet<string>();

                for (int before = 0; before < 20; before++)
                {
                    groupFixed.Add(ChantCombat(UWSkillRaiseEnum.Fixed, before));
                    groupOff.Add(ChantCombat(UWSkillRaiseEnum.Off, before));
                }

                ExpectInt("skill raises: Fixed, the Combat mantra picks and raises the same way whatever the random (20 tries)", groupFixed.Count, 1);
                ExpectBool("skill raises: Off, its pick still rolled (" + groupOff.Count + " outcomes in 20 tries)", groupOff.Count > 1, true);

                ExpectBool("skill raises: the fixed roll differs with the name",
                    UWSkillRaise.FixedRoll(1000, "PQMarine", 20, 20, 20, 3, 10) != UWSkillRaise.FixedRoll(1000, "asd", 20, 20, 20, 3, 10), true);
            }
            finally
            {
                Session.Program.Choices = old;
            }
        }

        /// <summary>SKILLS.C get_skill does not call player_compute: a raise leaves the maximum
        /// mana; the shrine's player_compute(0) sets it.</summary>
        private void CheckTrainerMana()
        {
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.Intelligence = 24;

            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost { DungeonLevelIndex = 0 }, Session);

            vitals.Initialise(null, start);
            vitals.SetMana(20, 5);

            ExpectBool("trainer: a Mana raise succeeds", vitals.Skills.TryIncreaseSkill(UWPlayerSkills.ManaSkillNumber), true);
            ExpectInt("trainer: the maximum mana stays until the shrine or the next level", (int)vitals.MaxMana, 20);

            vitals.RecomputeMaxima();
            ExpectInt("trainer: player_compute then sets it from skill and Intelligence", (int)vitals.MaxMana,
                UWExperience.GetMaximumMana(vitals.Skills.GetSkill(UWSkill.Mana), 24));
            ExpectInt("trainer: and leaves the current mana", (int)vitals.CurrentMana, 5);
        }

        /// <summary>SKILLS.C player_compute(0) after a shrine mantra: the maximum vitality becomes
        /// 30 + level * strength / 5, the current vitality is left above it.</summary>
        private void CheckPlayerCompute()
        {
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.Strength = 20;
            start.Level = 5;
            start.FallbackMaxHP = 90;

            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost { DungeonLevelIndex = 0 }, Session);

            vitals.Initialise(null, start);
            ExpectInt("player_compute: the loaded maximum stays until then", (int)vitals.MaxHP, 90);

            vitals.RecomputeMaxima();
            ExpectInt("player_compute: maximum vitality 30 + 5 * 20 / 5", (int)vitals.MaxHP, 50);
            ExpectInt("player_compute: the current vitality is not cut", (int)vitals.CurrentHP, 90);
        }

        /// <summary>PANELS.C set_screen_frame and adjust_flasks: twelve steps, value * 12 / max in
        /// whole numbers, bubbles only at steps 1 to 7 and from the second picture on.</summary>
        private static void CheckFlaskSteps()
        {
            ExpectInt("flasks: twelve steps", UWFlasks.FillLevels, 12);
            ExpectInt("flasks: full is step 12", UWFlasks.GetLevel(30, 30), 12);
            ExpectInt("flasks: above the maximum stays 12", UWFlasks.GetLevel(113, 90), 12);
            ExpectInt("flasks: 10 of 30 is step 4", UWFlasks.GetLevel(10, 30), 4);
            ExpectInt("flasks: 1 of 13 shows nothing", UWFlasks.GetLevel(1, 13), 0);
            ExpectInt("flasks: no maximum shows nothing", UWFlasks.GetLevel(5, 0), 0);
            ExpectBool("flasks: bubbles at steps 1 to 7",
                UWFlaskAnimation.LowestLevel == 1 && UWFlaskAnimation.HighestLevel == 7, true);
            ExpectInt("flasks: a bubbling starts on the second picture", UWFlaskAnimation.FirstShownFrame, 1);
        }

        /// <summary>SPELLS.C backfire, which the curse and Bronus' book call: at three hit points
        /// or less nothing happens (no flash), above it at least three remain.</summary>
        private void CheckCurseFloor()
        {
            UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(8, UWDamageTypes.None));
            ExpectBool("curse: at 2 hit points it does not strike",
                Session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(5)).Landed, false);
            ExpectInt("curse: and the 2 stay 2 (no lift to 3)", (int)vitals.CurrentHP, 2);

            UWPlayerVitals strong = WoundedVitals(new FakeVitalsHost());

            ExpectBool("curse: at 10 hit points eight dice strike",
                Session.DamagePipeline.Apply(strong, UWDamageRequest.Curse(8)).Landed, true);
            ExpectInt("curse: and leaves at least 3", (int)strong.CurrentHP, 3);
            ExpectBool("curse: no dice, no strike", Session.DamagePipeline.Apply(strong, UWDamageRequest.Curse(0)).Landed, false);
        }

        /// <summary>
        /// PLAYER.DAT through the record's writers and back, in a scratch
        /// folder: the poison (bits 2-5 of word 0x5F, read_player_data loads it) survives.
        /// </summary>
        private void CheckPlayerDataRoundTrip()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "UWSelfCheck-vitals-" + System.Guid.NewGuid().ToString("N"));

            try
            {
                System.IO.Directory.CreateDirectory(folder);

                UWPlayerRecordUw1 record = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
                {
                    Name = "Selfcheck",
                    Strength = 20,
                    Dexterity = 20,
                    Intelligence = 20,
                    MaxVitality = 34,
                    MaxMana = 10
                });

                ExpectInt("player data: a fresh character is not poisoned", record.Poison, 0);

                UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

                vitals.Initialise(UWPlayerVitals.StartValues.Default, record);
                vitals.ApplyConversationValues(0x80, 20, 0, 7);
                record.SetQuest(UWPlayerRecordUw1.TalismanQuestFlag, 8);
                record.SetQuest(UWPlayerRecordUw1.DreamQuestFlag, 0x301);
                record.NoteLoreAt(1, 3);
                record.NoteLoreAt(8, 9);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, UWSaveCodec.PlayerFileName), record.ToBytes());

                UWPlayerRecordUw1 loaded = UWPlayerRecordUw1.Load(folder);

                ExpectInt("player data: poison 7 is read back from PLAYER.DAT", loaded.Poison, 7);
                ExpectInt("player data: the hit points beside it are unchanged", loaded.Vitality, 20);
                ExpectInt("player data: the dream word keeps dreams 8 and 9 (0x6F)",
                    loaded.GetQuest(UWPlayerRecordUw1.DreamQuestFlag), 0x301);
                ExpectInt("player data: the talismans beside it stay a byte",
                    loaded.GetQuest(UWPlayerRecordUw1.TalismanQuestFlag), 8);
                ExpectInt("player data: the first game variable after the dreams is untouched",
                    loaded.GetVariable(0), 0);
                ExpectInt("player data: Lore of level 1 at 0xC3", loaded.Record[0xC3], 3);
                ExpectInt("player data: Lore of level 8 at 0xCA, past the eight", loaded.Record[0xCA], 9);

                // Loading keeps the player object's hit points, not the record's (INVSAVE.C getPlayerInvCopy).
                loaded.Record[UWPlayerRecordLayout.Vitality] = 5;
                ExpectInt("player data: the hit points loaded are the player object's", loaded.Vitality, 20);
            }
            finally
            {
                try
                {
                    System.IO.Directory.Delete(folder, true);
                }
                catch (System.IO.IOException)
                {
                }
            }
        }

        /// <summary>PLAYTIME.C duration_check and dispel_spell: a spell of stability S lasts S
        /// ticks, the last spell moves into a freed slot, Levitate and Fly become Slow Fall for
        /// one more tick.</summary>
        private void CheckSpellDuration()
        {
            UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());

            vitals.Spells.TryAddActiveSpell(3, 1, 3);

            vitals.RunGameTick(0);
            vitals.RunGameTick(0);
            ExpectInt("spell duration: stability 3 still runs after two ticks", vitals.Spells.ActiveSpells.Count, 1);
            ExpectInt("spell duration: and stands at one", vitals.Spells.ActiveSpells[0].Stability, 1);

            vitals.RunGameTick(0);
            ExpectInt("spell duration: the third tick ends it", vitals.Spells.ActiveSpells.Count, 0);

            // Three spells, the first ends: the last moves into its slot (C, B, not B, C).
            vitals.Spells.TryAddActiveSpell(3, 1, 1);
            vitals.Spells.TryAddActiveSpell(3, 2, 20);
            vitals.Spells.TryAddActiveSpell(3, 3, 20);
            vitals.RunGameTick(0);
            ExpectBool("spell slots: the last spell takes the freed first slot",
                vitals.Spells.ActiveSpells.Count == 2 && vitals.Spells.ActiveSpells[0].MinorClass == 3
                && vitals.Spells.ActiveSpells[1].MinorClass == 2, true);
            ExpectBool("spell slots: the moved spell is counted down in the same pass",
                vitals.Spells.ActiveSpells[0].Stability == 19 && vitals.Spells.ActiveSpells[1].Stability == 19, true);

            vitals.Spells.CancelActiveSpell(0);
            ExpectBool("spell slots: cancelling keeps the other", vitals.Spells.ActiveSpells.Count == 1
                && vitals.Spells.ActiveSpells[0].MinorClass == 2, true);
            vitals.Spells.CancelActiveSpell(0);

            // Fly at its end: Slow Fall with stability one, gone on the next tick.
            vitals.Spells.TryAddActiveSpell(1, 5, 1);
            vitals.RunGameTick(0);
            ExpectBool("spell duration: Fly turns into Slow Fall with stability one",
                vitals.Spells.ActiveSpells.Count == 1 && vitals.Spells.ActiveSpells[0].MinorClass == 2
                && vitals.Spells.ActiveSpells[0].Stability == 1, true);
            vitals.RunGameTick(0);
            ExpectInt("spell duration: the Slow Fall ends on the next tick", vitals.Spells.ActiveSpells.Count, 0);

            // A fresh Fly cancelled by its icon: the same dispel, Slow Fall "nearly done".
            vitals.Spells.TryAddActiveSpell(1, 5, 20);
            vitals.Spells.CancelActiveSpell(0);
            ExpectBool("spell icon: a cancelled fresh Fly becomes Slow Fall with stability one",
                vitals.Spells.ActiveSpells.Count == 1 && vitals.Spells.ActiveSpells[0].MinorClass == 2
                && vitals.Spells.ActiveSpells[0].Stability == 1, true);
            vitals.Spells.CancelActiveSpell(0);
        }
    }
}
