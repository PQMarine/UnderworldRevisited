using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// BODIES BY THE DATA: which things have a body is the core's
    /// (UWBodies.HasBody), made with the level build (MakeAllFor) and as UWWorldEdit places a thing (Renew, before
    /// ObjectPlaced). Per level of
    /// both games the former spawner's rule (SpawnerRule, kept here only to show the difference) is compared with the core's:
    /// every case where they differ is listed by kind and pinned (Pins/core-bodies.txt), so a change of either shows.
    /// The wall things
    /// (levers, switches, buttons, pull chains, the force field, the special tmap object 0x16F) have a body by the data -
    /// the only difference, pinned as 'only the data's rule'. The core's bodies are those of the Bodies group (UWBodies.Make, the same hit
    /// points). The placement on a made-up level: a chest placed has its body before the views hear of it, a thing without
    /// a height none, a kind changed takes its new body (Renew). Re-record with --only CoreBodies --record when a change is
    /// meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCoreBodies(CheckContext context)
        {
            Check.Group("CoreBodies (phase G step G-a1: which things have a body is the data's, the spawner's rule against it)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            if (context.Data != null && context.Data.Session.World.Levels != null)
            {
                CoreBodiesOf("uw1", context.Data, null, now);
                CheckCoreBodyPlacement(context.Data);
            }

            if (context.Uw2DataPath != null)
            {
                string uw2Exe = DataPath.FindExe(context.Uw2DataPath, UWGameProfiles.Uw2);
                UW3DModelImport models = uw2Exe != null ? new UW3DModelImport(uw2Exe, UWGameProfiles.Uw2.Models) : null;

                CoreBodiesOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), models, now);
            }
            else
                Check.Pass("core bodies: uw2", "no second game here: skipped");

            ComparePins(context, "core-bodies.txt", "core bodies", now, key => key.Substring(0, 3));
        }

        /// <summary>The first game's models the spawner's rule drew among the decals' and switches' kinds (FirstGameModelIndex):
        /// pillar, bridge, gravestone. Every other kind of those two classes is a decal or a switch and has no body.</summary>
        private static bool FirstGameModelAmongDecals(int objectId)
        {
            return objectId == 0x160 || objectId == UWObjectIds.Bridge || objectId == UWEndgameRules.GravestoneObjectId;
        }

        /// <summary>
        /// THE FORMER SPAWNER'S RULE, for the comparison only: no picture for a trap or a trigger (but the second game's
        /// shown rune); a door's picture always took a body; a model one with a height that is not the bridge, the arrow or
        /// the bolt; a decal or a switch none; a sprite one with a height that is no creature. A kind is a model in the second
        /// game by its own model table (faces > 1) as UWObjectSpawner.Get3DModelIndex finds it.
        /// </summary>
        private static bool SpawnerRule(UWObject obj, UWCommonObjectProperties common, bool isUw2, UW3DModelImport uw2Models)
        {
            UWObject.ObjectCategoryEnum category = obj.GetCategory();

            if ((category == UWObject.ObjectCategoryEnum.Traps || category == UWObject.ObjectCategoryEnum.Triggers)
                && !(isUw2 && UWRuneRulesUw2.IsRune(obj.ID) && !obj.IsHidden))
                return false;

            bool height = common != null && common.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry)
                && entry.Height != 0 && entry.IsSolid;

            if (category == UWObject.ObjectCategoryEnum.Doors)
                return true;

            bool model = FirstGameModelAmongDecals(obj.ID) || Uw2Model(obj.ID, isUw2, uw2Models);

            if (model)
                return height && obj.ID != UWObjectIds.Bridge && obj.ID != UWObjectMechanics.ArrowObjectId
                    && obj.ID != UWObjectMechanics.CrossbowBoltObjectId;

            if (category == UWObject.ObjectCategoryEnum.PillarSomeDecalsForceFieldSpecialTmapObj
                || category == UWObject.ObjectCategoryEnum.Switches)
                return false;

            return !UWObjectIds.IsCreature(obj.ID) && height;
        }

        private static bool Uw2Model(int objectId, bool isUw2, UW3DModelImport models)
        {
            if (!isUw2 || models == null)
                return false;

            int modelIndex = models.GetObjectModel(objectId);
            UW3DModel model = modelIndex >= 0 ? models.GetModel(modelIndex) : null;

            return model != null && model.Faces != null && model.Faces.Count > 1;
        }

        /// <summary>Every level: the core's bodies (MakeAllFor) against the spawner's rule, the differing kinds counted.</summary>
        private void CoreBodiesOf(string game, DataImport data, UW3DModelImport uw2Models, SortedDictionary<string, string> now)
        {
            bool isUw2 = game == "uw2";
            int made = 0;
            int same = 0;
            int wrongMade = 0;
            int newWorn = 0;
            SortedDictionary<string, int> onlySpawner = new SortedDictionary<string, int>(StringComparer.Ordinal);
            SortedDictionary<string, int> onlyCore = new SortedDictionary<string, int>(StringComparer.Ordinal);

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                UWBodies bodies = new UWBodies(Session);
                int levelMade = bodies.MakeAllFor(level, data.GameData.CommonObjectProperties);

                if (levelMade != bodies.Count)
                    wrongMade++;

                made += levelMade;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid || tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null)
                                continue;

                            bool core = bodies.Of(obj, null, level) != null;
                            bool spawner = SpawnerRule(obj, data.GameData.CommonObjectProperties, isUw2, uw2Models);

                            if (core != UWBodies.HasBody(obj, data.GameData.CommonObjectProperties))
                                wrongMade++;

                            if (core == spawner)
                            {
                                if (core)
                                    same++;

                                continue;
                            }

                            // A body only the data gives (a wall thing) takes no harm: quality class 3.
                            if (core && !bodies.Of(obj, null, level).Health.IsIndestructible)
                                newWorn++;

                            SortedDictionary<string, int> into = spawner ? onlySpawner : onlyCore;
                            string key = "0x" + obj.ID.ToString("X3");

                            into[key] = (into.TryGetValue(key, out int count) ? count : 0) + 1;
                        }
                    }
                }
            }

            Check.Int("core bodies: " + game + " a body made for a thing HasBody refuses, or missing for one it gives", wrongMade, 0);
            Check.Int("core bodies: " + game + " bodies only the data gives that a blow can wear (not class 3)", newWorn, 0);

            now[game + " made"] = made + " bodies by the data, " + same + " where the spawner gave one too";
            now[game + " only the spawner's rule"] = KindsText(onlySpawner);
            now[game + " only the data's rule"] = KindsText(onlyCore);

            Check.Pass("core bodies: " + game, made + " bodies by the data; only the spawner's rule: " + KindsText(onlySpawner)
                + "; only the data's: " + KindsText(onlyCore));
        }

        private static string KindsText(SortedDictionary<string, int> kinds)
        {
            if (kinds.Count == 0)
                return "none";

            StringBuilder text = new StringBuilder();

            foreach (KeyValuePair<string, int> pair in kinds)
            {
                if (text.Length > 0)
                    text.Append(", ");

                text.Append(pair.Key).Append(" x").Append(pair.Value);
            }

            return text.ToString();
        }

        /// <summary>
        /// THE PLACEMENT (UWWorldEdit with the session's bodies) on the first game's level 1: a chest placed has its body
        /// when the views hear of it, a coin (no height) none; the chest's kind changed to a coin, Renew takes its body; a
        /// barrel's kind for the coin, Renew gives the barrel's (its quality class from COMOBJ).
        /// </summary>
        private void CheckCoreBodyPlacement(DataImport data)
        {
            UWLevel level = data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;
            if (level == null)
            {
                Check.Fail("core bodies: placement", "no first level");

                return;
            }

            UWTilePos tile = FirstOpenTile(level, 32, 32);

            if (!tile.IsOnMap)
            {
                Check.Fail("core bodies: placement", "no open tile on the first game's level 1");

                return;
            }

            UWCommonObjectProperties common = data.GameData.CommonObjectProperties;
            UWBodies bodies = new UWBodies(Session);
            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session)) { Bodies = bodies };
            List<string> heard = new List<string>();

            edit.ObjectPlaced += (placed, x, y) =>
                heard.Add("0x" + placed.ID.ToString("X") + (bodies.Of(placed, null, level) != null ? " with" : " without"));

            UWObject chest = new UWObjectFactory(common, null).Create(UWObjectMechanics.ChestObjectId, UWObjectFactory.Unset, 20);
            UWObject coin = new UWObjectFactory(common, null).Create(0xA0);

            try
            {
                edit.Place(chest, tile.X, tile.Y, 3, 3, 0, false,
                    UWWorldEdit.Arrival.Created);
                edit.Place(coin, tile.X, tile.Y, 4, 4, 0, false,
                    UWWorldEdit.Arrival.Created);

                Check.Str("core bodies: placed, each as the views hear of it", string.Join(", ", heard), "0x15D with, 0xA0 without");

                UWBody chestBody = bodies.Of(chest, null, level);

                Check.Int("core bodies: the chest's hit points are its quality", chestBody != null ? chestBody.Health.MaxHealth : -1, 20);

                chest.ID = 0xA0;

                Check.Bool("core bodies: a chest become a coin has no body after Renew",
                    bodies.Renew(chest, common, level) == null && bodies.Of(chest, null, level) == null, true);

                coin.ID = UWObjectMechanics.BarrelObjectId;
                coin.Quality = 30;

                UWBody barrel = bodies.Renew(coin, common, level);

                Check.Bool("core bodies: a coin become a barrel has the barrel's body after Renew",
                    barrel != null && bodies.Of(coin, null, level) == barrel && barrel.Health.MaxHealth == 30, true);
            }
            finally
            {
                // The level is the shared data: both things out again.
                edit.Remove(chest);
                edit.Remove(coin);
            }
        }
    }
}
