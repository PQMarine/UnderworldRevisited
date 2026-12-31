#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE OBJECTS OF THE CORE WORLD (UWLevelWorld.Objects): the level's edit and placement (UWSessionWorld), the things'
    /// bodies and the missiles; the pictures go through the scene's seat.
    /// </summary>
    public sealed class UWWorldObjects : IUWWorldObjects
    {
        /// <summary>The radius in eighths around the player's feet of place_object (BABLHACK.C).</summary>
        private const int PlaceObjectRange = 6;

        /// <summary>The radius in eighths of end_barter's PlaceObjectAtNPC and near_mob_put_at.</summary>
        private const int BarterDropRadius = 5;

        /// <summary>The lift of the drops around the player above the motion's feet, in world units: the skin of the
        /// capsule the player carried (UWPlayerMovement.BottomAboveFeet), which the drops scattered from.</summary>
        private const float FeetLift = 0.05f;

        /// <summary>The eighths of a tile along an axis.</summary>
        private const int EighthsPerTile = 8;

        private readonly UWGameSession _session;

        private readonly UWSessionWorld _world;

        private readonly UWLevelWorld _owner;

        /// <summary>The objects of a session's core world (UWLevelWorld.Objects).</summary>
        internal UWWorldObjects(UWGameSession session, UWSessionWorld world, UWLevelWorld owner)
        {
            _session = session;
            _world = world;
            _owner = owner;
        }

        private UWLevel? Level => _owner.Level;

        private DataImport? Data => _owner.Data;

        /// <summary>The front end's port, null without one.</summary>
        private IUWWorldPort? Port => _session.Ports.World;

        /// <summary>The session's missiles (UWSessionMotion.Missiles), null before the motion is made.</summary>
        private UWMissileWorld? Missiles => _world.Motion != null ? _world.Motion.Missiles : null;

        /// <summary>The placement of the level in play, null before it is built.</summary>
        private UWWorldPlacement? Placement => _world.IsLevelBuilt && Level != null ? _world.Placement : null;

        public void SetHidden(UWObject obj, bool hidden)
        {
            obj.IsHidden = hidden;
            Port?.ShowHidden(obj, hidden);
        }

        /// <summary>The object's place in the level's list; 0 without a level or a place in it.</summary>
        private int IndexOf(UWObject obj)
        {
            UWLevel? level = Level;

            return level != null ? level.ObjectIndexOf(obj) : 0;
        }

        /// <summary>
        /// AN OBJECT DRAWN AGAIN AFTER A CHANGE OF KIND: its look taken
        /// anew from its new id (hack 10 turns the armoury's hand axe into a cudgel, and the axe must not stay on
        /// the floor), a lying thing's body from the new kind, then the port's picture. False without one.
        /// </summary>
        public bool Redraw(UWObject obj)
        {
            UWLevel? level = Level;
            DataImport? data = Data;

            if (obj != null && data != null && level != null)
            {
                UWObjectAppearance.Apply(obj, data.GameData.Textures, level.TextureInfos);

                UWTile? tile = level.GetTile(obj.TileX, obj.TileY);

                if (tile != null && tile.ObjectsInTile.Contains(obj))
                    _world.Bodies.Renew(obj, data.GameData.CommonObjectProperties, level);
            }

            return obj != null && Port != null && Port.Redraw(obj);
        }

        /// <summary>put_effect on an object (EFFECT.C): at its spot, its feet plus eighths eighths of its COMOBJ height;
        /// without numbers for its kind at the centre of its picture. Nothing for a thing that is not of this level.</summary>
        public void ShowEffectAt(UWObject obj, int effectObjectId, float seconds, int eighths = UWAreaSpellRules.SpellEffectEighths)
        {
            if (IndexOf(obj) == 0)
                return;

            UWCommonObjectProperties? properties = Data != null ? Data.GameData.CommonObjectProperties : null;

            if (properties != null && properties.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry))
            {
                _session.Presentation.ShowEffect(effectObjectId, new UWSpot(new UWTilePos(obj.TileX, obj.TileY), obj.XPos, obj.YPos,
                    UWAreaSpellRules.CreatureEffectZPos(obj.ZPos, entry.Height, eighths)), seconds);

                return;
            }

            Port?.ShowEffectAtPicture(obj, effectObjectId, seconds);
        }

        /// <summary>
        /// An object out of the world (UWWorldEdit.Remove). WHAT ITS TILE LIST HELD DECIDES, not a picture
        /// that may still stand.
        /// </summary>
        public bool Remove(UWObject obj)
        {
            return obj != null && _world.Edit.Remove(obj);
        }

        /// <summary>
        /// The gift to the hand: into the session player's inventory, and where
        /// it does not go there onto the floor at his place, at the tail of the tile's list (ReturnObject's Obj_AddEnd).
        /// False without an inventory, or on the floor without a motion. The second game's gift goes to its own pack.
        /// </summary>
        public bool GiveToHand(UWObject item, bool preferBags)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (inventory == null)
                return false;

            if (inventory.GiveToPlayer(item, preferBags) != UWInventoryModel.GiveOutcome.Floor)
                return true;

            UWPlayerMotion? motion = _session.PlayerState.Motion;

            return motion != null && DropAtPoint(item, UWUnits.OriginalToWorldAxis(motion.Params.X),
                UWUnits.OriginalToWorldAxis(motion.Params.Y), UWWorldEdit.Arrival.PutDown);
        }

        /// <summary>
        /// A thing put on the floor at a world point (without a heading, a put-down's wall distance or a rest
        /// height): the tile under the point, the stored eighth nearest to it, the floor's height there
        /// (a slope's too), no flat floor needed. False before the level is built.
        /// </summary>
        private bool DropAtPoint(UWObject obj, float worldX, float worldZ, UWWorldEdit.Arrival arrival)
        {
            UWWorldPlacement? placement = Placement;

            if (placement == null)
                return false;

            UWTilePos tile = UWTileQueries.WorldToTile(worldX, worldZ);

            return placement.PlaceAtFloor(obj, tile.X, tile.Y, UWTileQueries.WorldToSubTile(worldX, tile.X),
                UWTileQueries.WorldToSubTile(worldZ, tile.Y), placement.FloorZPosAtPoint(tile.X, tile.Y, worldX, worldZ),
                arrival, false, true, -1, -1);
        }

        public bool Spawn(UWObject obj, UWTilePos tile)
        {
            UWWorldPlacement? placement = Placement;

            return placement != null && placement.PlaceAtTemplate(obj, tile.X, tile.Y);
        }

        public bool PutAt(UWObject obj, UWTilePos tile, int range)
        {
            UWWorldPlacement? placement = Placement;

            return placement != null && placement.PutAtTemplate(obj, tile.X, tile.Y, range);
        }

        public bool SpawnNew(int objectId, UWTilePos tile, int quantity, UWWorldEdit.Arrival arrival)
        {
            UWWorldPlacement? placement = Placement;

            return placement != null && placement.SpawnById(objectId, tile.X, tile.Y, arrival, quantity);
        }

        /// <summary>The player's feet as the drops scatter from them: the motion's fine place in world units, lifted by the
        /// old capsule's skin. False without a motion.</summary>
        private bool TryGetFeet(out float x, out float height, out float z)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            x = motion != null ? (motion.FineX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;
            z = motion != null ? (motion.FineY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;
            height = motion != null ? (motion.FineZ * UWWorldScale.UnitsPerOriginalUnit) + FeetLift : 0f;

            return motion != null;
        }

        /// <summary>
        /// place_object with a negative x (BABLHACK.C): put_at at the player's tile with its fine position 0/0,
        /// drop_around_place's stay_centered set, range 6 and nocull.
        /// </summary>
        public void DropAtPlayer(UWObject item)
        {
            UWWorldPlacement? placement = Placement;

            if (placement == null || !TryGetFeet(out float x, out float height, out float z))
                return;

            UWTilePos tile = UWTileQueries.WorldToTile(x, z);

            placement.ScatterAround(item, UWTileQueries.WorldToEighths(UWUnits.EighthsToWorldAxis(tile.X << 3)),
                UWTileQueries.WorldToEighths(UWUnits.EighthsToWorldAxis(tile.Y << 3)), height, PlaceObjectRange, tile, false, true,
                true, false, 0);
        }

        /// <summary>end_barter's PlaceObjectAtNPC: around the player's feet, radius 5; no second try when the culling took it.</summary>
        public void DropAroundPlayer(UWObject item)
        {
            UWWorldPlacement? placement = Placement;

            if (placement == null || !TryGetFeet(out float x, out float height, out float z))
                return;

            placement.ScatterAround(item, UWTileQueries.WorldToEighths(x), UWTileQueries.WorldToEighths(z), height,
                BarterDropRadius, UWTileQueries.WorldToTile(x, z), false, false, false, false, 0);
        }

        /// <summary>near_mob_put_at(talking_to, item, 5, cull): around the partner's own spot from its record.</summary>
        public bool DropAtCreature(UWObject item, UWNpc? npc)
        {
            UWWorldPlacement? placement = Placement;

            if (placement == null || npc == null)
                return false;

            return placement.ScatterAround(item, npc.EighthsX, npc.EighthsY, UWUnits.ZPosToWorld(npc.ZPos), BarterDropRadius,
                new UWTilePos(npc.RecordTileX, npc.RecordTileY));
        }

        /// <summary>A thing at the point on the floor of its tile, at the head of the tile's list (creat_spell's Obj_Add).</summary>
        public bool DropAt(UWObject obj, float worldX, float worldZ)
        {
            return DropAtPoint(obj, worldX, worldZ, UWWorldEdit.Arrival.Created);
        }

        /// <summary>
        /// THE PLAYER'S PUT-DOWN (ReturnObject's Obj_AddEnd): at the eighth the drop spot found, at the tail of its tile's list,
        /// on the floor there or on what can_place stood it on (restZPos, -1 for the floor). It lies in the player's facing
        /// (headingEighth, ours) unless the heading holds what the lore check found out. OURS, the wall distance rule
        /// (Docs/DEVIATIONS.md): the eighth is pulled clear of the tile's edges by the thing's radius, steps
        /// included, and out of a diagonal tile's solid half, else the nearest eighth of the tile that keeps both is taken.
        /// False before the level is built or when the tile has no such eighth.
        /// </summary>
        public bool PutDownFromHand(UWObject item, int x8, int y8, int restZPos, int headingEighth)
        {
            UWWorldPlacement? placement = Placement;
            UWTileQueries? queries = placement != null ? placement.Queries : null;
            UWLevel? level = Level;

            if (placement == null || queries == null || level == null)
                return false;

            int tileX = x8 >> 3;
            int tileY = y8 >> 3;
            UWTile? tile = level.GetTile(tileX, tileY);

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            if (!UWLoreCheck.CanBeIdentified(item, Data != null ? Data.GameData.CommonObjectProperties : null))
                item.Heading = (ushort)(headingEighth & 7);

            int radius = queries.PlacementRadius(item.ID);
            int x = x8 & 7;
            int y = y8 & 7;

            queries.KeepClearOfEdges(tileX, tileY, ref x, ref y, radius, true);

            if (InSolidHalf(tile, tileX, tileY, x, y)
                && !NearestClearEighth(queries, tile, tileX, tileY, radius, UWUnits.EighthsToWorldAxis(x8),
                    UWUnits.EighthsToWorldAxis(y8), out x, out y))
                return false;

            float worldX = UWUnits.SubTileToWorldAxis(tileX, x);
            float worldZ = UWUnits.SubTileToWorldAxis(tileY, y);

            return placement.PlaceAtFloor(item, tileX, tileY, x, y,
                placement.FloorZPosAtPoint(tileX, tileY, worldX, worldZ), UWWorldEdit.Arrival.PutDown, false, true,
                restZPos, -1);
        }

        /// <summary>The eighth of the tile nearest to the point that the edges leave where it is and that lies in the open
        /// half; false when there is none.</summary>
        private static bool NearestClearEighth(UWTileQueries queries, UWTile tile, int tileX, int tileY, int radius,
            float worldX, float worldZ, out int x, out int y)
        {
            float best = float.MaxValue;

            x = -1;
            y = -1;

            for (int eighthX = 0; eighthX < EighthsPerTile; eighthX++)
            {
                for (int eighthY = 0; eighthY < EighthsPerTile; eighthY++)
                {
                    int clearX = eighthX;
                    int clearY = eighthY;

                    queries.KeepClearOfEdges(tileX, tileY, ref clearX, ref clearY, radius, true);

                    if (clearX != eighthX || clearY != eighthY || InSolidHalf(tile, tileX, tileY, eighthX, eighthY))
                        continue;

                    float dx = UWUnits.SubTileToWorldAxis(tileX, eighthX) - worldX;
                    float z = UWUnits.SubTileToWorldAxis(tileY, eighthY) - worldZ;
                    float distance = (dx * dx) + (z * z);

                    if (distance < best)
                    {
                        best = distance;
                        x = eighthX;
                        y = eighthY;
                    }
                }
            }

            return x >= 0;
        }

        /// <summary>Whether an eighth of a diagonal tile lies in its solid half (the open half is named by the type, where
        /// the floor's triangle lies).</summary>
        private static bool InSolidHalf(UWTile tile, int tileX, int tileY, int x, int y)
        {
            float relativeX = (UWUnits.SubTileToWorldAxis(tileX, x) - UWUnits.TileCentreToWorldAxis(tileX)) / UWWorldScale.TileHalfSize;
            float z = (UWUnits.SubTileToWorldAxis(tileY, y) - UWUnits.TileCentreToWorldAxis(tileY)) / UWWorldScale.TileHalfSize;
            float openX;
            float openZ;

            switch (tile.TileType)
            {
                case UWTile.TileTypeEnum.diagonal_ne: openX = 1f; openZ = 1f; break;
                case UWTile.TileTypeEnum.diagonal_nw: openX = -1f; openZ = 1f; break;
                case UWTile.TileTypeEnum.diagonal_se: openX = 1f; openZ = -1f; break;
                case UWTile.TileTypeEnum.diagonal_sw: openX = -1f; openZ = -1f; break;
                default: return false;
            }

            return (relativeX * openX) + (z * openZ) < 0f;
        }

        public bool SpawnWardRune(int tileX, int tileY)
        {
            return Level != null && _session.TrapRules.CastTrapSpell(_world.Edit, Data?.GameData.ObjectFactory,
                tileX, tileY, UWObjectMechanics.WardTrapId);
        }

        /// <summary>
        /// A boulder below the ceiling, falling (tremor_area's put_at with range 0 first): where it
        /// does not fit at the point the culling test decides, and a boulder it takes is never made.
        /// </summary>
        public bool DropBoulder(int objectId, int tileX, int tileY)
        {
            UWTileQueries tiles = _owner.Tiles;

            if (tiles != null
                && !_world.Placement.ObjectFitsAt(objectId, (tileX << 3) + UWMissileWorld.BoulderSubTile,
                    (tileY << 3) + UWMissileWorld.BoulderSubTile, UWMissileWorld.BoulderSpawnZPos)
                && tiles.Culls(objectId, 1))
                return false;

            UWMissileWorld? missiles = Missiles;

            return missiles != null && missiles.DropBoulder(objectId, tileX, tileY) != null;
        }

        public bool DropThing(UWObject obj, int tileX, int tileY, bool pushed = false)
        {
            UWMissileWorld? missiles = Missiles;

            return missiles != null && missiles.DropThing(obj, tileX, tileY, pushed) != null;
        }

        /// <summary>can_place over the current level (UWWorldPlacement.ObjectFitsAt).</summary>
        public bool CanPlace(int itemId, int x8, int y8, int z, bool flier, int range)
        {
            return _world.Placement.ObjectFitsAt(itemId, x8, y8, z, flier, range);
        }

        public bool CanPlace(int itemId, int index, int x8, int y8, int z, bool flier, int range)
        {
            return _world.Placement.ObjectFitsAt(itemId, index, x8, y8, z, flier, range);
        }

        /// <summary>The magic satellite through the missiles.</summary>
        public bool LaunchSatellite(int x8, int y8, int z, int heading, int speedByte, int owner)
        {
            UWMissileWorld? missiles = Missiles;

            return missiles != null && missiles.LaunchSatellite(x8, y8, z, heading, speedByte, owner) != null;
        }

        public int CollectGarbage(int range, int limit)
        {
            return Level != null ? _world.Edit.CollectGarbage(range, limit) : 0;
        }
    }
}
