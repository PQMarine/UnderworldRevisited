using System.Globalization;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The mirror hygiene: the engine-free core as the
    /// original's integers, tables and tick rates, pinned so that any change of its numbers shows. Each
    /// group records a set of situations; a change that moves one of them says why in its commit.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// HIT POINTS AND MANA THROUGH THE SITUATIONS OF A GAME: damage, healing over time, the
        /// regeneration ticks, mana spent and regained, a night, a potion, a conversation's values,
        /// Tybal's orb, and several save and load cycles through PLAYER.DAT. Recorded on the float
        /// vitals before they became the original's integers (PLAYER.DAT 0x35-0x38
        /// are bytes; 10.27), and the integers give the same numbers: nothing in the game ever made
        /// a fraction.
        /// </summary>
        private void CheckIntegerVitals(UWDataImport.DataImport data)
        {
            Check.Group("Vitals as the original's integers (cleanup phase 10, wave 3)");

            // Damage: a plain hit, a blow on Easy (halved), a curse down to its floor, a drain.
            UWPlayerVitals vitals = MirrorVitals(new FakeVitalsHost(), 30, 20, -1, -1, false);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(7, UWDamageTypes.None));
            Check.Str("situations: a plain hit of 7", VitalsLine(vitals), "23/30 20/20");
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Fall(5));
            Check.Str("situations: a fall of 5", VitalsLine(vitals), "18/30 20/20");
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(8));
            Check.Str("situations: a curse of eight dice stops at three", VitalsLine(vitals), "3/30 20/20");
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.VoidDrain(5));
            Check.Str("situations: the Void's drain stops at zero", VitalsLine(vitals), "0/30 20/20");

            UWPlayerVitals easy = MirrorVitals(new FakeVitalsHost(), 30, 20, -1, -1, true);

            Session.DamagePipeline.Apply(easy, Session.DamagePipeline.CreatureBlow(9, 0, false));
            Session.DamagePipeline.Apply(easy, Session.DamagePipeline.CreatureBlow(1, 0, false));
            Check.Str("situations: blows of 9 and 1 on Easy, halved", VitalsLine(easy), "26/30 20/20");

            // Healing over time: 48 player ticks wounded (two five-minute blocks with the Strength
            // check, sixteen minutes of mana), then a Ring of Regeneration and Mana Regeneration.
            FakeVitalsHost host = new FakeVitalsHost();
            UWPlayerVitals healing = MirrorVitals(host, 30, 20, 10, 5, false);

            for (int tick = 0; tick < 48; tick++)
                healing.RunGameTick(0);

            Check.Str("situations: 48 ticks of healing and mana", VitalsLine(healing), "10/30 8/20");

            host.Regeneration = UWWornRegeneration.HealthBit | UWWornRegeneration.ManaBit;

            for (int tick = 0; tick < 5; tick++)
                healing.RunGameTick(0);

            Check.Str("situations: five ticks with both regeneration rings", VitalsLine(healing), "15/30 13/20");

            for (int tick = 0; tick < 30; tick++)
                healing.RunGameTick(0);

            Check.Str("situations: the rings stop at the maxima", VitalsLine(healing), "30/30 20/20");

            // Poison over the minutes.
            UWPlayerVitals poisoned = MirrorVitals(new FakeVitalsHost(), 30, 20, -1, -1, false);

            poisoned.ApplyPoison(4);

            for (int tick = 0; tick < 15; tick++)
                poisoned.RunGameTick(0);

            Check.Str("situations: a poison of 4 over fifteen ticks", VitalsLine(poisoned) + " poison " + poisoned.Poison,
                "20/30 20/20 poison 0");

            // Mana spent and regained: a cast's cost, the mana spells, the mushroom, a night.
            UWPlayerVitals mana = MirrorVitals(new FakeVitalsHost(), 30, 40, 12, 40, false);

            mana.SpendMana(27);
            Check.Str("situations: 27 mana spent", VitalsLine(mana), "12/30 13/40");
            mana.SpendMana(20);
            Check.Str("situations: more than is left stops at zero", VitalsLine(mana), "12/30 0/40");
            mana.RestoreManaFromSpell(3);
            Check.Str("situations: restore mana of subclass 3", VitalsLine(mana), "12/30 13/40");
            mana.AddMana(2);
            Check.Str("situations: the mushroom's 2", VitalsLine(mana), "12/30 15/40");
            mana.RegenerateOnSleep(2, 1);
            Check.Str("situations: a night (hit points 2, mana 1)", VitalsLine(mana), "20/30 27/40");
            mana.RegenerateOnSleep(-1, -1);
            Check.Str("situations: a night without the shares (one point each, six more mana)", VitalsLine(mana), "21/30 34/40");

            // A potion, Greater Heal and the conversation's values.
            UWPlayerVitals potion = MirrorVitals(new FakeVitalsHost(), 30, 20, 4, 3, false);

            potion.Heal(9);
            Check.Str("situations: a healing potion of 9", VitalsLine(potion), "13/30 3/20");
            potion.Heal(40);
            Check.Str("situations: more than the maximum stops at it", VitalsLine(potion), "30/30 3/20");
            Session.DamagePipeline.Apply(potion, UWDamageRequest.Plain(20, UWDamageTypes.None));
            potion.ApplyConversationValues(potion.Needs.Hunger, 25, 17, potion.Poison);
            Check.Str("situations: a conversation sets 25 and 17", VitalsLine(potion), "25/30 17/20");
            potion.ApplyConversationValues(potion.Needs.Hunger, 99, 99, potion.Poison);
            // Stored as it is, above the maximum, as the original's CONVVARS.C.
            Check.Str("situations: a conversation's value above the maximum stays", VitalsLine(potion), "99/30 99/20");
            Session.DamagePipeline.Apply(potion, UWDamageRequest.Plain(29, UWDamageTypes.None));
            potion.HealFully();
            Check.Str("situations: Greater Heal (the mana above the maximum stays)", VitalsLine(potion), "30/30 99/20");
            // The second game's change of level: restore_mana(ThePlayer, 0) caps it (E8f, D47; where it works at all is
            // IUWPlayerVariant.MayRestoreMana's, pinned in the game profile checks).
            potion.CapManaOnLevelChange();
            Check.Str("situations: a change of level caps the mana (restore_mana 0)", VitalsLine(potion), "30/30 20/20");
            potion.SpendMana(5);
            potion.CapManaOnLevelChange();
            Check.Str("situations: below the maximum the change of level adds nothing", VitalsLine(potion), "30/30 15/20");

            // A level-up recomputes the maxima and leaves the current values (player_compute).
            UWPlayerVitals.StartValues strong = UWPlayerVitals.StartValues.Default;

            strong.Strength = 23;
            strong.Intelligence = 19;
            strong.ManaSkill = 11;
            strong.Level = 6;
            strong.FallbackMaxHP = 50;
            strong.FallbackCurrentHP = 41;

            UWPlayerVitals level = new UWPlayerVitals(new FakeVitalsHost { DungeonLevelIndex = 0 }, Session);

            level.Initialise(null, strong);
            level.SpendMana(5);
            level.RecomputeMaxima();
            Check.Str("situations: the maxima of a shrine's mantra", VitalsLine(level),
                "41/" + (30 + (6 * 23 / 5)) + " " + (UWExperience.GetMaximumMana(11, 19) - 5) + "/" + UWExperience.GetMaximumMana(11, 19));

            // Tybal's orb takes the mana in his lair and gives it back.
            UWPlayerVitals orb = MirrorVitals(new FakeVitalsHost(), 30, 20, 30, 11, false);

            orb.SetMana(0, 0);
            Check.Str("situations: the orb takes the mana", VitalsLine(orb), "30/30 0/0");
            orb.SetMana(20, 20);
            Check.Str("situations: and gives it back", VitalsLine(orb), "30/30 20/20");

            CheckVitalsSaveCycles(data);
        }

        /// <summary>Three save and load cycles through PLAYER.DAT (our writer, then the reader the
        /// game loads with): the numbers between come back as they went in, and a wounded,
        /// half-spent character keeps healing from where it was.</summary>
        private void CheckVitalsSaveCycles(UWDataImport.DataImport data)
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "UWSelfCheck-mirror-" + System.Guid.NewGuid().ToString("N"));

            try
            {
                System.IO.Directory.CreateDirectory(folder);

                string playerFile = System.IO.Path.Combine(folder, UWSaveCodec.PlayerFileName);

                System.IO.File.WriteAllBytes(playerFile, UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
                {
                    Name = "Selfcheck", Strength = 20, Dexterity = 20, Intelligence = 20, MaxVitality = 34, MaxMana = 18
                }).ToBytes());

                data.Session.PlayerState.Record.Replace(UWPlayerRecordUw1.Load(folder));

                FakeVitalsHost host = new FakeVitalsHost();
                UWPlayerVitals vitals = new UWPlayerVitals(host, Session);

                vitals.Initialise(data, UWPlayerVitals.StartValues.Default);

                string cycles = VitalsLine(vitals);

                for (int cycle = 0; cycle < 3; cycle++)
                {
                    Session.DamagePipeline.Apply(vitals, UWDamageRequest.Plain(5 + cycle, UWDamageTypes.None));
                    vitals.SpendMana(4);

                    for (int tick = 0; tick < 24; tick++)
                        vitals.RunGameTick(0);

                    string before = VitalsLine(vitals);

                    UWPlayerRecordUw1 saved = data.Session.PlayerState.Record.FileUw1;

                    System.IO.File.WriteAllBytes(playerFile, saved.ToBytes());

                    data.Session.PlayerState.Record.Replace(UWPlayerRecordUw1.Load(folder));
                    vitals = new UWPlayerVitals(host, Session);
                    vitals.Initialise(data, UWPlayerVitals.StartValues.Default);

                    Check.Str("save cycles: cycle " + (cycle + 1) + " loads what it saved", VitalsLine(vitals), before);

                    cycles += " | " + before;
                }

                Check.Str("save cycles: three cycles of a hit, a cast and two five-minute blocks", cycles,
                    "34/34 18/18 | 30/34 16/18 | 24/34 15/18 | 18/34 14/18");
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

        /// <summary>
        /// THE ORIGINAL'S SQUARE ROOT (cSqRt, five Newton rounds; UWVanillaMath.Sqrt), which the
        /// creature brain takes for the follower's jump and the
        /// aim's pitch, not an exact root rounded down. The roots
        /// of every value the brain can ask for (up to 2 * 512 squared eighths) are pinned in
        /// Pins/vanilla-sqrt.txt.
        /// </summary>
        private static void CheckVanillaSqrt(CheckContext context)
        {
            Check.Group("The original's square root in the brain (cleanup phase 10, wave 3)");

            ExpectInt("sqrt: 255 gives 16 - five rounds still swing above 15", UWVanillaMath.Sqrt(255), 16);
            ExpectInt("sqrt: 3 gives 2", UWVanillaMath.Sqrt(3), 2);
            ExpectInt("sqrt: 2 gives 1", UWVanillaMath.Sqrt(2), 1);
            ExpectInt("sqrt: 256 gives 16", UWVanillaMath.Sqrt(256), 16);
            ExpectInt("sqrt: 288 gives 17 (from 0x40)", UWVanillaMath.Sqrt(288), 17);
            ExpectInt("sqrt: 70000 gives 264 (from 0x400)", UWVanillaMath.Sqrt(70000), 264);
            ExpectInt("sqrt: 524288, a level's diagonal in eighths squared, gives 724", UWVanillaMath.Sqrt(524288), 724);
            ExpectInt("sqrt: 0x1000000 gives 4096 (from 0x4000)", UWVanillaMath.Sqrt(0x1000000), 4096);
            ExpectInt("sqrt: 28800, the darkening's largest, gives 169", UWVanillaMath.Sqrt(28800), 169);

            int notFloor = 0;
            string first = string.Empty;

            for (int value = 0; value <= 0xFFFF; value++)
            {
                if (UWVanillaMath.Sqrt(value) == (int)System.Math.Sqrt(value))
                    continue;

                if (notFloor < 8)
                    first += (first.Length > 0 ? " " : string.Empty) + value + ":" + UWVanillaMath.Sqrt(value);

                notFloor++;
            }

            Check.Str("sqrt: of 0 to 0xFFFF this many are not the root rounded down, the first", notFloor + " - " + first,
                "120 - 3:2 8:3 24:5 35:6 120:11 143:12 168:13 195:14");

            System.Collections.Generic.SortedDictionary<string, string> now =
                new System.Collections.Generic.SortedDictionary<string, string>(System.StringComparer.Ordinal);

            PinSqrtRange(now, 0, 0xFF);
            PinSqrtRange(now, 0x100, 0xFFFF);
            PinSqrtRange(now, 0x10000, 0x80000);

            ComparePins(context, "vanilla-sqrt.txt", "vanilla sqrt", now, key => "ranges");
        }

        /// <summary>
        /// THE FINE HEADING BY THE ORIGINAL'S TABLE ARCTANGENT (UWCritterBrain.FineHeadingOf as
        /// turn_real_fine computes it, UWVanillaMath.Atan2; not Math.Atan2 rounded): the two tables against their formula
        /// and UW.EXE, a few vectors by
        /// name, how many headings moved, and the headings of every vector within the casting
        /// range pinned in Pins/fine-headings.txt.
        /// </summary>
        private static void CheckFineHeadings(CheckContext context)
        {
            Check.Group("The fine heading by the original's table arctangent (cleanup phase 10, wave 3)");

            int formulaMisses = 0;

            for (int at = 0; at <= 128; at++)
            {
                double ratio = at / 128.0;

                if (UWVanillaMath.ArcSineTable[at] != (int)System.Math.Floor(System.Math.Asin(ratio) * 0x8000 / System.Math.PI)
                    || UWVanillaMath.ArcCosineTable[at] != (int)System.Math.Floor(System.Math.Acos(ratio) * 0x8000 / System.Math.PI))
                    formulaMisses++;
            }

            ExpectInt("tables: 129 entries each", UWVanillaMath.ArcSineTable.Length + UWVanillaMath.ArcCosineTable.Length, 258);
            ExpectInt("tables: every entry the formula floor(asin or acos(i / 128) * 0x8000 / pi)", formulaMisses, 0);
            CheckArcTablesInExe(context);

            Check.Str("atan2: the axes and the diagonals of a unit vector",
                UWVanillaMath.Atan2(0, 0x7FFF) + " " + UWVanillaMath.Atan2(0x7FFF, 0) + " " + UWVanillaMath.Atan2(0, -0x8000) + " "
                + UWVanillaMath.Atan2(-0x8000, 0) + " " + UWVanillaMath.Atan2(0x5A82, 0x5A82) + " " + UWVanillaMath.Atan2(-0x5A82, -0x5A82),
                "0 16384 32768 49152 8191 40959");

            Check.Str("headings: +Y, +X, -Y, -X", UWCritterBrain.FineHeadingOf(0, 5) + " " + UWCritterBrain.FineHeadingOf(5, 0) + " "
                + UWCritterBrain.FineHeadingOf(0, -5) + " " + UWCritterBrain.FineHeadingOf(-5, 0), "0 64 128 192");
            Check.Str("headings: the diagonals 8/8, 8/-8, -8/-8, -8/8 (the root of 128 is 11; atan2 gave 32 96 160 224)",
                UWCritterBrain.FineHeadingOf(8, 8) + " " + UWCritterBrain.FineHeadingOf(8, -8) + " "
                + UWCritterBrain.FineHeadingOf(-8, -8) + " " + UWCritterBrain.FineHeadingOf(-8, 8), "34 95 162 223");
            Check.Str("headings: the shortest diagonals 1/1 and -1/1 lie on the x axis (length 1, both components 1.0)",
                UWCritterBrain.FineHeadingOf(1, 1) + " " + UWCritterBrain.FineHeadingOf(-1, 1), "64 192");
            ExpectInt("headings: the zero vector", UWCritterBrain.FineHeadingOf(0, 0), 0);

            // How many headings differ from Math.Atan2 rounded to the nearest.
            System.Collections.Generic.SortedDictionary<int, int> movedCounts = new System.Collections.Generic.SortedDictionary<int, int>();
            int vectors = 0;
            int[] all = new int[127 * 127];

            for (int dy = -63; dy <= 63; dy++)
            {
                for (int dx = -63; dx <= 63; dx++)
                {
                    int heading = UWCritterBrain.FineHeadingOf(dx, dy);

                    all[((dy + 63) * 127) + dx + 63] = heading;

                    if (dx == 0 && dy == 0)
                        continue;

                    vectors++;

                    int before = (int)System.Math.Round(System.Math.Atan2(dx, dy) * 128.0 / System.Math.PI) & 0xFF;
                    int moved = ((heading - before + 0x80) & 0xFF) - 0x80;

                    if (moved != 0)
                    {
                        movedCounts.TryGetValue(moved, out int count);
                        movedCounts[moved] = count + 1;
                    }
                }
            }

            string movedText = string.Empty;

            foreach (System.Collections.Generic.KeyValuePair<int, int> entry in movedCounts)
                movedText += (movedText.Length > 0 ? " " : string.Empty) + entry.Key.ToString("+0;-0", CultureInfo.InvariantCulture) + ":" + entry.Value;

            Check.Str("headings: of the " + vectors + " vectors up to 63 eighths either way, moved against the rounded atan2", movedText,
                "-32:1 -31:1 -5:8 -4:8 -2:54 -1:212 +1:7608 +2:198 +3:54 +5:8 +6:8 +32:2");

            System.Collections.Generic.SortedDictionary<string, string> now =
                new System.Collections.Generic.SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int dy = -16; dy <= 16; dy++)
            {
                string row = string.Empty;

                for (int dx = -16; dx <= 16; dx++)
                    row += (dx > -16 ? " " : string.Empty) + UWCritterBrain.FineHeadingOf(dx, dy);

                now[string.Format(CultureInfo.InvariantCulture, "dy {0:+00;-00; 00}, dx -16..16", dy)] = row;
            }

            now["all of -63..63 squared, row by row"] = string.Format(CultureInfo.InvariantCulture, "{0} {1:X8}", all.Length, Crc32(all));

            ComparePins(context, "fine-headings.txt", "fine headings", now, key => "rows");
        }

        /// <summary>The two tables against UW.EXE beside the data folder, where it is the GOG build
        /// (547,248 bytes): seg063 at paragraph 0x5624 of the load image, the arcsine at +0x762,
        /// the arccosine at +0x864.</summary>
        private static void CheckArcTablesInExe(CheckContext context)
        {
            string exePath = null;

            foreach (string candidate in new[]
            {
                System.IO.Path.Combine(context.DataPath ?? string.Empty, "UW.EXE"),
                System.IO.Path.Combine(context.DataPath ?? string.Empty, "..", "UW.EXE")
            })
            {
                if (System.IO.File.Exists(candidate))
                {
                    exePath = candidate;

                    break;
                }
            }

            byte[] exe = exePath != null ? System.IO.File.ReadAllBytes(exePath) : null;

            if (exe == null || exe.Length != 547248)
            {
                Check.Pass("tables: as in UW.EXE", exe == null ? "no UW.EXE beside the data folder, not compared" : "not the GOG build, not compared");

                return;
            }

            int segment = ((exe[8] | (exe[9] << 8)) * 16) + (0x5624 * 16);
            int misses = 0;

            for (int at = 0; at <= 128; at++)
            {
                if ((short)(exe[segment + 0x762 + (at * 2)] | (exe[segment + 0x763 + (at * 2)] << 8)) != UWVanillaMath.ArcSineTable[at]
                    || (short)(exe[segment + 0x864 + (at * 2)] | (exe[segment + 0x865 + (at * 2)] << 8)) != UWVanillaMath.ArcCosineTable[at])
                    misses++;
            }

            ExpectInt("tables: every entry as in UW.EXE", misses, 0);
        }

        /// <summary>
        /// THE ROUNDINGS BY NAME (UWRounding): what each of the three does at the
        /// halves and below zero, and the rule sites that go through them keeping what
        /// they do - the eighth of a yaw on a half (to even), the heading byte (truncated, the
        /// original's shift), the noise of a walk (truncated, the original's division).
        /// </summary>
        private void CheckRounding()
        {
            Check.Group("Rounding by name (cleanup phase 10, wave 3)");

            Check.Str("half to even: 0.5 1.5 2.5 -0.5 -1.5 -2.5 2.4999",
                UWRounding.HalfToEven(0.5) + " " + UWRounding.HalfToEven(1.5) + " " + UWRounding.HalfToEven(2.5) + " "
                + UWRounding.HalfToEven(-0.5) + " " + UWRounding.HalfToEven(-1.5) + " " + UWRounding.HalfToEven(-2.5) + " "
                + UWRounding.HalfToEven(2.4999), "0 2 2 0 -2 -2 2");
            Check.Str("floor: 2.7 -2.3 -3", UWRounding.Floor(2.7) + " " + UWRounding.Floor(-2.3) + " " + UWRounding.Floor(-3.0), "2 -3 -3");
            Check.Str("truncate: 2.7 -2.7", UWRounding.Truncate(2.7) + " " + UWRounding.Truncate(-2.7), "2 -2");
            Check.Str("a float widens exactly: 0.1f * 30 truncated and 0.5f * 5 rounded as the casts did",
                UWRounding.Truncate(0.1f * 30f) + " " + UWRounding.HalfToEven(0.5f * 5f), (int)(0.1f * 30f) + " " + (int)System.Math.Round(0.5f * 5f));
            Check.Str("sites: the eighth of 22.5, 67.5 and 112.5 degrees (halves to even)",
                UWHeadings.DegreesToEighth(22.5f) + " " + UWHeadings.DegreesToEighth(67.5f) + " " + UWHeadings.DegreesToEighth(112.5f), "0 2 2");
            Check.Str("sites: the heading byte of 1.4 and 359.99 degrees (truncated)",
                UWHeadings.DegreesToHeadingByte(1.4f) + " " + UWHeadings.DegreesToHeadingByte(359.99f), "0 255");
            Check.Str("sites: the noise of a walk at 0.35 and 0.99 of the speed (truncated)",
                UWPlayerNoise.GetMovingNoise(Session.Rules, 0.35f) + " " + UWPlayerNoise.GetMovingNoise(Session.Rules, 0.99f), "3 9");
        }

        /// <summary>
        /// THE CAST PAUSE AND THE NOISE DECAY, the two rules of the player that ran on seconds or
        /// frames: try_cast's spell_delay against the game clock (RUNES.C), and the sneak score's
        /// one step down per eight calls of the frame loop (ApplyPlayerSneakScore_seg034_2F89_898).
        /// </summary>
        private void CheckTickRates()
        {
            Check.Group("The cast pause and the noise decay on the game's clock (cleanup phase 10, wave 3)");

            // A level-1 caster's In Lor sets (2 * 1 - 1) * 4 + 0x40 = 68 clock units.
            FakeSpellHost host = new FakeSpellHost(new FakeWorld(_context), UWCastContext.ThePlayer) { PlayerLevel = 1 };
            string casts = string.Empty;

            Session.SpellCasting.ResetCastPause();

            foreach (long at in new[] { 256000L, 256000L + 67, 256000L + 68, 256000L + 256 })
            {
                host.GameTicks = at;
                casts += (casts.Length > 0 ? " " : string.Empty) + Session.SpellCasting.CastRunes(8, 11, UWRunicMagic.EmptyRune, host);
            }

            Check.Str("cast pause: In Lor at 0, 67, 68 and 256 units after a level-1 cast", casts, "Cast TooSoon Cast Cast");

            // Noise: walking at full speed (15), then standing - one step down per eight calls, a
            // call per 8 PIT ticks of game time (12 calls a second of the frames' seconds until
            // 10.33: 15 13 12 10 9 7 6 4 3 1 0). The frames only hand the ticks in.
            string at60 = NoiseTimeline(60);

            Check.Str("noise: walking, then each second of standing (60 frames a second)", at60, "15 11 7 3 0 0 0 0 0 0 0");
            Check.Str("noise: the same at 144 and at 7 frames a second", NoiseTimeline(144) + " | " + NoiseTimeline(7),
                at60 + " | " + at60);
        }

        /// <summary>The noise after half a second of walking at full speed and then after each of
        /// ten seconds of standing, the game time handed in by frames of the given rate.</summary>
        private string NoiseTimeline(int framesPerSecond)
        {
            NoiseHost host = new NoiseHost { IsMoving = true, MovementFraction = 1f };
            UWPlayerVitals vitals = new UWPlayerVitals(host, Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            vitals.Noise.TickQuietness(UWPlayerTick.PitTicksPerSecond / 2);

            string timeline = vitals.Noise.Quietness.ToString(CultureInfo.InvariantCulture);
            int handedIn = 0;

            host.IsMoving = false;

            for (int frame = 1; frame <= framesPerSecond * 10; frame++)
            {
                int byNow = frame * UWPlayerTick.PitTicksPerSecond / framesPerSecond;

                vitals.Noise.TickQuietness(byNow - handedIn);
                handedIn = byNow;

                if (frame % framesPerSecond == 0)
                    timeline += " " + vitals.Noise.Quietness.ToString(CultureInfo.InvariantCulture);
            }

            return timeline;
        }

        /// <summary>The surroundings of the noise rule: walking or standing, nothing else.</summary>
        private sealed class NoiseHost : IUWVitalsHost
        {
            public bool IsMoving { get; set; }

            public float MovementFraction { get; set; }

            public int DungeonLevelIndex => 0;

            public int PlayerTileX => -1;

            public int WornRegeneration => 0;

            public bool IsInMotionState => false;

            public int GetArmourAt(int part) => 0;

            public int DamageTypeProof => 0;
        }

        /// <summary>The roots of a range as one pin line: count, CRC and sum.</summary>
        private static void PinSqrtRange(System.Collections.Generic.SortedDictionary<string, string> now, int from, int to)
        {
            int[] roots = new int[to - from + 1];
            long sum = 0;

            for (int value = from; value <= to; value++)
            {
                roots[value - from] = UWVanillaMath.Sqrt(value);
                sum += roots[value - from];
            }

            now[string.Format(CultureInfo.InvariantCulture, "sqrt 0x{0:X6}-0x{1:X6}", from, to)] =
                string.Format(CultureInfo.InvariantCulture, "{0} {1:X8} sum {2}", roots.Length, Crc32(roots), sum);
        }

        /// <summary>Vitals of a given state; minus one for full.</summary>
        private UWPlayerVitals MirrorVitals(IUWVitalsHost host, int maxHp, int maxMana, int hp, int mana,
            bool easy)
        {
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.FallbackMaxHP = maxHp;
            start.FallbackMaxMana = maxMana;
            start.FallbackCurrentHP = hp;
            start.FallbackCurrentMana = mana;
            start.EasyDifficulty = easy;

            UWPlayerVitals vitals = new UWPlayerVitals(host, Session);

            vitals.Initialise(null, start);

            return vitals;
        }

        /// <summary>"hp/max mana/max", as the numbers stand.</summary>
        private static string VitalsLine(UWPlayerVitals vitals)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}/{1} {2}/{3}", vitals.CurrentHP, vitals.MaxHP,
                vitals.CurrentMana, vitals.MaxMana);
        }
    }
}
