using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A blast strikes the list of a wall square too, as damage_square (UnderworldExhumed SPELLS.C) has no tile
    /// test. What lies in the wall squares of the nine levels must therefore take it as
    /// damage_object (DAMAGE.C) lets it: every trap and trigger shrugs it off by word 0 bit 13
    /// (UWObjectDamageRules.ShrugsOff), and what is left that can be harmed is known - eight doors
    /// without a body, none with a chain, and one loose item. A bodiless door's record wears and
    /// bursts open as damage_object and remove_object have it (UWDoorRecord.Wear,
    /// BurstOpen).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckWallSquares(DataImport data)
        {
            Check.Group("Wall squares (damage_square without a tile test, damage_object's protection)");

            CheckTrapsShrugOff(data);
            CheckWallSquareContents(data);
            CheckDoorRecordWear();
        }

        /// <summary>Every trap and trigger of the nine levels, in a wall square or not: protected,
        /// and the wear of the hardest blast leaves its quality.</summary>
        private void CheckTrapsShrugOff(DataImport data)
        {
            int traps = 0;
            int triggers = 0;
            int harmedCount = 0;
            string firstHarmed = "";

            foreach (UWLevel level in data.Session.World.Levels)
            {
                if (level == null || level.TileData == null)
                    continue;

                foreach (UWTile tile in level.TileData)
                {
                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null || UWObjectIds.Major(obj.ID) != TrapMajorClass)
                            continue;

                        if (obj.ID < FirstTriggerId)
                            traps++;
                        else
                            triggers++;

                        data.GameData.CommonObjectProperties.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry);

                        bool harmed = !Session.ObjectDamageRules.ShrugsOff(obj.DoorDirection, entry.QualityClass)
                            || Session.ObjectDamageRules.Wear(obj.Quality, 255, entry.QualityClass, obj.DoorDirection,
                                out int quality)
                            || quality != obj.Quality;

                        if (harmed && harmedCount++ == 0)
                            firstHarmed = string.Format(" (first: level {0} {1}/{2} id {3:X})", level.LevelNumber,
                                tile.X, tile.Z, obj.ID);
                    }
                }
            }

            Check.Int("traps: the nine levels hold 246", traps, 246);
            Check.Int("triggers: ... and 171", triggers, 171);
            Check.Int("traps and triggers: none takes harm from a blast" + firstHarmed, harmedCount, 0);
        }

        /// <summary>The objects of the wall squares that damage_object would harm: the eight doors
        /// and the one item the coordinator found in LEV.ARK, no door with a chain (so the open
        /// event BurstOpen leaves out has nothing to fire).</summary>
        private void CheckWallSquareContents(DataImport data)
        {
            List<string> harmable = new List<string>();
            int doorsWithChain = 0;

            foreach (UWLevel level in data.Session.World.Levels)
            {
                if (level == null || level.TileData == null)
                    continue;

                foreach (UWTile tile in level.TileData)
                {
                    if (tile == null || tile.TileType != UWTile.TileTypeEnum.solid || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        data.GameData.CommonObjectProperties.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry);

                        if (Session.ObjectDamageRules.ShrugsOff(obj.DoorDirection, entry.QualityClass))
                            continue;

                        harmable.Add(string.Format("{0}:{1}/{2}:{3:X}", level.LevelNumber, tile.X, tile.Z, obj.ID));

                        if (UWObjectIds.IsDoor(obj.ID) && !obj.HasQuantity && obj.Quantity != 0)
                            doorsWithChain++;
                    }
                }
            }

            Check.Str("wall squares: what a blast can harm there", string.Join(", ", harmable),
                "2:30/15:141, 2:30/57:140, 3:49/57:141, 5:30/57:CB, 7:42/10:147, 7:18/29:147, 7:26/35:147, "
                + "7:36/35:147, 7:26/41:147");
            Check.Int("wall squares: ... no door among them with a chain (no open event to fire)", doorsWithChain, 0);
        }

        /// <summary>damage_object and remove_object on a bodiless door's record.</summary>
        private void CheckDoorRecordWear()
        {
            const int SecretDoorClass = 2;

            UWObject door = new UWObject(UWObjectIds.FirstClosedDoor + 7) { Quality = 40, ZPos = 16 };

            Check.Bool("door record: 35 halved twice (class 2) leaves it standing",
                new UWDoorRecord(door).Wear(Session.ObjectDamageRules, 35, SecretDoorClass), false);
            Check.Int("door record: ... 40 - 8", door.Quality, 32);
            Check.Bool("door record: 3 halved twice is nothing", new UWDoorRecord(door).Wear(Session.ObjectDamageRules, 3, SecretDoorClass), false);
            Check.Int("door record: ... the quality stays", door.Quality, 32);

            UWObject protectedDoor = new UWObject(UWObjectIds.FirstClosedDoor) { Quality = 1, DoorDirection = true };

            Check.Bool("door record: bit 13 takes nothing", new UWDoorRecord(protectedDoor).Wear(Session.ObjectDamageRules, 255, 0), false);
            Check.Int("door record: ... quality kept", protectedDoor.Quality, 1);
            Check.Bool("door record: class 3 takes nothing",
                new UWDoorRecord(new UWObject(UWObjectIds.FirstClosedDoor) { Quality = 1 }).Wear(Session.ObjectDamageRules, 255, 3), false);

            // A closed door with a spike of strength 5 (owner bit 0, strength above it).
            UWObject spiked = new UWObject(UWObjectIds.FirstClosedDoor) { Quality = 10, Owner = (5 << 1) | 1 };

            Check.Bool("door record: the spike takes the blow", new UWDoorRecord(spiked).Wear(Session.ObjectDamageRules, 20, 0), false);
            Check.Int("door record: ... the door's quality stays", spiked.Quality, 10);

            Check.Bool("door record: worn to 0 it breaks", new UWDoorRecord(door).Wear(Session.ObjectDamageRules, 255, SecretDoorClass), true);
            Check.Int("door record: ... at quality 0", door.Quality, 0);

            door.Owner = 1;
            Check.Bool("door record: the broken closed door opens", new UWDoorRecord(door).BurstOpen(), true);
            Check.Int("door record: ... the open secret door", door.ID, UWObjectIds.OpenSecretDoor);
            Check.Int("door record: ... raised by 0x18", door.ZPos, 16 + 0x18);
            Check.Int("door record: ... the spike bit off", door.Owner & 1, 0);
            Check.Bool("door record: an open one does not open again", new UWDoorRecord(door).BurstOpen(), false);
            Check.Int("door record: ... and stays open", door.ID, UWObjectIds.OpenSecretDoor);
        }

        /// <summary>Traps and triggers: major class 6 (0x180-0x1BF), the triggers from 0x1A0.</summary>
        private const int TrapMajorClass = 6;

        private const int FirstTriggerId = 0x1A0;
    }
}
