using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UE's UW2.EXE TEST VECTORS (Docs/UW2-PLAN.md phase 1 step 6, decision 3; Tools/Fixtures/uw2-vectors,
    /// see its README): every table is read and its rows counted; the routines both games share are run
    /// through our rule code with the game's generator started from each row's state (seed), and the
    /// result and the state afterwards (seed_out) compared - the original's own outputs, so a difference
    /// is ours. check_res, debris_type and is_sharp differ between the games (UE's list of differences)
    /// and are held to the second game's variants in phase 4.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The game's generator from a recorded state; every draw one roll of rand(), n == 0 included,
        /// as UWSessionRandom draws.</summary>
        private sealed class VectorRandom : IUWRandom
        {
            public readonly UWOriginalRandom Generator;

            public VectorRandom(uint state)
            {
                Generator = UWOriginalRandom.FromState(state);
            }

            public int Next(int maxExclusive)
            {
                int roll = Generator.Next();

                return maxExclusive <= 0 ? 0 : roll % maxExclusive;
            }

            public int Next(int min, int maxExclusive) => min + Next(maxExclusive - min);
        }

        private void CheckUw2Vectors(CheckContext context)
        {
            Check.Group("UE's UW2.EXE test vectors (UW2 plan, phase 1 step 6)");

            string folder = CheckContext.ProjectRoot == null ? null : Path.Combine(CheckContext.ProjectRoot, "Tools", "Fixtures", "uw2-vectors");

            if (folder == null || !Directory.Exists(folder))
            {
                Check.Pass("vectors", "no source tree here: skipped");

                return;
            }

            Dictionary<string, List<Dictionary<string, long>>> tables = new Dictionary<string, List<Dictionary<string, long>>>();
            List<string> counts = new List<string>();

            foreach (string file in Directory.GetFiles(folder, "*.csv"))
            {
                List<Dictionary<string, long>> rows = ReadVectors(file);

                tables[Path.GetFileNameWithoutExtension(file)] = rows;
            }

            foreach (string name in new[] { "check_res", "compute_hitangle", "debris_type", "is_sharp", "move_along", "pickloc", "rollem", "sincos", "skill_check", "sqrt" })
                counts.Add(name + ":" + (tables.TryGetValue(name, out List<Dictionary<string, long>> rows) ? rows.Count : -1));

            Check.Str("vectors: the ten tables and their rows", string.Join(" ", counts),
                "check_res:400 compute_hitangle:200 debris_type:300 is_sharp:300 move_along:400 pickloc:300 rollem:300 sincos:400 skill_check:300 sqrt:300");

            IUWRandom before = Session.Random.Active;

            try
            {
                CheckVectorTable(tables, "skill_check", "the skill check (UWSkillCheck.Check)", row =>
                {
                    VectorRandom random = UseVectorRandom(row);
                    int result = (int)Session.SkillCheck.Check((int)row["value"], (int)row["target"]);

                    return result == row["result"] && random.Generator.State == (uint)row["seed_out"];
                });

                // Both games' rollem scales each draw, rand() * sides / 0x8000 (UE uw1 sys/UTIL.C:72, uw2 sys/UTIL.C:73); a plain
                // rand() % sides does not agree with the vectors.
                CheckVectorTable(tables, "rollem", "the dice (UWSessionRandom.RollDice)", row =>
                {
                    VectorRandom random = UseVectorRandom(row);
                    int total = Session.Random.RollDice((int)row["dice"], (int)row["sides"]);

                    return total == row["total"] && random.Generator.State == (uint)row["seed_out"];
                });

                CheckVectorTable(tables, "pickloc", "the body part a blow lands on (UWArmourProtection.PickBodyPart)", row =>
                {
                    VectorRandom random = UseVectorRandom(row);
                    int part = Session.ArmourProtection.PickBodyPart((int)row["dz"], (int)row["dtop"], (int)row["az"], (int)row["atop"]);

                    return part == row["loc"] && random.Generator.State == (uint)row["seed_out"];
                });
            }
            finally
            {
                Session.Random.Use(ReferenceEquals(before, Session.Random) ? null : before);
            }

            CheckVectorTable(tables, "move_along", "a step along a heading (UWAreaSpellRules.MoveAlong)", row =>
            {
                UWTilePos to = UWAreaSpellRules.MoveAlong(new UWTilePos((int)row["x"], (int)row["y"]), (int)row["heading"], (int)row["dist"]);

                return (short)to.X == row["x_out"] && (short)to.Y == row["y_out"];
            });

            CheckVectorTable(tables, "sincos", "sine and cosine (UWMotionTables.SinCos)", row =>
            {
                UWMotionTables.SinCos((int)row["angle"], out int sin, out int cos);

                return sin == row["a"] && cos == row["b"];
            });

            CheckVectorTable(tables, "sqrt", "the square root (UWVanillaMath.Sqrt)", row => UWVanillaMath.Sqrt((int)row["value"]) == row["root"]);

            CheckVectorTable(tables, "compute_hitangle", "the flank (UWCritterRules.GetFlankingBonus, headings in bits 7-9)", row =>
                UWCritterRules.GetFlankingBonus((int)(row["att_pos"] >> 7) & 7, (int)(row["def_pos"] >> 7) & 7) == row["hitangle"]);
        }

        /// <summary>The game's generator at the row's state, put in front of the session's.</summary>
        private VectorRandom UseVectorRandom(Dictionary<string, long> row)
        {
            VectorRandom random = new VectorRandom((uint)row["seed"]);

            Session.Random.Use(random);

            return random;
        }

        /// <summary>One table through our code: how many rows agree, the first rows that do not.</summary>
        private static void CheckVectorTable(Dictionary<string, List<Dictionary<string, long>>> tables, string name, string what,
            Func<Dictionary<string, long>, bool> agrees, string expected = null)
        {
            if (!tables.TryGetValue(name, out List<Dictionary<string, long>> rows))
                return;

            int agree = 0;
            List<string> first = new List<string>();

            for (int at = 0; at < rows.Count; at++)
            {
                if (agrees(rows[at]))
                    agree++;
                else if (first.Count < 3)
                    first.Add("row " + (at + 1));
            }

            Check.Str("vectors: " + name + ", " + what + ", rows agreeing", agree + "/" + rows.Count
                + (first.Count > 0 ? " (" + string.Join(", ", first) + ")" : string.Empty), expected ?? rows.Count + "/" + rows.Count);
        }

        /// <summary>A table: the header's names, then a row of decimal numbers each.</summary>
        private static List<Dictionary<string, long>> ReadVectors(string path)
        {
            List<Dictionary<string, long>> rows = new List<Dictionary<string, long>>();
            string[] lines = File.ReadAllLines(path);

            if (lines.Length == 0)
                return rows;

            string[] names = lines[0].Trim().Split(',');

            for (int line = 1; line < lines.Length; line++)
            {
                if (lines[line].Trim().Length == 0)
                    continue;

                string[] values = lines[line].Trim().Split(',');
                Dictionary<string, long> row = new Dictionary<string, long>();

                for (int at = 0; at < names.Length && at < values.Length; at++)
                    row[names[at]] = long.Parse(values[at], System.Globalization.CultureInfo.InvariantCulture);

                rows.Add(row);
            }

            return rows;
        }
    }
}
