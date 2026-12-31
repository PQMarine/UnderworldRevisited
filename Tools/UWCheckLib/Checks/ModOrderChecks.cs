using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MODS WINDOW'S ORDER (order.json, UWModOrder) on a made-up folder: the mods it names
    /// first in its order, the rest alphabetically; one switched off is not loaded and one requiring it neither;
    /// the window's list holds them all with why; a broken order.json gives every mod on; the file written and
    /// read back; a mod's readme or description.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckModOrder()
        {
            Check.Group("Mods: the load order and the switches (UWModOrder, order.json)");

            string root = Path.Combine(Path.GetTempPath(), "uwselfcheck-modorder-" + Guid.NewGuid().ToString("N"));

            try
            {
                ModFolder(root, "alpha", "{ \"id\": \"o.alpha\", \"name\": \"Alpha\" }");
                ModFolder(root, "beta", "{ \"id\": \"o.beta\" }");
                ModFolder(root, "gamma", "{ \"id\": \"o.gamma\", \"requires\": [\"o.beta\"] }");
                ModFolder(root, "delta", "{ \"id\": \"o.delta\", \"description\": \"Delta's own words.\" }");
                ModFolder(root, "broken", "{ \"id\": ");
                File.WriteAllText(Path.Combine(root, "alpha", "README.md"), "# Alpha\r\nWhat it does.", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(root, UWModOrder.FileName),
                    "{ \"order\": [\"o.delta\", \"o.alpha\", \"o.gone\"], \"disabled\": [\"o.beta\"] }", new UTF8Encoding(false));

                UWModCatalog catalog = UWModCatalog.Scan(root);

                Check.Str("order: the named first in the file's order, the rest alphabetically (the window's list)",
                    string.Join(" ", catalog.All.ConvertAll(entry => entry.Id)), "o.delta o.alpha o.beta o.gamma");
                Check.Str("order: loaded in that order, the switched-off one and what requires it not",
                    string.Join(" ", catalog.Loaded.ConvertAll(entry => entry.Id)), "o.delta o.alpha");
                Check.Str("order: why - switched off, and the one requiring it",
                    catalog.ReasonOf("o.beta") + " | " + catalog.ReasonOf("o.gamma") + " | " + (catalog.ReasonOf("o.alpha") ?? "loaded"),
                    "switched off | needs o.beta, which is switched off | loaded");
                Check.Str("order: switched off is no failure; the broken mod.json is the one unreadable",
                    catalog.Disabled.Count + " " + catalog.Unreadable.Count + " " + (catalog.Unreadable.Count == 1 && catalog.Unreadable[0].StartsWith("broken")),
                    "1 1 True");
                UWModCatalog.Broken brokenOne = catalog.BrokenMods.Count == 1 ? catalog.BrokenMods[0] : null;

                Check.Str("broken: kept with its name, kind and place for the window; a mod's place from the folder on",
                    brokenOne == null ? "none" : brokenOne.Name + " " + brokenOne.Kind + " " + catalog.WhereInFolder(brokenOne.Location)
                        + " " + catalog.WhereInFolder(catalog.All.Find(entry => entry.Id == "o.alpha").Source.Location),
                    "broken BadManifest broken alpha");

                Check.Str("readme: a README.md first, else mod.json's description, else none",
                    catalog.All.Find(entry => entry.Id == "o.alpha").Readme().Replace("\n", "/") + " | "
                    + catalog.All.Find(entry => entry.Id == "o.delta").Readme() + " | "
                    + (catalog.All.Find(entry => entry.Id == "o.beta").Readme() ?? "none"),
                    "# Alpha/What it does. | Delta's own words. | none");

                // A description without end (the editor sets none) cut for the window.
                UWModCatalog.Entry longEntry = new UWModCatalog.Entry(UWModSource.Folder(Path.Combine(root, "beta")),
                    new UWModManifest { Id = "o.long", Description = new string('x', UWModCatalog.ReadmeLimit + 500) });

                Check.Str("readme: a description longer than the window takes is cut, with a mark",
                    longEntry.Readme().Length + " " + longEntry.Readme().EndsWith("\n..."), (UWModCatalog.ReadmeLimit + 4) + " True");

                // A README.md as rich text.
                Check.Str("markdown: heading, joined paragraph, bold and italic, a list, a link, code, a rule, a Unity tag left alone",
                    UWMarkdownLite.ToRichText("# Title\n\nOne line\nand the next with **bold** and *slant*.\n\n- item one\n  - nested\n"
                        + "1. first\n\nSee [the site](https://x.org) and `code` with my_mod_name.\n\n---\n\n```\nraw *text*\n```\n<b>not bold</b>", "ABCDEF")
                        .Replace("\n", "/"),
                    "<b><color=#ABCDEF>Title</color></b>//One line and the next with <b>bold</b> and <i>slant</i>.//"
                    + "• item one/    • nested/1. first//See the site (https://x.org) and code with my_mod_name.///    raw *text*/< b>not bold< /b>");

                // Written and read back; switching on again.
                UWModOrder order = new UWModOrder();

                order.Order.AddRange(new[] { "o.gamma", "o.beta", "o.alpha", "o.delta" });
                Check.Bool("write: order.json written", order.Write(root) == null, true);

                UWModCatalog again = UWModCatalog.Scan(root);

                Check.Str("write: read back, nothing off - every mod loaded, each after what it requires",
                    string.Join(" ", again.Loaded.ConvertAll(entry => entry.Id)), "o.beta o.gamma o.alpha o.delta");
                Check.Str("write: the file's text", order.ToJson().Replace("\n", "/"),
                    "{/  \"order\": [/    \"o.gamma\",/    \"o.beta\",/    \"o.alpha\",/    \"o.delta\"/  ],/  \"disabled\": []/}/");

                // A broken order.json: every mod on, alphabetically, with a warning.
                File.WriteAllText(Path.Combine(root, UWModOrder.FileName), "{ \"order\": [ ", new UTF8Encoding(false));

                UWModCatalog broken = UWModCatalog.Scan(root);

                Check.Str("broken order.json: every mod on, alphabetically, a warning",
                    string.Join(" ", broken.Loaded.ConvertAll(entry => entry.Id)) + " " + broken.Warnings.Exists(line => line.StartsWith(UWModOrder.FileName)),
                    "o.alpha o.beta o.delta o.gamma True");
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
    }
}
