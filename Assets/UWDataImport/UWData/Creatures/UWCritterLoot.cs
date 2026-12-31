#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What a creature carries (the reference: npc/npcloot.cs).
    ///
    /// Four groups, in this order: something valuable, something edible, up to two
    /// pieces of equipment, up to two other things. Everything is in the creature table
    /// of OBJECTS.DAT and is populated there so plausibly that the field mapping
    /// confirms itself:
    ///
    ///   Goblin       club, leather cap, sling, sling stone, meat
    ///   Skeleton     shortsword, leather cap, leather boots
    ///   Fighter      longsword, chain boots, torch, lantern, bread
    ///   Mage         dagger, flute, runestones, cheese
    ///   Troll        skull, bone, meat
    ///   Stone golem  boulder - and no money
    ///
    /// IN THE ORIGINAL THE LOOT SITS IN THE CREATURE'S BELLY: it is generated as soon as
    /// someone looks inside (trade) or the creature dies, and is then dumped into the world.
    /// We do the same: trading rolls it (UWConversationPartnerGoods), otherwise it is rolled on
    /// death - see UWCritterRemains, which rolls it into the chain (AddToChain) before the
    /// remains and spills it with the rest in one go, in critter_ai's order.
    /// </summary>
    public sealed class UWCritterLoot
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CritterLoot).</summary>
        public UWCritterLoot(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>First valuable: the coin. Then follow gold coin, ruby,
        /// red gem, small blue gem, large blue gem, sapphire.</summary>
        public const int FirstValuableObjectId = 0xA0;

        /// <summary>First food. The table value counts from here.</summary>
        public const int FirstFoodObjectId = UWObjectIds.FirstFood;

        /// <summary>All loot rolls are against zero to fifteen (sixteen values).</summary>
        private const int ProbabilityRange = 16;

        /// <summary>One piece of loot, ready to be placed.</summary>
        public struct Drop
        {
            public int ObjectId;

            /// <summary>Item count, or zero for a single item without a quantity field.
            /// </summary>
            public int Quantity;

            /// <summary>Condition, or minus one for "unchanged".</summary>
            public int Quality;
        }

        /// <summary>
        /// Rolls the complete loot of a creature.
        ///
        /// dungeonLevel affects two things: which valuables occur at all
        /// (better ones further down) and how well preserved equipment is.
        /// </summary>
        public List<Drop> Generate(UWObjectClassProperties.Critter critter,
            UWCommonObjectProperties common, int dungeonLevel, UWObjectProperties? ranged = null)
        {
            List<Drop> drops = new List<Drop>();

            AddValuable(critter, common, dungeonLevel, drops);
            AddFood(critter, common, drops);
            AddWeapons(critter, common, ranged, dungeonLevel, drops);
            AddOther(critter, common, dungeonLevel, drops);

            return drops;
        }

        /// <summary>
        /// The rolled loot into the creature's chain as generate_inventory puts it there: each piece
        /// with Obj_Add at the HEAD of the chain, in the order it was rolled (UnderworldExhumed
        /// obj/TREASURE.C:131-133, 146-147, 175, 196, and OBJECTS.C:267 Obj_Add), so the last piece
        /// rolled leads and what the creature carried follows. The death spills that chain in one
        /// drop_some_objects (critter/AI.C:1141-1143). chain is the creature's Contents (index 0
        /// the head). The trade's roll (UWConversationPartnerGoods, generate_inventory from BARTER.C) puts its
        /// pieces in the same way.
        /// </summary>
        public static void AddToChain(List<UWObject> chain, IEnumerable<UWObject?> loot)
        {
            if (loot == null)
                return;

            foreach (UWObject? piece in loot)
            {
                if (piece != null)
                    chain.Insert(0, piece);
            }
        }

        /// <summary>Identifier of physical missiles in the ranged weapon table.</summary>
        private const int PhysicalMissileType = 0xC0;

        /// <summary>
        /// Coins and gems.
        ///
        /// HOW MANY DEPENDS ON THE VALUE of the item: coins come by the handful,
        /// gems singly. The reference converts the money value from COMOBJ.DAT into
        /// a comparison number and rolls against it - the more expensive, the less likely
        /// more than one. A coin (value 3) drops one to
        /// twelve times with a multiple value of five, a ruby (value 25) practically
        /// always singly.
        ///
        /// WHICH valuable depends on the LEVEL: the roll shifts upwards with
        /// depth, so better things drop further down. On level one it is almost
        /// always the coin.
        ///
        /// FROM UW.EXE (SpawnValuableLoot_ovr150_15A). The reference deviates from the original in four
        /// places, which are followed here as the original does:
        /// (a) the conversion runs in the BYTE register al and is read back sign-extended
        ///     (cbw), so everything above 127 comes out NEGATIVE. With the values of uw1
        ///     that hits ruby, large blue gem, sapphire, emerald and amulet - and it is
        ///     no accident: a negative comparison number always takes the dice branch, whose
        ///     range then falls to zero, and the dice roll returns its plain die count, so
        ///     exactly ONE piece drops. Expensive valuables therefore drop singly, coins by
        ///     the handful.
        /// (b) the middle step is (value &lt;&lt; 2) + 0xEC, not (0xEC + value) &lt;&lt; 2.
        /// (c) the lowest step uses the VALUE, not the valuable's index.
        /// (d) which branch is taken is decided by four times the multiple against the
        ///     comparison number, and the single roll succeeds when the random number falls
        ///     BELOW four times the multiple - the reference has that the other way round,
        ///     which makes cheap valuables rare and expensive ones common.
        /// </summary>
        private void AddValuable(UWObjectClassProperties.Critter critter,
            UWCommonObjectProperties common, int dungeonLevel, List<Drop> drops)
        {
            if (_session.Random.Next(0, ProbabilityRange) >= critter.ValuableProbability)
                return;

            // Which valuable is the game's roll (IUWObjectVariant; the first game's by the level).
            int type = _session.Game.Objects.RollValuableType(_session, dungeonLevel);

            int value = 1;

            UWCommonObjectProperties.Entry entry;

            // UW.EXE reads a single BYTE out of the COMOBJ record (the table starts at the
            // coin's monetary value and steps by the record length of eleven).
            if (common.TryGet(FirstValuableObjectId + type, out entry)
                && (entry.Value & 0xFF) > 0)
                value = entry.Value & 0xFF;

            // UW.EXE computes in al and reads the result back with cbw - see the note (a)
            // above, which is why the cast to sbyte belongs here.
            if (value >= 12)
                value = (sbyte)((value << 3) + 0xBC);
            else if (value >= 8)
                value = (sbyte)((value << 2) + 0xEC);
            else if (value >= 4)
                value = (sbyte)((value << 1) + 0xFC);

            int multiple = critter.ValuableMultiple << 2;
            int count = 0;

            if (multiple < value)
            {
                // Probability multiple / value - the dearer the piece, the rarer.
                if (_session.Random.Next(0, value) < multiple)
                    count = 1;
            }
            else
            {
                // A negative comparison number gives a range of zero or less; RollDice then
                // returns its die count, four, which after the shift means exactly one piece.
                count = _session.Random.RollDice(4, (value == 0 ? 0 : multiple / value) << 1) >> 2;
            }

            if (count > 0)
                drops.Add(new Drop
                {
                    ObjectId = FirstValuableObjectId + type,
                    Quantity = count,
                    Quality = UWObjectFactory.DefaultQuality
                });
        }

        /// <summary>Food: condition and quantity like a freshly created object (UW.EXE
        /// SpawnFoodLoot_ovr150_2BB sets nothing afterwards).</summary>
        private void AddFood(UWObjectClassProperties.Critter critter,
            UWCommonObjectProperties common, List<Drop> drops)
        {
            if (_session.Random.Next(0, ProbabilityRange) >= critter.FoodProbability)
                return;

            int id = FirstFoodObjectId + critter.FoodItemIndex;

            drops.Add(new Drop
            {
                ObjectId = id,
                Quantity = common.NewQuantity(id),
                Quality = UWObjectFactory.DefaultQuality
            });
        }

        /// <summary>Equipment drops without a roll of its own - if it is in the table, it is
        /// there. Its condition is rolled; physical ammunition comes in stacks of 4 to 11
        /// (UW.EXE SpawnArmsLoot_ovr150_321).</summary>
        private void AddWeapons(UWObjectClassProperties.Critter critter,
            UWCommonObjectProperties common, UWObjectProperties? ranged, int dungeonLevel, List<Drop> drops)
        {
            if (critter.WeaponLoot == null)
                return;

            foreach (int objectId in critter.WeaponLoot)
            {
                if (objectId < 0)
                    continue;

                int quantity = common.NewQuantity(objectId);

                if (((objectId & 0x30) >> 4) == 1 && ranged != null
                    && ranged.GetRangedType(objectId) == PhysicalMissileType)
                    quantity = 4 + _session.Random.Next(0, 8);

                drops.Add(new Drop
                {
                    ObjectId = objectId,
                    Quantity = quantity,
                    Quality = RollQuality(dungeonLevel)
                });
            }
        }

        private void AddOther(UWObjectClassProperties.Critter critter,
            UWCommonObjectProperties common, int dungeonLevel, List<Drop> drops)
        {
            if (critter.OtherLoot == null)
                return;

            foreach (UWObjectClassProperties.CritterLootEntry entry in critter.OtherLoot)
            {
                if (entry.Probability <= 0
                    || _session.Random.Next(0, ProbabilityRange) >= entry.Probability)
                    continue;

                // NO special value 0x40 for items that do not wear out: only the reference sets it
                // (npcloot.OtherLoot), UW.EXE SpawnOtherLoot_ovr150_442 always rolls. The
                // wood remains of a reaper have condition 21 to 40 and quantity 1 in the original.
                drops.Add(new Drop
                {
                    ObjectId = entry.ObjectId,
                    Quantity = common.NewQuantity(entry.ObjectId),
                    Quality = RollQuality(dungeonLevel)
                });
            }
        }

        /// <summary>
        /// The condition of a loot item: in half of the cases pure chance, otherwise
        /// by depth - further down the equipment is better preserved.
        /// </summary>
        private int RollQuality(int dungeonLevel)
        {
            // UW.EXE: on an even roll by depth, otherwise random mod 64 (including 0).
            if (_session.Random.Next(0, 2) != 0)
                return _session.Random.Next(0, 0x40);

            return (_session.Random.Next(0, System.Math.Max(1, dungeonLevel << 2)) + (dungeonLevel << 2)) & 0x3F;
        }
    }
}
