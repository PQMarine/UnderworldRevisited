using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHAT A GAME BRINGS OF ITS OWN BEHIND THE MODERN WINDOWS (UWModernSession): the data and the pictures of its screen, its
    /// map, compass and eyes, and the few steps its pointer and its action bar take differently (UWModernGameUw1,
    /// UWModernGameUw2).
    /// </summary>
    public interface IUWModernGame
    {
        /// <summary>The game's data, null before its screen is built.</summary>
        DataImport Data { get; }

        IUWModernArt Art { get; }

        // ------------------------------------------------- The screen (IUWModernWorld, IUWModernCharacter)

        bool IsMapOpen { get; }

        bool CarriesMap { get; }

        bool OpenMap();

        IUWMinimapPictures Automap { get; }

        /// <summary>The classic compass's goal, 0 (north) to 15 clockwise: the view's step, standing still in the Ethereal
        /// Void.</summary>
        int CompassStep { get; }

        UWModernFoeEyes FoeEyes { get; }

        /// <summary>print_info, as a click on the classic compass.</summary>
        void ReportStatus();

        // ------------------------------------------------- The carried things (IUWModernInventory)

        /// <summary>A carried thing used from the action bar: one whose target stands in the world acts on the crosshair's at
        /// once - there is no pointer to choose one with -, one for a carried thing opens the bags for its click.</summary>
        void UseFromActionBar(UWObject item);

        bool TryConsumePointerItem();

        bool DropOrThrowPointerItem(Vector2 screenPoint);

        bool AskTradeCount(UWObject item, System.Action<int> taken);

        void ShowPointerForBags(bool show);
    }
}
