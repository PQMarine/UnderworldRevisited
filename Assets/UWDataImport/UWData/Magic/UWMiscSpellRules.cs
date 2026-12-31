#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Spell class 11 - the bag full of special cases (the reference: spellcasting_class_11,
    /// CastClassB_Spells). Thirteen spells that have nothing to do with each other.
    ///
    /// ALL THIRTEEN ARE BUILT:
    ///
    ///   0    Speed              speeds up walking, expires like any lasting spell
    ///   1    Detect Monsters    reports where critters are
    ///   2    Strengthen Door    shows the target cursor, and the click does nothing
    ///   3    Remove Trap        disarms the trap on a clicked object
    ///   4    Name Enchantment   permanently identifies a clicked object
    ///   5    Unlock             unlocks a clicked door
    ///   6    Cure Poison        poison gone
    ///   7    Roaming Sight      the view detaches from the body and travels across the level
    ///   8    Telekinesis        the hand reaches further, expires like a lasting spell
    ///   9    Tremor             makes boulders fall from the ceiling
    ///   0xA  Gate Travel        jumps to the moonstone
    ///   0xB  Freeze Time        the critters no longer move, lasting spell
    ///   0xC  Armageddon         clears inventory, rune bag and all objects of the world
    ///
    /// NO DISPEL HUNGER IN UW1 (xt_spells, UnderworldExhumed SPELLS.C: cases 0
    /// to 12 only). Minor 0xD is spell 50, "Local Teleport" in UW1's spell names, and does
    /// nothing; "Dispel Hunger" is UW2's minor 13, which the reference carried over. An item of
    /// spell 50 spends its charge without an effect, as in the original.
    ///
    /// The spells that go onto a CLICKED target (Strengthen Door, Remove Trap, Name Enchantment, Unlock) only set the
    /// target cursor at the cast; the click is CastOnThing's.
    /// </summary>
    public sealed class UWMiscSpellRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.MiscSpellRules).</summary>
        public UWMiscSpellRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// THE LASTING SPELLS OF CLASS 11 REGISTER UNDER DIFFERENT MINOR CLASSES than the ones
        /// they are cast with. The reference explicitly notes the change at each of the four
        /// places ("Note the change in mapping here"):
        ///
        ///   cast 0xB Freeze Time   -> effect 0
        ///   cast 7   Roaming Sight -> effect 1
        ///   cast 0   Speed         -> effect 2
        ///   cast 8   Telekinesis   -> effect 3
        ///
        /// This is evaluated in UWPlayerSpells.ApplyActiveSpells.
        /// </summary>
        public const int FreezeTimeEffectMinor = 0;

        /// <summary>See FreezeTimeEffectMinor. UWRoamingSight depends on this.</summary>
        public const int RoamingSightEffectMinor = 1;

        /// <summary>
        /// THE LIGHT OF A REMOTE VIEW: while Roaming
        /// Sight is among the active spells the original lights the view at level 6, whatever the
        /// player carries or casts (FixPlayerEquips, game/PLAYDATA.C:456, "if WizEye set_light(6)";
        /// WizEye comes from the active spell, parse_spells, so the slotless Roaming Sight keeps
        /// the player's own light), and the crystal ball's vision does the same (crystal_ball,
        /// game/PLAYER.C:458, FixPlayerEquips after it). Level 6 is one below the brightest row of
        /// SHADES.DAT and above Night Vision's 5, so neither turns the view monochrome.
        /// UWLighting.LightLevel applies it.
        /// </summary>
        public const int RemoteViewLightLevel = 6;

        /// <summary>See FreezeTimeEffectMinor.</summary>
        public const int SpeedEffectMinor = 2;

        /// <summary>See FreezeTimeEffectMinor.</summary>
        public const int TelekinesisEffectMinor = 3;

        /// <summary>Spell class 11.</summary>
        public const int MajorClass = 11;

        /// <summary>String block 1, our numbering: "You cannot reach that." - a target spell's
        /// object out of reach (game_sprint 0x5E in mous_in_3d's target mode); the spell keeps
        /// waiting.</summary>
        public const int TargetOutOfReachMessage = UWReachRules.CannotReachMessage;

        public const int SpeedSpell = 0x0;
        public const int DetectMonstersSpell = 0x1;
        public const int StrengthenDoorSpell = 0x2;
        public const int RemoveTrapSpell = 0x3;
        public const int NameEnchantmentSpell = 0x4;
        public const int UnlockSpell = 0x5;
        public const int CurePoisonSpell = 0x6;
        public const int RoamingSightSpell = 0x7;
        public const int TelekinesisSpell = 0x8;
        public const int TremorSpell = 0x9;
        public const int GateTravelSpell = 0xA;
        public const int FreezeTimeSpell = 0xB;
        public const int ArmageddonSpell = 0xC;

        /// <summary>
        /// Casts a class 11 spell. Returns false for an unknown spell number or when a
        /// precondition is missing (no player, no level, no free effect slot) -
        /// the caller should then behave as before.
        /// </summary>
        public bool Cast(int minorClass, int stability, IUWSpellHost host)
        {
            if (!host.HasPlayer)
                return false;

            switch (minorClass)
            {
                case SpeedSpell:
                    return host.TryAddActiveSpell(MajorClass, SpeedEffectMinor, stability);

                case DetectMonstersSpell:
                    return DetectCreatures(host, DetectRange, DetectSkill);

                // STRENGTHEN DOOR WAITS FOR A TARGET like the three object spells (xt_spells minors 2
                // to 5 all enter the target mode with the same cursor, UnderworldExhumed SPELLS.C),
                // but obj_spells has no case for it: the click on an object in
                // reach does nothing and ends the targeting (CastOnThing).
                case StrengthenDoorSpell:
                case RemoveTrapSpell:
                case NameEnchantmentSpell:
                case UnlockSpell:
                    host.BeginTargetSpell(MajorClass, minorClass);

                    return true;

                case CurePoisonSpell:
                    host.CurePoison();

                    return true;

                case RoamingSightSpell:
                    // Register it: the camera follows the EFFECT - see UWPlayerSpells.ApplyActiveSpells
                    // and UWRoamingSight.
                    //
                    // WITH ALL THREE SLOTS TAKEN THE VIEW DETACHES ANYWAY (xt_spells, UnderworldExhumed
                    // SPELLS.C: set_curmagic's result is ignored, then home_cam,
                    // attach_eye(-1) and GameInputMode += 8), with no spell that would end it. This is an
                    // original bug that ours follows on purpose. See UWRoamingSight for how one gets out.
                    if (!host.TryAddActiveSpell(MajorClass, RoamingSightEffectMinor, stability))
                        host.BeginRoamingSightWithoutSpell();

                    return true;

                case TelekinesisSpell:
                    return host.TryAddActiveSpell(MajorClass, TelekinesisEffectMinor, stability);

                case TremorSpell:
                    return Tremor(host, UWGameProfiles.Uw1.Magic);

                case GateTravelSpell:
                    return GateTravel(host, UWGameProfiles.Uw1);

                case FreezeTimeSpell:
                    return host.TryAddActiveSpell(MajorClass, FreezeTimeEffectMinor, stability);

                case ArmageddonSpell:
                    return Armageddon(host, UWGameProfiles.Uw1.Magic);

                default:
                    return false;
            }
        }

        /// <summary>
        /// A CLASS 11 SPELL ON ITS CLICKED THING, in the world or carried (null: a wall's or a frame's picture, no thing).
        ///
        /// EACH SPEAKS FOR ITSELF, as obj_spells (UnderworldExhumed SPELLS.C): Unlock says "The spell unlocks the lock." or
        /// "The spell has no discernable effect.", Name Enchantment is a look, Remove Trap on a thing without a trap says
        /// nothing, and any other minor (Strengthen Door) does nothing at all.
        ///
        /// ALL THREE TAKE A CARRIED THING as one in the world (uw1 ui/INTERACT.C:710 hands the inventory click to
        /// ObjectActor, combat/SPELLS.C:734-757 obj_spells asks nothing about where it is).
        /// </summary>
        public void CastOnThing(int minorClass, UWObject? target, bool carried)
        {
            switch (minorClass)
            {
                case UnlockSpell:
                    Unlock(target, carried);
                    break;

                case NameEnchantmentSpell:
                    NameEnchantment(target, carried);
                    break;

                case RemoveTrapSpell:
                    RemoveTrap(target, carried);
                    break;
            }
        }

        /// <summary>
        /// Unlock: picks the lock of a door, a barrel or a chest with a skill of 45 (UWLockRules.CastUnlock - the original's
        /// Unlock case hands UnlockDoor 0xFFD3). So difficulty 15 withstands it and a hard lock can resist. NO OPENING:
        /// unlocking does not open the door - the same applies to the key (see UWLockRules).
        /// </summary>
        private void Unlock(UWObject? target, bool carried)
        {
            _session.LockRules.FindLockOf(target, carried, out UWLockState? doorLock, out UWObject? containerLock);
            _session.Presentation.AddGeneralMessage(_session.LockRules.CastUnlock(doorLock,
                carried || containerLock != null ? target : null, containerLock));
        }

        /// <summary>
        /// Name Enchantment of both games (obj_spells, uw1 case 4, uw2 case 11: LookAt(target, 3), then heading 7 on what can
        /// carry the mark). The item is identified from now on (UWLoreCheck) and looked at as a carried one, by the game's own
        /// reading: a book or scroll is read, in the world too. WHAT CANNOT BE IDENTIFIED (a creature, a door, a directional
        /// thing) is described all the same, in the world as carried: LookAt describes anything lookable (UnderworldExhumed
        /// SPELLS.C and LOOK.C).
        /// </summary>
        public void NameEnchantment(UWObject? target, bool carried)
        {
            IUWUsePort? port = _session.Ports.Use;

            if (target == null || port == null || _session.Data == null)
                return;

            if (UWLoreCheck.Identify(target, _session.Data.CommonObjectProperties))
                port.SayCarriedLook(target);
            else
                port.SayPlainLook(target, carried);
        }

        /// <summary>
        /// Remove Trap (reference: trapdisarming.TrapDisarmSpell). IT DOES NOT ASK AND ROLLS WITH FIXED VALUES: 45 for
        /// detecting, 45 for disarming (obj_spells, UnderworldExhumed SPELLS.C). Against the target 8, skill_check
        /// (SKILLCHK.C) adds 0 to 30 to 37 and always grades it 2: the spell never fails and never sets the trap off. No trap
        /// on the thing: no word. A carried thing's trap is cleared, the poisoned potion's included.
        /// </summary>
        private void RemoveTrap(UWObject? target, bool carried)
        {
            if (target == null)
                return;

            if (carried)
            {
                string? line = _session.PlayerState.Record.FileUw1 != null
                    ? _session.TrapDisarming.RemoveCarriedTrapWithSpell(target) : null;

                if (!string.IsNullOrEmpty(line))
                    _session.Presentation.AddMessage(line);

                return;
            }

            UWLevel? level = _session.World.CurrentLevel;

            if (level != null && _session.TrapDisarming.SpellFinds(target, level.Masterlist))
                _session.Game.Traps.DisarmTrap(_session, target, UWTrapDisarming.SpellTrapSkill);
        }

        /// <summary>How far the spell looks: a creature counts while BOTH tile distances are
        /// BELOW this (DetectMonster_seg038_134E, called with 0x0A). The reference says eight,
        /// but the original's value is 0x0A.</summary>
        public const int DetectRange = 0x0A;

        /// <summary>The skill it searches with - fixed in the spell, not one of the player's.
        /// </summary>
        public const int DetectSkill = 0x2D;

        /// <summary>How far the track skill looks - see Track.</summary>
        public const int TrackRange = 8;

        /// <summary>
        /// THE TRACK SKILL, F9: the key calls ovr143_70 with 2, which reads the
        /// skill byte at PLAYER.DAT 0x2B + 2 (0x2D, Track) and hands it with number 0x0C to
        /// ovr143_0; for 0x0C that routine calls the same search as Detect Monsters, only with range
        /// 8 instead of 0x0A and the player's Track value instead of the spell's fixed 0x2D. No
        /// mana, no training, no other message. (Numbers 0x0A and 0x0B do nothing there, any other
        /// writes the skill's name - no key calls those.) Returns false without a player or level.
        /// </summary>
        public bool Track(IUWSpellHost host, int trackSkill)
        {
            if (!host.HasPlayer)
                return false;

            return DetectCreatures(host, TrackRange, trackSkill);
        }

        /// <summary>The difficulty is this minus the kind's stealth (GetDetectDifficulty).</summary>
        private const int DetectDifficultyBase = 0xF;

        /// <summary>
        /// How hard a creature is to notice: 0xF minus the LOW NIBBLE of critter table byte 0x1D
        /// (the same nibble the creatures use as loudness of a target,
        /// UWObjectClassProperties.Critter.LoudnessAsTarget).
        /// </summary>
        public static int GetDetectDifficulty(int stealthNibble)
        {
            return DetectDifficultyBase - (stealthNibble & 0xF);
        }

        /// <summary>
        /// THE SECOND MESSAGE: after the one for the first direction with the
        /// most finds, the original starts at a random direction and names the first OTHER one
        /// whose count is above the smaller of the most and three. So it only speaks twice when
        /// two directions hold four or more each - many from two sides. The reference took this
        /// for a bug (a compare against an overwritten value); the overwrite IS the threshold.
        /// Returns the direction, or -1.
        /// </summary>
        public static int GetSecondDirection(int[] perDirection, int first, int start)
        {
            int most = 0;

            for (int at = 0; at < perDirection.Length; at++)
                most = System.Math.Max(most, perDirection[at]);

            int threshold = System.Math.Min(most, SecondMessageThreshold);

            for (int step = 0; step < 8; step++)
            {
                int direction = (start + step) & 7;

                if (direction != first && perDirection[direction] > threshold)
                    return direction;
            }

            return -1;
        }

        /// <summary>See GetSecondDirection.</summary>
        private const int SecondMessageThreshold = 3;

        /// <summary>
        /// Detect Monsters (DetectMonster_seg038_134E): searches for creatures
        /// nearby and reports from which direction the most come.
        ///
        /// Every living creature whose tile lies less than DetectRange away on both axes is
        /// found when a check with DetectSkill against its kind's difficulty
        /// (GetDetectDifficulty) succeeds; the finds are counted by the eight compass
        /// directions. The message names the first direction with the most finds and chooses
        /// its wording by their count: one creature, a few (two to four), many (five or more).
        /// A SECOND message may follow for another direction - see GetSecondDirection.
        ///
        /// THE SECOND GAME (uw2 combat/SPELLS2.C:585) also remembers the kind of a creature found by a critical success and
        /// names the one of the reported direction in a line of its own. It has no such spell: only the track skill searches.
        ///
        /// The same search serves the track skill (Track) with a smaller range and the player's
        /// own skill value.
        /// </summary>
        private bool DetectCreatures(IUWSpellHost host, int range, int skill)
        {
            if (host.World?.Level == null)
                return false;

            UWTilePos playerTile = _session.SpellCasting.CasterTile(host);

            int[] perDirection = new int[8];
            int[] kinds = new int[8];

            // The living creatures of the whole level by their record's tile, through the world's
            // creature search. The range stays in this rule.
            List<UWCreatureRef> creatures = new List<UWCreatureRef>();

            host.World.Creatures.Find(UWTileArea.WholeLevel, UWCreatureFilter.Living, creatures);

            for (int at = 0; at < creatures.Count; at++)
            {
                int deltaX = creatures[at].RecordTile.X - playerTile.X;
                int deltaY = creatures[at].RecordTile.Y - playerTile.Y;

                if (System.Math.Abs(deltaX) >= range || System.Math.Abs(deltaY) >= range)
                    continue;

                UWObjectClassProperties.Critter kind;
                int stealth = host.Data != null && host.Data.GameData.ObjectClassProperties != null
                    && host.Data.GameData.ObjectClassProperties.TryGetCritter(creatures[at].ObjectId, out kind)
                    ? kind.LoudnessAsTarget : 0;

                UWSkillCheck.ResultEnum found = _session.SkillCheck.Check(skill, GetDetectDifficulty(stealth));

                if (!UWSkillCheck.IsSuccess(found))
                    continue;

                // The original's eight directions, not a rounded angle: a straight direction only when
                // one distance is more than twice the other (UWShrineRules.GetCardinalDirection). With
                // a rounded angle the troll camp on level 7 would count 4 north and 4 east and give
                // the second line nearly every time; the original counts 3, 2 and 3 there and gives it
                // once in 30.
                int direction = UWShrineRules.GetCardinalDirection(playerTile.X, playerTile.Y,
                    creatures[at].RecordTile.X, creatures[at].RecordTile.Y);

                perDirection[direction]++;

                if (found == UWSkillCheck.ResultEnum.CriticalSuccess)
                    kinds[direction] = creatures[at].ObjectId;
            }

            IUWPresentation shown = host.World.Presentation;

            if (System.Array.TrueForAll(perDirection, count => count == 0))
            {
                shown.AddGeneralMessage(_session.Game.Facts.Texts.NoCreatureDetectedMessage);

                return true;
            }

            foreach (string line in GetDetectionLines(_session.Texts, _session.Game.Facts.Texts, perDirection, kinds, _session.Random.Next(8)))
                shown.AddMessage(line);

            return true;
        }

        /// <summary>The lines for what was found: the first direction with the most, there the kind where one is known and the
        /// game names it, and the second direction from the random start on (GetSecondDirection). kinds holds object ids, 0
        /// for none.</summary>
        public static List<string> GetDetectionLines(UWGameTexts texts, UWTextFacts facts, int[] perDirection, int[] kinds, int start)
        {
            int best = 0;
            int most = 0;

            for (int at = 0; at < perDirection.Length; at++)
            {
                if (perDirection[at] <= most)
                    continue;

                most = perDirection[at];
                best = at;
            }

            List<string> lines = new List<string> { GetDetectionLine(texts, facts, best, most) };

            // The program keeps the kind's number within the creatures, so the first of them counts as none.
            if (facts.CreatureKindDetectedMessage >= 0 && kinds[best] > UWObjectIds.FirstCreature)
                lines.Add(texts.General(facts.CreatureKindDetectedMessage)
                    + texts.ObjectName(kinds[best], article: true, grammarCase: UWGrammarCase.Accusative) + " "
                    + texts.General(facts.FirstDirectionMessage + best) + ".");

            int second = GetSecondDirection(perDirection, best, start);

            if (second >= 0)
                lines.Add(GetDetectionLine(texts, facts, second, perDirection[second]));

            return lines;
        }

        /// <summary>One line: one, a few or many creatures, the direction and the full stop
        /// (DetectMonsterString_seg038_3307_12FD; print_monster hands it to print_path_to,
        /// sys/MISCUTIL.C:108, which ends every line with ".\n").</summary>
        private static string GetDetectionLine(UWGameTexts texts, UWTextFacts facts, int direction, int count)
        {
            int countMessage = facts.CreatureDetectedMessage + (count > 1 ? 1 : 0) + (count > 4 ? 1 : 0);

            return texts.General(countMessage) + texts.General(facts.FirstDirectionMessage + direction) + ".";
        }

        // ------------------------------------------------- Tremor

        /// <summary>The three boulders the spell drops, from UWObjectIds.LargeBoulderB on: 0x154
        /// "a_large boulder", 0x155 "a_boulder", 0x156 "a_small boulder" (names from string
        /// block 4).</summary>
        internal const int BoulderKinds = 3;

        /// <summary>How far in front of the caster the centre of the affected area lies.
        /// </summary>
        private const int TremorDistance = 5;

        /// <summary>Half the edge length of the affected area, in tiles.</summary>
        private const int TremorRadius = 3;

        /// <summary>Duration of the shaking, the value the reference uses (on
        /// UWScreenShake.LargeChannel).</summary>
        private const int TremorShakeDuration = 0x28;

        /// <summary>
        /// The rumble that goes with the shaking. MajorSpellClassB_seg038_1645 plays effect
        /// 0x12 at the caster right after it sets the screen shaking.
        /// </summary>
        public const int TremorSound = 0x12;

        /// <summary>The maximum number of boulders that fall: eight three-sided dice, so eight to
        /// twenty-four.</summary>
        internal const int TremorDiceCount = 8;

        internal const int TremorDieSides = 3;

        /// <summary>
        /// Tremor: boulders fall from the ceiling.
        ///
        /// MajorSpellClassB case 9 and QuakeSpell_seg038_3307_1211: the spell hands the tile-mode area walk the
        /// hit count DiceRoll(8, 3) (8 to 24), distance 5 and radius 3, so the area lies IN FRONT
        /// of the caster, the square from centre - 3 to centre + 4 both ways, with up to five
        /// passes (UWAreaWalk with AREA_RANDOM, the same walk as Sheet Lightning and Flame Wind:
        /// gronk_area(caster, rollem(8, 3), tremor_area, AREA_RANDOM, 5, 3), SPELLS.C xt_spells).
        /// On every struck tile QuakeSpell makes one boulder, 0x154 + RNG % 3, at sub-position 3/3
        /// and zpos 0x6E, and returns 1 even when the boulder could not be placed - every stroke
        /// uses a hit. Then the screen shakes and effect 0x12 sounds at the caster.
        ///
        /// The reference's version differs: an inverted per-tile test (it
        /// skips a tile when the roll is at or below the boulders left), one pass, the square
        /// only to centre + radius, and a boulder that could not be placed does not count. Ours follows the original.
        ///
        /// NO IMPACT DAMAGE, AS IN THE ORIGINAL (the Tremor scroll from level 6 on the goblins of level 1):
        /// they take no damage and do not even turn hostile. A rockfall is pure scenery; the boulders stay
        /// on the ground and can be picked up.
        /// </summary>
        /// <remarks>THE ONE TREMOR OF BOTH GAMES (uw2 SPELLS2.C:771 is the same gronk_area): what a struck square drops is the game's
        /// (IUWMagicVariant.TremorThing - the second game's Void drops its own things there, a higher floor slot nothing,
        /// the square still counted). magic is the casting game's.</remarks>
        public bool Tremor(IUWSpellHost host, IUWMagicVariant magic)
        {
            if (host.World?.Level == null)
                return false;

            UWLevel level = host.World.Level;

            // The dice are the rule set's (magic.tremor.*).
            UWRulesMagic.TremorRules dice = host.World.Session.Rules.Magic.Tremor;

            _session.AreaWalk.Square(level, _session.AreaSpellRules.GetCentreTile(host, TremorDistance), TremorRadius,
                _session.Random.RollDice(dice.Dice, dice.Sides), host.Cast.AttackerIndex, UWAreaWalk.RandomSquares,
                (tile, target) =>
                {
                    int thing = magic.TremorThing(host, level, tile);

                    if (thing >= 0)
                        host.World.Objects.DropBoulder(thing, tile.X, tile.Z);

                    return true;
                });

            host.World.Presentation.ShakeScreen(TremorShakeDuration);
            host.World.Presentation.PlaySoundAtPlayer(TremorSound);

            return true;
        }

        // ------------------------------------------------- Armageddon

        /// <summary>
        /// Armageddon: everything is gone.
        ///
        /// The spell clears in one go the inventory, the rune bag including the rune shelf, and
        /// ALL objects of the level - items, critters, doors, triggers. What remains
        /// is an empty stone cave. The marker for it stays set: every further level
        /// is cleared the same way on entering (see UWPlayerFile.IsArmageddon, read by UWLevelBuild).
        ///
        /// In Underworld 1 the spell additionally sets the silver tree level to zero, which
        /// disables resurrection at the silver tree (UWMagicVariantUw1.AfterArmageddon).
        ///
        /// NO MESSAGE - the original does not output one either. All of it is engine work
        /// (IUWSpellHost.Armageddon); the rune bag in the record is cleared here.
        /// </summary>
        /// <remarks>THE ONE ARMAGEDDON OF BOTH GAMES (cluster 2): the world's part (IUWSpellHost.Armageddon) between the game's own
        /// steps (IUWMagicVariant.BeforeArmageddon, AfterArmageddon: the first game's level and player data's runes before,
        /// the second game's rune bag and record bit after - each in the order it had).</remarks>
        public bool Armageddon(IUWSpellHost host, IUWMagicVariant magic)
        {
            if (!magic.BeforeArmageddon(host))
                return false;

            host.Armageddon();
            magic.AfterArmageddon(host);

            return true;
        }

        // ------------------------------------------------- Gate Travel

        /// <summary>
        /// Gate Travel: puts the player where the moonstone lies.
        ///
        /// Which level that is on is kept up to date while playing (UWStoryFlags.MoonstoneLevel,
        /// see UWMoonstoneRules). If it says zero, there is no reachable stone and the spell
        /// only reports that.
        ///
        /// DEVIATION: the original first teleports to the target level and then lets a
        /// follow-up step search for the stone (CallBackGateTravel_ovr143_15F4). We search for
        /// it beforehand - the level data are all in memory anyway - and jump to the right place
        /// directly. If none is found, the player stays put instead of landing in the middle of
        /// a foreign level.
        /// </summary>
        /// <remarks>THE ONE GATE TRAVEL OF BOTH GAMES (cluster 2; uw2 SPELLS2.C:775 the same search): the moonstone's level and the
        /// move are the game's (IUWMagicVariant.GateTravelLevel, GateTravelTo), so are the words for none. Without the
        /// game's levels nothing happens (false), as the first game's had it.</remarks>
        public bool GateTravel(IUWSpellHost host, IUWGameProfile game)
        {
            IUWMagicVariant magic = game.Magic;

            if (host.Data == null || host.Data.Session.World.Levels == null)
                return false;

            int level = magic.GateTravelLevel(host);
            UWObject? stone = level > 0 && level <= host.Data.Session.World.Levels.Count
                ? UWMoonstoneRules.FindHolderInLevel(host.Data.Session.World.Levels[level - 1]) : null;

            if (stone == null)
            {
                host.World.Presentation.AddGeneralMessage(game.Facts.Magic.NoMoonstoneString);

                return true;
            }

            magic.GateTravelTo(host, level, stone);

            return true;
        }
    }
}
