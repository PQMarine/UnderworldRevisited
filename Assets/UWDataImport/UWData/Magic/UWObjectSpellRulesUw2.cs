#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TARGET SPELLS ON A THING (Underworld Exhumed uw2 combat/SPELLS.C
    /// obj_spells, SPELLS2.C sp_study_monster and mendable, game/SKILLS.C DetectedTrap and RemoveTrap): class 7 minors 7 to 15,
    /// on the thing the player clicks in the target mode (UWSessionCasting.CastOnTarget), in the world or in the inventory.
    ///
    ///   minor  spell              what it does                                                       mana when
    ///   7      Study Monster      kind, vitality, poison, spells, resistances (target_spells)        it took
    ///   8      Dispel Rune        a rune of flame or stasis goes; "That is not a rune."              a rune
    ///   9      Mending            a mendable thing to quality 63; "...no noticeable effect."         it mended
    ///   10     Remove Trap        a trap found with 45 is disarmed with 45                           always
    ///   11     Name Enchantment   a look with full lore, the thing marked identified                 always
    ///   12     Open               checkLock with 45: "The spell unlocks the lock." or not            always
    ///   13     Detect Trap        "You have detected a trap." or "You detect no traps."              always
    ///   14     Enchantment        sp_enchant: a tier, charges or the blast
    ///   15     Gate Travel        on a moonstone: to the other one                                   a moonstone
    ///
    /// This class holds the numbers and the choices; UWObjectSpellCastUw2 runs them on the clicked thing.
    /// </summary>
    public sealed class UWObjectSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ObjectSpellRulesUw2).</summary>
        public UWObjectSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int StudyMonster = UWTargetSpellRulesUw2.StudyMonster;

        public const int DispelRune = 8;

        public const int Mending = 9;

        public const int RemoveTrap = 10;

        public const int NameEnchantment = 11;

        public const int Open = 12;

        public const int DetectTrap = 13;

        public const int Enchantment = 14;

        public const int GateTravel = 15;

        /// <summary>D2, and Enchantment since D2b (UWEnchantSpellRulesUw2).</summary>
        public static bool IsBuilt(int minor)
        {
            return minor >= StudyMonster && minor <= GateTravel;
        }

        // ------------------------------------------------- Strings (block 1 by the project's numbering, original + 1)

        public const int NotARuneString = 0x12E + 1;

        /// <summary>"The spell repairs the " - then the thing's name and string 0x60.</summary>
        public const int RepairsString = 0x12F + 1;

        public const int NoNoticeableEffectString = 0x142 + 1;

        public const int UnlocksString = 0x11E + 1;

        public const int NoDiscernableEffectString = 0x11F + 1;

        public const int DetectedTrapString = 0x130 + 1;

        public const int NoTrapsString = 0x131 + 1;

        public const int NotAMoonstoneString = 0x143 + 1;

        public const int MoonstoneNotAvailableString = 0x121 + 1;

        public const int PeriodString = 0x60 + 1;

        /// <summary>" was successfully disarmed." after "The trap on the thing".</summary>
        public const int DisarmedString = 0x168 + 1;

        /// <summary>"Your bumbling attempts have set off the " - then the trap's name and the period.</summary>
        public const int SetOffString = 0x166 + 1;

        public const int UnableToDefuseString = 0x167 + 1;

        /// <summary>'This creature is ', 'This powerful creature is ', 'This undead creature is ', 'This powerful undead
        /// creature is ' (0x135 + flags).</summary>
        public const int StudyFirstString = 0x135 + 1;

        public const int VitalityString = 0x139 + 1;

        public const int PoisonousString = 0x13C + 1;

        public const int ResistantString = 0x13D + 1;

        public const int CanUseString = 0x144 + 1;

        /// <summary>The damage types' names, 0x146 magic ... 0x14B missiles.</summary>
        public const int DamageTypeNameString = 0x146 + 1;

        public const int AndString = 0x74 + 1;

        /// <summary>Block 6's 'Rune of Stasis' (string 0xD25: STR_SPELLS | 0x125).</summary>
        public const int RuneOfStasisSpellName = 0x125 + 1;

        // ------------------------------------------------- Things

        public const int FlameRuneId = 0x19E;

        public const int StasisRuneId = 0x19F;

        public const int MoonstoneId = 0x126;

        /// <summary>Study Monster's two things that are no creature: a skull (0x13) and a wisp.</summary>
        public const int SkullId = 0x13;

        public const int WispId = 0x1CD;

        /// <summary>Mending's quality.</summary>
        public const int MendedQuality = 0x3F;

        /// <summary>The skill the spells detect and disarm a trap with, and open a lock with (obj_spells: 0x2D, -45).</summary>
        public const int SpellSkill = 45;

        /// <summary>DetectedTrap's and RemoveTrap's trigger: a trap-class object of minor class 3 (MINOR_TRIGGER2).</summary>
        public const int SpellTriggerMinor = 3;

        private const int MajorHack = 0;

        private const int MajorMisc = 2;

        private const int MajorRect = 5;

        /// <summary>mendable: weapons and armour, the misc minor 1 (lights and wands; its test against the classes 0x90 and
        /// 0x94, meant for the lights, can never fail) and minor 3 (the food, 0xB0 to 0xBF: Mending freshens a loaf, as the
        /// original's rule has it), the doors.</summary>
        public static bool Mendable(int objectId)
        {
            int major = UWObjectIds.Major(objectId);
            int minor = UWObjectIds.Minor(objectId);

            // The misc minor 1's test against the classes 0x90 and 0x94 can never fail (OBJ_CLASS is five bits).
            return major == MajorHack || (major == MajorMisc && (minor == 1 || minor == 3)) || (major == MajorRect && minor == 0);
        }

        /// <summary>The world (0..9) of a dungeon level counted from 1: eight levels each.</summary>
        public static int WorldOf(int dungeonLevel)
        {
            return System.Math.Max(0, dungeonLevel - 1) / 8;
        }

        /// <summary>DetectedTrap's target: 10 and twice the world.</summary>
        public static int DetectTarget(int dungeonLevel)
        {
            return (WorldOf(dungeonLevel) << 1) + 10;
        }

        /// <summary>RemoveTrap's target: 8 and the world.</summary>
        public static int DisarmTarget(int dungeonLevel)
        {
            return WorldOf(dungeonLevel) + 8;
        }

        /// <summary>
        /// The trigger DetectedTrap and RemoveTrap look for: the first trap-class thing of minor class 3 in obj's chain
        /// (a thing with a quantity has none), and the trap it leads to (UWObjectMechanics.GetLinkedObject). False when there
        /// is none.
        /// </summary>
        public static bool TryFindTrap(UWObject obj, List<UWObject?> records, [NotNullWhen(true)] out UWObject? trigger, out UWObject? trap)
        {
            trigger = null;
            trap = null;

            if (obj == null)
                return false;

            foreach (UWObject at in UWObjectChain.Held(obj, records, records.Count))
            {
                if (at == null || UWObjectIds.Major(at.ID) != UWObjectMechanics.TrapMajorClass || UWObjectIds.Minor(at.ID) != SpellTriggerMinor)
                    continue;

                trigger = at;

                trap = UWObjectMechanics.GetLinkedObject(at, records);

                return true;
            }

            return false;
        }

        /// <summary>RemoveTrap's name of a trap: "trap" for inmajor 15, "poison trap" for inmajor 0 with an owner, else its
        /// name.</summary>
        public string TrapName(UWObject? trap)
        {
            if (trap == null)
                return "trap";

            int inMajor = trap.ID & 0x3F;

            if (inMajor == 15)
                return "trap";

            if (inMajor == 0 && trap.Owner != 0)
                return "poison trap";

            return _session.Texts.ObjectName(trap.ID, false, false, "trap");
        }

        // ------------------------------------------------- Gate Travel

        public enum GateEnum
        {
            /// <summary>"The moonstone is not available." - both stones nowhere.</summary>
            NotAvailable,

            /// <summary>The placed ones are on this level: to the other moonstone here, else to the clicked one's square.</summary>
            ThisLevel,

            /// <summary>One was left on another level: there, where do_mstone finds it.</summary>
            OtherLevel
        }

        /// <summary>obj_spells' case 15 on the two moonstone records (the levels each was left on, 0 none): a stone on
        /// another level wins, the first such; none placed at all is not available.</summary>
        public static GateEnum DecideGate(int first, int second, int playerLevel, out int level)
        {
            int[] stones = { first, second };
            int none = 0;

            level = playerLevel;

            for (int at = 0; at < 2; at++)
            {
                if (stones[at] == playerLevel)
                    continue;

                if (stones[at] != 0)
                {
                    level = stones[at];

                    return GateEnum.OtherLevel;
                }

                none++;
            }

            return none == 2 ? GateEnum.NotAvailable : GateEnum.ThisLevel;
        }

        // ------------------------------------------------- Study Monster

        /// <summary>check_res's damage types Study Monster names, in its order (dtypes): magic, physical, fire, poison, cold,
        /// missiles.</summary>
        public static readonly int[] StudyDamageTypes = { 3, 4, 8, 0x10, 0x20, 0x40 };

        /// <summary>The liches' race, which lists Rune of Stasis among its resistances and not fire.</summary>
        public const int LicheRace = UWTargetSpellRulesUw2.LicheRace;

        /// <summary>The whoami whose vitality Study Monster gives as 30 off the terrain (a special creature).</summary>
        public const int ThirtyVitalityWhoami = 100;

        /// <summary>
        /// sp_study_monster's lines, or null when target is neither a creature nor a skull or wisp (the spell does not
        /// take). The creature's resistances are rolled as check_res rolls them (UWDamageTypes.Scale of one point), so magic
        /// may show on one cast and not on the next.
        /// </summary>
        public List<string>? StudyLines(UWObject target, int hitPoints)
        {
            if (_session.Data == null || target == null)
                return null;

            bool creature = UWObjectIds.Major(target.ID) == UWObjectIds.CreatureMajorClass;
            int flags = 0;

            if (!creature)
            {
                if (target.ID == SkullId)
                    flags |= 2;
                else if (target.ID != WispId)
                    return null;
            }

            int resistances = 0;

            if (_session.Data.CommonObjectProperties.TryGet(target.ID, out UWCommonObjectProperties.Entry entry))
                resistances = entry.Resistances;

            UWNpc? npc = target as UWNpc;

            if (creature)
            {
                if (npc != null && npc.IsStrong)
                    flags |= 1;

                if (UWDamageTypes.IsUndead(resistances))
                    flags |= 2;
            }

            List<string> lines = new List<string>();
            string period = _session.Texts.General(PeriodString, ".");
            string name = _session.Texts.ObjectName(target.ID, false, true);

            lines.Add(_session.Texts.General(StudyFirstString + flags) + name + period);

            int vitality = !creature ? 3 | target.Quality
                : npc != null && npc.WhoAmI == ThirtyVitalityWhoami ? 0x1E : hitPoints;

            lines.Add(_session.Texts.General(VitalityString) + vitality + period);

            if (!creature)
            {
                lines.Add(_session.Texts.General(ResistantString) + _session.Texts.General(DamageTypeNameString) + ", "
                    + _session.Texts.General(DamageTypeNameString + 1) + period);

                return lines;
            }

            UWObjectClassProperties.Critter critter = default;
            bool known = _session.Data.ObjectClassProperties.TryGetCritter(target.ID, out critter)
                && critter.Row != null;

            if (known && critter.RowByte(0x0F) != 0)
                lines.Add(_session.Texts.General(PoisonousString));

            string? spells = known ? StudySpells(critter, resistances) : null;

            if (!string.IsNullOrEmpty(spells))
                lines.Add(_session.Texts.General(CanUseString) + spells);

            int race = known ? critter.Race : -1;
            StringBuilder resists = new StringBuilder();

            for (int at = 0; at < StudyDamageTypes.Length; at++)
            {
                if (_session.DamageTypes.Scale(resistances, 1, StudyDamageTypes[at]) != 0 || (StudyDamageTypes[at] == 8 && race == LicheRace))
                    continue;

                if (resists.Length > 0)
                    resists.Append(", ");

                resists.Append(_session.Texts.General(DamageTypeNameString + at));
            }

            if (race == LicheRace)
                resists.Append(", ").Append(_session.Texts.Block(6, RuneOfStasisSpellName));

            if (resists.Length > 0)
                lines.Add(_session.Texts.General(ResistantString) + resists + period);

            return lines;
        }

        /// <summary>The spell table's heals (class 4): Lesser Heal, Heal, Greater Heal (SPELLS.C spells[]).</summary>
        public static readonly int[] HealSpellIndices = { 11, 25, 44 };

        /// <summary>study_monster_spells: the caster's three spells (a liche's more by its flight, its locks, its fire
        /// resistance and its strength), the same one left out once, by name from block 6, "X, Y and Z."; null for none.</summary>
        private string? StudySpells(UWObjectClassProperties.Critter critter, int resistances)
        {
            if ((critter.RowByte(0x2D) >> 1) == 0)
                return null;

            int[] spells = { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };

            for (int at = 0; at < 3; at++)
                spells[at] = critter.RowByte(0x2A + at);

            if (critter.Race == LicheRace)
            {
                int next = 3;

                if (critter.IsFlier)
                    spells[next++] = 0x39;

                if (critter.RowByte(0x2E) > 0x2D)
                    spells[next++] = 0x23;

                if (_session.DamageTypes.Scale(resistances, 1, 8) == 0)
                    spells[next++] = 0x1C;

                if ((critter.RowByte(0x2D) >> 1) >= 0x19 && critter.RowByte(0) >= 9)
                    spells[next] = 0x3B;
            }

            if (spells[0] == spells[1] || spells[1] == spells[2])
                spells[1] = 0xFF;

            if (spells[0] == spells[2])
                spells[2] = 0xFF;

            int count = 0;

            foreach (int spell in spells)
            {
                if (spell != 0xFF)
                    count++;
            }

            if (count == 0)
                return null;

            StringBuilder text = new StringBuilder();

            // The original's joins count by the slot, not by the names written: kept so.
            for (int at = 0; at < spells.Length; at++)
            {
                if (spells[at] == 0xFF)
                    continue;

                int major = (spells[at] & 0xC0) >> 6;
                int name = spells[at] & ~0xC0;

                // A healer's heal reads as its own name for the race 0x0F (major 1, minor 6).
                if (major == 0 && critter.Race == 0x0F && System.Array.IndexOf(HealSpellIndices, spells[at]) >= 0)
                {
                    major = 1;
                    name = 6;
                }

                name = major > 0 ? name + ((major + 0xC) << 4) : name + 0x100;

                text.Append(_session.Texts.Block(6, name + 1));

                if (count - at > 2)
                    text.Append(", ");

                if (count - at == 2)
                    text.Append(_session.Texts.General(AndString));
            }

            text.Append(_session.Texts.General(PeriodString, "."));

            return text.ToString();
        }
    }
}
