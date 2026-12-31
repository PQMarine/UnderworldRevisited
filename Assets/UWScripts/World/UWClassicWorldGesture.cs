using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE CLASSIC SCHEME'S CLICKS INTO THE WORLD, both games': the right button's gesture in the view window - the press
    /// measured once (UWWorldSight), what it does decided by UWClickRules for the command mode (look, get, use, talk), the kind
    /// of target and the game, and carried out here (Apply), the drag threshold that puts a pickable thing on the pointer, the
    /// release -, and the use mode's right click into the view window. The game's tick runs it behind its screens' gates; the
    /// modern scheme's world input is UWModernWorldInput.
    /// </summary>
    public sealed class UWClassicWorldGesture
    {
        private UWInput Input => _scene.Input;

        private readonly UWSceneObjects _scene;

        /// <summary>The right button in the 3D view: pressed once, read once - see UWWorldPointer.</summary>
        private readonly UWWorldPointer _pointer;

        /// <summary>The open right-button gesture - what the press decided it to be (UWClickRules).</summary>
        private UWClickRules.GestureKind _gesture;

        /// <summary>The command at the press: another one chosen while the button is down ends the gesture.</summary>
        private UWCommandMode _mode;

        public UWClassicWorldGesture(UWSceneObjects scene)
        {
            _pointer = new UWWorldPointer(scene);
            _scene = scene;
        }

        private UWGameSession Session => _scene.Session;

        /// <summary>The right button, which the player may put onto a key (UWMouseButtons).</summary>
        private InputAction Button => _scene.PlayerControls.Player.Interact;

        /// <summary>In the fight mode the right button is the weapon's, with a thing on the pointer the click places it.</summary>
        private bool IsButtonTaken
        {
            get
            {
                UWInventoryModel inventory = Session.PlayerState.Inventory;

                return Session.Command.IsFight || (inventory != null && inventory.CursorItem != null);
            }
        }

        /// <summary>
        /// The frame's step: a press begins the gesture, an open one goes on. IN THE FIGHT MODE THE RIGHT BUTTON IS THE WEAPON
        /// AND NOTHING ELSE: no look, no use - the attack takes it at the weapon's stage (UWSessionAttack.Run). A right click
        /// that jumps during a cursor movement is used up (UWPlayerInput.ConsumesRightClick). isPressFree false: this frame's
        /// press was another's (a waiting spell's or a drop's).
        /// </summary>
        public void Update(bool isPressFree = true)
        {
            // Asked in every frame: it keeps the press until the button is up again.
            bool jumps = _scene.JumpTakesRightClick;

            if (isPressFree && !jumps && _scene.UiScheme.Policy.WorldInput == UWWorldInputKind.RightButtonGesture
                && Input.Mouse.PressedFree(Button) && !IsButtonTaken)
                Begin();

            UpdatePointer();
        }

        /// <summary>The right button's open gesture ends without acting - the weapon's release takes
        /// the button (UWSessionAttack).</summary>
        public void CancelPointer()
        {
            _pointer.Cancel();
        }

        private void Cancel()
        {
            _pointer.Cancel();
            _gesture = UWClickRules.GestureKind.None;
        }

        /// <summary>
        /// The press: what lies under the pointer is measured ONCE - the frontmost thing (or the
        /// wall or floor texture), and the pickable thing behind a blood pool or bone pile (one
        /// UWWorldPicker measurement). UWItemDrag does not run its own raycast, and its click
        /// threshold is the shared UWWorldPointer.DragThreshold, so the two cannot disagree on small movements.
        /// </summary>
        private void Begin()
        {
            Vector2 mousePos = Input.Pointer.Position;
            UWWorldPointer.Aim aim = new UWWorldPointer.Aim { PressPosition = mousePos };

            // With Original, outside the small 3D view window (e.g. right click on the backpack or
            // paper doll panel, see UWItemDrag) no world raycast - the UI does not block the physics
            // query, a raycast from there would hit invisible geometry behind the UI. The modern
            // view fills the screen, nothing lies outside it (IUWUiScheme.IsPointerOutsideView).
            bool outsideGameArea = _scene.UiScheme.IsPointerOutsideView(mousePos);

            // BEYOND THE SIGHT NOTHING IS THERE: the original draws only as deep as the light allows,
            // and what is not drawn cannot be aimed at - neither looked at nor used (see
            // UWWorldSight.Sees). The aim then stays empty and the look answers "You see nothing.".
            if (!outsideGameArea)
                _scene.Sight.Aim(_scene.Sight.MeasureAt(mousePos), out aim.Frontmost, out aim.ChunkDescription, out aim.Pickable);

            _pointer.Begin(aim);
            _mode = Session.Command.Mode;

            // WHAT THE PRESS DOES is a rule, not code here: UWClickRules knows the mode, the kind of
            // target and whether the press was in the viewport, and says what to do and whether the
            // gesture stays open.
            Apply(UWClickRules.OnPress(_mode, Classify(aim), !outsideGameArea, Session.Game.Facts), aim);
        }

        /// <summary>The kind of thing under the pointer, as UWClickRules tells them apart. A
        /// pickable thing counts as such even behind a blood pool or a bone pile.</summary>
        private static UWClickRules.TargetKind Classify(UWWorldPointer.Aim aim)
        {
            if (aim.Pickable != null)
                return UWClickRules.TargetKind.Pickable;

            if (aim.Frontmost == null)
                return aim.ChunkDescription != null ? UWClickRules.TargetKind.Geometry : UWClickRules.TargetKind.Nothing;

            // A door's frame has the wall's words and no record (UWObjectSpawner.SpawnDoorFrames): a wall to the modes, as in
            // the original - the lintel gets "You cannot use that.", not the reach's refusal.
            if (aim.Frontmost.ObjectData == null)
                return UWClickRules.TargetKind.Geometry;

            // Get uses the first game's silver tree and the second game's frost, one number (player_3dget).
            if (aim.Frontmost.ObjectData.ID == UWObjectIds.SilverTree)
                return UWClickRules.TargetKind.UsedByGet;

            return aim.Frontmost.IsCreature ? UWClickRules.TargetKind.Creature : UWClickRules.TargetKind.Thing;
        }

        /// <summary>Carries out what UWClickRules decided, on the aim of the press.</summary>
        private void Apply(UWClickRules.Decision decision, UWWorldPointer.Aim aim)
        {
            switch (decision.Action)
            {
                case UWClickRules.ActionKind.Look:
                    UWLookService.Of(Session).LookAtTarget(aim.Frontmost, aim.ChunkDescription);
                    break;

                case UWClickRules.ActionKind.Message:
                    Session.Presentation.AddGeneralMessage(decision.MessageIndex);
                    break;

                case UWClickRules.ActionKind.TakeToPointer:
                case UWClickRules.ActionKind.BeginDrag:
                    // Both put the thing onto the pointer within the hand's reach ("That is too far
                    // away to take." otherwise); the drag of the default state additionally marks the
                    // gesture as used up, so the release does not use the thing as well.
                    if (aim.Pickable != null)
                    {
                        int refusal = UWReachMeasure.TakeRefusal(Session, aim.Pickable);

                        if (refusal >= 0)
                            Session.Presentation.AddGeneralMessage(refusal);

                        if (refusal >= 0 || UWUsePort.Of(Session).TakeOntoPointer(aim.Pickable))
                            _pointer.DragConsumed = true;
                    }
                    break;

                case UWClickRules.ActionKind.Talk:
                    Session.Talk.TalkTo(aim.Frontmost.ObjectData);
                    break;

                case UWClickRules.ActionKind.TalkToThing:
                    Session.Talk.TalkTo((aim.Frontmost ?? aim.Pickable).ObjectData);
                    break;

                case UWClickRules.ActionKind.Use:
                    Session.Use.Use(aim.Frontmost.ObjectData);
                    break;

                // Out of reach nothing is said, unlike a use.
                case UWClickRules.ActionKind.UseInReach:
                    if (Session.PlayerReach.ForUse(aim.Frontmost.ObjectData, false) == UWPlayerReach.Result.Reached)
                        Session.Use.Use(aim.Frontmost.ObjectData);
                    break;

                case UWClickRules.ActionKind.TalkOrUse:
                    _scene.WorldInput.Use.TalkOrUse(aim.Frontmost);
                    break;
            }

            _gesture = decision.Gesture;

            if (_gesture == UWClickRules.GestureKind.None)
                _pointer.Cancel();
        }

        /// <summary>
        /// The gesture after the press: the drag threshold and the release, both answered by
        /// UWClickRules (which knows the gesture the press opened). The threshold decides:
        /// from the sixth pixel a pickable thing follows the
        /// pointer at once, anything else is used ON THE RELEASE after the threshold was crossed;
        /// within the threshold one may jitter. A remembered creature or thing (talk and use mode)
        /// is acted on by any release.
        /// </summary>
        private void UpdatePointer()
        {
            if (!_pointer.IsPressed)
                return;

            bool released = Button.WasReleasedThisFrame();

            // Combat mode switched on, another command chosen, or something put on the pointer, while the button was held:
            // the gesture is over, the release must not use anything. The same when the button came up while a screen held the
            // game and this did not run.
            if (IsButtonTaken || Session.Command.Mode != _mode || (!released && !Button.IsPressed()))
            {
                Cancel();
                return;
            }

            UWWorldPointer.Aim aim = _pointer.Current;

            UWWorldPointer.EventKind pointerEvent = _pointer.Poll(Input.Pointer.Position, released);

            // Modern has no dragging, its pickup sits in the use.
            if (pointerEvent == UWWorldPointer.EventKind.DragStarted && _scene.UiScheme.Policy.WorldDragPicksUp)
                Apply(UWClickRules.OnDragThreshold(_gesture, Classify(aim)), aim);

            // A drag that starts and ends in the same frame is a release after a drag too.
            bool ends = pointerEvent == UWWorldPointer.EventKind.ReleasedAsClick
                || pointerEvent == UWWorldPointer.EventKind.ReleasedAfterDrag
                || (pointerEvent == UWWorldPointer.EventKind.DragStarted && !_pointer.IsPressed);

            if (ends)
            {
                Apply(UWClickRules.OnRelease(_gesture, pointerEvent != UWWorldPointer.EventKind.ReleasedAsClick,
                    _pointer.DragConsumed), aim);
            }
        }

        /// <summary>Use mode: the right button in the view window puts the held item onto what is
        /// there, UWItemDrag applies it (and keeps the clicks on the inventory - the anvil and the
        /// oil flask go the other way round). Outside the view window nothing happens here. Also while the left button walks:
        /// mous_in_3d's GameInputMode 2 asks no button.</summary>
        public void UpdateUseModeInWorld()
        {
            if (!Input.Mouse.PressedFree(Button) || _scene.ItemDrag == null)
                return;

            Vector2 mousePos = Input.Pointer.Position;

            if (_scene.UiScheme.IsPointerOutsideView(mousePos))
                return;

            _scene.ItemDrag.ApplyUseModeItemInWorld(mousePos);
        }
    }
}
