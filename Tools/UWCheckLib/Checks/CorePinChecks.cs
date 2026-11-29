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
    public static partial class SelfChecks
    {
        /// <summary>
        /// PINS FOR THE CORE NO CHECK TOUCHED (cleanup plan 2, phase A step 3, 2026-11-28): the files of
        /// Assets/UWDataImport whose types no check named - the game variants above all, which phase B turns into the
        /// modules' seams. Pinned in Pins/core-pins.txt:
        ///
        ///   - every variant class of both games (UW*VariantUw1/Uw2) and a few small rule classes, asked through
        ///     reflection: each public method and property whose parameters are all ints, bools or strings, over a
        ///     fixed grid of inputs, its answer (or the exception it throws);
        ///   - pictures as hashes: the second game's flasks (UWFlasksUw2.Compose, every level, hatched or not), the
        ///     key icon (UWKeyIconBuilder.BuildNoKey), the sweep mask (UWSweepMask.Build) at fixed spots of the first
        ///     game's levels;
        ///   - small runs: UWTickClock, UWSessionNumbers, UWCutsceneTextUw2.Split.
        ///
        /// The music chain is pinned already (AudioMixChecks' fMixHash renders UWAudioMixCore with the AdLib driver).
        /// Re-record with --only CorePins --record when a change is meant.
        /// </summary>
        private static void fCheckCorePins(CheckContext pOContext)
        {
            Check.Group("Core pins (the variants, the small rule classes, flasks, key icon, sweep mask - pinned)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                UWGameSession.MakeCurrent(new UWGameSession(UWGameProfiles.Uw1, 1));

                Assembly lOCore = typeof(UWCritterVariantUw1).Assembly;
                List<Type> lOVariants = lOCore.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && t.Name.StartsWith("UW", StringComparison.Ordinal)
                        && (t.Name.EndsWith("VariantUw1", StringComparison.Ordinal) || t.Name.EndsWith("VariantUw2", StringComparison.Ordinal)))
                    .OrderBy(t => t.Name, StringComparer.Ordinal).ToList();

                foreach (Type lOType in lOVariants)
                {
                    object lOInstance;

                    try
                    {
                        lOInstance = Activator.CreateInstance(lOType);
                    }
                    catch (Exception lOError)
                    {
                        lONow[lOType.Name + " (instance)"] = "cannot be made: " + lOError.GetType().Name;

                        continue;
                    }

                    fCorePinMembers(lOType, lOInstance, lONow);
                }

                foreach (Type lOType in new[] { typeof(UWSoundAttenuation), typeof(UWMath), typeof(UWObjectDescriptionFormatter), typeof(UWFlasksUw2) })
                    fCorePinMembers(lOType, null, lONow);

                fCorePinRuns(lONow);
                fCorePinPictures(pOContext, lONow);

                Check.Pass("core pins: variant classes asked", lOVariants.Count.ToString());
                fComparePins(pOContext, "core-pins.txt", "core pins", lONow, lsKey => lsKey.Split('.', ' ')[0]);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static readonly int[] miCorePinInts1 = { -1, 0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 15, 16, 0x1D, 0x3F, 0x40, 0x7F, 0x80, 0xFF, 0x100, 0x13F, 0x180, 0x1FF };

        private static readonly int[] miCorePinInts2 = { -1, 0, 1, 2, 5, 8, 15, 0x40, 0x100 };

        private static readonly int[] miCorePinInts3 = { 0, 1, 7, 0x40 };

        private static readonly string[] msCorePinStrings = { "", "a_sword", "an_apple&apples", "some_gold coins", "the_Key of Truth", "a_bit of cheese&bits of cheese" };

        /// <summary>Every public method and property of the type (its own, not inherited) whose parameters are ints,
        /// bools or strings, over the grid; static ones when pOInstance is null.</summary>
        private static void fCorePinMembers(Type pOType, object pOInstance, SortedDictionary<string, string> pONow)
        {
            BindingFlags leFlags = BindingFlags.Public | BindingFlags.DeclaredOnly | (pOInstance != null ? BindingFlags.Instance : BindingFlags.Static);

            foreach (MethodInfo lOMethod in pOType.GetMethods(leFlags).OrderBy(m => m.Name + "/" + m.GetParameters().Length, StringComparer.Ordinal))
            {
                if (lOMethod.ReturnType == typeof(void) || lOMethod.IsGenericMethodDefinition)
                    continue;

                ParameterInfo[] lOParameters = lOMethod.GetParameters();

                if (lOParameters.Any(p => p.ParameterType != typeof(int) && p.ParameterType != typeof(bool) && p.ParameterType != typeof(string))
                    || lOParameters.Length > 3)
                    continue;

                string lsName = pOType.Name + "." + (lOMethod.IsSpecialName && lOMethod.Name.StartsWith("get_", StringComparison.Ordinal)
                    ? lOMethod.Name.Substring(4) : lOMethod.Name);

                foreach (object[] lOArguments in fCorePinArguments(lOParameters))
                {
                    string lsKey = lsName + "(" + string.Join(",", lOArguments.Select(fCorePinText)) + ")";
                    string lsValue;

                    try
                    {
                        lsValue = fCorePinText(lOMethod.Invoke(pOInstance, lOArguments));
                    }
                    catch (TargetInvocationException lOError)
                    {
                        lsValue = "throws " + (lOError.InnerException != null ? lOError.InnerException.GetType().Name : "?");
                    }

                    pONow[lsKey] = lsValue;
                }
            }
        }

        /// <summary>The grid for the parameters: 23 ints for one, 9 by 9 for two, 4 per int for three; bools both,
        /// strings a few item names.</summary>
        private static IEnumerable<object[]> fCorePinArguments(ParameterInfo[] pOParameters)
        {
            int liInts = pOParameters.Count(p => p.ParameterType == typeof(int));
            int[] liGrid = liInts <= 1 ? miCorePinInts1 : liInts == 2 ? miCorePinInts2 : miCorePinInts3;
            IEnumerable<object[]> lOAll = new[] { new object[0] };

            foreach (ParameterInfo lOParameter in pOParameters)
            {
                object[] lOValues = lOParameter.ParameterType == typeof(int) ? liGrid.Cast<object>().ToArray()
                    : lOParameter.ParameterType == typeof(bool) ? new object[] { false, true }
                    : msCorePinStrings.Cast<object>().ToArray();

                lOAll = lOAll.SelectMany(a => lOValues.Select(v => a.Concat(new[] { v }).ToArray())).ToList();
            }

            return lOAll;
        }

        private static string fCorePinText(object pOValue)
        {
            if (pOValue == null)
                return "null";

            if (pOValue is string lsText)
                return "\"" + lsText + "\"";

            if (pOValue is bool lbValue)
                return lbValue ? "true" : "false";

            if (pOValue is System.Collections.IEnumerable lOItems)
            {
                List<string> lsItems = new List<string>();

                foreach (object lOItem in lOItems)
                    lsItems.Add(fCorePinText(lOItem));

                return "[" + string.Join(",", lsItems) + "]";
            }

            return Convert.ToString(pOValue, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The small stateful classes through a fixed run.</summary>
        private static void fCorePinRuns(SortedDictionary<string, string> pONow)
        {
            UWTickClock lOClock = new UWTickClock(0.25f);
            List<int> liTicks = new List<int>();

            foreach (float lfStep in new[] { 0.1f, 0.1f, 0.1f, 0.6f, 0f, 1.3f, 0.05f })
                liTicks.Add(lOClock.Advance(lfStep));

            lOClock.Preload(0.2);
            liTicks.Add(lOClock.Advance(0.06f));
            pONow["UWTickClock run (0.25 s: 0.1 0.1 0.1 0.6 0 1.3 0.05, preload 0.2, 0.06)"] = string.Join(" ", liTicks);

            UWSessionNumbers lONumbers = new UWSessionNumbers(0x3F);

            lONumbers.Set(3, 70);
            lONumbers.Set(5, -2);
            lONumbers.Set(3, 9);
            pONow["UWSessionNumbers run (mask 0x3F: set 3=70, 5=-2, 3=9)"] = lONumbers.Get(3) + " " + lONumbers.Get(5) + " " + lONumbers.Get(7)
                + " " + lONumbers.All.Count;
        }

        /// <summary>The pictures, as hashes of their pixels.</summary>
        private static void fCorePinPictures(CheckContext pOContext, SortedDictionary<string, string> pONow)
        {
            UWPicture lOKey = UWKeyIconBuilder.BuildNoKey(UWKeyIconBuilder.InkWanted, UWKeyIconBuilder.StrokeWanted, UWKeyIconBuilder.DarkWanted);

            pONow["UWKeyIconBuilder.BuildNoKey picture"] = lOKey == null ? "null" : lOKey.Pixels.Length + " " + fCorePinHash(fCorePinBytes(lOKey.Pixels));

            DataImport lOData = pOContext.Data;

            if (lOData != null && lOData.Levels != null)
            {
                UWSweepMask lOMask = new UWSweepMask();

                // Three open tiles of each level, the quarter, the half and three quarters into its list of open tiles in
                // tile order; the eye in the tile's middle in the original's units (tile << 8, fine 0x80).
                int[] liHeadings = { 0, 0x4000, 0xA000 };

                for (int liLevel = 0; liLevel < lOData.Levels.Count; liLevel++)
                {
                    UWLevel lOLevel = lOData.Levels[liLevel];

                    if (lOLevel == null || lOLevel.TileData == null)
                        continue;

                    List<int> liOpen = new List<int>();

                    for (int liAt = 0; liAt < lOLevel.TileData.Length; liAt++)
                        if (lOLevel.TileData[liAt] != null && lOLevel.TileData[liAt].TileType == UWTile.TileTypeEnum.open)
                            liOpen.Add(liAt);

                    for (int liSpot = 1; liSpot <= 3 && liOpen.Count > 0; liSpot++)
                    {
                        int liTile = liOpen[(liOpen.Count * liSpot) / 4];
                        int liX = liTile % UWWorldScale.TilesPerAxis;
                        int liY = liTile / UWWorldScale.TilesPerAxis;

                        lOMask.Build(lOLevel, (liX << 8) + 0x80, (liY << 8) + 0x80, liHeadings[liSpot - 1]);
                        pONow[string.Format("UWSweepMask.Build uw1 level {0} at {1}/{2} heading {3:X4}", liLevel + 1, liX, liY, liHeadings[liSpot - 1])]
                            = fCorePinHash(lOMask.Mask);
                    }
                }
            }

            if (pOContext.Uw2DataPath == null)
            {
                Check.Pass("core pins: uw2 flasks and texts", "no second game here: skipped");

                return;
            }

            UWGameData lOUw2 = new UWGameData(pOContext.Uw2DataPath, null, UWGameProfiles.Uw2);

            foreach (int liFirst in new[] { UWClassicLayoutUw2.Flasks.HealthFirst, UWClassicLayoutUw2.Flasks.ManaFirst, UWClassicLayoutUw2.Flasks.PoisonFirst })
            {
                StringBuilder lOAll = new StringBuilder();

                for (int liLevel = 0; liLevel <= UWClassicLayoutUw2.Flasks.Levels; liLevel++)
                {
                    foreach (bool lbHatch in new[] { false, true })
                    {
                        UWTexture lOFlask = UWFlasksUw2.Compose(lOUw2.Textures, liFirst, liLevel, lbHatch);

                        lOAll.Append(lOFlask == null ? "-" : fCorePinHash(lOFlask.PaletteIndices).Substring(0, 8)).Append(' ');
                    }
                }

                pONow[string.Format("UWFlasksUw2.Compose first 0x{0:X2} levels 0-12 plain, hatched", liFirst)] = lOAll.ToString().Trim();
            }

            UWFont lOFont = lOUw2.Fonts != null ? lOUw2.Fonts.Get(UWFonts.FontType.Normal) : null;

            if (lOFont != null)
                pONow["UWCutsceneTextUw2.Split normal font"] = string.Join(" | ", UWCutsceneTextUw2.Split(lOFont,
                    "The Guardian's hand reaches out across the void, and the castle of Lord British is caught in a sphere of blackrock. "
                    + "Within, the Avatar and the companions wait for a way out.\nA second paragraph."));
        }

        private static byte[] fCorePinBytes(UWColor32[] pOPixels)
        {
            byte[] lyBytes = new byte[pOPixels.Length * 4];

            for (int liAt = 0; liAt < pOPixels.Length; liAt++)
            {
                lyBytes[liAt * 4] = pOPixels[liAt].R;
                lyBytes[(liAt * 4) + 1] = pOPixels[liAt].G;
                lyBytes[(liAt * 4) + 2] = pOPixels[liAt].B;
                lyBytes[(liAt * 4) + 3] = pOPixels[liAt].A;
            }

            return lyBytes;
        }

        private static string fCorePinHash(byte[] pyBytes)
        {
            if (pyBytes == null)
                return "null";

            using (SHA256 lOHash = SHA256.Create())
                return Convert.ToHexString(lOHash.ComputeHash(pyBytes)).Substring(0, 32);
        }
    }
}
