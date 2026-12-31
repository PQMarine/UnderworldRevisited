using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>The first game's own part behind the modern windows (IUWModernGame), over UWGameUI and its classic HUD.</summary>
    public sealed class UWModernGameUw1 : IUWModernGame
    {
        private readonly UWGameUI _ui;

        public UWModernGameUw1(UWGameUI ui, UWCharacter character)
        {
            _ui = ui;
            Art = new UWModernArtUw1(ui, character);
        }

        private UWSceneObjects Scene => _ui.Scene;

        public DataImport Data => _ui._uwData;

        public IUWModernArt Art { get; }

        public bool IsMapOpen => _ui.Map.IsMapVisible;

        public bool CarriesMap => _ui.IsCarryingMap;

        public bool OpenMap()
        {
            return _ui.OpenBigMap();
        }

        public IUWMinimapPictures Automap => _ui.AutomapPictures;

        public int CompassStep => _ui.Compass.CurrentStep;

        public UWModernFoeEyes FoeEyes => _ui.Classic.Eyes.ForHeadingStrip();

        public void ReportStatus()
        {
            _ui.Compass.ReportStatus();
        }

        /// <summary>No tool for a carried thing reaches this today: the one of this game is the oil flask, which the bar takes in
        /// neither game (UWModernActionBar.CanBind).</summary>
        public void UseFromActionBar(UWObject item)
        {
            UWGameSession session = Scene.Session;
            UWPlayerUseOn useOn = UWPlayerUseOn.Of(session);

            if (session.ItemTargetRules.Classify(item, Data) == UWItemTargetRules.TargetKind.World)
                useOn.Begin(item, UWPlayerUseOn.FromEnum.Crosshair);
            else
                useOn.UseCarried(item, UWPlayerUseOn.FromEnum.World, true);
        }

        /// <summary>As on the classic page (UWItemDrag.TryConsumeCursorItemOnHead).</summary>
        public bool TryConsumePointerItem()
        {
            return Scene.ItemDrag != null && Scene.ItemDrag.TryConsumeCursorItemOnHead();
        }

        /// <summary>The classic view's drop or throw at the pointer's place in the full-screen view (UWPlayerThrow's mapping,
        /// the session's hand).</summary>
        public bool DropOrThrowPointerItem(Vector2 screenPoint)
        {
            UWPlayerThrow.GetPointerInFullScreenView(screenPoint, out int x, out int y);

            UWDropOutcome outcome = Scene.Session.Hand.DropOrThrow(x, y);

            return outcome == UWDropOutcome.Dropped || outcome == UWDropOutcome.Thrown;
        }

        public bool AskTradeCount(UWObject item, System.Action<int> taken)
        {
            return Scene.ItemDrag != null && Scene.ItemDrag.AskTradeCount(item, taken);
        }

        public void ShowPointerForBags(bool show)
        {
            Scene.Modern.Pointer.ShowForBags(show);
        }
    }
}
