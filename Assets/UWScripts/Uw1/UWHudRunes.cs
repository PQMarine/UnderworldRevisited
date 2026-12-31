using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the rune shelf, the spell entry points, the active spell icons and the flask clicks".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudRunes
    {
        private UWInput Input => _ui.Scene.Input;

        private readonly UWGameUI _ui;

        internal UWHudRunes(UWGameUI ui)
        {
            _ui = ui;
        }

        // ------------------------------------------------- Selected runes

        /// <summary>
        /// The hollow between compass and life flask, in which the selected runes lie.
        ///
        /// Measured on the main screen: the recessed area reaches
        /// from X 174 to 219 and from Y 136 to 153. Three rune tiles of 14 pixels each fit
        /// exactly with a spacing of 15 - the last one ends on the right edge.
        /// </summary>
        private const float SelectedRuneLeft = UWClassicLayout.RuneHollow.RuneLeft;

        private const float SelectedRuneTop = UWClassicLayout.RuneHollow.RuneTop;

        private const float SelectedRunePitch = UWClassicLayout.RuneHollow.RunePitch;

        /// <summary>
        /// THE SELECTION: the runes in the hollow, how a click adds, puts,
        /// clears and loads them and the flag of the last cast live in the engine-free
        /// UWRuneShelfModel; this class draws them. THE MODEL IS THE SESSION PLAYER'S (UWSessionPlayer.RuneShelf).
        /// </summary>
        private UWRuneShelfModel CurrentShelf => _ui.Scene.Session.PlayerState.RuneShelf;

        private RawImage[] _selectedRuneImages;

        internal UWRuneShelfModel Shelf
        {
            get { return CurrentShelf; }
        }

        /// <summary>The runes in the bag, the hollow and the active spells drawn anew from the record and the session's shelf, as
        /// the second game's UWHudRunesUw2.Show (UWCastPortUw1.ShowRunes).</summary>
        internal void Show()
        {
            RefreshSelectedRunes();
            _ui.Panel.RefreshRunes();
            RebuildSpellIcons();
        }

        /// <summary>Puts the given runes into the casting hollow, replacing what lay there - for the
        /// help window's spell list (a click equips a spell). The caller makes
        /// sure the runes are in the bag.</summary>
        internal void PutOnShelf(System.Collections.Generic.IReadOnlyList<int> runes)
        {
            CurrentShelf.Put(runes);

            RefreshSelectedRunes();
        }

        /// <summary>A rune into the hollow, appended on the right - from the fourth on the left one
        /// drops out, and the first rune after a cast starts a new shelf (UWRuneShelfModel.Add).</summary>
        private void AddRune(int rune)
        {
            CurrentShelf.Add(rune);

            RefreshSelectedRunes();
        }

        /// <summary>Clicks on the rune shelf: left selects a rune, right looks at it, and
        /// the strip at the bottom clears the selection.</summary>
        internal void UpdateRuneClicks()
        {
            if (!_ui.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Runes) || _ui.Panel._runeRoot == null)
                return;

            if (!Input.Pointer.HasMouse)
                return;

            bool left = Input.Mouse.LeftPressed;
            bool right = Input.Mouse.RightPressed;

            if (!left && !right)
                return;

            // mous_in_rune does nothing at all in another input mode (RUNES.C:122) - no clearing, no look, no rune.
            if (_ui.Scene.Controller.IsPartway)
                return;

            Vector2 position = Input.Pointer.Position;

            // The clear strip first: it lies below the compartments and does not overlap
            // with them. Either button clears.
            if (IsInRuneClearArea(position))
            {
                CurrentShelf.Clear();
                RefreshSelectedRunes();

                return;
            }

            int rune = GetRuneUnderMouse(position);

            if (rune < 0)
                return;

            if (right)
            {
                _ui.Scene.Scroll.AddMessage(_ui.Scene.Session.ItemDescriptions.DescribeRune(rune));

                return;
            }

            // Appended on the right; from the fourth on the left one drops out.
            AddRune(rune);
        }

        /// <summary>Which rune lies under the pointer? The original's gapless cells
        /// (UWRuneTabletGeometry.RuneCellAt), only for a rune whose picture is
        /// shown.</summary>
        private int GetRuneUnderMouse(Vector2 screenPos)
        {
            RawImage[] images = _ui.Panel._runeSlotImages;

            if (images == null || !ToShelf(screenPos, out Vector2 local))
                return -1;

            return UWRuneTabletGeometry.Uw1.RuneCellAt(local.x, -local.y,
                rune => rune < images.Length && images[rune] != null && images[rune].enabled);
        }

        /// <summary>Is the pointer on the clear strip? Computed in panel coordinates,
        /// because the strip has no hit area of its own.</summary>
        private bool IsInRuneClearArea(Vector2 screenPos)
        {
            if (!ToShelf(screenPos, out Vector2 local))
                return false;

            // _runeRoot has its pivot at top left, Y runs negative downwards.
            return local.x >= 0f && local.x <= UWHudPanel.PanelWidth
                && UWRuneTabletGeometry.Uw1.IsClearStrip(-local.y);
        }

        /// <summary>A screen point in the rune page's own coordinates (_runeRoot, pivot at the top
        /// left, Y negative downwards), wherever the frame and the panel lie.</summary>
        private bool ToShelf(Vector2 screenPos, out Vector2 local)
        {
            local = Vector2.zero;

            return _ui.Panel._runeRoot != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _ui.Panel._runeRoot, screenPos, null, out local);
        }

        /// <summary>Draws the selected runes into the hollow. The pictures hang on the game frame,
        /// NOT on the rotation node - the hollow belongs to the main screen and does not rotate along.</summary>
        internal void RefreshSelectedRunes()
        {
            if (_ui._gameFrame == null || _ui._uwData == null)
                return;

            if (_selectedRuneImages == null)
                _selectedRuneImages = new RawImage[UWRuneShelfModel.Capacity];

            for (int slot = 0; slot < _selectedRuneImages.Length; slot++)
            {
                if (_selectedRuneImages[slot] == null)
                {
                    GameObject uiObject = new GameObject("SelectedRune" + slot,
                        typeof(RectTransform), typeof(RawImage));
                    uiObject.transform.SetParent(_ui._gameFrame, false);

                    RectTransform rect = (RectTransform)uiObject.transform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(
                        SelectedRuneLeft + (slot * SelectedRunePitch), -SelectedRuneTop);

                    _selectedRuneImages[slot] = uiObject.GetComponent<RawImage>();
                    _selectedRuneImages[slot].raycastTarget = false;

                    // Below the dragons: the right dragon's head lies over the rune hollow. The runes are
                    // created later than the dragons, so they are moved in
                    // front of them in the drawing order.
                    if (_ui.Classic.Dragons != null)
                        uiObject.transform.SetSiblingIndex(_ui.Classic.Dragons.FirstSiblingIndex);
                }

                RawImage image = _selectedRuneImages[slot];

                if (slot >= CurrentShelf.Selected.Count)
                {
                    image.enabled = false;
                    continue;
                }

                UWTexture source = _ui._uwData.GameData.Textures.GetTextureByType(
                    UWTexture.TextureTypes.OBJECTS,
                    UWPlayerFile.FirstRuneObjectId + CurrentShelf.Selected[slot]);

                if (source == null)
                {
                    image.enabled = false;
                    continue;
                }

                UWIconPalette.Apply(image);

                // Shared (UWIconCache): the textures are not made anew on every refresh.
                image.texture = UWIconCache.Texture(source, _ui.TextureFilterMode);
                ((RectTransform)image.transform).sizeDelta =
                    new Vector2(source.Width, source.Height);
                image.enabled = true;
            }
        }

        /// <summary>
        /// A left click into the hollow casts the selected runes (UWSessionCasting.CastShelf, the one entry of every trigger). The
        /// recessed area itself is the hit area, not the runes in it: anywhere inside triggers,
        /// also on an empty slot and with an empty hollow, as in the original; a right click does nothing.
        /// THE AREA IS THE ORIGINAL'S (UWClickRules.RuneShelf, x 176 to 222, rows 139 to 155).
        /// </summary>
        internal void UpdateSpellCast()
        {
            // NOT WHILE THE VIEW ROAMS (the prepared spell cannot be cast in
            // the original during Roaming Sight). Only the click; whether F8 is refused as well was
            // not tested.
            if (!Input.Pointer.HasMouse || !Input.Mouse.LeftPressed
                || _ui.Scene.IsRoaming)
                return;

            Vector2 position = Input.Pointer.Position;

            if (!_ui.ClassicScreen.IsPointerInOriginalArea(position, UWClickRules.RuneShelf, out int _, out int _))
                return;

            _ui.Scene.Session.Casting.CastShelf();
        }

        /// <summary>Takes over the three spell slots from the save game (UWRuneShelfModel.Load); the
        /// pictures follow once the interface is built (UWGameUI.Init).</summary>
        internal void LoadSelectedRunes()
        {
            CurrentShelf.Load(_ui._uwData != null ? _ui._uwData.Session.PlayerState.Record.FileUw1 : null);
        }

        /// <summary>
        /// The icons of the active spells, left of the compass.
        ///
        /// POSITION the original's (UWClassicLayout.ActiveSpells, PANELS.C spell_x): 86, 69 and 52,
        /// all at row 136, and behind the dragons.
        ///
        /// The FIRST spell lies on the right, further ones attach to the left.
        /// </summary>
        private const float SpellIconRight = UWClassicLayout.ActiveSpells.Right;

        private const float SpellIconTop = UWClassicLayout.ActiveSpells.Top;

        private const float SpellIconPitch = UWClassicLayout.ActiveSpells.Pitch;

        private RawImage[] _spellIconImages;

        /// <summary>Redraws the icons when something has changed about the active spells.
        /// Needed because they also expire by themselves and not only on casting.</summary>
        internal void RefreshSpellIconsIfChanged()
        {
            if (_ui._character == null || _ui.Scene.Session.PlayerState.Vitals == null || _spellIconVersion == _ui.Scene.Session.PlayerState.Vitals.Spells.ActiveSpellVersion)
                return;

            _spellIconVersion = _ui.Scene.Session.PlayerState.Vitals.Spells.ActiveSpellVersion;

            RebuildSpellIcons();
        }

        private int _spellIconVersion = -1;

        private void RebuildSpellIcons()
        {
            if (_ui._gameFrame == null || _ui._uwData == null || _ui._character == null)
                return;

            if (_spellIconImages == null)
                _spellIconImages = new RawImage[UWPlayerFile.MaxActiveSpells];

            for (int slot = 0; slot < _spellIconImages.Length; slot++)
            {
                if (_spellIconImages[slot] == null)
                {
                    GameObject uiObject = new GameObject("SpellIcon" + slot,
                        typeof(RectTransform), typeof(RawImage));
                    uiObject.transform.SetParent(_ui._gameFrame, false);

                    RectTransform rect = (RectTransform)uiObject.transform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(
                        SpellIconRight - (slot * SpellIconPitch), -SpellIconTop);

                    _spellIconImages[slot] = uiObject.GetComponent<RawImage>();
                    _spellIconImages[slot].raycastTarget = false;

                    // Below the dragons, as the original's sprites (the third icon lies
                    // behind the left dragon there). Created later than the dragons, so moved in front of
                    // them in the drawing order, as the selected runes.
                    if (_ui.Classic != null && _ui.Classic.Dragons != null)
                        uiObject.transform.SetSiblingIndex(_ui.Classic.Dragons.FirstSiblingIndex);
                }

                RawImage image = _spellIconImages[slot];

                if (slot >= _ui.Scene.Session.PlayerState.Vitals.Spells.ActiveSpells.Count)
                {
                    image.enabled = false;
                    continue;
                }

                UWActiveSpellEffect spell = _ui.Scene.Session.PlayerState.Vitals.Spells.ActiveSpells[slot];

                int icon = _ui.Scene.Session.Game.Magic.SpellPicture(spell.MajorClass, spell.MinorClass);

                UWTexture source = icon < 0
                    ? null
                    : _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.SPELLS, icon);

                if (source == null)
                {

                    image.enabled = false;
                    continue;
                }

                // The torch icon of In Lor flickers like the torch itself - that is now done by
                // the shader via the rotation table, previously UWCycledIcon pre-baked the steps.
                UWIconPalette.Apply(image);

                // Shared (UWIconCache): the textures are not made anew on every change of the active spells.
                image.texture = UWIconCache.Texture(source, _ui.TextureFilterMode);
                ((RectTransform)image.transform).sizeDelta =
                    new Vector2(source.Width, source.Height);
                image.enabled = true;
            }
        }

        internal void UpdateFlaskClicks()
        {
            if (_ui._character == null || !Input.Pointer.HasMouse)
                return;

            if (!Input.Mouse.LeftPressed
                && !Input.Mouse.RightPressed)
                return;

            // THE ORIGINAL'S AREA (UWClickRules.Flasks and FlaskAt): one area over
            // both flasks and the chain; the chain's part of it turns the panel like the chain's own
            // area (UWHudPanel), and the vitality comes after the poison line.
            Vector2 position = Input.Pointer.Position;

            if (!_ui.ClassicScreen.IsPointerInOriginalArea(position, UWClickRules.Flasks, out int x, out int y))
                return;

            UWClickRules.FlaskPart part = UWClickRules.FlaskAt(x, y);

            switch (part)
            {
                case UWClickRules.FlaskPart.Vitality:
                case UWClickRules.FlaskPart.Mana:
                    SayFlask(part);
                    break;

                case UWClickRules.FlaskPart.Chain:
                    _ui.Panel.TogglePanelSide();
                    break;
            }
        }

        /// <summary>A flask's lines (UWStatusReport.FlaskLines).</summary>
        private void SayFlask(UWClickRules.FlaskPart part)
        {
            if (_ui._character == null)
                return;

            foreach (string line in _ui.Scene.Session.StatusReport.FlaskLines(part))
                _ui.Scene.Scroll.AddMessage(line);
        }

        /// <summary>Click on a spell icon: left ends the spell, right names it including
        /// its state.</summary>
        internal void UpdateSpellIconClicks()
        {
            if (_spellIconImages == null || _ui._character == null
                || !Input.Pointer.HasMouse)
                return;

            bool left = Input.Mouse.LeftPressed;
            bool right = Input.Mouse.RightPressed;

            if (!left && !right)
                return;

            // THE ORIGINAL'S AREA (UWClickRules.ActiveSpells and
            // ActiveSpellSlotAt): 16 columns per slot from the right, the first slot at x 84 to 99.
            Vector2 position = Input.Pointer.Position;

            if (!_ui.ClassicScreen.IsPointerInOriginalArea(position, UWClickRules.ActiveSpells, out int x, out int _))
                return;

            int slot = UWClickRules.ActiveSpellSlotAt(x);

            if (slot < 0 || slot >= _ui.Scene.Session.PlayerState.Vitals.Spells.ActiveSpells.Count)
                return;

            if (SpellIconsRest())
                return;

            if (left)
                _ui.Scene.Session.PlayerState.Vitals.Spells.CancelActiveSpell(slot);
            else
                SayActiveSpell(slot);

            RebuildSpellIcons();
        }

        /// <summary>Names the active spell and how stable it still is. The name comes by
        /// the ICON number from block 6, the state from block 1 from 138 on.</summary>
        private void SayActiveSpell(int slot)
        {
            string text = _ui.Scene.Session.StatusReport.ActiveSpellLine(slot);

            if (!string.IsNullOrEmpty(text))
                _ui.Scene.Scroll.AddMessage(text);
        }

        /// <summary>GameInputMode 1 to 3, where try_clear returns (uw1 RUNES.C:165): a thing on the
        /// pointer or used on another, a target spell or a missile's aim waiting - a launcher's aim (4) and the roaming view (8)
        /// let it. The second game's UWHudRunesUw2.ClickActiveSpell and the modern row (UWModernSession) ask the same.</summary>
        private bool SpellIconsRest()
        {
            return _ui.Scene.Controller.HoldsInputMode;
        }

        /// <summary>Pointer while a projectile spell waits for its target - number 9, as in
        /// the reference.</summary>
        internal const int SpellTargetCursor = 9;

        /// <summary>The bluish cross with which you click the target of a class 7 spell.
        /// The reference uses the same pointer 10 for it (uimanager.mousecursor.SetCursorToCursor(10)).</summary>
        internal const int TargetSpellCursor = 10;
    }
}
