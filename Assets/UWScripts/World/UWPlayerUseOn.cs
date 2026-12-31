using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A THING USED ON ANOTHER, ONCE FOR BOTH GAMES AND BOTH SCHEMES:
    /// UseThing (obj/OBJUSE.C in both originals) says "Use &lt;name&gt; on what?", makes the thing the pointer and waits in
    /// GameInputMode 2 for the click that names the target - a key, the lockpick, the pole, the anvil, the oil flask, the
    /// rock hammer, the bones and their kind.
    ///
    /// HERE THE PRESENTATION ONLY: the waiting thing, its line, the reach, the second halves
    /// and the mode's end are the core's (UWSessionUse.Waiting, BeginUseOn, ApplyOnWorld, ApplyOnCarried, CancelUseOn;
    /// UWUseOn); here who shows it (the classic pointer or the bag windows), the thing a click in the view names, and the
    /// frame guards. WHO SHOWS IT AND READS THE CLICK is where the screens differ: the classic
    /// pointer of each game (the first game's icon and inventory clicks in UWClassicUseMode, its right button in the view
    /// in UWClassicWorldGesture; the second game's pointer picture in UWGameScreenUw2 and its clicks in UWWaitingClickUw2), and the
    /// modern bag windows for both games (UWModernBagDrag: the picture, the bags opened and the pointer freed for a thing
    /// from the world, the left click, the right button and Escape that let go). WHAT THE THING DOES ON ITS TARGET is the
    /// core's (IUWUseVariant.ActOn: UWUseOn.ActOnUw1 over UWItemTargetRules, UWUseOn.ActOnUw2).
    ///
    /// THE CLASSIC POINTER LETS GO BEFORE THE THING ACTS, THE BAG WINDOWS AFTER IT: the first game's repair question hides
    /// the pointer and remembers it as shown (UWClassicUseMode), and what the bag windows opened goes back only
    /// once that question stands (UWModernBagDrag.EndUsePresentation).
    /// </summary>
    public sealed class UWPlayerUseOn
    {
        private readonly UWUsePort _port;

        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        public UWPlayerUseOn(UWGameSession session, UWSceneObjects scene, UWUsePort port)
        {
            _session = session;
            _scene = scene;
            _port = port;
        }

        /// <summary>A game's use-on mode, its session's port's (UWUsePort.UseOn). ONE PER SESSION: a new game or a loaded one
        /// starts with nothing waiting - the thing that waited belongs to the game left behind.</summary>
        public static UWPlayerUseOn Of(UWGameSession session) => ((UWUsePort)session.Ports.Use).UseOn;

        /// <summary>Where a use that asks for its target comes from.</summary>
        public enum FromEnum
        {
            /// <summary>A carried thing used in the inventory.</summary>
            Carried,

            /// <summary>A thing standing in the world (the anvil, the pole on the floor), or a tool for a carried thing from
            /// the modern action bar: the bag windows open and the pointer frees for the click, and both go back after it.</summary>
            World,

            /// <summary>The modern action bar's tool with a target in the world: the crosshair's target at once, no wait
            /// (there is no pointer to choose with).</summary>
            Crosshair
        }

        /// <summary>Where the carried use at hand came from, for the mode it may begin (the pack and the bags: Carried; the
        /// action bar: World or Crosshair). Set by UseCarried for the one use.</summary>
        public FromEnum From { get; private set; } = FromEnum.Carried;

        /// <summary>A piece used up leaves from wherever it lies (the modern bags and bar), not from the classic click's source
        /// slot. Set by UseCarried for the one use.</summary>
        public bool IsFromAnywhere { get; private set; }

        /// <summary>A carried thing used (the classic page, the bags, the action bar) through the session
        /// (UWSessionUse.UseCarried), from from; anywhere: from the modern scheme, a piece used up leaves from wherever it
        /// lies.</summary>
        public UWUseOutcome UseCarried(UWObject item, FromEnum from, bool anywhere)
        {
            From = from;
            IsFromAnywhere = anywhere;

            try
            {
                return _session.Use.UseCarried(item);
            }
            finally
            {
                From = FromEnum.Carried;
                IsFromAnywhere = false;
            }
        }

        /// <summary>UseThing's ObjectActing, the session's (UWSessionUse.Waiting): the thing waiting for what it is used on;
        /// null while none waits.</summary>
        public UWObject Item => _session.Use.Waiting;

        /// <summary>The bag windows show the waiting thing (the modern scheme), not the game's pointer.</summary>
        private bool _inBags;

        private int _beganFrame = -1;

        private int _clickFrame = -1;

        public bool IsWaiting => Item != null;

        /// <summary>The thing waits on the game's own pointer (the classic scheme).</summary>
        public bool IsOnPointer => Item != null && !_inBags;

        /// <summary>The thing waits in the modern bag windows.</summary>
        public bool IsInBags => Item != null && _inBags;

        /// <summary>The thing on the game's own pointer, null for none - the pointer's picture.</summary>
        public UWObject PointerItem => IsOnPointer ? Item : null;

        /// <summary>The mode began this frame: the click that began it is not its click too.</summary>
        public bool BeganThisFrame => _beganFrame == Time.frameCount;

        /// <summary>
        /// THE MODE'S CLICK IS ITS OWN: the click ends the mode on the press, and a world's pointer input that runs later in the
        /// same frame would find the mode over and take the press for a click on the world (in the second game the lockpick's
        /// click on a door would open the door's menu too). Both games' world inputs leave this frame's
        /// press alone - no attack, no look and no menu from it.
        /// </summary>
        public bool TookClickThisFrame => _clickFrame == Time.frameCount;

        /// <summary>
        /// UseThing: the thing waits for its target and asks "Use &lt;name&gt; on what?" (UWSessionUse.BeginUseOn, with the
        /// pole's status pass), shown on the pointer or in the bag windows. A target spell waiting gives way, as the one input
        /// mode has one owner. From the crosshair nothing waits: the thing acts on what the crosshair shows.
        /// </summary>
        public void Begin(UWObject item, FromEnum from)
        {
            if (item == null)
                return;

            if (from == FromEnum.Crosshair)
            {
                UseAtCrosshair(item);

                return;
            }

            UWPendingSpell.Of(_session).CancelTarget();

            UWModernBags bags = _port.BagsForUse;

            // Another thing still waiting on the pointer gives it up; the bag windows take the new thing as they are.
            if (IsOnPointer && bags != null)
                _port.ReleasePointer();

            _inBags = bags != null;
            _beganFrame = Time.frameCount;

            if (bags != null)
                bags.PresentUse(from == FromEnum.World);
            else
                _port.HoldOnPointer(item);

            _session.Use.BeginUseOn(item);
        }

        /// <summary>
        /// The click on a carried thing (mous_in_inv's case 2), null for a click on an empty place: the core hands the thing
        /// its target and ends the mode, but the pole's (UsePoleOn, both games); the bag windows let go after it.
        /// </summary>
        public void ApplyOnCarried(UWObject target)
        {
            if (Item == null)
                return;

            _clickFrame = Time.frameCount;

            bool inBags = _inBags;

            _session.Use.ApplyOnCarried(target);

            if (Item == null)
                EndBags(inBags);
        }

        /// <summary>The click in the view at a screen point (mous_in_3d's case 2): the thing there, if any, gets the second
        /// half when in reach; the mode ends, whatever is there.</summary>
        public void ApplyAt(Vector2 screenPoint)
        {
            if (Item == null)
                return;

            ApplyInWorld(_port.TargetAt(screenPoint));
        }

        /// <summary>The waiting thing on what the crosshair shows, as the click in the view (the second game's use key and
        /// its attack button in the look).</summary>
        public void ApplyAtCrosshair()
        {
            if (Item == null)
                return;

            ApplyInWorld(_port.TargetAtCrosshair());
        }

        /// <summary>A click that names no target (on a window, beside the slots): the mode ends, the click was its own.</summary>
        public void EndByClick()
        {
            _clickFrame = Time.frameCount;
            Cancel();
        }

        /// <summary>The mode ends without a target (the right button, Escape, the pointer locked, the bags shut, the scheme
        /// left): the thing stays where it is.</summary>
        public void Cancel()
        {
            bool inBags = IsInBags;

            if (Item != null)
                _session.Use.CancelUseOn();

            EndBags(inBags);
        }

        /// <summary>The core ended the wait (IUWUsePort.UseOnEnded): the classic pointer lets go at once, before the thing
        /// acts (the first game's repair question hides it); the bag windows let go after it (the callers' EndBags).</summary>
        public void OnEnded()
        {
            bool inBags = _inBags;

            _inBags = false;

            if (!inBags)
                _port.ReleasePointer();
        }

        /// <summary>The click's thing in the view to the core (its record; a picture without one names nothing).</summary>
        private void ApplyInWorld(UWEntityInfo target)
        {
            _clickFrame = Time.frameCount;

            bool inBags = _inBags;

            _session.Use.ApplyOnWorld(target != null ? target.ObjectData : null);
            EndBags(inBags);
        }

        /// <summary>
        /// THE ACTION BAR'S TOOL: no wait, the crosshair's target at once (UWSessionUse.UseOnWorld) - out of reach "You cannot
        /// reach that.", on nothing nothing happens. NOT WHILE A SPELL WAITS FOR ITS TARGET.
        /// </summary>
        private void UseAtCrosshair(UWObject item)
        {
            if (UWPendingSpell.Of(_session).IsTargeting)
                return;

            UWEntityInfo target = _port.TargetAtCrosshair();

            if (target != null && target.ObjectData != null)
                _session.Use.UseOnWorld(item, target.ObjectData);
        }

        private void EndBags(bool inBags)
        {
            if (inBags && _scene.Modern.Bags != null)
                _scene.Modern.Bags.EndUsePresentation();
        }
    }
}
