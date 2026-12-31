#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The running world as the rules and their hosts see it, engine-free: the data, the level and its tiles, the way to
    /// the presentation and to the player's body, the travel - and the world's roles, each an interface of its own: the
    /// doors, the objects, the creatures and the blows. A rule that needs one role takes that role, not the world.
    ///
    /// The rules take the world themselves where a host would only forward to it (the sleep, the shrine, the special
    /// deaths); the hosts keep only what belongs to one firing, one cast or one conversation. The one implementation is
    /// the session's core world (UWLevelWorld); the self-check has FakeWorld.
    /// </summary>
    public interface IUWWorld
    {
        /// <summary>The loaded installation; null before it is loaded.</summary>
        DataImport? Data { get; }

        /// <summary>The running game: its rule set, random source, flags and clocks - the rules that hold a world read it
        /// here.</summary>
        UWGameSession Session { get; }

        /// <summary>The level the player is on; null without data.</summary>
        UWLevel? Level { get; }

        /// <summary>
        /// The dungeon level, 0-based. The hosts that may stand without a world (a test, the main menu before a game) each
        /// answer their own way, and the rules behind them rely on it: the trap rules 0-based, 0 without a world; the
        /// player's host 0-based, -1 without one; the conversations' dungeon_level 1-based, 1 without one; the shrine's
        /// quest mantras 1-based, 0 without one - as PLAYER.DAT 0x5C keeps it.
        /// </summary>
        int LevelIndex { get; }

        int LevelCount { get; }

        /// <summary>The tile questions of the current level (UWTileQueries, rebuilt with the
        /// level).</summary>
        UWTileQueries Tiles { get; }

        /// <summary>Messages, sounds, effects, shake, flash, cutscenes.</summary>
        IUWPresentation Presentation { get; }

        /// <summary>The player's body: where it stands and looks.</summary>
        IUWPlayerAvatar Player { get; }

        /// <summary>THE PLAYER'S MOVE TO ANOTHER PLACE, the one entry of both games (do_teleport, core
        /// UWLevelTravel.Request): on the level the player is on the target must have room by the strict search, else
        /// nothing happens and the answer is false; the move is recorded and made at the next tick's start
        /// (new_player_pos), or at once when the target says so.</summary>
        bool Travel(UWTravelTarget target);

        /// <summary>The doors of the level: the night closes them, the door trap and gronk_door move
        /// them.</summary>
        IUWDoors Doors { get; }

        /// <summary>The objects of the level: out of it, into it, hidden, drawn again, whether one fits.</summary>
        IUWWorldObjects Objects { get; }

        /// <summary>The creatures of the level: the search, what is done to a found one, the time that passes.</summary>
        IUWWorldCreatures Creatures { get; }

        /// <summary>Where blows land: on the player, a creature, an object or a thing in flight.</summary>
        IUWWorldBlows Blows { get; }
    }
}
