using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The fresh object (UWObjectFactory): CreateObj's
    /// fields against the real COMOBJ.DAT, the pictures UWObjectAppearance hands out, the
    /// create-object trap's copy, and where UWInventoryModel.GiveToPlayer puts a thing.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>CreateObj (MAPADDR.C): quality 40, owner 0, link 0, z 0, heading 0, fine
        /// position 3/3, flags and id bits clear; the quantity bit with a link of 1 for COMOBJ
        /// stack classes 0 and 2 only. Pinned on every id of the shipped table.</summary>
        private void CheckFactory(CheckContext context)
        {
            Check.Group("Factory (UWObjectFactory, UWObjectAppearance: CreateObj's fresh object)");

            DataImport data = context.Data;
            UWCommonObjectProperties common = data.GameData.CommonObjectProperties;

            if (common == null || data.GameData.Textures == null)
            {
                Check.Fail("factory", "no COMOBJ.DAT or no textures");

                return;
            }

            UWObject dagger = new UWObjectFactory(common, null).Create(1);

            Check.Int("factory: quality 40", dagger.Quality, UWObjectFactory.DefaultQuality);
            Check.Int("factory: owner 0", dagger.Owner, 0);
            Check.Int("factory: next link 0", dagger.Link, 0);
            Check.Int("factory: z 0", dagger.ZPos, 0);
            Check.Int("factory: heading 0", dagger.Heading, 0);
            Check.Int("factory: fine x 3", dagger.XPos, UWObjectFactory.DefaultFinePosition);
            Check.Int("factory: fine y 3", dagger.YPos, UWObjectFactory.DefaultFinePosition);
            Check.Int("factory: flags 0", dagger.Flags, 0);
            Check.Bool("factory: not enchanted", dagger.IsEnchanted, false);
            Check.Bool("factory: door direction clear", dagger.DoorDirection, false);
            Check.Bool("factory: not invisible", dagger.IsHidden, false);
            Check.Bool("factory: no picture without textures", dagger.Texture == null, true);

            // The stack rule on every id the table has.
            int[] perClass = new int[4];
            int againstRule = 0;
            int creatures = 0;

            for (int id = 0; id < 512; id++)
            {
                UWCommonObjectProperties.Entry entry;

                if (!common.TryGet(id, out entry))
                    break;

                perClass[entry.QuantityClass]++;

                UWObject fresh = new UWObjectFactory(common, null).Create(id);
                bool stack = entry.QuantityClass == 0 || entry.QuantityClass == 2;

                if (fresh.HasQuantity != stack || fresh.Quantity != (stack ? 1 : 0))
                    againstRule++;

                if (UWObjectIds.IsCreature(id) && fresh is UWNpc)
                    creatures++;
            }

            Check.Int("factory: every id follows the stack rule (0 exceptions)", againstRule, 0);
            Check.Int("factory: a creature id gives the mobile record (64 of them)", creatures, 64);
            // The shipped COMOBJ.DAT: 257 ids of class 0, 237 of class 1, none of class 2 and
            // 18 of class 3.
            Check.Int("factory: ids of stack class 0 (a count)", perClass[0], 257);
            Check.Int("factory: ids of stack class 1", perClass[1], 237);
            Check.Int("factory: ids of stack class 2 (a count, none shipped)", perClass[2], 0);
            Check.Int("factory: ids of stack class 3", perClass[3], 18);

            UWObject stones = new UWObjectFactory(common, null).Create(UWObjectMechanics.SlingStoneObjectId);

            Check.Bool("factory: a sling stone starts as a stack", stones.HasQuantity, true);
            Check.Int("factory: ... of one", stones.Quantity, 1);
            Check.Bool("factory: a dagger has no count", dagger.HasQuantity, false);
            Check.Bool("factory: a fish starts as a stack of one (the catch)",
                new UWObjectFactory(common, null).Create(0xB6).HasQuantity, true);
            Check.Bool("factory: the silver seed does", new UWObjectFactory(common, null).Create(UWObjectIds.SilverSeed).HasQuantity, true);
            Check.Bool("factory: the silver tree does (SAVE3)", new UWObjectFactory(common, null).Create(UWObjectIds.SilverTree).HasQuantity, true);
            Check.Bool("factory: the Cup of Wonder does too", new UWObjectFactory(common, null).Create(UWObjectIds.CupOfWonder).HasQuantity, true);
            Check.Bool("factory: the Key of Truth does too", new UWObjectFactory(common, null).Create(UWObjectIds.KeyOfTruth).HasQuantity, true);
            Check.Bool("factory: a move trigger has no count (its word is a link)",
                new UWObjectFactory(common, null).Create(UWObjectMechanics.MoveTriggerId).HasQuantity, false);
            Check.Bool("factory: a ward trap has no count",
                new UWObjectFactory(common, null).Create(UWObjectMechanics.WardTrapId).HasQuantity, false);

            // The caller's own count and quality.
            UWObject three = new UWObjectFactory(common, null).Create(UWObjectMechanics.SlingStoneObjectId, 3, 5);

            Check.Bool("factory: a count of three sets the bit", three.HasQuantity, true);
            Check.Int("factory: ... and the count", three.Quantity, 3);
            Check.Int("factory: a quality of five is kept", three.Quality, 5);
            Check.Bool("factory: a count of zero gives no bit even for a stone",
                new UWObjectFactory(common, null).Create(UWObjectMechanics.SlingStoneObjectId, 0).HasQuantity, false);
            Check.Int("factory: a quality beyond six bits is masked", new UWObjectFactory(common, null).Create(1, UWObjectFactory.Unset, 0x7F).Quality, 0x3F);
            Check.Int("factory: NewQuantity of a stone", common.NewQuantity(UWObjectMechanics.SlingStoneObjectId), 1);
            Check.Int("factory: NewQuantity of a dagger", common.NewQuantity(1), 0);
            Check.Bool("factory: an unknown id starts with none", common.StartsWithQuantity(5000), false);
            Check.Bool("factory: no table, no count", new UWObjectFactory(null, null).Create(16).HasQuantity, false);

            // The pictures.
            UWObject pictured = data.GameData.ObjectFactory.CreatePictured(1);

            Check.Bool("appearance: a dagger from the data has its picture", pictured != null && pictured.Texture != null, true);
            // 461 is an animation (0x1CD): no OBJECTS.GR picture, but ANIMO.GR's frames, so it is made (the
            // homing dart's trail 0x1CE); a non-animation without a picture still gives null.
            UWObject animation = data.GameData.ObjectFactory.CreatePictured(461);

            Check.Bool("appearance: id 461, an animation without an OBJECTS.GR picture, is made without one",
                animation != null && animation.Texture == null, true);

            UWObject pillar = new UWObjectFactory(common, null).Create(352);

            pillar.Flags = 2;
            Check.Bool("appearance: the pillar wears a TMOBJ texture", UWObjectAppearance.Apply(pillar, data.GameData.Textures, null), true);
            Check.Bool("appearance: ... and keeps its OBJECTS.GR icon", pillar.Icon != null && pillar.Icon != pillar.Texture, true);
            Check.Bool("appearance: the pillar's texture is TMOBJ 2",
                pillar.Texture == data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.TMOBJ, 2), true);

            UWLevel level = context.Level(0);
            UWObject door = new UWObjectFactory(common, null).Create(UWObjectIds.FirstClosedDoor);

            Check.Bool("appearance: a door away from a level keeps its icon as the picture",
                UWObjectAppearance.Apply(door, data.GameData.Textures, null) && door.Texture == door.Icon, true);

            if (level != null)
            {
                Check.Bool("appearance: on level 1 the door takes the level's door texture",
                    UWObjectAppearance.Apply(door, data.GameData.Textures, level.TextureInfos)
                    && door.Texture == data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.DOORS,
                        level.TextureInfos[UWObjectAppearance.DoorTextureTableStart]), true);

                // The level's reading comes through the same code: the first door of level 1 wears what
                // Apply gives a fresh door with the same id.
                UWObject loaded = null;

                foreach (UWObject at in level.Masterlist)
                {
                    if (at != null && at.ID == UWObjectIds.FirstClosedDoor)
                    {
                        loaded = at;

                        break;
                    }
                }

                Check.Bool("appearance: the level's door 320 wears the same", loaded != null && loaded.Texture == door.Texture, true);
            }

            Check.Bool("appearance: Picture of an id beyond the file is null", UWObjectAppearance.Picture(data.GameData.Textures, 10000) == null, true);

            CheckClone();
            CheckGiveToPlayer(data);
        }

        /// <summary>UWInventoryModel.GiveToPlayer: the pointer when free, else
        /// the backpack, else the floor; with preferBags the backpack first.</summary>
        private void CheckGiveToPlayer(DataImport data)
        {
            UWInventoryModel model = new UWInventoryModel(() => data, () => null, Session);
            UWObject fish = data.GameData.ObjectFactory.Create(0xB6);
            UWObject cup = data.GameData.ObjectFactory.Create(UWObjectIds.CupOfWonder);
            UWObject key = data.GameData.ObjectFactory.Create(UWObjectIds.KeyOfTruth);
            UWObject seed = data.GameData.ObjectFactory.Create(UWObjectIds.SilverSeed);

            Check.Bool("give: nothing goes nowhere", model.GiveToPlayer(null, false) == UWInventoryModel.GiveOutcome.Floor, true);
            Check.Bool("give: a free pointer takes the fish", model.GiveToPlayer(fish, false) == UWInventoryModel.GiveOutcome.Hand, true);
            Check.Bool("give: ... it hangs there", model.CursorItem == fish, true);
            Check.Bool("give: with the pointer full the cup goes into the backpack",
                model.GiveToPlayer(cup, false) == UWInventoryModel.GiveOutcome.Stored, true);
            Check.Bool("give: ... first place", model.Backpack[0] == cup, true);
            Check.Bool("give: ... and the fish stays on the pointer", model.CursorItem == fish, true);

            for (int slot = 0; slot < model.Backpack.Length; slot++)
                if (model.Backpack[slot] == null)
                    model.Backpack[slot] = new UWObject(1);

            Check.Bool("give: pointer and backpack full, the key goes to the floor",
                model.GiveToPlayer(key, false) == UWInventoryModel.GiveOutcome.Floor, true);
            Check.Bool("give: ... nothing in the inventory changed", model.CursorItem == fish && model.Backpack[0] == cup, true);

            // Bags first (the modern scheme's seed).
            model.TakeCursorItem();
            Check.Bool("give: bags first with a full backpack and a free pointer takes the pointer",
                model.GiveToPlayer(seed, true) == UWInventoryModel.GiveOutcome.Hand, true);
            Check.Bool("give: ... the seed hangs there", model.CursorItem == seed, true);
            Check.Bool("give: bags first with everything full goes to the floor",
                model.GiveToPlayer(key, true) == UWInventoryModel.GiveOutcome.Floor, true);

            model.TakeCursorItem();
            model.Backpack[5] = null;
            Check.Bool("give: bags first with room puts the seed away",
                model.GiveToPlayer(seed, true) == UWInventoryModel.GiveOutcome.Stored, true);
            Check.Bool("give: ... in the free place", model.Backpack[5] == seed, true);
            Check.Bool("give: ... and the pointer stays free", model.CursorItem == null, true);

            model.Backpack[5] = null;
            model.BeginDragFromExternal(fish);
            Check.Bool("give: bags first with the pointer full still finds the backpack",
                model.GiveToPlayer(key, true) == UWInventoryModel.GiveOutcome.Stored, true);
            Check.Bool("give: ... there", model.Backpack[5] == key, true);
        }

        /// <summary>The create-object trap's copy (TRIGGER.C TRAP_CREATE_OBJECT, UWObject.Clone):
        /// the record, and of the template's chain only the first item, copied, with its own
        /// chain cut. On a hand-built object list: record 1 a chest whose chain starts at 2 (a
        /// stack of five stones), then 3 (a dagger); record 4 a wand whose chain is the spell at
        /// 5; record 6 a bag holding the wand.</summary>
        private static void CheckClone()
        {
            List<UWObject> master = new List<UWObject>();

            for (int at = 0; at < 8; at++)
                master.Add(null);

            UWObject chest = new UWObject(0x80) { Quantity = 2, Quality = 7, Flags = 3 };
            UWObject stones = new UWObject(0x10) { HasQuantity = true, Quantity = 5, Link = 3 };
            UWObject dagger = new UWObject(1);
            UWObject wand = new UWObject(0x98) { Quantity = 5 };
            UWObject spell = new UWObject(0x120);
            UWObject bag = new UWObject(0x80) { Quantity = 4 };

            master[1] = chest;
            master[2] = stones;
            master[3] = dagger;
            master[4] = wand;
            master[5] = spell;
            master[6] = bag;

            foreach (UWObject record in master)
                record?.ResolveContents(master);

            UWObject copy = UWObject.Clone(chest, master);

            Check.Bool("clone: a new record", copy != null && copy != chest, true);
            Check.Int("clone: the fields come along (quality)", copy.Quality, 7);
            Check.Int("clone: ... (flags)", copy.Flags, 3);
            Check.Int("clone: the template holds its chain", chest.Contents.Count, 2);
            Check.Bool("clone: the copy has a list of its own", copy.Contents != chest.Contents, true);
            Check.Int("clone: ... holding the first item only", copy.Contents.Count, 1);
            Check.Bool("clone: ... which is a copy, not the template's stones", copy.Contents[0] != stones, true);
            Check.Int("clone: ... of the same kind", copy.Contents[0].ID, 0x10);
            Check.Int("clone: ... and count", copy.Contents[0].Quantity, 5);
            Check.Int("clone: ... with its next link cut", copy.Contents[0].Link, 0);
            Check.Int("clone: the copy's own link word is clear (the writer rebuilds it)", copy.Quantity, 0);
            Check.Bool("clone: the template keeps both items", chest.Contents.Count == 2 && chest.Contents[1] == dagger, true);

            // A bag holding a wand: the wand comes along, its spell does not.
            UWObject bagCopy = UWObject.Clone(bag, master);

            Check.Int("clone: the bag's copy holds the wand", bagCopy.Contents.Count == 1 ? bagCopy.Contents[0].ID : -1, 0x98);
            Check.Int("clone: ... without its spell (link word cut)", bagCopy.Contents[0].Quantity, 0);
            Check.Int("clone: ... and an empty list of its own", bagCopy.Contents[0].Contents.Count, 0);
            Check.Bool("clone: the template's wand still has its spell", wand.Contents.Count == 1 && wand.Contents[0] == spell, true);

            // A stack is copied as it is; without the list a trap keeps its link.
            UWObject stonesCopy = UWObject.Clone(stones);

            Check.Bool("clone: a stack copies as it is", stonesCopy.HasQuantity && stonesCopy.Quantity == 5 && stonesCopy.Contents.Count == 0, true);

            UWObject blind = UWObject.Clone(new UWObject((ushort)UWObjectMechanics.MoveTriggerId) { Quantity = 5 });

            Check.Bool("clone: without the list a trigger keeps its link", blind.Quantity == 5 && blind.Contents.Count == 0, true);

            // A creature's nineteen bytes are its own, and its inventory follows the same rule.
            UWNpc goblin = new UWNpc(0x40) { Quantity = 2 };

            goblin.ResolveContents(master);
            goblin.RawNpcBytes[3] = 9;

            UWNpc goblinCopy = UWObject.Clone(goblin, master) as UWNpc;

            Check.Bool("clone: a creature gives a creature", goblinCopy != null, true);
            Check.Bool("clone: ... with bytes of its own", goblinCopy.RawNpcBytes != goblin.RawNpcBytes && goblinCopy.RawNpcBytes[3] == 9, true);
            Check.Int("clone: ... carrying the first item of its template only", goblinCopy.Contents.Count, 1);
        }
    }
}
