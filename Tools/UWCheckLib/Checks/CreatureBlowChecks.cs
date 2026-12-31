using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// A CREATURE'S BLOW, THE CORE'S: resolve_attack for critter_attack (UWMobileWorld.FindCreatureBlowTarget, UnderworldExhumed uw1 combat/COMBAT.C:
        /// 232-272, 787-810). A sweep on every level of both games - every creature of the level data, all nine ninths, no
        /// player - pinned in Pins/creature-blow.txt; and the rule on the first level of the first game: a creature with
        /// nothing ahead strikes the player put four eighths along its facing at its own height, not the player put two
        /// tiles away or behind it, and never itself. Re-record with --only CreatureBlow --record when a change is meant.
        /// </summary>
        private void CheckCreatureBlow(CheckContext context)
        {
            Check.Group("Creature blow (resolve_attack for critter_attack on every level pinned; the player in reach)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    CreatureBlowOf("uw1", context.Data, UWGame.Uw1, now);
                    CreatureBlowRule(context.Data);
                }

                if (context.Uw2DataPath != null)
                    CreatureBlowOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
                else
                    Check.Pass("creature blow: uw2", "no second game here: skipped");

                ComparePins(context, "creature-blow.txt", "creature blow", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>One blow as text: P the player, C and the index a creature, O and the id an object, W and the spark a
        /// wall, - nothing in the probe, x objects in the probe but none in the blow's height.</summary>
        private static string CreatureBlowText(UWMobileWorld mobile, UWCreatureActor actor, int ninth, out char kind)
        {
            int found = mobile.FindCreatureBlowTarget(actor, ninth, out UWObject struckThing, out UWCreatureActor defender,
                out bool player, out bool wall, out int sx, out int sy, out int sz);

            if (player)
            {
                kind = 'P';
                return "P";
            }

            if (defender != null)
            {
                kind = defender == actor ? 'S' : 'C';
                return "C" + defender.Index;
            }

            if (struckThing != null)
            {
                kind = 'O';
                return "O" + struckThing.ID;
            }

            if (wall)
            {
                kind = 'W';
                return "W" + sx + "," + sy + "," + sz;
            }

            kind = found == UWPlayerAttack.BlowStruckNothing ? 'x' : '-';
            return kind.ToString();
        }

        private void CreatureBlowOf(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int blows = 0;
            int self = 0;
            int doors = 0;
            Dictionary<char, int> kinds = new Dictionary<char, int>();

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MobileFixture fixture = MakeMobileFixture(data, level, game);
                UWLevelActors actors = fixture.Session.World.Actors;
                StringBuilder text = new StringBuilder();
                int levelBlows = 0;

                for (int at = 0; at < actors.Active.Count; at++)
                {
                    UWCreatureActor actor = actors.Active[at];

                    for (int ninth = 0; ninth < UWCritterCombat.CritterBlowNinths; ninth++)
                    {
                        string blow = CreatureBlowText(fixture.Mobile, actor, ninth, out char kind);

                        text.Append(blow).Append(';');
                        levelBlows++;
                        kinds[kind] = kinds.TryGetValue(kind, out int count) ? count + 1 : 1;

                        if (kind == 'S')
                            self++;

                        if (kind == 'O' && blow.Length > 1 && int.TryParse(blow.Substring(1), out int id) && id >= 0x140
                            && id <= 0x14F)
                            doors++;
                    }

                    text.Append('|');
                }

                blows += levelBlows;

                now[string.Format("{0} level {1:00}", gameName, levelIndex + 1)] = string.Format("{0} blows, {1}", levelBlows,
                    GoldenHash(text.ToString()));
            }

            StringBuilder summary = new StringBuilder();

            foreach (KeyValuePair<char, int> kindCount in kinds)
                summary.Append(' ').Append(kindCount.Key).Append(' ').Append(kindCount.Value);

            Check.Pass("creature blow: " + gameName, blows + " blows swept, doors struck " + doors + ";" + summary);
            WallThat(self == 0, "creature blow: " + gameName + ": no creature strikes itself", self + " did");
        }

        /// <summary>The player put in front of, far ahead of and behind a creature of level 1 with nothing ahead of it.</summary>
        private void CreatureBlowRule(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            MobileFixture fixture = MakeMobileFixture(data, level, UWGame.Uw1);
            UWLevelActors actors = fixture.Session.World.Actors;

            for (int at = 0; at < actors.Active.Count; at++)
            {
                UWCreatureActor actor = actors.Active[at];
                UWNpc npc = actor.Npc;

                fixture.HasPlayer = false;

                if (npc == null || CreatureBlowText(fixture.Mobile, actor, 0, out char alone) != "-")
                    continue;

                int x8 = (npc.RecordTileX << 3) + npc.FineX;
                int y8 = (npc.RecordTileY << 3) + npc.FineY;
                int aheadX = x8;
                int aheadY = y8;

                UWAreaSpellRules.MoveAlong(ref aheadX, ref aheadY, npc.FullFacing, 4);

                UWTile ahead = level.GetTile(aheadX >> 3, aheadY >> 3);

                if (ahead == null || ahead.TileType == UWTile.TileTypeEnum.solid)
                    continue;

                string where = string.Format("level 1, creature {0} (0x{1:X3}) at {2}/{3}", actor.Index, npc.ItemId,
                    npc.RecordTileX, npc.RecordTileY);

                fixture.HasPlayer = true;
                fixture.PlayerX8 = aheadX;
                fixture.PlayerY8 = aheadY;
                fixture.PlayerZ = npc.ZPos;

                string near = CreatureBlowText(fixture.Mobile, actor, 0, out char nearKind);

                WallThat(nearKind == 'P', "creature blow: the player four eighths ahead at its height is struck (" + where + ")",
                    near);

                int farX = x8;
                int farY = y8;

                UWAreaSpellRules.MoveAlong(ref farX, ref farY, npc.FullFacing, 16);
                fixture.PlayerX8 = farX;
                fixture.PlayerY8 = farY;

                string far = CreatureBlowText(fixture.Mobile, actor, 0, out char farKind);

                WallThat(farKind != 'P', "creature blow: the player two tiles ahead is out of reach (" + where + ")", far);

                int backX = x8;
                int backY = y8;

                UWAreaSpellRules.MoveAlong(ref backX, ref backY, (npc.FullFacing + 0x80) & 0xFF, 4);
                fixture.PlayerX8 = backX;
                fixture.PlayerY8 = backY;

                string back = CreatureBlowText(fixture.Mobile, actor, 0, out char backKind);

                WallThat(backKind != 'P', "creature blow: the player behind it is not struck (" + where + ")", back);

                fixture.HasPlayer = false;

                return;
            }

            WallThat(false, "creature blow: a creature of level 1 with nothing ahead", "none found");
        }
    }
}
