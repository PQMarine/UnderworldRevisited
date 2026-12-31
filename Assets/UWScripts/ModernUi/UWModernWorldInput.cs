using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S WAY INTO THE WORLD, both games': R and the pad's trigger draw the weapon, Q looks, E
    /// tapped takes or uses and E held uses directly (the hold measured here), the free pointer's
    /// click opens a thing's menu and its drag takes the thing, where E and Q aim (under the free
    /// pointer or at the crosshair), whether the mouse buttons act in the world at all, and what the
    /// crosshair names and what the pad's A would do there. The rules are the session's; the game's tick runs it behind its
    /// screens' gates. The classic scheme's clicks are UWClassicWorldGesture.
    /// </summary>
    public sealed class UWModernWorldInput
    {
        private readonly UWSceneObjects _scene;

        public UWModernWorldInput(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWModernUi Modern => _scene.Modern;

        private UWInput Input => _scene.Input;

        private UWGameSession Session => _scene.Session;

        private UWControls.PlayerActions Actions => _scene.PlayerControls.Player;

        private bool IsFight => Session.Command.IsFight;

        /// <summary>Something hangs on the pointer: the bags' business.</summary>
        private bool HoldsThing => Session.PlayerState.Inventory != null && Session.PlayerState.Inventory.CursorItem != null;

        private bool IsPointerFree => Modern.Pointer.IsFree;

        /// <summary>Whom one talks to instead of using it: a creature, and what the game counts to them.</summary>
        private bool IsTalkedTo(UWEntityInfo thing)
        {
            return thing != null && Session.Game.Conversation.IsTalkedTo(thing.ObjectData);
        }

        /// <summary>A wall, the floor, nothing, or what only has their words (a door's frame).</summary>
        private static bool IsSurface(UWEntityInfo target)
        {
            return target == null || target.ObjectData == null;
        }

        /// <summary>Do the mouse buttons act in the world? With the pointer locked, and - when the
        /// right button is held to look around and the pointer is free otherwise - also on the world
        /// outside the modern UI's windows (UWModernPointer.WorldTakesClicks); with the weapon drawn
        /// the free pointer on the world strikes too.</summary>
        public bool MouseInWorld()
        {
            return !IsPointerFree || Modern.Pointer.WorldTakesClicks()
                || (IsFight && Modern.Pointer.FreePointerOnWorld());
        }

        /// <summary>
        /// THE MODERN SCHEME: R draws or puts away the weapon (the
        /// left button only charges and strikes with it drawn), Q
        /// looks at what the crosshair is on (the right button switches the pointer,
        /// UWModernPointer). E TAPPED does the default - what the classic right-button drag does
        /// (ModernUse); E HELD uses directly, even what could be picked up - a sack is emptied
        /// instead of taken. The tap acts on the release, the hold once
        /// ModernUseHoldSeconds have passed. The rules are the original's; only the way to them is
        /// new. Nothing here while something hangs on the pointer or a spell waits for its click, nor with the click
        /// that spent it.
        /// </summary>
        public void Update()
        {
            if (HoldsThing || UWPendingSpell.Of(Session).TookClick)
            {
                _modernUse.Cancel();
                _worldPress = false;

                return;
            }

            // Only R draws the weapon: the left button does not, so
            // outside combat it is free; drawn, it charges and strikes (UWSessionAttack, MouseInWorld).
            // The gamepad's right trigger draws the weapon as well (UWGamepad): held on, it charges
            // once the weapon is ready. The mouse button does not draw.
            bool padDraws = !IsFight && Actions.ModernAttack.WasPressedThisFrame()
                && UWGamepad.IsFromGamepad(Actions.ModernAttack) && !Input.PadPointerTakes(Actions.ModernAttack);

            if (Actions.ModernReady.WasPressedThisFrame() || padDraws)
                Modern.Session.World.ToggleFightMode();

            // THE FREE POINTER OVER THE INTERFACE: Q looks at the thing in the
            // slot under the pointer - character panel, bags, action bar -, E tapped uses it there
            // and E held does nothing (UpdateModernUseKey); they do not fall back to what the
            // crosshair aims at in the world.
            bool overUi = IsPointerFree && Input.Pointer.HasMouse
                && Modern.IsOverUi(Input.Pointer.Position);

            // Q looks - the right button switches the pointer
            // (UWModernPointer).
            // The gamepad's pointer takes its X as the right button (the PadPointer context, UWInput.PadPointerTakes).
            if (Actions.ModernLook.WasPressedThisFrame() && !Input.PadPointerTakes(Actions.ModernLook))
            {
                if (overUi)
                    UWLookService.Of(Session).LookAtUi(Input.Pointer.Position);
                else
                {
                    AimAtModern(out UWEntityInfo frontmost, out string chunk, out UWEntityInfo _);
                    UWLookService.Of(Session).LookAtTarget(frontmost, chunk);
                }
            }

            UpdateModernUseKey(overUi);

            UpdateModernPointerWorld();
        }

        // ------------------------------------------------- The free pointer in the world

        /// <summary>
        /// THE FREE POINTER ON THE WORLD (the MMO way): with the weapon put away,
        /// a left CLICK on a thing opens its MENU (TryOpenWorldMenu - on nothing, a wall or the floor
        /// nothing happens), held and DRAGGED it TAKES the thing onto the pointer (the bags open and it
        /// is put down where the button is let go - UWModernBags.BeginWorldDrag). The right button
        /// stays the pointer's everywhere outside the windows (a right click for the menu would make it
        /// depend on what lies under the pointer). E and Q act under the free pointer as well
        /// (AimAtModern). Not over a window of the modern UI, not with a thing on the pointer, not in
        /// the use mode, the split box or the menu.
        /// </summary>
        private void UpdateModernPointerWorld()
        {
            if (!Input.Pointer.HasMouse || !IsPointerFree || IsFight
                || Modern.IsBagMenuOpen || Modern.IsBagSplitOpen || Modern.IsQuestionBlocking
                || (Modern.Bags != null && Modern.Bags.IsUsingOrTookClick))
            {
                _worldPress = false;
                return;
            }

            Vector2 pointer = Input.Pointer.Position;

            if (Input.Mouse.LeftPressed)
            {
                _worldPress = !Modern.IsOverUi(pointer);

                if (_worldPress)
                {
                    _worldPressAt = pointer;
                    _scene.Sight.Aim(_scene.Sight.RayAt(pointer), out _worldPressFront, out _, out _worldPressPickable);
                }

                return;
            }

            if (!_worldPress)
                return;

            bool moved = Vector2.Distance(pointer, _worldPressAt) >= WorldDragPixels;

            if (Input.Mouse.LeftHeld && moved)
            {
                _worldPress = false;

                UWEntityInfo take = _worldPressFront != null && _worldPressFront.CanBePickedUp ? _worldPressFront : _worldPressPickable;

                if (UWWorldThings.TakeWithoutAsking(_scene, take, UWSessionHand.WholeStack, UWTakeDestination.Pointer)
                    && Modern.Bags != null)
                    Modern.Bags.BeginWorldDrag(_worldPressAt);

                return;
            }

            if (!Input.Mouse.LeftHeld)
            {
                _worldPress = false;

                if (!moved)
                    TryOpenWorldMenu(_worldPressAt);
            }
        }

        /// <summary>Screen pixels the pointer moves before a press on the world becomes a drag.</summary>
        private const float WorldDragPixels = 6f;

        private bool _worldPress;

        private Vector2 _worldPressAt;

        private UWEntityInfo _worldPressFront;

        private UWEntityInfo _worldPressPickable;

        /// <summary>Where one aims: at the classic pointer, under the modern free pointer when it is on the world, else at the
        /// crosshair. E and Q, a shot and a spell's click go along it.</summary>
        public Ray AimRay()
        {
            bool atPointer = _scene.UiScheme.Policy.AimSource == UWAimSource.PointerInView
                || (IsPointerFree && Input.Pointer.HasMouse && !Modern.IsOverUi(Input.Pointer.Position));

            return atPointer ? _scene.Sight.RayAt(Input.Pointer.Position) : _scene.Sight.CrosshairRay;
        }

        private void AimAtModern(out UWEntityInfo frontmost, out string chunk, out UWEntityInfo pickable)
        {
            _scene.Sight.Aim(AimRay(), out frontmost, out chunk, out pickable);
        }

        /// <summary>What the crosshair is on, wherever the free pointer is.</summary>
        private void AimAtCrosshair(out UWEntityInfo frontmost, out UWEntityInfo pickable)
        {
            _scene.Sight.Aim(_scene.Sight.CrosshairRay, out frontmost, out string _, out pickable);
        }

        /// <summary>The thing a menu would be for under a screen point: the frontmost thing, or the
        /// pickable one behind geometry; not a wall panel (a piece of wall).</summary>
        private UWEntityInfo WorldThingAt(Vector2 pointer, out UWEntityInfo pickableBehind)
        {
            pickableBehind = null;
            _scene.Sight.Aim(_scene.Sight.RayAt(pointer), out UWEntityInfo front, out string _, out UWEntityInfo pickable);

            UWEntityInfo target = !IsSurface(front) ? front : pickable;

            if (IsSurface(target) || IsWallPanel(target.ObjectData.ID))
                return null;

            pickableBehind = target == front ? pickable : null;
            return target;
        }

        /// <summary>Whether a thing's menu can open on this spot.</summary>
        private bool HasWorldThingAt(Vector2 pointer)
        {
            return Modern.IsActive && !HoldsThing
                && (Modern.Bags == null || !Modern.Bags.IsUsing)
                && WorldThingAt(pointer, out UWEntityInfo _) != null;
        }

        /// <summary>A left click on a thing in the world with the free pointer: its menu
        /// (UWModernBags.OpenWorldMenu) - true if there was a thing.</summary>
        private bool TryOpenWorldMenu(Vector2 pointer)
        {
            if (!HasWorldThingAt(pointer) || Modern.Bags == null)
                return false;

            UWEntityInfo target = WorldThingAt(pointer, out UWEntityInfo pickable);
            bool talks = IsTalkedTo(target);

            Modern.Bags.OpenWorldMenu(target.ObjectData, pickable != null ? pickable.ObjectData : null, talks,
                target.CanBePickedUp && !talks, pointer);

            return true;
        }

        /// <summary>The world menu's Use and Talk: the direct use of E held (ModernUseOn). Nothing for a thing that left the
        /// world, as the menu's look and take.</summary>
        public void UseThing(UWObject target, UWObject pickableBehind)
        {
            UWEntityInfo entity = _scene.PictureOf(target);

            if (entity != null)
                ModernUseOn(true, entity, _scene.PictureOf(pickableBehind));
        }

        /// <summary>The world menu's Look, as Q at the thing.</summary>
        public void LookAt(UWObject target)
        {
            UWEntityInfo entity = _scene.PictureOf(target);

            if (entity != null)
                UWLookService.Of(Session).LookAtTarget(entity, null);
        }

        /// <summary>The world menu's Pick up and Split: the thing onto the pointer, the whole or count of it.</summary>
        public bool TakeToPointer(UWObject target, int count)
        {
            return UWWorldThings.TakeWithoutAsking(_scene, _scene.PictureOf(target), count, UWTakeDestination.Pointer);
        }

        /// <summary>How long E has to be held for the direct use.</summary>
        private const float ModernUseHoldSeconds = 0.4f;

        /// <summary>E's tap and hold (UWHoldTap): the hold due ModernUseHoldSeconds after the
        /// press by the unscaled clock, the press going on until the release, which taps only before the
        /// hold and only as a release.</summary>
        private readonly UWHoldTap _modernUse = new UWHoldTap(ModernUseHoldSeconds, UWHoldTap.UseKey);

        /// <summary>How far the hold of E has come, 0 to 1, for the HUD; -1 while there is none to
        /// show (not held, just tapped, or already fired).</summary>
        public float UseHoldProgress => _modernUse.HeldSeconds >= 0.1f && !_modernUse.HoldDone && !_modernUseOnUi
            ? Mathf.Clamp01(_modernUse.HeldSeconds / ModernUseHoldSeconds) : -1f;

        /// <summary>E went down with the free pointer over the interface: its tap uses the slot there,
        /// its hold does nothing.</summary>
        private bool _modernUseOnUi;

        /// <summary>E tapped over the interface: the slot under the pointer is used, or nothing.</summary>
        private void UseAtUi(Vector2 pointer)
        {
            if (Modern.Bags != null && Modern.Bags.TryUseAt(pointer))
                return;

            if (Modern.ActionBar != null)
                Modern.ActionBar.TryUseAt(pointer);
        }

        /// <summary>Q over the interface alone, for a conversation, which holds the world: the free
        /// pointer over a window, nothing on the pointer.</summary>
        public void UpdateLookOverUi()
        {
            if (HoldsThing || !Input.Pointer.HasMouse
                || !Actions.ModernLook.WasPressedThisFrame() || Input.PadPointerTakes(Actions.ModernLook))
                return;

            Vector2 pointer = Input.Pointer.Position;

            if (Modern.IsOverUi(pointer))
                UWLookService.Of(Session).LookAtUi(pointer);
        }

        private void UpdateModernUseKey(bool overUi)
        {
            InputAction key = Actions.ModernUse;

            // The gamepad's pointer takes its A as the click (the PadPointer context, UWInput.PadPointerTakes).
            if (key.WasPressedThisFrame() && Input.PadPointerTakes(key))
            {
                _modernUse.Cancel();
                return;
            }

            if (key.WasPressedThisFrame())
            {
                _modernUse.Press(Time.unscaledTime);
                _modernUseOnUi = overUi;
                return;
            }

            if (!_modernUse.IsPressed)
                return;

            // Begun on the world and the pointer went onto a window: that press is gone.
            if (!_modernUseOnUi && overUi)
            {
                _modernUse.Cancel();
                return;
            }

            switch (_modernUse.Update(key.IsPressed(), key.WasReleasedThisFrame(), Time.unscaledTime))
            {
                case UWHoldTap.ResultEnum.Hold:
                    // Held over the interface: nothing.
                    if (!_modernUseOnUi)
                        ModernUse(true);

                    break;
                case UWHoldTap.ResultEnum.Tap:
                    // Released (not lost while a panel held the world): a tap that did not reach the hold.
                    if (!_modernUseOnUi)
                        ModernUse(false);
                    else if (overUi)
                        UseAtUi(Input.Pointer.Position);

                    break;
            }
        }

        /// <summary>
        /// The context key does WHAT THE CLASSIC RIGHT-BUTTON DRAG DOES (the
        /// default gesture of UWClickRules): over something pickable the drag takes it - here
        /// straight into the backpack, as there is no pointer to put it on, with the reach of the
        /// hand ("That is too far away to take.") -; otherwise the release uses what was under the
        /// pointer: a creature is talked to, a door, switch, lever or container is used
        /// (UWWorldUse.TalkOrUse). Besides, a shrine takes the mantra and the chained princess answers as
        /// talking to her does (IUWConversationVariant.AnswersTalk). On a wall, the floor or nothing: "You cannot use
        /// that.", as the original's use mode says there.
        ///
        /// direct (E held): no taking - the thing is used as the original's use mode uses it, and
        /// what has no use stays where it is.
        /// </summary>
        private void ModernUse(bool direct)
        {
            AimAtModern(out UWEntityInfo frontmost, out string _, out UWEntityInfo pickable);
            ModernUseOn(direct, frontmost, pickable);
        }

        private void ModernUseOn(bool direct, UWEntityInfo frontmost, UWEntityInfo pickable)
        {
            UWEntityInfo take = frontmost != null && frontmost.CanBePickedUp ? frontmost : pickable;

            if (!direct && take != null && !IsTalkedTo(take))
            {
                UWWorldThings.TakeWithoutAsking(_scene, take, UWSessionHand.WholeStack, UWTakeDestination.Pack);

                return;
            }

            if (IsSurface(frontmost))
            {
                // Geometry in front with something pickable behind it (direct use only - the default
                // took it above): that thing.
                if (pickable != null)
                    _scene.WorldInput.Use.TalkOrUse(pickable);
                else
                    Session.Presentation.AddGeneralMessage(Session.Game.Facts.Objects.NothingToUseString);

                return;
            }

            if (Session.Game.Conversation.AnswersTalk(Session, frontmost.ObjectData))
                Session.Talk.TalkTo(frontmost.ObjectData);
            else
                _scene.WorldInput.Use.TalkOrUse(frontmost);
        }

        /// <summary>The first of the two wall panels, 0x16E and 0x16F.</summary>
        private const int WallPanelObjectId = 0x16E;

        /// <summary>
        /// WHAT THE PAD'S A (E) DOES with what the crosshair is on, for the button hint under it
        /// (UWModernHud): ModernUseOn's tap without acting - "Pick up" what can be
        /// taken, "Talk" to a creature or a thing that answers, "Use" anything else - and null where
        /// the tap does nothing (a wall, the floor, beyond the sight).
        /// </summary>
        public string CrosshairPadVerb()
        {
            AimAtCrosshair(out UWEntityInfo frontmost, out UWEntityInfo pickable);

            UWEntityInfo take = frontmost != null && frontmost.CanBePickedUp ? frontmost : pickable;

            if (take != null && !IsTalkedTo(take))
                return UWText.T("hud.crosshair.pick_up");

            if (IsSurface(frontmost))
                return null;

            if (IsTalkedTo(frontmost))
                return UWText.T("hud.crosshair.talk");

            // A closed secret door gives no hint, as the wall it looks like (HidesFromCrosshair).
            if (HidesFromCrosshair(frontmost.ObjectData.ID))
                return null;

            return Session.Game.Conversation.AnswersTalk(Session, frontmost.ObjectData)
                ? UWText.T("hud.crosshair.talk") : UWText.T("hud.crosshair.use");
        }

        /// <summary>
        /// A CLOSED SECRET DOOR STAYS A WALL ON THE CROSSHAIR (GitHub issue 31): in the original
        /// one has to click, and the label comes with every turn of the view. The label and the pad's hint
        /// would name what a Look would, but a Look is a deliberate click in the original ("You see a secret door.", no
        /// skill check). So neither names a closed secret door; the
        /// Look reveals it and a use opens it as in the original. An open one is a passage and keeps its name.
        /// </summary>
        public static bool HidesFromCrosshair(int objectId)
        {
            return objectId == UWObjectIds.SecretDoor;
        }

        /// <summary>A wall panel (0x16E, 0x16F, "special tmap obj"), a piece of wall in both games: no name, no menu.</summary>
        public static bool IsWallPanel(int objectId)
        {
            return objectId == WallPanelObjectId || objectId == WallPanelObjectId + 1;
        }

        /// <summary>
        /// WHAT THE CROSSHAIR IS ON, for the label under it (UWModernHud): the thing's bare
        /// name out of string block 4 ("goblin", "door"), plural for a stack. Without the look's
        /// side effects (identifying, trap search, look triggers); nothing for walls, floors,
        /// wall panels, geometry and what lies beyond the sight.
        /// </summary>
        public string CrosshairTargetName()
        {
            AimAtCrosshair(out UWEntityInfo frontmost, out UWEntityInfo pickable);

            UWEntityInfo target = IsSurface(frontmost) ? pickable : frontmost;

            if (IsSurface(target))
                return null;

            // A WALL PANEL (0x16E/0x16F, "special tmap obj") is a piece of wall - the look describes
            // its wall texture; it gets no name, as a wall gets none.
            if (IsWallPanel(target.ObjectData.ID))
                return null;

            if (HidesFromCrosshair(target.ObjectData.ID))
                return null;

            return NameOf(target);
        }

        /// <summary>
        /// The bare name of block 4, plural for a real stack only (UWObject.IsStack: a quantity field above 1 alone would make
        /// a special property name an enchanted piece as many); a bridge named after its floor by the very name the look
        /// gives it (the trapdoor in the shaft on UW2 level 49 says "Bridge").
        /// </summary>
        private string NameOf(UWEntityInfo target)
        {
            // A BRIDGE DISGUISED AS ITS FLOOR has no label, as a floor has none (UWItemDescriptions.BridgeLooksLikeItsFloor).
            if (UWItemDescriptions.BridgeLooksLikeItsFloor(target.ObjectData, _scene.Level))
                return null;

            if (target.NamedByTexture && !string.IsNullOrEmpty(target.Description))
                return Session.Texts.Grammar.ChunkLabel(target.Description);

            UWObject targetObject = target.ObjectData;

            return Session.Texts.ObjectName(targetObject.ID, targetObject.IsStack, false, null);
        }

        /// <summary>
        /// A LOCKED DOOR UNDER THE CROSSHAIR (GitHub issue 30): true for a closed, locked door, with
        /// the id of the key in the bags that fits it (the modern scheme's automatic key, UWDoorUse.KeyAtHand) or -1 for
        /// none. UWModernCrosshair shows the key's picture beside the name, or the crossed-out key icon
        /// (UWKeyIconBuilder). The original's Look names no lock; the first try tells it anyway, and the modern scheme
        /// uses the key by itself, so seeing which one gives nothing more away than the next click.
        /// </summary>
        public bool TryGetCrosshairLock(out int keyId)
        {
            keyId = -1;

            // Without the automatic key the crosshair shows none (UWWorldUse.KeyUsedAutomatically, one switch for both).
            if (!_scene.WorldInput.Use.KeyUsedAutomatically)
                return false;

            AimAtCrosshair(out UWEntityInfo frontmost, out UWEntityInfo pickable);

            if (IsSurface(frontmost) || HidesFromCrosshair(frontmost.ObjectData.ID))
                return false;

            UWDoor door = frontmost.GetComponentInParent<UWDoor>();

            if (door == null || !door.Actor.IsClosed || !door.Actor.IsLocked)
                return false;

            UWObject key = Session.DoorUse.KeyAtHand(door.Actor);

            keyId = key != null ? key.ID : -1;

            return true;
        }
    }
}
