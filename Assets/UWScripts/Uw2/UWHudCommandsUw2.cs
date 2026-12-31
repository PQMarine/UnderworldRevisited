using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S COMMAND BAR on the classic screen (UW1's counterpart is UWHudCommands): the bar plain (OPTB.GR 0)
    /// or open for the options (OPTBTNS.GR), the chosen command's icon of the lit bar (OPTB.GR 1) over it, and
    /// the choice by the clicks on its icons.
    /// </summary>
    internal sealed class UWHudCommandsUw2
    {
        private UWInput Input => _screen.Scene.Input;

        internal UWHudCommandsUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        /// <summary>The bar's icons in their order (button_to_mode: icon 0 fight, 1 use, 2 get, 3 talk, 4 look; 5 the options, no
        /// command).</summary>
        internal static readonly UWCommandMode[] Icons =
        {
            UWCommandMode.Fight, UWCommandMode.Use, UWCommandMode.Get, UWCommandMode.Talk, UWCommandMode.Look, UWCommandMode.Options
        };

        private Image _iconLit;

        private Sprite[] _litIcons;

        private UWCommandMode _shownCommand = UWCommandMode.None;

        private Image _commandBar;

        private Sprite _barPlain;

        private Sprite _barOpen;

        /// <summary>The bar plain (OPTB.GR 0) and one icon's rectangle of the lit bar (OPTB.GR 1) over it
        /// for the chosen command.</summary>
        internal void Build()
        {
            Sprite plain = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.OPTB, 0, false));

            _commandBar = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "CommandBar", UWClassicLayoutUw2.Commands.Left, UWClassicLayoutUw2.Commands.Top, UWHudKitUw2.SpriteWidth(plain), UWHudKitUw2.SpriteHeight(plain), plain);
            _barPlain = plain;
            _barOpen = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.OPTBTNS, UWClassicLayoutUw2.Options.OpenBarPicture, false));

            Texture2D lit = _screen.Pictures.Picture(UWTexture.TextureTypes.OPTB, 1, false);

            _litIcons = new Sprite[Icons.Length];

            for (int icon = 0; lit != null && icon < _litIcons.Length; icon++)
            {
                RectInt rect = IconRect(icon, lit.width, lit.height);

                _litIcons[icon] = rect.width > 0 && rect.height > 0 ? UWHudKitUw2.PartSprite(lit, rect.x, rect.y, rect.width, rect.height) : null;
            }

            _iconLit = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "CommandLit", 0f, 0f, 1f, 1f, null);
            _iconLit.enabled = false;
        }

        /// <summary>An icon's rectangle in the bar's picture (top down): 26 x 15, the last column and row
        /// one pixel short where the 77 x 29 picture ends (new_IconSelect's urectangle).</summary>
        private static RectInt IconRect(int icon, int width, int height)
        {
            int x = (icon % 3) * UWClassicLayoutUw2.Commands.IconWidth;
            int y = (icon / 3) * UWClassicLayoutUw2.Commands.IconHeight;

            return new RectInt(x, y, Mathf.Min(UWClassicLayoutUw2.Commands.IconWidth, width - x),
                Mathf.Min(UWClassicLayoutUw2.Commands.IconHeight, height - y));
        }

        /// <summary>new_IconSelect: the chosen command's icon lit over the bar, once it changed; not while the options panel
        /// is open (its bar is the open one).</summary>
        internal void Update()
        {
            UWCommandMode command = _screen.Scene.Controller.Command;

            if (_screen.Hud.Options.IsOpen || _shownCommand == command || _iconLit == null || _litIcons == null)
                return;

            _shownCommand = command;

            int icon = System.Array.IndexOf(Icons, command);

            if (icon < 0 || icon >= _litIcons.Length || _litIcons[icon] == null)
            {
                _iconLit.enabled = false;

                return;
            }

            UWHudKitUw2.Place(_iconLit, _litIcons[icon], UWClassicLayoutUw2.Commands.Left + ((icon % 3) * UWClassicLayoutUw2.Commands.IconWidth),
                UWClassicLayoutUw2.Commands.Top + ((icon / 3) * UWClassicLayoutUw2.Commands.IconHeight));
        }

        /// <summary>The options panel opens: the open bar, no icon lit.</summary>
        internal void ShowOptionsOpen()
        {
            if (_commandBar != null && _barOpen != null)
                _commandBar.sprite = _barOpen;

            if (_iconLit != null)
                _iconLit.enabled = false;
        }

        /// <summary>The options panel closes: the bar plain again, the chosen command lit on the next Update.</summary>
        internal void ShowOptionsClosed()
        {
            if (_commandBar != null)
                _commandBar.sprite = _barPlain;

            // Update lights the chosen command again.
            _shownCommand = UWCommandMode.None;
        }

        /// <summary>
        /// A click on the bar chooses (deal_with_icons): the same command again takes it back to none, the options icon opens the
        /// options' game page. The keys are the hotkeys' (UWGameKeys), with the first game's by meaning; UW2.EXE's own (F1 use, F2
        /// fight, F3 talk, F4 look, F5 get, F6 options; game/PLAYER.C:241-246) come with the second game's key defaults.
        /// </summary>
        internal void ReadClicks()
        {
            // Either button (deal_with_icons asks none).
            if (!Input.Pointer.HasMouse || !(Input.Mouse.LeftPressed || Input.Mouse.RightPressed))
                return;

            if (!_screen.ClassicScreen.TryGetOriginalPoint(Input.Pointer.Position, out float column, out float row))
                return;

            // get_iconreg_button (UWClickAreasUw2.CommandIconAtUw2, the rule Classic Wide asks too).
            int icon = UWClickAreasUw2.CommandIconAtUw2(column, row);

            if (icon >= 0 && icon < Icons.Length)
                Choose(Icons[icon]);
        }

        private void Choose(UWCommandMode command)
        {
            // PARTWAY THROUGH AN ACTION no icon answers (deal_with_icons returns while GameInputMode is set, INTERACT.C:647) -
            // in the original, with a blackrock gem on the pointer every icon stays still, the options icon too.
            if (_screen.Scene.Controller.IsPartway)
                return;

            // The options icon opens the panel's game page.
            if (command == UWCommandMode.Options)
            {
                _screen.Hud.Options.Open();

                return;
            }

            // The session's rule (paralysed, asleep in the Void or swimming: no fight, no command lit).
            _screen.Scene.Controller.Choose(command);
        }
    }
}
