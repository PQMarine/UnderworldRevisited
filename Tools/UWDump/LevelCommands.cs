using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>The level commands: overview, tile map, single tiles, object types, triggers,
    /// where things lie, and the creatures.</summary>
    public static partial class Program
    {
        private static int PrintInfo(DumpContext context, List<string> args)
        {
            DataImport data = context.Data;

            Console.WriteLine("Data folder : " + context.DataPath);

            if (context.SavePath != null)
                Console.WriteLine("Save game   : " + context.SavePath);

            Console.WriteLine("Levels      : " + (data.Session.World.Levels == null ? 0 : data.Session.World.Levels.Count));
            Console.WriteLine("String blocks: " + (data.GameData.Strings == null ? 0 : data.GameData.Strings.Blocks.Count));

            if (data.Session.World.Levels == null)
                return 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                int objects = 0;
                int solid = 0;

                // The notes are the world's: the first game's LEV.ARK is read through the archive.
                List<UWLevel.MapNote> notes = data.Session.World.GetMapNotes(levelIndex);

                foreach (UWTile tile in level.TileData)
                {
                    if (tile == null)
                        continue;

                    if (tile.TileType == UWTile.TileTypeEnum.solid)
                        solid++;

                    objects += tile.ObjectsInTile == null ? 0 : tile.ObjectsInTile.Count;
                }

                Console.WriteLine(string.Format("  Level {0}: {1,4} objects in tiles, {2,4} solid tiles, {3,3} map notes",
                    level.LevelNumber, objects, solid,
                    notes == null ? 0 : notes.Count));
            }

            return 0;
        }

        /// <summary>Every a_move trigger of the nine levels: tile, the flags of word 0 bits 9-12
        /// (bit 1 = 0x400 repeatable, bit 2 = 0x800 the player sets it off, bit 3 = 0x1000 creatures
        /// and things do, see Trigger_ovr153_3B) and the chain of traps behind it.</summary>
        private static int PrintMoveTriggers(DumpContext context, List<string> args)
        {
            DataImport data = context.Data;

            if (data.Session.World.Levels == null)
                return 4;

            foreach (UWLevel level in data.Session.World.Levels)
            {
                if (level == null || level.TileData == null)
                    continue;

                for (int at = 0; at < level.TileData.Length; at++)
                {
                    UWTile tile = level.TileData[at];

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null || obj.ID != UWObjectMechanics.MoveTriggerId)
                            continue;

                        StringBuilder chain = new StringBuilder();
                        UWObject link = UWObjectMechanics.GetLinkedObject(obj, level.Masterlist);

                        for (int depth = 0; link != null && depth < 6; depth++)
                        {
                            chain.Append(string.Format(" -> {0:X3} {1} q{2}", link.ID,
                                OneLine(data.GameData.GetObjectDescription(link.ID + 1)), link.Quality));

                            if (UWObjectIds.Major(link.ID) != UWObjectMechanics.TrapMajorClass)
                                break;

                            link = UWObjectMechanics.GetLinkedObject(link, level.Masterlist);
                        }

                        Console.WriteLine(string.Format("L{0} {1,2}/{2,2} flags {3} ({4}{5}{6}){7}", level.LevelNumber,
                            at % 64, at / 64, obj.Flags,
                            (obj.Flags & 2) != 0 ? "repeat " : "once ",
                            (obj.Flags & 4) != 0 ? "player " : "",
                            (obj.Flags & 8) != 0 ? "creatures" : "", chain));
                    }
                }
            }

            return 0;
        }

        /// <summary>Tile map as in the save-editing tool: '#' solid, '.' open, '/' diagonal,
        /// 's' sloped, the digit is the floor height. Then what stands in the tiles, with
        /// --detail every field the area dump of the editor showed (category, picture, height)
        /// and the object's position, flags, quality and owner.</summary>
        private static int PrintLevel(DumpContext context, List<string> args)
        {
            bool detail = TakeFlag(args, "--detail");

            if (args.Count < 1 || !Parse(args[0], out int levelNumber))
            {
                Console.Error.WriteLine("Which level? For example: uwdump level <path> 1");

                return 1;
            }

            UWLevel level = Level(context, levelNumber);

            if (level == null)
                return 4;

            const int TilesPerAxis = UWWorldScale.TilesPerAxis;

            int centreX = args.Count > 2 ? Argument(args, 1, 32) : 32;
            int centreY = args.Count > 2 ? Argument(args, 2, 32) : 32;
            int radius = Argument(args, 3, 31);

            int fromX = Math.Max(0, centreX - radius);
            int toX = Math.Min(TilesPerAxis - 1, centreX + radius);
            int fromY = Math.Max(0, centreY - radius);
            int toY = Math.Min(TilesPerAxis - 1, centreY + radius);

            // North is up, so the higher Y comes first.
            for (int tileY = toY; tileY >= fromY; tileY--)
            {
                StringBuilder line = new StringBuilder();

                line.Append(tileY.ToString("D2")).Append(' ');

                for (int tileX = fromX; tileX <= toX; tileX++)
                    line.Append(TileCharacter(level.GetTile(tileX, tileY)));

                Console.WriteLine(line.ToString());
            }

            Console.WriteLine();

            for (int tileY = toY; tileY >= fromY; tileY--)
            {
                for (int tileX = fromX; tileX <= toX; tileX++)
                {
                    UWTile tile = level.GetTile(tileX, tileY);

                    if (tile == null || tile.ObjectsInTile == null || tile.ObjectsInTile.Count == 0)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null)
                            continue;

                        Console.WriteLine(string.Format("{0,2}/{1,2}  {2,4}  {3}{4}",
                            tileX, tileY, obj.ID, Name(context, obj.ID),
                            detail ? "  " + ObjectDetail(obj) : string.Empty));
                    }
                }
            }

            return 0;
        }

        /// <summary>The fields of a placed object: category, picture, height in the tile,
        /// position in the tile, heading, flags, quality and owner.</summary>
        private static string ObjectDetail(UWObject obj)
        {
            return string.Format("Cat={0} Texture={1} Z={2} XY={3}/{4} Heading={5} Flags={6} Quality={7} Owner={8}",
                obj.GetCategory(),
                obj.Texture == null ? "null" : obj.Texture.TextureType + ":" + obj.Texture.Index,
                obj.ZPos, obj.XPos, obj.YPos, obj.Heading, obj.Flags,
                obj.Quality, obj.Owner);
        }

        private static char TileCharacter(UWTile tile)
        {
            if (tile == null)
                return ' ';

            switch (tile.TileType)
            {
                case UWTile.TileTypeEnum.solid:
                    return '#';

                case UWTile.TileTypeEnum.diagonal_se:
                case UWTile.TileTypeEnum.diagonal_sw:
                case UWTile.TileTypeEnum.diagonal_ne:
                case UWTile.TileTypeEnum.diagonal_nw:
                    return '/';

                case UWTile.TileTypeEnum.open:
                    // The floor height counts in sixteenths of a tile height (UWTile.HeightLevel),
                    // so the level number is what is interesting, as a hex digit 0 to F.
                    return tile.FloorHeight == 0
                        ? '.'
                        : "0123456789abcdef"[Math.Min(15, tile.FloorHeight / (int)UWTile.HeightLevel)];

                default:
                    return 's';
            }
        }

        /// <summary>
        /// Tile type, heights, textures and objects of a tile and the tiles within the radius
        /// (the centre marked "->"), from the south-west corner row by row. For places where the
        /// built geometry does not match the original; the editor's tile geometry dump with the
        /// tile as an argument instead of a constant.
        /// </summary>
        private static int PrintTile(DumpContext context, List<string> args)
        {
            if (args.Count < 3 || !Parse(args[0], out int levelNumber)
                || !Parse(args[1], out int x) || !Parse(args[2], out int y))
            {
                Console.Error.WriteLine("Which tile? For example: uwdump tile <path> 1 13 26 [radius]");

                return 1;
            }

            UWLevel level = Level(context, levelNumber);

            if (level == null)
                return 4;

            int radius = Math.Max(0, Argument(args, 3, 0));

            Console.WriteLine("Level " + levelNumber);

            for (int tileY = y - radius; tileY <= y + radius; tileY++)
            {
                for (int tileX = x - radius; tileX <= x + radius; tileX++)
                {
                    UWTile tile = level.GetTile(tileX, tileY);

                    if (tile == null)
                        continue;

                    Console.WriteLine(string.Format("{0} {1}/{2}: Type={3} Floor={4} Ceiling={5} Slope={6} WallTex={7} FloorTex={8} CeilingTex={9} Objects={10}",
                        tileX == x && tileY == y ? "->" : "  ", tileX, tileY, tile.TileType,
                        tile.FloorHeight, tile.CeilingHeight, tile.Slope, tile.TextureWall,
                        tile.TextureFloor, tile.TextureCeiling, tile.ObjectsInTile.Count));

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null)
                            continue;

                        Console.WriteLine(string.Format("       Object {0} \"{1}\" Cat={2} XY={3}/{4} Z={5} Flags={6} Quality={7} Owner={8}",
                            obj.ID, Name(context, obj.ID), obj.GetCategory(),
                            obj.XPos, obj.YPos, obj.ZPos, obj.Flags, obj.Quality, obj.Owner));
                    }
                }
            }

            return 0;
        }

        private static int PrintObject(DumpContext context, List<string> args)
        {
            DataImport data = context.Data;

            if (args.Count < 1 || !Parse(args[0], out int id))
            {
                Console.Error.WriteLine("Which object? For example: uwdump object <path> 347");

                return 1;
            }

            Console.WriteLine(string.Format("{0} (0x{0:X3})  {1}", id, Name(context, id)));

            if (data.GameData.CommonObjectProperties != null
                && data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry common))
            {
                Console.WriteLine("  height " + common.Height + ", radius " + common.Radius
                    + ", mass " + common.MassTenthStones + " tenth stones, value " + common.Value);
                Console.WriteLine("  quality class " + common.QualityClass + " (damage is halved per class, 3 takes none)"
                    + ", quality type " + common.QualityType);
                Console.WriteLine("  can be picked up " + common.CanBePickedUp
                    + ", container " + common.IsContainer
                    + ", can have an owner " + common.CanHaveOwner
                    + ", 3D model " + common.Is3DModel);
            }

            if (data.GameData.ObjectClassProperties != null
                && data.GameData.ObjectClassProperties.TryGetCritter(id, out UWObjectClassProperties.Critter critter)
                && critter.Vitality != 0)
            {
                Console.WriteLine("  critter: vitality " + critter.Vitality
                    + ", attack power " + critter.AttackPower
                    + ", defence power " + critter.DefensePower
                    + ", armour " + critter.Armour0 + "/" + critter.Armour1 + "/" + critter.Armour2 + "/" + critter.Armour3
                    + ", general type " + critter.GeneralType
                    + ", morale " + critter.Morale);
            }

            return 0;
        }

        // ------------------------------------------------------------------ where

        /// <summary>
        /// Where objects of the given types lie on all levels (or one, --level), INSIDE
        /// CONTAINERS TOO - a bottle rarely lies around in the open, but in a chest, a barrel or
        /// a creature's inventory. Ids may be ranges (320-335 are the doors). --detail adds the
        /// object's fields and the tile's type and floor height (the editor's bridge and door
        /// lists). For finding things again in the original.
        /// </summary>
        private static int PrintWhere(DumpContext context, List<string> args)
        {
            bool detail = TakeFlag(args, "--detail");
            string levelOption = TakeOption(args, "--level");
            int onlyLevel = 0;

            if (levelOption != null && !Parse(levelOption, out onlyLevel))
            {
                Console.Error.WriteLine("--level wants a number from 1 to 9.");

                return 1;
            }

            List<int> ids = new List<int>();

            foreach (string arg in args)
            {
                int dash = arg.IndexOf('-', 1);

                if (dash > 0 && Parse(arg.Substring(0, dash), out int from) && Parse(arg.Substring(dash + 1), out int to))
                {
                    for (int id = from; id <= to; id++)
                        ids.Add(id);
                }
                else if (Parse(arg, out int id))
                {
                    ids.Add(id);
                }
                else
                {
                    Console.Error.WriteLine("Not an object id: " + arg);

                    return 1;
                }
            }

            if (ids.Count == 0)
            {
                Console.Error.WriteLine("Which objects? For example: uwdump where <path> 191 287 or 320-335 --level 1");

                return 1;
            }

            foreach (int searchId in ids)
            {
                Console.WriteLine(string.Format("--- {0} (0x{0:X3}): {1}", searchId, Name(context, searchId)));

                int found = 0;

                foreach (UWLevel level in context.Data.Session.World.Levels)
                {
                    if (level == null || level.TileData == null || (onlyLevel != 0 && level.LevelNumber != onlyLevel))
                        continue;

                    for (int tileY = 0; tileY < UWWorldScale.TilesPerAxis; tileY++)
                    {
                        for (int tileX = 0; tileX < UWWorldScale.TilesPerAxis; tileX++)
                        {
                            UWTile tile = level.GetTile(tileX, tileY);

                            foreach (UWObject obj in tile.ObjectsInTile)
                                found += Where(context, level, tile, obj, searchId, tileX, tileY, "", detail);
                        }
                    }
                }

                if (found == 0)
                    Console.WriteLine("  nothing found");

                Console.WriteLine();
            }

            return 0;
        }

        private static int Where(DumpContext context, UWLevel level, UWTile tile, UWObject obj, int searchId,
            int tileX, int tileY, string path, bool detail)
        {
            if (obj == null)
                return 0;

            int found = 0;

            if (obj.ID == searchId)
            {
                Console.WriteLine(string.Format("  Level {0} tile {1}/{2}{3}{4}", level.LevelNumber, tileX, tileY, path,
                    detail
                        ? string.Format("  {0} Tile={1} Floor={2}", ObjectDetail(obj), tile.TileType, tile.FloorHeight)
                        : string.Empty));

                found++;
            }

            List<UWObject> contents = obj.Contents;

            if (contents == null)
                return found;

            string childPath = path + " in " + Name(context, obj.ID);

            foreach (UWObject child in contents)
                found += Where(context, level, tile, child, searchId, tileX, tileY, childPath, detail);

            return found;
        }

        // ------------------------------------------------------------------ creatures

        /// <summary>
        /// The creatures of one level or of all, with their behaviour fields (goal, goal target,
        /// attitude, level, hit points, home, heading, hunger, conversation slot, talked-to), the
        /// distribution of goals and attitudes, and the goals against creature type and
        /// conversation slot - what actually occurs in the data, where uw-formats.txt names only
        /// a few values. With --save a save game's creatures.
        /// </summary>
        private static int PrintNpcs(DumpContext context, List<string> args)
        {
            List<UWLevel> levels = new List<UWLevel>();
            bool all = args.Count == 0 || string.Equals(args[0], "all", StringComparison.OrdinalIgnoreCase);

            if (all)
            {
                foreach (UWLevel level in context.Data.Session.World.Levels)
                {
                    if (level != null && level.TileData != null)
                        levels.Add(level);
                }
            }
            else
            {
                if (!Parse(args[0], out int levelNumber))
                {
                    Console.Error.WriteLine("Which level? For example: uwdump npcs <path> 1, or all");

                    return 1;
                }

                UWLevel level = Level(context, levelNumber);

                if (level == null)
                    return 4;

                levels.Add(level);
            }

            foreach (UWLevel level in levels)
            {
                Dictionary<int, int> goals = new Dictionary<int, int>();
                Dictionary<int, int> attitudes = new Dictionary<int, int>();
                int count = 0;

                for (int tile = 0; tile < level.TileData.Length; tile++)
                {
                    foreach (UWObject obj in level.TileData[tile].ObjectsInTile)
                    {
                        UWNpc npc = obj as UWNpc;

                        if (npc == null)
                            continue;

                        count++;

                        Count(goals, npc.Goal);
                        Count(attitudes, npc.Attitude);

                        Console.WriteLine(string.Format(
                            "{0,2}/{1,-2} Id={2,-3} \"{3}\" Goal={4} GoalObj={5} Attitude={6} Level={7} HP={8} Home={9}/{10} Heading={11} Fed={12} WhoAmI={13} TalkedTo={14}",
                            tile % 64, tile / 64, npc.ID, Name(context, npc.ID),
                            npc.Goal, npc.GTarg, npc.Attitude, npc.BackupGoal, npc.HitPoints,
                            npc.RecordTileX, npc.RecordTileY, npc.FacingResidual, npc.Fed,
                            npc.WhoAmI, npc.TalkedTo));
                    }
                }

                Console.WriteLine("--- " + count + " creatures on level " + level.LevelNumber);
                Console.WriteLine("Goals:     " + FormatCounts(goals));
                Console.WriteLine("Attitude:  " + FormatCounts(attitudes));
            }

            Console.WriteLine("--- Goal versus creature type and conversation slot, "
                + (all ? "all levels" : "level " + levels[0].LevelNumber));

            Dictionary<int, int> withSlot = new Dictionary<int, int>();
            Dictionary<int, int> total = new Dictionary<int, int>();
            Dictionary<int, string> examples = new Dictionary<int, string>();

            foreach (UWLevel level in levels)
            {
                for (int tile = 0; tile < level.TileData.Length; tile++)
                {
                    foreach (UWObject obj in level.TileData[tile].ObjectsInTile)
                    {
                        UWNpc one = obj as UWNpc;

                        if (one == null)
                            continue;

                        Count(total, one.Goal);

                        if (one.WhoAmI != 0)
                            Count(withSlot, one.Goal);

                        string name = Name(context, one.ID);

                        if (!examples.ContainsKey(one.Goal))
                            examples[one.Goal] = string.Empty;

                        if (!examples[one.Goal].Contains(name) && examples[one.Goal].Length < 90)
                            examples[one.Goal] += name + ", ";
                    }
                }
            }

            List<int> goalList = new List<int>(total.Keys);
            goalList.Sort();

            foreach (int goal in goalList)
            {
                withSlot.TryGetValue(goal, out int slots);

                Console.WriteLine(string.Format("  Goal {0,-3}: {1,4} creatures, {2,3} of them with conversation slot   {3}",
                    goal, total[goal], slots, examples[goal]));
            }

            return 0;
        }

        private static void Count(Dictionary<int, int> counts, int value)
        {
            counts.TryGetValue(value, out int existing);
            counts[value] = existing + 1;
        }

        private static string FormatCounts(Dictionary<int, int> counts)
        {
            StringBuilder output = new StringBuilder();

            List<int> keys = new List<int>(counts.Keys);
            keys.Sort();

            foreach (int key in keys)
                output.Append(key + ":" + counts[key] + "  ");

            return output.ToString();
        }
    }
}
