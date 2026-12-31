using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MARK OF A LAID RUNE OF WARDING (UWWardMark): no level of either game's data holds what the mark takes for a laid rune,
    /// so it never gives a trap away; the spell's rune is one, once per cast, and none once it is gone from its square. The
    /// picture is a ring with an empty rim, the same from east and west.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckWardMark(CheckContext context)
        {
            Check.Group("The mark of a laid Rune of Warding (UWWardMark)");

            byte[] picture = UWWardMark.Picture();
            int size = UWWardMark.Size;

            Check.Int("ward mark: one byte a texel", picture.Length, size * size);
            Check.Bool("ward mark: the corners stay dark", picture[0] == 0 && picture[size - 1] == 0 && picture[picture.Length - 1] == 0, true);
            Check.Bool("ward mark: the same from east and west",
                Enumerable.Range(0, picture.Length).All(at => picture[at] == picture[((at / size) * size) + (size - 1 - (at % size))]), true);

            if (context.Data != null)
            {
                DataImport own = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);
                UWLevel level = own.Session.World.Levels[0];
                UWWorldEdit edit = own.Session.World.EditOf(level, own);

                Check.Int("ward mark: none in the first game's levels", LaidRunes(own), 0);
                Check.Bool("ward mark: a rune is cast on level 1, 32/3",
                    own.Session.TrapRules.CastTrapSpell(edit, own.GameData.ObjectFactory, 32, 3, UWObjectMechanics.WardTrapId), true);
                Check.Int("ward mark: ... one mark for it", LaidRunes(own), 1);

                edit.Remove(level.GetTile(32, 3).ObjectsInTile.First(UWWardMark.IsLaidRune));
                Check.Int("ward mark: ... none once it is gone", LaidRunes(own), 0);

                CheckRuneAtWall(context, own, level);
            }

            if (context.Uw2DataPath != null)
                Check.Int("ward mark: none in the second game's levels",
                    LaidRunes(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2)), 0);
        }

        /// <summary>
        /// A RUNE CAST AT A WALL (UWSummonSpellRules.RuneTile, deviations.wardRuneStaysOutOfWalls): from the middle of every open
        /// square of level 1 at each wall beside it the rune lies on the player's own square, in the original in the wall; at open
        /// ground both lay it on the square ahead.
        /// </summary>
        private static void CheckRuneAtWall(CheckContext context, DataImport own, UWLevel level)
        {
            UWGameSession session = own.Session;
            FakeWorld world = new FakeWorld(context) { SessionOf = session, Level = level, Data = own };
            FakeSpellHost host = new FakeSpellHost(world, UWCastContext.ThePlayer) { Data = own };
            int[] east = { 0, 1, 0, -1 };
            int[] north = { 1, 0, -1, 0 };
            int[] walls = new int[2];
            int[] open = new int[2];
            int wrong = 0;

            for (int fix = 0; fix < 2; fix++)
            {
                session.Rules.Deviations.WardRuneStaysOutOfWalls = fix == 1;

                for (int at = 0; at < 64 * 64 * 4; at++)
                {
                    int x = (at >> 2) & 63;
                    int y = at >> 8;
                    int way = at & 3;
                    UWTile ahead = level.GetTile(x + east[way], y + north[way]);

                    if (ahead == null || level.GetTile(x, y).TileType != UWTile.TileTypeEnum.open)
                        continue;

                    bool wall = ahead.TileType == UWTile.TileTypeEnum.solid;
                    int side = wall && fix == 1 ? 0 : 1;

                    world.Body.EyeX = UWUnits.TileCentreToWorldAxis(x);
                    world.Body.EyeZ = UWUnits.TileCentreToWorldAxis(y);
                    world.Body.Yaw = way * 90f;
                    world.Log.Clear();
                    session.SummonSpellRules.Cast(3, host);
                    (wall ? walls : open)[fix]++;

                    if (!world.Log.Contains("ward rune on " + (x + (east[way] * side)) + "/" + (y + (north[way] * side))))
                        wrong++;
                }
            }

            session.Rules.Deviations.WardRuneStaysOutOfWalls = UWSummonSpellRules.WardRuneStaysOutOfWallsApplied;

            Check.Bool("rune at a wall: casts at walls and at open ground, with the fix and as the original", walls[0] > 100 && open[0] > 100
                && walls[0] == walls[1] && open[0] == open[1], true);
            Check.Int("rune at a wall: before the wall with the fix, in it as the original, else on the square ahead", wrong, 0);
        }

        private static int LaidRunes(DataImport data)
        {
            return data.Session.World.Levels.Where(level => level != null).Sum(level => level.TileData.Where(tile => tile?.ObjectsInTile != null)
                .Sum(tile => tile.ObjectsInTile.Count(UWWardMark.IsLaidRune)));
        }
    }
}
