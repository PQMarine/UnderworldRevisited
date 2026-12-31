using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLICKS THAT ARE NO BLOW AND NO LOOK (its GameInputMode 1 to 3): the one a waiting spell takes for its aim
    /// or its target (UWPendingSpell), the one a carried thing takes for what it is used on (UWPlayerUseOn), and the press that
    /// puts the pointer's thing into the world. In the modern scheme the bag windows hold a thing used on another and read its
    /// click (UWModernBagDrag), and nothing of it waits here. One for the program (UWSceneUw2.Waiting); the session is asked at
    /// the call. The world view runs it at the attack's stage.
    /// </summary>
    public sealed class UWWaitingClickUw2
    {
        private UWInput Input => _scene.Input;

        private readonly UWSceneObjects _scene;

        /// <summary>The frame a right press put the thing on the pointer into the world.</summary>
        private int _dropFrame = -1;

        public UWWaitingClickUw2(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWSceneUw2 Uw2 => _scene.Uw2;

        /// <summary>The second game's world stands: only then a session has something to wait with.</summary>
        private bool InWorld => Uw2.WorldView != null;

        private UWPendingSpell Spell => UWPendingSpell.Of(_scene.Session);

        private UWPlayerUseOn UseOn => UWPlayerUseOn.Of(_scene.Session);

        /// <summary>The click belongs to the waiting spell or the waiting use: while one waits, and in the frame its click
        /// released or spent it - no blow and no look start from that click.</summary>
        public bool TookClick => InWorld && (Spell.TookClick || UseOn.IsOnPointer || UseOn.TookClickThisFrame);

        /// <summary>This frame's press put the pointer's thing down (TakeDropPress).</summary>
        public bool DropTookPress => _dropFrame == Time.frameCount;

        /// <summary>
        /// THE PRESS THAT PUTS THE POINTER'S THING DOWN IS NO BLOW (with the fight mode on, the weapon would wind up as well):
        /// mous_in_3d with GameInputMode 1 hands the press to DoSpecialActions(0x17) and waits for
        /// the button to come up (mouse_release), player_3dattack never sees it. The view drops the thing at its input's stage,
        /// so a later look at the pointer would find it empty and aim.
        /// </summary>
        public void TakeDropPress()
        {
            _dropFrame = Time.frameCount;
        }

        /// <summary>nail_1area's target mode (GameInputMode 2, force_mouse_cursor(0x1076)): a class 7 spell waits for the
        /// clicked thing - or a carried thing used on another on this game's pointer (UseThing, UWPlayerUseOn), the same
        /// input mode.</summary>
        public bool HasTarget => InWorld && (Spell.IsTargetSpellPending || UseOn.IsOnPointer);

        /// <summary>A missile or a target spell waits, or a carried thing for what it is used on.</summary>
        public bool HasAny => InWorld && (Spell.IsTargeting || UseOn.IsOnPointer);

        /// <summary>Escape lets a waiting target spell go, its mana unpaid, and a waiting use-on ends.</summary>
        public void CancelTarget()
        {
            Spell.CancelTarget();

            if (UseOn.IsOnPointer)
                UseOn.Cancel();
        }

        /// <summary>
        /// mous_in_inv's case 2 (uw2 ui/INTERACT.C): the waiting spell or use on a thing in the inventory, clicked on the
        /// classic page or in the modern bags - no reach to test. A creature spell finds no creature there and ends unpaid; the
        /// thing spells work on it as in the world (UWObjectSpellCastUw2, carried); a waiting use goes to its actor. False when
        /// neither waits.
        /// </summary>
        public bool ApplyToItem(UWObject item)
        {
            if (item == null || !InWorld)
                return false;

            if (UseOn.IsOnPointer)
            {
                UseOn.ApplyOnCarried(item);

                return true;
            }

            return Spell.ResolveInInventory(item, UWPendingSpellState.InventoryPolicy.Modern)
                == UWPendingSpellState.InventoryClickOutcome.CastOnItem;
        }

        /// <summary>The waiting use's click goes where the waiting spell's does: the classic pointer in the view,
        /// the modern free pointer, or the crosshair in the look.</summary>
        private void ApplyUseOnWherePointed()
        {
            if (!Uw2.IsModernScheme || (!Input.Pointer.IsLookLocked && Input.Pointer.HasMouse))
                UseOn.ApplyAt(Input.Pointer.Position);
            else
                UseOn.ApplyAtCrosshair();
        }

        /// <summary>The click that aims the waiting spell (UWPendingSpell.UpdateTargeting), or the waiting use's: the classic
        /// right button in the view, the modern left button under the free pointer (not on a window) or the attack button
        /// through the crosshair.</summary>
        public void Update()
        {
            if (!UseOn.IsOnPointer)
            {
                Spell.UpdateTargeting();

                return;
            }

            if (!Uw2.IsBusy && !UseOn.BeganThisFrame && TryReadClick(out Ray _))
                ApplyUseOnWherePointed();
        }

        /// <summary>The waiting spell's or use's click this frame and the ray it goes along.</summary>
        public bool TryReadClick(out Ray ray)
        {
            ray = default(Ray);

            UWGameScreenUw2 screen = Uw2.Screen;

            if (screen == null)
                return false;

            if (Uw2.IsModernScheme)
            {
                // THE LEFT BUTTON UNDER THE FREE POINTER, as on the first game (UWModernUiScheme.TryGetSpellTargetPoint; casting
                // from the hollow with the runes open needs the click to release it - the runes and the
                // bags hold the world's attack button) - or the attack button in the look. On a window the window has the
                // click: the rune page and the hollow, the bags, the bar.
                bool free = !Input.Pointer.IsLookLocked && Input.Pointer.HasMouse;
                bool pressed = free ? Input.Mouse.LeftPressed : Uw2.ModernAttack != null && Input.Mouse.PressedFree(Uw2.ModernAttack);

                if (!pressed || (free && screen.Scene.Modern.IsOverUi(Input.Pointer.Position)))
                    return false;

                ray = UWAttackPort.Of(_scene.Session).ShotRay;

                return true;
            }

            if (_scene.PlayerControls == null || !Input.Mouse.PressedFree(_scene.PlayerControls.Player.Interact)
                || !screen.ClassicScreen.IsInView(Input.Pointer.Position))
                return false;

            ray = _scene.Sight.RayAt(Input.Pointer.Position);

            return true;
        }
    }
}
