#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The rune spells: which rune sequence yields which spell.
    ///
    /// ORIGIN: the table comes from UnderworldGodot, where it was disassembled from the
    /// original. Only pure table values are adopted, no derived logic -
    /// that is the part of this source that is reliable.
    ///
    /// Two independent checks from the game data itself: spell 0 carries runes 8 and 11,
    /// i.e. In Lor - the light. Spell 5 carries 20 and 15, i.e. Uus Por, and string block 3
    /// says "Uus Por for large jumps".
    ///
    /// The rune sequence is stored as one number with five bits per slot:
    /// (first &lt;&lt; 10) + (second &lt;&lt; 5) + third. An empty slot is 24 - directly
    /// after Ylem, the last rune. The five entries with sequence 25368 are thus
    /// empty three times: these are spells that CANNOT be cast via runes (they live in
    /// enchanted items) and are skipped during lookup.
    /// </summary>
    public sealed class UWRunicMagic
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.RunicMagic).</summary>
        public UWRunicMagic(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The value of an empty slot in the rune sequence.</summary>
        public const int EmptyRune = 24;

        /// <summary>The sequence of three empty slots. Entries with this value are not
        /// rune spells.</summary>
        public const int EmptySequence = (EmptyRune << 10) + (EmptyRune << 5) + EmptyRune;

        /// <summary>The mana a spell costs per circle: In Lor, circle 1, costs 3, as in the original.</summary>
        public const int ManaPerCircle = 3;

        public struct Spell
        {
            public readonly int Index;

            public readonly int MajorClass;

            public readonly int MinorClass;

            public readonly int RuneSequence;

            public Spell(int index, int majorClass, int minorClass, int runeSequence)
            {
                Index = index;
                MajorClass = majorClass;
                MinorClass = minorClass;
                RuneSequence = runeSequence;
            }
        }

        /// <summary>The spell circle, one to eight: the game's spells per circle (UWMagicFacts.SpellsPerCircle) share
        /// one.</summary>
        public int CircleOf(Spell spell)
        {
            int level = 1 + (spell.Index / _session.Game.Facts.Magic.SpellsPerCircle);

            return level > 8 ? 1 : level;
        }

        /// <summary>The circle times the rule set's magic.manaPerCircle (ManaPerCircle by default).</summary>
        public int ManaCostOf(Spell spell)
        {
            return CircleOf(spell) * _session.Rules.Magic.ManaPerCircle;
        }

        /// <summary>The first game's table; AllSpells is the running game's.</summary>
        public static IReadOnlyList<Spell> FirstGameSpells => s_spells;

        private static readonly Spell[] s_spells =
        {
            new Spell(0, 0, 131, 8568),
            new Spell(1, 2, 2, 1298),
            new Spell(2, 5, 1, 14648),
            new Spell(3, 8, 1, 8599),
            new Spell(4, 3, 2, 18680),
            new Spell(5, 1, 1, 20984),
            new Spell(6, 3, 1, 600),
            new Spell(7, 1, 2, 17519),
            new Spell(8, 4, 2, 8236),
            new Spell(9, 11, 1, 22936),
            new Spell(10, 7, 1, 16472),
            new Spell(11, 8, 3, 8504),
            new Spell(12, 11, 0, 18031),
            new Spell(13, 3, 3, 1611),
            new Spell(14, 0, 133, 16760),
            new Spell(15, 5, 2, 14552),
            new Spell(16, 11, 2, 18744),
            new Spell(17, 2, 67, 8792),
            new Spell(18, 1, 68, 24056),
            new Spell(19, 4, 4, 8600),
            new Spell(20, 1, 3, 7672),
            new Spell(21, 7, 4, 13720),
            new Spell(22, 3, 70, 18616),
            new Spell(23, 11, 3, 312),
            new Spell(24, 5, 3, 15544),
            new Spell(25, 7, 2, 76),
            new Spell(26, 11, 4, 15063),
            new Spell(27, 3, 5, 6735),
            new Spell(28, 11, 5, 4856),
            new Spell(29, 11, 6, 440),
            new Spell(30, 4, 15, 21772),
            new Spell(31, 6, 66, 21958),
            new Spell(32, 11, 10, 22063),
            new Spell(33, 7, 5, 143),
            new Spell(34, 0, 134, 21771),
            new Spell(35, 11, 8, 14839),
            new Spell(36, 1, 5, 21743),
            new Spell(37, 7, 3, 8593),
            new Spell(38, 8, 4, 10648),
            new Spell(39, 3, 68, 22091),
            new Spell(40, 6, 3, 21526),
            new Spell(41, 6, 129, 14352),
            new Spell(42, 2, 69, 8882),
            new Spell(43, 11, 9, 22007),
            new Spell(44, 11, 7, 14838),
            new Spell(45, 6, 68, 5368),
            new Spell(46, 11, 11, 632),
            new Spell(47, 11, 12, 21826),
            new Spell(48, 6, 5, 25368),
            new Spell(49, 5, 4, 25368),
            new Spell(50, 11, 13, 25368),
            new Spell(51, 10, 3, 25368),
            new Spell(52, 10, 9, 25368),
        };

        /// <summary>
        /// Icon number in SPELLS.GR per major class, adopted from the reference. 0x80 means:
        /// no icon. The result is offset plus minor class.
        ///
        /// Check: Light is major class 0, minor class 3, so 0x0E + 3 = 17 - and image 17 in
        /// SPELLS.GR is the torch.
        ///
        /// The MINUS ONE for class 1 is a real offset, not a missing value: the
        /// movement spells carry minor classes one to five and thus land on
        /// images zero to four.
        /// </summary>
        private static readonly int[] s_iconOffsets =
        {
            0x0E, -1, 0x0D, 0x04, 0x80, 0x80, 0x80, 0x80,
            0x80, 0x80, 0x80, 0x0B, 0x80, 0x80, 0x80, 0x80
        };

        /// <summary>
        /// Which object a spell projectile of major class 5 is, by its minor class.
        ///
        /// The reference lists the values 7, 5, 4, 6 and adds sixteen. Each of the four
        /// numbers has been cross-checked against our own data: 23 is "a magic missile",
        /// 21 "a lightning bolt", 20 "a fireball", 22 "acid" (string block 4).
        /// </summary>
        private static readonly int[] s_projectileIds = { 23, 21, 20, 22 };

        /// <summary>Object number of the projectile, or -1 if there is none for this
        /// minor class.</summary>
        public static int GetProjectileId(int minorClass)
        {
            int index = minorClass - 1;

            return index >= 0 && index < s_projectileIds.Length ? s_projectileIds[index] : -1;
        }

        /// <summary>
        /// What a projectile is replaced with on impact, or -1 for nothing.
        ///
        /// The reference keeps two tables for this: only fireball (20) and
        /// lightning bolt (21) are replaced. The MAGIC MISSILE is NOT listed there - it hits without
        /// an effect, and that is exactly how it is in the original.
        ///
        /// 450 is "an explosion" in string block 4 and fits. The 453 for the lightning bolt
        /// also comes from the reference; its name in block 4 is "a splash", but it is the lightning
        /// flash: the second game's mts_doanim turns the bolt into ITEM_LIGHTNING_1C5 (uw2 EFFECT.C).
        /// The second game's other fireball 0x1D explodes as the first.
        /// </summary>
        public static int GetProjectileImpactId(int projectileId)
        {
            switch (projectileId)
            {
                case 20:
                case UWObjectDamageRules.SecondFireballObjectId:
                    return 450;

                case 21:
                    return 453;

                default:
                    return -1;
            }
        }

        /// <summary>
        /// Which damage type a projectile's hit deals - used to decide whether the target resists
        /// it (see UWDamageTypes).
        ///
        /// FROM THE TABLE (missile_newhit, UnderworldExhumed OBJPHYS.C): the hit
        /// passes the negated third byte of the projectile's OBJECTS.DAT ranged entry, read as a
        /// signed byte, to missile_thwack as an unsigned char. The four spell projectiles carry
        /// (UW1 data): fireball 0xF5 -> 0x0B (magic and fire), lightning bolt
        /// 0xDD -> 0x23 (magic and the cold bit), acid 0xF0 -> 0x10 (poison), magic missile 0xBD
        /// -> 0x43 (magic and missile); the physical missiles 0xC0 -> 0x40. The impact square's
        /// damage is separate (UWObjectDamageRules).
        /// </summary>
        public static int GetProjectileDamageType(int projectileId, UWObjectProperties? properties)
        {
            if (properties == null)
                return UWDamageTypes.None;

            int ammo = unchecked((sbyte)properties.GetRangedType(projectileId));

            return unchecked((byte)-ammo);
        }

        /// <summary>From this value on there is no icon.</summary>
        public const int NoIcon = 0x80;

        public static int GetIconIndex(int majorClass, int minorClass)
        {
            if (majorClass < 0 || majorClass >= s_iconOffsets.Length)
                return NoIcon;

            int offset = s_iconOffsets[majorClass];

            if (offset >= NoIcon)
                return NoIcon;

            int icon = offset + minorClass;

            return icon < 0 || icon >= NoIcon ? NoIcon : icon;
        }

        /// <summary>The minor class carries in its upper bits how long the spell lasts.
        /// The lower six bits remain as the actual minor class.</summary>
        public static int GetEffectMinor(int minorClass)
        {
            return minorClass & 0x3F;
        }

        public static int GetStabilityClass(int minorClass)
        {
            return minorClass & 0xC0;
        }

        /// <summary>
        /// For the AREA SPELLS (major class 6) the same upper two bits do not carry the
        /// duration but the TARGET TYPE - what the effect applies to at all:
        ///
        ///   0x00  creatures only                          (Confusion)
        ///   0x40  tiles only                              (Sheet Lightning, Flame Wind)
        ///   0x80  tiles and everything lying on them       (Reveal)
        ///
        /// Same bits, two meanings - the major class decides which applies. The
        /// separate method exists so that the call site shows which of the
        /// two is meant. See UWAreaSpellRules.
        /// </summary>
        public static int GetAreaTargetType(int minorClass)
        {
            return minorClass & 0xC0;
        }

        /// <summary>All entries of the table, in their order.</summary>
        public IReadOnlyList<Spell> AllSpells
        {
            get { return _session.Game.Facts.Magic.Spells; }
        }

        /// <summary>The 24 runes in rune number order (the alphabet of the rune bag).</summary>
        public static readonly string[] RuneNames =
        {
            "An", "Bet", "Corp", "Des", "Ex", "Flam", "Grav", "Hur",
            "In", "Jux", "Kal", "Lor", "Mani", "Nox", "Ort", "Por",
            "Quas", "Rel", "Sanct", "Tym", "Uus", "Vas", "Wis", "Ylem"
        };

        /// <summary>The runes of a sequence as names, "In Lor"; empty for a spell without
        /// runes.</summary>
        public static string DescribeRunes(int sequence)
        {
            string result = string.Empty;

            for (int shift = 10; shift >= 0; shift -= 5)
            {
                int rune = (sequence >> shift) & 0x1F;

                if (rune >= RuneNames.Length)
                    continue;

                result += (result.Length > 0 ? " " : string.Empty) + RuneNames[rune];
            }

            return result;
        }

        /// <summary>Encodes three rune slots into a sequence. Empty slots as EmptyRune.</summary>
        public static int GetSequence(int first, int second, int third)
        {
            return (first << 10) + (second << 5) + third;
        }

        /// <summary>Looks up the spell for a rune sequence. Returns false if there is none -
        /// the original then reports "Not a spell".</summary>
        public bool TryGetSpell(int sequence, out Spell spell)
        {
            spell = default(Spell);

            if (sequence == EmptySequence)
                return false;

            foreach (Spell candidate in AllSpells)
            {
                if (candidate.RuneSequence != sequence || candidate.RuneSequence == EmptySequence)
                    continue;

                spell = candidate;

                return true;
            }

            return false;
        }

        /// <summary>
        /// The picture a rune spell shows itself by where the player chooses one: a missile's object in OBJECTS.GR, a lasting
        /// spell's in SPELLS.GR as the active spell shows it; false for a spell with none. The table's minor class carries
        /// the duration in its upper bits, the picture goes by the effect alone.
        ///
        /// CLASS 11's minor is the spell's own number, not an effect: only four of them last (Speed, Roaming Sight,
        /// Telekinesis, Freeze Time) and show the picture of the effect they add, in both games.
        /// </summary>
        public bool TryGetPicture(int sequence, out UWTexture.TextureTypes type, out int index)
        {
            type = UWTexture.TextureTypes.SPELLS;
            index = -1;

            if (!TryGetSpell(sequence, out Spell spell))
                return false;

            int minor = GetEffectMinor(spell.MinorClass);

            if (spell.MajorClass == UWSpellCasting.ProjectileMajorClass)
            {
                type = UWTexture.TextureTypes.OBJECTS;
                index = _session.Game.Magic.GetProjectileId(minor);

                return index >= 0;
            }

            if (spell.MajorClass == UWMiscSpellRules.MajorClass)
            {
                switch (minor)
                {
                    case UWMiscSpellRules.SpeedSpell: minor = UWMiscSpellRules.SpeedEffectMinor; break;
                    case UWMiscSpellRules.RoamingSightSpell: minor = UWMiscSpellRules.RoamingSightEffectMinor; break;
                    case UWMiscSpellRules.TelekinesisSpell: minor = UWMiscSpellRules.TelekinesisEffectMinor; break;
                    case UWMiscSpellRules.FreezeTimeSpell: minor = UWMiscSpellRules.FreezeTimeEffectMinor; break;
                    default: return false;
                }
            }
            else if (spell.MajorClass > UWSpellCasting.LastLastingMajorClass)
                return false;

            index = _session.Game.Magic.SpellPicture(spell.MajorClass, minor);

            return index >= 0;
        }

        /// <summary>The name of a spell is in string block 6 from entry 256 in the game's numbering,
        /// i.e. 257 plus the spell number in our parsed blocks, which lie one entry higher.</summary>
        public static string GetName(Spell spell, UWStrings strings)
        {
            return strings.TryGetString(6, 257 + spell.Index, out string? name)
                ? name.Trim() : string.Empty;
        }
    }
}
