#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWLevel
    {
        public int LevelNumber;

        /// <summary>The map's tiles, row by row; none for a level that was not loaded.</summary>
        public UWTile[] TileData = Array.Empty<UWTile>();

        /// <summary>The tile at a position, or null outside the 64 x 64 map or before the map is loaded.</summary>
        public UWTile? GetTile(int tileX, int tileY)
        {
            if (TileData.Length == 0 || tileX < 0 || tileY < 0
                || tileX >= UWWorldScale.TilesPerAxis || tileY >= UWWorldScale.TilesPerAxis)
                return null;

            return TileData[(tileY * UWWorldScale.TilesPerAxis) + tileX];
        }

        private ushort[]? _textureInfos;

        private readonly UWTextures? _textures;

        private List<UWObject?> _masterlist = new List<UWObject?>();

        /// <summary>The level's objects by their number, null where a slot is empty; none for a level that was not loaded.</summary>
        public List<UWObject?> Masterlist => _masterlist;

        /// <summary>
        /// Texture table of the level. The 64 entries map the 6-bit indices from the
        /// tile data to global texture ids: 0-47 walls, 48-57 floors (index 57 is
        /// the ceiling), 58-63 extra entries. Needed to build one Texture2DArray per
        /// level with exactly these slices.
        /// </summary>
        public ushort[]? TextureInfos => _textureInfos;

        public UWLevel(int levelNumber)
        {
            LevelNumber = levelNumber;
        }

        /// <summary>The second game's TextureInfos: its 64 texture numbers, then its six door pictures
        /// (UW2 plan phase 2 step 3) - the length tells the two games' tables apart (UWObjectAppearance).</summary>
        public const int Uw2TextureInfoCount = UWTextureMapUw2.TextureCount + UWTextureMapUw2.DoorCount;

        /// <summary>The second game's texture map as stored (null for the first game's levels, and for a
        /// second-game level without a texture block, whose map is the default 0 to 63).</summary>
        public UWTextureMapUw2? TextureMapUw2 { get; private set; }

        /// <summary>Whether this level is the second game's (its tiles name the 64-entry texture map).</summary>
        public bool IsUw2 { get; private set; }

        /// <summary>The second game's timers inside the level block, up to the first 0 (empty for the
        /// first game).</summary>
        public List<int> Timers { get; private set; } = new List<int>();

        /// <summary>
        /// A LEVEL OF THE SECOND GAME, from its decoded LEV.ARK
        /// block (UWArk) and its texture block. The block's first 0x7C08 bytes are the first game's
        /// layout (tiles, objects, free and active lists, the magic word; Underworld Exhumed
        /// docs/FORMATS.md "The level block"), read by the same codecs; the animation overlays and the
        /// timers follow inside it (UWLevArkFile.Uw2OverlayOffset, Uw2TimerOffset). The texture map is
        /// 64 numbers in T64.TR for walls and floors alike (UWTextureMapUw2; TextureInfos holds them),
        /// the six door textures beside it; without a texture block the original's default, entry i
        /// naming texture i (init_txtlib, uw2 map/TEXTMAPS.C:38).
        /// </summary>
        public UWLevel(int levelNumber, byte[] block, byte[] textureMap, UWTextures textures, UWLevArkFile file)
            : this(levelNumber)
        {
            IsUw2 = true;
            _textures = textures;
            TextureMapUw2 = UWTextureMapUw2.Read(textureMap);
            ushort[] infos = new ushort[Uw2TextureInfoCount];

            for (int at = 0; at < UWTextureMapUw2.TextureCount; at++)
                infos[at] = (ushort)(TextureMapUw2 != null ? TextureMapUw2.Textures[at] : at);

            // The six door pictures (DOORS.GR) after the 64 textures, as the first game's table keeps its
            // six after its floors (UWObjectAppearance); without a texture block ActDoors[i] = i
            // (init_txtlib, uw2 map/TEXTMAPS.C:44).
            for (int at = 0; at < UWTextureMapUw2.DoorCount; at++)
                infos[UWTextureMapUw2.TextureCount + at] = (ushort)(TextureMapUw2 != null ? TextureMapUw2.Doors[at] : at);

            _textureInfos = infos;

            byte[] array = new byte[UWLevArkLayout.TileMapSize];
            Array.Copy(block, 0, array, 0L, UWLevArkLayout.TileMapSize);
            LoadTileMap(array, infos);
            array = new byte[UWLevArkLayout.ObjectListSize];
            Array.Copy(block, UWLevArkLayout.MobileBase, array, 0L, UWLevArkLayout.ObjectListSize);
            LoadObjectLists(array);
            _freeMobileSlots = UWLevArkCodec.ReadMobileFreeList(block, 0);
            _freeStaticSlots = UWLevArkCodec.ReadStaticFreeList(block, 0);
            _activeMobiles = UWLevArkCodec.ReadActiveMobiles(block, 0);

            TakeFlightsOutOfTiles();

            Animations = UWAnimationOverlay.Load(block, file.OverlayOffset, _masterlist);

            UWLevelBlock? levelBlock = UWLevelBlock.Read(block, file);

            if (levelBlock != null)
                Timers = levelBlock.Timers;
        }

        /// <summary>An automap block as stored (0x1000 bytes; the second game's in its own field order, see
        /// UWAutomapCode); a block of another length is left out, as the second game's GetAutoMapLevel refuses it.
        /// The first game's loader hands over the first 0x1000 bytes of a longer block (UWSaveCodec).</summary>
        public void LoadAutomap(byte[] block)
        {
            if (block.Length != 0x1000)
                return;

            AutomapTiles = (byte[])block.Clone();
        }

        /// <summary>The automap: one byte per tile, in the same order as the tile map.
        /// The lower nibble holds the tile type as in the map itself, the upper one a
        /// display kind (see MapDisplayClear and the constants after it).
        /// A type from FirstUndiscoveredType on means: not yet discovered.
        ///
        /// Stored in LEV.ARK from block 27 on (UWLevArkFile.Uw1AutomapFirstBlock), 0x1000 bytes per
        /// level. Null if the file does not have that many blocks or the block is missing
        /// (see EnsureAutomap).</summary>
        public byte[]? AutomapTiles { get; private set; }

        /// <summary>A label on the map. X and Y are SCREEN pixels in the 320x200 frame,
        /// not tiles - and Y counts from the BOTTOM (uw-formats.txt 4.8).
        /// "JEWELD SWORD" at 104/162 sits at the top centre of level 4 in the original.</summary>
        public struct MapNote
        {
            public string Text;

            public int X;

            public int Y;

            /// <summary>The 50-byte text field as the file held it, null for a note written here.
            /// The original copies its whole typing buffer into the field, so the bytes after the
            /// text's zero are whatever the buffer held before (for example "A", 0, then 01 F1 F1 01 F1 ...).
            /// They mean nothing, but a save round trip keeps them while the text is unchanged
            /// (UWSaveCodec.BuildMapNoteBlock).</summary>
            public byte[] TextField;
        }

        /// <summary>A Latin-1 letter, 0xC0 to 0xFF without the signs for times and division - the bytes a
        /// note or a save name typed in a language with letters beyond ASCII may hold (written as their
        /// Latin-1 byte, read back as the same character).</summary>
        public static bool IsLatin1Letter(int code)
        {
            return code >= 0xC0 && code <= 0xFF && code != 0xD7 && code != 0xF7;
        }

        /// <summary>Reads the labels of one block at an offset inside a file. 54 bytes per record: text up to
        /// 0x31, then X and Y as two-byte numbers. Unused records are filled with padding bytes - reading stops
        /// at the first record whose text does not start with a printable character. Static because there are
        /// notes for ninety-nine levels, but only nine UWLevel objects.</summary>
        public static System.Collections.Generic.List<MapNote> ParseMapNotes(byte[] rawLevelData, uint offset, int blockEnd)
        {
            System.Collections.Generic.List<MapNote> notes =
                new System.Collections.Generic.List<MapNote>();

            if (offset == 0)
                return notes;

            return ReadMapNoteRecords(rawLevelData, (int)offset, blockEnd);
        }

        /// <summary>The labels of a block on its own, as UWArk holds it - both games' (the records are the same,
        /// Underworld Exhumed docs/FORMATS.md "The automap and map notes").</summary>
        public static System.Collections.Generic.List<MapNote> ParseMapNoteBlock(byte[] block)
        {
            return ReadMapNoteRecords(block, 0, block.Length);
        }

        private static System.Collections.Generic.List<MapNote> ReadMapNoteRecords(byte[] rawLevelData, int offset, int blockEnd)
        {
            System.Collections.Generic.List<MapNote> notes =
                new System.Collections.Generic.List<MapNote>();

            const int RecordSize = 54;

            // Only read up to the end of THIS block. The note blocks lie directly one after
            // another and are often just one record long - without the limit the reader
            // would wander from level 1 into the blocks of levels 10, 46 and 99.
            int maxNotes = (blockEnd - offset) / RecordSize;

            for (int note = 0; note < maxNotes; note++)
            {
                int at = offset + (note * RecordSize);

                if (at + RecordSize > rawLevelData.Length || at + RecordSize > blockEnd)
                    return notes;

                byte first = rawLevelData[at];

                // A note starts with printable ASCII - or a Latin-1 letter (a
                // German note typed in ours starting with an umlaut keeps its byte, 0xC4 for A-umlaut).
                if ((first < 32 || first > 126) && !IsLatin1Letter(first))
                    return notes;

                System.Text.StringBuilder text = new System.Text.StringBuilder();

                // The text field is 50 bytes long: 54 per record, minus two each for X and Y.
                for (int charIndex = 0; charIndex < 50; charIndex++)
                {
                    byte charByte = rawLevelData[at + charIndex];

                    if (charByte == 0)
                        break;

                    text.Append((char)charByte);
                }

                byte[] field = new byte[50];
                System.Array.Copy(rawLevelData, at, field, 0, field.Length);

                notes.Add(new MapNote
                {
                    Text = text.ToString(),
                    X = rawLevelData[at + 0x32] | (rawLevelData[at + 0x33] << 8),
                    Y = rawLevelData[at + 0x34] | (rawLevelData[at + 0x35] << 8),
                    TextField = field
                });
            }

            return notes;
        }

                /// <summary>The level's animation list (LEV.ARK block 8 + level), see UWAnimationOverlay;
        /// empty and unloaded without the block.</summary>
        public UWAnimationOverlay Animations { get; private set; } = new UWAnimationOverlay();

        /// <summary>The first game's animation list from its own block (the second game's lies inside the level
        /// block and is read with it).</summary>
        public void LoadAnimations(byte[] block)
        {
            Animations = UWAnimationOverlay.LoadBlock(block, _masterlist);
        }

        /// <summary>
        /// An empty automap for a level that has none yet. DATA\LEV.ARK has no automap block
        /// for any level; the original creates it as soon as the level is entered
        /// (block 27 with 4096 bytes in a fresh save). Without this,
        /// walking would record nothing for a new character, and no block would be saved.
        /// </summary>
        public void EnsureAutomap()
        {
            if (AutomapTiles == null)
                AutomapTiles = new byte[0x1000];
        }

        /// <summary>
        /// How a discovered tile looks on the map - the upper nibble of the
        /// automap byte. Values for UW1; Underworld 2 swaps water and door.
        /// </summary>
        public const int MapDisplayClear = 0;

        public const int MapDisplayWater = 1;

        public const int MapDisplayLava = 2;

        public const int MapDisplayDoor = 4;

        public const int MapDisplayBridge = 9;

        public const int MapDisplayStair = 12;

        /// <summary>The terrain part of a display value (water 1, lava 2) and the marker part
        /// (door 4, bridge 8, stair 12) - bits 4-5 and 6-7 of the automap byte.</summary>
        public const int MapDisplayTerrainMask = 0x3;

        public const int MapDisplayMarkerMask = 0xC;

        /// <summary>The marker of a bridge, without the water under it (MapDisplayBridge has both).</summary>
        public const int MapDisplayBridgeMarker = 8;

        /// <summary>From this tile type on, the tile counts as undiscovered. Below it is the
        /// real type, from it on the undiscovered marker (see s_undiscoveredMarkers).</summary>
        public const int FirstUndiscoveredType = 0xA;

        /// <summary>Undiscovered marker per tile type (UW.EXE AutomapUndiscoveredTileTypes,
        /// dseg 5F7).</summary>
        private static readonly byte[] s_undiscoveredMarkers =
        {
            0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F, 0x0B, 0x0B, 0x0B, 0x0B, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F
        };

        /// <summary>
        /// The renderer has passed over this tile: an automap byte that is still 0 gets the
        /// undiscovered marker of its tile type (UW.EXE seg017_1FDD_DBC). Returns true exactly
        /// in that case - it is what UW.EXE counts for exploration experience. Tiles that
        /// already carry any value stay untouched.
        /// </summary>
        public bool MarkTileSeen(int tileX, int tileY)
        {
            if (AutomapTiles == null || TileData.Length == 0 || !new UWTilePos(tileX, tileY).IsOnMap)
                return false;

            int at = new UWTilePos(tileX, tileY).Index;

            if (AutomapTiles[at] != 0 || TileData[at] == null)
                return false;

            AutomapTiles[at] = s_undiscoveredMarkers[(int)TileData[at].TileType & 0xF];

            return true;
        }

        /// <summary>
        /// Records that the player has entered this tile.
        ///
        /// The automap byte holds the tile type in the lower part and the display in the upper.
        /// Undiscovered means: the type is stored raised by ten - solid as 0xA, open as 0xB, the
        /// four diagonals as 0xC to 0xF. Revealing therefore simply means writing the real
        /// type.
        ///
        /// WHO CALLS THIS: the tile one stands on
        /// (UWSessionTerrain, the automap step), AND every cell the original's sweep draws bright
        /// enough (UWExplorationRules.EvaluateSweep), so the map grows as far as the light lets one
        /// see. The eight neighbours of the own tile are not discovered: the
        /// original does not discover them in the dark.
        ///
        /// An automap byte carries the TILE TYPE, not a record of where the player had
        /// been: the column matches the level's tile types one for one - the 07 next to an 01 is a slope
        /// next to an open tile, not a revealed tile next to an unrevealed one. In the original saves every open tile
        /// of levels 1 to 8 carries its type and level 9, the Void, is all zero.
        ///
        /// Walls stay undiscovered: in the same save only seven of
        /// four thousand tiles carry a solid DIScovered type. The map draws their outlines
        /// from the open neighbour tile anyway.
        ///
        /// A DISCOVERED TILE IS WRITTEN AGAIN, as seg017_1FDD_DBC does every time it draws a cell
        /// bright enough: the tile type, the terrain of its floor texture (bits 4-5, water 1, lava
        /// 2) and the marker of what is drawn on it (bits 6-7, set by the object renderer through
        /// dseg_54F: 1 door, 2 bridge, 3 stair). So a change terrain trap shows on the map once the
        /// tile is seen again. displayType carries
        /// both parts the way the byte's upper nibble holds them (MapDisplay...). ONE DEVIATION:
        /// where our host recognises no marker, an existing door or bridge is kept - our detection
        /// of those may not cover every object the original's renderer marks, and a re-seen tile
        /// must not lose it. A stair is not kept: it is found by the original's
        /// own rule (UWTileQueries.HasStairMarker), so seeing the tile again clears a stair
        /// written onto a tile without one.
        /// </summary>
        /// <returns>True if the byte has changed.</returns>
        public bool MarkTileVisited(int tileX, int tileY, int displayType)
        {
            if (AutomapTiles == null || TileData.Length == 0)
                return false;

            if (!new UWTilePos(tileX, tileY).IsOnMap)
                return false;

            int at = new UWTilePos(tileX, tileY).Index;

            UWTile tile = TileData[at];

            if (tile == null)
                return false;

            // AN EMPTY BYTE COUNTS AS UNDISCOVERED. Read literally, zero would mean
            // "solid, display empty" - i.e. discovered, and therefore untouchable. But that
            // cannot be a discovered tile: only what you stand on gets discovered, and nobody
            // stands on solid rock. Such a tile is not drawn anyway
            // (UWAutomapPainter paints types 1 to 9 only), so it looks undiscovered.
            //
            // Some saves have half a level's map zero (level 8 of one: bytes 0 to 1632,
            // everything south of row 25, are zero, from there on is a normal map with proper
            // undiscovered markers), where the original wrote a level with not a single zero byte;
            // on level 1 there are seven in each save. Walking through such a gap must reveal tiles.
            byte old = AutomapTiles[at];
            bool discovered = old != 0 && (old & 0xF) < FirstUndiscoveredType;
            int display = displayType & 0xF;

            UWGame game = IsUw2 ? UWGame.Uw2 : UWGame.Uw1;
            int oldMarker = UWAutomapCode.Kind(old, game) << 2;

            if (discovered && (display & MapDisplayMarkerMask) == 0 && oldMarker != MapDisplayStair)
                display |= oldMarker;

            // The display value carries the first game's order (terrain in its low two bits, the marker
            // in the high two, MapDisplay...); the second game's byte holds them the other way round, and
            // its terrain is the floor's class with ice as 3 (UW2 plan phase 2 step 4).
            byte newCode = UWAutomapCode.Compose((int)tile.TileType, (display & MapDisplayMarkerMask) >> 2,
                display & MapDisplayTerrainMask, game);

            if (AutomapTiles[at] == newCode)
                return false;

            AutomapTiles[at] = newCode;

            return true;
        }

        /// <summary>
        /// A LEVEL OF THE FIRST GAME from its LEV.ARK block and its texture block as the archive holds them (UWArk).
        /// A texture block shorter than its 122 bytes is read as far as it goes.
        /// </summary>
        public UWLevel(int levelNumber, byte[] block, byte[] textureMap, UWTextures textures)
            : this(levelNumber)
        {
            _textures = textures;
            // The first game's texture map (the second's is UWTextureMapUw2).
            byte[] array = new byte[UWLevArkFile.Uw1TextureMapSize];

            Array.Copy(textureMap, 0, array, 0L, Math.Min(textureMap.Length, array.Length));

            ushort[] infos = LoadTextureInfo(array);

            _textureInfos = infos;
            array = new byte[UWLevArkLayout.TileMapSize];
            Array.Copy(block, 0, array, 0L, UWLevArkLayout.TileMapSize);
            LoadTileMap(array, infos);
            // Copies the two object lists only; the 144 bytes after them belong to the mobile free list.
            array = new byte[UWLevArkLayout.ObjectListSize];
            Array.Copy(block, UWLevArkLayout.MobileBase, array, 0L, UWLevArkLayout.ObjectListSize);
            LoadObjectLists(array);
            // The lists at the block's end, through UWLevArkCodec (the layout in UWLevArkLayout).
            _freeMobileSlots = UWLevArkCodec.ReadMobileFreeList(block, 0);
            _freeStaticSlots = UWLevArkCodec.ReadStaticFreeList(block, 0);
            _activeMobiles = UWLevArkCodec.ReadActiveMobiles(block, 0);

            TakeFlightsOutOfTiles();

            // A rune of warding an older save laid without its flags.
            UWTrapRules.RepairOldWardRunes(this);
        }

        /// <summary>
        /// THE LIST OF THE ALLOCATED MOBILE OBJECTS, in the original's order: GetFreeObject
        /// appends a new mobile (seg027_2861_A70), freeing puts the last entry into its place
        /// (seg027_2861_A83), and the level file keeps the list at 0x7AFC. Routines that look
        /// for a creature by its whoami walk it in this order and stop at the first match
        /// (see RunFunctionOnWhoAmIList_seg038_3307_D4E) - for example Tyball's death takes
        /// the 209 guard #222 before #223 and #200, exactly the order of this list. Read by
        /// UWLevArkCodec.ReadActiveMobiles in the constructor.
        /// </summary>
        private List<int>? _activeMobiles;

        /// <summary>
        /// THE THINGS IN FLIGHT ON THIS LEVEL: arrows, bolts, spell missiles, thrown
        /// and knocked-loose things that are moving - the original's mobile non-creatures on the
        /// active list (see UWMobileRecordCodec), which move_mobile steps like any flight. They are
        /// in no tile list here: a flight is not a lying object, the motion host asks its flights
        /// itself (UWMobileWorld). The level keeps them while the player is elsewhere, the motion
        /// host steps them while he is here (it adds and removes its flights), and UWLevelWriter
        /// writes them back as mobile records in their tiles' lists. In the active list's order.
        /// </summary>
        public List<UWMobileRecord> InFlight { get; } = new List<UWMobileRecord>();

        /// <summary>The flights of the level data out of their tiles' lists into InFlight, each with
        /// its place in its list as read (all places first, then the removals, so two flights of one
        /// tile come back where they were).</summary>
        private void TakeFlightsOutOfTiles()
        {
            if (_activeMobiles == null || TileData.Length == 0)
                return;

            List<UWMobileRecord> found = new List<UWMobileRecord>();

            foreach (int index in _activeMobiles)
            {
                UWObject? mobile = index > 0 && index < _masterlist.Count ? _masterlist[index] : null;
                UWTile? tile = mobile != null ? GetTile(mobile.TileX, mobile.TileY) : null;
                int at = mobile != null && tile != null ? tile.ObjectsInTile.IndexOf(mobile) : -1;

                if (mobile == null || !UWMobileRecordCodec.IsInFlight(mobile, true, at >= 0))
                    continue;

                UWMobileRecord record = UWMobileRecordCodec.Read(mobile, ((UWNpc)mobile).RawNpcBytes,
                    mobile.TileX, mobile.TileY);

                record.ChainPosition = at;
                record.Slot = index;
                found.Add(record);
            }

            foreach (UWMobileRecord record in found)
            {
                if (record.Object != null)
                    GetTile(record.TileX, record.TileY)?.ObjectsInTile.Remove(record.Object);

                InFlight.Add(record);
            }
        }

        /// <summary>The place of a mobile slot in the list of the allocated mobiles, or
        /// int.MaxValue when it is not in it.</summary>
        public int GetActiveMobileOrder(int mobileIndex)
        {
            int at = _activeMobiles != null ? _activeMobiles.IndexOf(mobileIndex) : -1;

            return at < 0 ? int.MaxValue : at;
        }

        /// <summary>The mobile free list in storage order, the top of the stack last
        /// (UWLevArkCodec.ReadMobileFreeList; the layout in UWLevArkLayout).</summary>
        private List<int>? _freeMobileSlots;

        /// <summary>
        /// A creature leaves the level for good (death, a delete trap, culling): its slot goes
        /// back onto the top of the free list, as AddToFreeObjectsList_seg027_4DD does, so the
        /// next creature made at runtime takes it. The Masterlist keeps the old object until
        /// the slot is handed out again; UWLevelWriter frees it on saving either way.
        /// </summary>
        public void ReleaseMobileSlot(UWObject mobile)
        {
            if (_freeMobileSlots == null)
                return;

            ReleaseMobileSlotAt(_masterlist.IndexOf(mobile));
        }

        /// <summary>The same for a slot known by its number - a thing in flight keeps the slot it
        /// holds in its record (UWMobileRecord.Slot).</summary>
        public void ReleaseMobileSlotAt(int index)
        {
            if (_freeMobileSlots == null)
                return;

            if (index < UWLevArkLayout.FirstFreeMobileSlot || !UWLevArkLayout.IsMobileSlot(index)
                || _freeMobileSlots.Contains(index))
                return;

            _freeMobileSlots.Add(index);

            // Out of the allocated list: the last entry takes its place (free_critter, seg027_2861_A83).
            if (_activeMobiles != null)
                UWLevArkCodec.RemoveActiveMobile(_activeMobiles, index);
        }

        /// <summary>The static free list, slots 256 to 1023, in storage order
        /// (UWLevArkCodec.ReadStaticFreeList).</summary>
        private List<int>? _freeStaticSlots;

        /// <summary>
        /// GetFreeObject for a static object (see UWObjectLimitRules): the top of the level's
        /// static free list, or 0 when it is empty (the original culls then). The carried objects
        /// take their numbers from here (UWCarriedSlots), the running effects, and
        /// every thing that joins the level (UWWorldEdit, slots at creation).
        /// </summary>
        public int TakeStaticSlot()
        {
            if (_freeStaticSlots == null || _freeStaticSlots.Count == 0)
                return 0;

            int index = _freeStaticSlots[_freeStaticSlots.Count - 1];

            _freeStaticSlots.RemoveAt(_freeStaticSlots.Count - 1);

            return index;
        }

        /// <summary>The three lists as they stand, the top of each free list last - read only, for
        /// the self-check (UWWorldEdit's group).</summary>
        public IReadOnlyList<int>? FreeMobileSlots => _freeMobileSlots;

        public IReadOnlyList<int>? FreeStaticSlots => _freeStaticSlots;

        public IReadOnlyList<int>? ActiveMobiles => _activeMobiles;

        /// <summary>Whether a static slot is on the free list (for the self-check).</summary>
        public bool IsStaticSlotFree(int index)
        {
            return _freeStaticSlots != null && _freeStaticSlots.Contains(index);
        }

        /// <summary>AddToFreeObjectsList_seg027_4DD for a static slot: back onto the top.</summary>
        public void ReturnStaticSlot(int index)
        {
            if (_freeStaticSlots == null || !UWLevArkLayout.IsStaticSlot(index)
                || _freeStaticSlots.Contains(index))
                return;

            _freeStaticSlots.Add(index);
        }

        /// <summary>A static slot off the free list wherever it stands in it, because an object holds it: a number a
        /// thing kept while it was away (UWWorldEdit, slots at creation), one the writer had to hand out. False when
        /// it was not on the list.</summary>
        public bool ClaimStaticSlot(int index)
        {
            return _freeStaticSlots != null && _freeStaticSlots.Remove(index);
        }

        /// <summary>
        /// THE STATIC SLOTS WHOSE THINGS LEFT THE TILES' LISTS, in the order they left. The original pushes a slot back
        /// the moment its object is destroyed (Obj_Free, UnderworldExhumed obj/OBJECTS.C) and leaves it alone when the
        /// object is picked up. Ours cannot tell the two apart where a thing leaves (UWWorldEdit.Remove), so the slot
        /// waits here until the next one is needed or the level is left or saved: then whatever nothing holds any more goes
        /// back in this order (UWWorldEdit.SettleLeftSlots, UWLevelWriter).
        /// </summary>
        private readonly List<int> _leftStaticSlots = new List<int>();

        public IReadOnlyList<int> LeftStaticSlots => _leftStaticSlots;

        public void NoteStaticSlotLeft(int index)
        {
            if (_freeStaticSlots != null && UWLevArkLayout.IsStaticSlot(index))
                _leftStaticSlots.Add(index);
        }

        public void ClearLeftStaticSlots()
        {
            _leftStaticSlots.Clear();
        }

        /// <summary>
        /// THE OBJECT STORE EMPTIED, as Map_ObjFix (OBJECTS.C) leaves it - what the Armageddon
        /// spell's clearobj (UWEDIT.C) runs, and do_level_hacks (GAMEWRAP.C) on every arrival
        /// afterwards: the free stacks refilled with every index from 2 to 0x3FF in ascending
        /// order (mobile 2 to 0xFF, static 0x100 to 0x3FF, so the next one handed out is the
        /// highest), the active mobile list and the animation list emptied (animcount 0). The
        /// tile lists are the caller's (UWWorldEdit.WipeAll); the Masterlist keeps the old records
        /// until their numbers are handed out again, and UWLevelWriter frees what no tile reaches.
        /// A list this level never read stays unread.
        /// </summary>
        public void ResetObjectStore()
        {
            if (_freeMobileSlots != null)
            {
                _freeMobileSlots.Clear();

                for (int index = UWLevArkLayout.FirstFreeMobileSlot; UWLevArkLayout.IsMobileSlot(index); index++)
                    _freeMobileSlots.Add(index);
            }

            if (_freeStaticSlots != null)
            {
                _freeStaticSlots.Clear();

                for (int index = UWLevArkLayout.MobileCount; index < UWLevArkLayout.ObjectCount; index++)
                    _freeStaticSlots.Add(index);
            }

            _leftStaticSlots.Clear();

            if (_activeMobiles != null)
                _activeMobiles.Clear();

            // The things in flight were on the active list.
            InFlight.Clear();

            Animations.Entries.Clear();
        }

        /// <summary>
        /// THE INDEX A CREATURE ANSWERS TO: the object's place in the
        /// mobile part of the list, from the first slot a creature can have (the player's is before it) - what
        /// UWCreatureActor.Index is made from and UWLevelActors.AtIndex finds. 0 when the object has no such place.
        /// </summary>
        public int CreatureIndexOf(UWObject creature)
        {
            int index = creature != null ? _masterlist.IndexOf(creature) : -1;

            return index >= UWLevArkLayout.FirstFreeMobileSlot && UWLevArkLayout.IsMobileSlot(index) ? index : 0;
        }

        /// <summary>
        /// THE INDEX AN OBJECT OF THE LEVEL ANSWERS TO: its place in
        /// the level's list - a creature's among the mobile slots, a thing's among the static ones, from the first slot
        /// an object can have (0 is nothing, 1 the player's). 0 when it has none: nothing, a thing that is in no list
        /// (in flight, an effect), a carried thing that never lay in this level. What the pictures and the bodies are
        /// kept under (UWSlotMap) and the number the scene finds its picture by.
        /// </summary>
        public int ObjectIndexOf(UWObject obj)
        {
            if (obj == null)
                return 0;

            for (int index = UWLevArkLayout.FirstFreeMobileSlot; index < _masterlist.Count; index++)
            {
                if (ReferenceEquals(_masterlist[index], obj))
                    return index;
            }

            return 0;
        }

        /// <summary>The object in a slot of the level's list; null for slot 0, beyond the list and where the list
        /// holds none.</summary>
        public UWObject? ObjectAt(int index)
        {
            return index > 0 && index < _masterlist.Count ? _masterlist[index] : null;
        }

        /// <summary>
        /// AN OBJECT STORE FOR A LEVEL MADE WITHOUT A FILE: the 1024
        /// records blank and every slot free, in the order Map_ObjFix leaves the free lists (ResetObjectStore), nothing
        /// active. So a creature put into such a level takes a slot and has an index to answer to - the self-check's
        /// made-up levels need it since IUWWorld's creature members go by the index. A level that has its store keeps
        /// it: false.
        /// </summary>
        public bool MakeObjectStore()
        {
            if (_masterlist.Count > 0)
                return false;

            _masterlist = new List<UWObject?>(UWLevArkLayout.ObjectCount);

            for (int index = 0; index < UWLevArkLayout.ObjectCount; index++)
                _masterlist.Add(UWLevArkLayout.IsMobileSlot(index) ? new UWNpc(0) : new UWObject(0));

            _freeMobileSlots = new List<int>();
            _freeStaticSlots = new List<int>();
            _activeMobiles = new List<int>();

            for (int index = UWLevArkLayout.FirstFreeMobileSlot; UWLevArkLayout.IsMobileSlot(index); index++)
                _freeMobileSlots.Add(index);

            for (int index = UWLevArkLayout.MobileCount; index < UWLevArkLayout.ObjectCount; index++)
                _freeStaticSlots.Add(index);

            return true;
        }

        public bool TryPlaceInFreeMobileSlot(UWObject mobile, out int index)
        {
            index = 0;

            if (mobile == null || _freeMobileSlots == null)
                return false;

            while (_freeMobileSlots.Count > 0)
            {
                int slot = _freeMobileSlots[_freeMobileSlots.Count - 1];

                _freeMobileSlots.RemoveAt(_freeMobileSlots.Count - 1);

                if (slot < UWLevArkLayout.FirstFreeMobileSlot || !UWLevArkLayout.IsMobileSlot(slot)
                    || slot >= _masterlist.Count)
                    continue;

                _masterlist[slot] = mobile;
                index = slot;

                // Appended to the allocated list (active_critter, seg027_2861_A70).
                if (_activeMobiles != null)
                    UWLevArkCodec.AddActiveMobile(_activeMobiles, slot);

                return true;
            }

            return false;
        }

        private static ushort[] LoadTextureInfo(byte[] rawTextureInfoData)
        {
            ushort[] infos = new ushort[64];
            for (int i = 0; i < 96; i += 2)
                infos[i / 2] = UWBinary.ReadU16(rawTextureInfoData, i);
            for (int i = 96; i < 116; i += 2)
                infos[48 + (i - 96) / 2] = UWBinary.ReadU16(rawTextureInfoData, i);
            Array.Copy(rawTextureInfoData, 116, infos, 58, 6);

            return infos;
        }

        private void LoadTileMap(byte[] tileMapData, ushort[] textureInfos)
        {
            TileData = new UWTile[UWLevArkLayout.TileCount];
            for (int i = 0; i < UWLevArkLayout.TileCount; i++)
                TileData[i] = new UWTile(i, UWBinary.Read32(tileMapData, i * UWLevArkLayout.TileRecordSize), textureInfos, IsUw2);
        }

        private void LoadObjectLists(byte[] objectListData)
        {
            LoadObjectList(objectListData);
        }

        public uint[] GetDebugTileData()
        {
            uint[] array = new uint[4096];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = (uint)TileData[i].TileType;
            }
            return array;
        }

        /// <summary>Attaches the pictures of its id anew to an object of the level whose id changed in place
        /// (UWObjectAppearance.Apply with the level's tables, as the load did). Without one the spawner leaves an object
        /// out: a moving door 0x1CF has none, and the portcullis it becomes would stay undrawn. Returns whether it
        /// has a picture now.</summary>
        public bool ApplyAppearance(UWObject obj)
        {
            return UWObjectAppearance.Apply(obj, _textures, _textureInfos);
        }

        /// <summary>
        /// THE MOVING DOORS A LEVEL COMES WITH: the original's data can hold a door in the middle of its motion - the moving
        /// door 0x1CF with an entry in the level's animation list. The second game ships one, level 41 (the Academy's first)
        /// object 1020 at 18/31: closing, frame 0, 0 frames left. The original's update_animobj ends such an entry at its
        /// first step after the level loaded (EFFECT.C toast_animobj, both games): the moving door becomes the door it heads
        /// for, so the player finds a closed portcullis there. Every listed moving door ends here when a level is entered
        /// (UWLevelBuild), with the frames it had left played at once - only a save made while a door
        /// moved has any. Left out: the end's sound and its doorway test (a closing door turns round when something stands
        /// in the doorway; nothing but a creature could stand there at the load). The door takes the pictures of its new id
        /// (ApplyAppearance): the load gives the moving door none, and the spawner leaves out an object without one.
        /// Returns how many it ended.
        /// </summary>
        public int FinishMovingDoors()
        {
            int ended = 0;

            foreach (UWAnimationOverlay.Entry entry in Animations.Entries.ToArray())
            {
                UWObject? door = entry.Object;

                if (door == null || door.ID != UWDoorRecord.MovingDoorId)
                    continue;

                new UWDoorRecord(door).FinishMoving(entry.Length);
                ApplyAppearance(door);
                Animations.Remove(door);
                ended++;
            }

            return ended;
        }

        private void LoadObjectList(byte[] objectListData)
        {
            _masterlist = new List<UWObject?>();
            int num = 0;
            for (int i = 0; i < UWLevArkLayout.ObjectCount; i++)
            {
                bool mobile = UWLevArkLayout.IsMobileSlot(i);
                ushort itemId = (ushort)UWObjectRecordCodec.ReadId(objectListData, num);
                UWObject obj = mobile ? new UWNpc(itemId) : new UWObject(itemId);
                UWObjectRecordCodec.Read(objectListData, num, obj);
                num += UWObjectRecordCodec.RecordSize;
                // The pictures: the OBJECTS.GR image and, for the kinds drawn from another file, that
                // file's - the per-id rules are UWObjectAppearance's so that an object
                // made during play wears the same.
                UWObjectAppearance.Apply(obj, _textures, _textureInfos);
                if (mobile)
                {
                    UWNpcRecordCodec.Read(objectListData, num, (UWNpc)obj);
                    num += UWNpcRecordCodec.ByteCount;
                }
                _masterlist.Add(obj);
            }
            for (int j = 0; j < UWWorldScale.TilesPerAxis; j++)
            {
                for (int k = 0; k < UWWorldScale.TilesPerAxis; k++)
                {
                    if (TileData[(j * UWWorldScale.TilesPerAxis) + k].FirstObjectIndex != 0)
                    {
                        TileData[(j * UWWorldScale.TilesPerAxis) + k].LoadObjects(_masterlist, _textures);
                    }
                }
            }

            ResolveContents();
        }

        /// <summary>
        /// What every thing of the level holds, resolved from the links (UWObject.ResolveContents): everything on the
        /// squares, everything in it, and whatever a trap's or trigger's link leads to, which may lie on no square (the
        /// template of a create object trap) - those links themselves stay (UWObject.LinksToTarget). The free slots keep
        /// their old bytes, and a link among them names nothing, so only what can be reached is resolved.
        /// </summary>
        private void ResolveContents()
        {
            HashSet<UWObject> seen = new HashSet<UWObject>();
            Stack<UWObject> open = new Stack<UWObject>();

            foreach (UWTile tile in TileData)
            {
                if (tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                    open.Push(obj);
            }

            while (open.Count > 0)
            {
                UWObject obj = open.Pop();

                if (obj == null || !seen.Add(obj))
                    continue;

                IEnumerable<UWObject> held;

                if (obj.LinksToTarget)
                    held = UWObjectChain.Walk(obj, _masterlist, _masterlist.Count);
                else
                {
                    obj.ResolveContents(_masterlist);
                    held = obj.Contents;
                }

                foreach (UWObject item in held)
                    open.Push(item);
            }
        }
    }
}
