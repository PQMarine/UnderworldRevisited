namespace UWDataImport.UWData
{
	/// <summary>
	/// THE MUSIC'S CHANGE MACHINE, BOTH GAMES' (cleanup plan 2 phase B step 11, cluster 6, 2026-11-29): change_music_maybe of
	/// uw1 and uw2 sound/SOUND.C, the same routine in both - until then UWMusicSelector.Refresh (the first game's, from the
	/// reference, shaped to the original since) and UWMusicSelectorUw2.ChangeMusicMaybe each carried it. Every frame: a
	/// theme the game holds plays to its end; ten seconds after the last combat a combat theme gives way to the armed theme
	/// (the weapon drawn) or a walking one; a request starts at once, but one combat theme replaces another at most every
	/// eight seconds (a refused one counts as a change); with no request and the piece over, the game's own rule picks
	/// what follows (OnPieceOver).
	///
	/// THE GAME'S PART is the subclass's: which themes are held, which are combat, the armed theme, how a walking theme is
	/// picked, and what follows a piece. The time is the host's, in seconds (GAME_TIME counts 1/256 s: 0xA00 and 0x800
	/// are ten and eight).
	/// </summary>
	public abstract class UWMusicMachine
	{
		/// <summary>0xA00 ticks after the last combat a combat theme gives way.</summary>
		public const float CombatTimeout = 10f;

		/// <summary>0x800 ticks between two combat themes.</summary>
		public const float CombatChangeMinimum = 8f;

		protected readonly IUWMusicOutput Output;

		protected UWMusicMachine(IUWMusicOutput pIOutput)
		{
			Output = pIOutput;
		}

		/// <summary>curmusic: the theme loaded.</summary>
		public int CurrentTheme { get; protected set; }

		/// <summary>newmusic: the theme wanted next, 0 for none.</summary>
		public int NewTheme { get; protected set; }

		/// <summary>lastcombattime: the last combat.</summary>
		protected float LastCombat = -1000f;

		/// <summary>theme_changed: when a combat theme last began.</summary>
		protected float ThemeChanged;

		/// <summary>A theme that plays to its end whatever is asked (the first game's victory and fleeing, the second
		/// game's victory).</summary>
		protected abstract bool HoldsWhilePlaying(int piTheme);

		protected abstract bool IsCombatTheme(int piTheme);

		/// <summary>MUSIC_ARMED.</summary>
		protected abstract int ArmedThemeId { get; }

		/// <summary>A walking theme asked for next (the first game's three level themes, the second game's world's).</summary>
		protected abstract void PickWalking(int piLevel);

		/// <summary>The piece is over and nothing new is asked: the game's rule for what follows, loaded.</summary>
		protected abstract void OnPieceOver(bool pbDrawn, bool pbGameScreen, int piLevel, float pfNow);

		/// <summary>load_new_music with start: the theme from its beginning, the request cleared.</summary>
		protected void Load(int piTheme)
		{
			CurrentTheme = piTheme;
			NewTheme = 0;

			if (piTheme <= 0)
				Output.Stop();
			else
				Output.Play(piTheme);
		}

		/// <summary>change_music_maybe: see the class.</summary>
		/// <param name="pbDrawn">player->drawn.</param>
		/// <param name="pbGameScreen">scrmode 1, the 3D view.</param>
		protected void ChangeMusicMaybe(bool pbDrawn, bool pbGameScreen, int piLevel, float pfNow)
		{
			if (Output == null || !Output.IsReady)
				return;

			if (HoldsWhilePlaying(CurrentTheme) && Output.IsPlaying)
				return;

			if (IsCombatTheme(CurrentTheme) && pfNow > LastCombat + CombatTimeout)
			{
				if (pbDrawn)
					NewTheme = ArmedThemeId;
				else
					PickWalking(piLevel);
			}

			if (NewTheme != 0 && NewTheme != CurrentTheme)
			{
				if (IsCombatTheme(CurrentTheme) && IsCombatTheme(NewTheme))
				{
					if (pfNow > ThemeChanged + CombatChangeMinimum)
					{
						Load(NewTheme);
						ThemeChanged = pfNow;
					}
					else
						NewTheme = CurrentTheme;
				}
				else
					Load(NewTheme);

				// After a load the request is 0; only a refused combat change leaves one here.
				if (IsCombatTheme(NewTheme))
					ThemeChanged = pfNow;
			}
			else if (!Output.IsPlaying)
				OnPieceOver(pbDrawn, pbGameScreen, piLevel, pfNow);
		}
	}
}
