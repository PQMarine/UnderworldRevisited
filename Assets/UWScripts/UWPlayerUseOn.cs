using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// What a game gives the use-on mode (UWPlayerUseOn): its lines, its classic pointer, how a thing in the world is found
/// and reached, and the rows that act on a target (the per-game actions, D42).
/// </summary>
public interface IUWUseOnSeat
{
    DataImport Data { get; }

    void Say(string psLine);

    /// <summary>The modern scheme's bag windows, which show the waiting thing and take its click there; null where the
    /// game's own pointer does (the classic scheme).</summary>
    UWModernBags BagsForUse { get; }

    /// <summary>The classic pointer becomes the thing (UseThing's force_mouse_cursor(item)).</summary>
    void HoldOnPointer(UWObject pOItem);

    void ReleasePointer();

    /// <summary>Whether the waiting thing acts on a thing in the world at all (the first game's anvil and oil flask act
    /// only on a carried thing; a click in the view only ends their mode).</summary>
    bool TakesWorldTarget(UWObject pOItem);

    /// <summary>The thing under a screen point of the view, null for none.</summary>
    UWEntityInfo TargetAt(Vector2 pOScreenPoint, UWObject pOItem);

    /// <summary>The thing under the crosshair, null for none.</summary>
    UWEntityInfo TargetAtCrosshair(UWObject pOItem);

    /// <summary>The waiting thing is the game's pole, which reaches twice as far (UsingPole).</summary>
    bool IsPole(UWObject pOItem);

    /// <summary>The target mode's refusal, "You cannot reach that." in the game's block 1 (mous_in_3d).</summary>
    void SayCannotReach();

    /// <summary>The thing's second half on a thing in the world, in reach.</summary>
    void OnWorld(UWObject pOItem, UWEntityInfo pOTarget);

    /// <summary>Whether the mode stays after a carried target (the first game's pole: UsePoleOn clears neither the
    /// pointer nor the input mode, and mous_in_inv does not either).</summary>
    bool KeepsOnCarried(UWObject pOItem);

    /// <summary>The thing's second half on a carried thing.</summary>
    void OnCarried(UWObject pOItem, UWObject pOTarget);
}

/// <summary>
/// A THING USED ON ANOTHER, ONCE FOR BOTH GAMES AND BOTH SCHEMES (cleanup plan 2 phase E2, E7d, 2026-12-10; D38 ends):
/// UseThing (obj/OBJUSE.C in both originals) says "Use &lt;name&gt; on what?", makes the thing the pointer and waits in
/// GameInputMode 2 for the click that names the target - a key, the lockpick, the pole, the anvil, the oil flask, the
/// rock hammer, the bones and their kind. Until E7d the waiting thing stood in four places: the first game's inventory
/// model (UseModeItem, the classic use mode UWClassicUseMode), the modern bag windows (UWModernBagDrag), and twice in
/// the second game's UWAttackUw2 (its own wait, and the pair it handed to the bag windows), each with its own begin,
/// its own sequence for the click and its own end.
///
/// HERE: the one waiting thing (Item), the begin (the question, who shows it), the click's sequence - the mode ends, a
/// thing in the world is found, reached (or "You cannot reach that.") and handed to the game's row; a carried thing goes
/// to the row at once - and the end. WHO SHOWS IT AND READS THE CLICK stays where the screens differ: the classic
/// pointer of each game (the first game's icon and inventory clicks in UWClassicUseMode, its right button in the view
/// in UWClassicWorldGesture; the second game's pointer picture in UWGameScreenUw2 and its clicks in UWAttackUw2), and the
/// modern bag windows for both games (UWModernBagDrag: the picture, the bags opened and the pointer freed for a thing
/// from the world, the left click, the right button and Escape that let go). WHAT THE THING DOES ON ITS TARGET is the
/// game's (IUWUseOnSeat.OnWorld, OnCarried: UWItemTargetUse over UWItemTargetRules, UWLockUseUw2 and UWToolUseUw2).
///
/// THE CLASSIC POINTER LETS GO BEFORE THE THING ACTS, THE BAG WINDOWS AFTER IT: the first game's repair question hides
/// the pointer and remembers it as shown (UWClassicUseMode until E7d), and what the bag windows opened goes back only
/// once that question stands (UWModernBagDrag.EndUsePresentation).
/// </summary>
public sealed class UWPlayerUseOn
{
    private readonly IUWUseOnSeat mISeat;

    private static UWPlayerUseOn msCurrent;

    private static UWGameSession msSession;

    private UWPlayerUseOn(IUWUseOnSeat pISeat)
    {
        mISeat = pISeat;
    }

    /// <summary>The running game's use-on mode. ONE PER SESSION: a new game or a loaded one (UWGameSession.Begin)
    /// starts with nothing waiting - the thing that waited belongs to the game left behind.</summary>
    public static UWPlayerUseOn Current
    {
        get
        {
            UWGameSession lOSession = UWGameSession.Current;

            if (msCurrent == null || !ReferenceEquals(msSession, lOSession))
            {
                msSession = lOSession;
                msCurrent = new UWPlayerUseOn(lOSession.Game.Game == UWGame.Uw2
                    ? (IUWUseOnSeat)new UWUseSeatUw2() : new UWUseSeatUw1());
            }

            return msCurrent;
        }
    }

    /// <summary>Where a use that asks for its target comes from.</summary>
    public enum FromEnum
    {
        /// <summary>A carried thing used in the inventory.</summary>
        Carried,

        /// <summary>A thing standing in the world (the anvil, the pole on the floor), or a tool for a carried thing from
        /// the modern action bar: the bag windows open and the pointer frees for the click, and both go back after it.</summary>
        World,

        /// <summary>The modern action bar's tool with a target in the world: the crosshair's target at once, no wait
        /// (decided per user 2026-10-03, there is no pointer to choose with).</summary>
        Crosshair
    }

    /// <summary>UseThing's ObjectActing: the thing waiting for what it is used on; null while none waits.</summary>
    public UWObject Item { get; private set; }

    /// <summary>The bag windows show the waiting thing (the modern scheme), not the game's pointer.</summary>
    private bool mbInBags;

    private int miBeganFrame = -1;

    private int miClickFrame = -1;

    public bool IsWaiting => Item != null;

    /// <summary>The thing waits on the game's own pointer (the classic scheme).</summary>
    public bool IsOnPointer => Item != null && !mbInBags;

    /// <summary>The thing waits in the modern bag windows.</summary>
    public bool IsInBags => Item != null && mbInBags;

    /// <summary>The thing on the game's own pointer, null for none - the pointer's picture.</summary>
    public UWObject PointerItem => IsOnPointer ? Item : null;

    /// <summary>The mode began this frame: the click that began it is not its click too.</summary>
    public bool BeganThisFrame => miBeganFrame == Time.frameCount;

    /// <summary>
    /// THE MODE'S CLICK IS ITS OWN (per user, 2026-11-29: in the second game the lockpick's click on a door opened the
    /// door's menu too): the click ends the mode on the press, and a world's pointer input that runs later in the same
    /// frame found the mode over and took the press for a click on the world. Both games' world inputs leave this frame's
    /// press alone - no attack, no look and no menu from it.
    /// </summary>
    public bool TookClickThisFrame => miClickFrame == Time.frameCount;

    /// <summary>
    /// UseThing: the thing waits for its target and asks "Use &lt;name&gt; on what?" (UWItemMessages.UseOnWhat, the one
    /// sentence of both games). A target spell waiting gives way, as the one input mode has one owner. From the
    /// crosshair nothing waits: the thing acts on what the crosshair shows.
    /// </summary>
    public void Begin(UWObject pOItem, FromEnum peFrom)
    {
        if (pOItem == null)
            return;

        if (peFrom == FromEnum.Crosshair)
        {
            fUseAtCrosshair(pOItem);

            return;
        }

        UWPendingSpell.Current?.CancelTarget();

        UWModernBags lOBags = mISeat.BagsForUse;

        // Another thing still waiting on the pointer gives it up; the bag windows take the new thing as they are.
        if (IsOnPointer && lOBags != null)
            mISeat.ReleasePointer();

        Item = pOItem;
        mbInBags = lOBags != null;
        miBeganFrame = Time.frameCount;

        if (lOBags != null)
            lOBags.PresentUse(peFrom == FromEnum.World);
        else
            mISeat.HoldOnPointer(pOItem);

        mISeat.Say(UWItemMessages.UseOnWhat(mISeat.Data, pOItem.ID));
    }

    /// <summary>
    /// The click on a carried thing (mous_in_inv's case 2), null for a click on an empty place: the mode ends and the
    /// thing's row has the target. The mode stays where the game keeps it (IUWUseOnSeat.KeepsOnCarried).
    /// </summary>
    public void ApplyOnCarried(UWObject pOTarget)
    {
        UWObject lOItem = Item;

        if (lOItem == null)
            return;

        miClickFrame = Time.frameCount;

        if (pOTarget != null && mISeat.KeepsOnCarried(lOItem))
        {
            mISeat.OnCarried(lOItem, pOTarget);

            return;
        }

        bool lbInBags = fEndState();

        if (pOTarget != null)
            mISeat.OnCarried(lOItem, pOTarget);

        fEndBags(lbInBags);
    }

    /// <summary>The click in the view at a screen point (mous_in_3d's case 2): the mode ends, whatever is there.</summary>
    public void ApplyAt(Vector2 pOScreenPoint)
    {
        UWObject lOItem = Item;

        if (lOItem == null)
            return;

        miClickFrame = Time.frameCount;

        bool lbInBags = fEndState();

        if (mISeat.TakesWorldTarget(lOItem))
            fActInWorld(lOItem, mISeat.TargetAt(pOScreenPoint, lOItem));

        fEndBags(lbInBags);
    }

    /// <summary>The waiting thing on what the crosshair shows, as the click in the view (the second game's use key and
    /// its attack button in the look).</summary>
    public void ApplyAtCrosshair()
    {
        UWObject lOItem = Item;

        if (lOItem == null)
            return;

        miClickFrame = Time.frameCount;

        bool lbInBags = fEndState();

        if (mISeat.TakesWorldTarget(lOItem))
            fActInWorld(lOItem, mISeat.TargetAtCrosshair(lOItem));

        fEndBags(lbInBags);
    }

    /// <summary>A click that names no target (on a window, beside the slots): the mode ends, the click was its own.</summary>
    public void EndByClick()
    {
        miClickFrame = Time.frameCount;
        Cancel();
    }

    /// <summary>The mode ends without a target (the right button, Escape, the pointer locked, the bags shut, the scheme
    /// left): the thing stays where it is.</summary>
    public void Cancel()
    {
        fEndBags(fEndState());
    }

    /// <summary>
    /// THE ACTION BAR'S TOOL: no wait, the crosshair's target at once - out of reach "You cannot reach that.", on
    /// nothing nothing happens. NOT WHILE A SPELL WAITS FOR ITS TARGET (the first game's rule since 2026-10-03; the
    /// second game let the spell go and used the tool until E7d).
    /// </summary>
    private void fUseAtCrosshair(UWObject pOItem)
    {
        if (UWPendingSpell.Current?.IsTargeting == true || !mISeat.TakesWorldTarget(pOItem))
            return;

        fActInWorld(pOItem, mISeat.TargetAtCrosshair(pOItem));
    }

    /// <summary>The thing on a thing in the world: nothing there, nothing happens - not even a refusal (confirmed by
    /// user for the pole and the key); out of reach the reach's refusal, which comes before the one about a wrong
    /// target; else the game's row.</summary>
    private void fActInWorld(UWObject pOItem, UWEntityInfo pOTarget)
    {
        if (pOTarget == null)
            return;

        // mous_in_3d's reach in the target mode (UWPlayerReach, E7f; the seat's row until then).
        if (UWReachMeasure.ForUse(pOTarget, mISeat.IsPole(pOItem)) != UWPlayerReach.Result.Reached)
        {
            mISeat.SayCannotReach();

            return;
        }

        mISeat.OnWorld(pOItem, pOTarget);
    }

    /// <summary>Nothing waits any more; the classic pointer lets go at once. True when the bag windows showed the thing:
    /// they let go after it acted (fEndBags).</summary>
    private bool fEndState()
    {
        if (Item == null)
            return false;

        bool lbInBags = mbInBags;

        Item = null;
        mbInBags = false;

        if (!lbInBags)
            mISeat.ReleasePointer();

        return lbInBags;
    }

    private static void fEndBags(bool pbInBags)
    {
        if (pbInBags && UWModernBags.Instance != null)
            UWModernBags.Instance.EndUsePresentation();
    }
}
