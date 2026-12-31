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
        /// THE CREATURES THE CORE MAKES: on every level of both games, in the
        /// level build's order (tiles row by row, the solid ones left out, each tile's list in order), which creature gets
        /// an actor from UWCreatureMaking and its body's hit points (maximum, current, armour, defence, resistances) - pinned
        /// per level in Pins/creature-making.txt. Re-record with --only CreatureMaking --record when a change is meant.
        /// </summary>
        private void CheckCreatureMaking(CheckContext context)
        {
            Check.Group("Creature making (which creature gets a body and a brain, its hit points, per level, pinned)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            if (context.Data != null && context.Data.Session.World.Levels != null)
                CreatureMakingOf("uw1", context.Data, UWGame.Uw1, now);

            if (context.Uw2DataPath != null)
                CreatureMakingOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
            else
                Check.Pass("creature making: uw2", "no second game here: skipped");

            ComparePins(context, "creature-making.txt", "creature making", now, key => key.Substring(0, 3));
        }

        private void CreatureMakingOf(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int made = 0;
            int left = 0;
            int prepareWrong = 0;
            Dictionary<int, UWObject> first = new Dictionary<int, UWObject>();
            UWGameSession services = new UWGameSession(data.GameData, 0x1234);

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                StringBuilder text = new StringBuilder();
                int levelMade = 0;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid || tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null || !UWObjectIds.IsCreature(obj.ID))
                                continue;

                            if (!UWCreatureMaking.TryGetRow(data.GameData.ObjectClassProperties, obj.ID, out UWObjectClassProperties.Critter row))
                            {
                                left++;
                                text.Append(x).Append('/').Append(y).Append(" 0x").Append(obj.ID.ToString("X")).Append(" none;");

                                continue;
                            }

                            UWHealth health = Session.CreatureMaking.MakeHealth(obj.ID, obj as UWNpc, row, data.GameData.CommonObjectProperties, game);

                            made++;
                            levelMade++;

                            if (obj is UWNpc && !first.ContainsKey(levelIndex))
                                first[levelIndex] = obj;
                            text.Append(x).Append('/').Append(y).Append(" 0x").Append(obj.ID.ToString("X")).Append(' ')
                                .Append(health.MaxHealth).Append(',').Append(health.CurrentHealth).Append(',').Append(health.Armour).Append(',')
                                .Append(health.Defence).Append(',').Append(health.Resistances).Append(';');
                        }
                    }
                }

                if (text.Length > 0)
                    now[string.Format("{0} level {1:00}", gameName, levelIndex + 1)] = levelMade + " made, " + GoldenHash(text.ToString());

                // The level build's making (UWLevelActors.BuildFrom, joined by the data): the same creatures, all in the world
                // without a picture, each found by its object, leaving with it.
                UWLevelActors actors = new UWLevelActors();
                int prepared = actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, game, null,
                    services);

                if (prepared != levelMade || actors.Count != levelMade)
                    prepareWrong++;

                for (int at = 0; at < actors.Count; at++)
                    if (actors.Active[at].HasPicture || actors.Active[at].Joined != actors)
                        prepareWrong++;

                if (first.TryGetValue(levelIndex, out UWObject firstMade))
                {
                    UWCreatureActor taken = actors.MadeFor(firstMade);

                    actors.LeaveObject(firstMade);

                    if (taken == null || taken.Npc != firstMade || actors.MadeFor(firstMade) != null || taken.Joined != null
                        || actors.Count != prepared - 1)
                        prepareWrong++;

                    actors.Clear();

                    if (actors.Count != 0 || actors.AtIndex(taken != null ? taken.Index : 0) != null)
                        prepareWrong++;
                }
            }

            Check.Int("creature making: " + gameName + " levels whose build prepares other creatures than made here", prepareWrong, 0);
            Check.Pass("creature making: " + gameName, made + " creatures get a body and a brain, " + left + " stay pictures");
        }
    }
}
