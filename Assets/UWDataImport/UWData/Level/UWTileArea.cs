#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Which tile a creature counts as standing on in a search.
    ///
    /// WHY TWO: the record keeps the tile the motion core moved the creature to, the body (the
    /// picture's transform) trails it by up to a step (UWCritterRemains). The searches decide by
    /// different ones, and each keeps its own: the theft and trespass
    /// witnesses and the creation trap's crowding count ask the body's tile, the sleep and
    /// Detect Monsters the record's.
    /// </summary>
    public enum UWCreatureTile
    {
        /// <summary>The record's tile (UWNpc.RecordTileX/RecordTileY), where the original keeps it.</summary>
        Record,

        /// <summary>The body's tile (UWCreatureRef.BodyTile): the record's for a creature with its own data
        /// (UWWorld.RefOf), so the same as Record for every creature of the level; the transform's (the gliding picture's)
        /// for a creature without data.</summary>
        Body
    }

    /// <summary>
    /// A box of tiles for a creature search, with the tile measure it is meant for.
    /// Every area our creature searches use is such a box around a centre, or the
    /// whole level: the theft and trespass witnesses (seven back, eight forward), the creation
    /// trap's crowding (the trap's own back and forward), the sleep's gronk_area (radius back,
    /// radius + 1 forward, UWSleepRules.AreaAround). None measures Manhattan or Euclidean distance;
    /// a reach that does (the ambush's WithinAmbushReach, Detect Monsters' range) stays in its rule
    /// and runs over what the search found.
    /// </summary>
    public readonly struct UWTileArea
    {
        /// <summary>Every creature of the level, whatever its tile - also one without a record.</summary>
        public static readonly UWTileArea WholeLevel =
            new UWTileArea(int.MinValue, int.MinValue, int.MaxValue, int.MaxValue, UWCreatureTile.Record, true);

        /// <summary>The westmost tile column inside, inclusive.</summary>
        public readonly int MinX;

        /// <summary>The southmost tile row inside, inclusive.</summary>
        public readonly int MinY;

        /// <summary>The eastmost tile column inside, inclusive.</summary>
        public readonly int MaxX;

        /// <summary>The northmost tile row inside, inclusive.</summary>
        public readonly int MaxY;

        /// <summary>Which of a creature's tiles has to lie inside.</summary>
        public readonly UWCreatureTile Measure;

        /// <summary>No tile test at all (WholeLevel).</summary>
        public readonly bool IsWholeLevel;

        private UWTileArea(int minX, int minY, int maxX, int maxY, UWCreatureTile measure, bool wholeLevel)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
            Measure = measure;
            IsWholeLevel = wholeLevel;
        }

        /// <summary>The tiles from tilesBack below to tilesForward above the centre, on both axes
        /// - the old searches' "delta &gt;= -back and delta &lt;= forward" on x and y.</summary>
        public static UWTileArea Around(UWTilePos centre, int tilesBack, int tilesForward, UWCreatureTile measure)
        {
            return new UWTileArea(centre.X - tilesBack, centre.Y - tilesBack,
                centre.X + tilesForward, centre.Y + tilesForward, measure, false);
        }

        /// <summary>Whether the tile lies inside; always for the whole level.</summary>
        public bool Contains(UWTilePos tile)
        {
            return IsWholeLevel
                || (tile.X >= MinX && tile.X <= MaxX && tile.Y >= MinY && tile.Y <= MaxY);
        }

        public override string ToString()
        {
            return IsWholeLevel ? "whole level" : MinX + "/" + MinY + ".." + MaxX + "/" + MaxY + " by " + Measure;
        }
    }
}
