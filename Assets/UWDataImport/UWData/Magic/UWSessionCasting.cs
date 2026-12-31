#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE PLAYER'S CAST: what the core cannot do itself - whether the front end stands, its input mode, where a
    /// cast's lines and sounds go, the runes' pictures, the detached view, and the waiting spell's prompt and aim. Each game's
    /// front end is one. Without a port the rules run: nothing is shown, a waiting spell waits.
    /// </summary>
    public interface IUWCastPort
    {
        /// <summary>The front end the cast shows itself through stands.</summary>
        bool IsReady { get; }

        /// <summary>GameInputMode is not 0, where try_cast returns at once: a waiting spell, a thing on the pointer or used on
        /// another, the roaming view.</summary>
        bool InAnotherInputMode { get; }

        /// <summary>The active spells' icons, the bag and the shelf anew.</summary>
        void ShowRunes();

        /// <summary>Roaming Sight with every slot taken: the view leaves all the same.</summary>
        void BeginRoamingSightWithoutSpell();

        /// <summary>Armageddon took what was carried: a thing waiting for what it is used on goes with the rest, the shelf is
        /// drawn anew.</summary>
        void CarriedThingsGone();

        /// <summary>chg_plyp: the view's pitch by steps of the original's 0x400 (positive up).</summary>
        void SwingView(int steps);

        /// <summary>A spell began to wait in the hand (UWSessionPlayer.PendingSpell): the scheme asks for its target, sends it
        /// off at once along a locked view, or lets it wait for the click.</summary>
        void SpellWaits();

        /// <summary>The waiting missile goes off at once along the view.</summary>
        void ReleaseSpell();
    }

    /// <summary>
    /// THE PLAYER'S ONE WAY TO CAST, FOR BOTH GAMES: the runes, a spell by its number (an item's, the debug list's), a spell
    /// by its classes (the fountain, the spell trap's player classes, an item's class spell), a spell of a thing on the player
    /// (inanimate_spell with the player as caster and target), the waiting spell on its clicked target and the track - each with the player as the caster
    /// (UWPlayerCaster), and the runes' pictures anew after it. The rules are UWSpellCasting's and UWMiscSpellRules'.
    /// </summary>
    public sealed class UWSessionCasting
    {
        private readonly UWGameSession _session;

        private readonly UWPlayerCaster _caster;

        public UWSessionCasting(UWGameSession session)
        {
            _session = session;
            _caster = new UWPlayerCaster(session);
        }

        /// <summary>The front end's port; null without one.</summary>
        private IUWCastPort? Port => _session.Ports.Cast;

        /// <summary>
        /// The player as a caster when he is there to cast - his vitals, a level and the front end's scene -, else null. Also
        /// for the rules that take the player as the one touched or the source without a cast of his (the rune touch, the
        /// weapon powers, the late triggers' runes).
        /// </summary>
        public UWPlayerCaster? Caster => _session.PlayerState.Vitals != null && _session.World.LevelWorld != null
            && (Port == null || Port.IsReady) ? _caster : null;

        /// <summary>try_cast's guards (uw1 and uw2 RUNES.C): the player there and able to act (the second game's paralysis),
        /// no other input mode holding the runes.</summary>
        public bool CanCastRunes => Caster != null && _caster.CanAct && (Port == null || !Port.InAnotherInputMode);

        /// <summary>try_cast: the shelf's three places. The cast is noted on the shelf once the guards let it begin, whatever
        /// comes of it (UWRuneShelfModel.NoteCast).</summary>
        public bool CastShelf()
        {
            if (!CanCastRunes)
                return false;

            UWRuneShelfModel shelf = _session.PlayerState.RuneShelf;

            shelf.NoteCast();

            return CastRunes(shelf.RuneInSlot(0), shelf.RuneInSlot(1), shelf.RuneInSlot(2));
        }

        /// <summary>A packed sequence by the same rules as the shelf's, what lies there left alone (the action bar's
        /// spell).</summary>
        public bool CastSequence(int sequence)
        {
            return CastRunes((sequence >> 10) & 0x1F, (sequence >> 5) & 0x1F, sequence & 0x1F);
        }

        /// <summary>Three runes through the game's rule (UWSpellCasting.CastRunes: lookup, circle, mana, skill, backfire,
        /// effect). False when the guards refused; the rule's own outcome speaks for itself.</summary>
        public bool CastRunes(int first, int second, int third)
        {
            if (!CanCastRunes)
                return false;

            _session.SpellCasting.CastRunes(first, second, third, _caster);
            _caster.RefreshSpellIcons();

            return true;
        }

        /// <summary>A spell by its place in the spell list, without the rules of rune casting (UWSpellCasting.CastFromObject):
        /// an item's rune spell, the debug list. A projectile flies at once with fireAtOnce. True when it was cast.</summary>
        public bool CastFromObject(int spellIndex, bool fireAtOnce = false)
        {
            if (Caster == null)
                return false;

            bool cast = _session.SpellCasting.CastFromObject(spellIndex, fireAtOnce, _caster);

            _caster.RefreshSpellIcons();

            return cast;
        }

        /// <summary>A spell by its classes (UWSpellCasting.CastByClass): the fountain, the spell trap's player classes, an
        /// item's class spell.</summary>
        public bool CastByClass(int majorClass, int minorClass)
        {
            if (Caster == null)
                return false;

            bool cast = _session.SpellCasting.CastByClass(majorClass, minorClass, _caster);

            _caster.RefreshSpellIcons();

            return cast;
        }

        /// <summary>inanimate_spell with the player as caster and target (the second game's checkSpell): by class and minor
        /// for a major of 0 or more, by the spell's number for -1.</summary>
        public bool CastOnPlayer(int major, int effect)
        {
            return major >= 0 ? CastByClass(major, effect) : CastFromObject(effect);
        }

        /// <summary>The waiting target spell on the thing the player clicked for it, in the world or carried: it no longer waits,
        /// and the game's handler (IUWMagicVariant.CastOnTarget) prints its own outcome. target is null for a picture without a
        /// thing. False when none waited.</summary>
        public bool CastOnTarget(UWObject? target, bool carried)
        {
            if (!_session.PlayerState.PendingSpell.TakeTarget(out int minor, out int major, out int held, out IUWSpellHost? host))
                return false;

            _session.Game.Magic.CastOnTarget(_session, minor, major, held, host, target, carried);

            return true;
        }

        /// <summary>Whether the track key can search: the player there and, in the second game, neither paralysed nor in the black of
        /// a night.</summary>
        public bool CanTrack => Caster != null && !_session.PlayerState.IsParalysedUw2
            && !(_session.Game.Facts.Player.NightRefusesSleep && _session.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold));

        /// <summary>The track key: the Detect Monsters search with the player's Track skill (UWMiscSpellRules.Track).</summary>
        public void Track()
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (Caster != null && vitals != null)
                _session.MiscSpellRules.Track(_caster, vitals.Skills.GetSkill(UWSkill.Track));
        }
    }
}
