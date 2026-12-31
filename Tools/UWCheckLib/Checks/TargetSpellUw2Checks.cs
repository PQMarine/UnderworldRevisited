using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SECOND GAME'S TARGET SPELLS ON A CREATURE (UWTargetSpellRulesUw2): the handlers of area1_spells 0..6 on a fake
        /// world with the data's creatures - what they deal, set and show, and whether they took (the mana is paid only then).
        /// </summary>
        private void CheckTargetSpellsUw2(DataImport data)
        {
            Check.Group("UW2 target spells (UWTargetSpellRulesUw2 - part D1)");

            int bleeder = -1;
            int bloodless = -1;

            for (int id = UWObjectIds.FirstCreature; id < UWObjectIds.FirstCreature + 0x3F; id++)
            {
                if (!data.GameData.ObjectClassProperties.TryGetCritter(id, out UWObjectClassProperties.Critter row)
                    || !data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry))
                    continue;

                bool plain = !UWDamageTypes.IsUndead(entry.Resistances) && (entry.Resistances & 3) == 0;

                if (bleeder < 0 && plain && row.BleedsOnHit)
                    bleeder = id;
                else if (bloodless < 0 && plain && !row.BleedsOnHit)
                    bloodless = id;
            }

            ExpectBool("uw2 target: the data have a bleeding and a bloodless creature without resistances", bleeder > 0 && bloodless > 0, true);

            Session.Random.Use(new FixedRandomSource(false));

            try
            {
                FakeWorld world = CastWorld();
                FakeSpellHost host = new FakeSpellHost(world, UWCastContext.ThePlayer);
                string by = " by " + UWCritterBrain.PlayerIndex;

                world.Data = data;

                UWNpc a = world.PutCreature(10, 11, "A", bleeder);
                UWNpc b = world.PutCreature(10, 12, "B", bloodless);

                ExpectBool("uw2 bleeding: takes on a bleeding creature", Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.Bleeding, a, host), true);
                ExpectBool("uw2 bleeding: Casting / 2 + 10 of type 4, wound_foe's picture at two eighths",
                    world.BlowLines.Exists(blow => blow.EndsWith("takes 25 type 4" + by))
                    && world.Log.Exists(line => line.StartsWith("effect " + UWTargetSpellRulesUw2.WoundEffectId + " at A eighths 2")), true);
                ExpectBool("uw2 bleeding: a bloodless creature does not take it (the mana stays)",
                    Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.Bleeding, b, host), false);
                ExpectBool("uw2 smite foe: Casting * 3 + 110 of type 4",
                    Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.SmiteFoe, a, host)
                    && world.BlowLines.Exists(blow => blow.EndsWith("takes 200 type 4" + by)), true);

                world.Log.Clear();
                ExpectBool("uw2 poison: takes, with the sparkle and poison and magic",
                    Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.Poison, b, host)
                    && world.BlowLines.Exists(blow => blow.Contains(" type " + UWTargetSpellRules.PoisonDamageType + by)), true);

                world.Log.Clear();
                ExpectBool("uw2 cause fear: the attitude at once, then goal 6 for target 1",
                    Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.CauseFear, a, host)
                    && IndexOfSequence(world.Log, "goal -1 gtarg -1 attitude 1 on A", "goal 6 gtarg 1 attitude -1 on A") == 0, true);

                world.Log.Clear();
                ExpectBool("uw2 paralyze: held, goal 15 for 16 + (rand & 15) * Casting / 3, attitude 1",
                    Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.Paralyze, a, host)
                    && world.Log.Exists(line => line.StartsWith("goal 15 gtarg ") && line.EndsWith(" attitude 1 on A")), true);

                ExpectBool("uw2 smite undead: a living creature does not take it", Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.SmiteUndead, a, host), false);
                ExpectBool("uw2 target: an object is no target", Session.TargetSpellRulesUw2.Cast(UWTargetSpellRulesUw2.Poison, new UWObject(0x01), host), false);
                ExpectBool("uw2 target: built 0 to 6, Study Monster (7) and the object spells later",
                    UWTargetSpellRulesUw2.IsBuilt(0) && UWTargetSpellRulesUw2.IsBuilt(6) && !UWTargetSpellRulesUw2.IsBuilt(7) && !UWTargetSpellRulesUw2.IsBuilt(8), true);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // remove_opponent: a fighter leaves, and with one or none left the player is out of the pits.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();

            file.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.PitsBit;
            file.Record[0x360] = 20;
            file.Record[0x361] = 21;
            ExpectBool("uw2 charm: remove_opponent takes the fighter out, the pits stay with two counted",
                file.RemovePitOpponent(20) && file.Record[0x360] == 0 && file.Record[0x361] == 21, true);
        }
    }
}
