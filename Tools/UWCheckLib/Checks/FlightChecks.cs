using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THINGS IN FLIGHT IN THE LEVEL DATA: a mobile non-creature on the active list and
    /// in a tile's list is a flight (move_mobile steps it, UnderworldExhumed critter/AI.C:1539-1567),
    /// read into the motion's record (UWMobileRecordCodec), taken out of its tile's list into
    /// UWLevel.InFlight and written back by UWLevelWriter as the original keeps it. Pinned with the
    /// bytes of an arrow shot during Freeze Time in the original (level 1, slot 246): the
    /// codec's fields and its round trip, a level block with that arrow poked into it (read as a
    /// flight, written back byte for byte, moved to the next tile at the head of its list), a flight
    /// begun in ours (a mobile slot, the active list, read back as a flight), the missile's base at
    /// the hit by its owner byte (missile_newhit), and the game's own nine levels hold no flight.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>An arrow shot during Freeze Time in the original, slot 246 of level 1: bytes 8..26.</summary>
        private static readonly byte[] s_usersArrow =
        {
            0x1f, 0xf7, 0x01, 0x6f, 0x2b, 0xaf, 0x3a, 0x98, 0x03, 0x00, 0x01, 0x96, 0x81, 0x2c, 0xa0, 0xaf, 0x57, 0x80, 0x00
        };

        private const int ArrowId = 0x12;

        private static UWObject UsersArrowObject()
        {
            return new UWObject(ArrowId) { XPos = 3, YPos = 5, ZPos = 115, Heading = 7, HasQuantity = true, Quantity = 1 };
        }

        private void CheckFlights(CheckContext context)
        {
            Check.Group("Things in flight in the level data (UWMobileRecordCodec, UWLevel.InFlight, UWLevelWriter)");

            CheckFlightCodec();
            CheckFlightHitBase(context.Data);

            DataImport data = context.Data;
            int levels = 0;
            int flights = 0;

            for (int at = 0; data != null && data.Session.World.Levels != null && at < data.Session.World.Levels.Count; at++)
            {
                levels++;
                flights += data.Session.World.Levels[at].InFlight.Count;
            }

            Check.Int("data: the game's nine levels hold no thing in flight", levels == 9 ? flights : -1, 0);

            CheckFlightInBlock(context);
        }

        private static void CheckFlightCodec()
        {
            UWMobileRecord record = UWMobileRecordCodec.Read(UsersArrowObject(), s_usersArrow, 43, 58);

            Check.Str("codec: the user's arrow - heading, speed, gravity, vertical speed, period, phase",
                string.Join(" ", record.HeadingByte, record.SpeedByte, record.GravityBit, record.VzField, record.Period,
                    record.Phase), "247 22 True 16 1 1");
            Check.Str("codec: ... fine x, y, z (tile 43/58, z 115 at eye height)",
                string.Join(" ", record.FineX >> 8, record.FineY >> 8, record.FineZ >> 3), "43 58 115");
            Check.Str("codec: ... owner (the player's 1), hp, octant, eighths, static heading, collided",
                string.Join(" ", record.Owner, record.Hp, record.Octant, record.XPos, record.YPos, record.StaticHeading,
                    record.CollidedWithMobile), "1 31 7 3 5 0 False");
            Check.Str("codec: written back over its own bytes, byte for byte",
                BitConverter.ToString(UWMobileRecordCodec.Write(record, s_usersArrow)), BitConverter.ToString(s_usersArrow));

            // A flight begun in ours: no bytes of its own, the motion's fields alone.
            UWMobileRecord ours = new UWMobileRecord
            {
                Object = UsersArrowObject(), TileX = 10, TileY = 20, HeadingByte = 0x45, SpeedByte = 0x14, GravityBit = true,
                VzField = 18, Period = 1, Phase = 9, ContactIndex = 0, FineX = (10 << 8) + 0x4F, FineY = (20 << 8) + 0x2F,
                FineZ = 300, Owner = 1, Hp = 40, FineHeadingBits = 5, StaticHeading = 2, CollidedWithMobile = true
            };
            UWMobileRecord back = UWMobileRecordCodec.Read(ours.Object, UWMobileRecordCodec.Write(ours, null), 10, 20);

            Check.Str("codec: a flight of ours written and read back",
                string.Join(" ", back.HeadingByte, back.SpeedByte, back.GravityBit, back.VzField, back.Period, back.Phase,
                    back.FineX, back.FineY, back.FineZ, back.Owner, back.Hp, back.FineHeadingBits, back.StaticHeading,
                    back.CollidedWithMobile),
                string.Join(" ", 0x45, 0x14, true, 18, 1, 9, (10 << 8) + 0x4F, (20 << 8) + 0x2F, 300, 1, 40, 5, 2, true));

            ExpectBool("in flight: a non-creature on the active list in a tile's list",
                UWMobileRecordCodec.IsInFlight(new UWNpc(ArrowId), true, true), true);
            ExpectBool("in flight: not off the active list (an item in a mobile slot lies still)",
                UWMobileRecordCodec.IsInFlight(new UWNpc(ArrowId), false, true), false);
            ExpectBool("in flight: not when in no tile's list (a free slot)",
                UWMobileRecordCodec.IsInFlight(new UWNpc(ArrowId), true, false), false);
            ExpectBool("in flight: never a creature", UWMobileRecordCodec.IsInFlight(new UWNpc(0x40), true, true), false);
        }

        /// <summary>missile_newhit (UnderworldExhumed motion/OBJPHYS.C:102-132): the table's damage,
        /// the player's own ammunition scaled by the Missile skill and its check; no damage for what
        /// is no missile object.</summary>
        private void CheckFlightHitBase(DataImport data)
        {
            if (data == null || data.GameData.ObjectProperties == null)
            {
                Check.Fail("hit base: object properties", "not loaded");

                return;
            }

            int table = data.GameData.ObjectProperties.GetRangedDamage(ArrowId);

            ExpectInt("hit base: a creature's arrow (owner 6) does the table's damage",
                Session.PlayerAttack.GetMissileHitBaseDamage(ArrowId, 6, 30), table);
            ExpectInt("hit base: a trap's arrow (owner 0) the same",
                Session.PlayerAttack.GetMissileHitBaseDamage(ArrowId, 0, 30), table);
            ExpectInt("hit base: a thrown sword is no missile",
                Session.PlayerAttack.GetMissileHitBaseDamage(0x04, 1, 30), UWAttackResolution.NoMissileDamage);

            Session.Random.Reseed(7);

            int scaled = Session.PlayerAttack.GetThrownMissileBaseDamage(ArrowId, 30);

            Session.Random.Reseed(7);

            ExpectInt("hit base: the player's own arrow (owner 1) scaled by his Missile skill and its check",
                Session.PlayerAttack.GetMissileHitBaseDamage(ArrowId, 1, 30), scaled);
            Session.Random.Use(null);
        }

        /// <summary>The user's arrow poked into level 1 of the game's LEV.ARK at tile 43/58: read as a
        /// flight, written back unchanged byte for byte; moved one tile east it goes to the head of
        /// the new tile's list and the old list is as it was; a flight of ours takes the top mobile
        /// slot and the active list.</summary>
        private void CheckFlightInBlock(CheckContext context)
        {
            string arkPath = context.DataPath != null ? Path.Combine(context.DataPath, "LEV.ARK") : null;

            if (arkPath == null || !File.Exists(arkPath) || context.Data == null)
            {
                Check.Fail("block: LEV.ARK", "not found");

                return;
            }

            byte[] ark = File.ReadAllBytes(arkPath);
            List<uint> offsets = UWLevArkCodec.ReadBlockOffsets(ark);
            int start = (int)offsets[UWLevArkFile.Uw1.MapBlock(0)];
            int tileAt = start + (((58 * UWWorldScale.TilesPerAxis) + 43) * UWLevArkLayout.TileRecordSize);
            uint tileWord = UWBinary.Read32(ark, tileAt);
            int oldHead = (int)(tileWord >> UWLevArkLayout.TileFirstObjectShift);
            List<int> free = UWLevArkCodec.ReadMobileFreeList(ark, start);
            int slot = free[free.Count - 1];

            free.RemoveAt(free.Count - 1);
            UWLevArkCodec.WriteMobileFreeList(ark, start, free);

            List<int> active = UWLevArkCodec.ReadActiveMobiles(ark, start);

            UWLevArkCodec.AddActiveMobile(active, slot);
            UWLevArkCodec.WriteActiveMobiles(ark, start, active);

            int recordAt = start + UWLevArkLayout.ObjectOffset(slot);

            UWObjectRecordCodec.Write(ark, recordAt, UsersArrowObject(), ArrowId, oldHead, 1);
            Array.Copy(s_usersArrow, 0, ark, recordAt + UWObjectRecordCodec.RecordSize, s_usersArrow.Length);
            UWBinary.Write32(ark, tileAt, (int)((tileWord & ((1u << UWLevArkLayout.TileFirstObjectShift) - 1))
                | ((uint)slot << UWLevArkLayout.TileFirstObjectShift)));

            byte[] block = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(ark, start, block, 0, block.Length);

            byte[] textures = new byte[UWLevArkFile.Uw1TextureMapSize];

            Array.Copy(ark, offsets[UWLevArkFile.Uw1.TextureMapBlock(0)], textures, 0, textures.Length);

            UWLevel level = new UWLevel(1, block, textures, context.Data.GameData.Textures);
            UWTile tile = level.GetTile(43, 58);
            UWMobileRecord record = level.InFlight.Count == 1 ? level.InFlight[0] : null;

            ExpectBool("block: the arrow is a thing in flight in its slot, out of its tile's list",
                record != null && record.HeadingByte == 0xF7 && record.Owner == 1 && record.ChainPosition == 0
                    && record.Slot == slot
                    && !tile.ObjectsInTile.Contains(record.Object), true);

            if (record == null)
                return;

            Check.Str("block: written back unchanged, byte for byte",
                FirstDifference(Session.LevelWriter.BuildBlock(level, block), block), "none");

            // One step east into tile 44/58, as set_phys_data moves it: at the head of the new list.
            record.FineX += 0x100;
            record.TileX = 44;
            record.ChainPosition = 0;
            record.HeadingByte = 0x40;

            byte[] moved = Session.LevelWriter.BuildBlock(level, block);
            int newHead = (int)(UWBinary.Read32(moved, ((58 * UWWorldScale.TilesPerAxis) + 44) * UWLevArkLayout.TileRecordSize)
                >> UWLevArkLayout.TileFirstObjectShift);
            int oldTileHead = (int)(UWBinary.Read32(moved, ((58 * UWWorldScale.TilesPerAxis) + 43) * UWLevArkLayout.TileRecordSize)
                >> UWLevArkLayout.TileFirstObjectShift);
            int movedRecord = UWLevArkLayout.ObjectOffset(slot);

            ExpectBool("block: moved, at the head of tile 44/58, the old tile's head as before the shot",
                newHead == slot && oldTileHead == oldHead, true);
            Check.Str("block: ... its heading byte, x and home tile written",
                string.Join(" ", moved[movedRecord + 9], UWBinary.ReadU16(moved, movedRecord + 0x0B) >> 8,
                    (UWBinary.ReadU16(moved, movedRecord + 0x16) >> 10) & 0x3F), "64 44 44");
            ExpectBool("block: ... still on the active list",
                UWLevArkCodec.ReadActiveMobiles(moved, 0).Contains(slot), true);

            // A flight begun in ours: a fresh arrow in tile 43/58, no slot yet.
            UWObject fresh = UsersArrowObject();
            UWMobileRecord ours = UWMobileRecordCodec.Read(fresh, null, 43, 58);

            ours.HeadingByte = 0x20;
            ours.SpeedByte = 0x14;
            ours.GravityBit = true;
            ours.VzField = 17;
            ours.Period = 1;
            ours.FineX = (43 << 8) + 0x6F;
            ours.FineY = (58 << 8) + 0xAF;
            ours.FineZ = 115 << 3;
            ours.Owner = 1;
            ours.Hp = 40;
            ours.StaticHeading = 1;
            level.InFlight.Add(ours);

            int top = UWLevArkCodec.ReadMobileFreeList(block, 0)[UWLevArkCodec.ReadMobileFreeList(block, 0).Count - 1];
            byte[] ourBlock = Session.LevelWriter.BuildBlock(level, block);
            int oursHead = (int)(UWBinary.Read32(ourBlock, ((58 * UWWorldScale.TilesPerAxis) + 43) * UWLevArkLayout.TileRecordSize)
                >> UWLevArkLayout.TileFirstObjectShift);

            ExpectBool("ours: the top mobile slot, at the head of its tile, on the active list",
                oursHead == top && UWLevArkCodec.ReadActiveMobiles(ourBlock, 0).Contains(top), true);

            UWLevel reread = new UWLevel(1, ourBlock, textures, context.Data.GameData.Textures);
            UWMobileRecord readBack = null;

            foreach (UWMobileRecord at in reread.InFlight)
            {
                if (at.HeadingByte == 0x20)
                    readBack = at;
            }

            ExpectBool("ours: read back as a flight with its heading, speed, owner and static heading",
                reread.InFlight.Count == 2 && readBack != null && readBack.SpeedByte == 0x14 && readBack.GravityBit
                    && readBack.VzField == 17 && readBack.Owner == 1 && readBack.StaticHeading == 1
                    && readBack.FineZ == 115 << 3 && readBack.Octant == 7, true);
        }

        private static string FirstDifference(byte[] a, byte[] b)
        {
            for (int at = 0; at < Math.Min(a.Length, b.Length); at++)
            {
                if (a[at] != b[at])
                    return string.Format("at 0x{0:X4}: {1:X2} against {2:X2}", at, a[at], b[at]);
            }

            return a.Length == b.Length ? "none" : "length";
        }
    }
}
