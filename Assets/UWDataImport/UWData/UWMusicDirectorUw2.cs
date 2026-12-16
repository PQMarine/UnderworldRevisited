namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S MUSIC DIRECTOR (phase B step 6, 2026-11-28): the events onto UWMusicSelectorUw2, and the
	/// per-frame logic UWAudioService held until then (UW2 plan phase 5 parts A and B). Its own entries (RequestNow,
	/// Walking, Load) are the second game's screens' and rules'.
	/// </summary>
	public sealed class UWMusicDirectorUw2 : IUWMusicDirector
	{
		private readonly IUWMusicHost mIHost;

		private readonly UWMusicSelectorUw2 mOSelector;

		/// <summary>The music was off on the last frame (turn_music: switched on again, it starts anew).</summary>
		private bool mbMusicOff;

		public UWMusicDirectorUw2(IUWMusicOutput pIOutput, IUWMusicHost pIHost)
		{
			mIHost = pIHost;
			mOSelector = new UWMusicSelectorUw2(pIOutput);
		}

		public int CurrentTheme => mOSelector.CurrentTheme;

		public int NewTheme => mOSelector.NewTheme;

		/// <summary>Nothing: the second game's selector was never reset at a scene's start (as until phase B step 6; not
		/// compared with the original).</summary>
		public void Reset()
		{
		}

		/// <summary>set_new_music: a theme asked for, taken by the next change_music_maybe.</summary>
		public void Request(int piTheme)
		{
			mOSelector.SetNewMusic(piTheme);
		}

		public void MarkCombat()
		{
			mOSelector.MarkCombat(mIHost.Frame.Now);
		}

		/// <summary>pick_fightmode, punt_fightmode (UWSessionControllerUw2.Current.Command).</summary>
		public void WeaponDrawn(bool pbDrawn)
		{
			if (pbDrawn)
				mOSelector.OnWeaponDrawn();
			else
				mOSelector.OnWeaponSheathed(mIHost.Frame.Level);
		}

		/// <summary>damage_critter with the player hit by someone (AI.C:1522; UW2 plan phase 5 part B): the danger theme
		/// below a quarter of the hit points, else the combat theme, and the combat timer. Who hit him does not
		/// matter.</summary>
		public void PlayerDamaged(int piCurrentHealth, int piMaxHealth, bool pbByPlayer)
		{
			mOSelector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(piCurrentHealth, piMaxHealth));
			mOSelector.MarkCombat(mIHost.Frame.Now);
		}

		/// <summary>Nothing: the second game's first theme comes with its game screen (UWWorldViewUw2, real_start) or the
		/// menu's.</summary>
		public void SceneStarted(bool pbMenuComes)
		{
		}

		/// <summary>The level's load, the weapon sheathed: the world's walking theme, kept within a world (GAMEWRAP.C:457,
		/// set_random_walking_music(-2); UW2 plan phase 5 part A).</summary>
		public void LevelChanged(bool pbFightDrawn)
		{
			if (!pbFightDrawn)
				Walking(UWMusicSelectorUw2.PickKeep);
		}

		/// <summary>The menu's theme 1, followed by 10 while the menu waits (MAINMENU.C:147, :297).</summary>
		public void MainMenuShown()
		{
			RequestNow(UWMusicSelectorUw2.MenuTheme);
		}

		/// <summary>Nothing: the game screen brings the first walking theme (UWWorldViewUw2).</summary>
		public void MainMenuHidden()
		{
		}

		/// <summary>
		/// EVERY FRAME (UW2 plan phase 5 part A): with the music off nothing changes (music_on), switched on it starts again
		/// (turn_music). The screens that loop on their own - the menu and the creation (MAINMENU.C:297, CHARGEN.C:467), a
		/// conversation (CONVERSE.C:335), the map (AUTOMAP.C:818) - let a piece over start again, loop_music_maybe; the
		/// session keeps the right theme, change_music_maybe (INTERACT.C:115, from the main loop).
		/// </summary>
		public void Tick()
		{
			UWMusicFrame lOFrame = mIHost.Frame;

			if (!lOFrame.MusicEnabled)
			{
				mbMusicOff = true;
				return;
			}

			if (mbMusicOff)
			{
				mbMusicOff = false;

				if (mOSelector.CurrentTheme != 0 || lOFrame.GameScreenUp)
				{
					mOSelector.TurnOn(lOFrame.Level);
					return;
				}
			}

			// A cutscene keeps the music with change_music_maybe (anm_sound, CUTS.C), off the game screen.
			if (lOFrame.CutscenePlaying)
			{
				mOSelector.ChangeMusicMaybe(false, false, lOFrame.Level, lOFrame.Now);

				return;
			}

			if (lOFrame.MenuOpen || lOFrame.ConversationOpen || lOFrame.MapOpen || !lOFrame.GameScreenUp)
				mOSelector.LoopMusicMaybe();
			else
				mOSelector.ChangeMusicMaybe(lOFrame.WeaponDrawn, true, lOFrame.Level, lOFrame.Now);
		}

		// ------------------------------------------------- The second game's own

		/// <summary>set_new_music then change_music_maybe at once, as the screens ask (the menu's theme, MAINMENU.C:147;
		/// the armed theme on leaving the map, AUTOMAP.C:233).</summary>
		public void RequestNow(int piTheme)
		{
			mOSelector.SetNewMusic(piTheme);
			fChangeNow();
		}

		/// <summary>set_random_walking_music (UWMusicSelectorUw2.PickFirst, PickRandom, PickKeep); pbNow runs
		/// change_music_maybe at once, as on entering a conversation, the map or sleep (CONVERSE.C:172, AUTOMAP.C:102,
		/// SKILLS.C:452).</summary>
		public void Walking(int piPick, bool pbNow = false)
		{
			mOSelector.SetRandomWalkingMusic(piPick, mIHost.Frame.Level);

			if (pbNow)
				fChangeNow();
		}

		/// <summary>load_new_music: a theme at once, past the victory theme (the death theme, SKILLS.C:843).</summary>
		public void Load(int piTheme)
		{
			if (mIHost.Frame.MusicEnabled)
				mOSelector.LoadNewMusic(piTheme);
		}

		private void fChangeNow()
		{
			UWMusicFrame lOFrame = mIHost.Frame;

			if (lOFrame.MusicEnabled)
				mOSelector.ChangeMusicMaybe(lOFrame.WeaponDrawn, !lOFrame.MenuOpen && !lOFrame.ConversationOpen && !lOFrame.MapOpen,
					lOFrame.Level, lOFrame.Now);
		}
	}
}
