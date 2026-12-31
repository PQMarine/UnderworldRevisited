using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A creature's spell through the one effect path
    /// (UWSpellCasting.CastSpell with a UWCreatureSpellHost) on the fake world: do_spell's refusal
    /// on an anti-magic square and in the Void, the missile released at once, the area measured
    /// from the creature, the summoning from its spot, and the player's own classes doing
    /// nothing and drawing nothing. Needs the installation's object tables (the projectile ids and
    /// the creature table).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Fireball, Flame Wind, Summon Monster, Tremor, a heal and Light - the spells[]
        /// entries creatures hold (OBJECTS.DAT's creature table).</summary>
        private const int CreatureFireballSpell = 0x18;

        private const int CreatureFlameWindSpell = 0x2D;

        private const int CreatureSummonSpell = 0x26;

        private const int CreatureTremorSpell = 0x2B;

        private const int CreatureHealSpell = 0x13;

        private const int CreatureLightSpell = 0x00;

        private void CheckCreatureCasting(DataImport data)
        {
            Check.Group("Creature casting (cleanup step 4.10)");

            CheckMagicRefusalRule();

            if (data == null || data.GameData.ObjectProperties == null || data.GameData.ObjectClassProperties == null)
            {
                Fail("creature casting", "no object tables");

                return;
            }

            Session.Random.Use(new FixedRandomSource(false));

            try
            {
                CheckCreatureMissile(data);
                CheckCreatureRefusal(data);
                CheckCreatureArea(data);
                CheckCreatureSummon(data);
            }
            finally
            {
                Session.Random.Use(null);
            }

            CheckCreaturePlayerClasses(data);
        }

        /// <summary>The one refusal: the anti-magic bit alone for the mind, the bit or the Void for
        /// the cast.</summary>
        private void CheckMagicRefusalRule()
        {
            UWLevel level = NightWorld().Level;
            UWTilePos blocked = new UWTilePos(5, 5);

            level.GetTile(blocked.X, blocked.Y).NoMagicAllowed = true;

            ExpectBool("refusal: the anti-magic bit", UWEndgameRules.IsAntiMagicTile(level, blocked), true);
            ExpectBool("refusal: an open tile has none", UWEndgameRules.IsAntiMagicTile(level, new UWTilePos(6, 5)), false);
            ExpectBool("refusal: off the map, none", UWEndgameRules.IsAntiMagicTile(level, new UWTilePos(-1, 70)), false);
            ExpectBool("refusal: the cast is refused in the Void (do_spell, PlayerLevel 9)",
                Session.EndgameRules.IsMagicBlocked(level, UWEndgameRules.VoidLevelIndex, new UWTilePos(6, 5)), true);
            ExpectBool("refusal: ... and on the anti-magic bit",
                Session.EndgameRules.IsMagicBlocked(level, 0, blocked), true);
            ExpectBool("refusal: ... and nowhere else", Session.EndgameRules.IsMagicBlocked(level, 0, new UWTilePos(6, 5)), false);
        }

        /// <summary>A world with data: the player on 10/10 looking north, an open level.</summary>
        private FakeWorld CreatureCastWorld(DataImport data, int levelIndex)
        {
            FakeWorld world = CastWorld();

            world.Data = data;
            world.LevelIndex = levelIndex;

            return world;
        }

        /// <summary>Creature 7 on 20/20, in the middle of its eighth, looking along heading; the
        /// missiles it releases go into released.</summary>
        private static UWCreatureSpellHost CreatureCaster(FakeWorld world, int heading, List<int> released)
        {
            return new UWCreatureSpellHost(world,
                UWCastContext.Creature(7, new UWSpot(new UWTilePos(20, 20), 4, 4, 16), heading),
                projectile => released.Add(projectile));
        }

        /// <summary>release_missile: the fireball goes off at once, the fireball's object.</summary>
        private void CheckCreatureMissile(DataImport data)
        {
            List<int> released = new List<int>();
            FakeWorld world = CreatureCastWorld(data, 0);
            int fireball = UWRunicMagic.GetProjectileId(
                UWRunicMagic.GetEffectMinor(Session.RunicMagic.AllSpells[CreatureFireballSpell].MinorClass));

            ExpectBool("creature missile: cast", Session.SpellCasting.CastSpell(CreatureFireballSpell,
                CreatureCaster(world, 0, released)), true);
            ExpectBool("creature missile: the fireball is released at once",
                released.Count == 1 && released[0] == fireball && fireball >= 0, true);
            ExpectBool("creature missile: no spell past the list",
                Session.SpellCasting.CastSpell(Session.RunicMagic.AllSpells.Count, CreatureCaster(world, 0, released)), false);
        }

        /// <summary>B2: nothing a creature casts works in the Void or on an anti-magic square - the
        /// missile, the area and the summoning alike.</summary>
        private void CheckCreatureRefusal(DataImport data)
        {
            foreach (bool inVoid in new[] { true, false })
            {
                string where = inVoid ? "in the Void" : "on an anti-magic tile";
                List<int> released = new List<int>();
                FakeWorld world = CreatureCastWorld(data, inVoid ? UWEndgameRules.VoidLevelIndex : 0);

                if (!inVoid)
                    world.Level.GetTile(20, 20).NoMagicAllowed = true;

                UWCreatureSpellHost host = CreatureCaster(world, 0, released);

                ExpectBool("creature refused " + where + ": the host says so", host.IsMagicBlocked, true);
                ExpectBool("creature refused " + where + ": the fireball does not take",
                    Session.SpellCasting.CastSpell(CreatureFireballSpell, host), false);
                ExpectBool("creature refused " + where + ": Flame Wind does not take",
                    Session.SpellCasting.CastSpell(CreatureFlameWindSpell, host), false);
                ExpectBool("creature refused " + where + ": Summon Monster does not take",
                    Session.SpellCasting.CastSpell(CreatureSummonSpell, host), false);
                ExpectBool("creature refused " + where + ": nothing released, struck or made",
                    released.Count == 0 && world.Log.Count == 0, true);
            }
        }

        /// <summary>B3: a creature's Flame Wind lies four tiles along ITS heading from ITS tile - east
        /// of 20/20 at 24/20 - and is charged to it; the player's area (10/14) is not touched.</summary>
        private void CheckCreatureArea(DataImport data)
        {
            List<int> released = new List<int>();
            FakeWorld world = CreatureCastWorld(data, 0);
            UWCreatureSpellHost host = CreatureCaster(world, 0x40, released);

            ExpectInt("creature area: the centre is four tiles east of the creature (x)",
                Session.AreaSpellRules.GetCentreTile(host).X, 24);
            ExpectInt("creature area: the centre is four tiles east of the creature (y)",
                Session.AreaSpellRules.GetCentreTile(host).Y, 20);
            ExpectBool("creature area: Flame Wind takes", Session.SpellCasting.CastSpell(CreatureFlameWindSpell, host), true);

            // The lowest rolls: the first open square of the walk, centre - 2 on both axes.
            string first = "strike 22/18 10d6 type " + UWDamageTypes.Fire + " by 7";

            ExpectBool("creature area: the first stroke from the creature's centre, charged to it (" + first + ")",
                world.Log.Contains(first), true);
            ExpectBool("creature area: every stroke is the creature's",
                world.Log.FindAll(line => line.StartsWith("strike")).TrueForAll(line => line.EndsWith(" by 7")), true);
            ExpectBool("creature area: nothing around the player's centre",
                world.Log.Exists(line => line.StartsWith("strike 8/12 ") || line.StartsWith("strike 10/14 ")), false);
        }

        /// <summary>A creature's Summon Monster: one creature dropped twelve eighths along its
        /// heading (east of it), none for the player's message channel.</summary>
        private void CheckCreatureSummon(DataImport data)
        {
            List<int> released = new List<int>();
            FakeWorld world = CreatureCastWorld(data, 6);

            ExpectBool("creature summons: cast", Session.SpellCasting.CastSpell(CreatureSummonSpell,
                CreatureCaster(world, 0x40, released)), true);

            List<string> drops = world.Log.FindAll(line => line.StartsWith("drop "));
            float creatureX = UWUnits.SubTileToWorldAxis(20, 4);
            bool east = drops.Count == 1 && float.Parse(drops[0].Substring(drops[0].IndexOf(" at ") + 4).Split('/')[0],
                System.Globalization.CultureInfo.InvariantCulture) > creatureX;

            ExpectBool("creature summons: one creature, east of the caster", east, true);
            ExpectInt("creature summons: no message", world.Shown.Log.Count, 0);
        }

        /// <summary>The player's own classes - Tremor (xt_spells), a heal with no target, Light -
        /// do nothing for a creature and draw nothing.</summary>
        private void CheckCreaturePlayerClasses(DataImport data)
        {
            CountingRandomSource counter = new CountingRandomSource();

            Session.Random.Use(counter);

            try
            {
                List<int> released = new List<int>();
                FakeWorld world = CreatureCastWorld(data, 0);

                foreach (int spell in new[] { CreatureTremorSpell, CreatureHealSpell, CreatureLightSpell })
                    Session.SpellCasting.CastSpell(spell, CreatureCaster(world, 0, released));

                ExpectInt("creature's Tremor, heal and Light: no draw", counter.Draws, 0);
                ExpectBool("creature's Tremor, heal and Light: nothing happens",
                    world.Log.Count == 0 && world.Shown.Log.Count == 0 && released.Count == 0, true);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }
    }
}
