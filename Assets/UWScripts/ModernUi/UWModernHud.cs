using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S HUD AND GAME MENU (an own modern interface, more a modern MMORPG UI, backgrounds and frames out of
    /// the original graphics where possible). The classic frame is off in the modern scheme
    /// (UWGameUI.Update), and with it the weapon, the flasks, the power gem, the active spells and
    /// the message scroll; their STATE keeps running (UWCharacter, UWMessageLog). This class draws
    /// them again on a full-screen canvas of its own:
    ///
    ///   - the drawn weapon, from the same frames and Weapons.dat offsets as the classic view, the
    ///     original's 172 x 112 viewport mapped onto the screen (WeaponScale; UWModernWeaponView);
    ///   - bottom left the two flasks with their values and the power gem between them, standing
    ///     free on the original's stone shelf (UWModernHudArt.BuildShelf;
    ///     UWModernVitals), and the stone shelf as a deco panel (UWModernStoneShelf);
    ///   - top left the active spells (SPELLS.GR through the palette shader, as on the classic shelf;
    ///     UWModernActiveSpells);
    ///   - top centre the heading, sixteen points as the compass needle has (UWModernHeadingStrip),
    ///     the original's compass (UWModernCompass) and the rune hollow (UWModernRuneHollow);
    ///   - above the flasks the last five messages, colour codes stripped, [MORE] while the game
    ///     waits for a page (UWModernMessageBox, the original's scroll UWModernScroll), the parts'
    ///     backs (UWModernPartBacks);
    ///   - the crosshair with the name of what it is on (UWModernWorldInput.CrosshairTargetName;
    ///     UWModernCrosshair), the view's pictures (UWModernViewPicture);
    ///   - the original's stats and character pages (UWModernStatsPage, UWModernInventoryPage) and
    ///     the Classic Wide frame (UWModernClassicFrame).
    ///
    /// The images keep the original pixels at an integer scale (PixelScale).
    ///
    /// THE GAME MENU (Escape, F1, the Ctrl shortcuts) is UWModernGameMenu: the HUD owns it and drives it - its pad
    /// stepping first in Update, its pages on the kit in LateUpdate.
    ///
    /// Each piece is a part (IUWModernPart, UWModernPart) this component builds onto its canvas in the order the images lie
    /// in (Build) and lays out every frame in a fixed order (LateUpdate); the clicks on them are
    /// UWModernHudInput's.
    /// </summary>
    public class UWModernHud : UWSceneBehaviour
    {
        /// <summary>The game menu (UWModernGameMenu), made with the HUD.</summary>
        public UWModernGameMenu Menu { get; private set; }

        /// <summary>The game menu is open (UWModernGameMenu.IsOpen) - for UWModernUi.IsMenuOpen and the
        /// HUD's own parts; the bags ask UWModernUi.</summary>
        public bool IsOpen => Menu != null && Menu.IsOpen;

        /// <summary>The scene's control scheme, found in Start - for the game menu and the HUD's parts. The game is
        /// asked through UWModernUi.Session.</summary>
        internal UWControlScheme Scheme => _scheme;

        /// <summary>Whether the HUD is on screen: the modern scheme, no conversation, no screen menu
        /// or cutscene over it. The bags (UWModernBags) show with it.</summary>
        public bool IsShowing => Modern.IsActive && Modern.Session != null && Modern.Data != null && !IsCovered() && !Modern.IsConversationOpen;

        /// <summary>A conversation in the modern scheme (UWModernConversation): the HUD hides, the bags
        /// and the character panel stay for the trade.</summary>
        public bool IsTalking => Modern.IsActive && Modern.Session != null && Modern.Data != null && !IsCovered() && Modern.IsConversationOpen;

        /// <summary>How large the weapon is drawn against the screen: 1 maps the original's viewport
        /// height (112 rows) onto the screen height.</summary>
        [SerializeField]
        private float _weaponScale = 0.8f;

        /// <summary>Where the message box starts above the flasks (screen pixels from the bottom) -
        /// the rune panel (UWModernRunePanel) reaches down to here at most (UWModernMessageBox).</summary>
        public float LeftColumnBottom => _messages != null ? _messages.LeftColumnBottom : 0f;

        /// <summary>A text wrapped as the message box shows it, null without a box laid out yet.</summary>
        public List<string> WrapForBox(string text)
        {
            return _messages != null ? _messages.WrapForBox(text) : null;
        }

        private UWControlScheme _scheme;

        private Canvas _canvas;

        private float _pixelScale = -1f;

        // ------------------------------------------------- The parts (made in Build)

        private UWModernWeaponView _weapon;

        private UWModernStoneShelf _stoneShelf;

        private UWModernPartBacks _backs;

        private UWModernMessageBox _messages;

        private UWModernVitals _vitals;

        private UWModernRuneHollow _runeHollow;

        private UWModernActiveSpells _spells;

        private UWModernHeadingStrip _heading;

        private UWModernCompass _compass;

        /// <summary>The original's stats panel (UWModernLayout.IsStatsPanelShown).</summary>
        private UWModernStatsPage _stats;

        /// <summary>The original's character panel with its inventory (UWModernLayout.IsCharacterPageShown).</summary>
        private UWModernInventoryPage _inventoryPage;

        /// <summary>The character page, null until Build (UWModernUi.InventoryPage).</summary>
        public UWModernInventoryPage InventoryPage => _inventoryPage;

        private UWModernScroll _scroll;

        /// <summary>The Classic Wide frame (UWModernClassicFrame), on a canvas of its own under this one.</summary>
        private UWModernClassicFrame _classicFrame;

        private UWModernCrosshair _crosshair;

        private UWModernViewPicture _picture;

        /// <summary>What a click on the parts does (UWModernHudInput).</summary>
        private UWModernHudInput _input;

        /// <summary>Each part's images in a stretched, empty group of its own under the canvas, in the order the images lie in:
        /// every image keeps its anchors and its place.</summary>
        private static Transform Group(Transform root, string name)
        {
            return UWUiKit.CreateStretchedGroup(root, name);
        }

        private void Awake()
        {
            Menu = new UWModernGameMenu(this);
        }

        private void OnDestroy()
        {
            Menu.ReleaseHolds();
            Menu.Dispose();

            if (_vitals != null)
                _vitals.Release();

            _scroll?.Release();
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.ModernSaveName, () => Menu.IsTypingName);
            JoinInput(UWInputLayer.ModernMenu, () => Menu.IsOpen);
            JoinInput(UWInputLayer.ModernChain, () => Modern.HasClosable);
            JoinInput(UWInputLayer.ModernPlay, () => Modern.IsActive);
            JoinPointer(UWPointerLayer.ModernMenu, at => Menu.IsOpen);
            JoinPointer(UWPointerLayer.InventoryPage, at => _inventoryPage != null && _inventoryPage.Contains(at));
            JoinPointer(UWPointerLayer.HudParts, at => IsShowing && IsOverParts(at));
        }

        private void Start()
        {
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        // ------------------------------------------------- The HUD

        private bool IsCovered()
        {
            UWIntroPlayer intro = Scene.IntroPlayer;

            // The big map covers the screen as in the original (UWGameUI shows it on the classic frame).
            return Scene.IsScreenMenuOpen || (intro != null && intro.IsPlaying) || Modern.IsMapOpen;
        }

        /// <summary>The menu's pad stepping, the right button's pointer switch, then the parts' clicks
        /// (UWModernHudInput) - in this order, as before the split.</summary>
        private void Update()
        {
            Menu.StepByPad();

            // H HIDES THE INTERFACE (UWInterfaceHide) where the world fills the screen - not
            // in Classic Wide, whose view is the frame's hole; whatever wants the interface brings it back. For both games.
            bool canHide = Modern.IsActive && !Modern.Layout.IsClassic;
            bool wanted = !canHide || IsOpen || IsCovered() || Modern.IsConversationOpen || Modern.Pointer.IsFree
                || Modern.Layout.IsEditing || Input.IsTextEntryActive || (Input.Contexts & UWInterfaceHide.WantingContexts) != 0
                || (Modern.Session != null && Modern.Session.Messages.IsPromptActive);

            Modern.InterfaceHide.Release(wanted);

            // Performed: the pad's menu button held (H performs on its press).
            if (!wanted && Input.Performed(UWDataImport.UWData.UWAct.ModernHideUi))
                Modern.InterfaceHide.Toggle();

            // The right button switches the pointer (UWModernPointer) - not under the menu.
            if (Modern.Session != null)
                Modern.Pointer.Tick(IsShowing && !IsOpen && !Input.IsTextEntryActive);

            // Made with the parts (Build); until then no part takes a click.
            if (_input != null && Modern.Session != null)
                _input.Update();
        }

        /// <summary>
        /// THE PARTS' ORDER, fixed here: what a part reads of another is that part's rect of THIS frame
        /// where it comes earlier, of the last frame where it comes later -
        ///   - the heading strip reads the compass's rect of the last frame (the compass comes after);
        ///   - the compass, then the heading's text gives way to it (UWModernHeadingStrip.AfterCompass);
        ///   - the rune hollow stands beside this frame's compass, or under this frame's heading;
        ///   - the messages keep beside the rune panel's rect (UWModernRunePanel, its own component);
        ///   - the backs lie on the rects every part reported before them this frame;
        ///   - the crosshair last, over everything but the view's pictures' own canvas.
        /// </summary>
        private void LateUpdate()
        {
            bool modern = Modern.IsActive && Modern.Session != null && Modern.Data != null;

            // Leaving the modern scheme (Shift+F2) or a screen menu taking over closes the menu.
            if (IsOpen && (!modern || IsCovered()))
                Menu.CloseMenu();

            // The menu's pages on the kit, whenever a page is open, as OnGUI drew them.
            Menu.LateUpdate();

            bool show = modern && !IsCovered() && !Modern.IsConversationOpen && !Modern.InterfaceHide.IsHidden;

            if (!show)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                // The original's character page stays for the trade in a conversation; its canvas is its own.
                if (_inventoryPage != null)
                {
                    // The scale of now, not the one before the conversation (a window made
                    // narrower in a conversation would leave the page at its old size; _pixelScale follows only outside).
                    if (IsTalking)
                        _inventoryPage.Update(Modern.PixelScale);
                    else
                        _inventoryPage.Hide();
                }

                // The classic frame stays in a conversation, as the original's does.
                if (_classicFrame != null)
                    _classicFrame.Tick(IsTalking);

                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;

            ApplyPixelScale();

            if (_classicFrame != null)
                _classicFrame.Tick(true);

            _weapon.WeaponScale = _weaponScale;

            _weapon.Update(_pixelScale);

            _vitals.Update(_pixelScale);

            _spells.Update(_pixelScale);

            _heading.Update(_pixelScale);

            UpdateCompass();

            _runeHollow.Update(_pixelScale);

            _stats?.Update(_pixelScale);

            _inventoryPage?.Update(_pixelScale);

            _messages.Update(_pixelScale);

            _stoneShelf.Update(_pixelScale);

            _backs.Update(_pixelScale);

            _picture.Update(_pixelScale);

            _crosshair.Update(_pixelScale);
        }

        /// <summary>
        /// The canvas and the parts on it, in the order their images lie (each part's Build appends
        /// its own): the weapon, the stone shelf under everything else so things can stand on it, the
        /// backs before the art they lie under, the messages, the vitals' shelf, the rune hollow, the
        /// flasks and the gem, the active spells, the heading strip, the compass, the stats page, the
        /// scroll, the crosshair - the order of the single build method before the split. The
        /// character page and the Classic Wide frame have canvases of their own under the HUD.
        /// </summary>
        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern HUD", UWUiSorting.ModernHud);

            Transform root = _canvas.transform;

            // The original's compass as an element of its own (UWModernCompass), and its message
            // scroll in the messages' place (UWModernScroll).
            _compass = new UWModernCompass(Modern);
            _scroll = new UWModernScroll(Modern);
            _weapon = new UWModernWeaponView(this);
            _stoneShelf = new UWModernStoneShelf(this);
            _messages = new UWModernMessageBox(this, _scroll);
            _backs = new UWModernPartBacks(this, _messages);
            _vitals = new UWModernVitals(this);
            _heading = new UWModernHeadingStrip(this, _compass);
            _runeHollow = new UWModernRuneHollow(this, _compass, _heading);
            _spells = new UWModernActiveSpells(this);
            _crosshair = new UWModernCrosshair(this);
            _picture = new UWModernViewPicture(this);

            _weapon.Build(Group(root, "Weapon part"));
            _stoneShelf.Build(Group(root, "Stone shelf part"));
            _backs.Build(Group(root, "Backs part"));
            _messages.Build(Group(root, "Messages part"));
            _vitals.Build(Group(root, "Vitals shelf part"));
            _runeHollow.Build(Group(root, "Rune hollow part"));
            _vitals.BuildFlasks(Group(root, "Vitals flasks part"));
            _heading.Build(Group(root, "Heading part"));

            _compass.Build(Group(root, "Compass part"));
            // The active spells over the heading strip and the compass (moved left
            // of the minimap and the character panel they would go under the gargoyle, which stays where it is).
            _spells.Build(Group(root, "Active spells part"));
            _stats = new UWModernStatsPage(Modern);
            _stats.Build(Group(root, "Stats page part"));
            _inventoryPage = new UWModernInventoryPage(Modern);
            _inventoryPage.Build(transform);
            _scroll.Build(Group(root, "Scroll part"));

            GameObject frame = new GameObject("Classic wide");
            frame.transform.SetParent(transform, false);
            _classicFrame = Scene.Add<UWModernClassicFrame>(frame);
            _classicFrame.Init();

            _crosshair.Build(Group(root, "Crosshair part"));
            _picture.Build(Group(root, "View picture part"));

            _input = new UWModernHudInput(this, _spells, _heading, _compass, _runeHollow, _stats);
        }

        /// <summary>The integer scale of the original images and the sizes that follow from it -
        /// set again only when the screen height changes (each part's OnPixelScale).</summary>
        private void ApplyPixelScale()
        {
            float scale = Modern.PixelScale;

            if (scale == _pixelScale)
                return;

            _pixelScale = scale;

            _messages.OnPixelScale(scale);
            _vitals.OnPixelScale(scale);
            _heading.OnPixelScale(scale);
            _crosshair.OnPixelScale(scale);
            _spells.OnPixelScale(scale);
        }

        /// <summary>The original's compass, and the heading's text giving way to it while it shows.</summary>
        private void UpdateCompass()
        {
            if (_compass == null)
                return;

            _compass.Update(_pixelScale);

            _heading.AfterCompass();
        }

        /// <summary>A flask of the HUD lies under the point.</summary>
        internal bool IsOverFlask(Vector2 pointer) => _vitals != null && _vitals.Covers(pointer);

        /// <summary>Whether a screen point lies on an active spell (UWModernPointer: the right button
        /// ends it there instead of switching the pointer) - or on the heading, the compass, the rune
        /// hollow, a flask or the original's stats page, which count as interface the same way
        /// (UWModernUi.IsOverUi).</summary>
        private bool IsOverParts(Vector2 pointer)
        {
            return (_spells != null && _spells.SpellAt(pointer) >= 0) || (_heading != null && _heading.ScreenRect.Contains(pointer))
                || (_compass != null && _compass.ScreenRect.Contains(pointer))
                || (_runeHollow != null && _runeHollow.ScreenRect.Contains(pointer))
                || IsOverFlask(pointer)
                || (_stats != null && _stats.ScreenRect.Contains(pointer));
        }
    }
}
