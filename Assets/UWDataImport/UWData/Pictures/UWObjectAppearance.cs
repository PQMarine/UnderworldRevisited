#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHICH PICTURE AN OBJECT WEARS: the OBJECTS.GR image of its id, and for the few kinds
    /// that are drawn from another file (pillars, levers, bridges, gravestones, tables, chairs,
    /// wall decorations, switches, doors) that file's image, with the OBJECTS.GR one kept as
    /// the icon. The level's reading and UWObjectFactory both
    /// come through here.
    /// </summary>
    public static class UWObjectAppearance
    {
        /// <summary>The highest id with an OBJECTS.GR picture; the four above it have none.</summary>
        public const int LastPicturedObjectId = 460;

        /// <summary>The level's texture table (UWLevel.TextureInfos) holds the six door
        /// textures from this entry on.</summary>
        public const int DoorTextureTableStart = 58;

        /// <summary>Bridges with flags of 2 and above take the level's floor list from this entry
        /// on (the reference's bridge.cs: texture_map[flags - 2 + 48]).</summary>
        public const int BridgeFloorTableStart = 48;

        /// <summary>
        /// THE SECOND GAME'S TABLE (UW2 plan phase 2 step 3): UWLevel.Uw2TextureInfoCount entries - its 64
        /// textures for walls and floors alike, its six doors after them (UWLevel). So its doors start at
        /// 64 and a bridge's floor at 0 (the floor index straight into the map, as the tiles'). Told apart
        /// by the table's length.
        /// </summary>
        public const int Uw2DoorTextureTableStart = UWTextureMapUw2.TextureCount;

        public const int Uw2BridgeFloorTableStart = 0;

        private static bool IsUw2Table(ushort[] textureInfos) => textureInfos.Length == UWLevel.Uw2TextureInfoCount;

        /// <summary>TMOBJ.GR has 38 images in the shipped installation (checked by dumping them);
        /// a documented index beyond them is clamped to the last.</summary>
        public const int DocumentedChairTexture = 38;

        /// <summary>
        /// Attaches the pictures of its id to the object. textureInfos is the level's texture
        /// table for the kinds that draw a level texture (bridge, wall decoration, door); null
        /// leaves those with their icon only, which is what an object made away from a level
        /// gets. Returns whether the object has a picture at all afterwards - the data has none
        /// for an id beyond LastPicturedObjectId or when the file lacks the image.
        /// </summary>
        public static bool Apply(UWObject? obj, UWTextures? textures, ushort[]? textureInfos)
        {
            if (obj == null || textures == null)
                return false;

            int id = obj.ID;

            if (id <= LastPicturedObjectId)
                obj.Texture = Get(textures, UWTexture.TextureTypes.OBJECTS, id);

            // Pillar (352, 0x0160): otherwise falls back to the generic object icon. In the
            // original it shows a texture that differs per object instance
            // (confirmed by screenshot comparison). Originally implemented via Owner->wall texture
            // (as for the wall decoration 366/367) - according to uw-formats.txt
            // (vividos/UnderworldAdventures), however, it is "the lower byte of the flags field"
            // from tmobj.gr, not the wall texture. tmobj.gr images 0-3 really are
            // narrow pillar edge textures (confirmed by visual check), hence masked to 2 bits
            // (4 variants).
            if (id == 352)
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, obj.Flags & 3);
            }
            if (id == 353)
            {
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, (obj.Flags & 7) + 4);
            }
            if (id == 356)
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                if (obj.Flags < 2)
                {
                    obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, obj.Flags + 30);
                }
                // From flags 2 on the level's floor list, entry flags - 2 (the reference's bridge.cs:
                // texture_map[flags - 2 + 48]). So the plate over the Wine of Compassion (level 6, 27/50, flags 2) shows
                // the brown marble 12, as in the original, not the grey floor 27.
                if (obj.Flags > 1 && textureInfos != null)
                {
                    obj.Texture = Get(textures, UWTexture.TextureTypes.FLOOR,
                        textureInfos[obj.Flags - 2 + (IsUw2Table(textureInfos) ? Uw2BridgeFloorTableStart : BridgeFloorTableStart)]);
                }
            }
            if (id == 358)
            {
                int variant = obj.Flags & 7;
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, variant + 20);
            }
            // Gravestone (357, 0x0165): otherwise falls back to the generic object icon.
            // According to uw-formats.txt (vividos/UnderworldAdventures) the wall texture of the
            // gravestone is "flags" + 28 from tmobj.gr. But tmobj.gr has only 38 images, and of those
            // only 28 and 29 are actually gravestone reliefs by visual check (dump of all 38
            // images) (28 matches the original screenshot exactly) - so "flags" here
            // means only 1 bit (2 variants), not the full value range. Fits the
            // same mask pattern as the lever (353: Flags&7+4) or object 358
            // (Flags&7+20). The grave text display (grave.dat/quantity) is separate and not
            // implemented here.
            if (id == 357)
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, (obj.Flags & 1) + 28);
            }
            // Table (344, 0x0158) and chair (348, 0x015C): according to uw-formats.txt fixed
            // TMOBJ textures (not flags-dependent as with other special cases), otherwise
            // both fall back to the generic object icon. tmobj.gr has only 38 images in this
            // installation (index 0-37, confirmed by visual check) - the
            // documented chair index 38 would be outside the valid range
            // (ArgumentOutOfRangeException, same pattern as with the gravestone before), hence
            // defensively clamped here against the actual image count.
            if (id == 344)
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, 32);
            }
            if (id == 348)
            {
                List<UWTexture> tmobjTextures = textures.GetTexturesByType(UWTexture.TextureTypes.TMOBJ);
                int chairTextureIndex = (tmobjTextures != null && tmobjTextures.Count > 0)
                    ? System.Math.Min(DocumentedChairTexture, tmobjTextures.Count - 1)
                    : 0;

                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMOBJ, chairTextureIndex);
            }
            // Wall decorations 366/367 take their wall texture from the Owner via the level
            // texture table. 365 "force field" is the same wall panel: on level 9 with Owner 0 and thus
            // wall texture 64, "nothing" according to string block 10 - black, it hides the paths
            // in the original. The reference's tmap.cs also uses the Owner.
            if (id == 365 || id == 366 || id == 367)
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                if (textureInfos != null)
                    obj.Texture = Get(textures, UWTexture.TextureTypes.WALL, textureInfos[obj.Owner]);
            }
            if (id >= 368 && id <= 383)
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);
                obj.Texture = Get(textures, UWTexture.TextureTypes.TMFLAT, id & 0xF);
            }
            // Doors come in TWO groups of eight (string block 4): 320-325 are closed
            // doors, 326 a portcullis, 327 a secret door - and 328-333, 334, 335 the same
            // in open state. The condition covers both groups; otherwise the open doors would keep the
            // general OBJECTS.GR assignment, i.e. their inventory icon, and be drawn as placeholders.
            if (UWObjectIds.IsDoor(id))
            {
                obj.Icon = Get(textures, UWTexture.TextureTypes.OBJECTS, id);

                // Six door images per group, and the level table holds exactly six
                // entries (58 to 63, see UWLevel.TextureInfos). Both groups use
                // the same six; the portcullis and the secret door have none.
                if (textureInfos != null)
                {
                    int doors = IsUw2Table(textureInfos) ? Uw2DoorTextureTableStart : DoorTextureTableStart;

                    if (id < UWObjectIds.Portcullis)
                    {
                        obj.Texture = Get(textures, UWTexture.TextureTypes.DOORS,
                            textureInfos[id - UWObjectIds.FirstClosedDoor + doors]);
                    }
                    else if (id >= UWObjectIds.FirstOpenDoor && id < UWObjectIds.OpenPortcullis)
                    {
                        obj.Texture = Get(textures, UWTexture.TextureTypes.DOORS,
                            textureInfos[id - UWObjectIds.FirstOpenDoor + doors]);
                    }
                }

                // Portcullis (326 and 334): no texture from lev.ark/DOORS.GR - the
                // grid geometry is procedural (UWObjectSpawner.SpawnPortcullis), the
                // real original graphic could not be found in any accessible data source
                // (model table, DOORS.GR, TMOBJ.GR, TMFLAT.GR - all searched).
                //
                // Secret door (327 and 335): almost identical to the normal door, only with the tile's wall texture instead of
                // the door graphic - disguised as part of the wall. That happens in
                // UWObjectSpawner.SpawnDoor directly via the tile (tile.TextureWall),
                // analogous to the door frame (SpawnDoorFrames); the texture deliberately stays
                // unchanged here.
            }

            return obj.Texture != null;
        }

        /// <summary>The OBJECTS.GR picture alone, as the sites that built an object by hand
        /// looked it up - null for an id the file has no image for.</summary>
        public static UWTexture? Picture(UWTextures? textures, int objectId)
        {
            return textures != null ? Get(textures, UWTexture.TextureTypes.OBJECTS, objectId) : null;
        }

        /// <summary>
        /// THE PICTURE OF AN OPEN CONTAINER: the OBJECTS.GR image of its open variant
        /// (UWObjectIds.OpenPicture - sack to gold coffer with bit 0 set, urn, quiver and bowl
        /// themselves), null without a container or an image. The ONE home of this rule:
        /// the classic frame's picture above the open container
        /// (UWHudInventory), the modern bags' open bag (UWModernBags) and the modern original page
        /// (UWModernInventoryPage) all ask here.
        /// </summary>
        public static UWTexture? OpenContainerPicture(UWTextures? textures, UWObject? container)
        {
            return container != null ? Picture(textures, UWObjectIds.OpenPicture(container.ID)) : null;
        }

        /// <summary>UWTextures throws for an index its file does not have; an object without a
        /// picture is not an error here (the spawner skips it, the sites gave up on it).</summary>
        private static UWTexture? Get(UWTextures? textures, UWTexture.TextureTypes type, int index)
        {
            if (textures == null)
                return null;

            try
            {
                return textures.GetTextureByType(type, index);
            }
            catch
            {
                return null;
            }
        }
    }
}
