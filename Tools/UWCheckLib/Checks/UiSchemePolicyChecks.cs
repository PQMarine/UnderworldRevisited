using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The decisions each interface scheme makes without an engine, as UWUiSchemePolicy - the two tables, Classic and
    /// Modern, that IUWUiScheme hands the game logic in place of its own scheme tests. Every field of both is pinned: a
    /// value here changes what the player sees in one scheme. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUiSchemePolicy()
        {
            Check.Group("UI scheme policy (UWUiSchemePolicy - cleanup step 5.19)");

            UWUiSchemePolicy classic = UWUiSchemePolicy.Classic;
            UWUiSchemePolicy modern = UWUiSchemePolicy.Modern;

            Check.Bool("scheme policy: two different tables", ReferenceEquals(classic, modern), false);

            // The prompts of the message scroll: the classic scheme answers in the scroll with the
            // original's input line, the modern one in its box (UWModernQuestion).
            Check.Bool("classic: the mantra line stands in the scroll", classic.MantraLineInScroll, true);
            Check.Bool("modern: the box shows the mantra, not the scroll", modern.MantraLineInScroll, false);
            Check.Bool("classic: a prompt hides the pointer", classic.PromptHidesPointer, true);
            Check.Bool("modern: the box shows the pointer", modern.PromptHidesPointer, false);
            Check.Bool("classic: a mouse button ends the mantra", classic.MouseButtonEndsMantra, true);
            Check.Bool("modern: the box's OK and Cancel take the mouse", modern.MouseButtonEndsMantra, false);
            Check.Bool("classic: a cancelled mantra chants the dash", classic.CancelledMantraChantsDash, true);
            Check.Bool("modern: a cancelled mantra leaves no trace", modern.CancelledMantraChantsDash, false);
            Check.Bool("classic: the pad's A and B answer yes/no", classic.PadButtonsAnswerYesNo, true);
            Check.Bool("modern: the box is clicked with the pointer", modern.PadButtonsAnswerYesNo, false);
            Check.Bool("classic: the mouse buttons answer yes/no", classic.MouseButtonsAnswerYesNo, true);
            Check.Bool("modern: the mouse buttons do not answer yes/no", modern.MouseButtonsAnswerYesNo, false);

            // The conversation.
            Check.Int("classic: answers 1 to 4", classic.ConversationChoiceKeys, UWConversationMeasures.Uw1.ChoiceKeys);
            Check.Int("modern: answers 1 to 9", modern.ConversationChoiceKeys, 9);
            Check.Bool("classic: the history waits with [MORE]", classic.ConversationPausesForMore, true);
            Check.Bool("modern: the history scrolls", modern.ConversationPausesForMore, false);
            Check.Bool("classic: the right button chooses an answer too", classic.ConversationRightClickChooses, true);
            Check.Bool("modern: the left button only", modern.ConversationRightClickChooses, false);
            Check.Bool("classic: the conversation is on the frame", classic.ConversationOnFrame, true);
            Check.Bool("modern: the modern conversation draws it", modern.ConversationOnFrame, false);
            Check.Bool("classic: the typed answer stands on the scroll", classic.AnswerTypedOnScroll, true);
            Check.Bool("modern: the typed answer has no scroll under it", modern.AnswerTypedOnScroll, false);

            // The world.
            Check.Bool("classic: the right button's gesture", classic.WorldInput == UWWorldInputKind.RightButtonGesture, true);
            Check.Bool("modern: the keys and the free pointer", modern.WorldInput == UWWorldInputKind.KeysAndFreePointer, true);
            Check.Bool("classic: the right button attacks", classic.RightButtonAttacks, true);
            Check.Bool("modern: the left button attacks", modern.RightButtonAttacks, false);
            Check.Bool("classic: a drag from the world picks up", classic.WorldDragPicksUp, true);
            Check.Bool("modern: no drag from the world", modern.WorldDragPicksUp, false);
            Check.Bool("classic: the inventory is on the frame", classic.InventoryOnFrame, true);
            Check.Bool("modern: the bags are the inventory", modern.InventoryOnFrame, false);
            Check.Bool("classic: a gift goes onto the pointer", classic.PickupGoesToBags, false);
            Check.Bool("modern: a gift goes into the bags", modern.PickupGoesToBags, true);
            Check.Bool("classic: the key is applied by hand", classic.KeyUsedAutomatically, false);
            Check.Bool("modern: the key is used automatically", modern.KeyUsedAutomatically, true);
            Check.Bool("classic: a laid Rune of Warding stays invisible", classic.WardRunesMarked, false);
            Check.Bool("modern: a laid Rune of Warding is marked", modern.WardRunesMarked, true);
            Check.Bool("classic: a trap is found in look mode only", classic.TrapSearchNeedsLookMode, true);
            Check.Bool("modern: every look searches", modern.TrapSearchNeedsLookMode, false);
            Check.Bool("classic: the aim from the pointer in the view", classic.AimSource == UWAimSource.PointerInView, true);
            Check.Bool("modern: the aim along a ray", modern.AimSource == UWAimSource.AimRay, true);
            Check.Bool("classic: a cast projectile waits for the click", classic.ProjectileFliesWhenPointerLocked, false);
            Check.Bool("modern: a cast projectile flies when locked", modern.ProjectileFliesWhenPointerLocked, true);
            Check.Bool("classic: Escape does not end the Roaming Sight", classic.RoamingSightEndsOnEscape, false);
            Check.Bool("modern: Escape ends the Roaming Sight", modern.RoamingSightEndsOnEscape, true);
            Check.Bool("classic: the pointer's thirds steer the sight", classic.PointerThirdsSteerSight, true);
            Check.Bool("modern: the keys steer the sight", modern.PointerThirdsSteerSight, false);

            // The screen.
            Check.Bool("classic: the original's screen always", classic.ClassicScreenOnlyUnderMap, false);
            Check.Bool("modern: the original's screen under the big map only", modern.ClassicScreenOnlyUnderMap, true);
            Check.Bool("classic: a flash in the view window", classic.FlashFillsScreen, false);
            Check.Bool("modern: a flash over the whole screen", modern.FlashFillsScreen, true);
            Check.Bool("classic: a cutscene in the view window", classic.CutsceneInLeatherFrame, false);
            Check.Bool("modern: a cutscene in the leather frame", modern.CutsceneInLeatherFrame, true);
            Check.Bool("classic: the help beside the sliding frame", classic.HelpOverPicture, false);
            Check.Bool("modern: the help over the picture", modern.HelpOverPicture, true);

            // The attack kind's sources, named for IUWUiScheme.AttackKindSource.
            Check.Int("attack kind: three sources", System.Enum.GetValues(typeof(UWAttackKindSource)).Length, 3);
        }
    }
}
