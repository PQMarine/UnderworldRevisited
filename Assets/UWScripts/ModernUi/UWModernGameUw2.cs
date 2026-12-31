using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>The second game's own part behind the modern windows (IUWModernGame), over its screen
    /// (UWGameScreenUw2).</summary>
    public sealed class UWModernGameUw2 : IUWModernGame
    {
        private readonly UWGameScreenUw2 _screen;

        public UWModernGameUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
            Art = new UWModernArtUw2(screen);
            Automap = new UWAutomapPicturesUw2(screen);
        }

        private UWSceneObjects Scene => _screen.Scene;

        public DataImport Data => _screen.Data;

        public IUWModernArt Art { get; }

        /// <summary>The big map, or the classic screen over the view (the options panel in the modern scheme): the modern HUD is
        /// not shown under either.</summary>
        public bool IsMapOpen => Scene.Uw2.IsMapOpen || _screen.IsClassicShown;

        /// <summary>The map carried and the automap on (UWAutomapStateUw2): with it off the character does not know where they
        /// are.</summary>
        public bool CarriesMap => _screen.CarriesMap;

        /// <summary>The big map, as the carried map's use opens it.</summary>
        public bool OpenMap()
        {
            return _screen.OpenBigMap();
        }

        public IUWMinimapPictures Automap { get; }

        public int CompassStep => Mathf.Max(0, _screen.Hud.Compass.FollowHeading());

        public UWModernFoeEyes FoeEyes => _screen.Hud.Eyes.ForHeadingStrip();

        public void ReportStatus()
        {
            _screen.Hud.Compass.SayStatus();
        }

        /// <summary>The key gems are the tool for a carried thing: the bags open for their click.</summary>
        public void UseFromActionBar(UWObject item)
        {
            UWPlayerUseOn.Of(Scene.Session).UseCarried(item,
                UWToolUseUw2.TargetsWorld(item) ? UWPlayerUseOn.FromEnum.Crosshair : UWPlayerUseOn.FromEnum.World, true);
        }

        /// <summary>The pointer's thing dropped on the head (ItemFitsSlot): eaten if it can be.</summary>
        public bool TryConsumePointerItem()
        {
            return _screen.InventoryClicks.EatFromPointer();
        }

        /// <summary>The pointer's thing leaves for the world, dropped in front or thrown by where the pointer is (ReturnObject),
        /// not in a conversation.</summary>
        public bool DropOrThrowPointerItem(Vector2 screenPoint)
        {
            return !Scene.Screens.IsConversationOpen && _screen.InventoryClicks.TryDropHeld(screenPoint) && _screen.Inventory.CursorItem == null;
        }

        public bool AskTradeCount(UWObject item, System.Action<int> taken)
        {
            return _screen.CountAsk.Ask(item, taken);
        }

        /// <summary>The screen's own pointer shows nothing while the bag windows draw the thing - kept for the frame the hand
        /// empties, before the screen has set its pointer anew.</summary>
        public void ShowPointerForBags(bool show)
        {
            Scene.Modern.Pointer.ShowForBags(show);
            _screen.Pointer.SetThingAlone(!show);
        }
    }
}
