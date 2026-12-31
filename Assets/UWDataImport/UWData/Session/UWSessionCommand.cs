#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE COMMAND MODE (RightButtonThing): which icon of the bar is lit - none, talk,
    /// get, look, use, or the fight, which is the drawn weapon - one session fact for both games.
    ///
    /// THE ORIGINAL (uw1 and uw2 ui/INTERACT.C, the same routines): deal_with_icons - a click on an icon (not options, which
    /// opens its panel) sheathes the weapon, then the lit icon goes dark and the mode returns to the default, or the old
    /// one goes dark and the clicked one is lit; the fight is refused while swimming (motion_state bit 0), in the second
    /// game also paralysed or asleep in the Void (IUWPlayerVariant.RefusesFight), and then NO icon stays lit.
    /// pick_fightmode (a rule or the weapon hand) draws the weapon unless it is drawn or the player swims; punt_fightmode
    /// puts it away and the mode returns to the default; toggle_fightmode, the weapon hand's click, is one or the other.
    /// The drawn weapon is the session player's record bit (UWSessionPlayer.IsWeaponDrawn, DrawWeapon): Mode reads Fight
    /// from it, so a load or a rule that puts the weapon away is the mode at once; the other icons are kept here.
    ///
    /// EVERY CHANGE OF THE FIGHT MODE DROPS A BEGUN STRIKE (clear_fight_state, per game UWCombatFacts.PuntForgetsTheSwing) and
    /// tells the music how it came about (UWFightChange). The first game's icon keeps a begun strike in the original; dropping
    /// it there too is a deviation (Docs/DEVIATIONS.md).
    /// </summary>
    public sealed class UWSessionCommand
    {
        private readonly UWGameSession _session;

        public UWSessionCommand(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The lit icon other than the fight.</summary>
        private UWCommandMode _icon = UWCommandMode.None;

        /// <summary>The lit icon; Fight is the drawn weapon (the record's bit).</summary>
        public UWCommandMode Mode => IsFight ? UWCommandMode.Fight : _icon;

        public bool IsFight => _session.PlayerState != null && _session.PlayerState.IsWeaponDrawn;

        /// <summary>Look, get and use turn the pointer into the red X (force_mouse_cursor for 1, 3 and 4).</summary>
        public bool ShowsRedX => Mode == UWCommandMode.Look || Mode == UWCommandMode.Get || Mode == UWCommandMode.Use;

        /// <summary>A launcher is held at its aim (GameInputMode's 4 beside the others).</summary>
        public bool IsLauncherAiming => IsFight && _session.Attack.IsAiming;

        /// <summary>
        /// GameInputMode 1 to 3: a thing on the pointer, a target spell or a thing used on another, a missile's aim. The active
        /// spells' icons rest for these alone (try_clear); what rests for every mode asks IsPartway of the front end, which
        /// knows the roaming view.
        /// </summary>
        public bool HoldsInputMode => _session.PlayerState != null
            && ((_session.PlayerState.Inventory != null && _session.PlayerState.Inventory.CursorItem != null)
                || _session.PlayerState.PendingSpell.IsTargeting || _session.Use.Waiting != null);

        /// <summary>The player swims (motion_state bit 0): no weapon is drawn (UW.EXE SetInteractionMode_seg024_24DC_13D5).</summary>
        public bool IsSwimming => _session.Terrain.IsSwimming;

        /// <summary>The fight icon is refused: swimming, or the game's own refusal.</summary>
        public bool FightRefused => IsSwimming || _session.Game.Player.RefusesFight(_session.PlayerState);

        /// <summary>deal_with_icons: an icon clicked or its key pressed (Options changes nothing here).</summary>
        public void Choose(UWCommandMode clicked)
        {
            if (clicked == UWCommandMode.Options)
                return;

            UWCommandMode next = clicked == Mode ? UWCommandMode.None : clicked;

            if (next == UWCommandMode.Fight && FightRefused)
                next = UWCommandMode.None;

            bool wasFight = IsFight;

            Set(next);

            if (wasFight != IsFight)
                FightChanged(IsFight ? UWFightChange.Drawn : UWFightChange.Sheathed);
        }

        /// <summary>pick_fightmode: the weapon drawn unless it is or the player swims.</summary>
        public void PickFight()
        {
            if (IsFight || IsSwimming)
                return;

            Set(UWCommandMode.Fight);

            if (IsFight)
                FightChanged(UWFightChange.Drawn);
        }

        /// <summary>punt_fightmode: the weapon put away, the mode back to the default. The weapon hand, the water's edge
        /// (UWSessionTerrain, water_set), the jail (UWDeathRulesUw2.PutInJail).</summary>
        public void PuntFight()
        {
            LeaveFight(UWFightChange.PutAway);
        }

        /// <summary>The weapon put away by a rule, the mode back to the default; the music as music says, null for a theme of
        /// the rule's own (death). Nothing without a drawn weapon.</summary>
        public void LeaveFight(UWFightChange? music)
        {
            if (!IsFight)
                return;

            Set(UWCommandMode.None);
            FightChanged(music);
        }

        /// <summary>toggle_fightmode: the weapon hand's click.</summary>
        public void ToggleFight()
        {
            if (IsFight)
                PuntFight();
            else
                PickFight();
        }

        private void FightChanged(UWFightChange? music)
        {
            if (_session.Game.Facts.Combat.PuntForgetsTheSwing)
                _session.Attack.Reset();
            else
                _session.Attack.Clear();

            if (music.HasValue)
                _session.Presentation.PlayFightMusic(music.Value);
        }

        private void Set(UWCommandMode next)
        {
            _icon = next == UWCommandMode.Fight ? UWCommandMode.None : next;
            _session.PlayerState?.DrawWeapon(next == UWCommandMode.Fight);
        }
    }
}
