using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE LARGE BLACKROCK GEM'S COLOURS IN THE SCENE (UWBlackrockGemLook): the colour the game gives a
    /// register of the model - the used facets glowing, the facet the gem shows, the body pulsing on the game clock, and the
    /// blinking once every gem is used. UWModelColourView repaints the model with it.
    /// </summary>
    public static class UWBlackrockGemView
    {
        /// <summary>The colour the game gives a register now, -1 when the gem does not set it: the quest byte of the used gems
        /// and the facet shown from the second game's player record (file).</summary>
        public static int ColourNow(UWPlayerRecordUw2 file, int register)
        {
            int used = file != null
                ? file.GetNumbered(UWTrapRulesUw2.FirstQuestByte + UWTrapRulesUw2.GemsUsedQuestByte) : 0;
            int shown = file != null ? file.GetNumbered(UWTrapRulesUw2.GemFacetVariable) : 0;

            return UWBlackrockGemLook.Colour(register, used, shown, UWModelColourView.GameTime);
        }
    }
}
