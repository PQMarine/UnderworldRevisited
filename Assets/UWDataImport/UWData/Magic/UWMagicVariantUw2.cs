#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S MAGIC STEPS (UW2 plan phase 4, list item 3): its spell table of 64 rune spells and five
    /// that live in things, eight to a circle; Casting against three times the circle, the rule set's; no spell above
    /// circle 3 in Britannia; a target spell paid when it is released; its own sounds and strings (uw2 combat/RUNES.C,
    /// SPELLS.C). IsBuilt says which classes run so far, step by step.
    /// </summary>
    public sealed class UWMagicVariantUw2 : IUWMagicVariant
    {
        private const int LevelsPerWorld = 8;

        /// <summary>Class 5's last minor: 1 to 4 fly straight, 5 the homing dart and 6 the snowball.</summary>
        public const int LastMissile = 6;

        /// <summary>Britannia allows no more (RUNES.C:232).</summary>
        private const int LastCircleInBritannia = 3;

        private const int FailStrings = 0xE1 + 1;

        private const int NotReadyString = 0xB + 1;

        private const int HealedMessage = 0x124 + 1;

        private const int NoSound = 0xFF;

        /// <summary>Stage 1: light, motion, armour, protection, healing.</summary>
        private const int LastLastingOrHealClass = 4;

        /// <summary>Iron Flesh's glaze (do_spell, SPELLS.C:97): class 2 minor 5 while the djinn quest stands at 4,
        /// "The baked mud hardens into a clear glaze."</summary>
        private const int IronFleshMinor = 5;

        private const int DjinnMudStage = 4;

        private const int DjinnGlazedStage = 5;

        private const int GlazeString = 0x14F + 1;

        /// <summary>spells[] (uw2 combat/SPELLS.C:1033): index, class, minor and runes as the game's data has them.</summary>
        private static readonly UWRunicMagic.Spell[] s_spells =
        {
            new UWRunicMagic.Spell(0, 8, 1, 8599),
            new UWRunicMagic.Spell(1, 3, 1, 1480),
            new UWRunicMagic.Spell(2, 5, 1, 14648),
            new UWRunicMagic.Spell(3, 2, 2, 1298),
            new UWRunicMagic.Spell(4, 7, 13, 22840),
            new UWRunicMagic.Spell(5, 0, 131, 8568),
            new UWRunicMagic.Spell(6, 1, 6, 20591),
            new UWRunicMagic.Spell(7, 11, 3, 1732),
            new UWRunicMagic.Spell(8, 7, 1, 16472),
            new UWRunicMagic.Spell(9, 3, 10, 16386),
            new UWRunicMagic.Spell(10, 5, 5, 15049),
            new UWRunicMagic.Spell(11, 4, 2, 8236),
            new UWRunicMagic.Spell(12, 8, 2, 8361),
            new UWRunicMagic.Spell(13, 1, 2, 17519),
            new UWRunicMagic.Spell(14, 1, 1, 20984),
            new UWRunicMagic.Spell(15, 11, 13, 16791),
            new UWRunicMagic.Spell(16, 7, 0, 9624),
            new UWRunicMagic.Spell(17, 11, 6, 440),
            new UWRunicMagic.Spell(18, 7, 8, 302),
            new UWRunicMagic.Spell(19, 5, 2, 14552),
            new UWRunicMagic.Spell(20, 0, 133, 16760),
            new UWRunicMagic.Spell(21, 6, 133, 322),
            new UWRunicMagic.Spell(22, 11, 0, 18031),
            new UWRunicMagic.Spell(23, 1, 68, 24056),
            new UWRunicMagic.Spell(24, 6, 135, 8197),
            new UWRunicMagic.Spell(25, 4, 4, 8600),
            new UWRunicMagic.Spell(26, 3, 11, 13623),
            new UWRunicMagic.Spell(27, 7, 10, 312),
            new UWRunicMagic.Spell(28, 3, 70, 18616),
            new UWRunicMagic.Spell(29, 2, 67, 8792),
            new UWRunicMagic.Spell(30, 7, 7, 22936),
            new UWRunicMagic.Spell(31, 3, 5, 6735),
            new UWRunicMagic.Spell(32, 1, 3, 20719),
            new UWRunicMagic.Spell(33, 5, 3, 15544),
            new UWRunicMagic.Spell(34, 7, 11, 15063),
            new UWRunicMagic.Spell(35, 7, 12, 4856),
            new UWRunicMagic.Spell(36, 7, 2, 76),
            new UWRunicMagic.Spell(37, 8, 3, 8809),
            new UWRunicMagic.Spell(38, 7, 9, 18007),
            new UWRunicMagic.Spell(39, 11, 8, 14839),
            new UWRunicMagic.Spell(40, 7, 3, 16950),
            new UWRunicMagic.Spell(41, 6, 66, 21958),
            new UWRunicMagic.Spell(42, 0, 134, 21771),
            new UWRunicMagic.Spell(43, 7, 15, 22063),
            new UWRunicMagic.Spell(44, 4, 15, 21772),
            new UWRunicMagic.Spell(45, 3, 68, 22091),
            new UWRunicMagic.Spell(46, 13, 7, 22680),
            new UWRunicMagic.Spell(47, 7, 5, 143),
            new UWRunicMagic.Spell(48, 6, 131, 21526),
            new UWRunicMagic.Spell(49, 7, 14, 21975),
            new UWRunicMagic.Spell(50, 6, 129, 14352),
            new UWRunicMagic.Spell(51, 6, 134, 9464),
            new UWRunicMagic.Spell(52, 8, 5, 10252),
            new UWRunicMagic.Spell(53, 11, 9, 22007),
            new UWRunicMagic.Spell(54, 11, 1, 21655),
            new UWRunicMagic.Spell(55, 8, 6, 14822),
            new UWRunicMagic.Spell(56, 6, 132, 5368),
            new UWRunicMagic.Spell(57, 1, 5, 21743),
            new UWRunicMagic.Spell(58, 11, 11, 632),
            new UWRunicMagic.Spell(59, 2, 69, 8882),
            new UWRunicMagic.Spell(60, 11, 2, 21912),
            new UWRunicMagic.Spell(61, 11, 7, 14838),
            new UWRunicMagic.Spell(62, 7, 6, 21804),
            new UWRunicMagic.Spell(63, 11, 12, 21826),
            new UWRunicMagic.Spell(64, 6, 5, 25368),
            new UWRunicMagic.Spell(65, 5, 4, 25368),
            new UWRunicMagic.Spell(66, 11, 13, 25368),
            new UWRunicMagic.Spell(67, 10, 3, 25368),
            new UWRunicMagic.Spell(68, 10, 9, 25368),
        };

        /// <summary>The packed number's bits (cast, uw2 SPELLS.C:59-72).</summary>
        public const int PackedSpellBits = 0xC0;

        /// <summary>The class a packed number's bits 6-7 count from.</summary>
        public const int PackedSpellFirstClass = 12;

        /// <summary>
        /// A PACKED SPELL NUMBER: the yeti casts 73 (0x49), class 13 minor 9 - the snowball; the acid slug and the
        /// despoiler 72, the acid; the brain creature 66 and 68. A packed number is not a place in the 69 spells.
        /// </summary>
        public bool TryUnpackSpell(int packed, out UWRunicMagic.Spell spell)
        {
            spell = default;

            if ((packed & PackedSpellBits) == 0)
                return false;

            spell = new UWRunicMagic.Spell(-1, PackedSpellFirstClass + ((packed & PackedSpellBits) >> 6), packed & 0x3F, 0);

            return true;
        }

        /// <summary>Stage 1 the classes up to 4; stage 2 part A the backfire, mana, class 11 (but Roaming Sight)
        /// and class 13 (but Mind Blast and the two missiles); part B the area spells, class 6; part C1 the four
        /// missiles that fly straight, class 5 minors 1 to 4 (magic arrow, lightning bolt, fireball, acid); C2 the homing
        /// dart and the snowball, and class 13's acid and snowball.</summary>
        public bool IsBuilt(UWRunicMagic.Spell spell)
        {
            int minor = UWRunicMagic.GetEffectMinor(spell.MinorClass);

            switch (spell.MajorClass)
            {
                case UWSpellCasting.BackfireMajorClass:
                case UWSpellCasting.ManaMajorClass:
                    return true;

                case UWExtraSpellRulesUw2.MajorClass:
                    return UWExtraSpellRulesUw2.IsBuilt(minor);

                case UWSpecialSpellRulesUw2.MajorClass:
                    return UWSpecialSpellRulesUw2.IsBuilt(minor);

                case UWAreaSpellRulesUw2.MajorClass:
                    return UWAreaSpellRulesUw2.IsBuilt(minor);

                case UWSpellCasting.ProjectileMajorClass:
                    return minor >= 1 && minor <= LastMissile;

                case UWSpellCasting.TargetMajorClass:
                    return UWTargetSpellRulesUw2.IsBuilt(minor) || UWObjectSpellRulesUw2.IsBuilt(minor);

                case UWSummonSpellRules.MajorClass:
                    return UWSummonSpellRulesUw2.IsBuilt(minor);

                default:
                    return spell.MajorClass <= LastLastingOrHealClass;
            }
        }

        /// <summary>Classes 11 and 13 by the second game's own tables (do_spell's cases return 1: they always take);
        /// Iron Flesh's glaze before the shared lasting spell.</summary>
        public bool TryApplyOwn(UWRunicMagic.Spell spell, int minor, IUWSpellHost host, out bool took)
        {
            took = true;

            switch (spell.MajorClass)
            {
                case UWExtraSpellRulesUw2.MajorClass:
                    host.World.Session.ExtraSpellRulesUw2.Cast(minor, host.World.Session.SpellCasting.RollStability(UWRunicMagic.GetStabilityClass(spell.MinorClass)), host);

                    if (host.HasPlayer)
                        host.RefreshSpellIcons();

                    return true;

                case UWSpecialSpellRulesUw2.MajorClass:
                    host.World.Session.SpecialSpellRulesUw2.Cast(minor, host);

                    return true;

                // Stage 2 part B, the area spells by the second game's table (do_spell's case 6 always takes).
                case UWAreaSpellRulesUw2.MajorClass:
                    host.World.Session.AreaSpellRulesUw2.Cast(spell.MinorClass, host);

                    return true;

                // Part E, creat_spell by the second game's minors (do_spell's case 8 always takes).
                case UWSummonSpellRules.MajorClass:
                    host.World.Session.SummonSpellRulesUw2.Cast(minor, host);

                    return true;

                case UWSpellCasting.ArmourMajorClass:
                    if (minor == IronFleshMinor && host is IUWSpellHostUw2 player && host.HasPlayer
                        && player.Record.XClock(UWPlayerRecordUw2.DjinnClock) == DjinnMudStage)
                    {
                        host.World.Presentation.AddGeneralMessage(GlazeString);
                        player.Record.SetXClock(UWPlayerRecordUw2.DjinnClock, DjinnGlazedStage);
                    }

                    break;
            }

            took = false;

            return false;
        }

        public bool MayCast(IUWSpellHost host)
        {
            return host.CanAct;
        }

        public bool MayCastHere(IUWSpellHost host, int circle)
        {
            UWLevel? level = host.World?.Level;

            return level == null || (level.LevelNumber - 1) / LevelsPerWorld != 0 || circle <= LastCircleInBritannia;
        }

        /// <summary>release_missile's items, plus FIRST_MISSILE (uw2 SPELLS.C:248): 1 magic arrow, 2 lightning bolt,
        /// 3 fireball, 4 acid, 5 homing dart (Deadly Seeker), 6 snowball.</summary>
        private static readonly int[] s_projectiles = { 0x17, 0x15, 0x14, 0x16, 0x1B, 0x1C };
        public int GetProjectileId(int effectMinor)
        {
            return effectMinor >= 1 && effectMinor <= s_projectiles.Length ? s_projectiles[effectMinor - 1] : -1;
        }

        public int SpellPicture(int majorClass, int effectMinor)
        {
            int picture = UWPlayerRecordUw2.SpellPicture(majorClass, effectMinor);

            return picture < UWPlayerRecordUw2.NoSpellPicture ? picture : -1;
        }

        /// <summary>SPELLC_MISSILE and SPELLC_1AREA keep the cost until they are released (RUNES.C:249).</summary>
        public bool PaysOnRelease(UWRunicMagic.Spell spell)
        {
            return spell.MajorClass == UWSpellCasting.ProjectileMajorClass || spell.MajorClass == UWSpellCasting.TargetMajorClass;
        }

        public void TooSoon(IUWSpellHost host)
        {
            host.World.Presentation.PlaySoundAtPlayer(UWSpellCasting.TooSoonSound);
            host.World.Presentation.AddGeneralMessage(NotReadyString);
        }

        public void PlayCastSound(IUWSpellHost host, UWRunicMagic.Spell spell)
        {
            int sound = CastSound(spell.MajorClass, spell.MinorClass);

            if (sound != NoSound)
                host.World.Presentation.PlaySoundAtPlayer(sound);
        }

        /// <summary>player_cast's switch (RUNES.C:255).</summary>
        private static int CastSound(int spellClass, int minor)
        {
            switch (spellClass)
            {
                case 0:
                case 3:
                    return 0x2A;

                case 2:
                    return 0x2C;

                case 5:
                    return NoSound;

                case 6:
                    return minor != 0x81 ? 0x2B : 0x2A;

                case 7:
                    return minor == 0 || minor == 2 || minor == 6 || minor == 8 ? 0x2B : 0x2A;

                case 8:
                    if (minor == 5)
                        return 0x29;

                    break;

                case 1:
                case 4:
                case 9:
                case 10:
                case 11:
                    break;

                default:
                    return 0x10;
            }

            return minor == 0xC ? 0x29 : minor == 9 ? 0x28 : 0x10;
        }

        /// <summary>target_spells (minors 0 to 7) or obj_spells (8 to 15) on the thing; the held mana is paid when the handler
        /// took.</summary>
        public void CastOnTarget(UWGameSession session, int minor, int major, int heldMana, IUWSpellHost? host, UWObject? target,
            bool carried)
        {
            if (target == null)
                return;

            bool took;

            if (minor == UWObjectSpellRulesUw2.StudyMonster)
                took = StudyMonster(session, target, host);
            else if (minor < UWTargetSpellRulesUw2.LastCreatureSpell)
                took = session.TargetSpellRulesUw2.Cast(minor, target, host);
            else
                took = session.ObjectSpellCastUw2.Cast(minor, target, carried, host);

            if (took && heldMana > 0 && host != null)
                host.SpendMana(heldMana);
        }

        /// <summary>sp_study_monster: its lines on a creature, a skull or a wisp (UWObjectSpellRulesUw2.StudyLines); anything
        /// else and it does not take.</summary>
        private bool StudyMonster(UWGameSession session, UWObject target, IUWSpellHost? host)
        {
            int hitPoints = host != null && host.World != null && UWObjectIds.Major(target.ID) == UWObjectIds.CreatureMajorClass
                ? host.World.Creatures.HitPointsOf(host.World.Creatures.IndexOf(target)) : 0;
            System.Collections.Generic.List<string>? lines = session.ObjectSpellRulesUw2.StudyLines(target, hitPoints);

            if (lines == null)
                return false;

            foreach (string line in lines)
                session.Presentation.AddMessage(line);

            return true;
        }

        /// <summary>The first game's boulders, in the Void its own things (SPELLS2.C:667, UWExtraSpellRulesUw2.VoidThing).</summary>
        public int TremorThing(IUWSpellHost host, UWLevel level, UWTile tile)
        {
            return UWExtraSpellRulesUw2.WorldOf(level.LevelNumber) == UWExtraSpellRulesUw2.VoidWorld
                ? UWExtraSpellRulesUw2.VoidThing(tile)
                : UWObjectIds.LargeBoulderB + host.World.Session.Random.Next(UWMiscSpellRules.BoulderKinds);
        }

        /// <summary>The first of the record's two places (SPELLS2.C:775, do_mstone).</summary>
        public int GateTravelLevel(IUWSpellHost host)
        {
            return host is IUWSpellHostUw2 player ? player.Record.Moonstone(0) : 0;
        }
        public void GateTravelTo(IUWSpellHost host, int level, UWObject stone)
        {
            ((IUWSpellHostUw2)host).MovePlayer(level, new UWTilePos(stone.TileX, stone.TileY));
        }

        public bool BeforeArmageddon(IUWSpellHost host)
        {
            return true;
        }

        /// <summary>The bag and the record's bit, after the world's part (UWPlayerCaster.Armageddon: the inventory, the
        /// level's objects, the shelf).</summary>
        public void AfterArmageddon(IUWSpellHost host)
        {
            IUWSpellHostUw2 player = (IUWSpellHostUw2)host;

            player.Record.ClearRuneBag();
            player.Record.SetArmageddon();
        }

        /// <summary>This game's UWMagicFacts.</summary>
        public static readonly UWMagicFacts Facts = new UWMagicFacts(
            spells: s_spells,
            spellsPerCircle: 8,
            failStringBase: FailStrings,
            healedString: HealedMessage,
            targetsByClick: true,
            noMoonstoneString: UWExtraSpellRulesUw2.NoMoonstoneString,
            castSpellsLearned: false,
            voidRefusesMagic: false,
            noRoomToReleaseString: 0x10F + 1);
    }
}
