using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The classic original HUD's owner and the game's interface root: the canvas with the frame
    /// and its bars, Init/Start/Update, the keys both schemes route here, and one object per concern:
    /// the classic HUD parts (UWClassicHud: Runes, Map, Panel,
    /// Compass, Inventory, Options, Pictures, MessageLog, Conversation, Commands, the dragons, the
    /// paper doll and the flasks), the classic screen's fit (UWClassicScreen), the view camera
    /// (UWViewportCamera), the pointer zones (UWPointerZones), the pointer's picture
    /// (UWPointerCursor), the weapon sway (UWWeaponSway), the
    /// save, load and quit flows (UWSessionSaves).
    ///
    /// Runs on a UGUI canvas built at runtime (Image components under a
    /// CanvasScaler with a fixed reference resolution of 320x200 - exactly the original resolution of
    /// UW1) instead of OnGUI/IMGUI. Every original pixel coordinate is thereby taken over unchanged
    /// as a RectTransform position - the CanvasScaler scales and centres automatically.
    /// IMGUI would be impractical for everything else the interface needs (inventory drag&amp;drop,
    /// rune shelf): no editor visibility, no hover/drag support.
    ///
    /// The pointer zone logic (UWPointerZones) independently stays in real
    /// screen pixels, since it evaluates the real mouse position - see UWClassicScreen.
    ///
    /// The sections - UWHudInventory, UWHudMessageLog, UWHudPanel, UWHudRunes, UWHudMap, UWHudPictures,
    /// UWHudCompass, UWHudOptions, UWHudConversation - are one object each, created on first use
    /// through their accessor (UWClassicHud's; the accessors here forward). The sections reach
    /// the shared services through their owner (_ui: game data, frame, character, interaction,
    /// inventory, filter mode) and one another through the accessors; the Inspector fields stay on
    /// this MonoBehaviour so that scene values survive. The rest of the game calls the sections
    /// directly (ui.Map, ui.Runes, ...).
    /// </summary>
    public class UWGameUI : UWSceneBehaviour, IUWKeyedScreen
    {
        internal UWCharacter _character;
        internal UWControlScheme _controlSchemeRef;

        internal DataImport _uwData;

        private UWClassicScreen _classicScreen;

        /// <summary>The classic screen's fit into the window: the pixel scale, the bars, the help
        /// window's slide, every conversion between the original's pixels and the window's, the 3D
        /// view's rectangle (UWClassicScreen over the engine-free UWClassicGeometry).</summary>
        public UWClassicScreen ClassicScreen
        {
            get { return _classicScreen ?? (_classicScreen = new UWClassicScreen(this)); }
        }

        internal Texture2D _mainTexture;

        private bool _isInitialized;

        private UWPointerCursor _pointerCursor;

        /// <summary>The pointer's picture: the original's pointers, which one shows, the scaled copies,
        /// the bags' hiding of the system pointer (UWPointerCursor).</summary>
        internal UWPointerCursor PointerCursor
        {
            get { return _pointerCursor ?? (_pointerCursor = new UWPointerCursor(this)); }
        }

        public Texture2D UWBackground;

        public FilterMode TextureFilterMode = FilterMode.Point;

        private UWViewportCamera _viewport;

        /// <summary>The view camera's rectangle, aspect and field of view per scheme (UWViewportCamera),
        /// written every Update before the screen shake.</summary>
        internal UWViewportCamera Viewport
        {
            get { return _viewport ?? (_viewport = new UWViewportCamera(this)); }
        }

        private UWPointerZones _pointerZones;

        /// <summary>The classic scheme's pointer-driven movement: the zones of the view that mirror
        /// UW.EXE, the clamp of the pointer to the view during a held movement, the one position
        /// everyone draws the pointer at (UWPointerZones).</summary>
        public UWPointerZones PointerZones
        {
            get { return _pointerZones ?? (_pointerZones = new UWPointerZones(this)); }
        }

        private UWWeaponSway _weaponSway;

        /// <summary>The weapon picture's sway with the movement, one state for the classic frame and
        /// the modern weapon view (UWWeaponSway).</summary>
        internal UWWeaponSway WeaponSway
        {
            get { return _weaponSway ?? (_weaponSway = new UWWeaponSway(this)); }
        }

        private UWClassicHud _classic;

        /// <summary>The classic HUD's parts, their creation and update order, the paper doll, the
        /// dragons and the frame's picture for the width (UWClassicHud).</summary>
        public UWClassicHud Classic
        {
            get { return _classic ?? (_classic = new UWClassicHud(this)); }
        }

        /// <summary>Is a projectile spell currently waiting for its target? As long as it is, the left
        /// button does not drive movement but fires the shot.</summary>
        public bool IsSpellTargeting
        {
            get { return UWPendingSpell.Of(Scene.Session).IsTargeting; }
        }

        // Canvas hierarchy (built once, see BuildCanvas()).
        internal GameObject _canvasRoot;
        internal RectTransform _gameFrame;
        private RectTransform _backdropLeftRect;
        private RectTransform _backdropRightRect;

        /// <summary>The bars over and under the frame when the window is narrower than it (UWUiFit).
        /// </summary>
        private RectTransform _backdropTopRect;

        private RectTransform _backdropBottomRect;
        internal Image _backgroundImage;
        internal Image _mainFrameImage;

        internal UWInventory _inventory;

        protected override void Entered()
        {
            JoinInput(UWInputLayer.Mantra, () => Scene.Prompts.IsChanting);
            JoinInput(UWInputLayer.YesNo, () => Scene.Prompts.IsAskingYesNo && !Modern.IsQuestionBlocking);
            JoinInput(UWInputLayer.Paging, () => Scene.Scroll.HoldsInput);
            JoinInput(UWInputLayer.MapNote, () => Map.IsWritingNote);
            JoinInput(UWInputLayer.ClassicMap, () => Map.IsMapVisible && !Modern.IsActive);
            JoinInput(UWInputLayer.ModernMap, () => Map.IsMapVisible && Modern.IsActive);
            JoinInput(UWInputLayer.WindowPicture, () => Pictures.TakesKeys);
            JoinInput(UWInputLayer.ClassicSaveName, () => Options.SaveName.IsTyping);
            JoinInput(UWInputLayer.ClassicOptions, () => Options.IsOpen);
        }

        /// <summary>
        /// THE PARTS ON THE PLAYER'S CAMERA THAT ARE THERE FROM THE START, in both games: the inventory, the sound player, the
        /// intro player (idle until started), the order of the frame's input and the conversation screen, whose
        /// picture is built with the first conversation. They make themselves, so the scene needs no wiring by hand.
        /// </summary>
        private void Awake()
        {
            _inventory = PartOf<UWInventory>();
            PartOf<UWSoundPlayer>();
            PartOf<UWIntroPlayer>();
            PartOf<UWWorldInputLoop>();
            PartOf<UWConversationScreen>();
        }

        private T PartOf<T>() where T : UWSceneBehaviour
        {
            T part = GetComponent<T>();

            return part != null ? part : gameObject.AddComponent<T>();
        }

        public void Init(DataImport uwData)
        {
            _uwData = uwData;

            Runes.LoadSelectedRunes();
            var uwMain = _uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);
            _mainTexture = UWTextureFactory.FromTexture(uwMain, TextureFilterMode, "UWGameUI main screen");

            PointerCursor.Load(_uwData, TextureFilterMode);


            if (_canvasRoot == null)
                InstantiateCanvas();

            _backgroundImage.sprite = ToSprite(UWBackground);
            _mainFrameImage.sprite = ToSprite(_mainTexture);

            Inventory.LoadSprites();
            MessageLog.LoadSprites();

            _isInitialized = true;

            // ONLY here: the runes from the save game have been in the list since Init, but their
            // pictures only exist once the interface is built. Without this they would be
            // there but could not be seen.
            Runes.RefreshSelectedRunes();
        }

        void Start ()
        {
            _character = GetComponentInParent<UWCharacter>();
            _controlSchemeRef = GetComponentInParent<UWControlScheme>();
            PointerZones.Attach(GetComponentInParent<UWPlayerMovement>());
            _isInitialized = false;

            // The help window makes itself, as the parts of Awake.
            if (GetComponent<UWHelpWindow>() == null)
                Scene.Add<UWHelpWindow>(gameObject);

            Inventory._backpackItemsShown = new UWObject[UWHudInventory.BackpackSlotCount];
            Inventory._backpackSourcesShown = new UWTexture[UWHudInventory.BackpackSlotCount];
            Inventory._equipIconItemsShown = new UWObject[UWHudInventory.s_armorHitZoneSlots.Length - UWHudInventory.ArmorSlotCount];
            Inventory._equipIconSourcesShown = new UWTexture[UWHudInventory.s_armorHitZoneSlots.Length - UWHudInventory.ArmorSlotCount];
            Inventory._containerItemsShown = new UWObject[UWHudInventory.ContainerSlotCount];
            Inventory._containerSourcesShown = new UWTexture[UWHudInventory.ContainerSlotCount];

            // UWGameUI sits on the same GameObject as Camera.main (see UWFrontEndUw1.
            // InitialiseUi) - the camera is UWViewportCamera's from here on.
            Viewport.Attach(GetComponent<Camera>());

            // THE FIRST GAME BEHIND THE MODERN WINDOWS' ENTRY (IUWModernSession): made here, before the windows that ask
            // through it, from this object's character.
            // NOT WHERE THE SECOND GAME'S SCREEN IS THERE ALREADY: its session is set from its start
            // (UWGameScreenUw2.Init), and this Start may run after the scene's start that made it. Where this one runs first, the
            // screen's session replaces this one as it comes.
            UWCharacter sessionCharacter = GetComponent<UWCharacter>();

            if (sessionCharacter != null && Uw2.Screen == null)
            {
                _modernSession = new UWModernSession(Scene, new UWModernGameUw1(this, sessionCharacter));
                Modern.Show(_modernSession, Scene.Session.Game.Game);
            }

            // The modern scheme's HUD and game menu - idle in the original scheme.
            if (GetComponent<UWModernHud>() == null)
                Scene.Add<UWModernHud>(gameObject);

            if (GetComponent<UWModernBags>() == null)
                Scene.Add<UWModernBags>(gameObject);

            if (GetComponent<UWModernPanel>() == null)
                Scene.Add<UWModernPanel>(gameObject);

            if (GetComponent<UWModernMinimap>() == null)
                Scene.Add<UWModernMinimap>(gameObject);

            if (GetComponent<UWModernActionBar>() == null)
                Scene.Add<UWModernActionBar>(gameObject);

            if (GetComponent<UWModernRunePanel>() == null)
                Scene.Add<UWModernRunePanel>(gameObject);

            if (GetComponent<UWModernQuestion>() == null)
                Scene.Add<UWModernQuestion>(gameObject);

            if (GetComponent<UWModernConversation>() == null)
                Scene.Add<UWModernConversation>(gameObject);

            if (GetComponent<UWModernLayoutEditor>() == null)
                Scene.Add<UWModernLayoutEditor>(gameObject);

            if (GetComponent<UWModernCombatLog>() == null)
                Scene.Add<UWModernCombatLog>(gameObject);
        }

        private void Update()
        {
            if (!_isInitialized)
                return;

            UpdateInterface();

            // The conversation after the interface's own keys and windows.
            Conversation.Follow();
            Scene.Conversation?.Tick();
        }

        /// <summary>The keys, the classic frame and its parts, the pointer.</summary>
        private void UpdateInterface()
        {
            if (_keys == null)
                _keys = new UWGameKeys(Scene, this);

            _keys.Route();

            Runes.RefreshSpellIconsIfChanged();
            Classic.Eyes.Advance();

            // In Modern the 3D view should fill the whole screen instead of disappearing behind the
            // small original window with black bars. The original window
            // including paper doll belongs to the original scheme, not to the modern controls.
            //
            // THE BIG MAP is the exception: in the original it fills the whole
            // screen, and it lives on the classic frame - opened in the modern scheme the frame shows
            // under it, 4:3 with dark bars, and everything works as there (notes, eraser, levels,
            // the quill); the modern UI hides meanwhile (UWModernHud.IsCovered).
            bool showClassicUi = _controlSchemeRef == null || !Scene.UiScheme.Policy.ClassicScreenOnlyUnderMap
                || Map.IsMapVisible;

            // THE CLASSIC FRAME WIDENED (UWClassicWide): not over the conversation frame or the big
            // map; with the help window only as wide as leaves it room.
            UWClassicWide.Update(Settings.ClassicWidescreen && !Conversation._conversationFrame && !Map.IsMapVisible
                && (_controlSchemeRef == null || !Scene.UiScheme.Policy.ClassicScreenOnlyUnderMap));

            _canvasRoot.SetActive(showClassicUi);

            if (!showClassicUi)
            {
                Viewport.Apply(false);

                // The modern scheme's pointer: the cross, the target pointer, the layout editor's
                // arrows (UWPointerCursor).
                PointerCursor.ApplyModern();

                return;
            }

            Viewport.Apply(true);

            // Bar width depends on the aspect ratio - the CanvasScaler already delivers the
            // actual canvas width in the same reference units as GameFrame.
            _gameFrame.localScale = new Vector3(UWClassicScreen.HorizontalPixelFactor, 1f, 1f);
            _gameFrame.sizeDelta = new Vector2(UWUiFit.FrameWidthUnits + UWClassicWide.Extra, UWUiFit.FrameHeight);
            Classic.ApplyWideFrame();

            // The frame slides left while the help window is open (UWHelpLayout): the left bar
            // shrinks by what the right one gains.
            float canvasWidth = UWUiFit.CanvasWidth;
            float shift = UWHelpLayout.FrameShift(canvasWidth);
            float marginWidth = ClassicScreen.GetLetterboxMarginRefUnits();
            float rightMargin = Mathf.Max(0f, canvasWidth - marginWidth - (_gameFrame.sizeDelta.x * UWClassicScreen.HorizontalPixelFactor));

            _gameFrame.anchoredPosition = new Vector2(shift, 0f);
            _backdropLeftRect.sizeDelta = new Vector2(marginWidth, _backdropLeftRect.sizeDelta.y);
            _backdropRightRect.sizeDelta = new Vector2(rightMargin, _backdropRightRect.sizeDelta.y);

            // A window narrower than the frame fits it by the width (UWUiFit): bars at the top and
            // the bottom instead.
            float verticalMargin = Mathf.Max(0f, (UWUiFit.CanvasHeight - UWUiFit.FrameHeight) / 2f);

            _backdropTopRect.sizeDelta = new Vector2(_backdropTopRect.sizeDelta.x, verticalMargin);
            _backdropBottomRect.sizeDelta = new Vector2(_backdropBottomRect.sizeDelta.x, verticalMargin);

            Classic.Update();

            PointerZones.Update();

            // The pointer's picture: the movement arrows, the red X, the cross, the quill and the
            // eraser, the target pointer (UWPointerCursor).
            PointerCursor.ApplyClassic();
        }

        /// <summary>
        /// Builds the classic UI canvas in code (BuildCanvas) and adds the parts built at
        /// runtime (compass, dragons, options menu: UWClassicHud.BuildAfterCanvas, with the history
        /// of the prefab this replaced).
        /// </summary>
        private void InstantiateCanvas()
        {
            BuildCanvas();
            _canvasRoot.name = "Classic UI Canvas";

            Classic.BuildAfterCanvas();
        }

        /// <summary>
        /// Builds the canvas hierarchy once. The order of the children matches the
        /// drawing order of the earlier OnGUI: weapon behind the frame picture (so that in the
        /// original window it shines through its transparent centre, but is cut off at the edge by the
        /// frame), frame behind the paper doll.
        /// </summary>
        private void BuildCanvas()
        {
            // Fitted whole into the window - by the height, by the width when narrow (UWUiFit).
            _canvasRoot = UWUiKit.CreateClassicCanvas(transform, "Classic UI Canvas", UWUiSorting.Classic).gameObject;

            RectTransform canvasRect = (RectTransform)_canvasRoot.transform;

            // Two narrow bars left/right of the 320 wide frame, not one full
            // area - otherwise the actual 3D picture behind the transparent centre
            // of MainFrame would be covered. Width is tracked in Update() from the actual
            // canvas width (in reference units), since it depends on the aspect
            // ratio.
            Image backdropLeft = UWUiKit.CreateFrameImage(canvasRect, "BackdropLeft", 0f, 0f, 0f, 0f, Color.black);
            _backdropLeftRect = (RectTransform)backdropLeft.transform;
            _backdropLeftRect.anchorMin = new Vector2(0f, 0f);
            _backdropLeftRect.anchorMax = new Vector2(0f, 1f);
            _backdropLeftRect.pivot = new Vector2(0f, 0.5f);
            _backdropLeftRect.anchoredPosition = Vector2.zero;
            _backdropLeftRect.offsetMin = new Vector2(0f, 0f);
            _backdropLeftRect.offsetMax = new Vector2(0f, 0f);

            Image backdropRight = UWUiKit.CreateFrameImage(canvasRect, "BackdropRight", 0f, 0f, 0f, 0f, Color.black);
            _backdropRightRect = (RectTransform)backdropRight.transform;
            _backdropRightRect.anchorMin = new Vector2(1f, 0f);
            _backdropRightRect.anchorMax = new Vector2(1f, 1f);
            _backdropRightRect.pivot = new Vector2(1f, 0.5f);
            _backdropRightRect.anchoredPosition = Vector2.zero;
            _backdropRightRect.offsetMin = new Vector2(0f, 0f);
            _backdropRightRect.offsetMax = new Vector2(0f, 0f);

            _backdropTopRect = CreateBar("BackdropTop", canvasRect, 1f);
            _backdropBottomRect = CreateBar("BackdropBottom", canvasRect, 0f);

            GameObject frameObj = new GameObject("GameFrame", typeof(RectTransform));
            frameObj.transform.SetParent(canvasRect, false);
            _gameFrame = (RectTransform)frameObj.transform;
            _gameFrame.anchorMin = new Vector2(0.5f, 0.5f);
            _gameFrame.anchorMax = new Vector2(0.5f, 0.5f);
            _gameFrame.pivot = new Vector2(0.5f, 0.5f);
            _gameFrame.sizeDelta = new Vector2(320f, 200f);
            _gameFrame.anchoredPosition = Vector2.zero;

            Classic.BuildWeapon();

            _backgroundImage = UWUiKit.CreateFrameImage(_gameFrame, "Background", 0f, 0f, 320f, 200f, Color.white);
            UWUiKit.Stretch(_backgroundImage.rectTransform);

            Classic.BuildWindowPicture();

            _mainFrameImage = UWUiKit.CreateFrameImage(_gameFrame, "MainFrame", 0f, 0f, 320f, 200f, Color.white);
            UWUiKit.Stretch(_mainFrameImage.rectTransform);

            Classic.BuildPaperdollAndPanels();
        }

        // ------------------------------------------------- The keys (UWGameKeys)

        private UWGameKeys _keys;

        bool IUWKeyedScreen.IsMapOpen => Map.IsMapVisible;

        bool IUWKeyedScreen.IsOptionsOpen => Options.IsOpen;

        void IUWKeyedScreen.ToggleMap()
        {
            if (Map.IsMapVisible)
                Map.HideMap();
            else if (IsCarryingMap)
                Map.ShowMap(Map.CurrentMapLevelIndex);
        }

        void IUWKeyedScreen.CloseMap() => Map.HideMap();

        void IUWKeyedScreen.OpenOptions() => Options.OpenByKey();

        void IUWKeyedScreen.ChooseOption(UWAct option)
        {
            switch (option)
            {
                case UWAct.OptSave: Options.ChooseByShortcut(UWOptionsMenuModel.TopSave); break;
                case UWAct.OptRestore: Options.ChooseByShortcut(UWOptionsMenuModel.TopRestore); break;
                case UWAct.OptMusic: Options.ChooseByShortcut(UWOptionsMenuModel.TopMusic); break;
                case UWAct.OptSound: Options.ChooseByShortcut(UWOptionsMenuModel.TopSound); break;
                case UWAct.OptDetail: Options.ChooseByShortcut(UWOptionsMenuModel.TopDetail); break;
                case UWAct.OptQuit: Options.ChooseByShortcut(UWOptionsMenuModel.TopQuit); break;
            }
        }

        void IUWKeyedScreen.TurnPanel() => Panel.TogglePanelSide();

        /// <summary>The modern minimap's click (UWModernMinimap): the big map, with the map carried.</summary>
        public bool OpenBigMap()
        {
            if (!IsCarryingMap || Map.IsMapVisible)
                return false;

            Map.ShowMap(Map.CurrentMapLevelIndex);
            return Map.IsMapVisible;
        }

        /// <summary>Whether the character carries the map (object 315) anywhere - in a slot or
        /// inside a container. The map key and the help window's map tab ask here.</summary>
        internal bool IsCarryingMap
        {
            get
            {
                UWInventory inventory = GetComponent<UWInventory>();

                if (inventory == null)
                    return false;

                foreach (UWObject item in inventory.Model.EnumerateAll())
                {
                    if (item != null && item.ID == UWObjectMechanics.MapObjectId)
                        return true;
                }

                return false;
            }
        }

        internal UWControlScheme _controlScheme;

        /// <summary>A black bar across the whole width at the top (1) or the bottom (0) of the
        /// canvas; its height is set every frame in Update.</summary>
        private static RectTransform CreateBar(string name, RectTransform parent, float edge)
        {
            RectTransform rect = (RectTransform)UWUiKit.CreateFrameImage(parent, name, 0f, 0f, 0f, 0f, Color.black).transform;

            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;

            return rect;
        }

        /// <summary>The session of the modern windows this UI made (Start), the one UWModernUi.Session holds while this scene
        /// runs.</summary>
        private UWModernSession _modernSession;

        private void OnDestroy()
        {
            if (_modernSession != null && Modern.Session == _modernSession)
                Modern.Leave();

            if (_classic != null)
                _classic.Release();

            if (_pointerCursor != null)
                _pointerCursor.ReleaseScaledCursors();
        }

        internal static Sprite ToSprite(Texture2D texture)
        {
            if (texture == null)
                return null;

            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
        }

        // ------------------------------------------------- The classic HUD's parts (UWClassicHud)

        /// <summary>The sections, UWClassicHud's: one accessor each, forwarding, so the sections and the
        /// rest of the game keep writing ui.Runes, ui.Map and so on.</summary>
        internal UWHudCompass Compass => Classic.Compass;

        internal UWHudConversation Conversation => Classic.Conversation;

        internal UWHudMessageLog MessageLog => Classic.MessageLog;

        internal UWHudOptions Options => Classic.Options;

        internal UWHudCommands Commands => Classic.Commands;

        internal UWHudPictures Pictures => Classic.Pictures;

        internal UWHudMap Map => Classic.Map;

        internal UWAutomapPictures AutomapPictures => Classic.AutomapPictures;

        internal UWHudInventory Inventory => Classic.Inventory;

        internal UWHudRunes Runes => Classic.Runes;

        internal UWHudPanel Panel => Classic.Panel;
    }
}
