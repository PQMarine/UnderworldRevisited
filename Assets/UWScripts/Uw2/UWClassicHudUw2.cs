using UnderworldRevisited.Shared;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC HUD IN PARTS (UW1's UWClassicHud): one class per section of
    /// the original's screen, each made here on first use and handed the screen (UWGameScreenUw2), whose data, frame and
    /// picture helpers it reads as UW1's parts read UWGameUI. THE ORDER IS LOAD-BEARING: the parts are built in the
    /// order of the drawing (Build) and updated in the order of the screen's late frame (UWGameScreenUw2.RunLateLoop).
    /// </summary>
    internal sealed class UWClassicHudUw2
    {
        internal UWClassicHudUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWHudMessageLogUw2 _messageLog;

        /// <summary>The scroll.</summary>
        internal UWHudMessageLogUw2 MessageLog => _messageLog ?? (_messageLog = new UWHudMessageLogUw2(_screen));

        /// <summary>Every part onto the frame in the original's drawing order.</summary>
        internal void Build()
        {
            Weapon.Build();
            Flasks.Build();
            Panel.Build();
            MessageLog.Build();
            Compass.Build();
            Weapon.BuildGem();
            Eyes.Build(_screen.ClassicScreen.Frame);
            Commands.Build();
            Options.Build();
        }

        private UWHudWeaponUw2 _weapon;

        /// <summary>The weapon over the view and the power gem.</summary>
        internal UWHudWeaponUw2 Weapon => _weapon ?? (_weapon = new UWHudWeaponUw2(_screen));

        private UWHudEyes _eyes;

        /// <summary>The gargoyle's eyes.</summary>
        internal UWHudEyes Eyes => _eyes ?? (_eyes = new UWHudEyes(_screen.Scene));

        private UWHudCompassUw2 _compass;

        /// <summary>The compass.</summary>
        internal UWHudCompassUw2 Compass => _compass ?? (_compass = new UWHudCompassUw2(_screen));

        private UWHudCommandsUw2 _commands;

        /// <summary>The command bar.</summary>
        internal UWHudCommandsUw2 Commands => _commands ?? (_commands = new UWHudCommandsUw2(_screen));

        private UWHudFlasksUw2 _flasks;

        /// <summary>The flasks.</summary>
        internal UWHudFlasksUw2 Flasks => _flasks ?? (_flasks = new UWHudFlasksUw2(_screen));

        private UWHudPanelUw2 _panel;

        /// <summary>The right panel: its pages and their slide.</summary>
        internal UWHudPanelUw2 Panel => _panel ?? (_panel = new UWHudPanelUw2(_screen));

        private UWHudInventoryUw2 _inventory;

        /// <summary>The inventory page.</summary>
        internal UWHudInventoryUw2 Inventory => _inventory ?? (_inventory = new UWHudInventoryUw2(_screen));

        private UWHudStatisticsUw2 _statistics;

        /// <summary>The statistics page.</summary>
        internal UWHudStatisticsUw2 Statistics => _statistics ?? (_statistics = new UWHudStatisticsUw2(_screen));

        private UWHudRunesUw2 _runes;

        /// <summary>The runes, the shelf and the active spells.</summary>
        internal UWHudRunesUw2 Runes => _runes ?? (_runes = new UWHudRunesUw2(_screen));

        private UWHudOptionsUw2 _options;

        /// <summary>The options panel's drawing.</summary>
        internal UWHudOptionsUw2 Options => _options ?? (_options = new UWHudOptionsUw2(_screen));

        private bool _inventoryDirty;

        /// <summary>The inventory changed: its page is drawn anew with the next frame.</summary>
        internal void MarkInventory()
        {
            _inventoryDirty = true;
        }

        /// <summary>The character of the session's save onto the screen when it changes (a session loaded, saved).</summary>
        internal void FollowCharacter()
        {
            // The session controller follows the record; the screen draws what it holds.
            if (!_screen.Scene.Controller.FollowRecord())
            {
                if (_inventoryDirty)
                    ShowInventory();

                Flasks.Follow();

                return;
            }

            UWPlayerRecordUw2 player = _screen.Record;

            Runes.Show();

            Flasks.Show();

            Inventory.ShowCharacter(player);

            ShowInventory();
            Statistics.Update();
        }

        /// <summary>The page drawn anew from the model (UWHudInventoryUw2.Show); the session's word that it changed is
        /// answered.</summary>
        private void ShowInventory()
        {
            _inventoryDirty = false;
            Inventory.Show();
        }
    }
}
