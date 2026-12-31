using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC SCREEN AROUND THE SESSION (the first game's is UWGameUI, which stays uninitialised in the
    /// session): its parts, the frame loop and the order in which the inputs run. The frame in the window is
    /// UWClassicScreenUw2's, the view's camera UWViewportCameraUw2's, what stands on the frame and its input the parts' of
    /// UWClassicHudUw2, the clicks UWPanelClicksUw2's and UWInventoryClicksUw2's, the pointer UWPointerCursorUw2's. In the
    /// modern scheme the screen hides and the view fills the window. The keys are both games' (UWGameKeys).
    ///
    /// The map is a screen of its own (UWMapScreenUw2), opened here; the conversation's frame (UWConversationScreen) runs from here.
    /// </summary>
    public sealed class UWGameScreenUw2 : UWSceneBehaviour, IUWTickLoop, IUWSessionView, IUWKeyedScreen
    {
        /// <summary>What the screens of both games decide together: the command, partway through an action, the holds.</summary>
        private UWSessionController Controller => Scene.Controller;

        /// <summary>The bar's command.</summary>
        private UWCommandMode Command => Controller.Command;

        /// <summary>The session's character, null without one.</summary>
        internal UWPlayerRecordUw2 Record => Scene.Session.PlayerState.Record.FileUw2;

        /// <summary>The session's inventory, null without a character.</summary>
        internal UWInventoryModel Inventory => Scene.Session.PlayerState.Inventory;

        private DataImport _data;

        /// <summary>The game's data, for the classic HUD's parts (UWClassicHudUw2).</summary>
        internal DataImport Data => _data;

        /// <summary>The classic pictures its parts draw from.</summary>
        internal UWHudPicturesUw2 Pictures { get; private set; }

        /// <summary>The frame in the window, and a screen point in the original's columns and rows.</summary>
        public UWClassicScreenUw2 ClassicScreen { get; private set; }

        /// <summary>The view's camera, and a screen point in the view.</summary>
        public UWViewportCameraUw2 Viewport { get; private set; }

        /// <summary>The pointer: its picture, and its pixel in the view.</summary>
        internal UWPointerCursorUw2 Pointer { get; private set; }

        /// <summary>The presses on the inventory page and the thing on the pointer.</summary>
        internal UWInventoryClicksUw2 InventoryClicks { get; private set; }

        private UWPanelClicksUw2 _panelClicks;

        /// <summary>The presses on a conversation's trade slots.</summary>
        internal UWClassicTradeDragUw2 TradeDrag { get; private set; }

        /// <summary>"Move how many?" (AskHowMany).</summary>
        internal UWCountAskUw2 CountAsk { get; private set; }

        private UWGameKeys _keys;

        /// <summary>
        /// THE CLASSIC HUD'S PARTS (as UW1's UWClassicHud): made on first use; the screen calls them in the order of the
        /// drawing and of the frame.
        /// </summary>
        internal UWClassicHudUw2 Hud => _hud ?? (_hud = new UWClassicHudUw2(this));

        private UWClassicHudUw2 _hud;

        /// <summary>The screen on the camera the session looks through, built from the game's data.</summary>
        public static UWGameScreenUw2 Attach(Camera camera, DataImport data, UWSceneObjects scene)
        {
            if (camera == null || data == null)
                return null;

            UWGameScreenUw2 screen = camera.GetComponent<UWGameScreenUw2>();

            if (screen == null)
            {
                screen = scene.Add<UWGameScreenUw2>(camera.gameObject);
                screen.Init(camera, data);
            }

            return screen;
        }

        private void Init(Camera camera, DataImport data)
        {
            _data = data;
            Pictures = new UWHudPicturesUw2(data, Input.Pointer);
            ClassicScreen = new UWClassicScreenUw2(this);
            Viewport = new UWViewportCameraUw2(this, camera);
            Pointer = new UWPointerCursorUw2(this);
            InventoryClicks = new UWInventoryClicksUw2(this);
            _panelClicks = new UWPanelClicksUw2(this);
            TradeDrag = new UWClassicTradeDragUw2(this);
            CountAsk = new UWCountAskUw2(this);
            _keys = new UWGameKeys(Scene, this);

            Controller.Show(this);

            // This game behind the modern windows from the screen's first moment, in either scheme.
            ModernSession = new UWModernSession(Scene, new UWModernGameUw2(this));
            Modern.Show(ModernSession, Scene.Session.Game.Game);

            BuildScreen();
        }

        /// <summary>The frame, the parts over it in the original's drawing order, and the pointers.</summary>
        private void BuildScreen()
        {
            ClassicScreen.Build();
            Hud.Build();
            ClassicScreen.AttachWidening();

            Pointer.Load();
        }

        /// <summary>The session controller's word (IUWSessionView): the panel redraws.</summary>
        void IUWSessionView.InventoryChanged()
        {
            Hud.MarkInventory();
        }

        /// <summary>The session controller's word (IUWSessionView): the bag, the shelf and the spells' icons anew.</summary>
        void IUWSessionView.RunesChanged()
        {
            Hud.Runes.Show();
        }

        // ------------------------------------------------- The map

        private UWMapScreenUw2 _map;

        // ------------------------------------------------- The conversation

        private bool _modal;

        /// <summary>The options, the map and a conversation have the pointer: the modern scheme lets go the mouse
        /// look while one is up, as for the first game's conversation (UWControlScheme.IsConversationOpen).</summary>
        private void FollowModal()
        {
            bool modal = Hud.Options.IsOpen || Scene.Screens.IsConversationOpen || Uw2.IsMapOpen;

            if (modal == _modal || Scene.Scheme == null)
                return;

            _modal = modal;
            Scene.Scheme.IsConversationOpen = modal;
        }

        /// <summary>
        /// The second game behind the modern windows' entry (IUWModernSession). It is set from the screen's start (Init), so in
        /// the classic scheme the FIRST game's of the scene's UWGameUI does not stay the session for the whole game (it has no data
        /// on this one). The scene's UWGameUI makes none of its own once this screen is there (UWGameUI.Start); where its Start
        /// ran first, its session is replaced here. The modern
        /// scheme's frame still sets it again should anything else have taken the entry.
        /// </summary>
        internal UWModernSession ModernSession { get; private set; }

        /// <summary>The session controller's word (IUWSessionView): a conversation holds the right panel, or gives it back.</summary>
        void IUWSessionView.ConversationHeld(bool held)
        {
            Hud.Panel.HoldForConversation(held);
        }

        /// <summary>True while a conversation runs: it has the input, and the pointer is the plain one.</summary>
        private bool ConversationInput()
        {
            UWConversationScreen conversation = Scene.Conversation;

            if (!Scene.Screens.IsConversationOpen || conversation == null)
            {
                Controller.HoldForConversation(false);

                return false;
            }

            // The classic trade slots; the modern ones are the bag windows' (UWModernBagTrade).
            if (IsClassicScheme && !conversation.IsTextWaiting && !conversation.IsClosing)
                TradeDrag.Update();

            conversation.Tick();

            // THE CLICK THAT ENDS A CONVERSATION IS NO LOOK: a right click on a book while the conversation ends is taken by the
            // end, which comes at once, as in the original: while it closes, the panels take no press.
            if (conversation.IsClosing)
            {
                InventoryClicks.ForgetPress();
                Pointer.Update();

                return true;
            }

            InventoryClicks.FollowPress();

            if (IsClassicScheme)
            {
                _panelClicks.Update();
                Hud.Panel.Update();
            }

            Pointer.Update();

            return true;
        }

        /// <summary>The modern minimap's map: carried, and the automap on (UWAutomapStateUw2).</summary>
        public bool CarriesMap => Record?.Automap.IsOn != false && HasMap;

        /// <summary>The map is carried, whether the automap is on or not: it can be used.</summary>
        private bool HasMap => Inventory != null && Inventory.FindCarried(item => item.ID == UWReadRulesUw2.Map) != null;

        /// <summary>A click on the modern minimap: the big map, as the carried map's use opens it (without the unrolling's
        /// line, as the first game's minimap opens its map); false without the map.</summary>
        public bool OpenBigMap()
        {
            if (!CarriesMap || Scene.Screens.IsConversationOpen)
                return false;

            OpenMapScreen();

            return Uw2.IsMapOpen;
        }

        // ------------------------------------------------- The keys (UWGameKeys)

        bool IUWKeyedScreen.IsMapOpen => Uw2.IsMapOpen;

        bool IUWKeyedScreen.IsOptionsOpen => Hud.Options.IsOpen;

        void IUWKeyedScreen.ToggleMap()
        {
            if (Uw2.IsMapOpen)
                _map.Close();
            else if (HasMap)
                OpenMapScreen();
        }

        void IUWKeyedScreen.CloseMap() => _map.Close();

        void IUWKeyedScreen.OpenOptions()
        {
            if (!Controller.IsPartway)
                Hud.Options.Open();
        }

        void IUWKeyedScreen.ChooseOption(UWAct option) => Hud.Options.ChooseByShortcut(option);

        void IUWKeyedScreen.TurnPanel() => Hud.Panel.PullChain();

        /// <summary>The map over everything (UseMap, the map key): the game and its input stand while it lies
        /// open, as the screen changes in the original.</summary>
        internal void OpenMapScreen()
        {
            if (_map == null)
                _map = Scene.Add<UWMapScreenUw2>(gameObject);

            _map.Open(_data);

            // The game and the input stand while it lies open (the session controller's hold).
            if (Uw2.IsMapOpen)
                Controller.FollowMap(true);
        }

        /// <summary>True while the map lies open: nothing else of the screen runs.</summary>
        private bool MapInput()
        {
            if (Uw2.IsMapOpen)
            {
                MapPointer();

                return true;
            }

            Controller.FollowMap(false);

            return false;
        }

        /// <summary>The map's pointer: the pen by its tip, the bottom-left corner, the eraser by its middle.</summary>
        private void MapPointer()
        {
            Texture2D picture = _map.PointerTexture(Mathf.Max(1, Mathf.FloorToInt(UWUiFit.Scale)));

            if (picture != null)
                Input.Pointer.SetPicture(picture, _map.IsErasing ? new Vector2(picture.width * 0.5f, picture.height * 0.5f) : new Vector2(0f, picture.height));
        }

        // ------------------------------------------------- Each frame

        /// <summary>The modern scheme hides the classic screen (UWGameUI.Update's rule).</summary>
        private bool IsClassicScheme => !Uw2.IsModernScheme;

        /// <summary>The classic screen lies over the view: the classic scheme, or its options panel still open in the modern
        /// one.</summary>
        internal bool IsClassicShown => IsClassicScheme || Hud.Options.IsOpen;

        protected override void Entered()
        {
            JoinInput(UWInputLayer.CountPrompt, () => CountAsk.IsBusy);
            JoinInput(UWInputLayer.ClassicSaveName, () => Hud.Options.SaveName.IsTyping);
            JoinInput(UWInputLayer.ClassicOptions, () => Hud.Options.IsOpen);
        }

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.GameScreenUw2, UWTickStage.GameScreenLateUw2);
        }

        /// <summary>The loop's stages of the game tick: the interface's frame and its late part (the weapon's swing step with
        /// the camera and the canvas).</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            if (stage == UWTickStage.GameScreenLateUw2)
                return RunLateLoop();

            RunLoop();

            return false;
        }

        /// <summary>After the session stepped the hand at the late stage (UWGameSession.StepWeaponUw2): its picture, and with
        /// the classic screen shown the rest of its frame.</summary>
        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
            if (stage == UWTickStage.GameScreenLateUw2)
                RunLateLoopAfterHand();
        }

        private void RunLoop()
        {
            if (Pictures.UpdateColours())
                Pointer.ReleaseScaledCursors();

            // A cutscene has every input (IsCutscenePlaying): no command, no panel, no key, no pointer picture.
            if (Uw2.IsCutscenePlaying)
                return;

            // A look's [MORE] in a conversation's answer scroll pages there (UWConversationScreen.UpdateLookPaging): the
            // conversation's frame runs from here, as the rest of Update does not, or [MORE] would take no input.
            UWConversationScreen conversation = Scene.Conversation;

            if (conversation != null && (conversation.IsLookPaging || conversation.IsTextWaiting))
            {
                conversation.Tick();
                Pointer.Update();

                return;
            }

            // [MORE] or the yes/no question had this frame's input (UWWorldInputLoop): nothing else runs (scroll_wait, wyorn).
            if (Scene.Scroll.HoldsInput || Scene.Prompts.IsAskingYesNo)
            {
                Pointer.Update();

                return;
            }

            if (CountAsk.IsAsking)
            {
                CountAsk.Update();
                Pointer.Update();

                return;
            }

            // The session's question keeps the input through its answer's frame and until the buttons that gave it are up
            // (UWSessionPrompt.HoldsInput): the press that answered clicks nothing here either.
            if (Scene.Session.Prompt.HoldsInput)
            {
                Pointer.Update();

                return;
            }

            if (!ClassicScreen.IsBuilt)
            {
                // The panel is the classic screen's: it goes with it.
                Hud.Options.Close();

                return;
            }

            FollowModal();

            if (Hud.Options.IsOpen)
            {
                Hud.Options.Update();
                Pointer.Update();

                return;
            }

            if (ConversationInput())
                return;

            _keys.Route();

            if (MapInput())
                return;

            // Opened by its key: it takes its first press in the next frame.
            if (Hud.Options.IsOpen)
                return;

            if (!IsClassicScheme)
            {
                UpdateModernPointer();

                return;
            }

            // The modern scheme's free pointer does not outlive the switch to the classic one (UWModernPointer.Tick
            // releases it there on the first game).
            Modern.Pointer.Release();

            // ROAMING SIGHT'S GameInputMode 8: the command bar (deal_with_icons) and the inventory (mous_in_inv)
            // take nothing while the view roams; UWPanelClicksUw2 keeps the flasks, the compass, the spells' icons and the
            // skill list.
            if (!Scene.IsRoaming)
            {
                Hud.Commands.ReadClicks();

                // mous_in_panel returns while paralysed or asleep in the Void.
                if (!Scene.Session.PlayerState.IsParalysedUw2 && !Scene.Session.PlayerState.IsAsleepInVoidUw2)
                    InventoryClicks.FollowPress();
            }

            _panelClicks.Update();
            Hud.Panel.Update();
            Pointer.Update();
        }

        /// <summary>
        /// THE POINTER IN THE MODERN SCHEME. Nothing of this screen's own takes a click with the free pointer: the pack, the
        /// paperdoll, the action bar, the runes and the active spells are the shared windows', which take their own keys as well.
        /// </summary>
        private void UpdateModernPointer()
        {
            if (Modern.Session != ModernSession)
                Modern.Show(ModernSession, Scene.Session.Game.Game);

            if (Modern.IsMenuOpen)
            {
                Pointer.Update();

                return;
            }

            // While the view roams only the spells' icons take a click (UWModernHudInput).
            if (!Scene.IsRoaming && !Scene.RoamingEndedByEscape)
                InventoryClicks.FollowPress();

            // A window that frees the pointer itself (the debug panel's spell list, Shift+F10) shows it as the right button's free
            // pointer does.
            if (Modern.Pointer.IsFree || !Input.Pointer.IsLookLocked)
                Pointer.Update();
        }

        /// <summary>
        /// THE SCREEN'S LATE FRAME (the game tick's late stage), around the weapon hand's step: the hand's step is the
        /// session's (UWGameSession.StepWeaponUw2, between this part and RunLateLoopAfterHand), and the attack reads its strike
        /// flag a frame later.
        /// False when the screen has nothing to lay out (no camera, no canvas, a window without size): the hand still steps.
        /// </summary>
        private bool RunLateLoop()
        {
            if (!ClassicScreen.CanLayOut)
                return false;

            // The hidden interface (H) comes back by the HUD's rule (UWModernHud.Update: the classic screen, a window, a
            // conversation, the map, typing, the free pointer), as on the first game.
            ClassicScreen.LayOut(IsClassicShown);

            // The character is read from the record and the inventory made here, for the modern HUD too, and the weapon's gem and
            // picture follow the hand in both schemes: the modern HUD draws them too.
            Hud.FollowCharacter();

            if (ClassicScreen.IsShown)
                Hud.Statistics.Follow();

            Hud.Compass.FollowHeading();
            Hud.Eyes.Advance();
            Hud.Eyes.Show(ClassicScreen.IsShown);
            Hud.Weapon.UpdateGem();

            return true;
        }

        /// <summary>The late frame after the hand's step: the hand's picture, then with the classic screen shown its log, compass
        /// and commands.</summary>
        private void RunLateLoopAfterHand()
        {
            Hud.Weapon.Show();

            if (!ClassicScreen.IsShown)
                return;

            Hud.MessageLog.Update();
            Hud.Compass.Update();
            Hud.Commands.Update();
        }

        private void OnDestroy()
        {
            if (ModernSession != null && Modern.Session == ModernSession)
                Modern.Leave();

            Hud.Options.Close();

            Controller.EndView(this);

            Pointer.Release();
            Pictures.Release();
        }
    }
}
