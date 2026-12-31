#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The player character over his record: health, mana, damage, poison, the game clock and the
    /// twenty-one second tick everything time-related hangs on (UWPlayerTick). The rest is its parts': UWPlayerSkills
    /// (attributes, skills, experience), UWPlayerSpells (the active spells), UWPlayerNeeds (hunger, fatigue, drink, the
    /// mushroom) and UWPlayerNoise (how loud and visible the player is).
    ///
    /// THE NUMBERS ARE THE RECORD'S (UWPlayerFile, the original's struct Player): every look reads it and every change writes
    /// it, so the save, the panels and the rules of either game see one truth. Kept here and in the parts is only what no save
    /// holds: the last hit, the ticks' count, the noise and what the active spells switch on.
    ///
    /// Engine-free. What the vitals and their parts TELL the game are events (VitalsChanged, the shakes, the messages, the
    /// status pass, ...); IUWVitalsHost keeps only what they ASK.
    /// </summary>
    public sealed class UWPlayerVitals
    {
        /// <summary>Test values from the Inspector; minus one keeps the value from the player
        /// data. The health and mana fallbacks apply only without a loaded save game.</summary>
        public struct StartValues
        {
            public int Strength;

            public int Dexterity;

            public int Intelligence;

            public int Attack;

            public int Level;

            public int ManaSkill;

            public int CastingSkill;

            public int FallbackMaxHP;

            public int FallbackMaxMana;

            /// <summary>Hit points at start without a save game, minus one for full.</summary>
            public int FallbackCurrentHP;

            public int FallbackCurrentMana;

            /// <summary>Plays on the easy difficulty whatever the record says - for the self-check of
            /// the damage pipeline's halving; false keeps the data's.</summary>
            public bool EasyDifficulty;

            public static StartValues Default => new StartValues
            {
                Strength = -1, Dexterity = -1, Intelligence = -1, Attack = -1, Level = -1,
                ManaSkill = -1, CastingSkill = -1,
                FallbackMaxHP = 30, FallbackMaxMana = 20, FallbackCurrentHP = -1, FallbackCurrentMana = -1
            };
        }

        private readonly IUWVitalsHost _host;

        /// <param name="host">What the vitals ask of the game around them (the dungeon level, the
        /// worn regeneration, the movement); may be null - then those answer as for a player who
        /// stands still nowhere, and the Lore attempt records nothing.</param>
        /// <param name="session">The session the player is in: its rules, its dice, its game's steps.</param>
        public UWPlayerVitals(IUWVitalsHost host, UWGameSession session)
        {
            _host = host;
            _session = session;
            _record = session.Game.Player.BlankRecord();
            Skills = new UWPlayerSkills(this, session);
            Spells = new UWPlayerSpells(this);
            Needs = new UWPlayerNeeds(this, session);
            Noise = new UWPlayerNoise(this, session);
        }

        private UWPlayerFile _record;

        /// <summary>The record the numbers stand in: the character's from Initialise on, a blank one before and without a
        /// character.</summary>
        public UWPlayerFile Record => _record;

        private readonly UWGameSession _session;

        /// <summary>The host, for the damage pipeline's armour and proof (null without one).</summary>
        internal IUWVitalsHost Host => _host;

        /// <summary>Attributes, skills, experience and level.</summary>
        public UWPlayerSkills Skills { get; }

        /// <summary>The spells running on the player.</summary>
        public UWPlayerSpells Spells { get; }

        /// <summary>Hunger, fatigue, drink and the mushroom.</summary>
        public UWPlayerNeeds Needs { get; }

        /// <summary>How loud and how visible the player is.</summary>
        public UWPlayerNoise Noise { get; }

        // ------------------------------------------------- What the vitals tell
        //
        // WHY EVENTS: headless users (the self-check, the sleep, the traps) need no host with empty
        // bodies. The game subscribes to what it shows - UWCharacter to all of
        // them - and a check subscribes to what it counts. Nobody subscribed is what no host was.

        /// <summary>Health, mana or poison changed - the flasks show it.</summary>
        public event Action? VitalsChanged;

        /// <summary>A hit or a curse was just recorded in LastDamage - the host stamps the time.</summary>
        public event Action? DamageRecorded;

        /// <summary>A blow or a missile shakes the view (UWDamageRequest.Shakes): the combat shake is
        /// set to the level handed (0 to 3) times five, so level 0 ends a running one.</summary>
        public event Action<int>? CombatShakeDue;

        /// <summary>A damage request went through UWDamagePipeline - once per request, after the hit
        /// points and the shake: the host flashes the view (UWDamageRequest.FlashColour, when it
        /// landed) and tells the combat music (TellsMusic).</summary>
        public event Action<UWDamageRequest, UWDamageOutcome>? Damaged;

        /// <summary>
        /// The hit points crossed to zero - from a hit, the Void's drain or a conversation's play_hp.
        /// Raised once per crossing, after the flasks were told; what follows is the death's step
        /// (UWGameSession.StepDeath).
        /// </summary>
        public event Action? Died;

        /// <summary>
        /// The original would run its status pass now (UnderworldExhumed PLAYDATA.C
        /// FixPlayerEquips): a spell began or ended, the mushroom began or wore off, the active
        /// spells were cleared for sleep, a mantra was chanted. That pass is where a worn cursed
        /// item strikes (class 9, backfire) - the host runs it (UWCharacter). The curse does not strike on every player tick.
        /// </summary>
        public event Action? StatusPassDue;

        /// <summary>
        /// The level's share of the five-minute block (duration_check, UnderworldExhumed
        /// PLAYTIME.C, every 24th player tick): the wandering monsters' one-in-four roll
        /// (UWRespawnRules.RollOpportunity) and the creatures' checkup (UWLevelExit.YearlyCheckup).
        /// Raised after hunger and intoxication and before the strength roll, in the original's
        /// order of draws.
        /// </summary>
        public event Action? FiveMinuteBlockDue;

        /// <summary>The player tick's swim check is due (PLAYTIME.C duration_check runs sink_sink_sink
        /// after the regeneration, before the minute block): the host runs UWPlayerTerrainRules.SwimCheck,
        /// which only acts while the swim counter is above 0x50.</summary>
        public event Action? SwimCheckDue;

        /// <summary>The second game's hour (DayStepTicks).</summary>
        public event Action? DayStepDue;

        internal void RaiseVitalsChanged()
        {
            VitalsChanged?.Invoke();
        }

        /// <summary>
        /// The original would run its status pass, FixPlayerEquips, now - the host does it,
        /// and that is where a worn curse strikes (the StatusPassDue event). Called by the
        /// rules that call FixPlayerEquips in the original: a spell begins or ends, the mushroom
        /// begins or wears off, sleep, a mantra (UWShrineRules).
        /// </summary>
        public void RequestStatusPass()
        {
            StatusPassDue?.Invoke();
        }

        // ------------------------------------------------- The start

        /// <summary>PLAYER.DAT 0xB4 nonzero: creature blows and missiles do half damage to the
        /// player (UWCritterCombat.HalveOnEasy, deviation 47). Without a save game: standard.</summary>
        public bool IsEasyDifficulty => _isEasyForTest || _record.IsEasy;

        /// <summary>StartValues.EasyDifficulty.</summary>
        private bool _isEasyForTest;

        /// <summary>
        /// Begins on the session's record (a save game, a created character or PLAYER.DAT), with a test's presets
        /// written into it.
        ///
        /// Health and mana are the record's; the fallbacks
        /// apply only where it has none: the template in PLAYER.DAT ("GRONKEY") is incomplete - it has maximum health 0 and
        /// maximum mana 188, both obviously unset (see UWPlayerRecordUw1.Load).
        /// </summary>
        public void Initialise(DataImport data, StartValues start)
        {
            Initialise(start, data?.Session.PlayerState.Record.File);
        }

        /// <summary>The same on the record given; without one on a blank one of a character fed, rested and on the morning of
        /// the first day.</summary>
        public void Initialise(StartValues start, UWPlayerFile? character)
        {
            _record = character ?? _session.Game.Player.BlankRecord();
            _isEasyForTest = start.EasyDifficulty;

            Skills.Begin(start, character != null);

            if (character == null)
                Needs.Hunger = UWPlayerNeeds.FullHunger;

            if (MaxHP > 0)
            {
                // The player object's hit points are the ones loaded (UWPlayerFile.Vitality): into the record as well.
                CurrentHP = _record.Vitality;
            }
            else
            {
                MaxHP = start.FallbackMaxHP;
                MaxMana = start.FallbackMaxMana;
                CurrentHP = start.FallbackCurrentHP < 0 ? MaxHP : Math.Min(start.FallbackCurrentHP, MaxHP);
                CurrentMana = start.FallbackCurrentMana < 0 ? MaxMana : Math.Min(start.FallbackCurrentMana, MaxMana);
            }

            Spells.TakeUpActiveSpells();

            // The test value beats the save game. Otherwise a loaded character would always have
            // the mana from the file, and a high spell circle could not be tested.
            if (start.ManaSkill >= 0)
            {
                MaxMana = UWExperience.GetMaximumMana(Skills.GetSkill(UWSkill.Mana), Skills.Intelligence);
                CurrentMana = MaxMana;
            }

            RaiseVitalsChanged();
        }

        /// <summary>Sets hunger, hit points, mana and poison as a conversation returns them at
        /// the end (play_hunger, play_hp, play_mana, play_poison - UW.EXE
        /// RetrieveImportedVariablesAfterConversation). Only changed values are written: the
        /// original writes them back as they are, so an unchanged value above the maximum stays.
        ///
        /// NOT CUT TO THE MAXIMUM: the
        /// original stores what the conversation returns into its fields as they are - hunger,
        /// play_mana and the hit points bytes, poison a 4-bit field (CONVVARS.C, player.h) - so a
        /// conversation may lift them above the maximum. Only the field widths limit them.</summary>
        public void ApplyConversationValues(int hunger, int hp, int mana, int poison)
        {
            if (hunger != Needs.Hunger)
                Needs.Hunger = hunger & 0xFF;

            bool wasAlive = CurrentHP > 0;

            if (hp != CurrentHP)
                CurrentHP = hp & 0xFF;

            if (mana != CurrentMana)
                CurrentMana = mana & 0xFF;

            if (poison != Poison)
                Poison = poison & 0xF;

            RaiseVitalsChanged();

            // A conversation can set the hit points to zero (play_hp): that is a death as well.
            if (wasAlive && CurrentHP <= 0)
                Died?.Invoke();
        }

        // ------------------------------------------------- Health and mana

        // BYTES, as the original keeps them (PLAYER.DAT 0x35 to 0x38): a rule works a sum out first and sets what may stand
        // there, or it would wrap.

        public int MaxHP
        {
            get => _record.MaxVitality;
            private set => _record.MaxVitality = value;
        }

        public int CurrentHP
        {
            get => _record.Vitality;
            private set => _record.Vitality = value;
        }

        public int MaxMana
        {
            get => _record.MaxMana;
            private set => _record.MaxMana = value;
        }

        public int CurrentMana
        {
            get => _record.Mana;
            private set => _record.Mana = value;
        }

        /// <summary>
        /// The derived maxima, as player_compute(0) sets them (UnderworldExhumed SKILLS.C) after a
        /// level-up (advance) and a shrine mantra (mantra_advance): the maximum vitality
        /// 30 + level * strength / 5 and the maximum mana. A loaded game keeps the maximum of
        /// PLAYER.DAT 0x36 until then (PLAYDATA.C), as ours does.
        ///
        /// THE CURRENT VITALITY IS NOT CUT to a lower maximum: player_compute does not touch it,
        /// and the flask draws a value above the maximum as full (113 of 90 in an original save).
        /// A mantra leaves the maximum vitality alone.
        /// </summary>
        public void RecomputeMaxima()
        {
            MaxHP = _session.Experience.GetMaximumHealth(Skills.Strength, Skills.Level);

            ApplyMaximumMana();

            RaiseVitalsChanged();
        }

        /// <summary>The maximum mana recomputed - in Tybal's lair into the orb's backup instead
        /// (see UWTybalOrbRules.KeepsMaxManaAside).</summary>
        private void ApplyMaximumMana()
        {
            int maximum = UWExperience.GetMaximumMana(Skills.GetSkill(UWSkill.Mana), Skills.Intelligence);

            if (_host != null && HasOrbLair && _session.TybalOrbRules.KeepsMaxManaAside(_host.DungeonLevelIndex))
                _session.Story.OrbManaBackup = maximum;
            else
                MaxMana = maximum;
        }

        /// <summary>The game's steps.</summary>
        private IUWPlayerVariant Game => _session.Game.Player;

        private UWPlayerFacts GameFacts => _session.Game.Facts.Player;

        private bool HasOrbLair => GameFacts.HasOrbLair;

        /// <summary>Whether restore_mana gives anything where the player stands (IUWPlayerVariant.MayRestoreMana:
        /// the second game's Academy); without a host it does.</summary>
        private bool MayRestoreMana => _host == null || Game.MayRestoreMana(_host.DungeonLevelIndex + 1, _host.PlayerTileX);

        /// <summary>Sets the maximum and the current mana directly - for Tybal's orb, which
        /// drains both in its lair and gives them back (UWTybalOrbRules). The current value is
        /// kept at or below the maximum.</summary>
        public void SetMana(int maximum, int current)
        {
            MaxMana = Math.Max(0, maximum);
            CurrentMana = Math.Clamp(current, 0, MaxMana);

            RaiseVitalsChanged();
        }

        /// <summary>Subtracts mana and updates the flask. Never below zero.</summary>
        public void SpendMana(int amount)
        {
            CurrentMana = Math.Max(0, CurrentMana - amount);

            RaiseVitalsChanged();
        }

        /// <summary>Adds mana as it is, capped at the maximum - the negative branch of the
        /// original's change routine (ManaChange_seg038_2B6), which the mushroom uses.</summary>
        public void AddMana(int amount)
        {
            if (amount <= 0 || !MayRestoreMana)
                return;

            CurrentMana = Math.Min(MaxMana, CurrentMana + amount);

            RaiseVitalsChanged();
        }

        /// <summary>
        /// restore_mana(ThePlayer, 0), the second game's ChangeLevel after do_level_hacks(to, 0) (uw2 GAMEWRAP.C):
        /// nothing is added, the mana is capped at its maximum and the panel refreshed - where
        /// restore_mana works at all (MayRestoreMana). The level tested is the new one (GetLevel set it), the column the
        /// player's OLD one: player_setup moves him only after the arrival's search, so call this before the player is
        /// placed.
        /// </summary>
        public void CapManaOnLevelChange()
        {
            if (!MayRestoreMana)
                return;

            if (CurrentMana > MaxMana)
                CurrentMana = MaxMana;

            RaiseVitalsChanged();
        }

        /// <summary>
        /// Spell class 10: restore mana. The two spells of this class have no
        /// rune sequence - they exist only in items.
        ///
        /// The amount is 1 + (MaxMana * (subclass + roll 0 to 3)) / 16, exactly as restore_mana
        /// (UnderworldExhumed SPELLS.C) adds it. For subclass 3 that is a fifth to a third of the
        /// pool, for 9 a good half to three quarters. The reference doubted this formula; the
        /// original settles it.
        /// </summary>
        public void RestoreManaFromSpell(int minorClass)
        {
            if (!MayRestoreMana)
                return;

            // The same share restore_mana adds (RestoreAmount).
            CurrentMana = Math.Min(MaxMana, CurrentMana + RestoreAmount(MaxMana, minorClass));

            RaiseVitalsChanged();
        }

        /// <summary>Counterpart to the damage (UWDamagePipeline), for instance for healing potions.</summary>
        public void Heal(int amount)
        {
            if (amount <= 0)
                return;

            CurrentHP = Math.Min(MaxHP, CurrentHP + amount);

            RaiseVitalsChanged();
        }

        /// <summary>Sets hit points to the maximum - Greater Heal.</summary>
        public void HealFully()
        {
            CurrentHP = MaxHP;

            RaiseVitalsChanged();
        }

        /// <summary>
        /// The second game's Restoration (xt_spells minor 2, uw2 combat/SPELLS2.C:729): poison, the
        /// mushrooms, the drink gone, the hit points full (get_hp_back with the maximum), hunger 0xFF, the
        /// meal's count, fatigue and byte 0x3C at 0. The paralysis is the record's (the caller's).
        /// </summary>
        public void Restore()
        {
            Poison = 0;
            CurrentHP = MaxHP;
            Needs.Restore();

            RaiseVitalsChanged();
        }

        /// <summary>
        /// Recovery after a night of sleep (player_sleep, UnderworldExhumed SKILLS.C, with SPELLS.C's
        /// restore_hp and restore_mana): the hit points
        /// gain max * (hitPointAmount + 0..3) / 16 + 1, the mana first a flat six and then
        /// max * (manaAmount + 0..3) / 16 + 1, both capped. The amounts are at least one, so a
        /// night always heals.
        /// </summary>
        public void RegenerateOnSleep(int hitPointAmount, int manaAmount)
        {
            if (CurrentHP > 0)
                CurrentHP = Math.Min(MaxHP, CurrentHP + RestoreShare(MaxHP, hitPointAmount));

            if (MayRestoreMana)
            {
                CurrentMana = Math.Min(MaxMana, CurrentMana + _session.Rules.Sleep.Recovery.FlatMana);
                CurrentMana = Math.Min(MaxMana, CurrentMana + RestoreShare(MaxMana, manaAmount));
            }

            RaiseVitalsChanged();
        }

        /// <summary>What restore_mana(-6) adds before the share.</summary>
        internal const int SleepFlatMana = 6;

        /// <summary>restore_hp / restore_mana with a positive amount: (max * (amount + RNG & 3)) >> 4,
        /// plus one.</summary>
        private int RestoreShare(int max, int amount)
        {
            if (amount <= 0)
                return -amount;

            return RestoreAmount(max, amount);
        }

        /// <summary>(max * (amount + RNG & 3)) >> 4, plus one: the share of the maximum that
        /// restore_hp, restore_mana and the mana spell of class 10 add. One draw of 0 to 3.</summary>
        private int RestoreAmount(int max, int amount)
        {
            return ((max * (amount + _session.Random.Next(4))) >> 4) + 1;
        }

        // ------------------------------------------------- Damage

        /// <summary>
        /// The last hit - amount and type. FOR DEBUGGING ONLY: from the hit points alone
        /// you cannot see WHERE the damage came from, as with the fire elemental.
        /// The host stamps the time (OnDamageRecorded).
        /// </summary>
        public int LastDamage { get; private set; }

        public int LastDamageType { get; private set; }

        /// <summary>Damage summed since the last TakeDamageThisTick - UW.EXE keeps it in byte 11h of
        /// the player object and clears it in PlayerUpdateTick after the dragon check.</summary>
        private int _damageThisTick;

        public int TakeDamageThisTick()
        {
            int damage = _damageThisTick;
            _damageThisTick = 0;
            return damage;
        }

        // WHAT THE DAMAGE PIPELINE DOES TO THE NUMBERS: every damage
        // to the player is a UWDamageRequest through UWDamagePipeline.Apply, which decides the
        // armour, the halving and the proof and then lands the result through one of the three
        // helpers below (TakeHit, TakeBackfire and TakeDrain).

        /// <summary>
        /// Damage to the player, with its type, after the proof (UWDamagePipeline): subtracts hit
        /// points and reports whether they crossed to zero with it. This class deliberately does not
        /// decide what happens on death.
        ///
        /// THE TYPE DECIDES WHETHER IT ARRIVES AT ALL. The player has no entry in the
        /// resistance table (see UWDamageTypes) - what he wards off comes solely from
        /// the class 3 spells and enchantments recorded in the host's DamageTypeProof.
        /// Flameproof absorbs lava and fireballs completely, Poison Resistance the poison breath,
        /// magic protection rolls dice.
        ///
        /// It is ALL OR NOTHING. uw1 knows no reduction - either the blow lands
        /// in full or not at all.
        ///
        /// Without a type there is no resistance and the damage is full. That is the
        /// right fallback for everything that also goes through unfiltered in the original -
        /// starvation, drowning, the sleeper's water and lava.
        ///
        /// NO SHAKE HERE: only a blow or a missile shakes the view (UWDamageRequest.Shakes), not
        /// poison, falls, lava, traps or drowning.
        /// </summary>
        internal bool TakeHit(int damage, int damageType)
        {
            LastDamage = damage;
            LastDamageType = damageType;
            _damageThisTick += damage;

            DamageRecorded?.Invoke();

            return LowerHitPoints(CurrentHP - damage);
        }

        /// <summary>
        /// What a curse and a backfire share: the hit is recorded without a damage type - no resistance, but F1 shows
        /// it - and taken straight off the hit points, which stay at floor at the least. The dice
        /// are rolled by the caller (UWDamagePipeline), in the original's order of draws.
        ///
        /// NO RESISTANCE AND NO SHAKING: the value comes straight off the hit points, without
        /// the damage types. The hit is still recorded so that it shows up in the F1 display.
        /// </summary>
        internal void TakeBackfire(int damage, int floor)
        {
            LastDamage = damage;
            LastDamageType = UWDamageTypes.None;

            DamageRecorded?.Invoke();

            LowerHitPoints(CurrentHP - damage < floor ? floor : CurrentHP - damage);
        }

        /// <summary>
        /// Subtracts hit points without it being a hit - no shaking, no damage type, no record.
        /// For the Ethereal Void (UWVoidRules), which sets the points directly in UW.EXE.
        /// Never goes below zero.
        /// </summary>
        internal bool TakeDrain(int amount)
        {
            return LowerHitPoints(Math.Max(0, CurrentHP - amount));
        }

        /// <summary>The one place the damage sets the hit points: never below zero, the flasks told,
        /// and Died raised when they cross to zero. Returns whether they did.</summary>
        private bool LowerHitPoints(int hitPoints)
        {
            bool wasAlive = CurrentHP > 0;

            CurrentHP = hitPoints < 0 ? 0 : hitPoints;

            RaiseVitalsChanged();

            if (!wasAlive || CurrentHP > 0)
                return false;

            Died?.Invoke();

            return true;
        }

        /// <summary>The pipeline's combat shake (CombatShakeDue).</summary>
        internal void TellCombatShake(int level)
        {
            CombatShakeDue?.Invoke(level);
        }

        /// <summary>The pipeline's word after each request (Damaged).</summary>
        internal void TellDamaged(in UWDamageRequest request, in UWDamageOutcome outcome)
        {
            Damaged?.Invoke(request, outcome);
        }

        // ------------------------------------------------- Poison

        /// <summary>
        /// How strongly the character is poisoned, zero to fifteen.
        ///
        /// The original keeps a single value: it is both the damage due the
        /// next time and the counter of how often it will still happen. With each
        /// bout it drops by one - a poisoning of five therefore hurts 5, then 4, then 3
        /// and is over after five bouts.
        /// </summary>
        public int Poison
        {
            get => _record.Poison;
            private set => _record.Poison = value;
        }

        /// <summary>
        /// Poisons the character. A STRONGER poisoning replaces the current one, a
        /// weaker one changes nothing - that is what the original does instead of adding.
        ///
        /// THE FIELD HAS FOUR BITS (player.h, poison): whack_thing compares the full strength and
        /// stores it into the bit field, so a strength above 15 keeps its low four bits. Ours does the same;
        /// no shipped trap or potion is that strong.
        /// </summary>
        public void ApplyPoison(int strength)
        {
            if (strength <= Poison)
                return;

            Poison = strength & MaxPoison;

            RaiseVitalsChanged();
        }

        /// <summary>Highest value a poisoning can take.</summary>
        private const int MaxPoison = 0xF;

        /// <summary>The toadstool (see UWItemUse.EatLikeOriginal, after its line): a poison below four becomes
        /// four, one below thirteen rises by two, a stronger one stays.</summary>
        public void PoisonFromToadstool()
        {
            // The two values are the rule set's (vitals.toadstool.*).
            UWRulesVitals.ToadstoolRules rules = _session.Rules.Vitals.Toadstool;

            if (Poison < rules.Poison)
                Poison = rules.Poison;
            else if (Poison < rules.PoisonLimit)
                Poison += 2;
            else
                return;

            RaiseVitalsChanged();
        }

        internal const int ToadstoolPoison = 4;

        internal const int ToadstoolPoisonLimit = 0xD;

        public void CurePoison()
        {
            Poison = 0;
            RaiseVitalsChanged();
        }

        /// <summary>
        /// The poison takes effect: damage equal to the current value, and the value drops by one.
        ///
        /// ON THE GLOBAL MINUTE TICK, the same one the mana roll uses (UnderworldExhumed PLAYTIME.C
        /// duration_check: plyregen[1] % 3, poison first), so the first damage comes one to three
        /// ticks after the poisoning.
        /// </summary>
        private void TickPoison(int damageTypeProof)
        {
            if (Poison <= 0)
                return;

            // POISON DAMAGE IS POISON: the reference gives type 0x10 for it (playerdatloop, in the
            // minute block). Poison Resistance thereby nullifies the poison damage - the
            // poison itself still runs its course. It goes through the damage pipeline, against the proof the tick was handed.
            _session.DamagePipeline.Apply(this, UWDamageRequest.PoisonTick(Poison, damageTypeProof));

            Poison--;

            RaiseVitalsChanged();
        }

        // ------------------------------------------------- The game tick

        /// <summary>Three ticks are the original's minute. Poison and mana regeneration hang
        /// on this - that is how the reference counts in its player loop. The length comes from
        /// UWPlayerTick, so three ticks are sixty-three real seconds.</summary>
        private const int MinuteTicks = UWPlayerTick.MinuteTicks;

        private int _tickCounter;

        /// <summary>
        /// Where the last tick stood in the five-minute cycle, 1 to 24 - the original's own
        /// counter (dseg_5c99_3F9 in PlayerUpdates_seg028_2985_13D), which it resets after the
        /// five-minute block. Ours keeps counting, which is the same for the divisors 3 and 24,
        /// but not for the light sources' rates of 10 or 12 (UWInventoryModel.BurnTick) - they
        /// need the value as the original has it.
        /// </summary>
        public int TickInCycle => _tickCounter <= 0 ? 0 : ((_tickCounter - 1) % LongCycle) + 1;

        /// <summary>The long cycle's ticks, the game's (UWPlayerFacts.LongCycleTicks).</summary>
        private int LongCycle => GameFacts.LongCycleTicks;

        /// <summary>
        /// One player tick - the tick on which everything time-related hangs in the original,
        /// in the same staggering (playerdatloop.PlayerTimedLoop): every tick twenty-one
        /// seconds (UWPlayerTick), every third the minute, every twenty-fourth the five minutes. The host's clock
        /// (UWPlayerTickCounter on the session clock's ticks) decides how many of these a frame brings.
        ///
        /// THE GAME CLOCK IS NOT MOVED HERE: it runs with the session clock (AdvanceClock).
        /// </summary>
        /// <param name="damageTypeProof">The immunities of the moment, for the poison.</param>
        public void RunGameTick(int damageTypeProof)
        {
            _tickCounter++;

            bool statusChanged = Spells.TickActiveSpells();

            if (Needs.TickHallucination())
                statusChanged = true;

            // A SPELL ENDED OR THE MUSHROOM WORE OFF: the original runs its status pass
            // (duration_check -> FixPlayerEquips; a light going out is the host's, see
            // UWCharacter). That pass is where a worn curse strikes - NOT every tick.
            if (statusChanged)
                RequestStatusPass();

            // A Ring of Regeneration gives its point on this tick and no other - the reference
            // puts the block directly after its status pass (PlayerUpdates_seg028_2985_13D,
            // label 213), before the minute and five-minute blocks below.
            if (_host != null)
                TickWornRegeneration(_host.WornRegeneration);

            // The swim check, between the regeneration and the minute (duration_check).
            SwimCheckDue?.Invoke();

            // The minute: the poison, then the mana roll (duration_check, plyregen[1] % 3).
            if (_tickCounter % MinuteTicks == 0)
            {
                TickPoison(damageTypeProof);
                RegenerateMana();
            }

            if (_tickCounter % LongCycle == 0)
                TickFiveMinutes();

            if (_tickCounter % DayStepTicks == 0)
                DayStepDue?.Invoke();
        }

        /// <summary>duration_check's hour in the second game: every sixtieth tick the time of day moves on.</summary>
        public const int DayStepTicks = 60;

        /// <summary>
        /// What the worn Regeneration and Mana Regeneration enchantments give on this tick:
        /// one point each, capped at the maximum, with no roll and no skill check - see
        /// UWWornRegeneration for the whole rule and where it is read from.
        ///
        /// The reference calls its change routines unconditionally and lets them cap; the two
        /// "below maximum" tests here are that cap, written so that the flasks are only
        /// redrawn when something really moved.
        ///
        /// ONE GUARD IS OURS: at zero hit points nothing is regenerated. The reference gets
        /// away without it because its tick kills the player a few lines earlier
        /// (PlayerUpdateTick_seg024_24DC_3A4, label 479) and never reaches the block with a
        /// corpse; our death runs on the host side and the tick can still come in. The vitals
        /// raise Died on the crossing, but the death's step acts in the next frame, and a long frame runs several ticks.
        /// </summary>
        private void TickWornRegeneration(int bits)
        {
            if (bits == 0)
                return;

            bool changed = false;

            // The point is the rule set's (vitals.wornRegeneration.amount).
            int amount = _session.Rules.Vitals.WornRegeneration.Amount;

            if ((bits & UWWornRegeneration.HealthBit) != 0 && CurrentHP < MaxHP && CurrentHP > 0)
            {
                CurrentHP = Math.Min(MaxHP, CurrentHP + amount);
                changed = true;
            }

            if ((bits & UWWornRegeneration.ManaBit) != 0 && CurrentMana < MaxMana && MayRestoreMana)
            {
                CurrentMana = Math.Min(MaxMana, CurrentMana + amount);
                changed = true;
            }

            if (changed)
                RaiseVitalsChanged();
        }

        /// <summary>
        /// What happens every five minutes (PlayerUpdates_seg028_2985_13D, labels 2F4 to 3AD):
        /// hunger drops by three to six, intoxication by one, fatigue rises by
        /// one up to 255, and ONE hit point comes back when a check of Strength against 15
        /// succeeds.
        ///
        /// The healing formula 1 + ((die(0..3) + check) * MaxHP) / 16 (a sixteenth to a third of the maximum per
        /// block) belongs to the sleep (RegenerateOnSleep, the positive branch of
        /// the original's change routine); awake the block passes -1 to it, which is one point.
        /// </summary>
        private void TickFiveMinutes()
        {
            Needs.CountFiveMinutes();

            // THE LEVEL'S SHARE comes here, between the drunkenness and the fatigue in the
            // original's block (duration_check, PLAYTIME.C): the creatures' checkup.
            FiveMinuteBlockDue?.Invoke();

            // On STRENGTH, which is an attribute and not a skill (the player's creature row
            // byte 5, see UWPlayerCritterRow).
            int check = GetCheckMagnitude(Skills.Strength, _session.Rules.Vitals.Healing.Difficulty);

            if (check <= 0 || CurrentHP >= MaxHP || CurrentHP <= 0)
                return;

            CurrentHP = Math.Min(MaxHP, CurrentHP + 1);

            RaiseVitalsChanged();
        }

        /// <summary>Every minute some mana back if the check of the Mana skill against 10
        /// succeeds: as many points as the check's result, one or two (label 26E, the
        /// negative branch of the change routine adds the amount as it is).
        /// </summary>
        private void RegenerateMana()
        {
            int check = GetCheckMagnitude(Skills.GetSkill(UWSkill.Mana), _session.Rules.Vitals.ManaRegeneration.Difficulty);

            if (check <= 0 || CurrentMana >= MaxMana || !MayRestoreMana)
                return;

            CurrentMana = Math.Min(MaxMana, CurrentMana + check);

            RaiseVitalsChanged();
        }

        /// <summary>The difficulty of the minute's mana check (push 0x0A before the call).</summary>
        internal const int ManaRegenerationDifficulty = 10;

        /// <summary>The difficulty of the five minutes' healing check (push 0x0F).</summary>
        internal const int NaturalHealingDifficulty = 15;

        /// <summary>
        /// How WELL a check went, as a number: 0 on failure, otherwise 1 or 2.
        ///
        /// THE SAME AS THE ORIGINAL: SkillCheck_seg037_32E6_C returns exactly
        /// -1, 0, 1 or 2, the four bands of UWSkillCheck.
        /// </summary>
        private int GetCheckMagnitude(int value, int difficulty)
        {
            return Math.Max(0, (int)_session.SkillCheck.Check(value, difficulty));
        }

        // ------------------------------------------------- The clock

        /// <summary>The value of the game clock, see UWGameClock.</summary>
        public int ClockValue
        {
            get => _record.GameClock;
            private set => _record.GameClock = value;
        }

        /// <summary>
        /// THE SAVED GAME TIME RUNS WITH THE CLOCK: the frame's game time
        /// in PIT ticks (UWSessionClock.FrameTicks) onto the game clock of PLAYER.DAT 0xCE. The original's saved clock is
        /// its game clock itself: check_physics adds the frame's delta, capped at 0x40 (PLAYMOVE.C: player->game_clock +=
        /// delta), and player_simple_move 0x40 for an easy step (ReportEasyMovementStep) - the session clock's Now. The
        /// lumps beside it are the sleep's hours, the repair's minutes and what a conversation sets (UWPlayerRecordUw2.SetXClock).
        /// </summary>
        public void AdvanceClock(int pitTicks)
        {
            if (pitTicks > 0)
                ClockValue += pitTicks;
        }

        /// <summary>
        /// Advances the game clock by whole hours. Like the methods below, part of what
        /// sleeping changes about the character - see UWSleepRules.
        /// </summary>
        public void AdvanceClockHours(int hours)
        {
            if (hours > 0)
                ClockValue += hours * UWGameClock.UnitsPerHour;
        }

        /// <summary>Advances the game clock by whole minutes - repairing at the anvil (see
        /// UWAnvilRepair).</summary>
        public void AdvanceClockMinutes(int minutes)
        {
            if (minutes > 0)
                ClockValue += minutes * UWGameClock.UnitsPerMinute;
        }

        /// <summary>
        /// One step of the easy movement: it is as loud as the flat four of
        /// ApplyPlayerSneakScore_seg034_2F89_898 on top of the base, the motion state adds its four as
        /// everywhere, and the game clock gains UWEasyMovement.ClockAdvance. The original
        /// substitutes the four because it clears the momentum for this step, so the usual
        /// speed summand would be zero. Quieter than what is already stored does not count,
        /// exactly as in the decay (UWPlayerNoise.TickQuietness).
        /// </summary>
        public void ReportEasyMovementStep()
        {
            Noise.HearEasyStep();

            ClockValue += UWEasyMovement.ClockAdvance;
        }
    }
}
