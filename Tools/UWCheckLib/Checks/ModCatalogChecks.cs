using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MOD FOLDER'S CATALOG on a made-up folder:
    /// a folder mod, one a level deeper, a zip with a top folder, an editor package (.uwmod), the same id
    /// as a folder and a zip (the folder wins), a bad id, a requirement too old, a ring and a mod needing
    /// it, a mod for the second game only. Also the JSON reader's values and errors.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckModCatalog()
        {
            Check.Group("Mods: the folder's catalog (UWModCatalog, UWModSource, UWModManifest, UWJsonReader)");

            // The JSON reader.
            object value = UWJsonReader.Parse("﻿{ \"a\": [1, 2.5, \"x\\u0041\", true, null], \"b\": { \"c\": false } }");
            Dictionary<string, object> jsonObject = value as Dictionary<string, object>;
            List<object> list = UWJsonReader.GetList(jsonObject, "a");

            Check.Str("json: values of every kind",
                list.Count + " " + list[0] + " " + list[1] + " " + list[2] + " " + list[3] + " " + (list[4] == null)
                + " " + UWJsonReader.GetObject(jsonObject, "b")["c"], "5 1 2.5 xA True True False");
            UWJsonReader.TryParseObject("{\n \"a\": 1,\n \"b\" 2 }", out string error);
            Check.Str("json: an error names its line", error, "line 3: expected ':'");

            string root = Path.Combine(Path.GetTempPath(), "uwselfcheck-mods-" + Guid.NewGuid().ToString("N"));

            try
            {
                ModFolder(root, "base", "{ \"id\": \"a.base\", \"version\": \"1.2\", \"games\": [\"uw1\"] }");
                ModFolder(Path.Combine(root, "Graphics"), "ext", "{ \"id\": \"b.ext\", \"version\": \"1.0\", \"requires\": [\"a.base >= 1.0\"] }");
                ModZip(Path.Combine(root, "c-mod.zip"), "cmod/", "{ \"id\": \"c.zip\", \"version\": \"3\" }");
                ModZip(Path.Combine(root, "zzz-dup.zip"), string.Empty, "{ \"id\": \"a.base\", \"version\": \"9.0\" }");
                ModFolder(root, "bad", "{ \"id\": \"Bad Id\" }");
                ModFolder(root, "old", "{ \"id\": \"d.old\", \"requires\": [\"a.base >= 2.0\"] }");
                ModFolder(root, "one", "{ \"id\": \"e.one\", \"requires\": [\"e.two\"] }");
                ModFolder(root, "two", "{ \"id\": \"e.two\", \"requires\": [\"e.one\"] }");
                ModFolder(root, "dep", "{ \"id\": \"f.dep\", \"requires\": [\"e.one\"] }");
                ModZip(Path.Combine(root, "garamon.uwmod"), string.Empty,
                    "{ \"format\": 2, \"game\": \"uw1\", \"id\": \"editor.garamon-moved\", \"name\": \"Garamon moved\", \"version\": \"1.0.0\", \"authors\": [\"Someone\"], \"files\": [] }");
                ModFolder(root, "second", "{ \"id\": \"x.uw2\", \"games\": [\"uw2\"] }");
                // A folder without a mod.json is a category folder (searched, not refused); a zip without one is refused.
                ModFolder(root, "empty", null);

                using (ZipArchive noManifest = ZipFile.Open(Path.Combine(root, "nomanifest.zip"), ZipArchiveMode.Create))
                    ZipText(noManifest, "readme.txt", "no manifest");

                UWModCatalog catalog = UWModCatalog.Scan(root);
                List<string> loaded = new List<string>();

                foreach (UWModCatalog.Entry loadedEntry in catalog.Loaded)
                    loaded.Add(loadedEntry.Id);

                Check.Str("mods: loaded in order, each after what it requires", string.Join(" ", loaded),
                    "a.base b.ext c.zip editor.garamon-moved x.uw2");

                UWModCatalog.Entry firstEntry = catalog.Loaded[0];

                Check.Str("mods: the folder wins over a zip of the same id", firstEntry.Source.IsZip + " " + firstEntry.Manifest.Version, "False 1.2");
                Check.Bool("mods: ... with a line about the zip left out",
                    catalog.Warnings.Exists(line => line.StartsWith("a.base: found twice")), true);

                string refused = string.Join(" | ", catalog.Refused);

                Check.Bool("mods: refused - no mod.json, a bad id, too old, the ring and what needs it (" + catalog.Refused.Count + ")",
                    refused.Contains("nomanifest.zip: no mod.json") && !refused.Contains("empty") && refused.Contains("bad: no valid id")
                    && refused.Contains("d.old") && refused.Contains("found 1.2")
                    && refused.Contains("e.one") && refused.Contains("e.two") && refused.Contains("f.dep")
                    && catalog.Refused.Count == 6, true);

                UWModCatalog.Entry package = catalog.Loaded.Find(entry => entry.Id == "editor.garamon-moved");

                Check.Str("mods: the editor's package read as format 2 for uw1",
                    package.Manifest.IsEditorPackage + " " + package.Manifest.Kind + " " + string.Join(",", package.Manifest.Games)
                    + " " + string.Join(",", package.Manifest.Authors), "True uwmod uw1 Someone");

                UWModCatalog.Entry zip = catalog.Loaded.Find(entry => entry.Id == "c.zip");

                Check.Str("mods: a zip read from inside its one top folder",
                    zip.Source.IsZip + " " + string.Join(",", zip.Source.ListFiles()) + " " + (zip.Source.ReadAllText("pictures/readme.txt") ?? "none"),
                    "True mod.json,pictures/readme.txt hello");

                Check.Str("mods: the first game's set leaves out the second game's mod", catalog.SetFor("uw1").Key,
                    "a.base@1.2;b.ext@1.0;c.zip@3;editor.garamon-moved@1.0.0;");
                Check.Str("mods: a folder that does not exist has none", string.Join("|", UWModCatalog.Scan(Path.Combine(root, "nowhere")).Describe()),
                    "Mods: none");
                // IDS: an editor package's as the Underworld Editor writes it; ours keep our rule.
                string idsFolder = Path.Combine(root, "ids");

                Directory.CreateDirectory(idsFolder);
                ModZip(Path.Combine(idsFolder, "spaced.uwmod"), string.Empty,
                    "{ \"format\": 2, \"game\": \"uw1\", \"id\": \"Conversation and item name test.mod\", \"version\": \"1.0.0\", \"files\": [] }");
                ModFolder(idsFolder, "ours", "{ \"id\": \"Our Mod\" }");

                UWModCatalog ids = UWModCatalog.Scan(idsFolder);

                Check.Str("ids: an editor package's with spaces and capitals taken, ours refused",
                    string.Join("|", ids.Loaded.ConvertAll(entry => entry.Id)) + " / " + ids.BrokenMods.Count + " "
                    + (ids.BrokenMods.Count == 1 ? ids.BrokenMods[0].Name + " " + ids.BrokenMods[0].Kind : "-")
                    + " / " + UWModManifest.IsValidEditorId("a\tb") + " " + UWModManifest.IsValidEditorId("  "),
                    "Conversation and item name test.mod / 1 ours NoId / False False");

                Check.Str("mods: versions compared as numbers", UWModManifest.CompareVersions("1.10", "1.9") + " " + UWModManifest.CompareVersions("2", "2.0"), "1 0");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
            }
        }

        private static void ModFolder(string parent, string name, string json)
        {
            string folder = Path.Combine(parent, name);

            Directory.CreateDirectory(folder);

            if (json != null)
                File.WriteAllText(Path.Combine(folder, UWModManifest.FileName), json, new UTF8Encoding(false));
            else
                File.WriteAllText(Path.Combine(folder, "readme.txt"), "no manifest");
        }

        private static void ModZip(string zip, string top, string json)
        {
            using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                ZipText(archive, top + UWModManifest.FileName, json);
                ZipText(archive, top + "pictures/readme.txt", "hello");
            }
        }

        private static void ZipText(ZipArchive zip, string name, string text)
        {
            using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)))
                writer.Write(text);
        }
    }
}
