#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The gamepad's letter grid (UWLetterGrid): the bottom
        /// row's keys and the hint line under them. The letter rows are typed keys and stay in the
        /// code.</summary>
        private static void Grid()
        {
            Add("grid.key.case", "Aa");
            Add("grid.key.space", "Space");
            Add("grid.key.delete", "Delete");
            Add("grid.key.cancel", "Cancel");
            Add("grid.key.done", "Done");

            Add("grid.hint.type", "type");
            Add("grid.hint.delete", "delete");
            Add("grid.hint.space", "space");
            Add("grid.hint.case", "Aa");
            Add("grid.hint.done", "done");
        }
    }
}
