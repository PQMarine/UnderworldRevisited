#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF THE GROUND UNDER THE PLAYER WHERE THE GAMES PART: what UWSessionTerrain asks of the game - where the
    /// swim counter starts, whether entering the water puts the weapon away, the load the swim check weighs, what a lava
    /// hit does besides its damage, make_noise's footstep speed, strokes and ice sounds and whether the automap takes the
    /// level at all. The lava's damage and the drowning go through IUWWorldBlows.Damage in both games, the dragon skin boots
    /// are IUWMotionVariant.LavaSpares.
    /// </summary>
    public interface IUWTerrainVariant
    {
        /// <summary>Whether the record's swim counter is taken as it stands when the record is new to the session (UW1: only
        /// from a loaded save, a new character starts at 0; UW2: always).</summary>
        bool SwimCountFromRecord(UWPlayerStore record);

        /// <summary>The load the swim check weighs against the Swimming skill, -1 when there is nothing to weigh (UW1: the
        /// carried weight * 32 / the carrying capacity, both in tenth-stones as the display computes them; UW2: the
        /// record's running weight * 32 / max_weight, as the original reads it, -1 without the record).</summary>
        int SwimLoad(UWSessionPlayer player, DataImport? data);

        /// <summary>What a lava hit does besides its damage; true when the scroll has a line for it (UW1: nothing; UW2: the
        /// djinn's oily mud bakes on at its step 3, xclock 3 to 4, UWPlayerRecordUw2.MudBakesString).</summary>
        bool AfterLavaHit(UWPlayerStore record);

        /// <summary>Whether the automap and the band's exploration run on this 0-based level (UW1: not in the Void, which
        /// keeps its map empty and counts no exploration, see UWExplorationRules; UW2: everywhere).</summary>
        bool MapsLevel(UWRules rules, int levelIndex);    }

    /// <summary>
    /// The terrain facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWTerrainVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWTerrainFacts
    {
        public UWTerrainFacts(int footstepSpeed, bool swimStrokes, bool iceFootsteps, bool bobsViewInWater, bool tileMinimumLight,
            bool unlitLevelsWithoutCeiling)
        {
            FootstepSpeed = footstepSpeed;
            SwimStrokes = swimStrokes;
            IceFootsteps = iceFootsteps;
            BobsViewInWater = bobsViewInWater;
            TileMinimumLight = tileMinimumLight;
            UnlitLevelsWithoutCeiling = unlitLevelsWithoutCeiling;
        }

        /// <summary>make_noise's footstep needs a speed above this (UWPlayerNoiseRules; UW1: 0, the original's PN.speed != 0,
        /// uw1 motion/PLAYMOVE.C:467; UW2: 0x2F, uw2 motion/PLAYMOVE.C:476).</summary>
        public int FootstepSpeed { get; }

        /// <summary>Whether make_noise strokes while swimming (UW1: no, its water's sound is the rushing loop; UW2: every
        /// 15th call, 0x1A).</summary>
        public bool SwimStrokes { get; }

        /// <summary>Whether ice has footsteps of its own (UW1: no, plain floor 1 and 2 only; UW2: step_sfx's 0x2F, 0x30
        /// and 0x1D).</summary>
        public bool IceFootsteps { get; }

        /// <summary>Whether the view bobs in the water by the second game's rule (UWPlayerTerrain.UpdateViewBobUw2); the first game
        /// sets the view's water line over the feet instead.</summary>
        public bool BobsViewInWater { get; }

        /// <summary>Each square sets the level's minimum light from DL.DAT (the second game's change_GrSq, uw2 motion/PHYSICS.C:801-808).</summary>
        public bool TileMinimumLight { get; }

        /// <summary>Whether the levels drawn without lighting (UWDarknessUw2.IsUnlitLevel) have no ceiling either (UW2: process_grid,
        /// uw2 3d/GRIDDB.C:202-210; UW1: every level has one).</summary>
        public bool UnlitLevelsWithoutCeiling { get; }
    }

    /// <summary>The first game's ground.</summary>
    public sealed class UWTerrainVariantUw1 : IUWTerrainVariant
    {
        public bool SwimCountFromRecord(UWPlayerStore record) => record.FileUw1 != null;

        public int SwimLoad(UWSessionPlayer player, DataImport? data)
        {
            UWPlayerFile? file = data != null ? player.Record.FileUw1 : null;

            if (file == null || file.MaxWeight == 0)
                return 0;

            int carried = player.Inventory != null ? player.Inventory.GetCarriedTenthStones() : 0;

            return (Math.Max(0, carried) << 5) / file.MaxWeight;
        }

        public bool AfterLavaHit(UWPlayerStore record) => false;

        public bool MapsLevel(UWRules rules, int levelIndex) => levelIndex != rules.Levels.Void;

        /// <summary>This game's UWTerrainFacts.</summary>
        public static readonly UWTerrainFacts Facts = new UWTerrainFacts(
            footstepSpeed: 0,
            swimStrokes: false,
            iceFootsteps: false,
            bobsViewInWater: false,
            tileMinimumLight: false,
            unlitLevelsWithoutCeiling: false);
    }

    /// <summary>The second game's ground.</summary>
    public sealed class UWTerrainVariantUw2 : IUWTerrainVariant
    {
        public bool SwimCountFromRecord(UWPlayerStore record) => true;

        public int SwimLoad(UWSessionPlayer player, DataImport? data)
        {
            UWPlayerRecordUw2? file = player.Record.FileUw2;

            if (file == null)
                return -1;

            int max = file.MaxWeight;

            return max > 0 ? (file.Weight << 5) / max : 0;
        }

        public bool AfterLavaHit(UWPlayerStore record)
        {
            UWPlayerRecordUw2? file = record.FileUw2;

            if (file == null || file.XClock(UWPlayerRecordUw2.DjinnClock) != UWPlayerRecordUw2.DjinnMudOnStage)
                return false;

            file.SetXClock(UWPlayerRecordUw2.DjinnClock, UWPlayerRecordUw2.DjinnMudBakedStage);

            return true;
        }

        public bool MapsLevel(UWRules rules, int levelIndex) => true;

        /// <summary>This game's UWTerrainFacts.</summary>
        public static readonly UWTerrainFacts Facts = new UWTerrainFacts(
            footstepSpeed: 0x2F,
            swimStrokes: true,
            iceFootsteps: true,
            bobsViewInWater: true,
            tileMinimumLight: true,
            unlitLevelsWithoutCeiling: true);
    }
}
