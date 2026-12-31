#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>How the scheme's input acts on the world (UWUiSchemePolicy.WorldInput).</summary>
    public enum UWWorldInputKind
    {
        /// <summary>The right button's gesture in the view window - press, drag, release - as the
        /// original's (UWClassicWorldGesture); the same button is the weapon in combat mode.</summary>
        RightButtonGesture,

        /// <summary>The keys E (use), R (draw), Q (look) and the free pointer on the world
        /// (UWModernWorldInput); the right button switches the pointer instead.</summary>
        KeysAndFreePointer
    }

    /// <summary>Where a thrown or shot missile and a spell projectile take their aim from
    /// (UWUiSchemePolicy.AimSource).</summary>
    public enum UWAimSource
    {
        /// <summary>The pointer's place in the view window, as the original aims
        /// (InitPlayerProjectilesValues_seg025_D; UWPlayerThrow.GetPointerInView).</summary>
        PointerInView,

        /// <summary>Along a ray: the crosshair's, or the free pointer's on the world.</summary>
        AimRay
    }

    /// <summary>
    /// THE DECISIONS A SCHEME MAKES THAT NEED NO ENGINE: one table per
    /// interface scheme, Classic and Modern, read through IUWUiScheme.Policy. Each place in the game
    /// asks the one question it has, and the table answers for the scheme in use.
    ///
    /// A third front end (Unreal, SDL) chooses one of these tables
    /// or writes its own; the self-check pins both.
    /// </summary>
    public sealed class UWUiSchemePolicy
    {
        // ------------------------------------------------- The prompts of the message scroll

        /// <summary>The running line "Chant the mantra: ..." stands in the message scroll; else the
        /// scheme's own box shows the prompt and the typed text (UWPromptController.SetMantraLine).</summary>
        public bool MantraLineInScroll { get; private set; }

        /// <summary>A typed input and the yes/no question hide the system pointer while they stand,
        /// as the original's input line; else the box shows the pointer itself
        /// (UWPromptController.HoldForTypedInput, UWYesNoPrompt).</summary>
        public bool PromptHidesPointer { get; private set; }

        /// <summary>Any mouse button ends the mantra as Enter does, as in the original; else the box
        /// takes the mouse for its OK and Cancel (UWPromptController.UpdateMantra).</summary>
        public bool MouseButtonEndsMantra { get; private set; }

        /// <summary>A cancelled mantra writes the original's dash and chants the empty text ("That
        /// is not a mantra."); else cancelling leaves no trace (UWPromptController.EndMantra).</summary>
        public bool CancelledMantraChantsDash { get; private set; }

        /// <summary>The gamepad's A and B answer the yes/no question, the pad's pointer standing
        /// aside meanwhile; else the box is clicked with the pointer (UWPromptController.UpdateYesNo,
        /// UWGamepadPointer).</summary>
        public bool PadButtonsAnswerYesNo { get; private set; }

        /// <summary>The right button confirms "Yes" and the left turns the answer into "No", as the
        /// original; else the box answers (UWPromptController.UpdateYesNo).</summary>
        public bool MouseButtonsAnswerYesNo { get; private set; }

        // ------------------------------------------------- The conversation

        /// <summary>The number keys that choose an answer: 1 to 4 on the original's scroll, 1 to 9
        /// in the modern conversation (UWConversationScroll.ModernChoiceKeys); the second game's scroll has a fifth
        /// (UWConversationMeasures.ChoiceKeys).</summary>
        public int ConversationChoiceKeys { get; private set; }

        /// <summary>The history waits with [MORE] after a full parchment as well as at every "\m"; else it
        /// scrolls and waits at the "\m" alone (UWConversationView.Policy).</summary>
        public bool ConversationPausesForMore { get; private set; }

        /// <summary>The right button chooses an answer line as the left does; else the left only -
        /// the right one is the bags' (UWConversationInput.ReadChoice).</summary>
        public bool ConversationRightClickChooses { get; private set; }

        /// <summary>The conversation is drawn on the classic frame's canvas
        /// (UWClassicConversationRenderer); else the modern conversation draws it (UWModernConversation).</summary>
        public bool ConversationOnFrame { get; private set; }

        /// <summary>A typed answer (babl_ask) stands on the original's scroll at the bottom, which
        /// cannot move: the letter grid goes to the top and keeps above the scroll (UWLetterGrid).</summary>
        public bool AnswerTypedOnScroll { get; private set; }

        // ------------------------------------------------- The world

        /// <summary>How the scheme's input acts on the world (UWWorldInputGameUw1).</summary>
        public UWWorldInputKind WorldInput { get; private set; }

        /// <summary>The right button charges and releases the weapon; else the left one, or the
        /// gamepad's right trigger (UWAttackPortUw1.AttackButton).</summary>
        public bool RightButtonAttacks { get; private set; }

        /// <summary>A drag from the world puts a pickable thing on the pointer
        /// (UWClassicWorldGesture, UWItemDrag.TryBeginWorldDrag); else the pickup sits in the use
        /// (UWModernWorldInput).</summary>
        public bool WorldDragPicksUp { get; private set; }

        /// <summary>The inventory is the frame's paperdoll and backpack, whose slots take the clicks
        /// and the drags (UWItemDrag); else the bags do, and the frame's slots are not on screen.</summary>
        public bool InventoryOnFrame { get; private set; }

        /// <summary>A gift (the silver tree's seed) goes into the bags first, as what the scheme
        /// picks up does; else onto the pointer as in the original (UWSilverTreeRules.Take, UWInventoryModel.GiveToPlayer).</summary>
        public bool PickupGoesToBags { get; private set; }

        /// <summary>A locked door is opened with the matching key from the backpack by the use
        /// itself (UWWorldUse.KeyUsedAutomatically, UWLevelDoor.AnswerUse); else the key is applied by hand.</summary>
        public bool KeyUsedAutomatically { get; private set; }

        /// <summary>A laid Rune of Warding shows a mark on the floor (UWWardMark); else it is invisible as in the
        /// original.</summary>
        public bool WardRunesMarked { get; private set; }

        /// <summary>A look finds a trap only in the look icon's command mode, as the original; else
        /// every look searches, since the scheme has no look icon (UWLookService.LookAtTarget).</summary>
        public bool TrapSearchNeedsLookMode { get; private set; }

        /// <summary>Where a missile and a spell projectile take their aim from (UWAttackPort,
        /// UWPendingSpell).</summary>
        public UWAimSource AimSource { get; private set; }

        /// <summary>A projectile cast from the runes or a wand flies at once towards the crosshair
        /// while the pointer is locked; else it waits for the click that aims it (UWPendingSpell.AfterModernCast).</summary>
        public bool ProjectileFliesWhenPointerLocked { get; private set; }

        /// <summary>Escape ends the Roaming Sight, since the scheme has no spell icon to click;
        /// else only the icon or the spell's end does (UWRoamingSight).</summary>
        public bool RoamingSightEndsOnEscape { get; private set; }

        /// <summary>The pointer's thirds with the left button steer the Roaming Sight, as the
        /// original; else the keys and the stick alone (UWRoamingSight).</summary>
        public bool PointerThirdsSteerSight { get; private set; }

        // ------------------------------------------------- The screen

        /// <summary>The original's screen - frame, panels, scroll - shows only under the big map,
        /// which lives on the classic frame; else always (UWGameUI, UWHudMessageLog, UWClassicWide).</summary>
        public bool ClassicScreenOnlyUnderMap { get; private set; }

        /// <summary>A flash or a blackout (sleep, a hit) fills the whole screen, since the view does;
        /// else the view window of the classic frame (UWHudPictures.WindowSurface).</summary>
        public bool FlashFillsScreen { get; private set; }

        /// <summary>A cutscene's picture lies in the middle in a leather frame at the UI's size; else
        /// in the classic view window (UWCutsceneView).</summary>
        public bool CutsceneInLeatherFrame { get; private set; }

        /// <summary>The help lies over the picture - in the modern character panel's Help tab, or
        /// beside the Classic Wide frame; else beside the classic frame, which slides left for it
        /// (UWHelpWindow).</summary>
        public bool HelpOverPicture { get; private set; }

        private UWUiSchemePolicy()
        {
        }

        /// <summary>The original's screen and controls: the classic scheme's answers.</summary>
        public static readonly UWUiSchemePolicy Classic = new UWUiSchemePolicy
        {
            MantraLineInScroll = true,
            PromptHidesPointer = true,
            MouseButtonEndsMantra = true,
            CancelledMantraChantsDash = true,
            PadButtonsAnswerYesNo = true,
            MouseButtonsAnswerYesNo = true,
            ConversationChoiceKeys = UWClassicLayout.Conversation.ChoiceKeys,
            ConversationPausesForMore = true,
            ConversationRightClickChooses = true,
            ConversationOnFrame = true,
            AnswerTypedOnScroll = true,
            WorldInput = UWWorldInputKind.RightButtonGesture,
            RightButtonAttacks = true,
            WorldDragPicksUp = true,
            InventoryOnFrame = true,
            PickupGoesToBags = false,
            KeyUsedAutomatically = false,
            WardRunesMarked = false,
            TrapSearchNeedsLookMode = true,
            AimSource = UWAimSource.PointerInView,
            ProjectileFliesWhenPointerLocked = false,
            RoamingSightEndsOnEscape = false,
            PointerThirdsSteerSight = true,
            ClassicScreenOnlyUnderMap = false,
            FlashFillsScreen = false,
            CutsceneInLeatherFrame = false,
            HelpOverPicture = false
        };

        /// <summary>The full-screen view with the modern HUD, bags and keys: the modern scheme's
        /// answers - the presets Classic Wide and Classic Modular are modern too.</summary>
        public static readonly UWUiSchemePolicy Modern = new UWUiSchemePolicy
        {
            MantraLineInScroll = false,
            PromptHidesPointer = false,
            MouseButtonEndsMantra = false,
            CancelledMantraChantsDash = false,
            PadButtonsAnswerYesNo = false,
            MouseButtonsAnswerYesNo = false,
            ConversationChoiceKeys = UWConversationScroll.ModernChoiceKeys,
            ConversationPausesForMore = false,
            ConversationRightClickChooses = false,
            ConversationOnFrame = false,
            AnswerTypedOnScroll = false,
            WorldInput = UWWorldInputKind.KeysAndFreePointer,
            RightButtonAttacks = false,
            WorldDragPicksUp = false,
            InventoryOnFrame = false,
            PickupGoesToBags = true,
            KeyUsedAutomatically = true,
            WardRunesMarked = true,
            TrapSearchNeedsLookMode = false,
            AimSource = UWAimSource.AimRay,
            ProjectileFliesWhenPointerLocked = true,
            RoamingSightEndsOnEscape = true,
            PointerThirdsSteerSight = false,
            ClassicScreenOnlyUnderMap = true,
            FlashFillsScreen = true,
            CutsceneInLeatherFrame = true,
            HelpOverPicture = true
        };
    }
}
