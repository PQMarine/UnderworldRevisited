using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// The help's MANUAL tab: the game's manual (the GOG PDF, rendered by UWManual) page by page
    /// beside the frame, and its READING MODE over the whole picture (DrawReadingKit). The window keeps whether the reading mode is open
    /// (UWHelpWindow.IsReading), its modal hold and the swallowed closing click, and draws it over
    /// everything after the panel.
    ///
    /// THE DOCUMENTS' ROW (the Steam version's extras): with more than one of the running
    /// game's PDFs found (UWManual.Documents) a row of buttons above the arrows picks one - manual, reference card,
    /// map, the game's own book, cluebook; each keeps its own page. The cluebook asks once before it opens
    /// (UWUserSettings.CluebookConfirmed).
    /// </summary>
    public sealed class UWHelpManualTab : UWHelpTab
    {
        private UWInput Input => Scene.Input;

        private UWManual Manual => Scene.Manual;

        /// <summary>The documents' buttons' row height.</summary>
        private const float DocumentRowHeight = 26f;

        private const float DocumentGap = 4f;

        /// <summary>Room on either side of a document's name in its button.</summary>
        private const float DocumentPadding = 6f;

        private static string DocumentName(UWDataImport.Install.UWGameDocuments.KindEnum kind)
        {
            switch (kind)
            {
                case UWDataImport.Install.UWGameDocuments.KindEnum.ReferenceCard:
                    return UWText.T("help.manual.doc.reference");
                case UWDataImport.Install.UWGameDocuments.KindEnum.Map:
                    return UWText.T("help.manual.doc.map");
                case UWDataImport.Install.UWGameDocuments.KindEnum.Memoirs:
                    return UWText.T("help.manual.doc.memoirs");
                case UWDataImport.Install.UWGameDocuments.KindEnum.SafePassage:
                    return UWText.T("help.manual.doc.passage");
                case UWDataImport.Install.UWGameDocuments.KindEnum.Cluebook:
                    return UWText.T("help.manual.doc.cluebook");
                default:
                    return UWText.T("help.manual.doc.manual");
            }
        }

        /// <summary>Another document: the page of the one shown kept, the chosen one's taken back.</summary>
        private void Show(int index)
        {
            System.Collections.Generic.IReadOnlyList<UWDataImport.Install.UWGameDocuments.Document> documents = Manual.Documents(Scene.Installation);

            if (index < 0 || index >= documents.Count || index == Manual.Selected)
                return;

            if (Manual.Selected < documents.Count)
                Manual.Pages[documents[Manual.Selected].Path] = Manual.Page;

            Manual.Select(Scene.Installation, index);
            Manual.Page = Manual.Pages.TryGetValue(documents[index].Path, out int page) ? page : 0;
        }

        /// <summary>The row of the documents' buttons, the one shown lit; nothing with one document. True while the
        /// cluebook's question stands in place of the page.</summary>
        private bool DrawDocuments(UWHelpKitFlow flow)
        {
            System.Collections.Generic.IReadOnlyList<UWDataImport.Install.UWGameDocuments.Document> documents = Manual.Documents(Scene.Installation);

            if (documents.Count <= 1)
                return false;

            UWKitRows kit = flow.Kit;
            UWKitRows.HelpLook look = UWHelpKitFlow.ButtonLook(UWGuiTheme.HelpFoldoutSize);
            // EACH BUTTON AS WIDE AS ITS NAME NEEDS, in as many rows as that takes (a name like "Memoirs of
            // Cabirus" would be cut at equal widths, and in the classic screen's narrow help every name would be cut when the row
            // was shared out): the buttons go into a row while they fit, the next starts a new row, and each row's
            // room left is shared out evenly among its buttons.
            float widthAll = flow.Width;
            float[] needed = new float[documents.Count];
            List<int> rowStarts = new List<int> { 0 };
            float used = 0f;

            for (int at = 0; at < documents.Count; at++)
            {
                needed[at] = Mathf.Min(widthAll, kit.HelpTextWidth(DocumentName(documents[at].Kind), look) + (2f * DocumentPadding));

                float with = used + (used > 0f ? DocumentGap : 0f) + needed[at];

                if (used > 0f && with > widthAll)
                {
                    rowStarts.Add(at);
                    used = needed[at];
                }
                else
                    used = with;
            }

            Rect[] buttons = new Rect[documents.Count];

            for (int row = 0; row < rowStarts.Count; row++)
            {
                int first = rowStarts[row];
                int end = row + 1 < rowStarts.Count ? rowStarts[row + 1] : documents.Count;
                Rect rowRect = flow.Take(DocumentRowHeight);
                float names = 0f;

                if (row > 0)
                    rowRect.y += row * DocumentGap;

                for (int at = first; at < end; at++)
                    names += needed[at];

                float extra = Mathf.Max(0f, (rowRect.width - names - ((end - first - 1) * DocumentGap)) / (end - first));
                float x = rowRect.x;

                for (int at = first; at < end; at++)
                {
                    buttons[at] = new Rect(x, rowRect.y, needed[at] + extra, DocumentRowHeight);
                    x += buttons[at].width + DocumentGap;
                }
            }

            if (rowStarts.Count > 1)
                flow.Space((rowStarts.Count - 1) * DocumentGap);

            for (int at = 0; at < documents.Count; at++)
            {
                bool shown = at == Manual.Selected && Manual.Asking < 0;
                Rect button = buttons[at];

                if (!kit.HelpButton(button, DocumentName(documents[at].Kind), look, shown ? UWGuiTheme.Hover : UWGuiTheme.Panel,
                    UWGuiTheme.Hover, UWGuiTheme.Text))
                    continue;

                if (documents[at].IsSpoiler && !Scene.Settings.CluebookConfirmed)
                    Manual.Asking = at;
                else
                {
                    Manual.Asking = -1;
                    Show(at);
                }
            }

            flow.Space(6f);

            if (Manual.Asking < 0)
                return false;

            // The question in place of the page: open the cluebook (once, then never asked again), or not now.
            flow.Line(UWText.T("help.manual.spoiler"), UWHelpLookEnum.Text);
            flow.Space(6f);

            Rect answers = flow.Take(DocumentRowHeight);
            float half = (answers.width - DocumentGap) / 2f;

            if (kit.HelpButton(new Rect(answers.x, answers.y, half, DocumentRowHeight), UWText.T("help.manual.spoiler_open"), look,
                UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text))
            {
                Scene.Settings.CluebookConfirmed = true;
                Show(Manual.Asking);
                Manual.Asking = -1;
            }
            else if (kit.HelpButton(new Rect(answers.x + half + DocumentGap, answers.y, half, DocumentRowHeight), UWText.T("help.manual.spoiler_cancel"),
                look, UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text))
                Manual.Asking = -1;

            return Manual.Asking >= 0;
        }

        public override UWHelpTabId Id => UWHelpTabId.Manual;

        public override string TitleId => "help.tab.manual";

        /// <summary>While the manual is read large the game hears neither keys nor clicks.</summary>
        public override bool CapturesKeys => Window.IsReading;

        public override bool Scrolls => false;

        private void Turn(int pages)
        {
            Manual.Page = Mathf.Clamp(Manual.Page + pages, 0, Mathf.Max(0, Manual.PageCount - 1));
        }

        private float PageWidth(int page, float height)
        {
            if (page < 0)
                return 0f;

            Vector2 size = Manual.GetPageSize(page);

            return size.y > 0f ? height * size.x / size.y : 0f;
        }

        private static int LastShown(int left, int right)
        {
            return Mathf.Max(left, right);
        }

        // ------------------------------------------------- On the kit

        /// <summary>The page arrows' width and the row's height (the IMGUI form's 44 and 28).</summary>
        private const float ArrowWidth = 44f;

        private const float ArrowRowHeight = 28f;

        /// <summary>
        /// THE MANUAL ON THE KIT: the same rows as the IMGUI form - the arrows with "Page x of y" between them, the
        /// line about the reading mode, the page as large as the room allows at whole screen pixels - a
        /// press on the page opens the reading mode, the wheel turns. Without PDFium (the Linux build
        /// without it) or without the manual: its title and the reason.
        /// </summary>
        protected override void OnDrawKit(UWHelpKitFlow flow)
        {
            if (DrawDocuments(flow))
                return;

            if (!Manual.EnsureOpen(Scene.Installation))
            {
                flow.Line(UWText.T("help.manual.title"), UWHelpLookEnum.Heading);
                flow.Line(Manual.Problem ?? UWText.T("help.manual.cannot_show"), UWHelpLookEnum.Dim);

                return;
            }

            int count = Manual.PageCount;

            Manual.Page = Mathf.Clamp(Manual.Page, 0, Mathf.Max(0, count - 1));

            UWKitRows kit = flow.Kit;
            UWKitRows.HelpLook arrow = UWHelpKitFlow.ButtonLook(UWGuiTheme.HelpFoldoutSize);
            Rect row = flow.Take(ArrowRowHeight);

            if (kit.HelpButton(new Rect(row.x, row.y, ArrowWidth, ArrowRowHeight), "<", arrow, UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text))
                Turn(-1);

            kit.HelpText(new Rect(row.x + ArrowWidth, row.y, Mathf.Max(0f, row.width - (2f * ArrowWidth)), ArrowRowHeight),
                UWText.F("help.manual.page", Manual.Page + 1, count), UWHelpKitFlow.OneLine(UWHelpLookEnum.Text, TextAnchor.MiddleCenter));

            if (kit.HelpButton(new Rect(row.xMax - ArrowWidth, row.y, ArrowWidth, ArrowRowHeight), ">", arrow, UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text))
                Turn(1);

            flow.Line(UWText.T("help.manual.click_to_read"), UWHelpLookEnum.Dim);
            flow.Space(6f);

            Rect space = flow.Rest();

            if (space.width < 4f || space.height < 4f)
                return;

            // The page as large as the space allows, placed on whole screen pixels (the flow's units are
            // the canvas', from the screen's top-left corner).
            float scale = _context.Scale;
            Vector2 size = Manual.GetPageSize(Manual.Page);
            float left = space.x * scale;
            float top = space.y * scale;
            float roomWidth = space.width * scale;
            float roomHeight = space.height * scale;

            int width = Mathf.FloorToInt(Mathf.Min(roomWidth, roomHeight * size.x / size.y));
            int height = Mathf.RoundToInt(width * size.y / size.x);

            if (width < 16 || height < 16)
                return;

            Rect onScreen = new Rect(Mathf.Round(left + ((roomWidth - width) / 2f)), Mathf.Round(top), width, height);
            Rect units = new Rect(onScreen.x / scale, onScreen.y / scale, width / scale, height / scale);
            Texture2D page = Manual.GetPage(Manual.Page, width, height);

            if (page != null)
                kit.Picture(units, page);

            if (kit.PressedIn(units))
                Window.SetReading(true);
            else
            {
                float wheel = kit.WheelIn(space);

                if (wheel != 0f)
                    Turn(wheel < 0f ? 1 : -1);
            }
        }

        /// <summary>
        /// The manual over the whole picture. Page one is the cover and stands alone on the
        /// right; after it the even pages lie left and the odd ones right, as in the printed
        /// booklet. Two pages when both fit at screen height, one otherwise.
        ///
        /// THE READING MODE ON THE KIT: as the IMGUI form's DrawReading - the shade over the whole picture, one page or the
        /// spread at screen height on whole pixels, the arrows and the page line in the help's scale; the
        /// arrow keys, PageUp and PageDown, Space, Home and End turn (held keys repeat, as the system's
        /// repeat did for IMGUI's KeyDown), the wheel too; Escape, Tab (not with Alt) or a press on a page
        /// closes it, and the closing press is the help's (UWHelpWindow.SetReading's swallow).
        /// </summary>
        public void DrawReadingKit(UWHelpContext context, UWKitRows kit)
        {
            _context = context;

            int count = Manual.PageCount;

            if (count <= 0)
            {
                Window.SetReading(false);
                return;
            }

            float width = Screen.width;
            float height = Screen.height;
            float margin = Mathf.Round(height * 0.03f);
            float bar = Mathf.Round(height * 0.05f);
            float arrowZone = Mathf.Round(height * 0.08f);
            float pageHeight = height - (2f * margin) - bar;
            float room = width - (2f * (margin + arrowZone));

            // Which pages: the spread around the current page if two fit.
            int left = (Manual.Page % 2 == 1) ? Manual.Page : Manual.Page - 1;
            int right = left + 1 < count ? left + 1 : -1;
            float spreadWidth = PageWidth(left, pageHeight) + PageWidth(right, pageHeight);
            bool spread = spreadWidth <= room;

            if (!spread)
            {
                left = Manual.Page;
                right = -1;
            }

            // Shrink when even a single page is too wide (a very narrow window).
            float shown = PageWidth(left, pageHeight) + PageWidth(right, pageHeight);

            if (shown > room && shown > 0f)
            {
                pageHeight *= room / shown;
                shown = room;
            }

            // The kit's units are the help's scale: screen pixels divided by it.
            float scale = UWGuiTheme.Scale;
            float unitsWide = width / scale;

            kit.Fill(new Rect(0f, 0f, unitsWide, UWGuiTheme.ReferenceHeight), UWGuiTheme.ReadingShade);

            float x = Mathf.Round((width - shown) / 2f);
            float y = Mathf.Round(margin + ((height - (2f * margin) - bar - pageHeight) / 2f));
            bool clickedPage = false;

            foreach (int page in new[] { left, right })
            {
                if (page < 0)
                    continue;

                int pageWidth = Mathf.RoundToInt(PageWidth(page, pageHeight));
                int roundedHeight = Mathf.RoundToInt(pageHeight);
                Rect units = new Rect(x / scale, y / scale, pageWidth / scale, roundedHeight / scale);
                Texture2D pageTexture = Manual.GetPage(page, pageWidth, roundedHeight);

                if (pageTexture != null)
                    kit.Picture(units, pageTexture);

                if (kit.PressedIn(units))
                    clickedPage = true;

                x += pageWidth;
            }

            int step = spread ? 2 : 1;

            // Arrows, page number and hint in the help's own scale.
            float arrowWidth = arrowZone / scale;
            float arrowTop = (UWGuiTheme.ReferenceHeight / 2f) - 40f;
            UWKitRows.HelpLook arrow = UWHelpKitFlow.ButtonLook(UWGuiTheme.HelpArrowSize);

            if (Manual.Page > 0 && kit.HelpButton(new Rect(margin / scale, arrowTop, arrowWidth, 80f), "<", arrow,
                UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text))
                Turn(-step);

            if (LastShown(left, right) < count - 1
                && kit.HelpButton(new Rect(unitsWide - (margin / scale) - arrowWidth, arrowTop, arrowWidth, 80f), ">", arrow,
                    UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text))
                Turn(step);

            string pages = right >= 0 && left >= 0
                ? UWText.F("help.manual.pages", left + 1, right + 1, count)
                : UWText.F("help.manual.page", Mathf.Max(left, right) + 1, count);

            kit.HelpText(new Rect(0f, UWGuiTheme.ReferenceHeight - (bar / scale) - (margin / scale), unitsWide, bar / scale),
                pages + "      " + UWText.T("help.manual.reading_keys"), UWHelpKitFlow.OneLine(UWHelpLookEnum.Text, TextAnchor.MiddleCenter));

            // The keys and the wheel - the game hears none of them while reading.
            UnityEngine.InputSystem.Keyboard keyboard = Input.Keyboard;

            if (keyboard != null)
            {
                if (kit.KeyWithRepeat(UnityEngine.InputSystem.Key.LeftArrow) || kit.KeyWithRepeat(UnityEngine.InputSystem.Key.PageUp))
                    Turn(-step);

                if (kit.KeyWithRepeat(UnityEngine.InputSystem.Key.RightArrow) || kit.KeyWithRepeat(UnityEngine.InputSystem.Key.PageDown)
                    || kit.KeyWithRepeat(UnityEngine.InputSystem.Key.Space))
                    Turn(step);

                if (keyboard.homeKey.wasPressedThisFrame)
                    Manual.Page = 0;

                if (keyboard.endKey.wasPressedThisFrame)
                    Manual.Page = count - 1;

                // Tab not with Alt: that is the switch to another program.
                if (Scene.InputLayers.Takes(UWInputLayer.Help) || (keyboard.tabKey.wasPressedThisFrame && !keyboard.altKey.isPressed))
                {
                    Window.SetReading(false);
                    return;
                }
            }

            float wheel = kit.WheelIn(new Rect(0f, 0f, unitsWide, UWGuiTheme.ReferenceHeight));

            if (wheel != 0f)
                Turn(wheel < 0f ? step : -step);
            else if (clickedPage)
            {
                // The click that closes is the help's: the game gets neither its release nor the
                // button held down after it.
                Window.SetReading(false, true);
            }
        }
    }
}
