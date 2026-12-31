#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Casting a spell: the rules of rune casting (lookup, circle, mana, skill check, no-magic
    /// check, backfire) and the dispatch of a successful spell by major class. Engine-free;
    /// the game is reached through IUWSpellHost.
    ///
    /// The dispatch follows the reference's dispatcher:
    ///
    ///   0 to 3   lasting effects on the character - light, movement, resistance, bonuses.
    ///            They occupy one of the three icon slots and expire after their time.
    ///   4        Healing, immediate.
    ///   5        Projectiles - Magic Arrow, Electrical Bolt, Fireball, Acid.
    ///   6        Effect on an area in front of the character, see UWAreaSpellRules.
    ///   7        Spells that go to a clicked target, see UWTargetSpellRules.
    ///   8        Summoning and creating, see UWSummonSpellRules.
    ///   10       Mana restoration, only from items.
    ///   11       The bag of special cases, see UWMiscSpellRules.
    ///
    /// Any other class costs mana and reports nothing.
    /// </summary>
    public sealed class UWSpellCasting
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SpellCasting).</summary>
        public UWSpellCasting(UWGameSession session)
        {
            _session = session;
        }

        public enum OutcomeEnum
        {
            NotASpell,

            NotExperienced,

            NotEnoughMana,

            /// <summary>The skill check failed - the attempt cost nothing.</summary>
            Failed,

            /// <summary>No magic here (the void, a no-magic tile) - the mana is paid all the same.</summary>
            Blocked,

            /// <summary>A critical failure: the mana is paid and the spell turns on the caster
            /// (IUWSpellHost.Backfire).</summary>
            Backfired,

            Cast,

            /// <summary>Too soon after the last cast (the pause between two casts).</summary>
            TooSoon
        }

        /// <summary>Whether a rune cast may start, and if not why (CanCast).</summary>
        public enum CastCheckEnum
        {
            Ok,

            /// <summary>A rune of the sequence is not in the bag.</summary>
            RuneMissing,

            NotASpell,

            /// <summary>The spell's circle lies above the character's (CircleOf).</summary>
            NotExperienced,

            NotEnoughMana
        }

        /// <summary>What the original shows when the runes are no spell - not in the string
        /// block, UWGameUI printed the same literal (msg.spell.not_a_spell).</summary>
        public static string NotASpellText => UWText.T("msg.spell.not_a_spell");

        /// <summary>The modern action bar's refusal of a spell whose rune is not in the bag
        /// (CastCheckEnum.RuneMissing). Ours: the original's hollow cannot even hold such a rune, so
        /// it has no message for it (msg.spell.rune_missing).</summary>
        public static string RuneMissingText => UWText.T("msg.spell.rune_missing");

        /// <summary>fail_spell's messages after UWMagicFacts.FailStringBase, the backfire's last.</summary>
        private const int NotEnoughManaOffset = 1;

        private const int IncantationFailedOffset = 2;

        private const int CastingNotSuccessfulOffset = 3;

        private const int SpellBackfiresOffset = 4;

        /// <summary>Up to here spells act lastingly on the character: light, movement,
        /// resistance, bonuses.</summary>
        public const int LastLastingMajorClass = 3;

        private const int HealMajorClass = 4;

        public const int BackfireMajorClass = 9;

        /// <summary>The armour spells (Resist Blows, Thick Skin, Iron Flesh).</summary>
        public const int ArmourMajorClass = 2;

        /// <summary>The motion spells (class 1) and the two of them that hop when cast.</summary>
        private const int MotionMajorClass = 1;

        private const int LevitateMinorClass = 3;

        private const int FlyMinorClass = 5;

        public const int ProjectileMajorClass = 5;

        /// <summary>Area spells - Sheet Lightning, Confusion, Reveal, Flame Wind.</summary>
        private const int AreaMajorClass = 6;

        /// <summary>Spells that go to a clicked target (UWTargetSpellRules).</summary>
        public const int TargetMajorClass = 7;

        /// <summary>Mana restoration - castable only via items, see
        /// UWPlayerVitals.RestoreManaFromSpell.</summary>
        public const int ManaMajorClass = 10;

        /// <summary>This minor class heals fully - the Greater Heal.</summary>
        private const int FullHealMinorClass = 0xF;

        /// <summary>The sound of a cast refused for being too soon (try_cast: effect 0x15).</summary>
        internal const int TooSoonSound = 0x15;

        /// <summary>The skill check's bonus on the casting skill and its target per circle
        /// (player_cast: skill_check(Casting + 5, 2 * circle)).</summary>
        internal const int CastingCheckBonus = 5;

        internal const int CastingCheckPerCircle = 2;

        /// <summary>
        /// THE PAUSE BETWEEN TWO CASTS (try_cast and player_cast, UnderworldExhumed RUNES.C): every cast
        /// that got past the skill check sets
        /// spell_delay = (2 * circle - level) * 4 + 0x40 clock units (a byte, 256 a second), and a
        /// rune cast before the clock passed the last cast's time plus it is refused with sound 0x15
        /// - a quarter of a second, a little more for a circle above one's level, down to a thirtieth
        /// for a high level's first circle.
        ///
        /// ON THE GAME'S CLOCK: the original compares its game
        /// clock (PLAYER.DAT 0xCE, the frames' PIT ticks), which stands during a conversation or a
        /// menu and is not halved by Speed - ours is the scheduler's running time in PIT ticks
        /// (IUWSpellHost.GameTicks, UWWorldScheduler.Now), the same clock and unit.
        /// </summary>
        internal const int CastDelayBase = 0x40;

        internal const int CastDelayPerStep = 4;

        /// <summary>Forgets the last cast: a new game or a loaded one starts without a pause.
        /// The pause is the session's (UWGameSession.Quirks), so a new session starts without one
        /// anyway.</summary>
        public void ResetCastPause()
        {
            UWSessionQuirks quirks = _session.Quirks;

            quirks.LastCastTicks = 0;
            quirks.CastDelayTicks = 0;
        }

        /// <summary>The caster's tile (the avatar's FloorSpot: UWCharacter sits on the main camera,
        /// so it is the character's own tile); 0/0 without a caster or a world. A CREATURE'S CAST is measured
        /// from the creature: its record's tile (UWCastContext.CasterSpot).</summary>
        public UWTilePos CasterTile(IUWSpellHost host)
        {
            if (host.Cast.ByCreature)
                return host.Cast.CasterSpot.Tile;

            return host.World != null && host.HasPlayer ? host.World.Player.FloorSpot.Tile : new UWTilePos(0, 0);
        }

        /// <summary>A backfired spell on the player: dice d8 off the hit points, never below
        /// three (none at all at three or fewer), the view flashing (backfire, SPELLS.C) - through
        /// the world.</summary>
        private void Backfire(IUWSpellHost host, int dice)
        {
            if (host.HasPlayer && host.World != null)
                host.World.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Backfire(dice)));
        }

        /// <summary>The highest circle a character of this level can cast: the level halved,
        /// rounded up (player_cast: the level must reach 2 * circle - 1).</summary>
        public static int CircleOf(int level)
        {
            return (level + 1) / 2;
        }

        /// <summary>
        /// THE ONE TEST WHETHER A RUNE CAST MAY START, for the cast itself
        /// (CastRunes) and for what the modern scheme shows greyed (UWModernRunePanel's hollow and
        /// spell list, UWModernActionBar's slots and its refusal).
        ///
        /// In this order: the bag first - a bar slot's spell with a rune not in the bag is refused
        /// before anything else (pass no bag for the hollow, whose runes came
        /// from the shelf, and try_cast never asks); then as player_cast (UnderworldExhumed RUNES.C):
        /// the lookup, the circle, the mana. mana is the whole mana (UWPlayerCaster.PlayerMana floors
        /// it). The pause since the last cast and the skill check are the cast's (CastRunes).
        /// </summary>
        public CastCheckEnum CanCast(int sequence, int playerLevel, int mana, UWPlayerFile? bag)
        {
            if (bag != null && !bag.HasRunes(sequence))
                return CastCheckEnum.RuneMissing;

            if (!_session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell spell))
                return CastCheckEnum.NotASpell;

            if (CircleOf(playerLevel) < _session.RunicMagic.CircleOf(spell))
                return CastCheckEnum.NotExperienced;

            if (mana < _session.RunicMagic.ManaCostOf(spell))
                return CastCheckEnum.NotEnoughMana;

            return CastCheckEnum.Ok;
        }

        /// <summary>
        /// Casts the selected runes.
        ///
        /// The rules come from the disassembled reference, the mana costs are cross-checked against the original:
        /// In Lor is spell 0, so circle 1, and costs 3 mana there - exactly circle
        /// times three.
        ///
        /// ORDER AS UW.EXE'S player_cast (UnderworldExhumed RUNES.C): the pause since
        /// the last cast, lookup, circle, mana, skill check (a failure costs nothing), then the
        /// pause set and the mana paid (a missile's when it is released), and only then the
        /// spell - so a cast where no magic works costs the mana, and a backfire turns on the
        /// caster.
        /// </summary>
        public OutcomeEnum CastRunes(int firstRune, int secondRune, int thirdRune, IUWSpellHost host)
        {
            if (host == null || !host.HasPlayer)
                return OutcomeEnum.NotASpell;

            // The game through the world's session (UW2 plan phase 0 step 2): its rule set and the
            // steps of magic where the games part (IUWMagicVariant).
            long now = host.GameTicks;
            UWGameSession session = host.World.Session;
            IUWMagicVariant magic = session.Game.Magic;
            UWMagicFacts magicFacts = session.Game.Facts.Magic;
            UWSessionQuirks quirks = session.Quirks;

            // A game may refuse the cast outright, in silence (UW2: paralysed, RUNES.C:174; the first
            // game never refuses here).
            if (!magic.MayCast(host))
                return OutcomeEnum.Blocked;

            if (now < quirks.LastCastTicks + quirks.CastDelayTicks)
            {
                magic.TooSoon(host);

                return OutcomeEnum.TooSoon;
            }

            int sequence = UWRunicMagic.GetSequence(firstRune, secondRune, thirdRune);

            // Lookup, circle and mana through the one test (CanCast); no bag - the hollow holds what
            // the shelf offered.
            CastCheckEnum check = CanCast(sequence, host.PlayerLevel, host.PlayerMana, null);

            if (check == CastCheckEnum.NotASpell)
            {
                host.World.Presentation.AddMessage(NotASpellText);

                return OutcomeEnum.NotASpell;
            }

            int fail = magicFacts.FailStringBase;

            // A game may limit the circles by place (the variant), before anything else (RUNES.C:232).
            if (check != CastCheckEnum.NotASpell && _session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell placed)
                && !magic.MayCastHere(host, _session.RunicMagic.CircleOf(placed)))
            {
                host.PlaySpellFailureSound();
                host.World.Presentation.AddGeneralMessage(fail + CastingNotSuccessfulOffset);

                return OutcomeEnum.Blocked;
            }

            // The circle the character can cast at all grows with its level. THE FAILURE SOUND for
            // this and for too little mana as well (fail_spell plays effect 0x16 for all four of its
            // reasons, UnderworldExhumed RUNES.C).
            if (check == CastCheckEnum.NotExperienced)
            {
                host.PlaySpellFailureSound();
                host.World.Presentation.AddGeneralMessage(fail);

                return OutcomeEnum.NotExperienced;
            }

            if (check == CastCheckEnum.NotEnoughMana)
            {
                host.PlaySpellFailureSound();
                host.World.Presentation.AddGeneralMessage(fail + NotEnoughManaOffset);

                return OutcomeEnum.NotEnoughMana;
            }

            _session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell spell);

            // What the game does not run costs nothing. Every spell of both games is built,
            // so this only guards a sequence outside the tables - silently.
            if (!magic.IsBuilt(spell))
                return OutcomeEnum.Blocked;

            // THE CHECK: Casting + 5 against twice the circle (player_cast). A failure costs nothing at all
            // (the mana is paid only after the check).
            UWRulesMagic rules = session.Rules.Magic;
            UWSkillCheck.ResultEnum result = _session.SkillCheck.Check(host.PlayerCastingSkill + rules.CastingCheck.Bonus,
                _session.RunicMagic.CircleOf(spell) * rules.CastingCheck.PerCircle);

            if (result == UWSkillCheck.ResultEnum.Failure)
            {
                host.PlaySpellFailureSound();
                host.World.Presentation.AddGeneralMessage(fail + IncantationFailedOffset);

                return OutcomeEnum.Failed;
            }

            bool backfire = result == UWSkillCheck.ResultEnum.CriticalFailure;

            if (backfire)
                host.World.Presentation.AddGeneralMessage(fail + SpellBackfiresOffset);

            // The pause before the next cast, from now - a backfire sets it too.
            quirks.LastCastTicks = now;
            quirks.CastDelayTicks = (byte)((((_session.RunicMagic.CircleOf(spell) * 2) - host.PlayerLevel) * rules.CastDelay.PerStep)
                + rules.CastDelay.Base);

            // THE MANA IS PAID BEFORE THE SPELL (player_cast) - so a
            // cast where no magic works costs it. A PROJECTILE
            // PAYS WHEN IT IS RELEASED (release_missile; Class5ProjectileSpells_seg038_4EE keeps the
            // cost and subtracts it only once the missile found room): the cost travels with the
            // waiting spell, and a refused one is not paid.
            int deferredCost = !backfire && magic.PaysOnRelease(spell) ? _session.RunicMagic.ManaCostOf(spell) : 0;

            if (deferredCost == 0)
                host.SpendMana(_session.RunicMagic.ManaCostOf(spell));

            // NO MAGIC HERE (void or tile with no-magic bit): do_spell refuses, error 3, "Casting
            // was not successful.", with the failure sound - a backfire as well (do_spell tests it
            // before the class).
            if (host.IsMagicBlocked)
            {
                host.PlaySpellFailureSound();
                host.World.Presentation.AddGeneralMessage(fail + CastingNotSuccessfulOffset);

                return OutcomeEnum.Blocked;
            }

            // THE BACKFIRE (class 9, strength circle / 2): (circle / 2)d8
            // on the caster, never below three hit points, the view flashing - and the cast sound,
            // as do_spell took it.
            if (backfire)
            {
                Backfire(host, _session.RunicMagic.CircleOf(spell) / 2);
                magic.PlayCastSound(host, new UWRunicMagic.Spell(spell.Index, BackfireMajorClass, _session.RunicMagic.CircleOf(spell) / 2, spell.RuneSequence));

                return OutcomeEnum.Backfired;
            }

            // The spell, and the cast sound only once it took (player_cast plays effect 0x10 after
            // do_spell; a lasting spell with no free slot fails with the failure sound and "Casting
            // was not successful.", fail_spell(3)).
            if (!ApplyEffect(spell, false, host, deferredCost))
            {
                host.PlaySpellFailureSound();
                host.World.Presentation.AddGeneralMessage(fail + CastingNotSuccessfulOffset);

                return OutcomeEnum.Blocked;
            }

            magic.PlayCastSound(host, spell);

            // A spell that took is one the character knows (GitHub issue 19; the first game's help).
            if (session.Game.Facts.Magic.CastSpellsLearned)
                _session.Knowledge.Cast(spell.Index);

            return OutcomeEnum.Cast;
        }

        /// <summary>
        /// Casts the spell of an item - a wand, for example.
        ///
        /// WITHOUT the rules of rune casting: no circle, no mana, no skill check.
        /// The reference calls its path for this CastRunicSpellWithoutRules; the item has
        /// its charge, and that is the price.
        /// </summary>
        /// <param name="fireImmediately">For a projectile spell send it off immediately, instead of
        /// waiting for another click - the click that applied the wand already gives the
        /// direction.</param>
        /// <returns>True if this spell exists and was cast.</returns>
        public bool CastFromObject(int spellIndex, bool fireImmediately, IUWSpellHost host)
        {
            if (spellIndex < 0 || spellIndex >= _session.RunicMagic.AllSpells.Count)
                return false;

            // What the game does not run is refused, as a rune cast is - silently, since every spell is built.
            if (host.World != null && !host.World.Session.Game.Magic.IsBuilt(_session.RunicMagic.AllSpells[spellIndex]))
                return false;

            ApplyEffect(_session.RunicMagic.AllSpells[spellIndex], true, host);

            if (fireImmediately)
                host.FirePendingSpell();

            return true;
        }

        /// <summary>
        /// Casts a spell via its classes instead of via its place in the spell list -
        /// for the a_spelltrap, which carries only major and minor class (see
        /// UWTrapRules).
        ///
        /// The minor class of a trap is the PURE minor class; in the spell list, its
        /// upper bits also hold duration and target type. For the duration that means the
        /// lowest class, and that is consistent for a trap too - its spell should not
        /// last longer than the weakest one.
        /// </summary>
        public bool CastByClass(int majorClass, int minorClass, IUWSpellHost host)
        {
            ApplyEffect(new UWRunicMagic.Spell(-1, majorClass, minorClass, 0), true, host);

            return true;
        }

        /// <summary>
        /// A spell by its place in the spell list, with no rules of rune casting: cast (SPELLS.C),
        /// which hands spells[spellIndex] to do_spell - a creature's cast at frame 4 of its cast
        /// sequence (critter_ai, AI.C) with its UWCreatureSpellHost.
        /// An index past the list does nothing. False when the spell did not take.
        /// </summary>
        public bool CastSpell(int spellIndex, IUWSpellHost host)
        {
            if (spellIndex < 0)
                return false;

            IUWMagicVariant magic = _session.Game.Magic;

            // The second game's packed numbers (IUWMagicVariant.TryUnpackSpell): class and minor from the byte itself.
            if (!magic.TryUnpackSpell(spellIndex, out UWRunicMagic.Spell spell))
            {
                if (spellIndex >= _session.RunicMagic.AllSpells.Count)
                    return false;

                spell = _session.RunicMagic.AllSpells[spellIndex];
            }

            if (!magic.IsBuilt(spell))
                return false;

            return ApplyEffect(spell, false, host);
        }

        /// <summary>The effect of a successful spell, by major class - see the class comment.
        /// False when it did not take: no magic here, or a lasting spell with no free slot.</summary>
        public bool ApplyEffect(UWRunicMagic.Spell spell, bool fromObject, IUWSpellHost host,
            int deferredManaCost = 0)
        {
            int minor = UWRunicMagic.GetEffectMinor(spell.MinorClass);

            // Spells from items do not take effect here either (UW.EXE: the same abort in
            // CastSpells, without message for wands and traps).
            //
            // THE ONE REFUSAL FOR EVERY CASTER (do_spell, UnderworldExhumed SPELLS.C: an anti-magic
            // square under the caster or level 9, before the class switch): the player's host
            // answers for him, a creature's for the creature (UWCreatureSpellHost), and a host
            // with no caster finds nothing blocked.
            if (host.IsMagicBlocked)
                return false;

            // The game's own classes first (IUWMagicVariant.TryApplyOwn: the second game's 11 and 13).
            if (host.World != null && host.World.Session.Game.Magic.TryApplyOwn(spell, minor, host, out bool took))
                return took;

            if (spell.MajorClass == HealMajorClass)
            {
                Heal(minor, host);

                if (host.HasPlayer && host.World != null && host.World.Session.Game.Facts.Magic.HealedString >= 0)
                    host.World.Presentation.AddGeneralMessage(host.World.Session.Game.Facts.Magic.HealedString);

                return true;
            }

            if (spell.MajorClass == ProjectileMajorClass)
            {
                BeginProjectileSpell(minor, host, deferredManaCost);

                return true;
            }

            if (spell.MajorClass == AreaMajorClass)
            {
                _session.AreaSpellRules.Cast(minor, UWRunicMagic.GetAreaTargetType(spell.MinorClass), host);

                return true;
            }

            // Class 7 goes onto the creatures IN FRONT OF the player - from runes as from an item.
            // There is NO TARGET CURSOR in the original: a class 7 spell cast with runes goes onto the
            // creature in front of the player, as the visual effect shows.
            // Class7Spells_seg038_3307_E00 hands the spell for
            // the player to RunCodeOnTargetsAroundObject_seg038_C77 with a distance of 4 and a
            // radius of 2 - the square the area spells use: tiles two to six ahead, exactly one
            // creature, the most distant first. See UWAreaSpellRules.CastTargetSpellInArea.
            if (spell.MajorClass == TargetMajorClass)
            {
                // THE SECOND GAME'S TARGET MODE (nail_1area, UW2 plan G1 part D): the player's spell waits for the clicked
                // target, its mana held (UWMagicFacts.TargetsByClick).
                if (host.HasPlayer && host.World != null && host.World.Session.Game.Facts.Magic.TargetsByClick)
                {
                    host.BeginTargetSpell(TargetMajorClass, minor, deferredManaCost);

                    return true;
                }

                if (host.HasPlayer)
                    _session.AreaSpellRules.CastTargetSpellInArea(minor, host);

                return true;
            }

            // Class 8 puts something into the world - see UWSummonSpellRules.
            if (spell.MajorClass == UWSummonSpellRules.MajorClass)
            {
                _session.SummonSpellRules.Cast(minor, host);

                return true;
            }

            // Class 10 restores mana. Two spells, both without rune sequence - they exist only in
            // items, therefore the minor class here is the AMOUNT.
            if (spell.MajorClass == ManaMajorClass)
            {
                if (host.HasPlayer)
                    host.RestoreManaFromSpell(minor);

                return true;
            }

            // Class 11 is the bag full of special cases - see UWMiscSpellRules.
            if (spell.MajorClass == UWMiscSpellRules.MajorClass)
            {
                // xt_spells runs for the player only (SPELLS.C: caster == ThePlayer) - a creature's
                // Tremor (creature 0x7C's third spell) does nothing, and draws no duration first.
                if (!host.HasPlayer)
                    return true;

                _session.MiscSpellRules.Cast(minor, RollStability(UWRunicMagic.GetStabilityClass(spell.MinorClass)), host);

                host.RefreshSpellIcons();

                return true;
            }

            // Class 13 exists only on items - see UWItemSpellRules.
            if (spell.MajorClass == UWItemSpellRules.MajorClass)
            {
                _session.ItemSpellRules.Cast(minor, host);

                return true;
            }

            if (spell.MajorClass > LastLastingMajorClass || !host.HasPlayer)
                return true;

            // The upper bits of the minor class say how long the spell lasts - for In Lor
            // 0x80, so 3d20 + 24 ticks (RollStability).
            //
            // LEVITATE AND FLY HOP (do_spell, UnderworldExhumed SPELLS.C): class 1
            // minors 3 and 5 call phys_bounce_up before set_curmagic - so also from a scroll or a
            // potion, and even when no slot is free.
            if (spell.MajorClass == MotionMajorClass && (minor == LevitateMinorClass || minor == FlyMinorClass))
                host.BouncePlayerUp();

            // No more than three at once. The mana is gone anyway then. SILENT HERE: do_spell only
            // returns 0, and only player_cast prints
            // "Casting was not successful." (CastRunes); a potion, scroll or wand with no free slot
            // says nothing (checkSpell ignores the result, UnderworldExhumed USEITEMS.C).
            if (!host.TryAddActiveSpell(spell.MajorClass, minor,
                RollStability(UWRunicMagic.GetStabilityClass(spell.MinorClass))))
                return false;

            host.RefreshSpellIcons();

            return true;
        }

        /// <summary>
        /// A projectile spell does not fly off immediately: the original waits for the click that
        /// gives the direction, and meanwhile shows its own mouse pointer.
        ///
        /// The damage is in the projectile table of OBJECTS.DAT and for a
        /// spell projectile is the whole damage - the original includes the Missile skill only
        /// for physical projectiles, recognisable by weapon type 0xC0.
        /// </summary>
        private void BeginProjectileSpell(int minorClass, IUWSpellHost host, int manaCost)
        {
            // The game's own table (the second game has six; IUWMagicVariant.GetProjectileId).
            int projectile = host.World != null ? host.World.Session.Game.Magic.GetProjectileId(minorClass)
                : UWRunicMagic.GetProjectileId(minorClass);

            if (projectile < 0 || host.Data == null)
                return;

            host.BeginProjectileSpell(projectile,
                host.Data.GameData.ObjectProperties.GetRangedDamage(projectile),
                host.Data.GameData.ObjectProperties.GetRangedSpeed(projectile), manaCost);
        }

        /// <summary>Heals by as many rolls of a d8 as the minor class says. The
        /// calculation comes from the reference.</summary>
        private void Heal(int minorClass, IUWSpellHost host)
        {
            if (!host.HasPlayer)
                return;

            if (minorClass == FullHealMinorClass)
            {
                host.HealFully();

                return;
            }

            int amount = 0;

            for (int die = 0; die < minorClass; die++)
                amount += _session.Random.Next(1, 9);

            host.Heal(amount);
        }

        /// <summary>
        /// How long a spell lasts in player ticks, by the class in the upper bits of the minor
        /// class (set_curmagic, UnderworldExhumed PLAYTIME.C): 0x00 gives 2d3,
        /// 0x40 2d8 + 6 (8 to 22), 0x80 3d20 + 24 (27 to 84), each die counting 1 to its sides
        /// (rollem). Not the reference's 2d8 and 3d24 for the last two: Light, Night Vision
        /// and Daylight average 55.5 ticks, Thick Skin and the other 0x40 spells 15.
        /// </summary>
        public int RollStability(int stabilityClass)
        {
            // The dice are the rule set's (magic.duration.*); the consts below are
            // their defaults.
            UWRulesMagic.DurationRules rules = _session.Rules.Magic.Duration;

            switch (stabilityClass)
            {
                case 0x80:
                    return _session.Random.RollDice(rules.LongDice, rules.LongSides) + rules.LongBonus;

                case 0x40:
                    return _session.Random.RollDice(rules.MediumDice, rules.MediumSides) + rules.MediumBonus;

                case 0x00:
                    return _session.Random.RollDice(rules.ShortDice, rules.ShortSides);

                default:
                    return 1;
            }
        }

        /// <summary>set_curmagic's dice for stability class 0x80: 3d20 + 24.</summary>
        public const int LongStabilityDice = 3;

        public const int LongStabilitySides = 20;

        public const int LongStabilityBonus = 24;

        /// <summary>set_curmagic's dice for stability class 0x40: 2d8 + 6.</summary>
        public const int MediumStabilityDice = 2;

        public const int MediumStabilitySides = 8;

        public const int MediumStabilityBonus = 6;

        /// <summary>set_curmagic's dice for stability class 0x00: 2d3.</summary>
        public const int ShortStabilityDice = 2;

        public const int ShortStabilitySides = 3;
    }
}
