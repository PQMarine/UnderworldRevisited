using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S RUNES on the classic screen (UW1's is UWHudRunes): the rune page with the runes in the bag, the
    /// shelf's three places and the active spells' three, drawn from the session (the shelf is UWSessionPlayer.RuneShelf).
    /// The page's place in the panel's slide is UWHudPanelUw2's, which click goes where UWPanelClicksUw2's.
    /// </summary>
    internal sealed class UWHudRunesUw2
    {
        internal UWHudRunesUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        /// <summary>The session's rune shelf; each change here shows on the screen.</summary>
        private UWRuneShelfModel Shelf => _screen.Scene.Session.PlayerState.RuneShelf;

        private RectTransform _runesPage;

        private Image[] _runeImages;

        private Image[] _shelfImages;

        private Image[] _spellImages;

        /// <summary>The rune page (PANELS.GR 1 and the 24 runes' places), the shelf's three places and the
        /// active spells' three on the frame; the page comes back for the panel's slide.</summary>
        internal RectTransform Build(RectTransform window)
        {
            _runesPage = UWHudKitUw2.CreateGroup(window, "RunesPage", -UWClassicLayoutUw2.Panel.Left, -UWClassicLayoutUw2.Panel.Top,
                UWUiFit.FrameWidthUnits, UWUiFit.FrameHeight);
            _runesPage.gameObject.SetActive(false);

            Sprite page = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.PANELS, UWClassicLayoutUw2.Runes.PanelPage, false));

            UWHudKitUw2.ImageIn(_runesPage, "RunesPicture", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, UWHudKitUw2.SpriteWidth(page), UWHudKitUw2.SpriteHeight(page), page);
            _runeImages = new Image[UWPlayerFile.RuneCount];

            for (int rune = 0; rune < _runeImages.Length; rune++)
            {
                Sprite runeSprite = _screen.Pictures.CachedPicture(UWTexture.TextureTypes.OBJECTS, UWClassicLayoutUw2.Runes.FirstRunestone + rune);

                _runeImages[rune] = UWHudKitUw2.ImageIn(_runesPage, "Rune" + rune, UWClassicLayoutUw2.Runes.Left + ((rune & 3) * UWClassicLayoutUw2.Runes.StepX),
                    UWHudKitUw2.Row(UWClassicLayoutUw2.Runes.TopY - ((rune >> 2) * UWClassicLayoutUw2.Runes.StepY)), UWHudKitUw2.SpriteWidth(runeSprite), UWHudKitUw2.SpriteHeight(runeSprite), runeSprite);
                _runeImages[rune].enabled = false;
            }

            _shelfImages = new Image[UWClassicLayoutUw2.Runes.ShelfX.Length];
            _spellImages = new Image[UWClassicLayoutUw2.Runes.SpellX.Length];

            for (int at = 0; at < _shelfImages.Length; at++)
                _shelfImages[at] = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "Shelf" + at, UWClassicLayoutUw2.Runes.ShelfX[at], UWHudKitUw2.Row(UWClassicLayoutUw2.Runes.ShelfY), 1f, 1f, null);

            // Through the palette shader, so the palette rotation moves them as the original's (the
            // daylight icon would stand still otherwise; UWIconPalette, as the first game's shelf).
            for (int at = 0; at < _spellImages.Length; at++)
            {
                _spellImages[at] = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "ActiveSpell" + at, UWClassicLayoutUw2.Runes.SpellX[at], UWHudKitUw2.Row(UWClassicLayoutUw2.Runes.SpellY), 1f, 1f, null);
                UWIconPalette.Apply(_spellImages[at]);

                // Their top lies above the hollow, in the view's band: they move with the hollow (UWClassicWide).
                UWClassicWide.PlacedAs(_spellImages[at].rectTransform, UWClassicLayoutUw2.SpellHollow.Left, UWClassicLayoutUw2.SpellHollow.Top);
            }

            return _runesPage;
        }

        /// <summary>mous_in_rune's left button: the rune onto the shelf - the first after a cast empties it, a fourth pushes
        /// the oldest off.</summary>
        internal void Add(int rune)
        {
            Shelf.Add(rune);
            Show();
        }

        /// <summary>clear_shelf: the shelf empty, in the record and on the screen.</summary>
        internal void Clear()
        {
            Shelf.Clear();
            Show();
        }

        /// <summary>The help's spell list lays a spell's runes into the hollow, replacing what lay there; a laid spell counts as
        /// a whole one (UWRuneShelfModel.Put).</summary>
        internal void Put(IReadOnlyList<int> runes)
        {
            Shelf.Put(runes);
            Show();
        }

        /// <summary>The runes in the bag, the shelf and the active spells (RedispRune, set_runes,
        /// active_spells).</summary>
        internal void Show()
        {
            UWPlayerRecordUw2 player = _screen.Record;

            for (int rune = 0; rune < _runeImages.Length; rune++)
                _runeImages[rune].enabled = player != null && player.HasRune(rune) && _runeImages[rune].sprite != null;

            for (int at = 0; at < _shelfImages.Length; at++)
            {
                int rune = player != null ? Shelf.RuneInSlot(at) : UWPlayerFile.NoRune;

                UWHudKitUw2.Place(_shelfImages[at], rune < UWPlayerFile.RuneCount
                    ? _screen.Pictures.CachedPicture(UWTexture.TextureTypes.OBJECTS, UWClassicLayoutUw2.Runes.FirstRunestone + rune) : null,
                    UWClassicLayoutUw2.Runes.ShelfX[at], UWHudKitUw2.Row(UWClassicLayoutUw2.Runes.ShelfY));
            }

            // parse_aspells: the class's first picture plus the subclass, for as many as are active.
            for (int at = 0; at < _spellImages.Length; at++)
            {
                int picture = UWPlayerRecordUw2.NoSpellPicture;

                if (player != null && at < player.ActiveSpellCount)
                    picture = player.ActiveSpellPicture(at);

                UWHudKitUw2.Place(_spellImages[at], picture < UWPlayerRecordUw2.NoSpellPicture ? SpellIcon(picture) : null,
                    UWClassicLayoutUw2.Runes.SpellX[at], UWHudKitUw2.Row(UWClassicLayoutUw2.Runes.SpellY));
            }
        }

        /// <summary>The active spells' pictures for the palette shader (SPELLS.GR, index 0 clear), made once each.</summary>
        private readonly Dictionary<int, Sprite> _spellIcons = new Dictionary<int, Sprite>();

        private Sprite SpellIcon(int index)
        {
            if (!_spellIcons.TryGetValue(index, out Sprite sprite))
            {
                UWTexture picture = _screen.Data.GameData.Textures != null ? _screen.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.SPELLS, index) : null;

                sprite = picture != null && picture.Width > 0 && picture.Height > 0
                    ? UWHudKitUw2.WholeSprite(_screen.Pictures.Own(UWTextureFactory.Upload(UWUploadPixels.IconIndicesZeroClear(picture), picture.Width, picture.Height,
                        FilterMode.Point, TextureWrapMode.Clamp, "UW2 spell icon " + index, true)))
                    : null;
                _spellIcons[index] = sprite;
            }

            return sprite;
        }

        /// <summary>
        /// A click on the rune page (mous_in_rune): the bottom strip clears the shelf; on a rune the bag holds the left button
        /// puts it on the shelf (a fourth pushes the oldest off), the right looks at it. The page's cells and strip are
        /// UWRuneTabletGeometry.Uw2's, as the modern rune panel's, including the region's top edge (input_addmouse's 0xBE, uw2
        /// INVPANEL.C:138): x 312-315 in the screen's top nine rows do not take rune 0.
        /// </summary>
        internal void Click(int x, int y, bool right)
        {
            // Another input mode holds the game: nothing, not even the clear strip (mous_in_rune, uw2 RUNES.C:99).
            if (_screen.Record == null || _screen.Scene.Controller.IsPartway)
                return;

            // The point on the page: x from its left, rows from its top (the click's y counts up from the screen's bottom).
            UWRuneTabletGeometry tablet = UWRuneTabletGeometry.Uw2;
            int pageX = x - UWClassicLayoutUw2.Panel.Left;
            int pageRow = (UWClassicLayout.Screen.Height - 1 - y) - UWClassicLayoutUw2.Panel.Top;

            if (pageX >= tablet.HitLeft && pageX <= tablet.HitRight && tablet.IsClearStrip(pageRow))
            {
                Clear();

                return;
            }

            int rune = tablet.RuneCellAt(pageX, pageRow, cell => _screen.Record.HasRune(cell));

            if (rune < 0)
                return;

            if (right)
                LookAt(rune);
            else
                Add(rune);
        }

        /// <summary>mous_in_rune's right button: the runestone's look.</summary>
        internal void LookAt(int rune)
        {
            _screen.Scene.Scroll.AddMessage(_screen.Scene.Session.ItemDescriptions.DescribeRune(rune));
        }

        /// <summary>try_clear: the icon's spell, from the right. Not while a thing is on the pointer, a target or a missile
        /// spell or a thing used on another waits (GameInputMode 1 to 3, uw2 RUNES.C:142; a launcher's aim, 4, and the roaming
        /// view's 8 let it).
        /// NOT DURING A CONVERSATION: start_gameinp registers the icons with the mask 1, the 3D view alone (uw2
        /// ui/GAMESCR.C:141), and a conversation's input mode is 4 - as the first game's panel rests.</summary>
        internal void ClickActiveSpell(int index, bool right)
        {
            UWPlayerPolicyUw2 player = _screen.Scene.Session.PlayerState.PolicyUw2;

            if (player == null || player.Vitals == null || index < 0 || index >= player.Vitals.Spells.ActiveSpells.Count || _screen.Scene.Controller.HoldsInputMode
                || _screen.Scene.Screens.IsConversationOpen)
                return;

            if (right)
            {
                _screen.Scene.Scroll.AddMessage(_screen.Scene.Session.StatusReport.ActiveSpellLine(index));

                return;
            }

            player.Vitals.Spells.CancelActiveSpell(index);
            Show();
        }

    }
}
