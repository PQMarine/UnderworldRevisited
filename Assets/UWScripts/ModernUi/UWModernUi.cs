using System;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN UI'S ROOT: the questions every modern part asks, each with one home here.
    ///
    ///   - THE SCALE: screen pixels per original pixel and the text size that goes with it.
    ///   - THE GATE: whether the modern HUD is on the screen (IsShowing), in a conversation
    ///     (IsTalking), its game menu open (IsMenuOpen) - the HUD component keeps the scene's parts it
    ///     asks; the parts and panels ask here.
    ///   - THE POINTER GATE of the HUD's own buttons (HudTakesPointer).
    ///   - IsOverUi: whether a screen point lies on a window of the modern UI (the right button uses there instead of switching, the world takes no click there,
    ///     Shift does not toggle the slow walk there - UWPlayerInput).
    ///   - THE CLOSABLE CHAIN for Escape and the gamepad's B, in one order (IUWModernClosable).
    ///   - THE WINDOWS AND THEIR PARTS (Bags, Panel, Hud ...), the layout they stand in (Layout) and the
    ///     pointer they share (Pointer).
    ///
    /// ONE FOR THE PROGRAM, with the scene's objects (UWSceneObjects.Modern), not a component: the parts stay
    /// components and plain classes, added in order (UWGameUI.Start), so nothing here moves an update or a canvas.
    /// </summary>
    public sealed class UWModernUi
    {
        private UWInput Input => _scene.Input;

        private readonly UWSceneObjects _scene;

        public UWModernUi(UWSceneObjects scene)
        {
            _scene = scene;
            Pointer = new UWModernPointer(scene);
            Layout = new UWModernLayout(this, scene.Settings);
            ClassicPlus = new UWModernClassicPlus(this, scene.Settings);
            ClassicArea = new UWModernClassicArea(this, scene.Settings);
            ScrollSize = new UWModernScrollSize(this, scene.Settings);

            _pendingSpell = new Closable(
                () => Session != null && Session.World.IsSpellAiming,
                () => Session.World.CancelSpellAim());

            _bagsUse = new Closable(
                () => Bags != null && Bags.IsUsing,
                () => Bags.CancelUse());

            _closables = new Func<IUWModernClosable>[]
            {
                () => _pendingSpell,
                () => _bagsUse,
                () => Bags,
                () => Panel,
                () => Runes
            };

            Canvas.willRenderCanvases += ApplyFonts;
        }

        // ------------------------------------------------- What belongs to it

        /// <summary>The pointer of the modern scheme, free or locked.</summary>
        public UWModernPointer Pointer { get; }

        /// <summary>The preset in force and where the parts stand.</summary>
        public UWModernLayout Layout { get; }

        /// <summary>The Classic Modular preset's looks.</summary>
        public UWModernClassicPlus ClassicPlus { get; }

        /// <summary>The Classic Wide frame's places and the page in its panel.</summary>
        public UWModernClassicArea ClassicArea { get; }

        /// <summary>How large the message scroll is.</summary>
        public UWModernScrollSize ScrollSize { get; }

        // ------------------------------------------------- The windows

        private UWModernHud _hud;
        private UWModernBags _bags;
        private UWModernPanel _panel;
        private UWModernRunePanel _runes;
        private UWModernActionBar _actionBar;
        private UWModernMinimap _minimap;
        private UWModernConversation _conversation;
        private UWModernQuestion _question;
        private UWModernCombatLog _combatLog;
        private UWModernLayoutEditor _layoutEditor;
        private UWModernClassicFrame _classicFrame;

        // EACH WINDOW FROM THE MOMENT IT IS ADDED TO THE SCENE UNTIL IT IS DESTROYED, null before and after. Also while its
        // object is switched off (noclip), unlike the scene's services: a window keeps what it holds.

        public UWModernHud Hud => There(_hud);

        public UWModernBags Bags => There(_bags);

        /// <summary>The interface hidden with H.</summary>
        public UWInterfaceHide InterfaceHide { get; } = new UWInterfaceHide();

        public UWModernPanel Panel => There(_panel);

        public UWModernRunePanel Runes => There(_runes);

        public UWModernActionBar ActionBar => There(_actionBar);

        public UWModernMinimap Minimap => There(_minimap);

        public UWModernConversation Conversation => There(_conversation);

        public UWModernQuestion Question => There(_question);

        public UWModernCombatLog CombatLog => There(_combatLog);

        public UWModernLayoutEditor LayoutEditor => There(_layoutEditor);

        public UWModernClassicFrame ClassicFrame => There(_classicFrame);

        /// <summary>The original's character page, null until the HUD built its parts.</summary>
        public UWModernInventoryPage InventoryPage
        {
            get
            {
                UWModernHud hud = Hud;

                return hud != null ? hud.InventoryPage : null;
            }
        }

        /// <summary>A window takes its place (UWSceneObjects only).</summary>
        public void Keep(UWSceneBehaviour component)
        {
            switch (component)
            {
                case UWModernHud hud: _hud = hud; break;
                case UWModernBags bags: _bags = bags; break;
                case UWModernPanel panel: _panel = panel; break;
                case UWModernRunePanel runes: _runes = runes; break;
                case UWModernActionBar actionBar: _actionBar = actionBar; break;
                case UWModernMinimap minimap: _minimap = minimap; break;
                case UWModernConversation conversation: _conversation = conversation; break;
                case UWModernQuestion question: _question = question; break;
                case UWModernCombatLog combatLog: _combatLog = combatLog; break;
                case UWModernLayoutEditor layoutEditor: _layoutEditor = layoutEditor; break;
                case UWModernClassicFrame classicFrame: _classicFrame = classicFrame; break;
            }
        }

        /// <summary>A destroyed window compares equal to null; the callers get the plain one.</summary>
        private static T There<T>(T window) where T : Component
        {
            return window != null ? window : null;
        }

        // ------------------------------------------------- What the windows answer, without them too

        /// <summary>The bags' menu has the keys and the mouse (UWModernBags.IsMenuOpen).</summary>
        public bool IsBagMenuOpen
        {
            get
            {
                UWModernBags bags = Bags;

                return bags != null && bags.IsMenuOpen;
            }
        }

        /// <summary>The bags' split box has the keys (UWModernBags.IsSplitting).</summary>
        public bool IsBagSplitOpen
        {
            get
            {
                UWModernBags bags = Bags;

                return bags != null && bags.IsSplitting;
            }
        }

        /// <summary>The question box takes the mouse (UWModernQuestion.IsBlocking).</summary>
        public bool IsQuestionBlocking
        {
            get
            {
                UWModernQuestion question = Question;

                return question != null && question.IsBlocking;
            }
        }

        /// <summary>Whether the character panel holds the help (its Help tab takes Tab and draws the help): in the
        /// modern scheme, but not in Classic Wide, where the frame's panel is the original's and the
        /// help window takes Tab itself.</summary>
        public bool PanelHoldsHelp => IsActive && Panel != null && !Layout.IsClassic;

        /// <summary>Whether the combat log's window is offered at all (UWModernCombatLog): the combat log on, the modern
        /// scheme.</summary>
        public bool OffersCombatLog => _scene.Program.CombatLogOn && IsActive;

        /// <summary>
        /// THE RUNE BAG'S WINDOW: the rune panel on its Runes tab.
        /// </summary>
        public void OpenRunes()
        {
            UWModernRunePanel runes = Runes;

            if (runes != null)
                runes.Open(UWModernRunePanel.TabEnum.Runes);
        }

        /// <summary>The action bar and the open bags as they stand into UWHelpNotes, for saving.</summary>
        public void CaptureForSave()
        {
            UWModernActionBar actionBar = ActionBar;
            UWModernBags bags = Bags;

            if (actionBar != null)
                actionBar.CaptureSlots();

            if (bags != null)
                bags.OpenBags.Capture();
        }

        /// <summary>
        /// Whether the spell could be cast now, and if not why: UWSpellCasting.CanCast with the
        /// character's bag, level and whole mana. The skill check still decides. Without the game's data a rune
        /// counts as missing, without a character the circle is none. The action bar greys a slot short of
        /// Ok; the rune panel shows Ok and NotEnoughMana as castable.
        /// </summary>
        public UWSpellCasting.CastCheckEnum CastCheck(int sequence)
        {
            return Session != null && Session.Magic != null ? Session.Magic.CastCheck(sequence)
                : UWSpellCasting.CastCheckEnum.RuneMissing;
        }

        /// <summary>The spell's picture for the rune panel's list and the action bar - a lasting spell's in SPELLS.GR, a
        /// projectile's missile, else null - as the running game keeps them (IUWModernMagic.SpellPicture).</summary>
        public UWTexture SpellPicture(int sequence)
        {
            return Session != null && Session.Magic != null && Data != null ? Session.Magic.SpellPicture(sequence) : null;
        }

        /// <summary>A text wrapped as the message box shows it (UWModernMessageBox.WrapForBox), null without a box laid out
        /// yet.</summary>
        public System.Collections.Generic.List<string> WrapForBox(string text)
        {
            UWModernHud hud = Hud;

            return hud != null ? hud.WrapForBox(text) : null;
        }

        /// <summary>A part's back as chosen; Classic Modular brings none (UWModernClassicPlus).</summary>
        public UWModernBacks.Back BackOf(UWModernLayout.ElementEnum element)
        {
            return ClassicPlus.IsActive ? UWModernBacks.None : UWModernBacks.Chosen(_scene.Settings, element);
        }

        // ------------------------------------------------- The font

        /// <summary>The face chosen: in Classic Wide the font key's (F,
        /// UWTextLabel.UseModernFont), as on the classic screen; else the
        /// modern interface's font of the Interface window.</summary>
        public UWUiFonts.FaceEnum FontFace => Layout.IsClassic
            ? (UWTextLabel.UseModernFont ? UWUiFonts.FaceEnum.Modern : UWUiFonts.FaceEnum.Original)
            : _scene.Settings.InterfaceFont == 1 ? UWUiFonts.FaceEnum.Original : UWUiFonts.FaceEnum.Modern;

        /// <summary>The running game's small font, for the original face; null without data.</summary>
        private UWFont OriginalFont
            => Data != null && Data.GameData.Fonts != null ? Data.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;

        private void ApplyFonts()
        {
            UWUiFonts.Apply(FontFace, OriginalFont);
        }

        /// <summary>Gives a text at once the font it gets, for a part that measures it in the same frame
        /// (UWUiFonts.ApplyNow).</summary>
        public void ApplyFont(UnityEngine.UI.Text text)
        {
            UWUiFonts.ApplyNow(text, FontFace, OriginalFont);
        }

        // ------------------------------------------------- The running game

        /// <summary>
        /// THE RUNNING GAME AS THE MODERN WINDOWS SEE IT (IUWModernSession, Docs/UW2-PLAN.md "The modern interface
        /// for UW2: one interface, two hosts"): set by the game's screen as it is made, null without a running game. The windows
        /// ask through it instead of reaching for a game's components.
        /// </summary>
        public IUWModernSession Session { get; private set; }

        /// <summary>A game's screen shows its session, with the layout and the preset kept for its game.</summary>
        public void Show(IUWModernSession session, UWGame game)
        {
            Session = session;
            _scene.Settings.UseLayoutOf(game);
        }

        /// <summary>The game's screen goes: no running game for the windows.</summary>
        public void Leave()
        {
            Session = null;
        }

        /// <summary>The running game's inventory model (Session.Inventory.Model), null without a game or a
        /// character.</summary>
        public UWInventoryModel Inventory
            => Session != null && Session.Inventory != null ? Session.Inventory.Model : null;

        /// <summary>The running game's data (Session.Data), null without a game or before
        /// its data is read.</summary>
        public UWDataImport.DataImport Data => Session != null ? Session.Data : null;

        /// <summary>How the running game's pictures are filtered, for the windows' Unity textures (Session.Filter through
        /// UWTextureFilter.ToUnity), Point without a game.</summary>
        public FilterMode Filter => Session != null ? UWTextureFilter.ToUnity(Session.Filter) : FilterMode.Point;

        /// <summary>The big map lies open (Session.World.IsMapOpen).</summary>
        public bool IsMapOpen => Session != null && Session.World.IsMapOpen;

        /// <summary>A conversation runs (Session.World.IsConversationOpen).</summary>
        public bool IsConversationOpen => Session != null && Session.World.IsConversationOpen;

        /// <summary>A spell waits for its target or aim (Session.World.IsSpellAiming).</summary>
        public bool IsSpellWaiting => Session != null && Session.World.IsSpellAiming;

        // ------------------------------------------------- The scale

        /// <summary>Screen rows per original pixel step of the HUD images: the integer scale is the
        /// screen height divided by this.</summary>
        private const float PixelScaleRows = 270f;

        /// <summary>Original pixels the bottom row needs across: the shelf (4 + 106), the action bar
        /// (196), the backpack with the panel's handle (86 + 9 + margins) and the gaps.</summary>
        private const float BottomRowWidth = 425f;

        /// <summary>
        /// The scale the screen gives: one original pixel per 270 rows, but no
        /// more than lets the bottom row fit across - so a 4:3 or 5:4 screen gets a smaller one than a
        /// wide screen of the same height.
        /// </summary>
        public static float AutoPixelScale => Mathf.Max(1f, Mathf.Min(Screen.height / PixelScaleRows, Screen.width / BottomRowWidth));

        /// <summary>
        /// THE MODERN UI'S SCALE - screen pixels per original pixel, for the HUD, the bags, the
        /// character panel, the minimap and the action bar alike: the automatic one times the
        /// player's choice in the game menu (UWUserSettings.ModernUiPercent, 50 to 200 %). FREE, not
        /// only whole numbers: the pictures go through the pixel-art shaders (UWPixelArtUI,
        /// UWIconPalette.ApplySmooth), which keep every texel a hard square at any scale.
        /// </summary>
        public float PixelScale => AutoPixelScale * (UiPercent / 100f);

        /// <summary>The chosen size, 100 when none was chosen.</summary>
        public int UiPercent
        {
            get
            {
                int percent = _scene.Settings.ModernUiPercent;

                return percent <= 0 ? 100 : Mathf.Clamp(percent, MinUiPercent, MaxUiPercent);
            }
        }

        public const int MinUiPercent = 50;

        public const int MaxUiPercent = 200;

        public const int UiPercentStep = 10;

        /// <summary>The UI size in percent of the automatic one - the layout editor's - and +.</summary>
        public void SetUiPercent(int percent)
        {
            _scene.Settings.ModernUiPercent = Mathf.Clamp(percent, MinUiPercent, MaxUiPercent);
            _scene.Settings.Save();
        }

        /// <summary>The text size that goes with the scale - 20 at 1080 lines, as before.</summary>
        public int FontSize => Mathf.Max(10, Mathf.RoundToInt(5f * PixelScale));

        // ------------------------------------------------- The gate

        /// <summary>The modern scheme is the one in force (UWControlScheme), whatever shows: the one
        /// gate of the modern parts. The game logic does not ask here; it asks the scheme in force (UWSceneObjects.UiScheme).</summary>
        public bool IsActive => _scene.IsModernScheme;

        /// <summary>The modern HUD is on the screen (UWModernHud.IsShowing): the modern scheme, no
        /// conversation, no screen menu or cutscene over it. False without a HUD.</summary>
        public bool IsShowing => Hud != null && Hud.IsShowing;

        /// <summary>A conversation in the modern scheme (UWModernHud.IsTalking): the HUD hides, the
        /// bags and the character panel stay for the trade. False without a HUD.</summary>
        public bool IsTalking => Hud != null && Hud.IsTalking;

        /// <summary>Shown or talking - where the bags and the character panel show.</summary>
        public bool IsShowingOrTalking => Hud != null && (Hud.IsShowing || Hud.IsTalking);

        /// <summary>The game menu is open (UWModernGameMenu.IsOpen), the layout editor included.
        /// False without a HUD.</summary>
        public bool IsMenuOpen => Hud != null && Hud.IsOpen;

        /// <summary>The game menu, null without a HUD.</summary>
        public UWModernGameMenu Menu => Hud != null ? Hud.Menu : null;

        /// <summary>The HUD takes the game's keys and buttons: shown, its menu shut, nothing typed.</summary>
        public bool HudTakesInput => IsShowing && !IsMenuOpen && !Input.IsTextEntryActive;

        /// <summary>
        /// THE POINTER GATE of the HUD's own buttons - the active spells, the heading's and the
        /// compass's status click, the compass disc's arrows, the rune hollow: the HUD takes input (HudTakesInput), the pointer is free (UWModernPointer),
        /// a mouse is there, the HUD's control scheme has its controls and no window lies over the parts there. pointer is the mouse.
        /// hud is the HUD asking (the one of the scene).
        /// </summary>
        public bool HudTakesPointer(UWModernHud hud, out Vector2 pointer, out UWControls controls)
        {
            pointer = Vector2.zero;
            controls = null;

            UWModernHud activeHud = hud;

            if (activeHud == null || !activeHud.IsShowing || activeHud.IsOpen || Input.IsTextEntryActive || !Pointer.IsFree
                || !Input.Pointer.HasMouse || activeHud.Scheme == null || activeHud.Scheme.Controls == null
                || !_scene.PointerLayers.Reaches(UWPointerLayer.HudParts))
                return false;

            pointer = Input.Pointer.Position;
            controls = activeHud.Scheme.Controls;

            return true;
        }

        /// <summary>
        /// THE POINTER GATE OF THE KIT'S WINDOWS: the setup bar and the windows
        /// (UWKitRows) take their clicks here, as the HUD's buttons at HudTakesPointer: a
        /// mouse is there and the pointer is not in the modern look mode (UWPointer.IsLookLocked). pointer is UWPointer's position (screen pixels,
        /// y up): ours in the game, the pad's where it placed the free pointer and was used last, else the
        /// system's. The presses are UWPointer's left button - the pad's A presses its own mouse's, so they
        /// arrive there as well.
        /// </summary>
        public bool WindowTakesPointer(out Vector2 pointer)
        {
            pointer = Vector2.zero;

            if (!Input.Pointer.HasMouse || Input.Pointer.IsLookLocked)
                return false;

            pointer = Input.Pointer.Position;

            return true;
        }

        // ------------------------------------------------- Over the UI

        /// <summary>Whether a window lies at a screen point (UWPointerLayers) - there the right button
        /// uses instead of switching (UWModernPointer), the world takes no click (UWModernWorldInput,
        /// UWAttackPortUw1's aim), Shift does not toggle the slow walk (UWPlayerInput), the pad's stick
        /// scrolls (UWGamepadPointer).</summary>
        public bool IsOverUi(Vector2 pointer)
        {
            return _scene.PointerLayers.At(pointer.x, pointer.y) != null;
        }

        // ------------------------------------------------- The closable chain

        /// <summary>A link of the chain that is no part of its own: a test and what closes it.</summary>
        private sealed class Closable : IUWModernClosable
        {
            private readonly Func<bool> _isClosable;

            private readonly Action _close;

            public Closable(Func<bool> isClosable, Action close)
            {
                _isClosable = isClosable;
                _close = close;
            }

            public bool IsClosable => _isClosable();

            public void Close()
            {
                _close();
            }
        }

        /// <summary>A spell waiting for its target or aim lets go (IUWModernWorld.CancelSpellAim).</summary>
        private readonly IUWModernClosable _pendingSpell;

        /// <summary>The bags' use mode ends (UWModernBags.CancelUse).</summary>
        private readonly IUWModernClosable _bagsUse;

        /// <summary>
        /// THE ORDER ESCAPE AND THE PAD'S B CLOSE THINGS IN, before the game menu (UWGameUI's
        /// routing): first a waiting spell lets go, then the bags' use mode ends, the bags close, the
        /// character panel (UWModernPanel; a pinned one only leaves its Help tab), the rune panel
        /// (UWModernRunePanel; not pinned, not the tablet alone) - the two docked panels are links
        /// themselves (UWModernDockedPanel), and so are the bags (UWModernBags).
        /// Each entry finds its link as the scene has it.
        /// </summary>
        private readonly Func<IUWModernClosable>[] _closables;

        /// <summary>The link of an entry, null where the scene has none (a destroyed component counts
        /// as none, as Unity's own test says).</summary>
        private static IUWModernClosable Link(Func<IUWModernClosable> entry)
        {
            IUWModernClosable link = entry();

            return link is UnityEngine.Object unityObject && unityObject == null ? null : link;
        }

        /// <summary>Whether anything of the chain has something to close.</summary>
        public bool HasClosable
        {
            get
            {
                foreach (Func<IUWModernClosable> entry in _closables)
                {
                    IUWModernClosable link = Link(entry);

                    if (link != null && link.IsClosable)
                        return true;
                }

                return false;
            }
        }

        /// <summary>Closes the first link of the chain with something to close; false when none has.</summary>
        public bool CloseNext()
        {
            foreach (Func<IUWModernClosable> entry in _closables)
            {
                IUWModernClosable link = Link(entry);

                if (link == null || !link.IsClosable)
                    continue;

                link.Close();
                return true;
            }

            return false;
        }
    }
}
