#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE MUSIC DIRECTOR: what the code both games share tells the music, in
    /// events, and the game's own director turns it into its theme logic (UWMusicDirectorUw1 over
    /// UWMusicSelector, UWMusicDirectorUw2 over UWMusicSelectorUw2). The game's profile makes it
    /// (IUWGameProfile.CreateMusicDirector). A game's own screens and rules call the events of their own
    /// director as well (UWAudioService.MusicUw1, MusicUw2), the ones only that game has among them.
    /// </summary>
    public interface IUWMusicDirector
    {
        /// <summary>The theme playing (get_current_music).</summary>
        int CurrentTheme { get; }

        /// <summary>The theme asked for, taken by the next tick.</summary>
        int NewTheme { get; }

        /// <summary>A scene's start with the game's data (UWAudioService.Init).</summary>
        void Reset();

        /// <summary>A theme by the game's own number: the rules' port (the night's theme, the creatures' combat themes),
        /// the first game's cutscenes.</summary>
        void Request(int theme);

        /// <summary>A theme at once (load_new_music); the first game's director has one way to ask for a theme.</summary>
        void Load(int theme);

        /// <summary>A blow was struck: the combat theme holds.</summary>
        void MarkCombat();

        /// <summary>The fight mode changed.</summary>
        void FightChanged(UWFightChange change);

        /// <summary>The player was hurt by someone; byPlayer when by his own missile.</summary>
        void PlayerDamaged(int currentHealth, int maxHealth, bool byPlayer);

        /// <summary>The player came to another level; fightDrawn with the weapon drawn.</summary>
        void LevelChanged(bool fightDrawn);

        /// <summary>The main menu shows.</summary>
        void MainMenuShown();

        /// <summary>The main menu is left for the game.</summary>
        void MainMenuHidden();

        /// <summary>Every frame: the request against what plays.</summary>
        void Tick();
    }

    /// <summary>How the fight mode changed: the music answers each way in its own manner, in both games alike.</summary>
    public enum UWFightChange
    {
        /// <summary>The weapon drawn: the armed theme, unless combat music plays.</summary>
        Drawn,

        /// <summary>Sheathed by a command icon or its key (deal_with_icons): a walking theme only if the armed one plays,
        /// combat music goes on.</summary>
        Sheathed,

        /// <summary>Put away by the weapon hand, the water or the jail (punt_fightmode): a walking theme whatever
        /// plays.</summary>
        PutAway
    }

    /// <summary>What the directors read of the game around them, from the engine side (UWAudioService). Both games'
    /// facts in one frame: a director reads the ones its game has, the service does not ask which game runs.</summary>
    public interface IUWMusicFramePort
    {
        UWMusicFrame Frame { get; }

        /// <summary>The running session's presentation generator, for the walking themes.</summary>
        IUWRandom Random { get; }
    }

    /// <summary>One look at the game for the music.</summary>
    public struct UWMusicFrame
    {
        /// <summary>The game time in seconds (the combat timers).</summary>
        public float Now;

        /// <summary>The music switched on.</summary>
        public bool MusicEnabled;

        /// <summary>A scene of the game is there, and whether it holds a world.</summary>
        public bool HasScene;

        public bool HasWorld;

        /// <summary>The weapon drawn: the first game's combat mode, the second game's fight command with its world view.</summary>
        public bool WeaponDrawn;

        /// <summary>The main menu, a conversation, the map is open (either game's screen).</summary>
        public bool MenuOpen;

        public bool ConversationOpen;

        public bool MapOpen;

        /// <summary>Outside the world: the first game's sleep, death, ending (UWClockHolds.IsOutsideTheWorld).</summary>
        public bool OutsideWorld;

        /// <summary>A cutscene plays.</summary>
        public bool CutscenePlaying;

        /// <summary>The second game's game screen with its world view stands.</summary>
        public bool GameScreenUp;

        /// <summary>The level the player is on, 1-based (1 without a world).</summary>
        public int Level;
    }
}
