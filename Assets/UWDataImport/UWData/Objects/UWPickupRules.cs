#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHETHER A THING CAN BE TAKEN, and the message when it cannot - the one rule behind taking
    /// something from the world (the classic drag, the modern E, the world menu's Pick up, the
    /// free pointer's drag) and taking a bought good from the trade. What happens once the answer is
    /// yes - the theft, the moonstone, the removal
    /// from the world - is the session's hand (UWSessionHand).
    ///
    /// THE ORIGINAL (ui/INTERACT.C player_3dget, UnderworldExhumed): an object
    /// is "releaseable" when its COMOBJ entry says pickable and it is no mobile object (a
    /// creature); it must be in reach (InPickRange) - out of reach "That is too far away to
    /// take." -; a stack asks "Move how many?" (AskHowMany) and is CUT to that count; then
    /// EncumCheck weighs the cut part against the free capacity - "That is too heavy for you to
    /// pick up." (0x5F) and the cut is undone -; only then the moonstone field, the owners
    /// (player_grabbed) and the removal from the tile (release_3d). Taking from the trade
    /// (conv/BARTER.C UseTradeSlot_ovr097_6E8) is the same AskHowMany and EncumCheck with its
    /// own sentence, "That is too heavy to take." (0xFC).
    ///
    /// THE WEIGHT CHECK IS COUNT-AWARE, from the source above. AskHowMany cuts the stack down to the count before
    /// EncumCheck sees it, so
    /// the original weighs exactly what goes onto the pointer (inv/INVDATA.C ItemWeight: count
    /// times mass for a stack). The classic drag's check of the chosen count is therefore the
    /// original's; the modern scheme takes a stack whole and weighs it whole, which is the same
    /// rule for what it takes.
    /// </summary>
    public sealed class UWPickupRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.PickupRules).</summary>
        public UWPickupRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>What the check came to.</summary>
        public enum Outcome
        {
            /// <summary>It can be taken.</summary>
            Take,

            /// <summary>A creature, or nothing at all - refused without a word (the original
            /// never calls a creature releaseable).</summary>
            NotPickable,

            /// <summary>Beyond the hand's reach (UWReachRules).</summary>
            TooFar,

            /// <summary>Over the carrying capacity.</summary>
            TooHeavy
        }

        /// <summary>The answer and the general message (block 1, our numbering) to print, -1 for
        /// none.</summary>
        public readonly struct Result
        {
            public readonly Outcome Outcome;

            public readonly int MessageIndex;

            public Result(Outcome outcome, int messageIndex)
            {
                Outcome = outcome;
                MessageIndex = messageIndex;
            }

            public bool CanTake => Outcome == Outcome.Take;
        }

        /// <summary>
        /// Can count pieces of a thing in the world be taken? In the original's order: the
        /// creature test, the reach (reachOk, measured by the caller on the tile grid - see
        /// UWReachRules.CanReach; the classic drag measures it before the count prompt, as
        /// player_3dget does), the weight of what is taken (count pieces of a stack, 0 or the
        /// whole count for all of it; a container with its contents).
        /// </summary>
        /// reachRefusal: what a failed reach says - out of range "That is too far away to take.",
        /// blocked by the terrain between "You cannot reach that." (player_3dget, inrange + 0x5D in the first game, + 0x6A
        /// in the second); -1 for the first. THE STRINGS ARE THE GAME'S (game, null for the session's): the second game's
        /// take comes here too, with its own block 1 lines.
        public Result Check(UWObject item, int count, bool reachOk, UWInventoryModel? inventory,
            int reachRefusal = -1, UWObjectFacts? game = null)
        {
            UWObjectFacts variant = game ?? _session.Game.Facts.Objects;

            if (item == null || UWObjectIds.IsCreature(item.ID))
                return new Result(Outcome.NotPickable, -1);

            if (!reachOk)
                return new Result(Outcome.TooFar, reachRefusal >= 0 ? reachRefusal : variant.TooFarToTakeString);

            if (inventory != null && !inventory.CanCarry(item, count))
                return new Result(Outcome.TooHeavy, variant.TooHeavyToPickUpString);

            return new Result(Outcome.Take, -1);
        }

        /// <summary>
        /// Can count pieces of a bought good be taken from the partner's side of the trade?
        /// Only the weight counts there, with the trade's own sentence (UseTradeSlot_ovr097_6E8,
        /// 0xFC: "That is too heavy to take.").
        /// </summary>
        public Result CheckFromTrade(UWObject item, int count, UWInventoryModel inventory)
        {
            if (item == null)
                return new Result(Outcome.NotPickable, -1);

            if (inventory != null && !inventory.CanCarry(item, count))
                return new Result(Outcome.TooHeavy, UWStringIds.TooHeavyToTakeMessage);

            return new Result(Outcome.Take, -1);
        }
    }
}
