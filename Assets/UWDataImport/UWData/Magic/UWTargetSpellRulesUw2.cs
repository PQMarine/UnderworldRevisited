#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TARGET SPELLS ON A CREATURE (Underworld Exhumed uw2
    /// combat/SPELLS.C nail_1area, target_spells, area1_spells): class 7 minors 0 to 7. The player picks the target in the
    /// target mode (UWSessionCasting.CastOnTarget); the handler answers whether the spell took, and only then is the mana paid.
    ///
    ///   minor  spell          handler
    ///   0      Bleeding       sp_bleed: Casting / 2 + 10 of type 4 through wound_foe, only to a creature that bleeds
    ///                         ("That creature does not bleed." otherwise)
    ///   1      Cause Fear     sp_fear: attitude 1 at once, then goal 6 unless resisted (hit_critter_goal)
    ///   2      Smite Undead   sp_ward_undead: an undead creature takes 255 of type 3, a liche (race 0x17) half its hit
    ///                         points; no picture. The floating skull comes with the world's hacks.
    ///   3      Charm          sp_charm: unless resisted the picture, and a creature whose whoami is '+' in string
    ///                         0x15E (0x15F from whoami 0x8C) becomes friendly: goal 8, attitude 3; it leaves the pit fight.
    ///   4      Poison         sp_poison: the picture and 5d4 of poison and magic (no rune spell; for items).
    ///   5      Paralyze       sp_hold: a creature that is not undead is held, goal 15 for 16 + 0..15 * power ticks
    ///                         (power Casting / 3 for the player), unless resisted; the brain counts it down.
    ///   6      Smite Foe      sp_smite: Casting * 3 + 110 of type 4 through wound_foe, only to one that bleeds.
    ///   7      Study Monster  with the object spells (UWMagicVariantUw2.StudyMonster)
    ///
    /// The resistance (check_res(npc, 1, 3)) is the magic one: UWDamageTypes.Scale of one point of magic.
    /// </summary>
    public sealed class UWTargetSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TargetSpellRulesUw2).</summary>
        public UWTargetSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int MajorClass = UWSpellCasting.TargetMajorClass;

        public const int Bleeding = 0;
        public const int CauseFear = 1;
        public const int SmiteUndead = 2;
        public const int Charm = 3;
        public const int Poison = 4;
        public const int Paralyze = 5;
        public const int SmiteFoe = 6;
        public const int StudyMonster = 7;

        /// <summary>The minors that take a creature (target_spells); from 8 on an object (obj_spells).</summary>
        public const int LastCreatureSpell = 7;

        /// <summary>"That creature does not bleed." (string 0x12B of block 1).</summary>
        public const int DoesNotBleedString = 0x12B + 1;

        /// <summary>put_effect's class 7, the spell sparkle (455).</summary>
        public const int SpellEffectId = UWObjectClassProperties.AnimationFirstId + 7;

        /// <summary>wound_foe's picture for these spells: put_effect(target, effect 0, ...), class 0.</summary>
        public const int WoundEffectId = UWObjectClassProperties.AnimationFirstId;

        /// <summary>sp_bleed's and sp_smite's damage type.</summary>
        public const int WoundDamageType = UWDamageTypes.Physical;

        public const int SmiteUndeadDamage = 0xFF;

        /// <summary>The liches' race (Creature.race 0x17): Smite Undead takes half their hit points.</summary>
        public const int LicheRace = 0x17;

        /// <summary>sp_charm's strings 0x15E and 0x15F of block 1, a character per whoami, '+' charmable.</summary>
        public const int CharmString = 0x15E + 1;

        public const int CharmSecondWhoami = 0x8C;

        public const int FleeGoal = 6;
        public const int FriendlyGoal = 8;
        public const int FriendlyAttitude = 3;
        public const int UpsetAttitude = 1;
        public const int HeldGoal = 15;

        /// <summary>sp_hold's time: 16 + (rand() &amp; 15) * power.</summary>
        public const int HoldBase = 0x10;

        /// <summary>sp_hold's power for a caster that is not the player.</summary>
        public const int HoldOtherPower = 8;

        /// <summary>The creature spells of Cast: all but Study Monster.</summary>
        public static bool IsBuilt(int minor)
        {
            return minor >= Bleeding && minor <= SmiteFoe;
        }

        /// <summary>target_spells: the handler on the clicked thing; true when it took (the mana is paid then).</summary>
        public bool Cast(int minor, UWObject target, IUWSpellHost? host)
        {
            if (host == null || host.World == null || target == null)
                return false;

            switch (minor)
            {
                case Bleeding:
                    return Wound(target, host, (Casting(host) / 2) + 10);

                case CauseFear:
                    if (!IsCreature(target))
                        return false;

                    host.World.Creatures.SetGoal(host.World.Creatures.IndexOf(target), -1, -1, UpsetAttitude);

                    return HitCritterGoal(target, host, FleeGoal, -1, 1);

                case SmiteUndead:
                    return CastSmiteUndead(target, host);

                case Charm:
                    return CastCharm(target, host);

                case Poison:
                    if (!IsCreature(target))
                        return false;

                    host.World.Objects.ShowEffectAt(target, SpellEffectId, EffectSeconds);
                    Damage(target, host, _session.TargetSpellRules.RollPoisonDamage(), UWTargetSpellRules.PoisonDamageType);

                    return true;

                case Paralyze:
                    return Hold(target, host);

                case SmiteFoe:
                    return Wound(target, host, (Casting(host) * 3) + 110);

                default:
                    return false;
            }
        }

        /// <summary>How long the spell picture stays (the area spells' length).</summary>
        private const float EffectSeconds = 0.7f;

        /// <summary>sp_bleed and sp_smite: a creature that bleeds is wounded (wound_foe: the picture at two eighths of its
        /// height, the damage charged to the caster); "That creature does not bleed." otherwise, and it does not take.</summary>
        private bool Wound(UWObject target, IUWSpellHost host, int damage)
        {
            if (!IsCreature(target))
                return false;

            UWObjectClassProperties? classes = host.World.Data != null ? host.World.Data.GameData.ObjectClassProperties : null;

            if (classes == null || !classes.TryGetCritter(target.ID, out UWObjectClassProperties.Critter row) || !row.BleedsOnHit)
            {
                host.World.Presentation.AddGeneralMessage(DoesNotBleedString);

                return false;
            }

            host.World.Objects.ShowEffectAt(target, WoundEffectId, EffectSeconds, UWAreaSpellRules.WoundSplashEighths);
            Damage(target, host, damage, WoundDamageType);

            return true;
        }

        /// <summary>sp_ward_undead: 255 of type 3 to an undead creature, half its hit points to a liche; no picture.</summary>
        private bool CastSmiteUndead(UWObject target, IUWSpellHost host)
        {
            if (!IsCreature(target) || !IsUndead(target, host))
                return false;

            int damage = SmiteUndeadDamage;
            UWObjectClassProperties? classes = host.World.Data != null ? host.World.Data.GameData.ObjectClassProperties : null;

            if (classes != null && classes.TryGetCritter(target.ID, out UWObjectClassProperties.Critter row) && row.Race == LicheRace)
                damage = host.World.Creatures.HitPointsOf(host.World.Creatures.IndexOf(target)) / 2;

            Damage(target, host, damage, UWDamageTypes.Magic);

            return true;
        }

        /// <summary>sp_charm: always takes on a creature; unless resisted the picture, and by the whoami's character
        /// friendly (goal 8, attitude 3), out of the pit fight.</summary>
        private bool CastCharm(UWObject target, IUWSpellHost host)
        {
            if (!IsCreature(target))
                return false;

            if (!PassesResistance(target, host))
                return true;

            host.World.Objects.ShowEffectAt(target, SpellEffectId, EffectSeconds);

            int whoami = target is UWNpc npc ? npc.WhoAmI : 0;
            int stringNumber = CharmString;

            if (whoami >= CharmSecondWhoami)
            {
                whoami -= CharmSecondWhoami;
                stringNumber++;
            }

            string flags = _session.Texts.Block(UWGameTexts.GeneralBlock, stringNumber);

            if (whoami < flags.Length && flags[whoami] == '+')
            {
                host.World.Creatures.SetGoal(host.World.Creatures.IndexOf(target), FriendlyGoal, 0, FriendlyAttitude);

                if (host is IUWSpellHostUw2 player && player.Record?.IsInPits == true)
                {
                    UWLevel? level = host.World.Level;

                    if (level != null)
                        player.Record.RemovePitOpponent(UWAreaWalk.MobileIndexOf(level, target));
                }
            }

            return true;
        }

        /// <summary>sp_hold: a creature that is not undead is held for 16 + (rand() &amp; 15) * power ticks unless resisted.</summary>
        private bool Hold(UWObject target, IUWSpellHost host)
        {
            int power = host.HasPlayer ? Casting(host) / 3 : HoldOtherPower;
            int time = ((_session.Random.Next(0x8000) & 0xF) * power) + HoldBase;

            if (!IsCreature(target) || IsUndead(target, host))
                return false;

            return HitCritterGoal(target, host, HeldGoal, UpsetAttitude, time);
        }

        /// <summary>hit_critter_goal (both games' one routine, UWCreatureSpellEffects.HitCritterGoal through IUWWorldCreatures.HitGoal):
        /// unless the creature shrugs it off, the goal and target and, if not -1, the
        /// attitude, then the picture. Takes either way. Public for the tym rune (UWRuneRulesUw2), which holds a creature
        /// with it.</summary>
        public bool HitCritterGoal(UWObject target, IUWSpellHost host, int goal, int attitude, int gTarg)
        {
            if (host.World.Creatures.HitGoal(host.World.Creatures.IndexOf(target), goal, gTarg, attitude) == UWTargetSpellRules.Result.Shown)
                host.World.Objects.ShowEffectAt(target, SpellEffectId, EffectSeconds);

            return true;
        }

        /// <summary>check_res(npc, 1, 3) for sp_charm (CastCharm; Ally's counterpart, not hit_critter_goal): one point of magic
        /// through the creature's resistance.</summary>
        private bool PassesResistance(UWObject target, IUWSpellHost host)
        {
            UWCommonObjectProperties? properties = host.World.Data != null ? host.World.Data.GameData.CommonObjectProperties : null;

            if (properties == null || !properties.TryGet(target.ID, out UWCommonObjectProperties.Entry entry))
                return true;

            return _session.DamageTypes.Scale(entry.Resistances, 1, UWDamageTypes.Magic) != 0;
        }

        private bool IsUndead(UWObject target, IUWSpellHost host)
        {
            UWCommonObjectProperties? properties = host.World.Data != null ? host.World.Data.GameData.CommonObjectProperties : null;

            return properties != null && properties.TryGet(target.ID, out UWCommonObjectProperties.Entry entry)
                && UWDamageTypes.IsUndead(entry.Resistances);
        }

        private static bool IsCreature(UWObject obj)
        {
            return UWObjectIds.Major(obj.ID) == UWObjectIds.CreatureMajorClass;
        }

        private void Damage(UWObject target, IUWSpellHost host, int damage, int type)
        {
            UWLevel? level = host.World.Level;

            if (level == null)
                return;

            host.World.Blows.Damage(UWDamageTarget.Creature(UWAreaWalk.MobileIndexOf(level, target)),
                UWBlow.Blast(damage, type, host.Cast.AttackerIndex));
        }

        private int Casting(IUWSpellHost host)
        {
            if (host.HasPlayer)
                return host.PlayerCastingSkill;

            return host.World.Player.Vitals != null
                ? host.World.Player.Vitals.Skills.GetSkill(UWSkill.Casting) : 0;
        }
    }
}
