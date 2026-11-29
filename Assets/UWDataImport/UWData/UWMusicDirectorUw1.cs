namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S MUSIC DIRECTOR (phase B step 6, 2026-11-28): the events onto UWMusicSelector, as UWAudioService
	/// called it until then. Its own entries (LetPieceEnd, PickLevelTheme, ResumeAfterInterruption) are the first game's
	/// screens' (the map, the conversation, the combat mode's end).
	/// </summary>
	public sealed class UWMusicDirectorUw1 : IUWMusicDirector
	{
		private readonly IUWMusicOutput mIOutput;

		private readonly IUWMusicHost mIHost;

		private readonly UWMusicSelector mOSelector;

		public UWMusicDirectorUw1(IUWMusicOutput pIOutput, IUWMusicHost pIHost)
		{
			mIOutput = pIOutput;
			mIHost = pIHost;
			mOSelector = new UWMusicSelector(pIOutput);
		}

		public int CurrentTheme => mOSelector.CurrentTheme;

		public int NewTheme => mOSelector.NewTheme;

		public void Reset()
		{
			mOSelector.Reset();
		}

		/// <summary>UWMusicSelector.ChangeTheme: not during the fanfare.</summary>
		public void Request(int piTheme)
		{
			mOSelector.ChangeTheme(piTheme);
		}

		public void MarkCombat()
		{
			mOSelector.MarkCombat(mIHost.Frame.Now);
		}

		/// <summary>Drawn: UWMusicSelector.OnWeaponDrawn; put away: OnCombatModeLeft.</summary>
		public void WeaponDrawn(bool pbDrawn)
		{
			if (pbDrawn)
				mOSelector.OnWeaponDrawn();
			else
				mOSelector.OnCombatModeLeft();
		}

		/// <summary>UWMusicSelector.OnPlayerDamaged: the undecided or the losing combat theme, the winning one when his own
		/// missile hit him.</summary>
		public void PlayerDamaged(int piCurrentHealth, int piMaxHealth, bool pbByPlayer)
		{
			mOSelector.OnPlayerDamaged(piCurrentHealth, piMaxHealth, mIHost.Frame.Now, pbByPlayer);
		}

		/// <summary>The level theme starts right away - unless the main menu comes (it brings its own) or a piece from the
		/// previous scene still plays: that one plays to its end, then a level theme follows (GitHub issue 34: the menu's
		/// request stayed and the piece looped).</summary>
		public void SceneStarted(bool pbMenuComes)
		{
			if (pbMenuComes)
				return;

			if (mIOutput != null && mIOutput.IsPlaying)
				mOSelector.LetPieceEnd();
			else
				mOSelector.PickLevelTheme();
		}

		/// <summary>Nothing: the first game's level themes run on over a level change.</summary>
		public void LevelChanged(bool pbFightDrawn)
		{
		}

		/// <summary>The menu plays "Introduction" (the reference: main.cs, LoadXMI(IntroTheme)).</summary>
		public void MainMenuShown()
		{
			mOSelector.ChangeTheme(UWMusicSelector.IntroTheme);
		}

		public void MainMenuHidden()
		{
			mOSelector.PickLevelTheme();
		}

		/// <summary>
		/// Without a world nothing starts by itself until a theme has been asked for: at the start the selector took the
		/// silence for a piece that had ended and played a level theme for the second until the main menu asked for its own
		/// (per user, 2026-10-08). The piece's end counts on the 3D view only (scrmode 1, K26): not the map, not a
		/// conversation, not outside the world.
		/// </summary>
		public void Tick()
		{
			UWMusicFrame lOFrame = mIHost.Frame;

			if (lOFrame.HasLoader && !lOFrame.HasWorld && mOSelector.CurrentTheme == 0 && mOSelector.NewTheme == 0)
				return;

			mOSelector.OnGameView = lOFrame.HasWorld && !lOFrame.ConversationOpen && !lOFrame.MapOpen && !lOFrame.OutsideWorld;
			mOSelector.Refresh(lOFrame.WeaponDrawn, lOFrame.Now);
		}

		// ------------------------------------------------- The first game's own

		/// <summary>The piece playing ends, then a level theme (UWMusicSelector.LetPieceEnd).</summary>
		public void LetPieceEnd()
		{
			mOSelector.LetPieceEnd();
		}

		/// <summary>One of the three level themes, at random.</summary>
		public void PickLevelTheme()
		{
			mOSelector.PickLevelTheme();
		}

		/// <summary>After the map, a conversation or the weapon put away: Armed with a drawn weapon, otherwise a level
		/// theme.</summary>
		public void ResumeAfterInterruption(bool pbWeaponDrawn)
		{
			mOSelector.ResumeAfterInterruption(pbWeaponDrawn);
		}
	}
}
