using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// A CREATURE'S SNOWBALL AND ACID. The yeti 0x52 casts spell 73 from both slots, class 13 minor 9; special_spells hands
        /// it to do_spell(5, 6) for any caster (uw2 SPELLS.C:1006-1010) - the snowball 0x1C. Class 13 must not test for the
        /// player only: a creature's cast does the same.
        /// </summary>
        private void CheckUw2CreatureSpells(CheckContext context)
        {
            Check.Group("A creature's snowball and acid (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("creature spells", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWGameSession before = Session;

            Session = import.Session;

            try
            {
                import.GameData.ObjectClassProperties.TryGetCritter(0x52, out UWObjectClassProperties.Critter yeti);
                bool packed = import.Session.Game.Magic.TryUnpackSpell(73, out UWRunicMagic.Spell spell);

                Check.Str("creature spells: the yeti's spells, and 73 unpacked", yeti.SpellOfSlot(1) + " " + yeti.SpellOfSlot(2) + " - "
                    + (packed ? "class " + spell.MajorClass + " minor " + spell.MinorClass : "not packed"), "73 73 - class 13 minor 9");

                // The yeti's cast as critter_ai makes it: cast(73) through the spell number.
                FakeWorld yetiWorld = new FakeWorld(_context);
                bool yetiCast = Session.SpellCasting.CastSpell(73, new FakeSpellHost(yetiWorld, UWCastContext.ThePlayer) { HasPlayer = false, Data = import });

                Check.Bool("creature spells: the yeti's spell 73 throws a snowball (" + string.Join(", ", yetiWorld.Log) + ")",
                    yetiCast && yetiWorld.Log.Contains("projectile 0x1C"), true);

                FakeWorld slugWorld = new FakeWorld(_context);
                bool slug = Session.SpellCasting.CastSpell(72, new FakeSpellHost(slugWorld, UWCastContext.ThePlayer) { HasPlayer = false, Data = import });

                Check.Bool("creature spells: the acid slug's spell 72 spits acid (" + string.Join(", ", slugWorld.Log) + ")",
                    slug && slugWorld.Log.Contains("projectile 0x16"), true);

                foreach (bool player in new[] { false, true })
                {
                    foreach (int minor in new[] { UWSpecialSpellRulesUw2.SnowballSpell, UWSpecialSpellRulesUw2.AcidSpell })
                    {
                        FakeWorld world = new FakeWorld(_context);
                        FakeSpellHost host = new FakeSpellHost(world, UWCastContext.ThePlayer) { HasPlayer = player, Data = import };
                        bool took = Session.SpecialSpellRulesUw2.Cast(minor, host);
                        string who = player ? "the player's" : "a creature's";
                        string what = minor == UWSpecialSpellRulesUw2.SnowballSpell ? "snowball" : "acid";

                        Check.Bool("creature spells: " + who + " " + what + " flies (" + string.Join(", ", world.Log) + ")",
                            took && world.Log.Contains(minor == UWSpecialSpellRulesUw2.SnowballSpell ? "projectile 0x1C" : "projectile 0x16"), true);
                    }
                }
            }
            finally
            {
                Session = before;
            }
        }
    }
}
