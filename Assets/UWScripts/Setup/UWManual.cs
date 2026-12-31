using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// The game's manual in the help window: the GOG version
    /// brings it as a PDF next to game.gog; nothing of it is shipped with this project. PDFium
    /// (UWPdfium) renders a page straight at the size it is shown, 3 to 7 ms a page, so there is no image cache on disk - text rendered for its real size stays
    /// sharper than a scaled picture. The last few pages rendered are kept as textures.
    ///
    /// The PDF sets its text in fonts it does not embed (Palatino, Garamond and others), so
    /// PDFium substitutes similar ones, which reads well.
    ///
    /// SEVERAL DOCUMENTS: the running game's PDFs that
    /// UWGameDocuments finds - manual, reference card, map, its own book, cluebook - one open at a time
    /// (Select); the help's Manual tab shows a button for each. Found anew when the game changes.
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.Manual): the open document and the page shown outlive a scene.
    /// </summary>
    public sealed class UWManual
    {
        /// <summary>The name the GOG version gives the manual.</summary>
        public const string FileName = UWGameDocuments.GogManualName;

        /// <summary>The running game's documents (null until first asked), for which game, and the one open.</summary>
        private List<UWGameDocuments.Document> _documents;

        private IUWGameProfile _foundFor;

        private int _selected;

        /// <summary>The running game's documents, in the help's order; empty when there is none.</summary>
        public IReadOnlyList<UWGameDocuments.Document> Documents(UWInstallation installation)
        {
            EnsureDocuments(installation);

            return _documents;
        }

        /// <summary>The page shown, from zero - kept while the game runs, for the document shown; the others'
        /// pages in Pages by their file.</summary>
        public int Page { get; set; }

        /// <summary>The page each document was left at, by its file.</summary>
        public Dictionary<string, int> Pages { get; } = new Dictionary<string, int>();

        /// <summary>The cluebook asked for and its question showing, its index in the documents (-1 none).</summary>
        public int Asking { get; set; } = -1;

        /// <summary>The document shown, an index into Documents.</summary>
        public int Selected => _selected;

        /// <summary>Shows another document: the open one is closed, the next opens with EnsureOpen.</summary>
        public void Select(UWInstallation installation, int index)
        {
            EnsureDocuments(installation);

            if (index == _selected || index < 0 || index >= _documents.Count)
                return;

            CloseDocument();
            _selected = index;
            _tried = false;
        }

        private void EnsureDocuments(UWInstallation installation)
        {
            IUWGameProfile game = installation.Game;

            if (_documents != null && game == _foundFor)
                return;

            CloseDocument();
            _tried = false;
            _selected = 0;
            _foundFor = game;
            _documents = UWGameDocuments.Find(Folders(installation, game), game);
        }

        /// <summary>How many rendered pages are kept - a spread in the reading mode and the side
        /// view, with room for turning back and forth.</summary>
        private const int KeptPages = 8;

        private bool _tried;

        private bool _libraryUp;

        private IntPtr _document = IntPtr.Zero;

        private Vector2[] _pageSizes = new Vector2[0];

        private class RenderedPage
        {
            public int Index;
            public int Width;
            public int Height;
            public Texture2D Texture;
        }

        /// <summary>Most recently used first.</summary>
        private readonly List<RenderedPage> _rendered = new List<RenderedPage>();

        /// <summary>Why the manual cannot be shown, or null.</summary>
        public string Problem { get; private set; }

        public int PageCount => _pageSizes.Length;

        public bool IsOpen => _document != IntPtr.Zero;

        /// <summary>Opens the manual on first use; afterwards only answers whether it is open.
        /// </summary>
        public bool EnsureOpen(UWInstallation installation)
        {
            if (_tried)
                return IsOpen;

            _tried = true;

            EnsureDocuments(installation);

            string path = _selected < _documents.Count ? _documents[_selected].Path : null;

            if (path == null)
            {
                Problem = UWText.F("help.manual.not_found", FileName);

                return false;
            }

            try
            {
                if (!_libraryUp)
                {
                    UWPdfium.FPDF_InitLibrary();
                    _libraryUp = true;
                    Application.quitting += Close;
                }

                _document = UWPdfium.FPDF_LoadDocument(System.Text.Encoding.UTF8.GetBytes(path + "\0"), null);

                if (_document == IntPtr.Zero)
                {
                    Problem = UWText.F("help.manual.not_opened", path);

                    return false;
                }

                int count = UWPdfium.FPDF_GetPageCount(_document);

                _pageSizes = new Vector2[Mathf.Max(0, count)];

                for (int at = 0; at < _pageSizes.Length; at++)
                {
                    IntPtr page = UWPdfium.FPDF_LoadPage(_document, at);

                    if (page == IntPtr.Zero)
                    {
                        _pageSizes[at] = new Vector2(396f, 612f);
                        continue;
                    }

                    _pageSizes[at] = new Vector2(UWPdfium.FPDF_GetPageWidthF(page), UWPdfium.FPDF_GetPageHeightF(page));
                    UWPdfium.FPDF_ClosePage(page);
                }

                return true;
            }
            catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException
                || error is BadImageFormatException)
            {
                Problem = UWText.T("help.manual.unavailable");
                Debug.LogWarning("[Manual] PDFium could not be loaded: " + error.Message);
                _libraryUp = false;

                return false;
            }
        }

        /// <summary>The page's size in points (1/72 inch).</summary>
        public Vector2 GetPageSize(int index)
        {
            return index >= 0 && index < _pageSizes.Length ? _pageSizes[index] : new Vector2(396f, 612f);
        }

        /// <summary>The page rendered at exactly this many pixels, or null.</summary>
        public Texture2D GetPage(int index, int width, int height)
        {
            if (!IsOpen || index < 0 || index >= PageCount || width <= 0 || height <= 0)
                return null;

            for (int at = 0; at < _rendered.Count; at++)
            {
                RenderedPage kept = _rendered[at];

                if (kept.Index != index || kept.Width != width || kept.Height != height || kept.Texture == null)
                    continue;

                _rendered.RemoveAt(at);
                _rendered.Insert(0, kept);

                return kept.Texture;
            }

            Texture2D texture = Render(index, width, height);

            if (texture == null)
                return null;

            _rendered.Insert(0, new RenderedPage { Index = index, Width = width, Height = height, Texture = texture });

            while (_rendered.Count > KeptPages)
            {
                UnityEngine.Object.Destroy(_rendered[_rendered.Count - 1].Texture);
                _rendered.RemoveAt(_rendered.Count - 1);
            }

            return texture;
        }

        private Texture2D Render(int index, int width, int height)
        {
            IntPtr page = UWPdfium.FPDF_LoadPage(_document, index);

            if (page == IntPtr.Zero)
                return null;

            IntPtr bitmap = UWPdfium.FPDFBitmap_Create(width, height, 0);

            if (bitmap == IntPtr.Zero)
            {
                UWPdfium.FPDF_ClosePage(page);
                return null;
            }

            UWPdfium.FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
            UWPdfium.FPDF_RenderPageBitmap(bitmap, page, 0, 0, width, height, 0, UWPdfium.RenderAnnotations);

            int stride = UWPdfium.FPDFBitmap_GetStride(bitmap);
            byte[] source = new byte[stride * height];

            Marshal.Copy(UWPdfium.FPDFBitmap_GetBuffer(bitmap), source, 0, source.Length);

            UWPdfium.FPDFBitmap_Destroy(bitmap);
            UWPdfium.FPDF_ClosePage(page);

            // PDFium writes BGRx top down; the texture wants its rows bottom up, and the fourth
            // byte is left undefined without an alpha channel.
            byte[] pixels = new byte[width * height * 4];

            for (int row = 0; row < height; row++)
            {
                int from = row * stride;
                int to = (height - 1 - row) * width * 4;

                Buffer.BlockCopy(source, from, pixels, to, width * 4);

                for (int alpha = to + 3; alpha < to + (width * 4); alpha += 4)
                    pixels[alpha] = 255;
            }

            Texture2D texture = new Texture2D(width, height, TextureFormat.BGRA32, false)
            {
                name = "UWManual page " + (index + 1),
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);

            return texture;
        }

        /// <summary>
        /// Where the documents are looked for: the image of this session first, then the installation folder
        /// from the settings, then the usual GOG and Steam folders (UWGameDocuments adds each one's Extras) - THE RUNNING
        /// GAME'S ONLY, so the tab does not look in both games' folders and list their subfolders,
        /// and the second game's chosen folder only for the second game.
        /// </summary>
        private static List<string> Folders(UWInstallation installation, IUWGameProfile game)
        {
            List<string> folders = new List<string>();

            foreach (string place in new[] { installation.ImagePath, installation.InstallFolder, installation.OwnFolder(game) })
            {
                if (!string.IsNullOrEmpty(place))
                    folders.Add(File.Exists(place) ? Path.GetDirectoryName(place) : place);
            }

            folders.AddRange(installation.CommonFolders(game));

            return folders;
        }

        /// <summary>The open document and its pages go; the library stays up.</summary>
        private void CloseDocument()
        {
            foreach (RenderedPage kept in _rendered)
            {
                if (kept.Texture != null)
                    UnityEngine.Object.Destroy(kept.Texture);
            }

            _rendered.Clear();

            if (_document != IntPtr.Zero)
                UWPdfium.FPDF_CloseDocument(_document);

            _document = IntPtr.Zero;
            _pageSizes = new Vector2[0];
            Problem = null;
        }

        /// <summary>Closes the document and the library - at the end of the game (and of play mode
        /// in the editor, where the native library outlives the scripts).</summary>
        public void Close()
        {
            CloseDocument();

            if (_libraryUp)
                UWPdfium.FPDF_DestroyLibrary();

            _libraryUp = false;
            _tried = false;
            _pageSizes = new Vector2[0];
            Application.quitting -= Close;
        }
    }
}
