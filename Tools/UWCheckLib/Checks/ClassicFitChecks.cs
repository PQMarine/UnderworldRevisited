using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The classic look's fixed boxes (UWClassicFit) - every English string
    /// fits where it is drawn (character creation, the stats page), and a made-up long word laid over a
    /// skill name is reported over its box in every place that draws it. With the data (the fonts).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckClassicFit(DataImport data)
        {
            Check.Group("The classic fixed boxes (UWClassicFit, uwdump fit)");

            if (data == null)
            {
                Check.Fail("fit: data", "not loaded");

                return;
            }

            string pak = Path.Combine(data.GameData.DataPath, "STRINGS.PAK");
            List<UWClassicFit.Entry> english = new UWClassicFit(data.Session).Measure(new UWGameTexts(new UWStrings(File.ReadAllBytes(pak)), data.GameData.Profile));
            List<string> over = new List<string>();
            Dictionary<string, int> places = new Dictionary<string, int>();

            foreach (UWClassicFit.Entry entry in english)
            {
                if (entry.IsOver)
                    over.Add(entry.Place + " " + entry.Key);

                places.TryGetValue(entry.Place, out int count);
                places[entry.Place] = count + 1;
            }

            Check.Str("fit: English - strings measured, none over", english.Count + " " + string.Join(", ", over), "110 ");
            Check.Str("fit: the places and how many strings each", string.Join(", ", new List<string>(PlaceCounts(places))),
                "creation question 7, creation button 40, creation name prompt 1, creation skill list 20, creation sex/class line 10, "
                + "creation attribute label 4, stats page class 8, stats page skill 20");

            UWStrings laid = new UWStrings(File.ReadAllBytes(pak));

            UWGameTextPack.Parse("2\t37\tWumpelgrumpfkolben\n").Apply(laid);

            List<string> laidOver = new List<string>();

            foreach (UWClassicFit.Entry entry in new UWClassicFit(data.Session).Measure(new UWGameTexts(laid, data.GameData.Profile)))
            {
                if (entry.IsOver)
                    laidOver.Add(entry.Place + " " + entry.Key + " " + (entry.Width > entry.Box));
            }

            Check.Str("fit: a made-up long skill name is over in every place drawing it", string.Join(", ", laidOver),
                "creation button 2:37 True, creation skill list 2:37 True, stats page skill 2:37 True");
        }

        private static IEnumerable<string> PlaceCounts(Dictionary<string, int> places)
        {
            foreach (KeyValuePair<string, int> pair in places)
                yield return pair.Key + " " + pair.Value;
        }
    }
}
