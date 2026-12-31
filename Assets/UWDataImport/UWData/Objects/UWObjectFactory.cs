#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ONE WAY A NEW OBJECT COMES INTO BEING during play, after CreateObj (UnderworldExhumed
    /// MAPADDR.C): quality 40, no owner, no next link, z 0, heading 0, fine
    /// position 3/3 (near the middle of a tile), the flags and the id bits (enchanted, door
    /// direction, invisible) clear. An item whose COMOBJ stack class is 0 or 2 starts as a stack
    /// of one (the quantity bit with a link of 1); any other has a link of 0 and no quantity bit.
    ///
    /// What a caller does AFTERWARDS stays the caller's: creat_spell (SPELLS.C) sets 0x3F on
    /// the conjured food and runs creature_obj_init on a summoned creature
    /// (UWNpc.InitialiseAsNew); go_fish's fish gets 0x3F (USEITEMS.C UseMagic);
    /// plant_seed sets the tree's tenacious bit (SKILLS.C); npc_inv_create gives the barter's
    /// item 0x3F (BARTER.C); add_animobj writes the first frame into the owner field
    /// (UWWorldPlacement.BuildObject). The creation mark (UWObject.MarkSpawned) is the caller's
    /// too. The picture comes from UWObjectAppearance.
    /// </summary>
    public sealed class UWObjectFactory
    {
        private readonly UWCommonObjectProperties? _common;

        private readonly UWTextures? _textures;

        /// <summary>The factory of one installation's tables (UWGameData.ObjectFactory). Without the object table every
        /// kind starts without a count; without the pictures CreatePictured gives nothing.</summary>
        public UWObjectFactory(UWCommonObjectProperties? common, UWTextures? textures)
        {
            _common = common;
            _textures = textures;
        }

        /// <summary>What CreateObj writes into the quality field of every new object: 40.</summary>
        public const int DefaultQuality = 0x28;

        /// <summary>The fine position CreateObj gives: 3/3, near the middle of the tile.</summary>
        public const int DefaultFinePosition = 3;

        /// <summary>A quantity or quality argument that asks for CreateObj's own value.</summary>
        public const int Unset = -1;

        /// <summary>
        /// A new object of this kind. quantity Unset leaves the stack rule to COMOBJ, as
        /// CreateObj does; above 0 makes it a stack of that many (the quantity bit set, as a
        /// caller that knows its count sets it); 0 gives no count and no bit (what the sites
        /// meant by 0 before the factory; the logic objects of the ward rune ask for it).
        /// quality 0 to 63 is written as given; Unset gives 40. A creature id gives a UWNpc,
        /// the mobile record, with its nineteen bytes zero (CreateObj takes a creature from the
        /// mobile list and does not initialise it).
        /// </summary>
        public UWObject Create(int objectId, int quantity = Unset, int quality = Unset)
        {
            UWObject created = UWObjectIds.IsCreature(objectId)
                ? new UWNpc((ushort)objectId)
                : new UWObject((ushort)objectId);

            created.Quality = (ushort)(quality >= 0 ? quality & UWObjectIds.MaxQuality : DefaultQuality);
            created.Owner = 0;
            created.Link = 0;
            created.ZPos = 0;
            created.Heading = 0;
            created.XPos = DefaultFinePosition;
            created.YPos = DefaultFinePosition;
            created.Flags = 0;
            created.IsEnchanted = false;
            created.DoorDirection = false;
            created.IsHidden = false;

            if (quantity > 0)
            {
                created.HasQuantity = true;
                created.Quantity = (ushort)quantity;
            }
            else if (quantity == Unset && _common != null && _common.StartsWithQuantity(objectId))
            {
                created.HasQuantity = true;
                created.Quantity = 1;
            }
            else
            {
                created.HasQuantity = false;
                created.Quantity = 0;
            }

            return created;
        }

        /// <summary>Create with the picture attached. Null when the data has no picture for the id (the sites that built
        /// their object by hand gave up then; the spawner skips an object without one).</summary>
        public UWObject? CreatePictured(int objectId, int quantity = Unset, int quality = Unset)
        {
            UWObject created = Create(objectId, quantity, quality);

            // An animation (0x1C0 to 0x1CF) takes its pictures from ANIMO.GR (UWObjectSpawner.GetAnimationTextures), so
            // the three above OBJECTS.GR's last picture are made too (the second game's homing dart trail 0x1CE).
            bool pictured = UWObjectAppearance.Apply(created, _textures, null);

            return pictured || UWObjectIds.IsAnimation(objectId) ? created : null;
        }
    }
}
