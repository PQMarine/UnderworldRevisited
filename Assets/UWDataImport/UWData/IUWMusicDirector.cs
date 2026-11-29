namespace UWDataImport.UWData
{
	/// <summary>
	/// ONE MUSIC DIRECTOR (cleanup plan 2 phase B step 6, 2026-11-28): what the code both games share tells the music, in
	/// events, and the game's own director turns it into its theme logic (UWMusicDirectorUw1 over UWMusicSelector,
	/// UWMusicDirectorUw2 over UWMusicSelectorUw2). The game's profile makes it (IUWGameProfile.CreateMusicDirector).
	/// Until then UWAudioService held both selectors and asked "is the sound the second game's?" in each of its music
	/// entries. A game's own screens and rules call the events of their own director as well (UWAudioService.MusicUw1,
	/// MusicUw2), the ones only that game has among them.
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
		void Request(int piTheme);

		/// <summary>A blow was struck: the combat theme holds.</summary>
		void MarkCombat();

		/// <summary>The weapon drawn or put away.</summary>
		void WeaponDrawn(bool pbDrawn);

		/// <summary>The player was hurt by someone; pbByPlayer when by his own missile.</summary>
		void PlayerDamaged(int piCurrentHealth, int piMaxHealth, bool pbByPlayer);

		/// <summary>The level loader's start with the game's data (UWLevelLoader after UWAudioService.Init); pbMenuComes
		/// when the main menu shows next and brings its own theme.</summary>
		void SceneStarted(bool pbMenuComes);

		/// <summary>The player came to another level; pbFightDrawn with the weapon drawn.</summary>
		void LevelChanged(bool pbFightDrawn);

		/// <summary>The main menu shows.</summary>
		void MainMenuShown();

		/// <summary>The main menu is left for the game.</summary>
		void MainMenuHidden();

		/// <summary>Every frame: the request against what plays.</summary>
		void Tick();
	}

	/// <summary>What the directors read of the game around them, from the engine side (UWAudioService). Both games'
	/// facts in one frame: a director reads the ones its game has, the service does not ask which game runs.</summary>
	public interface IUWMusicHost
	{
		UWMusicFrame Frame { get; }
	}

	/// <summary>One look at the game for the music.</summary>
	public struct UWMusicFrame
	{
		/// <summary>The game time in seconds (the combat timers).</summary>
		public float Now;

		/// <summary>The music switched on.</summary>
		public bool MusicEnabled;

		/// <summary>A level loader is there (a scene with the game), and whether it holds a world.</summary>
		public bool HasLoader;

		public bool HasWorld;

		/// <summary>The weapon drawn: the first game's combat mode, the second game's fight command with its world view.</summary>
		public bool WeaponDrawn;

		/// <summary>The main menu, a conversation, the map is open (either game's screen).</summary>
		public bool MenuOpen;

		public bool ConversationOpen;

		public bool MapOpen;

		/// <summary>Outside the world: the first game's sleep, death, ending (UWGameClock.IsOutsideTheWorld).</summary>
		public bool OutsideWorld;

		/// <summary>A cutscene plays.</summary>
		public bool CutscenePlaying;

		/// <summary>The second game's game screen with its world view stands.</summary>
		public bool GameScreenUp;

		/// <summary>The level the player is on, 1-based (1 without a world).</summary>
		public int Level;
	}
}
