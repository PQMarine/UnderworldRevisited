using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
	/// <summary>
	/// THE MUSIC DIRECTORS (cleanup plan 2 phase B step 6, 2026-11-28): each game's director turns the shared events into
	/// its selector's calls as UWAudioService made them until then. Driven on a logging output and a host whose frame the
	/// check sets; the second game's run against its selector called directly the old way, the first game's against the
	/// selector's own numbers.
	/// </summary>
	public static partial class SelfChecks
	{
		/// <summary>A host whose frame the check sets.</summary>
		private sealed class FixedMusicHost : IUWMusicHost
		{
			public UWMusicFrame Value;

			public UWMusicFrame Frame => Value;
		}

		private static void fCheckMusicDirector()
		{
			Check.Group("Music directors: the shared events as the audio service called the selectors");

			Check.Str("the profiles make their games' directors",
				UWGameProfiles.Uw1.CreateMusicDirector(new LoggingMusicOutput(), new FixedMusicHost()).GetType().Name + " "
				+ UWGameProfiles.Uw2.CreateMusicDirector(new LoggingMusicOutput(), new FixedMusicHost()).GetType().Name,
				"UWMusicDirectorUw1 UWMusicDirectorUw2");

			// The first game: the requests as UWMusicSelector numbers them.
			LoggingMusicOutput lOOut = new LoggingMusicOutput();
			FixedMusicHost lOHost = new FixedMusicHost { Value = new UWMusicFrame { MusicEnabled = true, Level = 1 } };
			UWMusicDirectorUw1 lOUw1 = new UWMusicDirectorUw1(lOOut, lOHost);
			System.Text.StringBuilder lOSeen = new System.Text.StringBuilder();

			lOUw1.MainMenuShown();
			lOSeen.Append(lOUw1.NewTheme).Append(' ');
			lOUw1.SceneStarted(true);
			lOSeen.Append(lOUw1.NewTheme).Append(' ');
			lOUw1.LevelChanged(false);
			lOSeen.Append(lOUw1.NewTheme).Append(' ');
			lOUw1.MainMenuHidden();
			lOSeen.Append(fIsLevelTheme(lOUw1.NewTheme)).Append(' ');
			lOUw1.Request(UWMusicSelector.FanfareTheme);
			lOSeen.Append(lOUw1.NewTheme).Append(' ');
			lOUw1.SceneStarted(false);
			lOSeen.Append(fIsLevelTheme(lOUw1.NewTheme)).Append(' ');
			lOOut.IsPlaying = true;
			lOUw1.SceneStarted(false);
			lOSeen.Append(lOUw1.NewTheme);
			Check.Str("UW1: the menu's Introduction; the menu coming, a level change: nothing; the menu left, the scene without a piece: a "
				+ "level theme; a request; a piece playing at the scene's start: it ends first", lOSeen.ToString(), "1 1 1 True 9 True 0");

			// The second game: the director against its selector called directly, the old way, on the same steps.
			string lsDirector = fUw2MusicRun(true);
			string lsDirect = fUw2MusicRun(false);

			Check.Str("UW2: the director plays as the selector called directly (" + lsDirect + ")", lsDirector, lsDirect);
		}

		private static bool fIsLevelTheme(int piTheme)
		{
			return piTheme >= UWMusicSelector.FirstLevelTheme && piTheme <= UWMusicSelector.LastLevelTheme;
		}

		/// <summary>The menu, the session's first walking theme on level 9, the weapon drawn, a hurt, a level change in the world,
		/// the death theme, the music off and on again - what the output played and the themes after each step. The weapon put
		/// away picks a walking theme by chance: both runs on the same seed (the presentation's generator since G-f4c-2, the
		/// music being no rule).</summary>
		private static string fUw2MusicRun(bool pbDirector)
		{
			IUWRandom lIRandomBefore = UWRandom.Source;

			UWRandom.UseSeed(1234);
			UWGameSession.Current.PresentationRandom.Reseed(1234);

			try
			{
				return fUw2MusicSteps(pbDirector);
			}
			finally
			{
				UWRandom.Use(lIRandomBefore);
			}
		}

		private static string fUw2MusicSteps(bool pbDirector)
		{
			LoggingMusicOutput lOOut = new LoggingMusicOutput();
			FixedMusicHost lOHost = new FixedMusicHost();
			UWMusicDirectorUw2 lODirector = new UWMusicDirectorUw2(lOOut, lOHost);
			UWMusicSelectorUw2 lOSelector = new UWMusicSelectorUw2(lOOut);
			System.Text.StringBuilder lOSeen = new System.Text.StringBuilder();
			System.Func<int> lfCurrent = () => pbDirector ? lODirector.CurrentTheme : lOSelector.CurrentTheme;

			void fFrame(bool pbMenu, bool pbDrawn, int piLevel, float pfNow, bool pbMusic = true)
			{
				lOHost.Value = new UWMusicFrame
				{
					Now = pfNow, MusicEnabled = pbMusic, HasLoader = true, HasWorld = !pbMenu, WeaponDrawn = pbDrawn, MenuOpen = pbMenu,
					GameScreenUp = !pbMenu, Level = piLevel
				};
			}

			void fNote(string psStep)
			{
				lOSeen.Append(psStep).Append(':').Append(lOOut.Take()).Append('/').Append(lfCurrent()).Append(' ');
			}

			// The menu (MainMenuShown: RequestNow(1)).
			fFrame(true, false, 1, 0f);
			if (pbDirector) lODirector.MainMenuShown();
			else { lOSelector.SetNewMusic(UWMusicSelectorUw2.MenuTheme); lOSelector.ChangeMusicMaybe(false, false, 1, 0f); }
			fNote("menu");

			// The game screen's first walking theme, level 9, then a tick.
			fFrame(false, false, 9, 1f);
			if (pbDirector) { lODirector.Walking(UWMusicSelectorUw2.PickFirst); lODirector.Tick(); }
			else { lOSelector.SetRandomWalkingMusic(UWMusicSelectorUw2.PickFirst, 9); lOSelector.ChangeMusicMaybe(false, true, 9, 1f); }
			fNote("walk");

			// The weapon drawn, a tick.
			fFrame(false, true, 9, 2f);
			if (pbDirector) { lODirector.WeaponDrawn(true); lODirector.Tick(); }
			else { lOSelector.OnWeaponDrawn(); lOSelector.ChangeMusicMaybe(true, true, 9, 2f); }
			fNote("drawn");

			// Hurt to a tenth, a tick.
			fFrame(false, true, 9, 3f);
			if (pbDirector) { lODirector.PlayerDamaged(10, 100, false); lODirector.Tick(); }
			else
			{
				lOSelector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(10, 100));
				lOSelector.MarkCombat(3f);
				lOSelector.ChangeMusicMaybe(true, true, 9, 3f);
			}
			fNote("hurt");

			// Sheathed, a level change within the world (10), long after the fight.
			fFrame(false, false, 10, 30f);
			if (pbDirector) { lODirector.WeaponDrawn(false); lODirector.LevelChanged(false); lODirector.Tick(); }
			else
			{
				lOSelector.OnWeaponSheathed(10);
				lOSelector.SetRandomWalkingMusic(UWMusicSelectorUw2.PickKeep, 10);
				lOSelector.ChangeMusicMaybe(false, true, 10, 30f);
			}
			fNote("level");

			// The death theme at once.
			if (pbDirector) lODirector.Load(UWMusicSelectorUw2.DeathTheme);
			else lOSelector.LoadNewMusic(UWMusicSelectorUw2.DeathTheme);
			fNote("death");

			// The music off for a tick, then on again: turn_music.
			fFrame(false, false, 10, 31f, false);
			if (pbDirector) lODirector.Tick();
			fFrame(false, false, 10, 32f);
			if (pbDirector) lODirector.Tick();
			else lOSelector.TurnOn(10);
			fNote("on");

			return lOSeen.ToString().Trim();
		}
	}
}
