#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TELEPORT TRAP, as Underworld
    /// Exhumed's matched sources have it: UseTrap's TRAP_TELEPORT (uw2 event/TRIGGER.C:309-322) takes the
    /// target tile from quality and owner and the level from the height (1 to 80; 0 or the level the
    /// player is on keeps him there), and from the fine x a setup word: bit 0 arrives near the ceiling
    /// and falling, bit 1 sets a heading (the trap's eighth + 8, shifted by 2), bit 2 stops the automap
    /// (UWAutomapStateUw2.StopByTrap). do_teleport (event/WORLDEV.C:180) records the target; new_player_pos (game/UWEDIT.C:466)
    /// changes the level, finds a free tile near the target strictly then loosely (find_good_x_and_y) and
    /// sets the player up there, turned to the heading when the word carries one.
    /// The target is both games' (UWTravelTarget); a trap's move fades (NewPlyFade 3).
    /// </summary>
    public static class UWTeleportUw2
    {
        /// <summary>The teleport trap's item, the same in both games (0x180 + TRAP_TELEPORT).</summary>
        public const int TrapId = 0x181;

        /// <summary>The fine x's bits.</summary>
        public const int FallsBit = 1;

        public const int HeadingBit = 2;

        public const int AutomapOffBit = 4;

        /// <summary>The setup word's flag for a heading (bit 5, from the eighth + 8 shifted by 2).</summary>
        public const int HeadingWordFlag = 0x20;

        /// <summary>The target of a teleport trap record.</summary>
        public static UWTravelTarget Decode(UWObject trap)
        {
            int fine = trap.XPos;
            int word = fine & FallsBit;

            if ((fine & HeadingBit) != 0)
                word |= (trap.Heading + 8) << 2;

            return new UWTravelTarget
            {
                Fade = true,
                Level = trap.ZPos,
                TileX = trap.Quality,
                TileY = trap.Owner,
                Falls = (word & FallsBit) != 0,
                HasHeading = (word & HeadingWordFlag) != 0,
                Heading = ((word & ~0x23) << 11) & 0xFFFF,
                AutomapOff = (fine & AutomapOffBit) != 0
            };
        }

        /// <summary>A target from a level, a square and the setup word as do_teleport receives it in trap_teleport_data (bit 0
        /// the fall, bit 5 with bits 2-4 the heading) - the blackrock gem's worlds.</summary>
        public static UWTravelTarget FromWord(int level, int tileX, int tileY, int word)
        {
            return new UWTravelTarget
            {
                Fade = true,
                Level = level,
                TileX = tileX,
                TileY = tileY,
                Falls = (word & FallsBit) != 0,
                HasHeading = (word & HeadingWordFlag) != 0,
                Heading = ((word & ~0x23) << 11) & 0xFFFF,
                AutomapOff = false
            };
        }

        /// <summary>The level the target takes the player to: its own, or currentLevel for 0.</summary>
        public static int LevelOf(UWTravelTarget target, int currentLevel)
        {
            return target.LevelFrom(currentLevel);
        }
    }
}
