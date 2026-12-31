using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S PORT OF THE ATTACK: the fight button - the modern attack action, the classic right button -, where its
    /// press aims, the pointer in the classic view, the screens that keep the button up, what else may take the press (a waiting
    /// spell, a drop, the fight command off), the hand's fight command and modal screens, the aim from the pointer in the missile
    /// window and the eyes. Over the screen and the session controller of the scene in play; in the main menu
    /// there are none, and nothing is read. player_weapon's kind at the begin and the status before the blow are the session's
    /// attack's.
    /// </summary>
    public sealed class UWAttackPortUw2 : UWAttackPort
    {
        private UWInput Input => Scene.Input;

        private UWSceneUw2 Uw2 => Scene.Uw2;

        public UWAttackPortUw2(UWGameSession session, UWSceneObjects scene)
            : base(session, scene)
        {
        }

        public override bool HoldsWeapon => false;

        /// <summary>A screen of its own stops the blow where it is; without the screen or the vitals the attack does not
        /// run.</summary>
        public override bool HoldsAttack
        {
            get
            {
                UWPlayerPolicyUw2 vitals = Session.PlayerState.PolicyUw2;

                return IsModal || Uw2.Screen == null || vitals == null || vitals.Vitals == null;
            }
        }

        /// <summary>The hand's fight command: the modern scheme has no fight icon (R chooses the command there); a modern
        /// conversation puts the weapon away while it is open.</summary>
        public override bool FightCommand => Session.Command.IsFight
            && !(Uw2.IsModernScheme && Scene.Screens.IsConversationOpen);

        public override bool IsModal => Uw2.IsModalOpen;

        public override bool IsBusy => Uw2.IsBusy;

        /// <summary>The button and the pointer: its place in the classic view for the pointer's ninth, and its height on the
        /// screen for the modern free pointer's third.</summary>
        public override void WriteInput(UWSessionAttack attack)
        {
            UWGameScreenUw2 screen = Uw2.Screen;
            Vector2 pointer = Input.Pointer.Position;

            attack.TakeInput(ReadDevicesFrom(screen), Scene.UiScheme.AttackKindSource, screen.Viewport.ViewHeightOf(pointer),
                screen.Viewport.ViewAcrossOf(pointer), pointer.y / Mathf.Max(1f, Screen.height));
        }

        /// <summary>A classic press counts with the fight command on (player_attack's swing comes from the 3D view's fight
        /// mode); not the click a spell or a drop took.</summary>
        public override bool PressFree(in UWAttackFrameInput frame)
        {
            UWGameScreenUw2 screen = Uw2.Screen;

            return !Uw2.Waiting.TookClick && !Uw2.Waiting.DropTookPress && screen != null && CanAim()
                && (Uw2.IsModernScheme || Session.PlayerState.IsWeaponDrawn);
        }

        public override bool CanBegin(in UWAttackFrameInput frame)
        {
            return Uw2.Screen != null && CanAim();
        }

        /// <summary>player_settr in the classic scheme.</summary>
        protected override bool TryAimAtPointer(out int heading, out int pitch)
        {
            UWGameScreenUw2 screen = Uw2.Screen;

            if (Uw2.IsModernScheme || screen == null)
            {
                heading = 0;
                pitch = 0;

                return false;
            }

            screen.Viewport.PointerInMissileWindow(Input.Pointer.Position, out int x, out int y);
            UWPlayerThrow.GetMissileAimUw2(Session, x, y, out heading, out pitch);

            return true;
        }

        private bool CanAim()
        {
            UWInventoryModel inventory = Session.PlayerState.Inventory;

            return !IsBusy && inventory != null && inventory.CursorItem == null;
        }

        /// <summary>
        /// The fight button from the devices (UWAttackFrameInput): its press and hold - the modern attack action, the
        /// classic right button -, where the press aims (the modern world and not one of its windows, or the classic view),
        /// where a shot may go off (the modern world and not one of its windows, as the first
        /// game's; the classic view; the pad wherever). The kind is the attack's.
        /// </summary>
        private UWAttackFrameInput ReadDevicesFrom(UWGameScreenUw2 screen)
        {
            bool modern = Uw2.IsModernScheme;
            bool inView = screen != null && screen.ClassicScreen.IsInView(Input.Pointer.Position);
            bool modernWorld = Scene.WorldInput.Modern.MouseInWorld();
            InputAction button = AttackButton;
            UWAttackFrameInput frame = new UWAttackFrameInput
            {
                WentDown = button != null && Input.Mouse.PressedFree(button),
                Held = button != null && button.IsPressed(),
                PointerAimsAtWorld = modern ? modernWorld : inView,
                Column = UWAttackFrameInput.NoColumn
            };

            if (frame.WentDown)
            {
                // THE MODERN BLOW AIMS AT THE WORLD, as the first game's (UWModernUiScheme.PressAimsAtWorld: a click on a
                // window with the free pointer does not strike; the same mechanisms as UW1).
                frame.FromPad = modern && UWGamepad.IsFromGamepad(button);
                frame.AimsAtWorld = modern
                    ? frame.FromPad || modernWorld
                    : inView;
            }

            frame.PointerInWorld = frame.AimsAtWorld;

            return frame;
        }

        /// <summary>The fight button by the scheme, as the first game's: the right one, which the player may put onto a key, or
        /// the modern attack action.</summary>
        private InputAction AttackButton => Scene.PlayerControls == null ? null
            : Uw2.IsModernScheme ? Uw2.ModernAttack : Scene.PlayerControls.Player.Interact;
    }
}
