#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PLAYER POLICY: the paralysis runs with the clock, the spells that began or ended go
    /// into the view, Killorn's countdown and the Void's sleep follow the swim check, the hour steps the day
    /// clock and the schedules. Made with the vitals whenever the record is another (UWSessionPlayer.BeginSecondGame).
    /// </summary>
    public sealed class UWPlayerPolicyUw2 : UWPlayerPolicy
    {
        public UWPlayerPolicyUw2(UWSessionPlayer player, UWPlayerHost host, DataImport data, UWPlayerRecordUw2 file)
            : base(player, host, data)
        {
            _file = file;
        }

        /// <summary>The record the vitals run on.</summary>
        private readonly UWPlayerRecordUw2 _file;

        /// <summary>
        /// The frames' game time comes through this, not from the frame's own ticks: the vitals begin at the
        /// first look of the second game's stage after the record arrived, which can fall into the frame after the one the
        /// session's clock was first fed in. That frame's ticks must not be lost to the saved time, the paralysis and the player
        /// tick (see UWRunTicksReader).
        /// </summary>
        private readonly UWRunTicksReader _frameTime = new UWRunTicksReader();

        /// <summary>The game time of frames before the vitals' first, for the smoke run's report.</summary>
        public long FrameTimeCaughtUp => _frameTime.CaughtUp;

        /// <summary>A spell began or ended since the last ticks ran.</summary>
        private bool _spellsChanged;

        /// <summary>The active spells hold Roaming Sight.</summary>
        private bool _roaming;

        /// <summary>Freeze Time is on (TimeStop): Killorn's countdown holds.</summary>
        private bool _timeFrozen;

        /// <summary>The status computed once since the record was taken up.</summary>
        private bool _firstStatusDone;

        /// <summary>damage_critter on the player by someone (a creature's blow, a miss's 0 included, or a missile, his own too):
        /// the danger or combat theme first, then the flash.</summary>
        public override void OnDamaged(UWDamageRequest request, UWDamageOutcome outcome)
        {
            ShowDamage(request, outcome, false, false);
        }

        /// <summary>
        /// duration_check's next two after the swim check: Killorn's countdown - the shake each check, at the end the
        /// crash, every schedule and 0xFF to the player - and the Void's sleep, the session's steps.
        /// </summary>
        public override void OnSwimCheckRun()
        {
            UWGameSession session = Player.Session;
            UWVoidRulesUw2.CountdownEnum step = session.StepKillornCountdown(_timeFrozen);

            if (step != UWVoidRulesUw2.CountdownEnum.None)
            {
                StartTremor(UWVoidRulesUw2.CountdownShake);

                if (step == UWVoidRulesUw2.CountdownEnum.Crash)
                {
                    UWLog.Info("[Session] Killorn Keep crashes.");

                    session.SchedulesUw2.RunAll();

                    IUWWorld? world = World;

                    if (world != null)
                        world.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(UWVoidRulesUw2.CrashDamage, UWDamageTypes.None)));
                }
            }

            if (session.StepSleepBits())
                session.World.SleepSeat.WakeFromVoid();
        }

        /// <summary>A spell began or ended: the view and the rune icons follow at the next ticks (OnTicksRun).</summary>
        public override void OnActiveSpellsChanged(bool hastened, bool roamingSight, bool timeFrozen, bool telekinesis)
        {
            _spellsChanged = true;
            _roaming = roamingSight;
            _timeFrozen = timeFrozen;
        }

        /// <summary>The frame's game time, measured once as the frame began: none while the game is held or a conversation is
        /// open. With it whatever the session's clock ran in frames before the vitals began.</summary>
        public override int TakeFrameTicks(UWSessionClock clock)
        {
            return _frameTime.Take(clock);
        }

        /// <summary>The paralysis on the frame's time (the session's, UWParalysisClockUw2).</summary>
        public override void OnClockAdvanced(int frameTicks)
        {
            Player.ParalysisUw2.Advance(_file, frameTicks);
        }

        /// <summary>
        /// THE STATUS AT ONCE AFTER A LOAD: the debug overlay shows the armour from the start.
        /// As soon as the session has the inventory, not at the first tick - worn light and motion from the start. The
        /// refresh only, without the curse's strike.
        /// </summary>
        public override void OnTicksCounted(int ticks)
        {
            if (!_firstStatusDone && WornInventory != null)
            {
                _firstStatusDone = true;
                Host.RefreshStatus();
            }
        }

        /// <summary>The spells that began or ended into the view (every ending - its time, its icon, the night,
        /// a load - goes through here), and after a tick the status anew. WizEye's light is the
        /// session player's, which hears the vitals' active spells itself.</summary>
        public override void OnTicksRun(int ticks)
        {
            if (_spellsChanged)
            {
                _spellsChanged = false;

                Port?.ShowSpells(_roaming);
            }

            if (ticks > 0)
            {
                Host.RefreshStatus();

                if (Vitals != null)
                    Vitals.Noise.StealthBonus = Host.Status.StealthBonus;
            }
        }

        /// <summary>The hour: X clock 0 one step on, and block 0 of the schedules run up to it (PLAYTIME.C:155, G6 part 1).</summary>
        public void StepDay()
        {
            _file.StepDayClock();
            Player.Session.SchedulesUw2.StepDay();
        }

        /// <summary>The Valor spell's bonus to the attack score, 10 + Casting / 5 (uw2 PLAYDATA.C:222).</summary>
        public int Valor => Host.Status.HasValor && Vitals != null ? ValorBase + (Vitals.Skills.GetSkill(UWSkill.Casting) / ValorCastingDivisor) : 0;

        /// <summary>Poison Weapon's share of the damage in fortieths, Casting + 30 (COMBAT.C:325).</summary>
        public int PoisonWeaponShare => Host.Status.HasPoisonWeapon && Vitals != null ? Vitals.Skills.GetSkill(UWSkill.Casting) + PoisonWeaponBase : 0;

        private const int ValorBase = 10;

        private const int ValorCastingDivisor = 5;

        private const int PoisonWeaponBase = 30;
    }
}
