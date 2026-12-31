using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE MODS WINDOW (Docs/MOD-SUPPORT-PLAN.md): a window of the bar of its own.
    /// Left every mod in the folder Mods in its load order, each with
    /// its switch and Up and Down; right the chosen mod - its name, version and kind, its authors, credit and
    /// licence, whether it is loaded and why not, and its readme (README.md or README.txt, else mod.json's
    /// description). Below the buttons for the folder and the log. The order and the switches are written at once
    /// to the folder's order.json (UWModOrder), which another program may write as well; they take effect at the
    /// next start or load, when the catalog is scanned and the editor's packages are applied (UWMods).
    /// </summary>
    public partial class UWSetupMenu
    {
        /// <summary>The mod whose details stand on the right (its id), null for the first.</summary>
        private string _modsChosen;

        private Vector2 _modsListScroll;

        private Vector2 _modsTextScroll;

        /// <summary>The chosen mod's readme, read once when it is chosen (a zip is opened for it).</summary>
        private string _modsReadmeOf;

        private string _modsReadme;

        /// <summary>_modsReadme is rich text (a README.md turned by UWMarkdownLite).</summary>
        private bool _modsReadmeRich;

        /// <summary>Why order.json could not be written, shown until the window closes; null when it was.</summary>
        private string _modsAnswer;

        private const float ModsRow = 32f;

        private void DrawModsDialog(float width)
        {
            IUWRows rows = _passRows;
            // Scanned when the window opens and when the program gets the focus back (OnOpening, OnApplicationFocus).
            UWModCatalog catalog = Scene.Mods.Catalog;
            float top = _barBottom + ScreenMargin + 10f;
            // THE WHOLE SCREEN below the bar: a folder used a lot fills the list.
            float height = UWGuiTheme.ReferenceHeight - ScreenMargin - top;
            Rect dialog = rows.Dialog(width, width, top, height);
            float left = dialog.x + 20f;
            float inner = dialog.width - 40f;
            float y = dialog.y + 14f;

            // Started with -mods: the title says so, and a line below names the folder - cut at the
            // front where it is too long, so its own name stays - so one sees at once which folder took.
            rows.Title(new Rect(left, y, inner, 28f), UWText.T(Scene.Mods.FolderFromArgument ? "setup.mods.title_overridden" : "setup.mods.title"));
            y += 38f;

            if (Scene.Mods.FolderFromArgument)
                y += rows.Hint(left, y, inner, FolderLine(rows, Scene.Mods.Folder, inner)) + 8f;

            float bottom = dialog.yMax - 96f;
            float listWidth = Mathf.Floor(inner * 0.5f);
            float detailsLeft = left + listWidth + 20f;
            float detailsWidth = inner - listWidth - 20f;
            List<UWModCatalog.Entry> all = catalog.All;
            List<UWModCatalog.Broken> brokenMods = catalog.BrokenMods;

            if (all.Count == 0 && brokenMods.Count == 0)
                rows.Hint(left, y, inner, UWText.T("setup.mods.none"));
            else
            {
                // The chosen one: a mod by its id, a broken one by its place; else the first of the list.
                UWModCatalog.Entry chosen = all.Find(entry => entry.Id == _modsChosen);
                UWModCatalog.Broken chosenBroken = chosen == null ? brokenMods.Find(broken => BrokenKey + broken.Location == _modsChosen) : null;

                if (chosen == null && chosenBroken == null)
                {
                    if (all.Count > 0)
                        chosen = all[0];
                    else
                        chosenBroken = brokenMods[0];
                }

                DrawModsList(rows, catalog, chosen, chosenBroken, new Rect(left, y, listWidth, bottom - y));

                Rect details = new Rect(detailsLeft, y, detailsWidth, bottom - y);

                if (chosen != null)
                    DrawModDetails(rows, catalog, chosen, details);
                else
                    DrawBrokenDetails(rows, catalog, chosenBroken, details);
            }

            // Below: when the changes count, a write that failed, the folder and the log.
            float line = dialog.yMax - 88f;

            rows.Info(new Rect(left, line, inner, 24f), _modsAnswer ?? UWText.T("setup.mods.next_start"),
                _modsAnswer != null ? UWRowInfoEnum.Error : UWRowInfoEnum.Dim);

            string mods = UWText.T("setup.game.open_mods");
            float button = rows.FitWidth(mods, 120f);
            float buttonTop = dialog.yMax - 46f;

            if (rows.Action(new Rect(left, buttonTop, button, 30f), mods))
                OpenFolder(Scene.Mods.Folder);

            if (!string.IsNullOrEmpty(Application.consoleLogPath))
            {
                string log = UWText.T("setup.game.open_log");

                if (rows.Action(new Rect(left + button + 10f, buttonTop, rows.FitWidth(log, 120f), 30f), log))
                    OpenFolder(System.IO.Path.GetDirectoryName(Application.consoleLogPath));
            }

            if (rows.Done(dialog))
            {
                _openDialog = DialogEnum.None;
                _modsAnswer = null;
            }
        }

        /// <summary>The list's mark of the games a mod is for: "I", "II", "I / II" (none named: both).</summary>
        private static string GamesMark(UWModManifest manifest)
        {
            bool first = manifest.IsFor(UWGameProfiles.Uw1.ModId);
            bool second = manifest.IsFor(UWGameProfiles.Uw2.ModId);

            return first && second ? "I / II" : second ? "II" : first ? "I" : "-";
        }

        /// <summary>_modsChosen of a broken entry: this before its place (no id has it).</summary>
        private const string BrokenKey = "!";

        /// <summary>
        /// A mod's state for the list's colour and the details' line, one look for both: loaded;
        /// switched off (dim); for the other game only (dim, it does not load in this one); not loaded with why (red) -
        /// the catalog's reason, or the game files' for an editor's package they refused at the last start.
        /// </summary>
        private string ModState(UWModCatalog catalog, UWModCatalog.Entry entry, out UWRowInfoEnum look)
        {
            if (catalog.IsDisabled(entry.Id))
            {
                look = UWRowInfoEnum.Dim;

                return UWText.T("setup.mods.state_off");
            }

            string why = catalog.ReasonOf(entry.Id);

            // A conflict in the current order, at once: the other package's name, the shared files.
            UWModCatalog.Conflict conflict = why == null ? catalog.ConflictOf(UWMods.GameId(Scene.Installation.Game), entry.Id) : null;

            if (conflict != null)
            {
                look = UWRowInfoEnum.Error;

                return UWText.F("setup.mods.conflict", conflict.With.Manifest.Name ?? conflict.With.Id, string.Join(", ", conflict.Files));
            }

            // What only applying shows, from the last start; its conflicts are left out - the order may have changed since.
            UWModGameFiles files = Scene.Mods.GameFiles(Scene.Installation.Game);

            if (why == null && files != null)
            {
                string refused = files.Refused.Find(line => line.StartsWith(entry.Id + ": ", System.StringComparison.Ordinal)
                    && !line.EndsWith(UWModGameFiles.ConflictMark, System.StringComparison.Ordinal));

                if (refused != null)
                    why = refused.Substring(entry.Id.Length + 2);
            }

            if (why != null)
            {
                look = UWRowInfoEnum.Error;

                return UWText.F("setup.mods.state_refused", why);
            }

            if (!entry.Manifest.IsFor(UWMods.GameId(Scene.Installation.Game)))
            {
                List<string> titles = new List<string>();

                foreach (string game in entry.Manifest.Games)
                    titles.Add(UWGameProfiles.ByModId(game)?.Title ?? game);

                look = UWRowInfoEnum.Dim;

                return UWText.F("setup.mods.other_game", string.Join(", ", titles));
            }

            look = UWRowInfoEnum.Accent;

            return UWText.T("setup.mods.state_loaded");
        }

        /// <summary>The list: per mod its switch, its name in its state's colour (a click chooses it) and Up and Down;
        /// then what is no mod, in red, chosen the same way. Scrolled where it does not fit.</summary>
        private void DrawModsList(IUWRows rows, UWModCatalog catalog, UWModCatalog.Entry chosen, UWModCatalog.Broken chosenBroken, Rect view)
        {
            List<UWModCatalog.Entry> all = catalog.All;
            List<UWModCatalog.Broken> broken = catalog.BrokenMods;
            float content = ((all.Count + broken.Count) * ModsRow) + 4f;
            bool bar = content > view.height;
            float width = view.width - (bar ? ScrollBarRoom : 0f);
            string up = UWText.T("setup.mods.up");
            string down = UWText.T("setup.mods.down");
            float upWidth = rows.FitWidth(up, 54f);
            float downWidth = rows.FitWidth(down, 54f);
            float toggle = 30f;
            float games = rows.FitWidth("I / II", 44f);
            float name = width - toggle - games - upWidth - downWidth - 24f;

            _modsListScroll = rows.BeginScroll(view, _modsListScroll, new Rect(0f, 0f, width, Mathf.Max(view.height, content)));

            for (int at = 0; at < all.Count; at++)
            {
                UWModCatalog.Entry entry = all[at];
                float y = at * ModsRow;

                // THE CHOSEN ROW'S GROUND, from the switch to Down: its Up and Down are found at a glance.
                if (chosen != null && entry.Id == chosen.Id)
                    rows.RowHighlight(new Rect(0f, y, width, ModsRow));
                bool on = !catalog.IsDisabled(entry.Id);
                bool wanted = rows.Toggle(new Rect(0f, y + 2f, toggle - 4f, 26f), on, string.Empty);

                if (wanted != on)
                    WriteModOrder(catalog, -1, -1, entry.Id, !wanted);

                ModState(catalog, entry, out UWRowInfoEnum look);

                if (rows.ItemTinted(new Rect(toggle, y + 2f, name, 26f), entry.Manifest.Name ?? entry.Id,
                        chosen != null && entry.Id == chosen.Id, look == UWRowInfoEnum.Accent ? UWRowInfoEnum.Row : look))
                    _modsChosen = entry.Id;

                bool enabled = rows.Enabled;

                rows.Enabled = enabled && at > 0;

                // THE GAMES it is for: I, II, or I / II for both (a mod naming none is for both).
                rows.Info(new Rect(toggle + name + 8f, y + 2f, games, 26f), GamesMark(entry.Manifest), UWRowInfoEnum.Dim);

                if (rows.Action(new Rect(toggle + name + games + 16f, y + 2f, upWidth, 26f), up))
                    WriteModOrder(catalog, at, at - 1, null, false);

                rows.Enabled = enabled && at < all.Count - 1;

                if (rows.Action(new Rect(toggle + name + games + 20f + upWidth, y + 2f, downWidth, 26f), down))
                    WriteModOrder(catalog, at, at + 1, null, false);

                rows.Enabled = enabled;
            }

            for (int at = 0; at < broken.Count; at++)
            {
                UWModCatalog.Broken item = broken[at];

                if (item == chosenBroken)
                    rows.RowHighlight(new Rect(0f, (all.Count + at) * ModsRow, width, ModsRow));

                if (rows.ItemTinted(new Rect(toggle, ((all.Count + at) * ModsRow) + 2f, name, 26f), item.Name, item == chosenBroken, UWRowInfoEnum.Error))
                    _modsChosen = BrokenKey + item.Location;
            }

            rows.EndScroll();
        }

        /// <summary>The chosen mod: name, what it is, by whom, its credit and licence, whether it is loaded, and its
        /// readme below in a scroll view of its own.</summary>
        private void DrawModDetails(IUWRows rows, UWModCatalog catalog, UWModCatalog.Entry entry, Rect area)
        {
            UWModManifest manifest = entry.Manifest;
            float y = area.y;

            rows.Info(new Rect(area.x, y, area.width, 26f), manifest.Name ?? entry.Id, UWRowInfoEnum.Heading);
            y += 28f;

            string kind = manifest.IsEditorPackage ? UWText.T("setup.mods.kind_uwmod")
                : string.IsNullOrEmpty(manifest.Kind) ? string.Empty : manifest.Kind;
            string what = entry.Id + "  " + UWText.F("setup.mods.version", manifest.Version ?? "?") + (kind.Length > 0 ? "  " + kind : string.Empty);

            rows.Info(new Rect(area.x, y, area.width, 24f), what, UWRowInfoEnum.Dim);
            y += 24f;

            if (manifest.Authors.Count > 0)
            {
                rows.Info(new Rect(area.x, y, area.width, 24f), UWText.F("setup.mods.by", string.Join(", ", manifest.Authors)), UWRowInfoEnum.Row);
                y += 24f;
            }

            if (!string.IsNullOrEmpty(manifest.Credit))
            {
                rows.Info(new Rect(area.x, y, area.width, 24f), manifest.Credit, UWRowInfoEnum.Row);
                y += 24f;
            }

            if (!string.IsNullOrEmpty(manifest.Licence))
            {
                rows.Info(new Rect(area.x, y, area.width, 24f), UWText.F("setup.mods.licence", manifest.Licence), UWRowInfoEnum.Dim);
                y += 24f;
            }

            // Where it lies, then loaded, switched off, for the other game, or why not (ModState).
            rows.Info(new Rect(area.x, y, area.width, 24f), UWText.F("setup.mods.where", catalog.WhereInFolder(entry.Source.Location)), UWRowInfoEnum.Dim);
            y += 24f;

            string state = ModState(catalog, entry, out UWRowInfoEnum look);
            float stateHeight = Mathf.Max(24f, rows.TextHeight(state, look, area.width));

            // ITS WHOLE HEIGHT: the red and dim looks wrap and centre in their rectangle, so a rectangle of one line would let
            // a multi-line conflict grow upwards out of it over the line above.
            rows.Info(new Rect(area.x, y, area.width, stateHeight), state, look);
            y += stateHeight + 6f;
            rows.Separator(new Rect(area.x, y, area.width, 2f));
            y += 8f;

            // The readme, read once per choice; a README.md drawn as the little of Markdown it uses (UWMarkdownLite),
            // from the top of its view.
            if (_modsReadmeOf != entry.Id)
            {
                _modsReadmeOf = entry.Id;

                string readme = entry.Readme(out bool markdown);

                _modsReadmeRich = markdown;
                _modsReadme = readme == null ? UWText.T("setup.mods.no_readme")
                    : markdown ? UWMarkdownLite.ToRichText(readme, UWGuiTheme.AccentHex) : readme;
                _modsTextScroll = Vector2.zero;
            }

            Rect view = new Rect(area.x, y, area.width, area.yMax - y);
            float textWidth = area.width - ScrollBarRoom;
            float text = rows.ParagraphHeight(_modsReadme, textWidth, _modsReadmeRich) + 8f;

            _modsTextScroll = rows.BeginScroll(view, _modsTextScroll, new Rect(0f, 0f, textWidth, Mathf.Max(view.height, text)));
            rows.Paragraph(0f, 0f, textWidth, _modsReadme, _modsReadmeRich);
            rows.EndScroll();
        }

        /// <summary>What is no mod: its name, where it lies, what is wrong, and how to mend it.</summary>
        private void DrawBrokenDetails(IUWRows rows, UWModCatalog catalog, UWModCatalog.Broken broken, Rect area)
        {
            float y = area.y;

            rows.Info(new Rect(area.x, y, area.width, 26f), broken.Name, UWRowInfoEnum.Heading);
            y += 28f;
            rows.Info(new Rect(area.x, y, area.width, 24f), UWText.F("setup.mods.where", catalog.WhereInFolder(broken.Location)), UWRowInfoEnum.Dim);
            y += 24f;

            string state = UWText.F("setup.mods.state_refused", broken.Why);

            float stateHeight = Mathf.Max(24f, rows.TextHeight(state, UWRowInfoEnum.Error, area.width));

            rows.Info(new Rect(area.x, y, area.width, stateHeight), state, UWRowInfoEnum.Error);
            y += stateHeight + 6f;
            rows.Separator(new Rect(area.x, y, area.width, 2f));
            y += 8f;

            string fix;

            switch (broken.Kind)
            {
                case UWModCatalog.BrokenKind.NoManifest: fix = UWText.T("setup.mods.fix_no_manifest"); break;
                case UWModCatalog.BrokenKind.BadManifest: fix = UWText.T("setup.mods.fix_bad_manifest"); break;
                case UWModCatalog.BrokenKind.NoId: fix = UWText.T("setup.mods.fix_no_id"); break;
                default: fix = UWText.T("setup.mods.fix_bad_zip"); break;
            }

            rows.Paragraph(area.x, y, area.width, fix, false);
        }

        /// <summary>"Folder: path", the path cut at the front ("...") until the line fits width in the hint's look.</summary>
        private static string FolderLine(IUWRows rows, string folder, float width)
        {
            string path = folder ?? string.Empty;
            string line = UWText.F("setup.mods.folder", path);

            while (path.Length > 12 && rows.TextWidth(line, UWRowInfoEnum.Dim) > width)
            {
                path = path.Substring(Mathf.Max(1, path.Length / 10));
                line = UWText.F("setup.mods.folder", "..." + path);
            }

            return line;
        }

        /// <summary>
        /// Writes order.json after a change: from moved to to (Up, Down), or switched switched off or on. Every
        /// mod of the list goes into the order as it stands, so the file holds the whole order the window showed.
        /// </summary>
        private void WriteModOrder(UWModCatalog catalog, int from, int to, string switched, bool off)
        {
            UWModOrder order = new UWModOrder();

            foreach (UWModCatalog.Entry entry in catalog.All)
                order.Order.Add(entry.Id);

            // Ids order.json names whose mods are not there now (taken out for a while) keep their place at the end.
            foreach (string id in catalog.Order.Order)
            {
                if (!order.Order.Contains(id))
                    order.Order.Add(id);
            }

            foreach (string id in catalog.Order.Disabled)
                order.Disabled.Add(id);

            if (from >= 0 && to >= 0 && from < catalog.All.Count && to < catalog.All.Count)
            {
                string moved = order.Order[from];

                order.Order[from] = order.Order[to];
                order.Order[to] = moved;
            }

            if (switched != null)
            {
                if (off)
                    order.Disabled.Add(switched);
                else
                    order.Disabled.Remove(switched);
            }

            string error = order.Write(Scene.Mods.Folder);

            _modsAnswer = error != null ? UWText.F("setup.mods.write_failed", error) : null;
            Debug.Log("[Mods] " + (error == null ? UWModOrder.FileName + " written: " + string.Join(", ", order.Order)
                + (order.Disabled.Count > 0 ? "; off: " + string.Join(", ", order.Disabled) : string.Empty) : UWModOrder.FileName + " not written: " + error));
            Scene.Mods.Rescan();
        }
    }
}
