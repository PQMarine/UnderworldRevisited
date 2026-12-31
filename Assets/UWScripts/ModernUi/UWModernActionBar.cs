using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S ACTION BAR: ten slots at the bottom centre on the keys 1 to 9 and 0.
    ///
    ///   - A slot is bound to THE SINGLE PIECE, not to a kind of thing: the piece stays where it lies
    ///     in the inventory, the slot only points at it. It shows nothing while the piece is not
    ///     carried (used up, dropped), dimmed while it hangs on the pointer. Merged into a stack, the
    ///     slot follows the stack (UWInventoryModel.ItemMerged).
    ///   - It takes weapons, what is used at once (potions, food, scrolls, wands, the fishing pole,
    ///     lights ...) and the tools that act on something in the world (the pole, the rock hammer,
    ///     keys ...); NOT armour and rings, containers, nor what is applied to another inventory item
    ///     (the oil flask, the anvil).
    ///   - Its key, or a click on it with the free pointer: a weapon goes into the weapon hand (what
    ///     was there to the weapon's place, UWModernBags.EquipCarried) - and draws or puts away when
    ///     it is there already, marked with a ring while drawn; a tool acts on the crosshair's target
    ///     (UWPlayerUseOn.FromEnum.Crosshair); anything else is used (IUWModernInventory.Use).
    ///   - Filled by dropping a thing from the pointer onto a slot (UWModernBags; the thing goes
    ///     back to its place). With the free pointer a slot's link can be dragged to another slot
    ///     (they swap) or off the bar (the slot empties).
    ///   - Kept with the save game: each slot as the PATH of its piece in the inventory ("B3.1" =
    ///     backpack slot 3, inside it the second thing), written into UWR.json (UWHelpNotes) and
    ///     resolved after loading.
    ///   - SPELLS: dragged from the rune panel (UWModernRunePanel) a
    ///     slot holds a rune sequence instead - its picture from SPELLS.GR where the spell has one,
    ///     else its runes; grey while it cannot be cast (UWSpellCasting.CanCast: a rune not in the bag,
    ///     above the circle, too little mana). Its key casts it by the original's rules
    ///     (UWSessionCasting.CastSequence) without touching the hollow; saved as "S" and the sequence.
    /// </summary>
    public class UWModernActionBar : UWSceneBehaviour
    {
        private const int SlotCount = UWControls.ModernSlotCount;

        /// <summary>The layout in original pixels, as the mockup.</summary>
        private const int Pad = 4;

        private const int SlotGap = 2;

        private const int Margin = 4;

        private const float ClickMoveThreshold = 6f;

        private const float DimAlpha = 0.35f;

        private static readonly Color s_key = new Color(1f, 0.94f, 0.78f);

        private UWControlScheme _scheme;

        private Canvas _canvas;

        private RawImage _back;

        private RawImage[] _circles;

        private RawImage[] _icons;

        private RawImage[] _rings;

        private Text[] _keys;

        private Text[] _counts;

        private RawImage _linkIcon;

        /// <summary>The bar's leather and slot, built for the colours and backs (UWVersionedTexture).</summary>
        private readonly UWVersionedTexture _backArt = new UWVersionedTexture();

        private readonly UWVersionedTexture _slotArt = new UWVersionedTexture();

        private Texture2D _ringTexture;

        /// <summary>THE GAMEPAD'S SLOT (UWGamepad): LB and RB pick it, up on the d-pad uses it; its
        /// pale ring shows while the gamepad was used last.</summary>
        private int _padSlot;

        private RawImage _padRing;

        /// <summary>The gamepad's hints at the bar: LB and RB at its ends, the
        /// slot's button above the chosen slot - while the pad is in use and the hints are on; the
        /// digits go meanwhile.</summary>
        private RawImage _padPrevious;

        private RawImage _padNext;

        private RawImage _padUse;

        private Texture2D _padRingTexture;

        private static readonly Color s_padRing = new Color(0.85f, 0.92f, 1f, 1f);

        private readonly UWObject[] _slots = new UWObject[SlotCount];

        /// <summary>The rune sequence a slot holds instead of a piece, -1 for none.</summary>
        private readonly int[] _spells = new int[SlotCount];

        private Text[] _spellTexts;

        private Text _linkText;

        /// <summary>A spell link being dragged, -1 for none (_link is a piece's).</summary>
        private int _linkSpell = -1;

        private readonly Rect[] _slotRects = new Rect[SlotCount];

        private float _scale = 1f;

        /// <summary>Where the bar is on the screen (pixels, bottom-left origin), empty while hidden -
        /// the bag windows keep clear of it (UWModernBags).</summary>
        public Rect ScreenRect { get; private set; }

        private int _loadCount = -1;

        /// <summary>The inventory load the paths were last resolved against.</summary>
        private int _modelLoadCount = -1;

        private UWInventoryModel _resolvedModel;

        private UWInventoryModel _watched;

        /// <summary>A press on a slot with the free pointer: a click uses, a drag takes the link.</summary>
        private int _pressSlot = -1;

        private Vector2 _pressStart;

        /// <summary>A link being dragged: the piece and the slot it came from.</summary>
        private UWObject _link;

        private int _linkFrom = -1;

        /// <summary>The frame a thing was dropped onto the bar (UWModernBags, TryBind): that click must
        /// not use it as well, whichever Update ran first.</summary>
        private int _dropFrame = -1;

        protected override void Entered()
        {
            JoinPointer(UWPointerLayer.ActionBar, at => ScreenRect.Contains(at));
        }

        private void Awake()
        {
            for (int slot = 0; slot < SlotCount; slot++)
                _spells[slot] = -1;
        }

        private void OnDestroy()
        {
            if (_watched != null)
                _watched.ItemMerged -= OnMerged;

            _backArt.Release();
            _slotArt.Release();

            foreach (Texture2D texture in new[] { _ringTexture, _padRingTexture })
            {
                if (texture != null)
                    Destroy(texture);
            }

        }

        private void Start()
        {
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        private bool IsShown()
        {
            return Modern.IsActive && !Modern.Layout.IsActionBarHidden
                && Modern.IsShowing && Modern.Inventory != null;
        }

        // ------------------------------------------------- Binding

        /// <summary>What may go onto the bar: not armour, rings or containers, nor what is applied to
        /// another inventory item.</summary>
        public static bool CanBind(UWObject item)
        {
            if (item == null)
                return false;

            if (UWArmorItemMap.TryGet(item.ID, out UWArmorItemMap.Entry _) || UWArmorItemMap.Fits(item, UWArmorItemMap.BodySlot.LeftRing))
                return false;

            if (item.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
                return false;

            return item.ID != UWObjectMechanics.OilFlaskObjectId && item.ID != UWObjectMechanics.AnvilObjectId;
        }

        /// <summary>A slot's place on the screen, empty while the bar is hidden (the smoke run).</summary>
        internal Rect SlotRect(int slot)
        {
            return _slotRects[slot];
        }

        /// <summary>The bar slot under a screen point, while the bar shows and no window lies over it there.</summary>
        public bool TryGetSlotAt(Vector2 pointer, out int slot)
        {
            slot = -1;

            if (!IsShown() || !Scene.PointerLayers.Reaches(UWPointerLayer.ActionBar, pointer.x, pointer.y))
                return false;

            for (int index = 0; index < SlotCount; index++)
            {
                if (_slotRects[index].Contains(pointer))
                {
                    slot = index;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Q over the bar (UWModernWorldInput.UpdateActions): looks at the thing in the slot
        /// under the pointer. A spell or an empty slot: false.</summary>
        public bool TryLookAt(Vector2 pointer)
        {
            if (!TryGetSlotAt(pointer, out int slot) || _spells[slot] >= 0)
                return false;

            UWObject item = _slots[slot];

            if (item == null || !IsCarried(item) || Modern.Bags == null)
                return false;

            Modern.Bags.LookAt(item);
            return true;
        }

        /// <summary>E tapped over the bar (UWModernWorldInput.UpdateModernUseKey): the slot under the pointer
        /// is used as its number key uses it. False when no slot is there.</summary>
        public bool TryUseAt(Vector2 pointer)
        {
            if (!TryGetSlotAt(pointer, out int slot))
                return false;

            Use(slot);
            return true;
        }

        /// <summary>Binds a slot to a piece; a piece already on the bar moves there (its old slot
        /// empties). Refuses what does not belong on the bar.</summary>
        public bool TryBind(int slot, UWObject item)
        {
            if (slot < 0 || slot >= SlotCount || item == null)
                return false;

            if (!CanBind(item))
            {
                if (Modern.Session != null)
                    Modern.Session.Messages.Say(UWText.T("prompt.not_on_action_bar"));

                return false;
            }

            for (int index = 0; index < SlotCount; index++)
            {
                if (_slots[index] == item)
                    _slots[index] = null;
            }

            _slots[slot] = item;
            _spells[slot] = -1;
            _dropFrame = Time.frameCount;

            return true;
        }

        /// <summary>Binds a slot to a spell (its rune sequence) - dragged from the rune panel; the
        /// spell already on the bar moves there.</summary>
        public bool TryBindSpell(int slot, int sequence)
        {
            if (slot < 0 || slot >= SlotCount || !Scene.Session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell _))
                return false;

            for (int index = 0; index < SlotCount; index++)
            {
                if (_spells[index] == sequence)
                    _spells[index] = -1;
            }

            _slots[slot] = null;
            _spells[slot] = sequence;
            _dropFrame = Time.frameCount;

            return true;
        }

        /// <summary>A piece merged into a stack: its slots follow the stack.</summary>
        private void OnMerged(UWObject from, UWObject into)
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (_slots[slot] == from)
                    _slots[slot] = into;
            }
        }

        private bool IsCarried(UWObject item)
        {
            if (item == null || Modern.Inventory == null)
                return false;

            foreach (UWObject carried in Modern.Inventory.EnumerateAll())
            {
                if (carried == item)
                    return true;
            }

            return false;
        }

        private static bool IsWeapon(UWObject item)
        {
            return UWObjectIds.IsHandWeapon(item.ID);
        }

        // ------------------------------------------------- Saving and loading

        /// <summary>The bar's slots as inventory paths and object numbers into UWHelpNotes for saving
        /// (UWHelpNotes.SaveTo). A piece not carried at this moment is left out. Not resolved yet
        /// since the last load: what was read stays.</summary>
        public void CaptureSlots()
        {
            if (Modern.Inventory == null || _loadCount != Scene.Game.Notes.LoadCount)
                return;

            string[] paths = new string[SlotCount];
            int[] ids = new int[SlotCount];
            UWInventoryModel model = Modern.Inventory;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (_spells[slot] >= 0)
                {
                    paths[slot] = SpellPathPrefix + _spells[slot];
                    ids[slot] = -1;
                    continue;
                }

                UWObject item = _slots[slot];
                string path = UWInventoryPaths.PathOf(model, item);

                paths[slot] = path ?? string.Empty;
                ids[slot] = path != null ? item.ID : -1;
            }

            Scene.Game.Notes.ActionBarPaths = paths;
            Scene.Game.Notes.ActionBarIds = ids;
        }

        /// <summary>A spell's entry in UWR.json: "S" and its rune sequence.</summary>
        private const string SpellPathPrefix = "S";

        /// <summary>After a load or a new character: the paths read into pieces once - for a save
        /// game only after its inventory has come in (the loads are not in a fixed order).</summary>
        private void ResolveIfLoaded()
        {
            if (_loadCount == Scene.Game.Notes.LoadCount)
                return;

            UWInventoryModel model = Modern.Inventory;
            string[] paths = Scene.Game.Notes.ActionBarPaths ?? new string[0];
            bool anyPath = System.Array.Exists(paths, path => !string.IsNullOrEmpty(path));

            if (anyPath && model == _resolvedModel && model.LoadCount == _modelLoadCount)
                return;

            _loadCount = Scene.Game.Notes.LoadCount;
            _resolvedModel = model;
            _modelLoadCount = model.LoadCount;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                _spells[slot] = -1;

                // A spell: its sequence, if it still is one.
                if (slot < paths.Length && paths[slot] != null && paths[slot].StartsWith(SpellPathPrefix))
                {
                    _slots[slot] = null;

                    if (int.TryParse(paths[slot].Substring(SpellPathPrefix.Length), out int sequence)
                        && Scene.Session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell _)
                        && System.Array.IndexOf(_spells, sequence, 0, slot) < 0)
                        _spells[slot] = sequence;

                    continue;
                }

                UWObject item = slot < paths.Length && !string.IsNullOrEmpty(paths[slot])
                    ? UWInventoryPaths.ResolveChecked(model, paths[slot], UWHelpNotes.IdAt(Scene.Game.Notes.ActionBarIds, slot),
                        Scene.Game.Notes.IsStale)
                    : null;

                // The same piece twice (two entries found the same one): only the first slot keeps it.
                if (item != null && System.Array.IndexOf(_slots, item, 0, slot) >= 0)
                    item = null;

                _slots[slot] = CanBind(item) ? item : null;
            }
        }

        // ------------------------------------------------- Using

        /// <summary>A slot's key or click: the weapon into the hand (or drawn and put away), a tool
        /// onto the crosshair's target, anything else used.</summary>
        private void Use(int slot)
        {
            if (_spells[slot] >= 0)
            {
                Cast(_spells[slot]);
                return;
            }

            UWObject item = _slots[slot];
            UWInventoryModel inventory = Modern.Inventory;

            // Not while the game holds the windows (the second game: paralysed, asleep in the Void).
            if (item == null || inventory.CursorItem != null || !IsCarried(item) || Modern.Session == null
                || Modern.Session.World.HoldsPanels)
                return;

            if (IsWeapon(item))
            {
                if (inventory.GetEquipped(inventory.MainHandSlot) == item)
                    Modern.Session.World.ToggleFightMode();
                else if (Modern.Bags != null)
                    Modern.Bags.EquipCarried(item, inventory.MainHandSlot);

                return;
            }

            if (Modern.Session != null)
                Modern.Session.Inventory.Use(item, UWModernUseFrom.ActionBar);
        }

        /// <summary>A spell slot: cast by the original's rules - unless a rune is missing from the bag,
        /// which the original's hollow cannot even hold (UWSpellCasting.CanCast's first reason).</summary>
        private void Cast(int sequence)
        {
            if (Modern.Session == null || !Modern.Session.Magic.IsReady)
                return;

            if (Modern.CastCheck(sequence) == UWSpellCasting.CastCheckEnum.RuneMissing)
            {
                Modern.Session.Messages.Say(UWSpellCasting.RuneMissingText);
                return;
            }

            Modern.Session.Magic.CastSequence(sequence);
        }

        // ------------------------------------------------- Input

        private void Update()
        {
            if (!IsShown())
            {
                DropLink();
                _pressSlot = -1;
                return;
            }

            WatchModel();
            ResolveIfLoaded();

            if (Modern.IsMenuOpen || Input.IsTextEntryActive || Scene.HelpBlocksGameKeys
                || Modern.IsMapOpen)
                return;

            UWControls controls = _scheme.Controls;

            if (controls == null)
                return;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (controls.Player.ModernSlots[slot].WasPressedThisFrame())
                    Use(slot);
            }

            // Not where the gamepad's pointer takes the button (the PadPointer context,
            // UWInput.PadPointerTakes), nor in a conversation, where the d-pad steps the answers
            // (UWConversationScreen), nor while a thing's menu or the split box is up: the d-pad steps its entries.
            bool padFree = !Modern.IsConversationOpen && !Modern.IsBagMenuOpen && !Modern.IsBagSplitOpen;

            if (padFree && controls.Player.PadSlotPrevious.WasPressedThisFrame() && !Input.PadPointerTakes(controls.Player.PadSlotPrevious))
                StepPadSlot(-1);
            else if (padFree && controls.Player.PadSlotNext.WasPressedThisFrame() && !Input.PadPointerTakes(controls.Player.PadSlotNext))
                StepPadSlot(1);

            if (padFree && controls.Player.PadSlotUse.WasPressedThisFrame() && !Input.PadPointerTakes(controls.Player.PadSlotUse))
                Use(_padSlot);

            if (!_scheme.IsPointerFree || !Input.Pointer.HasMouse || Modern.Pointer.SpellHolds)
                return;

            Vector2 pointer = Input.Pointer.Position;
            bool emptyPointer = Modern.Inventory.CursorItem == null;

            if (controls.Player.CursorDrag.WasPressedThisFrame() && emptyPointer && _link == null && _linkSpell < 0
                && _dropFrame != Time.frameCount && TryGetSlotAt(pointer, out int pressed))
            {
                _pressSlot = pressed;
                _pressStart = pointer;
            }

            // Held and moved off: the slot's link goes onto the pointer.
            if (_pressSlot >= 0 && _link == null && _linkSpell < 0 && controls.Player.CursorDrag.IsPressed()
                && Vector2.Distance(pointer, _pressStart) >= ClickMoveThreshold
                && (_slots[_pressSlot] != null || _spells[_pressSlot] >= 0))
            {
                _link = _slots[_pressSlot];
                _linkSpell = _spells[_pressSlot];
                _linkFrom = _pressSlot;
                _slots[_pressSlot] = null;
                _spells[_pressSlot] = -1;
            }

            if (controls.Player.CursorDrag.WasReleasedThisFrame())
            {
                if (_link != null || _linkSpell >= 0)
                {
                    // Onto a slot: they swap; anywhere else the link is gone.
                    if (TryGetSlotAt(pointer, out int target))
                    {
                        _slots[_linkFrom] = _slots[target];
                        _spells[_linkFrom] = _spells[target];
                        _slots[target] = _link;
                        _spells[target] = _linkSpell;
                    }

                    _link = null;
                    _linkSpell = -1;
                    _linkFrom = -1;
                }
                else if (_pressSlot >= 0 && TryGetSlotAt(pointer, out int released) && released == _pressSlot)
                {
                    Use(_pressSlot);
                }

                _pressSlot = -1;
            }

            // The right button on a slot uses it too, as on the bags - not the press that switched the
            // pointer (UWInput.PressedUnheld).
            if (Input.PressedUnheld(controls, UWAct.Interact) && emptyPointer && TryGetSlotAt(pointer, out int right))
                Use(right);
        }

        /// <summary>The gamepad's shoulders: the next slot that holds something that way round, or
        /// simply the next one while the bar is empty.</summary>
        private void StepPadSlot(int step)
        {
            for (int attempt = 1; attempt <= SlotCount; attempt++)
            {
                int slot = (((_padSlot + (step * attempt)) % SlotCount) + SlotCount) % SlotCount;

                if (_slots[slot] != null || _spells[slot] >= 0)
                {
                    _padSlot = slot;
                    return;
                }
            }

            _padSlot = (((_padSlot + step) % SlotCount) + SlotCount) % SlotCount;
        }

        private static void ShowPadGlyph(RawImage image, Texture2D glyph, float x, float y, float size)
        {
            image.enabled = glyph != null;

            if (glyph == null)
                return;

            image.texture = glyph;
            UWUiKit.SetRect(image.rectTransform, x, y, size, size);
        }

        /// <summary>A link dragged while the bar goes away goes back to its slot.</summary>
        private void DropLink()
        {
            if (_linkFrom >= 0 && _slots[_linkFrom] == null && _spells[_linkFrom] < 0)
            {
                _slots[_linkFrom] = _link;
                _spells[_linkFrom] = _linkSpell;
            }

            _link = null;
            _linkSpell = -1;
            _linkFrom = -1;
        }

        /// <summary>Follows merges in the inventory model (a new character or load brings a new one).</summary>
        private void WatchModel()
        {
            UWInventoryModel model = Modern.Inventory;

            if (model == _watched)
                return;

            if (_watched != null)
                _watched.ItemMerged -= OnMerged;

            _watched = model;

            if (_watched != null)
                _watched.ItemMerged += OnMerged;
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            // Hidden with the interface (H, UWInterfaceHide) too.
            if (!IsShown() || Modern.InterfaceHide.IsHidden)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                for (int slot = 0; slot < SlotCount; slot++)
                    _slotRects[slot] = Rect.zero;

                ScreenRect = Rect.zero;

                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;
            // Its own size and place (UWModernLayout, the layout editor).
            _scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.ActionBar);

            EnsureArt();

            float scale = _scale;
            int width = (Pad * 2) + (SlotCount * UWModernHudArt.SlotSize) + ((SlotCount - 1) * SlotGap);
            int height = (Pad * 2) + UWModernHudArt.SlotSize;
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.ActionBar,
                new Rect(Mathf.Round((Screen.width - (width * scale)) * 0.5f), Margin * Modern.PixelScale, width * scale, height * scale));
            float left = placed.x;
            float bottom = placed.y;

            Modern.Layout.Report(UWModernLayout.ElementEnum.ActionBar, placed);

            UWUiKit.SetRect(_back.rectTransform, left, bottom, width * scale, height * scale);
            ScreenRect = new Rect(left, bottom, width * scale, height * scale);

            UWInventoryModel inventory = Modern.Inventory;
            UWObject drawnWeapon = Modern.Session != null && Modern.Session.World.IsFightMode
                ? inventory.GetEquipped(inventory.MainHandSlot) : null;
            float slotSize = UWModernHudArt.SlotSize * scale;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                float x = left + ((Pad + (slot * (UWModernHudArt.SlotSize + SlotGap))) * scale);
                float y = bottom + (Pad * scale);

                _slotRects[slot] = new Rect(x, y, slotSize, slotSize);
                UWUiKit.SetRect(_circles[slot].rectTransform, x, y, slotSize, slotSize);

                UWObject item = _slots[slot];
                bool onPointer = item != null && item == inventory.CursorItem;
                bool shown = item != null && (onPointer || IsCarried(item));

                if (_spells[slot] >= 0)
                    ShowSpell(_icons[slot], _spellTexts[slot], _spells[slot], x, y);
                else
                {
                    _spellTexts[slot].enabled = false;
                    ShowIcon(_icons[slot], shown ? item : null, x, y, onPointer ? DimAlpha : 1f);
                }

                int count = shown ? item.PieceCount : 1;

                _counts[slot].enabled = count > 1;
                _counts[slot].text = count.ToString();
                _counts[slot].fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                UWUiKit.SetRect(_counts[slot].rectTransform, x, y - scale, slotSize - scale, slotSize * 0.6f);

                _keys[slot].fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                UWUiKit.SetRect(_keys[slot].rectTransform, x + scale, y + (slotSize * 0.45f), slotSize, slotSize * 0.55f);

                // The drawn weapon gets its ring.
                bool drawn = shown && item == drawnWeapon;
                float ring = (UWModernHudArt.SlotSize + 2) * scale;

                _rings[slot].enabled = drawn;
                UWUiKit.SetRect(_rings[slot].rectTransform, x - scale, y - scale, ring, ring);
            }

            // The gamepad's slot, a pale ring a little outside the gold one.
            Rect padSlot = _slotRects[_padSlot];
            float padRing = (UWModernHudArt.SlotSize + 4) * scale;

            _padRing.enabled = Input.Pad.IsActive;
            UWUiKit.SetRect(_padRing.rectTransform, padSlot.x - (2f * scale), padSlot.y - (2f * scale), padRing, padRing);

            // The hints: LB and RB beside the bar, the use button over the chosen slot.
            bool hints = Input.Pad.ShowsHints;
            float glyph = Mathf.Round(10f * scale);

            for (int slot = 0; slot < SlotCount; slot++)
                _keys[slot].enabled = !hints;

            ShowPadGlyph(_padPrevious, hints ? Input.Names.PadGlyph("PadSlotPrevious", 0) : null,
                left - glyph - scale, bottom + (((height * scale) - glyph) * 0.5f), glyph);
            ShowPadGlyph(_padNext, hints ? Input.Names.PadGlyph("PadSlotNext", 0) : null,
                left + (width * scale) + scale, bottom + (((height * scale) - glyph) * 0.5f), glyph);
            ShowPadGlyph(_padUse, hints ? Input.Names.PadGlyph("PadSlotUse", 0) : null,
                padSlot.center.x - (glyph * 0.5f), padSlot.yMax + (2f * scale), glyph);

            // The link being dragged follows the pointer.
            _linkText.enabled = false;

            if ((_link != null || _linkSpell >= 0) && Input.Pointer.HasMouse)
            {
                Vector2 pointer = Input.Pointer.Position;

                if (_linkSpell >= 0)
                    ShowSpell(_linkIcon, _linkText, _linkSpell, pointer.x - (slotSize * 0.5f), pointer.y - (slotSize * 0.5f));
                else
                    ShowIcon(_linkIcon, _link, pointer.x - (slotSize * 0.5f), pointer.y - (slotSize * 0.5f), 1f);
            }
            else
            {
                _linkIcon.enabled = false;
            }
        }

        /// <summary>A spell in a slot: its SPELLS.GR picture where it has one, else its runes; grey
        /// while it cannot be cast now (UWModernUi.CastCheck, UWSpellCasting.CanCast).</summary>
        private void ShowSpell(RawImage image, Text text, int sequence, float slotX, float slotY)
        {
            bool castable = Modern.CastCheck(sequence) == UWSpellCasting.CastCheckEnum.Ok;
            UWTexture source = Modern.SpellPicture(sequence);
            float scale = _scale;

            if (source != null)
            {
                Texture2D icon = GetIcon(source);

                text.enabled = false;
                image.texture = icon;
                image.enabled = true;
                image.color = castable ? Color.white : new Color(0.4f, 0.4f, 0.4f, 1f);
                UWUiKit.SetRect(image.rectTransform, slotX + ((UWModernHudArt.SlotSize - (icon.width * UWModernHudArt.PixelAspectX)) * 0.5f * scale),
                    slotY + (((UWModernHudArt.SlotSize - icon.height) / 2) * scale), icon.width * UWModernHudArt.PixelAspectX * scale, icon.height * scale);
                return;
            }

            string label = UWModernRunePanel.RuneLabel(sequence);
            int lines = label.Split('\n').Length;

            image.enabled = false;
            text.enabled = true;
            text.text = label;
            text.color = castable ? UWModernPalette.RunesText : UWModernPalette.Grey;
            text.fontSize = Mathf.Max(8, Mathf.RoundToInt((lines > 2 ? 3f : 3.6f) * scale));
            text.lineSpacing = 0.85f;
            UWUiKit.SetRect(text.rectTransform, slotX, slotY, UWModernHudArt.SlotSize * scale, UWModernHudArt.SlotSize * scale);
        }

        private void ShowIcon(RawImage image, UWObject item, float slotX, float slotY, float alpha)
        {
            UWTexture source = item != null ? item.Icon ?? item.Texture : null;

            if (source == null)
            {
                image.enabled = false;
                return;
            }

            Texture2D icon = GetIcon(source);
            float scale = _scale;

            image.texture = icon;
            image.enabled = true;
            image.color = new Color(1f, 1f, 1f, alpha);
            UWUiKit.SetRect(image.rectTransform, slotX + ((UWModernHudArt.SlotSize - (icon.width * UWModernHudArt.PixelAspectX)) * 0.5f * scale),
                slotY + (((UWModernHudArt.SlotSize - icon.height) / 2) * scale), icon.width * UWModernHudArt.PixelAspectX * scale,
                icon.height * scale);
        }

        private Texture2D GetIcon(UWTexture source)
        {
            return UWIconCache.Texture(source, Modern.Filter);
        }

        private void EnsureArt()
        {
            UWArtStamp stamp = UWVersionedTexture.Backs();

            if (_backArt.IsCurrent(stamp))
                return;

            UWTextures textures = Modern.Data.GameData.Textures;
            int width = (Pad * 2) + (SlotCount * UWModernHudArt.SlotSize) + ((SlotCount - 1) * SlotGap);
            int height = (Pad * 2) + UWModernHudArt.SlotSize;

            _backArt.Set(stamp, UWModernHudArt.BuildPartLeather(Modern.BackOf(UWModernLayout.ElementEnum.ActionBar), textures, width, height, Modern.Filter));
            _slotArt.Set(stamp, UWModernHudArt.BuildPartSlot(Modern.BackOf(UWModernLayout.ElementEnum.ActionBar), textures, Modern.Filter));

            if (_ringTexture == null)
                _ringTexture = BuildRing(128, 60f, 6f);

            if (_padRingTexture == null)
                _padRingTexture = BuildRing(128, 60f, 5f, s_padRing);

            _padRing.texture = _padRingTexture;

            _back.texture = _backArt.Texture;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                _circles[slot].texture = _slotArt.Texture;
                _rings[slot].texture = _ringTexture;
            }
        }

        /// <summary>A gold ring, as the bags' hover ring - also the character panel's Sleep and Track
        /// buttons' (UWModernPanel).</summary>
        internal static Texture2D BuildRing(int size, float radius, float rim)
        {
            return BuildRing(size, radius, rim, UWModernPalette.Gold);
        }

        /// <summary>A ring of any colour (the gamepad's slot).</summary>
        internal static Texture2D BuildRing(int size, float radius, float rim, Color colour)
        {
            Color32[] pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt(((x - centre) * (x - centre)) + ((y - centre) * (y - centre)));
                    float alpha = Mathf.Clamp01(distance - (radius - rim) + 0.5f) * (1f - Mathf.Clamp01(distance - radius + 0.5f));
                    Color pixel = colour;

                    pixel.a = alpha;
                    pixels[(y * size) + x] = pixel;
                }
            }

            return UWTextureFactory.FromColours(pixels, size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, "UWModernActionBar ring");
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern action bar", UWUiSorting.ModernActionBar);

            RectTransform rootRect = (RectTransform)_canvas.transform;

            _back = UWUiKit.CreateRawImage(rootRect, "Leather", true);
            UWPixelArtUI.Apply(_back);

            _circles = new RawImage[SlotCount];
            _icons = new RawImage[SlotCount];
            _rings = new RawImage[SlotCount];
            _keys = new Text[SlotCount];
            _counts = new Text[SlotCount];
            _spellTexts = new Text[SlotCount];

            for (int slot = 0; slot < SlotCount; slot++)
            {
                _circles[slot] = UWUiKit.CreateRawImage(rootRect, "Slot " + (slot + 1), true);
                UWPixelArtUI.Apply(_circles[slot]);

                _icons[slot] = UWUiKit.CreateRawImage(rootRect, "Icon");
                UWIconPalette.ApplySmooth(_icons[slot]);

                _spellTexts[slot] = UWUiKit.CreateText(rootRect, "Spell runes", TextAnchor.MiddleCenter, Color.white);

                _rings[slot] = UWUiKit.CreateRawImage(rootRect, "Drawn");

                _keys[slot] = UWUiKit.CreateText(rootRect, "Key", TextAnchor.UpperLeft, s_key);
                _keys[slot].text = ((slot + 1) % 10).ToString();

                _counts[slot] = UWUiKit.CreateText(rootRect, "Count", TextAnchor.LowerRight, Color.white);
            }

            _padRing = UWUiKit.CreateRawImage(rootRect, "Gamepad slot");
            _padPrevious = UWUiKit.CreateRawImage(rootRect, "Gamepad previous slot");
            _padNext = UWUiKit.CreateRawImage(rootRect, "Gamepad next slot");
            _padUse = UWUiKit.CreateRawImage(rootRect, "Gamepad use slot");

            _linkIcon = UWUiKit.CreateRawImage(rootRect, "Dragged link");
            UWIconPalette.ApplySmooth(_linkIcon);
            _linkText = UWUiKit.CreateText(rootRect, "Dragged spell", TextAnchor.MiddleCenter, Color.white);
        }
    }
}
