#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE WORLD'S OBJECTS (IUWWorld.Objects): what the rules do with a thing of the level - out of it, into it, given to
    /// the player or put down at his feet, hidden, drawn again, an effect's picture on it, whether one fits a place - and
    /// the tidying of the far ones. A rule that needs nothing else of the world takes only this.
    /// </summary>
    public interface IUWWorldObjects
    {
        /// <summary>SET_INVIS (the hack trap 39): the object's invisible bit written, then its picture shown or hidden.</summary>
        void SetHidden(UWObject obj, bool hidden);

        /// <summary>The object's look built anew after its kind or a field that shows changed (a wall picture's owner, a
        /// bottle turned coin): its picture in the world, or in the pack for a carried thing. False without a
        /// picture.</summary>
        bool Redraw(UWObject obj);

        /// <summary>An object leaves the world, display included (UWWorldEdit.Remove: out of its
        /// tile list, its slot back). False when it was not in the world or there is no level.</summary>
        bool Remove(UWObject obj);

        /// <summary>
        /// A thing the game hands the player (UWInventoryModel.GiveToPlayer): the pointer when it is
        /// free, else the backpack, else the floor at his feet; preferBags puts it away first, as
        /// the modern scheme does. False only when nothing could be given at all - no item, no
        /// inventory, or no level to lay it in.
        /// </summary>
        bool GiveToHand(UWObject item, bool preferBags);

        /// <summary>Puts an object into a tile of the level, display included, at the fine
        /// position and height it carries - a creation trap's copy of its template, the
        /// conversation's place_object (UWWorldPlacement.PlaceAtTemplate). False
        /// when it could not be placed.</summary>
        bool Spawn(UWObject obj, UWTilePos tile);

        /// <summary>put_at with stay_centered (motion/COLLIDE.C, drop_around_place): the object at its own fine
        /// position and height in the tile if it fits there (can_place against the terrain and every solid object,
        /// creatures included), else at the first of up to 23 random spots within range eighths that fits, else
        /// at the point itself unless the culling test takes it. A creation trap's copy (TRIGGER.C,
        /// TRAP_CREATE_OBJECT, range 4). False when it is gone.</summary>
        bool PutAt(UWObject obj, UWTilePos tile, int range);

        /// <summary>A new object of this kind (CreateObj: quality 40) in the centre of a tile - the
        /// Vas rune of the emerald puzzle, the moongate in the volcano. quantity 0 gives the stack
        /// rule of its class; above 0 it is the count, or for the moongate its link field (0x2C0,
        /// its colour), with the quantity bit set. arrival: where in the tile's list (the stone
        /// at the head, the moongate at the tail - UWWorldEdit.Arrival). False without data.</summary>
        bool SpawnNew(int objectId, UWTilePos tile, int quantity, UWWorldEdit.Arrival arrival);

        /// <summary>place_object with a negative x: the item goes down at the player's feet
        /// (put_at at his tile, stay_centered, range 6, never culled). Nothing without a view to find
        /// the feet by.</summary>
        void DropAtPlayer(UWObject item);

        /// <summary>Puts an item down around the player (PlaceObjectAtNPC_seg026_12E5 with the
        /// player object and radius 5) - what the player still has laid out when a conversation
        /// ends (end_barter_ovr095_3C2).</summary>
        void DropAroundPlayer(UWObject item);

        /// <summary>Puts an item down around a creature (PlaceObjectAtNPC_seg026_12E5 with radius
        /// 5) - bought goods the player left on the partner's side when a conversation ends
        /// (end_barter_ovr095_3C2). False when the culling test took it (near_mob_put_at's
        /// failure).</summary>
        bool DropAtCreature(UWObject item, UWNpc? npc);

        /// <summary>Puts an object down at a world point (east and north in world units), on the
        /// floor of its tile, as a dropped object - the summoned food and creature.</summary>
        bool DropAt(UWObject obj, float worldX, float worldZ);

        /// <summary>The Rune of Warding's objects on a tile (its trigger and trap); false when there
        /// is no room.</summary>
        bool SpawnWardRune(int tileX, int tileY);

        /// <summary>A boulder appears below the ceiling of the tile and falls on the motion core -
        /// a piece of Tremor's debris. False when it could not be made.</summary>
        bool DropBoulder(int objectId, int tileX, int tileY);

        /// <summary>obj_deal with a thing put high in a square (the vending machine's sale at zpos 0x76): it falls on the
        /// motion core from its own fine position and height to what lies below, pushed with a small random speed (obj_deal's
        /// how). False when it could not be made.</summary>
        bool DropThing(UWObject obj, int tileX, int tileY, bool pushed = false);

        /// <summary>can_place (motion/COLLIDE.C) on the motion core: whether an object of this kind fits at the point
        /// (eighths of a tile) and height (zpos) - walls and ceiling, every solid object in the tile lists a door
        /// included, and unless flier not hanging more than range above what it would rest on.</summary>
        bool CanPlace(int itemId, int x8, int y8, int z, bool flier, int range);

        /// <summary>can_place for an object that IS in the level: index is its index in the level's list (can_place's
        /// index argument, curP->index) - the scan passes over it, so it is not in its own way, and takes the mover's
        /// kind from it (a creature's box is one narrower and passes switches, ObjectCheck's isnpc). The sleep ambush
        /// asks it for the creature it moves (wander_that_monster, CRITTIME.C:349).</summary>
        bool CanPlace(int itemId, int index, int x8, int y8, int z, bool flier, int range);

        /// <summary>The magic satellite in flight at the spot (eighths, zpos) with its heading byte and speed, its source
        /// the mobile index owner (1 the player). False when it could not be made.</summary>
        bool LaunchSatellite(int x8, int y8, int z, int heading, int speedByte, int owner);

        /// <summary>An effect picture on an object of the level - a creature, or a thing a
        /// trap marks - for seconds, as put_effect places it: at its spot, its feet plus eighths eighths of its
        /// COMOBJ height (UWAreaSpellRules.CreatureEffectZPos) - 7 for a spell's sparkle, 2 for a wound's splash.</summary>
        void ShowEffectAt(UWObject obj, int effectObjectId, float seconds, int eighths = UWAreaSpellRules.SpellEffectEighths);

        /// <summary>The tidying of far objects (Obj_GarbageCollect, UWWorldEdit.CollectGarbage): up
        /// to limit objects on tiles more than 10 - range from the player. Returns how many
        /// went; 0 without a level.</summary>
        int CollectGarbage(int range, int limit);
    }
}
