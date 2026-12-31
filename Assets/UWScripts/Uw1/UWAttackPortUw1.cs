using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE FIRST GAME'S PORT OF THE ATTACK: the weapon button by the scheme - the right one in the original, the left one
    /// or the pad's trigger in the modern scheme -, where its press went down, the pointer in the classic view window, the
    /// screens that hold the attack (the mantra, a window of the modern scheme, a page waiting; the caller stops it for a
    /// conversation, a prompt and a window picture: HoldsWeapon) and the aim from the pointer in the view window. Without the
    /// scene's interface (noclip switches it off) nothing is read. The weapon in hand following the equipment is the session's
    /// (UWGameSession.StepWeaponInHand). The attack itself is the session's (UWSessionAttack), for both games.
    /// </summary>
    public sealed class UWAttackPortUw1 : UWAttackPort
    {
        private UWInput Input => Scene.Input;

        public UWAttackPortUw1(UWGameSession session, UWSceneObjects scene)
            : base(session, scene)
        {
        }

        /// <summary>The button that charges and releases the weapon: the right one in the original,
        /// the left one in the modern scheme - or the gamepad's right trigger (ModernAttack).</summary>
        private InputAction AttackButton()
        {
            UWControls.PlayerActions input = Scene.ControlScheme.Controls.Player;

            return Scene.UiScheme.Policy.RightButtonAttacks ? input.Interact : input.ModernAttack;
        }

        /// <summary>
        /// A CONVERSATION STOPS THE WEAPON. In the original the conversation is a
        /// modal loop and the game loop stands still meanwhile: a combat mode toggled from the weapon hand during the
        /// conversation (see UWItemDrag) draws the weapon only once the conversation has ended, the same for sheathing and
        /// for a strike. THE OTHER MODAL SCREENS STOP IT TOO:
        /// the swing's frames and its blow are jobs of the original's main loop (uw1 ui/PANELS.C:336-379
        /// adjust_weapon, ui/INTERACT.C:225 player_attack, game/UWEDIT.C:119), which stands still under the map, a yes/no
        /// question or a window picture; paging and the options hold the clock already. Otherwise a blow released before M
        /// would land behind the map.
        /// </summary>
        public override bool HoldsWeapon
        {
            get
            {
                if (Scene.Screens.IsConversationOpen)
                    return true;

                UWControlScheme scheme = Scene.ControlScheme;
                UWGameUI ui = Scene.GameUi;

                return (scheme != null && scheme.IsUIModalOpen)
                    || Scene.Prompts.IsAskingYesNo
                    || (ui != null && ui.Pictures != null && ui.Pictures.IsWindowPictureVisible);
            }
        }

        /// <summary>The first game's hand reads the session player's drawn weapon; it has no fight command.</summary>
        public override bool FightCommand => false;

        public override bool IsModal => false;

        /// <summary>The mantra, a window of the modern scheme (the world input blocked), a page waiting: player_attack does
        /// not run, and afterwards the button as it is then decides.</summary>
        public override bool HoldsAttack
        {
            get
            {
                UWControlScheme scheme = Scene.ControlScheme;

                return Scene.GameUi == null || scheme == null || scheme.IsWorldInputBlocked || Scene.Prompts.IsChanting
                    || Scene.Scroll.IsWaitingForPage;
            }
        }

        public override bool IsBusy => false;

        /// <summary>The button and the pointer: its place in the classic view window for the pointer's ninth - THE COLUMN COUNTS
        /// TOO, as in the original -, in the middle without the interface, and its height on the screen for the modern free
        /// pointer's third.</summary>
        public override void WriteInput(UWSessionAttack attack)
        {
            Vector2 pointer = Input.Pointer.Position;
            UWGameUI ui = Scene.GameUi;

            attack.TakeInput(ReadDevices(), Scene.UiScheme.AttackKindSource,
                ui != null ? ui.ClassicScreen.GetVerticalFractionInGameArea(pointer) : 0.5f,
                ui != null ? ui.ClassicScreen.GetHorizontalFractionInGameArea(pointer) : 0.5f,
                pointer.y / Mathf.Max(1f, Screen.height));
        }

        /// <summary>
        /// What the attack button did, from AttackButton and the scheme. WHERE THE BUTTON
        /// WENT DOWN decides for the whole time it is held: a press over the UI never
        /// charges the weapon, not even while the button stays down and the weapon becomes ready. THE WEAPON BUTTON: the right
        /// one in the original, the left one in the modern scheme, where the right button looks.
        /// </summary>
        private UWAttackFrameInput ReadDevices()
        {
            InputAction button = AttackButton();
            UWAttackFrameInput frame = new UWAttackFrameInput
            {
                WentDown = button.WasPressedThisFrame(),
                Held = button.IsPressed(),
                WentUp = button.WasReleasedThisFrame(),
                PointerAimsAtWorld = Scene.UiScheme.PressAimsAtWorld(false),
                PointerInWorld = Scene.WorldInput.Modern.MouseInWorld()
            };

            if (frame.WentDown)
            {
                // While the gamepad's pointer drives, its trigger is the left mouse button
                // (the PadPointer context, UWInput.PadPointerTakes): the strike goes where the pointer is,
                // as with the mouse.
                frame.FromPad = UWGamepad.IsFromGamepad(button) && !Input.PadPointerTakes(button);

                // In the classic view window; the modern scheme: on the world, not on a window of its
                // UI (a drag from a bag onto the world must not strike) - IUWUiScheme.PressAimsAtWorld.
                frame.AimsAtWorld = Scene.UiScheme.PressAimsAtWorld(frame.FromPad);
            }

            return frame;
        }

        /// <summary>Not the press that pages a long text: in combat mode the right click
        /// through [MORE] would start a swing once the last page came.</summary>
        public override bool PressFree(in UWAttackFrameInput frame)
        {
            return !Scene.Scroll.HoldsInput;
        }

        /// <summary>
        /// IN COMBAT MODE THE WEAPON BUTTON IS THE WEAPON AND NOTHING ELSE, and no striking while
        /// sheathing or drawing (the attack waits for the ready hand). Not while a held button drives
        /// the cursor (UWPlayerInput.ConsumesRightClick); the mouse's pointer in the world (a detached camera's held button
        /// once struck with the weapon animation), the pad's wherever.
        /// </summary>
        public override bool CanBegin(in UWAttackFrameInput frame)
        {
            return Session.Command.IsFight && !Scene.JumpTakesRightClick
                && (Session.PlayerState.Attack.FromPad || frame.PointerInWorld);
        }

        /// <summary>The pointer in the view window (InitPlayerProjectilesValues), without the interface the modern aim.</summary>
        protected override bool TryAimAtPointer(out int heading, out int pitch)
        {
            UWGameUI ui = Scene.GameUi;

            if (Scene.UiScheme.Policy.AimSource != UWAimSource.PointerInView || ui == null)
            {
                heading = 0;
                pitch = 0;

                return false;
            }

            UWPlayerThrow.GetPointerInView(ui, Input.Pointer.Position, out int x, out int y);
            UWPlayerThrow.GetMissileAim(Session, x, y, out heading, out pitch);

            return true;
        }
    }
}
