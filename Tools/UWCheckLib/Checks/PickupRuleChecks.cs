using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWPickupRules, the one check behind taking a thing from the
    /// world and a bought good from the trade - the original's order (player_3dget: creature,
    /// reach, then the weight of what is taken), the messages by id and their wording, and
    /// the count-aware weight check (AskHowMany cuts the stack before EncumCheck).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckPickupRules(DataImport data)
        {
            Check.Group("Pickup rules (UWPickupRules: creature, reach, weight of what is taken)");

            UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;

            if (properties == null || data.Session.PlayerState.Record.FileUw1 == null)
            {
                Check.Fail("pickup rules", "no COMOBJ.DAT or no player");

                return;
            }

            // The template PLAYER.DAT carries no capacity; a character with 400 tenth-stones stands
            // in, as in the inventory model check. The runner reloads the game state afterwards.
            UWPlayerRecordUw1 strong = UWPlayerRecordUw1.FromPlain(data.Session.PlayerState.Record.FileUw1.ToPlain());

            UWBinary.Write16(strong.Record, UWPlayerRecordLayout.MaxWeight, 400);
            data.Session.PlayerState.Record.Replace(strong);

            UWInventoryModel model = new UWInventoryModel(() => data, () => null, Session);
            int stone = UWObjectMechanics.SlingStoneObjectId;
            int capacity = data.Session.PlayerState.Record.FileUw1.MaxWeight - model.GetCarriedTenthStones();
            UWCommonObjectProperties.Entry entry;

            if (!properties.TryGet(stone, out entry) || entry.MassTenthStones <= 0 || capacity <= 0)
            {
                Check.Fail("pickup rules", "no sling stone mass or no capacity");

                return;
            }

            int tooMany = (capacity / entry.MassTenthStones) + 2;
            UWObject heap = Stack(stone, tooMany);
            UWObject one = Stack(stone, 1);
            UWObject creature = new UWObject((ushort)UWObjectIds.FirstCreature);

            UWPickupRules.Result result = Session.PickupRules.Check(one, 1, true, model);

            ExpectBool("pickup: one stone in reach is taken", result.CanTake, true);
            ExpectInt("pickup: ... without a message", result.MessageIndex, -1);

            result = Session.PickupRules.Check(creature, 1, true, model);
            ExpectInt("pickup: a creature is never releaseable",
                (int)result.Outcome, (int)UWPickupRules.Outcome.NotPickable);
            ExpectInt("pickup: ... and says nothing", result.MessageIndex, -1);
            ExpectInt("pickup: nothing is not pickable either",
                (int)Session.PickupRules.Check(null, 1, true, model).Outcome, (int)UWPickupRules.Outcome.NotPickable);

            IUWObjectVariant uw1 = UWGameProfiles.Uw1.Objects;
            UWObjectFacts uw1Facts = UWGameProfiles.Uw1.Facts.Objects;
            IUWObjectVariant uw2 = UWGameProfiles.Uw2.Objects;
            UWObjectFacts uw2Facts = UWGameProfiles.Uw2.Facts.Objects;

            result = Session.PickupRules.Check(one, 1, false, model, -1, uw1Facts);
            ExpectInt("pickup: out of reach is too far", (int)result.Outcome, (int)UWPickupRules.Outcome.TooFar);
            ExpectInt("pickup: ... with message 94", result.MessageIndex, UWReachRules.TooFarToTakeMessage);

            result = Session.PickupRules.Check(heap, PickupWholeStack, true, model, -1, uw1Facts);
            ExpectInt("pickup: a heap over the capacity, whole, is too heavy",
                (int)result.Outcome, (int)UWPickupRules.Outcome.TooHeavy);
            ExpectInt("pickup: ... with message 96", result.MessageIndex, UWStringIds.TooHeavyToPickUpMessage);

            // THE SECOND GAME'S LINES: the same rule, its block 1 (uw2 player_3dget inrange + 0x6A, EncumCheck 0x6C;
            // ours one higher); the blocked reach's line is the caller's, as in the first game.
            ExpectInt("pickup uw2: out of reach says 0x6A (ours 0x6B)",
                Session.PickupRules.Check(one, 1, false, model, -1, uw2Facts).MessageIndex, 0x6A + 1);
            ExpectInt("pickup uw2: past the terrain says 0x6B (ours 0x6C)",
                Session.PickupRules.Check(one, 1, false, model, uw2Facts.CannotReachToTakeString, uw2Facts).MessageIndex, 0x6B + 1);
            ExpectInt("pickup uw2: too heavy says 0x6C (ours 0x6D)",
                Session.PickupRules.Check(heap, PickupWholeStack, true, model, -1, uw2Facts).MessageIndex, 0x6C + 1);
            ExpectInt("pickup: the first game's blocked line is 95",
                uw1Facts.CannotReachToTakeString, UWReachRules.CannotReachMessage);
            ExpectInt("pickup: the whole count weighs as much as the whole stack",
                (int)Session.PickupRules.Check(heap, tooMany, true, model).Outcome, (int)UWPickupRules.Outcome.TooHeavy);

            // DECISION 14: AskHowMany cuts the stack before EncumCheck - one stone of the heap fits.
            ExpectBool("pickup: one stone of the heap is weighed alone (count-aware, decision 14)",
                Session.PickupRules.Check(heap, 1, true, model).CanTake, true);

            // The original's order: the creature before the reach, the reach before the weight.
            ExpectInt("pickup: a creature out of reach is still only not pickable",
                (int)Session.PickupRules.Check(creature, 1, false, model).Outcome, (int)UWPickupRules.Outcome.NotPickable);
            ExpectInt("pickup: a heap out of reach is too far, not too heavy",
                (int)Session.PickupRules.Check(heap, PickupWholeStack, false, model).Outcome, (int)UWPickupRules.Outcome.TooFar);

            // The trade: only the weight, with its own sentence.
            result = Session.PickupRules.CheckFromTrade(heap, PickupWholeStack, model);
            ExpectInt("trade: a heavy good is too heavy to take", (int)result.Outcome, (int)UWPickupRules.Outcome.TooHeavy);
            ExpectInt("trade: ... with message 253", result.MessageIndex, UWStringIds.TooHeavyToTakeMessage);
            ExpectBool("trade: one piece of it can be taken (UseTradeSlot_ovr097_6E8 weighs the cut part)",
                Session.PickupRules.CheckFromTrade(heap, 1, model).CanTake, true);

            // The wording of the sentences by id (block 1, our numbering).
            Check.Str("message 94", data.GameData.Texts.General(UWReachRules.TooFarToTakeMessage), "That is too far away to take.");
            Check.Str("message 96", data.GameData.Texts.General(UWStringIds.TooHeavyToPickUpMessage), "That is too heavy for you to pick up.");
            Check.Str("message 253", data.GameData.Texts.General(UWStringIds.TooHeavyToTakeMessage), "That is too heavy to take.");
            Check.Str("message 259, a pack without room", data.GameData.Texts.General(UWStringIds.NoPlaceToPutMessage),
                "There is no place to put that.");
        }

        /// <summary>The count that weighs a stack whole (UWSessionHand.WholeStack).</summary>
        private const int PickupWholeStack = 0;
    }
}
