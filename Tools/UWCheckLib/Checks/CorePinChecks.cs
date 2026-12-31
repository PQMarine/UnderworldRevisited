using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;
using UWDataImport.Presentation;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// PINS FOR THE CORE NO OTHER CHECK TOUCHES: the files of
        /// Assets/UWDataImport whose types no check names - the game variants above all. Pinned in Pins/core-pins.txt:
        ///
        ///   - every variant class of both games (UW*VariantUw1/Uw2) and a few small rule classes, asked through
        ///     reflection: each public method and property whose parameters are all ints, bools or strings, over a
        ///     fixed grid of inputs, its answer (or the exception it throws);
        ///   - pictures as hashes: the second game's flasks (UWFlasksUw2.Compose, every level, hatched or not), the
        ///     key icon (UWKeyIconBuilder.BuildNoKey), the sweep mask (UWSweepMask.Build) at fixed spots of the first
        ///     game's levels;
        ///   - small runs: UWTickClock, UWSessionNumbers, UWCutsceneTextUw2.Split.
        ///
        /// The music chain is pinned already (AudioMixChecks' MixHash renders UWAudioMixCore with the AdLib driver).
        /// Re-record with --only CorePins --record when a change is meant.
        /// </summary>
        private void CheckCorePins(CheckContext context)
        {
            Check.Group("Core pins (the variants, the small rule classes, flasks, key icon, sweep mask - pinned)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                Session = new UWGameSession(UWGameProfiles.Uw1, 1);

                Assembly core = typeof(UWCritterVariantUw1).Assembly;
                List<Type> variants = core.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && t.Name.StartsWith("UW", StringComparison.Ordinal)
                        && (t.Name.EndsWith("VariantUw1", StringComparison.Ordinal) || t.Name.EndsWith("VariantUw2", StringComparison.Ordinal)))
                    .OrderBy(t => t.Name, StringComparer.Ordinal).ToList();

                foreach (Type type in variants)
                {
                    object instance;

                    try
                    {
                        instance = Activator.CreateInstance(type);
                    }
                    catch (Exception error)
                    {
                        now[type.Name + " (instance)"] = "cannot be made: " + error.GetType().Name;

                        continue;
                    }

                    CorePinMembers(type, instance, now);

                    // The game's constant facts (the static Facts record beside the variant) under the variant's name,
                    // so a value that moved between the two still meets its pin.
                    FieldInfo facts = type.GetField("Facts", BindingFlags.Public | BindingFlags.Static);

                    if (facts != null)
                        CorePinMembers(facts.FieldType, facts.GetValue(null), now, type.Name);
                }

                foreach (Type type in new[] { typeof(UWSoundAttenuation), typeof(UWMath), typeof(UWObjectDescriptionFormatter), typeof(UWFlasksUw2) })
                    CorePinMembers(type, null, now);

                CorePinRuns(now);
                CorePinPictures(context, now);

                Check.Pass("core pins: variant classes asked", variants.Count.ToString());
                ComparePins(context, "core-pins.txt", "core pins", now, key => key.Split('.', ' ')[0]);
            }
            finally
            {
                Session = before;
            }
        }

        private static readonly int[] s_corePinInts1 = { -1, 0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 15, 16, 0x1D, 0x3F, 0x40, 0x7F, 0x80, 0xFF, 0x100, 0x13F, 0x180, 0x1FF };

        private static readonly int[] s_corePinInts2 = { -1, 0, 1, 2, 5, 8, 15, 0x40, 0x100 };

        private static readonly int[] s_corePinInts3 = { 0, 1, 7, 0x40 };

        private static readonly string[] s_corePinStrings = { "", "a_sword", "an_apple&apples", "some_gold coins", "the_Key of Truth", "a_bit of cheese&bits of cheese" };

        /// <summary>Every public method and property of the type (its own, not inherited) whose parameters are ints,
        /// bools or strings (and a session), over the grid; static ones when instance is null. The keys carry keyName when given, else
        /// the type's name.</summary>
        private void CorePinMembers(Type type, object instance, SortedDictionary<string, string> now, string keyName = null)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.DeclaredOnly | (instance != null ? BindingFlags.Instance : BindingFlags.Static);

            foreach (MethodInfo method in type.GetMethods(flags).OrderBy(m => m.Name + "/" + m.GetParameters().Length, StringComparer.Ordinal))
            {
                if (method.ReturnType == typeof(void) || method.IsGenericMethodDefinition)
                    continue;

                // A session among the parameters is the current one, its player and its dice too, and not part of the key.
                ParameterInfo[] all = method.GetParameters();
                ParameterInfo[] parameters = all.Where(p => CorePinAmbient(p.ParameterType) == null).ToArray();

                if (parameters.Any(p => p.ParameterType != typeof(int) && p.ParameterType != typeof(bool) && p.ParameterType != typeof(string))
                    || parameters.Length > 3)
                    continue;

                string name = (keyName ?? type.Name) + "." + (method.IsSpecialName && method.Name.StartsWith("get_", StringComparison.Ordinal)
                    ? method.Name.Substring(4) : method.Name);

                foreach (object[] arguments in CorePinArguments(parameters))
                {
                    string key = name + "(" + string.Join(",", arguments.Select(CorePinText)) + ")";
                    string value;

                    try
                    {
                        Queue<object> given = new Queue<object>(arguments);

                        value = CorePinText(method.Invoke(instance, all.Select(p => CorePinAmbient(p.ParameterType) ?? given.Dequeue()).ToArray()));
                    }
                    catch (TargetInvocationException error)
                    {
                        value = "throws " + (error.InnerException != null ? error.InnerException.GetType().Name : "?");
                    }

                    now[key] = value;
                }
            }
        }

        /// <summary>What the current session gives for a parameter of this type, null for one of the grid's.</summary>
        private object CorePinAmbient(Type type)
        {
            if (type == typeof(UWGameSession))
                return Session;

            if (type == typeof(UWSessionPlayer))
                return Session.PlayerState;

            return type == typeof(IUWRandom) ? Session.Random : null;
        }

        /// <summary>The grid for the parameters: 23 ints for one, 9 by 9 for two, 4 per int for three; bools both,
        /// strings a few item names.</summary>
        private static IEnumerable<object[]> CorePinArguments(ParameterInfo[] parameters)
        {
            int ints = parameters.Count(p => p.ParameterType == typeof(int));
            int[] grid = ints <= 1 ? s_corePinInts1 : ints == 2 ? s_corePinInts2 : s_corePinInts3;
            IEnumerable<object[]> all = new[] { new object[0] };

            foreach (ParameterInfo parameter in parameters)
            {
                object[] values = parameter.ParameterType == typeof(int) ? grid.Cast<object>().ToArray()
                    : parameter.ParameterType == typeof(bool) ? new object[] { false, true }
                    : s_corePinStrings.Cast<object>().ToArray();

                all = all.SelectMany(a => values.Select(v => a.Concat(new[] { v }).ToArray())).ToList();
            }

            return all;
        }

        private static string CorePinText(object value)
        {
            if (value == null)
                return "null";

            if (value is string text)
                return "\"" + text + "\"";

            if (value is bool flag)
                return flag ? "true" : "false";

            if (value is System.Collections.IEnumerable sequence)
            {
                List<string> items = new List<string>();

                foreach (object item in sequence)
                    items.Add(CorePinText(item));

                return "[" + string.Join(",", items) + "]";
            }

            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The small stateful classes through a fixed run.</summary>
        private static void CorePinRuns(SortedDictionary<string, string> now)
        {
            UWTickClock clock = new UWTickClock(0.25f);
            List<int> ticks = new List<int>();

            foreach (float step in new[] { 0.1f, 0.1f, 0.1f, 0.6f, 0f, 1.3f, 0.05f })
                ticks.Add(clock.Advance(step));

            clock.Preload(0.2);
            ticks.Add(clock.Advance(0.06f));
            now["UWTickClock run (0.25 s: 0.1 0.1 0.1 0.6 0 1.3 0.05, preload 0.2, 0.06)"] = string.Join(" ", ticks);

            UWSessionNumbers numbers = new UWSessionNumbers(0x3F);

            numbers.Set(3, 70);
            numbers.Set(5, -2);
            numbers.Set(3, 9);
            now["UWSessionNumbers run (mask 0x3F: set 3=70, 5=-2, 3=9)"] = numbers.Get(3) + " " + numbers.Get(5) + " " + numbers.Get(7)
                + " " + numbers.All.Count;
        }

        /// <summary>The pictures, as hashes of their pixels.</summary>
        private static void CorePinPictures(CheckContext context, SortedDictionary<string, string> now)
        {
            UWPicture key = UWKeyIconBuilder.BuildNoKey(UWKeyIconBuilder.InkWanted, UWKeyIconBuilder.StrokeWanted, UWKeyIconBuilder.DarkWanted);

            now["UWKeyIconBuilder.BuildNoKey picture"] = key == null ? "null" : key.Pixels.Length + " " + CorePinHash(CorePinBytes(key.Pixels));

            DataImport data = context.Data;

            if (data != null && data.Session.World.Levels != null)
            {
                UWSweepMask mask = new UWSweepMask();

                // Three open tiles of each level, the quarter, the half and three quarters into its list of open tiles in
                // tile order; the eye in the tile's middle in the original's units (tile << 8, fine 0x80).
                int[] headings = { 0, 0x4000, 0xA000 };

                for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
                {
                    UWLevel level = data.Session.World.Levels[levelIndex];

                    if (level == null || level.TileData == null)
                        continue;

                    List<int> open = new List<int>();

                    for (int at = 0; at < level.TileData.Length; at++)
                        if (level.TileData[at] != null && level.TileData[at].TileType == UWTile.TileTypeEnum.open)
                            open.Add(at);

                    for (int spot = 1; spot <= 3 && open.Count > 0; spot++)
                    {
                        int tile = open[(open.Count * spot) / 4];
                        int x = tile % UWWorldScale.TilesPerAxis;
                        int y = tile / UWWorldScale.TilesPerAxis;

                        mask.Build(level, (x << 8) + 0x80, (y << 8) + 0x80, headings[spot - 1]);
                        now[string.Format("UWSweepMask.Build uw1 level {0} at {1}/{2} heading {3:X4}", levelIndex + 1, x, y, headings[spot - 1])]
                            = CorePinHash(mask.Mask);
                    }
                }
            }

            if (context.Uw2DataPath == null)
            {
                Check.Pass("core pins: uw2 flasks and texts", "no second game here: skipped");

                return;
            }

            UWGameData uw2 = new UWGameData(context.Uw2DataPath, null, UWGameProfiles.Uw2);

            foreach (int first in new[] { UWClassicLayoutUw2.Flasks.HealthFirst, UWClassicLayoutUw2.Flasks.ManaFirst, UWClassicLayoutUw2.Flasks.PoisonFirst })
            {
                StringBuilder all = new StringBuilder();

                for (int level = 0; level <= UWClassicLayoutUw2.Flasks.Levels; level++)
                {
                    foreach (bool hatch in new[] { false, true })
                    {
                        UWTexture flask = UWFlasksUw2.Compose(uw2.Textures, first, level, hatch);

                        all.Append(flask == null ? "-" : CorePinHash(flask.PaletteIndices).Substring(0, 8)).Append(' ');
                    }
                }

                now[string.Format("UWFlasksUw2.Compose first 0x{0:X2} levels 0-12 plain, hatched", first)] = all.ToString().Trim();
            }

            UWFont font = uw2.Fonts != null ? uw2.Fonts.Get(UWFonts.FontType.Normal) : null;

            if (font != null)
                now["UWCutsceneTextUw2.Split normal font"] = string.Join(" | ", UWCutsceneTextUw2.Split(font,
                    "The Guardian's hand reaches out across the void, and the castle of Lord British is caught in a sphere of blackrock. "
                    + "Within, the Avatar and the companions wait for a way out.\nA second paragraph."));
        }

        private static byte[] CorePinBytes(UWColor32[] pixels)
        {
            byte[] bytes = new byte[pixels.Length * 4];

            for (int at = 0; at < pixels.Length; at++)
            {
                bytes[at * 4] = pixels[at].R;
                bytes[(at * 4) + 1] = pixels[at].G;
                bytes[(at * 4) + 2] = pixels[at].B;
                bytes[(at * 4) + 3] = pixels[at].A;
            }

            return bytes;
        }

        private static string CorePinHash(byte[] bytes)
        {
            if (bytes == null)
                return "null";

            using (SHA256 hash = SHA256.Create())
                return Convert.ToHexString(hash.ComputeHash(bytes)).Substring(0, 32);
        }
    }
}
