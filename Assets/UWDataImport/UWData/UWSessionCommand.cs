using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE COMMAND MODE (RightButtonThing; cleanup plan 2 G-f3e-4b, D175 (a)): which icon of the bar is lit - none, talk,
	/// get, look, use, or the fight, which is the drawn weapon - one session fact for both games. Until this step the first
	/// game kept it in Interaction (CommandMode beside IsCombatModeActive) and the second game in UWSessionControllerUw2
	/// (its own CommandEnum).
	///
	/// THE ORIGINAL (uw1 and uw2 ui/INTERACT.C, the same routines): deal_with_icons - a click on an icon (not options, which
	/// opens its panel) sheathes the weapon, then the lit icon goes dark and the mode returns to the default, or the old
	/// one goes dark and the clicked one is lit; the fight is refused while swimming (motion_state bit 0), in the second
	/// game also paralysed or asleep in the Void (IUWPlayerVariant.RefusesFight), and then NO icon stays lit.
	/// pick_fightmode (a rule or the weapon hand) draws the weapon unless it is drawn or the player swims; punt_fightmode
	/// puts it away and the mode returns to the default; toggle_fightmode, the weapon hand's click, is one or the other.
	/// The drawn weapon is the session player's record bit (UWSessionPlayer.IsWeaponDrawn, DrawWeapon): Mode reads Fight
	/// from it, so a load or a rule that puts the weapon away is the mode at once; the other icons are kept here. What the
	/// icons, the pointer, the music and the fight's state make of a change is the game's (Changed).
	/// </summary>
	public sealed class UWSessionCommand
	{
		private readonly UWGameSession mOSession;

		public UWSessionCommand(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>The lit icon other than the fight.</summary>
		private UWCommandMode meIcon = UWCommandMode.None;

		/// <summary>The lit icon; Fight is the drawn weapon (the record's bit).</summary>
		public UWCommandMode Mode => IsFight ? UWCommandMode.Fight : meIcon;

		/// <summary>The mode changed; the argument is the mode before.</summary>
		public event Action<UWCommandMode> Changed;

		public bool IsFight => mOSession.PlayerState != null && mOSession.PlayerState.IsWeaponDrawn;

		/// <summary>Look, get and use turn the pointer into the red X (force_mouse_cursor for 1, 3 and 4).</summary>
		public bool ShowsRedX => Mode == UWCommandMode.Look || Mode == UWCommandMode.Get || Mode == UWCommandMode.Use;

		/// <summary>The player swims (motion_state bit 0): no weapon is drawn.</summary>
		public bool IsSwimming => mOSession.Terrain.IsSwimming;

		/// <summary>The fight icon is refused: swimming, or the game's own refusal.</summary>
		public bool FightRefused => IsSwimming || mOSession.Game.Player.RefusesFight(mOSession.PlayerState);

		/// <summary>deal_with_icons: an icon clicked (Options changes nothing here).</summary>
		public void Choose(UWCommandMode peClicked)
		{
			if (peClicked == UWCommandMode.Options)
				return;

			UWCommandMode leNext = peClicked == Mode ? UWCommandMode.None : peClicked;

			if (leNext == UWCommandMode.Fight && FightRefused)
				leNext = UWCommandMode.None;

			fSet(leNext);
		}

		/// <summary>pick_fightmode: the weapon drawn unless it is or the player swims.</summary>
		public void PickFight()
		{
			if (IsFight || IsSwimming)
				return;

			fSet(UWCommandMode.Fight);
		}

		/// <summary>punt_fightmode: the weapon put away, the mode back to the default.</summary>
		public void LeaveFight()
		{
			if (IsFight)
				fSet(UWCommandMode.None);
		}

		/// <summary>toggle_fightmode: the weapon hand's click.</summary>
		public void ToggleFight()
		{
			if (IsFight)
				LeaveFight();
			else
				PickFight();
		}

		/// <summary>A new session or a load: no mode, the weapon put away, nobody told (the start picks its own theme).</summary>
		public void Reset()
		{
			meIcon = UWCommandMode.None;
			mOSession.PlayerState?.DrawWeapon(false);
		}

		private void fSet(UWCommandMode peNext)
		{
			UWCommandMode leBefore = Mode;

			meIcon = peNext == UWCommandMode.Fight ? UWCommandMode.None : peNext;
			mOSession.PlayerState?.DrawWeapon(peNext == UWCommandMode.Fight);

			if (leBefore != peNext)
				Changed?.Invoke(leBefore);
		}
	}
}
