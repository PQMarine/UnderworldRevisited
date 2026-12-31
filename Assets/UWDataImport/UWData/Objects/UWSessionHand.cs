#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>Where a thing taken from the world goes.</summary>
    public enum UWTakeDestination
    {
        /// <summary>Onto the pointer (player_3dget's DoInventoryDrag): the classic drag, Get, the free pointer, a menu.</summary>
        Pointer,

        /// <summary>Into the pack, onto a stack or into a bag that takes it (UWInventoryModel.TryStoreAnywhere): the first
        /// game's modern E, which has no pointer to put it on; a pack without room keeps it in the world.</summary>
        Pack
    }

    /// <summary>What a take did.</summary>
    public enum UWTakeOutcome
    {
        /// <summary>Nothing taken; a refusal has said why.</summary>
        Refused,

        /// <summary>The stack's count is being asked; the answer goes to UWSessionHand.AnswerCount.</summary>
        Asked,

        /// <summary>Taken (the whole or a part).</summary>
        Taken
    }

    /// <summary>What putting the thing on the pointer into the world did.</summary>
    public enum UWDropOutcome
    {
        /// <summary>Nothing on the pointer.</summary>
        Nothing,

        /// <summary>No room in front: the line and the sound, the thing stays on the pointer.</summary>
        NoRoom,

        /// <summary>Put down in front of the player.</summary>
        Dropped,

        /// <summary>Thrown.</summary>
        Thrown
    }

    /// <summary>
    /// THE PORT OF THE HAND: what the core cannot do itself - the count box, the trap hosts the triggers fire through. The
    /// picture of a thing taken goes with the world's ObjectRemoved (UWWorldView), of one put down with its placement. Each game's front end is one. Without a port the
    /// rules run: a stack is taken whole, no trigger fires.
    /// </summary>
    public interface IUWHandPort
    {
        /// <summary>Opens the game's count box for a stack (AskHowMany, the most maximum); its answer comes back through
        /// UWSessionHand.AnswerCount. False when the front end asks nothing here: the stack is taken whole.</summary>
        bool AskCount(UWObject obj, int maximum);

        /// <summary>What the pointer held went down without a click (UWSessionHand.DropPointerThing): the picture's drag ends.</summary>
        void PointerThingDropped();
    }

    /// <summary>
    /// THE PLAYER'S HAND IN THE WORLD: taking a thing from the
    /// world and putting the thing on the pointer into it, one path for both games in the original's order, on the
    /// session's world, motion, missiles and the session player's inventory, record and vitals. The picture chooses the
    /// target (the picker, the pointer's place in the view window) and hands it over; the core carries it out at once and
    /// answers.
    ///
    /// TAKE (player_3dget, release_3d; uw1 and uw2 ui/INTERACT.C): the reach (InPickRange, BlockingTerrain: the game's
    /// lines) - the count asked for a stack (AskHowMany: the core holds the question) - the weight of the count
    /// (EncumCheck) - the game's steps before player_grabbed (the second game's guarded book, the moonstone) - the theft -
    /// a part of a stack is counted off and the rest stays; the whole fires its pick-up trigger (checkTrap mode 2) while
    /// it still lies there and leaves its tile - the second game's plates with release - onto the pointer or into the pack.
    ///
    /// DROP OR THROW (ReturnObject; uw1 and uw2 combat/MISSILE.C): from the game's row of the view window up the thing is
    /// thrown (missile_fire, class 0xF, its properties along); else it is put down a little in front of the player where
    /// it fits (can_place twice, UWMobileWorld.FindDropSpot), a lit light put out; without room the game's line and
    /// sound and it stays on the pointer. Then the moonstone is noted and the second game's plates feel it.
    /// </summary>
    public sealed class UWSessionHand
    {
        /// <summary>A count that takes the stack whole.</summary>
        public const int WholeStack = 0;

        /// <summary>A count the front end asks for (AskHowMany); a single thing or no port takes the whole.</summary>
        public const int AskCount = -1;

        /// <summary>missile_class 0xF: what the player throws (ReturnObject).</summary>
        public const int ThrownAmmoType = 0xF;

        private readonly UWGameSession _session;

        private UWObject? _asked;

        private UWTakeDestination _askedTo;

        public UWSessionHand(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The front end's port; null without one.</summary>
        private IUWHandPort? Port => _session.Ports.Hand;

        /// <summary>A stack's count is being asked (AnswerCount takes the answer).</summary>
        public bool IsAskingCount => _asked != null;

        /// <summary>The thing whose count is asked, null when none is.</summary>
        public UWObject? AskedThing => _asked;

        // ------------------------------------------------- Take

        /// <summary>
        /// Takes a thing from the world (the picture judged it pickable): count pieces of a stack (WholeStack for all,
        /// AskCount to ask the player), to to. A new take drops a question still open.
        /// </summary>
        public UWTakeOutcome Take(UWObject obj, int count, UWTakeDestination to)
        {
            _asked = null;

            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (obj == null || inventory == null || (to == UWTakeDestination.Pointer && inventory.CursorItem != null))
                return UWTakeOutcome.Refused;

            // InPickRange and BlockingTerrain: game_sprint(inrange + ...) in the game's block 1.
            UWObjectFacts objects = _session.Game.Facts.Objects;
            int refusal = UWPlayerReach.TakeRefusalString(_session.PlayerReach.ForTake(obj), objects);
            UWPickupRules.Result reach = _session.PickupRules.Check(obj, WholeStack, refusal < 0, null, refusal, objects);

            if (!reach.CanTake)
            {
                Say(reach.MessageIndex);

                return UWTakeOutcome.Refused;
            }

            int total = obj.PieceCount;

            // AskHowMany after the reach, before the weight.
            if (count == AskCount && total > 1 && Port != null)
            {
                _asked = obj;
                _askedTo = to;

                if (Port.AskCount(obj, total))
                    return UWTakeOutcome.Asked;

                _asked = null;
            }

            return TakeCount(obj, count > 0 ? Math.Min(count, total) : total, to);
        }

        /// <summary>The count box's answer: so many pieces of the asked stack are taken; 0 (or less) cancels. Refused
        /// without a question open.</summary>
        public UWTakeOutcome AnswerCount(int count)
        {
            UWObject? obj = _asked;

            _asked = null;

            if (obj == null || count <= 0)
                return UWTakeOutcome.Refused;

            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (inventory == null || (_askedTo == UWTakeDestination.Pointer && inventory.CursorItem != null))
                return UWTakeOutcome.Refused;

            return TakeCount(obj, Math.Min(count, obj.PieceCount), _askedTo);
        }

        /// <summary>player_3dget from EncumCheck on: the weight of the count, the game's steps, the theft, then the part
        /// counted off or the whole off its tile.</summary>
        private UWTakeOutcome TakeCount(UWObject obj, int count, UWTakeDestination to)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            UWSessionWorld world = _session.World;
            UWPickupRules.Result weight = _session.PickupRules.Check(obj, count, true, inventory, -1, _session.Game.Facts.Objects);

            if (!weight.CanTake)
            {
                Say(weight.MessageIndex);

                return UWTakeOutcome.Refused;
            }

            if (inventory == null)
                return UWTakeOutcome.Refused;

            bool part = count < obj.PieceCount;

            // The targets of the triggers in it come along (UWObject.ResolveContentsDeep), before it leaves the tile.
            if (!part && world.CurrentLevel != null)
                obj.ResolveContentsDeep(world.CurrentLevel.Masterlist);

            // The pack first: without room the thing stays in the world before anyone is angered (the first game's modern
            // E: a full backpack must not stop every pickup).
            if (to == UWTakeDestination.Pack && (part || !inventory.TryStoreAnywhere(obj)))
            {
                Say(_session.Game.Texts.GeneralMessage(UWStringIds.NoPlaceToPutMessage));

                return UWTakeOutcome.Refused;
            }

            IUWHandVariant hand = _session.Game.Hand;
            UWHandFacts handFacts = _session.Game.Facts.Hand;
            Action<string> say = SayLine;

            hand.BeforeGrabbed(_session, obj, say);

            // PICKING UP IS THE THEFT, the moment the thing leaves its place (player_grabbed before release_3d).
            if (world.LevelWorld != null)
                _session.TheftRules.ThingGrabbed(obj, say);

            if (part)
            {
                // The asked part is taken, the rest stays where it lies (AskHowMany's split).
                inventory.TakeFromStack(obj, count);
                CheckPlates(handFacts, obj, UWTrapRulesUw2.ReleaseMode);

                return UWTakeOutcome.Taken;
            }

            // release_3d: the pick-up trigger while the thing still lies on its tile (checkTrap mode 2), then Obj_Rem.
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            if (hosts != null)
                _session.Game.Traps.SetOff(_session, UWTriggerKind.PickUp, obj, -1, -1, UWTrapRules.Setter.Player, 0, hosts);

            if (world.CurrentLevel != null)
                world.OwnWorld.Objects.Remove(obj);

            CheckPlates(handFacts, obj, UWTrapRulesUw2.ReleaseMode);

            if (to == UWTakeDestination.Pointer)
            {
                inventory.PickUpToCursor(obj);
                inventory.NotifyChanged();
            }

            return UWTakeOutcome.Taken;
        }

        // ------------------------------------------------- Drop or throw

        /// <summary>
        /// ReturnObject: the thing on the pointer into the world, the pointer at x, y of the game's view window (X from
        /// the left, Y from the bottom, the original's coordinates; the picture maps the screen onto it). From the game's
        /// row up it is thrown; else put down in front, a throw whose start is blocked too.
        /// </summary>
        public UWDropOutcome DropOrThrow(int x, int y)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            UWObject? obj = inventory != null ? inventory.CursorItem : null;

            if (inventory == null || obj == null)
                return UWDropOutcome.Nothing;

            IUWHandVariant hand = _session.Game.Hand;
            UWHandFacts handFacts = _session.Game.Facts.Hand;

            if (y >= handFacts.ThrowRow && Throw(obj, x, y, handFacts))
            {
                LeftPointer(inventory, obj, hand);

                return UWDropOutcome.Thrown;
            }

            if (!PutDown(obj))
            {
                Say(handFacts.NoSpaceToDropString);
                _session.Presentation.PlaySoundAtPlayer(handFacts.NoSpaceSound, handFacts.NoSpaceVolume);

                return UWDropOutcome.NoRoom;
            }

            LeftPointer(inventory, obj, hand);

            // The thing put down arrives on its square (obj_deal, then check_pplate's enter).
            CheckPlates(handFacts, obj, UWTrapRulesUw2.EnterMode);

            return UWDropOutcome.Dropped;
        }

        /// <summary>punt_mouse_obj's near_mob_put_at(ThePlayer, CursorObjPtr, 6, 0).</summary>
        private const int PointerDropRange = 6;

        /// <summary>
        /// WHAT THE POINTER HOLDS GOES DOWN (uw2 game/SKILLS.C punt_mouse_obj; uw1 player_is_dead the same): the player dies or
        /// wakes from the Void. Around his place and height, whatever the pointer shows - it always leaves the pointer, no room
        /// or not. False when nothing was held.
        /// </summary>
        public bool DropPointerThing()
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            UWObject? obj = inventory != null ? inventory.CursorItem : null;
            UWSessionWorld world = _session.World;

            if (inventory == null || obj == null || motion == null || world.CurrentLevel == null || !world.IsLevelBuilt)
                return false;

            bool lies = world.Placement.PutAtPoint(obj, motion.Params.X >> 5, motion.Params.Y >> 5, motion.FeetZPos, PointerDropRange);

            inventory.ReleaseCursorItem();
            inventory.ApplyCarriedLight();

            if (lies)
                _session.Game.Hand.OnPutIntoWorld(_session, obj);

            Port?.PointerThingDropped();

            return true;
        }

        /// <summary>missile_fire from the player: the throw's aim from the pointer (player_settr), the thing's id and
        /// quality as the flight's; what is a missile (major 0, minor 1) hurts with its own table type and the missile skill's
        /// base. False when the start is blocked or nothing can fly here.</summary>
        private bool Throw(UWObject obj, int x, int y, UWHandFacts hand)
        {
            UWSessionMotion? motion = _session.World.Motion;
            DataImport? data = _session.World.Data;

            if (motion == null || motion.Missiles == null || data == null)
                return false;

            _session.PlayerRangedRules.AimOfSessionPlayer(x, y, hand.AimCentreX, hand.AimCentreY, out int heading, out int pitch);

            bool missile = UWMissileHitRules.HurtsWhatItHits(obj.ID);
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;
            int skill = vitals != null ? vitals.Skills.GetSkill(UWSkill.Missile) : 0;

            return motion.Missiles.LaunchFromSessionPlayer(obj, obj.ID, heading, pitch, ThrownAmmoType,
                missile ? _session.PlayerAttack.GetThrownMissileBaseDamage(obj.ID, skill) : UWAttackResolution.NoMissileDamage,
                missile ? _session.PlayerAttack.GetMissileDamageType(obj.ID) : UWDamageTypes.Missile, -1,
                obj.Quality, _session.Game.Facts.Combat.ThrowSound) != null;
        }

        /// <summary>
        /// ReturnObject's drop from the player's eighth, feet and heading (the motion's): (player radius + item radius + 1)
        /// eighths ahead, then three more, where it must fit both times (UWMobileWorld.FindDropSpot); a lit light goes out
        /// once it is sure to fit; put down at the tail of the tile's list (UWWorldObjects.PutDownFromHand), lying in the
        /// player's facing (ours, not the original's). False without room.
        /// </summary>
        private bool PutDown(UWObject obj)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            UWSessionMotion? worldMotion = _session.World.Motion;
            DataImport? data = _session.World.Data;

            if (motion == null || worldMotion == null || data == null || _session.World.CurrentLevel == null)
                return false;

            int x8 = motion.Params.X >> 5;
            int y8 = motion.Params.Y >> 5;
            int heading = (motion.CameraYaw >> 8) & 0xFF;

            if (!worldMotion.Mobile.FindDropSpot(obj.ID, Radius(UWObjectMechanics.AdventurerObjectId), Radius(obj.ID),
                x8, y8, motion.FeetZPos, heading, out int spotX8, out int spotY8, out int restZPos))
                return false;

            _session.ObjectMechanics.ExtinguishInWorld(obj, data.GameData.Textures);

            return _session.World.OwnWorld.Objects.PutDownFromHand(obj, spotX8, spotY8, restZPos,
                UWHeadings.DegreesToEighth(UWUnits.AngleToDegrees(motion.CameraYaw)));
        }

        /// <summary>The thing is out of the hand: off the pointer, the carried light anew, the moonstone noted.</summary>
        private void LeftPointer(UWInventoryModel inventory, UWObject obj, IUWHandVariant hand)
        {
            inventory.ReleaseCursorItem();
            inventory.ApplyCarriedLight();
            hand.OnPutIntoWorld(_session, obj);
        }

        /// <summary>The second game's check_pplate on the thing's square at its height, set off by the thing.</summary>
        private void CheckPlates(UWHandFacts hand, UWObject obj, int mode)
        {
            if (hand.ChecksPlates && _session.World.CurrentLevel != null)
                _session.World.OwnWorld.CheckPlates(obj.TileX, obj.TileY, obj.ZPos, mode, UWTrapRules.Setter.Thing);
        }

        private int Radius(int objectId)
        {
            return _session.Data?.CommonObjectProperties != null && _session.Data.CommonObjectProperties.TryGet(objectId, out UWCommonObjectProperties.Entry entry)
                ? entry.Radius : 0;
        }

        private void Say(int stringIndex)
        {
            if (stringIndex >= 0)
                _session.Presentation.AddGeneralMessage(stringIndex);
        }

        private void SayLine(string line)
        {
            _session.Presentation.AddMessage(line);
        }
    }
}
