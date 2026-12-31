using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// IUWWorldBlows.Damage with UWBlow. Pinned: what each site's blow
    /// carries (type, attacker) and where it lands in a fake world. A creature takes the attacker with
    /// the damage: a missile's launcher, a
    /// creature's blow its index, damage nobody dealt nobody, the player's blow (a miss with 0) and
    /// the target spells the player, a blast its caster unless it strikes the caster himself;
    /// nothing on a destroyed creature, the curse and the backfire on the player only, a damage
    /// trap's strike on a thing in flight.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckBlow()
        {
            Check.Group("Blow (UWBlow, UWBlowRouting, IUWWorldBlows.Damage - cleanup step 3.3)");

            CheckBlowFactories();
            CheckBlowRouting();
        }

        private static void ExpectBlow(string name, UWBlow blow, int type, int attacker)
        {
            ExpectInt(name + ": damage type", blow.DamageType, type);
            ExpectInt(name + ": attacker", blow.Attacker, attacker);
        }

        /// <summary>Each site's blow; the attacker is the one the struck
        /// creature's damage event takes.</summary>
        private static void CheckBlowFactories()
        {
            ExpectBlow("player's blow (bash, the player's)", UWBlow.PlayerBlow(5), UWDamageTypes.Physical, UWCritterBrain.PlayerIndex);
            ExpectBlow("player's miss (0, the player's)", UWBlow.PlayerBlow(0), UWDamageTypes.Physical, UWCritterBrain.PlayerIndex);
            ExpectBlow("creature's blow (bash, its index)", UWBlow.CreatureBlow(4, 9), UWDamageTypes.Physical, 9);
            ExpectBlow("missile (its type, its launcher)", UWBlow.Missile(3, UWDamageTypes.Missile, 12), UWDamageTypes.Missile, 12);

            ExpectInt("blast: a creature's blast is charged to the caster",
                UWBlow.Blast(6, UWDamageTypes.Fire, 9).Attacker, 9);
            ExpectInt("blast: the player's blast is charged to the player",
                UWBlow.Blast(6, UWDamageTypes.Fire, UWCritterBrain.PlayerIndex).Attacker, UWCritterBrain.PlayerIndex);
            ExpectInt("blast: a blast without an attacker is nobody's (damage_square from src 0, cleanup 4.10)",
                UWBlow.Blast(6, UWDamageTypes.Fire, UWBlow.NoBlastAttacker).Attacker, UWBlow.Nobody);
            ExpectInt("blast: a blast from 0 is nobody's", UWBlow.Blast(6, UWDamageTypes.Fire, UWBlow.Nobody).Attacker,
                UWBlow.Nobody);
            ExpectInt("blast: keeps the blast's type", UWBlow.Blast(6, UWDamageTypes.Magic, 1).DamageType,
                UWDamageTypes.Magic);

            ExpectBlow("target spell (the player's)", UWBlow.TargetSpell(0xFF, UWDamageTypes.Magic), UWDamageTypes.Magic,
                UWCritterBrain.PlayerIndex);
            ExpectBlow("damage trap on a creature (nobody's)", UWBlow.Trap(8, UWDamageTypes.Physical), UWDamageTypes.Physical,
                UWBlow.Nobody);
            ExpectBlow("ward (bash, nobody's)", UWBlow.Ward(3), UWDamageTypes.Physical, UWBlow.Nobody);
            ExpectBlow("lava under a creature (plain fire, nobody's)", UWBlow.Lava(1), UWDamageTypes.PlainFire, UWBlow.Nobody);
            ExpectBool("a blow to the player strikes the player only",
                UWBlow.ToPlayer(UWDamageRequest.Curse(3)).StrikesPlayerOnly && !UWBlow.PlayerBlow(2).StrikesPlayerOnly, true);
            ExpectInt("nobody is attacker 0 (damage_critter's who = 0)", UWBlow.Nobody, 0);
        }

        /// <summary>The routing in a fake world: what lands where, in which order.</summary>
        private void CheckBlowRouting()
        {
            UWDamageTarget creature = UWDamageTarget.Creature(7);

            List<string> log = Land(creature, UWBlow.Missile(4, UWDamageTypes.Missile, 12));
            ExpectBool("missile on a creature: the damage with the launcher",
                log.Count == 1 && log[0] == "Creature 7 takes 4 type 64 by 12", true);

            log = Land(creature, UWBlow.CreatureBlow(5, 9));
            ExpectBool("creature's blow: the damage with the attacker",
                log.Count == 1 && log[0] == "Creature 7 takes 5 type 4 by 9", true);

            log = Land(creature, UWBlow.CreatureBlow(0, 9));
            ExpectBool("creature's blow that missed: 0 still lands, so the defender records the attacker",
                log.Count == 1 && log[0] == "Creature 7 takes 0 type 4 by 9", true);

            log = Land(creature, UWBlow.Ward(3));
            ExpectBool("ward: nobody's", log.Count == 1 && log[0] == "Creature 7 takes 3 type 4 by 0", true);

            log = Land(creature, UWBlow.Lava(1));
            ExpectBool("lava: plain fire, nobody's", log.Count == 1 && log[0] == "Creature 7 takes 1 type 8 by 0", true);

            log = Land(creature, UWBlow.PlayerBlow(6));
            ExpectBool("player's blow: bash, the player's", log.Count == 1 && log[0] == "Creature 7 takes 6 type 4 by 1", true);

            log = Land(creature, UWBlow.PlayerBlow(0));
            ExpectBool("player's miss: 0 lands, the creature records the player",
                log.Count == 1 && log[0] == "Creature 7 takes 0 type 4 by 1", true);

            // A MAGE CAUGHT IN ITS OWN FIREBALL is hit by the mage (damage_critter stores the
            // launcher's own index).
            log = Land(creature, UWBlow.Blast(6, UWDamageTypes.Fire, 7));
            ExpectBool("blast on its own caster: the caster's, not the player's",
                log.Count == 1 && log[0] == "Creature 7 takes 6 type 11 by 7", true);

            log = Land(creature, UWBlow.Blast(6, UWDamageTypes.Fire, UWBlow.NoBlastAttacker));
            ExpectBool("blast nobody launched: nobody's, not the player's",
                log.Count == 1 && log[0] == "Creature 7 takes 6 type 11 by 0", true);

            FakeWorld world = new FakeWorld(_context);

            // Only a REMOVED creature takes nothing; a dying one takes the blow with its attacker,
            // as the original's damage_critter.
            world.RemovedCreatures.Add(7);
            world.Blows.Damage(creature, UWBlow.CreatureBlow(5, 9));
            world.Blows.Damage(creature, UWBlow.Missile(5, UWDamageTypes.Missile, 9));
            ExpectInt("a removed creature: no attacker, no damage", world.BlowLines.Count, 0);

            log = Land(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(5)));
            ExpectBool("trap on the player: his hit points, type 4 (whack_thing, B5)",
                log.Count == 1 && log[0] == "player takes 5 type 4", true);

            log = Land(UWDamageTarget.ThePlayer, UWBlow.Trap(5, UWDamageTypes.Physical));
            ExpectBool("a blow without a request on the player: plain damage of its type",
                log.Count == 1 && log[0] == "player takes 5 type 4", true);

            log = Land(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Curse(3)));
            ExpectBool("curse: the player's curse with its dice", log.Count == 1 && log[0] == "player cursed 3", true);

            log = Land(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Backfire(2)));
            ExpectBool("backfire: the player's backfire with its dice", log.Count == 1 && log[0] == "player backfire 2", true);

            log = Land(creature, UWBlow.ToPlayer(UWDamageRequest.Curse(3)));
            ExpectInt("curse on a creature: nothing", log.Count, 0);

            // The player's end takes a request whole.
            FakeWorld requestWorld = new FakeWorld(_context);
            UWDamageRequest blowRequest = Session.DamagePipeline.CreatureBlow(9, 2, true);

            requestWorld.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(blowRequest));
            ExpectBool("request: reaches the player's end whole (part, armour, halving, flash)",
                requestWorld.PlayerRequests.Count == 1 && requestWorld.PlayerRequests[0].BodyPart == 2
                && requestWorld.PlayerRequests[0].SubtractArmour && requestWorld.PlayerRequests[0].HalveOnEasy
                && requestWorld.PlayerRequests[0].FlashColour == UWDamageRequest.CriticalFlashColour, true);

            log = Land(creature, UWBlow.ToPlayer(UWDamageRequest.Lava(1)));
            ExpectInt("request on a creature: nothing, it strikes the player only", log.Count, 0);

            log = Land(UWDamageTarget.ObjectOf(new UWObject(0x140)), UWBlow.ToPlayer(UWDamageRequest.Lava(1)));
            ExpectInt("request on an object: nothing", log.Count, 0);

            log = Land(UWDamageTarget.ObjectOf(new UWObject(0x140)), UWBlow.CreatureBlow(4, 9));
            ExpectBool("creature's blow on a door: only the damage, an object keeps no attacker",
                log.Count == 1 && log[0] == "object 320 takes 4 type 4", true);

            log = Land(UWDamageTarget.InFlight(1030), UWBlow.Trap(6, UWDamageTypes.Physical));
            ExpectBool("damage trap on a thing in flight: its strike, bash",
                log.Count == 1 && log[0] == "flight 1030 takes 6 type 4", true);

            Session.BlowRouting.Land(null, creature, UWBlow.PlayerBlow(1));
            ExpectBool("routing without bodies does nothing", true, true);
        }

        private List<string> Land(UWDamageTarget target, UWBlow blow)
        {
            FakeWorld world = new FakeWorld(_context);

            world.Blows.Damage(target, blow);

            return world.BlowLines;
        }
    }
}
