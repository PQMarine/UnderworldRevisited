#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CLICK AREAS ON ITS CLASSIC SCREEN: UWClickRules keeps
    /// the rules of a click; these read the screen's layout, UWClassicLayoutUw2, and belong to the UI models.
    /// </summary>
    public static class UWClickAreasUw2
    {
        /// <summary>
        /// THE SECOND GAME'S COMMAND BAR (get_iconreg_button, uw2 ui/ICONS.C:96-98; UW2 plan stage U7 step 2): which icon
        /// a click at a frame column and a row from the top means - the column by 26, the row by 15 from the bar's top
        /// (0 fight, 1 use, 2 get above, 3 talk, 4 look, 5 options below); -1 outside the bar's area. The classic screen
        /// (UWGameScreenUw2) and Classic Wide ask it.
        /// </summary>
        public static int CommandIconAtUw2(float column, float rowFromTop)
        {
            if (column < UWClassicLayoutUw2.Commands.AreaLeft || column > UWClassicLayoutUw2.Commands.AreaRight
                || rowFromTop < UWClassicLayoutUw2.Commands.AreaTop)
                return -1;

            int iconColumn = (int)(column - UWClassicLayoutUw2.Commands.AreaLeft) / UWClassicLayoutUw2.Commands.IconWidth;
            int row = (int)(rowFromTop - UWClassicLayoutUw2.Commands.AreaTop) / UWClassicLayoutUw2.Commands.IconHeight;
            int icon = (System.Math.Min(row, 1) * 3) + iconColumn;

            return iconColumn >= 0 && iconColumn < 3 && icon >= 0 && icon <= CommandIconsUw2 - 1 ? icon : -1;
        }

        /// <summary>The second game's right panel is one area with one handler (uw2 inv/INVPANEL.C:138 input_addmouse(0xF0, 0x51,
        /// 0x13B, 0xBE), mous_in_panel), a row more at either end than the first game's.</summary>
        public static readonly UWClickRules.Area InventoryPageUw2 = new UWClickRules.Area(0xF0, 0x51, 0x13B, 0xBE);

        /// <summary>The second game's command icons, fight first.</summary>
        public const int CommandIconsUw2 = 6;

        public const int FightIconUw2 = 0;

        /// <summary>
        /// THE SECOND GAME'S FLASK AREA (flask_info, uw2 ui/GAMESCR.C:105-121; UW2 plan stage U7 step 2): whether a click
        /// at a column and a row from the bottom lies in it (UWClassicLayoutUw2.FlaskClicks).
        /// </summary>
        public static bool IsInFlasksUw2(int column, int rowFromBottom)
        {
            return column >= UWClassicLayoutUw2.FlaskClicks.Left && column <= UWClassicLayoutUw2.FlaskClicks.Right
                && rowFromBottom >= UWClassicLayoutUw2.FlaskClicks.BottomY && rowFromBottom <= UWClassicLayoutUw2.FlaskClicks.TopY;
        }

        /// <summary>What a click in the second game's flask area means, relative to its corner (its left column, its
        /// bottom row): between the chain's columns the chain above its tenth row and nothing below; elsewhere up to the
        /// thirtieth row the vitality left of ManaFrom and the mana right of it, and nothing above.</summary>
        public static UWClickRules.FlaskPart FlaskAtUw2(int relativeX, int relativeY)
        {
            if (relativeX > UWClassicLayoutUw2.FlaskClicks.ChainFrom && relativeX < UWClassicLayoutUw2.FlaskClicks.ChainTo)
                return relativeY > UWClassicLayoutUw2.FlaskClicks.ChainAbove ? UWClickRules.FlaskPart.Chain : UWClickRules.FlaskPart.None;

            if (relativeY > UWClassicLayoutUw2.FlaskClicks.InfoUpTo)
                return UWClickRules.FlaskPart.None;

            return relativeX < UWClassicLayoutUw2.FlaskClicks.ManaFrom ? UWClickRules.FlaskPart.Vitality : UWClickRules.FlaskPart.Mana;
        }
    }
}
