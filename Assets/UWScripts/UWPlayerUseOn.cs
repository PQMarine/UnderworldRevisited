using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// What a game gives the use-on mode's presentation (UWPlayerUseOn): its seated session use, its classic pointer, the
/// modern bag windows and how a thing in the world is found. The rest - the line, the reach, the second halves and the
/// mode's end - is the core's since G-f3e-3b (UWSessionUse, UWUseOn).
/// </summary>
public interface IUWUseOnSeat
{
    /// <summary>The session's use with the game's scene seat in it (UWUseSceneUw1.Use, UWUseSceneUw2.Use).</summary>
    UWSessionUse Use { get; }

    /// <summary>The modern scheme's bag windows, which show the waiting thing and take its click there; null where the
    /// game's own pointer does (the classic scheme).</summary>
    UWModernBags BagsForUse { get; }

    /// <summary>The classic pointer becomes the thing (UseThing's force_mouse_cursor(item)).</summary>
    void HoldOnPointer(UWObject pOItem);

    void ReleasePointer();

    /// <summary>The thing under a screen point of the view, null for none.</summary>
    UWEntityInfo TargetAt(Vector2 pOScreenPoint, UWObject pOItem);

    /// <summary>The thing under the crosshair, null for none.</summary>
    UWEntityInfo TargetAtCrosshair(UWObject pOItem);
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
/// HERE SINCE G-f3e-3b (D168, D170 (a)) THE PRESENTATION ONLY: the waiting thing, its line, the reach, the second halves
/// and the mode's end are the core's (UWSessionUse.Waiting, BeginUseOn, ApplyOnWorld, ApplyOnCarried, CancelUseOn;
/// UWUseOn); here who shows it (the classic pointer or the bag windows), the thing a click in the view names, and the
/// frame guards. WHO SHOWS IT AND READS THE CLICK stays where the screens differ: the classic
/// pointer of each game (the first game's icon and inventory clicks in UWClassicUseMode, its right button in the view
/// in UWClassicWorldGesture; the second game's pointer picture in UWGameScreenUw2 and its clicks in UWAttackUw2), and the
/// modern bag windows for both games (UWModernBagDrag: the picture, the bags opened and the pointer freed for a thing
/// from the world, the left click, the right button and Escape that let go). WHAT THE THING DOES ON ITS TARGET is the
/// core's (IUWUseVariant.ActOn: UWUseOn.ActOnUw1 over UWItemTargetRules, UWUseOn.ActOnUw2).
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

    /// <summary>UseThing's ObjectActing, the session's (UWSessionUse.Waiting): the thing waiting for what it is used on;
    /// null while none waits.</summary>
    public UWObject Item => msSession != null ? msSession.Use.Waiting : null;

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
    /// UseThing: the thing waits for its target and asks "Use &lt;name&gt; on what?" (UWSessionUse.BeginUseOn, with the
    /// pole's status pass), shown on the pointer or in the bag windows. A target spell waiting gives way, as the one input
    /// mode has one owner. From the crosshair nothing waits: the thing acts on what the crosshair shows.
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

        mbInBags = lOBags != null;
        miBeganFrame = Time.frameCount;

        if (lOBags != null)
            lOBags.PresentUse(peFrom == FromEnum.World);
        else
            mISeat.HoldOnPointer(pOItem);

        mISeat.Use.BeginUseOn(pOItem);
    }

    /// <summary>
    /// The click on a carried thing (mous_in_inv's case 2), null for a click on an empty place: the core hands the thing
    /// its target and ends the mode, but the pole's (UsePoleOn, both games); the bag windows let go after it.
    /// </summary>
    public void ApplyOnCarried(UWObject pOTarget)
    {
        if (Item == null)
            return;

        miClickFrame = Time.frameCount;

        bool lbInBags = mbInBags;

        mISeat.Use.ApplyOnCarried(pOTarget);

        if (Item == null)
            fEndBags(lbInBags);
    }

    /// <summary>The click in the view at a screen point (mous_in_3d's case 2): the thing there, if any, gets the second
    /// half when in reach; the mode ends, whatever is there.</summary>
    public void ApplyAt(Vector2 pOScreenPoint)
    {
        UWObject lOItem = Item;

        if (lOItem == null)
            return;

        fApplyInWorld(mISeat.TargetAt(pOScreenPoint, lOItem));
    }

    /// <summary>The waiting thing on what the crosshair shows, as the click in the view (the second game's use key and
    /// its attack button in the look).</summary>
    public void ApplyAtCrosshair()
    {
        UWObject lOItem = Item;

        if (lOItem == null)
            return;

        fApplyInWorld(mISeat.TargetAtCrosshair(lOItem));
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
        bool lbInBags = IsInBags;

        if (Item != null)
            mISeat.Use.CancelUseOn();

        fEndBags(lbInBags);
    }

    /// <summary>The core ended the wait (IUWUseScene.UseOnEnded): the classic pointer lets go at once, before the thing
    /// acts (the first game's repair question hides it); the bag windows let go after it (the callers' fEndBags).</summary>
    public void OnEnded()
    {
        bool lbInBags = mbInBags;

        mbInBags = false;

        if (!lbInBags)
            mISeat.ReleasePointer();
    }

    /// <summary>The click's thing in the view to the core (its record; a picture without one names nothing).</summary>
    private void fApplyInWorld(UWEntityInfo pOTarget)
    {
        miClickFrame = Time.frameCount;

        bool lbInBags = mbInBags;

        mISeat.Use.ApplyOnWorld(pOTarget != null ? pOTarget.ObjectData : null);
        fEndBags(lbInBags);
    }

    /// <summary>
    /// THE ACTION BAR'S TOOL: no wait, the crosshair's target at once (UWSessionUse.UseOnWorld) - out of reach "You cannot
    /// reach that.", on nothing nothing happens. NOT WHILE A SPELL WAITS FOR ITS TARGET (the first game's rule since
    /// 2026-10-03; the second game let the spell go and used the tool until E7d).
    /// </summary>
    private void fUseAtCrosshair(UWObject pOItem)
    {
        if (UWPendingSpell.Current?.IsTargeting == true)
            return;

        UWEntityInfo lOTarget = mISeat.TargetAtCrosshair(pOItem);

        if (lOTarget != null && lOTarget.ObjectData != null)
            mISeat.Use.UseOnWorld(pOItem, lOTarget.ObjectData);
    }

    private static void fEndBags(bool pbInBags)
    {
        if (pbInBags && UWModernBags.Instance != null)
            UWModernBags.Instance.EndUsePresentation();
    }
}
