#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHO AN AREA SPELL OR A BLAST STRIKES, chosen as the original chooses it: by the squares of
    /// the area and the object list of each square, no physics.
    ///
    /// WHY: a physics sphere would put a creature on the square its body stands on (the
    /// transform, which trails the record by up to a step), so a creature at a tile edge or high
    /// above the floor could be struck or spared where the original decides otherwise, and two
    /// creatures would come in the order the physics reports them. The original walks the map:
    /// process_area and damage_square (UnderworldExhumed SPELLS.C). Our tile lists follow the
    /// record tile (UWCritter relinks on every tile change through UWWorldEdit.Move), so the walk
    /// runs on the level data alone.
    ///
    /// Used by the area spells and the class 7 spells (UWAreaSpellRules), Tremor
    /// (UWMiscSpellRules) and every blast on a square (UWTileBlastRules: the explosion of a fireball or
    /// a lightning bolt, the strokes of Sheet Lightning and Flame Wind).
    /// </summary>
    public sealed class UWAreaWalk
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.AreaWalk).</summary>
        public UWAreaWalk(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>AREA_CRITTERS (combat.h), target type 0x00 - the upper two bits of a spell's minor
        /// class (UWRunicMagic.GetAreaTargetType): every creature on the walked squares but the
        /// caster. Confusion and all five class 7 spells.</summary>
        public const int Critters = 0x00;

        /// <summary>AREA_RANDOM, type 0x40: open squares at random, the handler gets no object.
        /// Sheet Lightning, Flame Wind and Tremor.</summary>
        public const int RandomSquares = 0x40;

        /// <summary>AREA_OBJECTS, type 0x80: every object of every square, without the random roll -
        /// Reveal, meant to reveal reliably.</summary>
        public const int Objects = 0x80;

        /// <summary>AREA_ALL, type 0xC0: every object as well (the original tests it apart, with the
        /// same effect).</summary>
        public const int All = 0xC0;

        /// <summary>The squares per side of the map (process_area's MAP_SIZE).</summary>
        private const int MapSize = UWWorldScale.TilesPerAxis;

        /// <summary>AREA_RANDOM strikes a square when rand() % (w * h + 3) lies below the count left
        /// (the area walk in UW.EXE, label B21).</summary>
        private const int RandomRollExtra = 3;

        /// <summary>AREA_RANDOM walks the area again while the count lasts: the first pass and four
        /// more (process_area's tries++ &lt; 4; the area walk in UW.EXE, labels C59-C70).</summary>
        private const int RandomMorePasses = 4;

        /// <summary>
        /// One call of the area's action (the original's SpellFn): the square and, unless the walk
        /// is AREA_RANDOM, the object of that square's list. True when it took effect - then it
        /// counts against the walk's count.
        /// </summary>
        public delegate bool Handler(UWTile tile, UWObject? target);

        /// <summary>
        /// gronk_area's call of process_area around a centre (SPELLS.C): the square from centre -
        /// radius with width and height 2 * radius + 1 - which process_area walks INCLUSIVELY, so
        /// to centre + radius + 1 on both axes. The centre itself is the caller's (move_along from
        /// the caster, UWAreaSpellRules.GetCentreTile, or from a creature's record).
        /// </summary>
        /// <param name="source">The caster's mobile index (the player's is
        /// UWCritterBrain.PlayerIndex); AREA_CRITTERS leaves the creature with that index out.</param>
        /// <param name="openSquares">THE SECOND GAME'S WALK (uw2 combat/SPELLS.C process_area):
        /// AREA_OBJECTS calls the handler for every open square too, with no object and without the roll, before
        /// that square's objects - Shockwave's and Frost's pictures on empty squares come from it. The first game's
        /// walk does not.</param>
        public void Square(UWLevel level, UWTilePos centre, int radius, int count, int source,
            int type, Handler handler, bool openSquares = false)
        {
            int side = (radius * 2) + 1;

            Process(level, count, source, type, centre.X - radius, centre.Y - radius, side, side,
                handler, openSquares);
        }

        /// <summary>
        /// PROCESS_AREA (UnderworldExhumed SPELLS.C), step for step:
        /// - the rectangle is clipped to the map first (a w or h reaching past it is shortened, a
        ///   negative x0 or y0 moved to 0 with the size shortened by as much); the clipped w and h
        ///   are what AREA_RANDOM's roll uses;
        /// - x runs from x0 to x0 + w, and within each x, y from y0 to y0 + h, both inclusive;
        /// - AREA_RANDOM: a square that is not solid is struck when rand() % (w * h + 3) lies below
        ///   the count left; a stroke that takes effect uses one, and the walk ends when none is
        ///   left; with some left after a pass, up to four more passes;
        /// - otherwise the square's object list in its order: AREA_OBJECTS and AREA_ALL hand over
        ///   every object, AREA_CRITTERS every creature (major class 1) whose mobile index is not
        ///   the caster's; every call that takes effect uses one, and the walk ends at once when
        ///   the count reaches zero - in the middle of a square.
        /// THE LIST AS IT WAS when the walk reached the square: the original follows the links as
        /// it goes, so an object the handler takes out is followed by the one after it, and what
        /// the handler links at the head (Obj_Add) is never reached. Ours walks a copy
        /// and passes over what has left the square meanwhile - the same, as long as nothing is
        /// added behind the current object (Reveal's traps may create objects; ours appends them,
        /// and they stay out of this walk).
        /// </summary>
        public void Process(UWLevel level, int count, int source, int type, int x0, int y0, int w,
            int h, Handler handler, bool openSquares = false)
        {
            if (level == null)
                return;

            int clippedX0 = x0;
            int clippedY0 = y0;
            int clippedW = w;
            int clippedH = h;

            if (clippedX0 >= MapSize || clippedX0 + clippedW < 0 || clippedY0 >= MapSize || clippedY0 + clippedH < 0)
                return;

            if (clippedX0 < 0)
            {
                clippedW -= -clippedX0;
                clippedX0 = 0;
            }
            else if (clippedX0 + clippedW >= MapSize)
                clippedW -= clippedX0 + clippedW - MapSize;

            if (clippedY0 < 0)
            {
                clippedH -= -clippedY0;
                clippedY0 = 0;
            }
            else if (clippedY0 + clippedH > MapSize)
                clippedH -= clippedY0 + clippedH - MapSize;

            if (clippedW <= 0 || clippedH <= 0)
                return;

            int remaining = count;
            int tries = 0;

            do
            {
                for (int x = clippedX0; x <= clippedX0 + clippedW; x++)
                {
                    for (int y = clippedY0; y <= clippedY0 + clippedH; y++)
                    {
                        UWTile? tile = level.GetTile(x, y);

                        if (tile == null)
                            continue;

                        if (type == RandomSquares)
                        {
                            if (tile.TileType != UWTile.TileTypeEnum.solid
                                && _session.Random.Next((clippedW * clippedH) + RandomRollExtra) < remaining
                                && handler(tile, null) && --remaining == 0)
                                return;

                            continue;
                        }

                        if (openSquares && type == Objects && tile.TileType != UWTile.TileTypeEnum.solid
                            && handler(tile, null) && --remaining == 0)
                            return;

                        if (WalkList(level, tile, type, source, handler, ref remaining))
                            return;
                    }
                }
            }
            while (type == RandomSquares && remaining > 0 && tries++ < RandomMorePasses);
        }

        /// <summary>The square's list for process_area; true when the count ran out. Walked over the
        /// list as it was when the walk reached the square, each object only while it still lies
        /// there (see Process).</summary>
        private static bool WalkList(UWLevel level, UWTile tile, int type, int source, Handler handler,
            ref int count)
        {
            List<UWObject> list = tile.ObjectsInTile;

            if (list.Count == 0)
                return false;

            foreach (UWObject obj in list.ToArray())
            {
                if (obj == null || !list.Contains(obj))
                    continue;

                if (Wanted(level, obj, type, source) && handler(tile, obj) && --count <= 0)
                    return true;
            }

            return false;
        }

        /// <summary>process_area's test of an object against the walk's type.</summary>
        private static bool Wanted(UWLevel level, UWObject obj, int type, int source)
        {
            if (type == Objects || type == All)
                return true;

            if (type != Critters || UWObjectIds.Major(obj.ID) != UWObjectIds.CreatureMajorClass)
                return false;

            return MobileIndexOf(level, obj) != source;
        }

        /// <summary>A creature's index in the level's mobile list (its Masterlist slot, as
        /// UWCritter.Index takes it); -1 when the level has no list or the object is not in it.</summary>
        public static int MobileIndexOf(UWLevel? level, UWObject obj)
        {
            return level != null ? level.Masterlist.IndexOf(obj) : -1;
        }

        /// <summary>
        /// DAMAGE_SQUARE (UnderworldExhumed SPELLS.C): a blast on a square strikes
        /// every object of the square's list in its order, each once, with no test of height, kind
        /// or place within the square - the creatures among them, and the player, whom the original
        /// keeps in his square's list (PHYSICS.C links him at its head with Obj_Add when he enters
        /// it; ours keeps him in no list, so the host strikes him first, player, when he stands
        /// there).
        ///
        /// What the blast itself puts on the square is not struck: damage_square takes each
        /// object's successor before it damages it, so a creature's remains or a bag's spilled
        /// contents are never reached - ours walks the list as it was before the first blow (a
        /// creature this blast kills drops its remains at once in ours, while the original lets it
        /// die over its death animation first). An object of that snapshot that has left the
        /// square meanwhile (destroyed, replaced by debris) is passed over.
        /// </summary>
        public static void DamageSquare(UWTile tile, Action player, Action<UWObject> strike)
        {
            UWObject[] lying = tile.ObjectsInTile.ToArray();

            player.Invoke();

            foreach (UWObject obj in lying)
            {
                if (obj == null || tile.ObjectsInTile?.Contains(obj) != true)
                    continue;

                strike(obj);
            }
        }
    }
}
