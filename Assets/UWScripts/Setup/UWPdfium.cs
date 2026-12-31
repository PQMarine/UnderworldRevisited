using System;
using System.Runtime.InteropServices;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// The few PDFium functions the manual needs: the library
    /// renders the manual of the GOG version for the help window (UWManual). PDFium comes as a
    /// native library from bblanchon/pdfium-binaries (release chromium/8066), under
    /// Assets/Plugins/PDFium; its licences are in ThirdParty/PDFium and THIRD_PARTY_NOTICES.md.
    ///
    /// The signatures follow include/fpdfview.h of that release. On x64 there is one calling
    /// convention, so the default of DllImport fits. "pdfium" resolves to pdfium.dll,
    /// libpdfium.so and libpdfium.dylib. In the project: pdfium.dll for Windows and
    /// libpdfium.so for Linux, both x64 and of the same release; no macOS library yet.
    /// </summary>
    internal static class UWPdfium
    {
        private const string Library = "pdfium";

        /// <summary>FPDF_ANNOT: draw the page's annotations too.</summary>
        public const int RenderAnnotations = 0x01;

        [DllImport(Library)]
        public static extern void FPDF_InitLibrary();

        [DllImport(Library)]
        public static extern void FPDF_DestroyLibrary();

        /// <summary>The path is UTF-8 and zero-terminated (fpdfview.h).</summary>
        [DllImport(Library)]
        public static extern IntPtr FPDF_LoadDocument(byte[] path, string password);

        [DllImport(Library)]
        public static extern void FPDF_CloseDocument(IntPtr document);

        [DllImport(Library)]
        public static extern int FPDF_GetPageCount(IntPtr document);

        [DllImport(Library)]
        public static extern IntPtr FPDF_LoadPage(IntPtr document, int index);

        [DllImport(Library)]
        public static extern void FPDF_ClosePage(IntPtr page);

        [DllImport(Library)]
        public static extern float FPDF_GetPageWidthF(IntPtr page);

        [DllImport(Library)]
        public static extern float FPDF_GetPageHeightF(IntPtr page);

        [DllImport(Library)]
        public static extern IntPtr FPDFBitmap_Create(int width, int height, int alpha);

        [DllImport(Library)]
        public static extern int FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height,
            uint colour);

        [DllImport(Library)]
        public static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int startX, int startY,
            int sizeX, int sizeY, int rotate, int flags);

        [DllImport(Library)]
        public static extern IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);

        [DllImport(Library)]
        public static extern int FPDFBitmap_GetStride(IntPtr bitmap);

        [DllImport(Library)]
        public static extern void FPDFBitmap_Destroy(IntPtr bitmap);
    }
}
