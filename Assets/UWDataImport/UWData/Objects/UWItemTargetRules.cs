#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHICH ITEM GOES ONTO WHICH TARGET AND WHAT IT DOES THERE - the one table behind the use
    /// mode of both schemes, the action bar's tools and the modern bags' use. The Unity side
    /// carries the action out (UWUseOn.ActOnUw1).
    ///
    /// THE ORIGINAL (obj/USEITEMS.C, UnderworldExhumed): UseObj dispatches on
    /// the object's class; an item that needs a second object goes through UseThing ("Use
    /// &lt;name&gt; on what?") and the second half is called with the object clicked next -
    /// UsePoleOn (a switch is used from afar, message 0x9D), UseLockpickOn and UseKeyOn
    /// (checkLock), seg040_352B_AFF (the Key of Infinity), UseBonesOn, SpikeDoor_seg040_662,
    /// UseRockHammerOn (a target in the world only), TybalsOrb_seg040_A12 (the orb rock),
    /// UseOilOn and UseAnvilOn (a carried target only). The keys, the lockpick, the spike, the
    /// rock hammer, the orb rock and the oil flask ask from the pack; the anvil and the pole
    /// ask from the world as well (UseUtil).
    ///
    /// THE REFUSALS ARE THE ORIGINAL'S, ON CARRIED TARGETS AS WELL: mous_in_inv (ui/INTERACT.C)
    /// calls the same second half with the carried thing that mous_in_3d calls with a world
    /// thing, so each tool answers a wrong target in its own words wherever it lies - the spike
    /// "You can only spike closed doors.", the lockpick and the keys "There is no lock on that."
    /// (checkLock finds no lock in the thing's chain), the bones, the orb rock and the Key of
    /// Infinity "It seems to have no effect.", the pole "The pole cannot be used on that."; the
    /// rock hammer says nothing to a carried thing. The pole alone stays in the use mode after a
    /// carried target: its second half never clears the pointer, and the inventory click does
    /// not either (KeepsUseMode).
    /// </summary>
    public sealed class UWItemTargetRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ItemTargetRules).</summary>
        public UWItemTargetRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>What a carried item asks for when it is used.</summary>
        public enum TargetKind
        {
            /// <summary>Nothing - it takes effect at once (UWItemUse) or has no use.</summary>
            None,

            /// <summary>A thing in the world (the use mode's click into the view).</summary>
            World,

            /// <summary>A carried thing (the oil flask; the anvil, used from the world).</summary>
            Carried
        }

        /// <summary>What a target is, as far as the items tell targets apart.</summary>
        public enum TargetSort
        {
            /// <summary>Any other thing in the world.</summary>
            Thing,

            /// <summary>A door (UWEntityInfo.IsDoor).</summary>
            Door,

            /// <summary>A barrel, chest or nightstand (UWObjectMechanics.IsWorldContainer): its
            /// lock hangs in its own chain, so key and lockpick work on it like on a door.</summary>
            WorldContainer,

            /// <summary>A thing in the inventory.</summary>
            Carried
        }

        /// <summary>What the item does to the target.</summary>
        public enum Action
        {
            /// <summary>Nothing, and nothing is said - a world tool clicked onto the inventory,
            /// the oil flask or the anvil clicked into the view.</summary>
            Ignore,

            /// <summary>"The ... cannot be used on that." - an item that asks for no target at all;
            /// every tool answers a wrong target in its own words.</summary>
            NotApplicable,

            FireSwitch,
            PickLock,
            KeyOfInfinity,
            Bones,
            Spike,
            BreakRock,
            OrbRock,
            ToggleLock,
            Repair,
            Oil,

            /// <summary>"It seems to have no effect." (0x84): bones, orb rock and Key of Infinity on a
            /// carried thing.</summary>
            NoEffect,

            /// <summary>The pole on a carried thing: "The pole cannot be used on that.", a status
            /// pass, and the use mode stays (UsePoleOn).</summary>
            PoleOnCarried
        }

        /// <summary>String block 1: "Using the pole you trigger the switch." (UW.EXE 0x9D,
        /// UsePoleOn) - "switch" whatever was hit; on a button it still says "switch".</summary>
        public const int PoleTriggersSwitchMessage = 158;

        /// <summary>String block 1: "The pole cannot be used on that." (UW.EXE 0x9E, UsePoleOn) -
        /// the pole on anything but a switch, in the world or carried.</summary>
        public const int PoleCannotBeUsedMessage = 159;

        /// <summary>
        /// What a CARRIED item asks for when it is clicked for use: the use mode's target, or
        /// nothing. Pole, spike, rock hammer, orb rock, Key of Infinity and bones ask for a thing
        /// in the world, the oil flask for a carried thing; an item that carries a spell never
        /// asks (UW.EXE casts it right away, see UWItemUse); the keys and the lockpick ask for a
        /// world thing, the lock object does not. Food and light sources take effect at once
        /// (UWItemUse.TryUseImmediately) and are not here.
        /// </summary>
        public TargetKind Classify(UWObject item, DataImport data)
        {
            if (item == null)
                return TargetKind.None;

            int id = item.ID;

            if (id == UWObjectMechanics.OilFlaskObjectId)
                return TargetKind.Carried;

            if (id == UWObjectMechanics.PoleObjectId
                || id == UWObjectMechanics.SpikeObjectId
                || id == UWObjectMechanics.RockHammerObjectId
                || id == UWObjectMechanics.OrbRockObjectId
                || id == UWObjectMechanics.KeyOfInfinityObjectId
                || UWEndgameRules.IsBones(id))
                return TargetKind.World;

            if (_session.ItemUse.SpellOf(item, data).Exists)
                return TargetKind.None;

            return item.GetCategory() == UWObject.ObjectCategoryEnum.KeysLockpickLock
                && id != UWObjectMechanics.LockObjectId
                ? TargetKind.World
                : TargetKind.None;
        }

        /// <summary>The sort of a thing in the world.</summary>
        public static TargetSort SortOf(int targetId, bool isDoor)
        {
            if (isDoor)
                return TargetSort.Door;

            return UWObjectMechanics.IsWorldContainer(targetId) ? TargetSort.WorldContainer : TargetSort.Thing;
        }

        /// <summary>
        /// What the item does to a target of that sort. Every item has its OWN allowed targets -
        /// no shared "tap anything" case (as in the original). The order
        /// matters where the classes overlap: the lockpick looks like a key (the same class) and
        /// comes first; the Key of Infinity is in another class and comes before the keys; the
        /// rock hammer and the orb rock accept any world target and say themselves that nothing
        /// happens.
        /// </summary>
        public static Action OnTarget(UWObject item, TargetSort target)
        {
            if (item == null)
                return Action.Ignore;

            int id = item.ID;

            // THE ANVIL AND THE OIL FLASK GO ONTO A CARRIED THING, not onto the world (the
            // anvil: a world object onto an item, the reference's anvil.Use and anvil.UseOn).
            if (id == UWObjectMechanics.AnvilObjectId)
                return target == TargetSort.Carried ? Action.Repair : Action.Ignore;

            if (id == UWObjectMechanics.OilFlaskObjectId)
                return target == TargetSort.Carried ? Action.Oil : Action.Ignore;

            // Every other item is a world tool; on a carried thing its own second half answers
            // (mous_in_inv calls ObjectActor with the carried thing).
            bool carried = target == TargetSort.Carried;

            if (id == UWObjectMechanics.PoleObjectId)
                return carried ? Action.PoleOnCarried : Action.FireSwitch;

            // THE LOCKPICK AND THE KEYS look for a lock in whatever they touch (checkLock walks the
            // thing's chain); without one they say "There is no lock on that.". The lockpick looks
            // like a key (the same class) and comes first.
            if (id == UWObjectMechanics.LockpickObjectId)
                return Action.PickLock;

            if (id == UWObjectMechanics.KeyOfInfinityObjectId)
                return carried ? Action.NoEffect : Action.KeyOfInfinity;

            if (UWEndgameRules.IsBones(id))
                return carried ? Action.NoEffect : Action.Bones;

            // The spike answers anything but a closed door, carried or not, itself.
            if (id == UWObjectMechanics.SpikeObjectId)
                return Action.Spike;

            // The rock hammer returns at once on a carried thing (UseRockHammerOn: "other").
            if (id == UWObjectMechanics.RockHammerObjectId)
                return carried ? Action.Ignore : Action.BreakRock;

            if (id == UWObjectMechanics.OrbRockObjectId)
                return carried ? Action.NoEffect : Action.OrbRock;

            if (item.GetCategory() == UWObject.ObjectCategoryEnum.KeysLockpickLock
                && id != UWObjectMechanics.LockObjectId)
                return Action.ToggleLock;

            return carried ? Action.Ignore : Action.NotApplicable;
        }
    }
}
