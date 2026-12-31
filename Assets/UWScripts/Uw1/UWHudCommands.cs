using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the five command icons of the left bar": talk, get, look, fight and use,
    /// LFTI.GR pictures 2 to 11 - the even one idle, the odd one lit. The options button above
    /// them (pictures 0 and 1) stays with UWHudOptions, it opens a panel of its own.
    ///
    /// An icon only sets the session's command mode (UWSessionController.Choose), and the mode changes what the
    /// right-button gesture over its kind of target calls - for talk the release over a creature is TalkTo, without the look
    /// on the press (as on the original); the left button keeps walking and the cursor stays. The rules of the mode itself (the lit icon is switched off by a second
    /// click, fight is the weapon, the weapon goes away when another icon replaces it) are
    /// documented on UWCommandMode and live in UWSessionCommand.
    ///
    /// POSITIONS AND SIZES: from the reference scene (Underworld.tscn, stored at four times the
    /// size), divided by four - talk 32 by 19 at 7/27, get 32 by 16 at 6/47, look 27 by 14 at
    /// 6/65, fight 31 by 19 at 8/80, use 30 by 19 at 8/99; the options button sits at 8/10, the
    /// same measure. NO ICON IS LIT when no mode is chosen: use is a mode of its own (in the
    /// original look, get and use turn the pointer into the red X), not the
    /// default - the reference lights it by default, which is its guess, not the game's.
    ///
    /// The icons are locked while a conversation is open, like the options button.
    /// </summary>
    public sealed class UWHudCommands
    {
        private UWInput Input => _ui.Scene.Input;

        private readonly UWGameUI _ui;

        internal UWHudCommands(UWGameUI ui)
        {
            _ui = ui;
        }

        private struct Entry
        {
            public UWCommandMode Mode;
            public int IdleArt;
            public float Left;
            public float Top;
        }

        private static readonly Entry[] s_entries =
        {
            new Entry { Mode = UWCommandMode.Talk, IdleArt = 2, Left = 7f, Top = 27f },
            new Entry { Mode = UWCommandMode.Get, IdleArt = 4, Left = 6f, Top = 47f },
            new Entry { Mode = UWCommandMode.Look, IdleArt = 6, Left = 6f, Top = 65f },
            new Entry { Mode = UWCommandMode.Fight, IdleArt = 8, Left = 8f, Top = 80f },
            new Entry { Mode = UWCommandMode.Use, IdleArt = 10, Left = 8f, Top = 99f },
        };

        private Image[] _images;

        internal void Build()
        {
            if (_ui._gameFrame == null)
                return;

            _images = new Image[s_entries.Length];

            for (int at = 0; at < s_entries.Length; at++)
            {
                _images[at] = UWUiKit.CreateFrameImage(_ui._gameFrame, "Command " + s_entries[at].Mode,
                    s_entries[at].Left, -s_entries[at].Top, 1f, 1f, Color.white);

                _ui.Options.SetUiSprite(_images[at], UWTexture.TextureTypes.LFTI, s_entries[at].IdleArt);
            }
        }

        /// <summary>The options panel covers the icon column while it is open (UWHudOptions).</summary>
        internal void SetVisible(bool visible)
        {
            if (_images == null)
                return;

            foreach (Image image in _images)
                image.enabled = visible;
        }

        /// <summary>Lights the icon of the current mode and takes a click on an icon, with either
        /// button (deal_with_icons asks none). True
        /// when the click was used up here.</summary>
        internal bool Update()
        {
            if (_images == null)
                return false;

            for (int at = 0; at < s_entries.Length; at++)
            {
                _ui.Options.SetUiSprite(_images[at], UWTexture.TextureTypes.LFTI,
                    s_entries[at].IdleArt + (IsLit(s_entries[at].Mode) ? 1 : 0));
            }

            if (_ui.Scene.Screens.IsConversationOpen || !(Input.Mouse.LeftPressed || Input.Mouse.RightPressed))
                return false;

            if (!Input.Pointer.HasMouse)
                return false;

            // THE ORIGINAL'S AREA, not the pictures: the whole column is one area and
            // the icon follows from the height inside it (UWClickRules.CommandIconAt) - the pictures
            // are of different sizes and left gaps and overlaps of two or three rows. The options
            // button, the sixth step, keeps its own handling in UWHudOptions.
            Vector2 position = Input.Pointer.Position;

            if (!_ui.ClassicScreen.IsPointerInOriginalArea(position, UWClickRules.CommandIcons, out int _, out int y))
                return false;

            UWCommandMode mode = UWClickRules.CommandIconAt(y);

            if (mode == UWCommandMode.None || mode == UWCommandMode.Options)
                return false;

            // PARTWAY THROUGH AN ACTION the column takes the click and does nothing (uw1 INTERACT.C:773 deal_with_icons:
            // GameInputMode != 0 returns), the roaming view included.
            _ui.Scene.Controller.Choose(mode);

            return true;
        }

        /// <summary>Fight follows the drawn weapon, however it was drawn; the others light while
        /// they are the mode.</summary>
        private bool IsLit(UWCommandMode mode)
        {
            return _ui.Scene.Controller.Command == mode;
        }
    }
}
