using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Single items and what becomes of them: the remains in water, the bowl and the stew, the
    /// glowing rock, the exploding book, the equipment's wear, the moonstone, the item spells of
    /// class 13 and the locks.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// Why a drowned creature leaves nothing, as measured in the original: the death removal runs
        /// as after any other death (asm lines 53055-53080 call DropNPCLoot, DropNPCRemains and
        /// SpillCritterInventory whatever killed the creature), and the WATER swallows what it puts
        /// down. Three measurements: drowned in the middle of the water nothing at all is left;
        /// drowned close to the shore a piece of meat stayed lying on the land while what fell into
        /// the water was gone, and without a sound of its own - the single splash of a drowning is the
        /// creature's own; loot of a creature killed at the water's EDGE that falls in splashes on landing.
        ///
        /// What decides in the port is UWCommonObjectProperties.SinksInLiquid (COMOBJ byte 9
        /// below 40), applied in UWWorldEdit.Place - the one place every dropped, thrown,
        /// scattered and spilled object passes. Pinned here for what a death actually puts down.
        /// </summary>
        private static void CheckWaterSwallowsRemains(DataImport data)
        {
            Check.Group("Water and what a death leaves");

            if (data.GameData.CommonObjectProperties == null)
                return;

            // The goblin's row: blood index 5 and corpse index 6 (OBJECTS.DAT byte 8 bits 5-7
            // and byte 0x0A bits 2-4 of critter 7, item id 71 - the creature the user drowned).
            UWObjectClassProperties.Critter goblin;

            ExpectBool("water: the goblin's critter row is there",
                data.GameData.ObjectClassProperties.TryGetCritter(0x47, out goblin), true);
            ExpectInt("water: the goblin's blood is object 221",
                UWCritterCombat.GetBloodObjectId(goblin.BloodIndex), 0xDD);
            ExpectInt("water: its corpse is object 198",
                UWCritterCombat.GetCorpseObjectId(goblin.CorpseIndex), 0xC6);

            foreach (int objectId in new[] { 0xDD, 0xC6, MeatObjectId })
            {
                UWCommonObjectProperties.Entry entry;

                ExpectBool("water: object " + objectId + " is in COMOBJ",
                    data.GameData.CommonObjectProperties.TryGet(objectId, out entry), true);
                ExpectBool("water: object " + objectId + " sinks, so deep water swallows it",
                    entry.SinksInLiquid, true);
            }

            // The counter-case of the near-shore drowning: the same objects on DRY LAND stay,
            // because only a water or lava tile destroys (UWTileQueries.IsDestructiveTile).
            ExpectBool("water: nothing sinks on dry land - the tile decides, not the object",
                UWCommonObjectProperties.LiquidSurvivalThreshold > 0, true);

            // THE CULLING, pinned against throwing tests in the original: ten wands
            // and ten emeralds sank, eight of 27 keys stayed, sixteen stacks of five
            // emeralds all stayed, and heavy things stayed. Range
            // 10 to 12, a thrown object tested twice in water. The ids are the port's (one below the string entry):
            // 153 wand, 167 emerald, 258 key, 168 large gem.
            foreach (var testCase in new[]
            {
                new { Id = 153, Priority = 10, Name = "wand" },
                new { Id = 167, Priority = 11, Name = "emerald" },
                new { Id = 258, Priority = 12, Name = "key" },
                new { Id = 168, Priority = 15, Name = "large gem" }
            })
            {
                UWCommonObjectProperties.Entry entry;

                if (data.GameData.CommonObjectProperties.TryGet(testCase.Id, out entry))
                    ExpectInt("culling: the " + testCase.Name + " has priority " + testCase.Priority,
                        entry.CullingPriority, testCase.Priority);
            }

            ExpectInt("culling: the range starts at the callers' 0x0A",
                UWLiquidCulling.RangeBase, 10);
            ExpectInt("culling: a thrown object is tested twice in water",
                UWLiquidCulling.ThrownIntoWaterTests, 2);
            ExpectBool("culling: the wand always goes under",
                UWLiquidCulling.AlwaysSwallows(10), true);
            ExpectBool("culling: the emerald not always",
                UWLiquidCulling.AlwaysSwallows(11), false);
            ExpectBool("culling: the emerald at the lowest range stays",
                UWLiquidCulling.Swallows(11, 1, UWLiquidCulling.RangeBase), false);
            ExpectBool("culling: the key at the middle range stays",
                UWLiquidCulling.Swallows(12, 1, UWLiquidCulling.RangeBase + 1), false);
            ExpectBool("culling: the key at the highest range goes under",
                UWLiquidCulling.Swallows(12, 1, UWLiquidCulling.RangeBase + 2), true);
            ExpectBool("culling: the large gem never goes under",
                UWLiquidCulling.NeverSwallows(15), true);

            // Lava spares quality class 3 and fire-resistant objects before it culls (value 6 of
            // PlacedObjectCollison): Tybal's keys, incense and thread stay,
            // a scroll burns.
            foreach (var testCase in new[]
            {
                new { Id = 260, Spared = true, Name = "Tybal's first key" },
                new { Id = 278, Spared = true, Name = "block of incense" },
                new { Id = 284, Spared = true, Name = "strong thread" },
                new { Id = 314, Spared = false, Name = "scroll" }
            })
            {
                UWCommonObjectProperties.Entry entry;

                if (data.GameData.CommonObjectProperties.TryGet(testCase.Id, out entry))
                    ExpectBool("lava: the " + testCase.Name + (testCase.Spared ? " is spared" : " is culled"),
                        UWLiquidCulling.SparedByLava(entry.QualityClass, entry.Resistances), testCase.Spared);
            }

            ExpectBool("lava: fire resistance alone spares",
                UWLiquidCulling.SparedByLava(0, UWLiquidCulling.FireResistanceBit), true);

            // The stack bonus of ObjectCullingTest: half the EXTRA count counts as priority - a
            // stack of five emeralds is 13 and survives every range.
            ExpectBool("culling: five of the emerald survive the highest range",
                UWLiquidCulling.Swallows(11, 5, UWLiquidCulling.RangeBase + 2), false);
            ExpectBool("culling: a single one does not",
                UWLiquidCulling.Swallows(11, 1, UWLiquidCulling.RangeBase + 2), true);

            // The second roll of the routine: it can save nothing at any
            // range the water landing produces, which is why it is not built.
            ExpectInt("culling: the second roll runs over ten values",
                UWLiquidCulling.SecondChanceDice, 10);
            ExpectBool("culling: at the lowest range it already saves nothing",
                UWLiquidCulling.SecondChanceCouldSave(UWLiquidCulling.RangeBase), false);
            ExpectBool("culling: it would only matter below ten",
                UWLiquidCulling.SecondChanceCouldSave(UWLiquidCulling.SecondChanceDice - 1), true);

            // THE SPLASH of something that falls in: class-7 offset 6, so
            // 0x1C6, and string block 4 must name it. The same picture serves the drowning and
            // the falling object - the two places the original spawns it.
            ExpectInt("splash: the picture is object 454",
                UWObjectMechanics.SplashEffectObjectId, 0x1C6);
            ExpectInt("splash: which is the class-7 base plus six",
                UWObjectMechanics.SplashEffectObjectId - UWObjectMechanics.BloodEffectObjectId, 6);

            UWStringBlock objectNames;

            if (data.GameData.Strings != null && data.GameData.Strings.Blocks != null
                && data.GameData.Strings.Blocks.TryGetValue(4, out objectNames)
                && objectNames.Strings != null
                && objectNames.Strings.Count > UWObjectMechanics.SplashEffectObjectId)
            {
                ExpectBool("splash: entry 454 of string block 4 names it",
                    objectNames.Strings[UWObjectMechanics.SplashEffectObjectId]
                        .IndexOf("splash", StringComparison.OrdinalIgnoreCase) >= 0, true);
            }
        }

        /// <summary>"a_piece of meat", the loot that stayed on the land in the
        /// near-shore drowning test.</summary>
        private const int MeatObjectId = 0xB1;

        /// <summary>
        /// THE BOWL AND THE STEW: the container masks as the original tests them
        /// (UWContainerCapacity) and the recipe's mixing (UWStewRules).
        /// </summary>
        private void CheckBowlAndStew(DataImport data)
        {
            UWObject Item(int id)
            {
                return new UWObject((ushort)id);
            }

            ExpectBool("bowl: takes the dead rotworm",
                data.GameData.ContainerCapacity.Check(Item(UWStewRules.BowlObjectId), Item(0xD9)) == UWContainerCapacity.ResultEnum.Fits, true);
            ExpectBool("bowl: takes a plant (0xCE)",
                data.GameData.ContainerCapacity.Check(Item(UWStewRules.BowlObjectId), Item(0xCE)) == UWContainerCapacity.ResultEnum.Fits, true);
            ExpectBool("bowl: refuses a key (0x100)",
                data.GameData.ContainerCapacity.Check(Item(UWStewRules.BowlObjectId), Item(0x100)) == UWContainerCapacity.ResultEnum.WrongType, true);
            ExpectBool("quiver: refuses the plain stone (0x13)",
                data.GameData.ContainerCapacity.Check(Item(0x8D), Item(0x13)) == UWContainerCapacity.ResultEnum.WrongType, true);
            ExpectBool("quiver: takes an arrow (0x12)",
                data.GameData.ContainerCapacity.Check(Item(0x8D), Item(0x12)) == UWContainerCapacity.ResultEnum.Fits, true);

            UWObject Bowl(params int[] contents)
            {
                UWObject bowl = Item(UWStewRules.BowlObjectId);

                foreach (int id in contents)
                    bowl.Contents.Add(Item(id));

                return bowl;
            }

            int Mix(UWObject bowl)
            {
                UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);

                inventory.Backpack[0] = bowl;

                return data.Session.StewRules.TryMix(inventory);
            }

            UWObject right = Bowl(0xBE, 0xD9, 0xB8, 0xB8);

            ExpectInt("stew: rotworm, mushroom and port mix", Mix(right), UWStewRules.MixedMessage);
            ExpectInt("stew: the bowl becomes the stew", right.ID, UWStewRules.RotwormStewObjectId);
            ExpectInt("stew: the ingredients are gone", right.Contents.Count, 0);
            ExpectInt("stew: without the port nothing", Mix(Bowl(0xD9, 0xB8)), UWStewRules.WrongIngredientsMessage);
            ExpectInt("stew: a stranger in the bowl spoils it", Mix(Bowl(0xD9, 0xB8, 0xBE, 0xB0)), UWStewRules.WrongIngredientsMessage);
            ExpectInt("stew: no bowl", Mix(null), UWStewRules.NoBowlMessage);

            UWObject recipe = Item(0x13E);

            recipe.Quantity = 0x301;
            recipe.HasQuantity = true;
            ExpectBool("stew: the scroll with link 0x301 is the recipe", Session.StewRules.IsRecipe(recipe), true);
            recipe.Quantity = 0x220;
            ExpectBool("stew: a scroll with a text below 0x100 is not", Session.StewRules.IsRecipe(recipe), false);
        }

        /// <summary>UWGlowingRockRules: the glowing rock is not solid, and walked over it joins the
        /// carried one - at the pointer first, else in the inventory; without one nothing.</summary>
        private void CheckGlowingRock(DataImport data)
        {
            UWObject Rock(int quantity)
            {
                UWObject rock = new UWObject((ushort)UWGlowingRockRules.GlowingRockId);

                rock.HasQuantity = true;
                rock.Quantity = (ushort)quantity;

                return rock;
            }

            if (data.GameData.CommonObjectProperties != null
                && data.GameData.CommonObjectProperties.TryGet(UWGlowingRockRules.GlowingRockId, out UWCommonObjectProperties.Entry entry))
            {
                ExpectBool("glowing rock: has a height in COMOBJ", entry.Height > 0, true);
                ExpectBool("glowing rock: but is not solid", entry.IsSolid, false);
                ExpectBool("glowing rock: uses itself on whoever touches it", entry.UsedWhenThrown, true);
            }

            UWGameSession own = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWInventoryModel inventory = own.PlayerState.MakeInventory(() => data, () => null);

            ExpectBool("glowing rock: without a carried one nothing happens",
                own.GlowingRockRules.TryGather(Rock(1), null), false);

            UWObject carried = Rock(2);

            inventory.Backpack[3] = carried;
            ExpectBool("glowing rock: joins the one in the backpack",
                own.GlowingRockRules.TryGather(Rock(3), null), true);
            ExpectInt("glowing rock: the quantities add up", carried.Quantity, 5);

            UWObject atPointer = Rock(1);

            inventory.PickUpToCursor(atPointer);
            own.GlowingRockRules.TryGather(Rock(4), null);
            ExpectInt("glowing rock: the one at the pointer takes it first", atPointer.Quantity, 5);
            ExpectInt("glowing rock: the backpack one stays", carried.Quantity, 5);
        }

        /// <summary>Bronus' book opened from the backpack: the sentence, quest flag 8, the curse
        /// with three dice, and the book is gone - a bag beside it stays.</summary>
        private void CheckExplodingBook(DataImport data)
        {
            UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);
            UWObject bag = new UWObject(130);
            UWObject book = new UWObject((ushort)UWExplodingBook.BookObjectId);
            RecordingUsePort port = new RecordingUsePort();

            inventory.Backpack[0] = bag;
            inventory.Backpack[3] = book;
            Session.Quests.Set(UWExplodingBook.QuestFlag, 0);

            port.Register(Session);
            ExpectBool("exploding book: used", Session.ItemUse.TryUseImmediately(book, data, null, inventory, UWUsedFrom.Pack), true);
            RecordingUsePort.Remove(Session);
            ExpectBool("exploding book: the sentence", port.Lines.Contains("The book explodes in your face!"), true);
            ExpectInt("exploding book: quest flag 8", Session.Quests.Get(UWExplodingBook.QuestFlag), 1);
            ExpectBool("exploding book: the book is gone", inventory.Backpack[3] == null && inventory.Backpack[0] == bag, true);

            Session.Quests.Set(UWExplodingBook.QuestFlag, 0);
        }

        /// <summary>UWEquipmentWear: the door roll, the weapon and armour tests, and
        /// the dagger of the golem test - quality 15, seven points of wear, 8 left.</summary>
        private void CheckEquipmentWear(DataImport data)
        {
            // frp_check (COMBAT.C): a blow at a thing always lands, never critical (Attack and
            // Unarmed 0, every blow at a door hits).
            int hits = 0;
            int criticals = 0;

            for (int attempt = 0; attempt < 200; attempt++)
            {
                UWPlayerAttack.MeleeResult blow = Session.PlayerAttack.ResolveMelee(UWCombat.FistObjectId,
                    UWCombat.AttackKind.Bash, 1f, 10, 0, 10, 0, null, UWAttackResolution.ObjectDefender,
                    UWAttackResolution.NoPart);

                if (blow.Hit)
                    hits++;

                if (blow.Check == UWSkillCheck.ResultEnum.CriticalSuccess)
                    criticals++;
            }

            ExpectInt("blow at a thing: 200 of 200 land with Attack 0", hits, 200);
            ExpectInt("blow at a thing: never critical", criticals, 0);

            Check.Group("Equipment wear");

            ExpectBool("wear: a door with id and 7 = 0 never wears the weapon", UWEquipmentWear.WearsWeaponOnDoor(0x140, 0), false);
            ExpectBool("wear: door 0x147 at the highest roll (11 < 14)", UWEquipmentWear.WearsWeaponOnDoor(0x147, 0x7FFF), true);
            ExpectBool("wear: door 0x141 at a roll of 4 (4 < 2 fails)", UWEquipmentWear.WearsWeaponOnDoor(0x141, 0x2AAB), false);
            ExpectBool("wear: door 0x141 at the lowest roll", UWEquipmentWear.WearsWeaponOnDoor(0x141, 0), true);
            ExpectBool("wear: a chest is no door", UWEquipmentWear.WearsWeaponOnDoor(0x15D, 0), false);
            ExpectBool("wear: the dagger is a weapon", UWEquipmentWear.IsWearableWeapon(new UWObject(3)), true);
            ExpectBool("wear: a torch in the weapon hand is not", UWEquipmentWear.IsWearableWeapon(new UWObject(0x95)), false);
            ExpectBool("wear: the shield hand without a shield takes nothing",
                UWEquipmentWear.IsWearableArmour(new UWObject(3), UWArmorItemMap.BodySlot.LeftHandSlot), false);
            ExpectBool("wear: the helmet slot takes what is in it",
                UWEquipmentWear.IsWearableArmour(new UWObject(3), UWArmorItemMap.BodySlot.Helmet), true);

            // ObjWorn (INVDATA.C): the shield hand counts 0x2B-0x2F as worn too, 0x2A not.
            ExpectBool("wear: the shield hand takes a shield",
                UWEquipmentWear.IsWearableArmour(new UWObject(0x3B), UWArmorItemMap.BodySlot.LeftHandSlot), true);
            ExpectBool("wear: ... and a plate helmet",
                UWEquipmentWear.IsWearableArmour(new UWObject(0x2E), UWArmorItemMap.BodySlot.LeftHandSlot), true);
            ExpectBool("wear: ... and dragon skin boots",
                UWPlayerCritterRow.IsWornInShieldHand(0x2F), true);
            ExpectBool("wear: ... not leather boots 0x2A", UWPlayerCritterRow.IsWornInShieldHand(0x2A), false);
            ExpectBool("wear: ... not a ring 0x36", UWPlayerCritterRow.IsWornInShieldHand(0x36), false);
            ExpectInt("wear: savegame slot 8 is the left hand", (int)UWInventoryModel.FromSavegameSlot(8),
                (int)UWArmorItemMap.BodySlot.LeftHandSlot);

            UWObject dagger = new UWObject(3) { Quality = 15 };

            ExpectInt("wear: the dagger is damaged by 7",
                (int)Session.EquipmentWear.Wear(dagger, 7, out string message), (int)UWEquipmentWear.Outcome.Damaged);
            ExpectInt("wear: 15 - 7 leaves 8", dagger.Quality, 8);
            ExpectBool("wear: Your dagger was damaged.", message == "Your dagger was damaged.", true);
            ExpectInt("wear: 9 more destroy it",
                (int)Session.EquipmentWear.Wear(dagger, 9, out message), (int)UWEquipmentWear.Outcome.Destroyed);
            ExpectBool("wear: Your dagger was destroyed.", message == "Your dagger was destroyed.", true);
        }

        /// <summary>GitHub issue 37: the modern scheme's automatic key takes keys only - a lockpick of
        /// owner 0 must not "fit" every lock with id 0 and open it whatever the Picklock skill.</summary>
        private static void CheckAutomaticKey()
        {
            Check.Group("The modern scheme's automatic key");

            UWObject lockpick = new UWObject((ushort)UWObjectMechanics.LockpickObjectId) { Owner = 0 };
            UWObject key = new UWObject(0x100) { Owner = 0 };
            UWObject otherKey = new UWObject(0x102) { Owner = 5 };
            UWObject pickOnly = UWObjectMechanics.FindMatchingKey(new[] { lockpick }, 0);
            UWObject withKey = UWObjectMechanics.FindMatchingKey(new[] { lockpick, otherKey, key }, 0);
            UWObject byFive = UWObjectMechanics.FindMatchingKey(new[] { lockpick, otherKey, key }, 5);

            // UnlockDoor's key rule: a lock of id 0 takes no key at all.
            Check.Str("automatic key: a lone lockpick fits no lock 0, nor does a key of 0 (no key fits lock 0), the key of 5 fits lock 5",
                (pickOnly == null ? "none" : pickOnly.ID.ToString("X")) + " " + (withKey == null ? "none" : withKey.ID.ToString("X"))
                + " " + (byFive == null ? "none" : byFive.ID.ToString("X")),
                "none none 102");
        }

        private void CheckMoonstone(DataImport data)
        {
            Check.Group("Moonstone");

            int saved = Session.Story.MoonstoneLevel;

            // A bag inside a bag, chained the way the level data are: the container's quantity
            // field points at its first content, the link at the next one.
            UWObject stone = new UWObject((ushort)UWMoonstoneRules.MoonstoneId);
            UWObject candle = new UWObject(0x80) { Link = 1 };
            UWObject bag = new UWObject(0x80) { Quantity = 2 };
            UWObject outer = new UWObject(0x80) { Quantity = 3 };
            System.Collections.Generic.List<UWObject> master = new System.Collections.Generic.List<UWObject>
                { new UWObject(0), stone, candle, bag };
            outer.ResolveContents(master);
            bag.ResolveContents(master);

            ExpectBool("moonstone: the stone itself counts", UWMoonstoneRules.IsOrContainsMoonstone(stone), true);
            ExpectBool("moonstone: a bag inside a bag holding it counts", UWMoonstoneRules.IsOrContainsMoonstone(outer), true);
            ExpectBool("moonstone: an empty bag does not", UWMoonstoneRules.IsOrContainsMoonstone(new UWObject(0x80)), false);

            Session.Story.MoonstoneLevel = 2;
            Session.MoonstoneRules.OnTakenFromWorld(outer);
            ExpectInt("moonstone: taken from the world, nobody knows where", Session.Story.MoonstoneLevel, 0);
            Session.MoonstoneRules.OnPutIntoWorld(outer, 5);
            ExpectInt("moonstone: put down on level 5, Gate Travel goes there", Session.Story.MoonstoneLevel, 5);
            Session.MoonstoneRules.OnPutIntoWorld(new UWObject(0x80), 3);
            ExpectInt("moonstone: something else put down changes nothing", Session.Story.MoonstoneLevel, 5);

            Session.Story.MoonstoneLevel = saved;

            ExpectBool("moonstone: level 2 holds it at the start",
                data.Session.World.Levels != null && data.Session.World.Levels.Count > 1 && UWMoonstoneRules.FindHolderInLevel(data.Session.World.Levels[1]) != null, true);
        }

        private void CheckItemClassSpells(DataImport data)
        {
            Check.Group("Item spells of class 13");

            // The red potion on level 3 at 49/52 and the wand of the Frog on level 4 at 46/47 -
            // see UWItemSpellRules.
            ExpectInt("item spell: the red potion on level 3 carries Hallucination 13/5",
                ItemClassSpellAt(data, 2, 49, 52, 0xBB), 13 * 100 + 5);
            ExpectInt("item spell: the wand on level 4 carries the bullfrog reset 13/3",
                ItemClassSpellAt(data, 3, 46, 47, 0x9A), 13 * 100 + 3);

            // A rune spell is none of these: the potion of Lesser Heal form, 512 + 3.
            UWObject potion = new UWObject(0xBB) { HasQuantity = true, Flags = 4 | UWObjectRecordCodec.EnchantedFlag, Quantity = 512 + 3 };
            int major;
            int minor;
            ExpectBool("item spell: a rune spell is not a class spell",
                Session.ObjectMechanics.TryGetItemClassSpell(potion, out major, out minor), false);
        }

        /// <summary>Major * 100 + minor of the first object of that id in the tile, or -1.</summary>
        private int ItemClassSpellAt(DataImport data, int level, int x, int y, int id)
        {
            UWLevel levelData = data.Session.World.Levels != null && data.Session.World.Levels.Count > level ? data.Session.World.Levels[level] : null;
            UWTile tile = levelData != null ? levelData.GetTile(x, y) : null;

            if (tile == null || tile.ObjectsInTile == null)
                return -1;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                int major;
                int minor;

                if (obj != null && obj.ID == id
                    && Session.ObjectMechanics.TryGetItemClassSpell(obj, out major, out minor))
                    return major * 100 + minor;
            }

            return -1;
        }

        private void CheckLocks()
        {
            // THE DOOR CAPTURE LIFTS BOTH KINDS: a door and a portcullis open 24
            // above their closed height and close back onto it - the original's animo raises the
            // grate by the same 0x18 that OpenDoor adds to a door at once (locks-traps notes).
            UWObject door = new UWObject(0x141) { ZPos = 56 };
            new UWDoorRecord(door).SetOpen(true);
            ExpectInt("door capture: an opened door is the open id", door.ID, 0x149);
            ExpectInt("door capture: ... 24 higher", door.ZPos, 80);
            new UWDoorRecord(door).SetOpen(false);
            ExpectInt("door capture: ... and back on the floor when closed", door.ZPos, 56);

            UWObject grate = new UWObject(0x146) { ZPos = 96 };
            new UWDoorRecord(grate).SetOpen(true);
            ExpectInt("door capture: an opened portcullis is 0x14E", grate.ID, 0x14E);
            ExpectInt("door capture: ... 24 higher as well (level 1 tile 9/35: floor 96, grate 120)", grate.ZPos, 120);
            new UWDoorRecord(grate).SetOpen(false);
            ExpectInt("door capture: ... and down again when closed", grate.ZPos, 96);

            Check.Group("Locks (UnlockDoor)");

            // A chest with a locked lock of id 5, difficulty 0, without the keep bit.
            UWObject lockObject = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 1, Quantity = 5 };
            UWObject chest = new UWObject(0x15D) { Quantity = 1 };
            chest.ResolveContents(new System.Collections.Generic.List<UWObject> { new UWObject(0), lockObject });

            ExpectInt("lock: a pick of skill 30 opens difficulty 0",
                (int)Session.LockRules.Unlock(null, chest, lockObject, false, -30), (int)UWLockRules.Outcome.Unlocked);
            ExpectBool("lock: without the keep bit the lock is gone", chest.Contents.Contains(lockObject), false);

            UWObject kept = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 3, Quantity = 5 };
            UWObject barrel = new UWObject(0x15D) { Quantity = 1 };
            barrel.ResolveContents(new System.Collections.Generic.List<UWObject> { new UWObject(0), kept });

            ExpectInt("lock: a wrong key does not fit",
                (int)Session.LockRules.Unlock(null, barrel, kept, false, 4), (int)UWLockRules.Outcome.Failed);
            ExpectInt("lock: the right key unlocks",
                (int)Session.LockRules.Unlock(null, barrel, kept, false, 5), (int)UWLockRules.Outcome.Unlocked);
            ExpectBool("lock: with the keep bit the lock stays", barrel.Contents.Contains(kept), true);
            ExpectInt("lock: a pick on an unlocked lock is 'not locked'",
                (int)Session.LockRules.Unlock(null, barrel, kept, false, -30), (int)UWLockRules.Outcome.NotLocked);
            ExpectInt("lock: the key does not lock an open container",
                (int)Session.LockRules.Unlock(null, barrel, kept, true, 5), (int)UWLockRules.Outcome.NotLocked);
            ExpectInt("lock: the key locks it again",
                (int)Session.LockRules.Unlock(null, barrel, kept, false, 5), (int)UWLockRules.Outcome.Locked);

            UWObject hard = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 3, Quantity = 0, ZPos = 0xF };
            ExpectInt("lock: difficulty 15 withstands even the Unlock spell",
                (int)Session.LockRules.Unlock(null, barrel, hard, false, -UWLockRules.UnlockSpellSkill), (int)UWLockRules.Outcome.Failed);
            ExpectInt("lock: a lock of id 0 takes no key",
                (int)Session.LockRules.Unlock(null, barrel, hard, false, 1), (int)UWLockRules.Outcome.Failed);
        }
    }
}
