using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Does the installation come through: the one load, the nine levels, the strings, every
    /// texture, the 3D models of UW.EXE, the cutscenes and the sound.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The one read of the installation; every group that needs data takes what
        /// this loaded.</summary>
        private static void CheckLoad(CheckContext context)
        {
            if (context.DataPath == null)
                Pass("load", "no data folder given, the data groups are skipped");
            else if (context.TryLoad(out long milliseconds))
                Pass("load", string.Format("{0} ms", milliseconds));
            else
                Fail("load", context.LoadError);
        }

        /// <summary>All nine levels, every tile in place, and everything lying in them known
        /// to COMOBJ.DAT.</summary>
        private static void CheckLevels(DataImport data)
        {
            try
            {
                const int TilesPerLevel = 64 * 64;

                int levels = data.Session.World.Levels == null ? 0 : data.Session.World.Levels.Count;
                int objects = 0;
                int unknown = 0;
                List<string> problems = new List<string>();

                for (int at = 0; data.Session.World.Levels != null && at < data.Session.World.Levels.Count; at++)
                {
                    UWLevel level = data.Session.World.Levels[at];

                    if (level == null || level.TileData == null || level.TileData.Length != TilesPerLevel)
                    {
                        problems.Add("level " + (at + 1) + " has no complete tile map");

                        continue;
                    }

                    foreach (UWTile tile in level.TileData)
                    {
                        if (tile == null)
                        {
                            problems.Add("level " + level.LevelNumber + " has an empty tile");

                            break;
                        }

                        if (tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null)
                                continue;

                            objects++;

                            if (data.GameData.CommonObjectProperties != null
                                && !data.GameData.CommonObjectProperties.TryGet(obj.ID, out UWCommonObjectProperties.Entry ignored))
                                unknown++;
                        }
                    }
                }

                if (levels != 9)
                    problems.Add(levels + " levels instead of 9");

                if (unknown != 0)
                    problems.Add(unknown + " objects without an entry in COMOBJ.DAT");

                if (problems.Count == 0)
                    Pass("levels", string.Format("{0} levels, {1} objects in tiles", levels, objects));
                else
                    Fail("levels", string.Join("; ", problems));
            }
            catch (Exception exception)
            {
                Fail("levels", exception.Message);
            }
        }

        /// <summary>The string blocks the game addresses by number: messages, object and
        /// critter names, conditions, the character screen.</summary>
        private static void CheckStrings(DataImport data)
        {
            try
            {
                if (data.GameData.Strings == null || data.GameData.Strings.Blocks == null)
                {
                    Fail("strings", "no string blocks");

                    return;
                }

                int[] needed = { 1, 2, 3, 4, 5, 6, 7 };
                List<string> missing = new List<string>();
                int strings = 0;

                foreach (KeyValuePair<int, UWStringBlock> pair in data.GameData.Strings.Blocks)
                    strings += pair.Value == null || pair.Value.Strings == null ? 0 : pair.Value.Strings.Count;

                foreach (int blockNumber in needed)
                {
                    if (!data.GameData.Strings.Blocks.TryGetValue(blockNumber, out UWStringBlock block)
                        || block.Strings == null || block.Strings.Count == 0)
                        missing.Add(blockNumber.ToString());
                }

                // Block 4 holds the object names, one per object id.
                if (data.GameData.Strings.Blocks.TryGetValue(4, out UWStringBlock objectNames)
                    && objectNames.Strings != null && objectNames.Strings.Count < 465)
                    missing.Add("4 is too short (" + objectNames.Strings.Count + ")");

                if (missing.Count == 0)
                    Pass("strings", string.Format("{0} blocks, {1} strings",
                        data.GameData.Strings.Blocks.Count, strings));
                else
                    Fail("strings", "missing or too short: block " + string.Join(", ", missing));
            }
            catch (Exception exception)
            {
                Fail("strings", exception.Message);
            }
        }

        /// <summary>Every picture of the kinds the game draws from, decoded once.</summary>
        private static void CheckTextures(DataImport data)
        {
            UWTexture.TextureTypes[] types =
            {
                UWTexture.TextureTypes.WALL,
                UWTexture.TextureTypes.FLOOR,
                UWTexture.TextureTypes.OBJECTS,
                UWTexture.TextureTypes.DOORS,
                UWTexture.TextureTypes.CURSORS,
                UWTexture.TextureTypes.ANIMO
            };

            try
            {
                int textureCount = 0;
                List<string> problems = new List<string>();

                foreach (UWTexture.TextureTypes type in types)
                {
                    List<UWTexture> textures = data.GameData.Textures.GetTexturesByType(type);

                    if (textures == null || textures.Count == 0)
                    {
                        problems.Add(type + " is empty");

                        continue;
                    }

                    foreach (UWTexture texture in textures)
                    {
                        // EMPTY ENTRIES ARE NORMAL: the files end in unused slots the game
                        // never draws - three at the end of OBJECTS, one in ANIMO. Only a
                        // picture that claims a size and does not deliver the pixels is broken.
                        if (texture == null || texture.Width <= 0 || texture.Height <= 0)
                            continue;

                        if (!texture.HasPixels
                            || texture.PaletteIndices.Length < texture.Width * texture.Height)
                        {
                            problems.Add(type + " has a picture without pixels");

                            break;
                        }

                        textureCount++;
                    }
                }

                if (problems.Count == 0)
                    Pass("textures", textureCount + " pictures in " + types.Length + " kinds");
                else
                    Fail("textures", string.Join("; ", problems));
            }
            catch (Exception exception)
            {
                Fail("textures", exception.Message);
            }
        }

        /// <summary>
        /// The 3D models are not in a data file but in the game's executable, which is why
        /// only the GOG build is supported: the offsets are build-specific (see
        /// the first game's profile, ExecutableSha1).
        /// </summary>
        private static void CheckModels(string dataPath)
        {
            try
            {
                string exe = DataPath.FindExe(dataPath);

                if (exe == null)
                {
                    Fail("models", "no UW.EXE next to the data folder");

                    return;
                }

                bool supported = UWGogInstall.IsSupportedExe(exe, UWGameProfiles.Uw1);

                UW3DModelImport models = new UW3DModelImport(exe);

                int modelCount = 0;
                int faces = 0;

                for (int at = 0; at < UW3DModelImport.Count; at++)
                {
                    UW3DModel model = models.GetModel(at);

                    if (model == null || model.Faces == null || model.Faces.Count == 0)
                        continue;

                    modelCount++;
                    faces += model.Faces.Count;
                }

                // Counting alone says little - only about half of the 64 slots carry geometry
                // in uw1. What has to be there is what the game actually places.
                string missing = GetMissingModels(models);

                if (missing != null)
                    Fail("models", "no geometry for: " + missing);
                else if (!supported)
                    Fail("models", string.Format("{0} models with {1} faces, but this UW.EXE is NOT the supported GOG build - colours and models can be wrong",
                        modelCount, faces));
                else
                    Pass("models", string.Format("{0} models with {1} faces, UW.EXE is the supported build", modelCount, faces));
            }
            catch (Exception exception)
            {
                Fail("models", exception.Message);
            }
        }

        /// <summary>The models the game puts into the world by name. Null if every one of them
        /// has geometry.</summary>
        private static string GetMissingModels(UW3DModelImport models)
        {
            KeyValuePair<string, int>[] needed =
            {
                new KeyValuePair<string, int>("door frame", UW3DModelImport.ModelIndex.DoorFrame),
                new KeyValuePair<string, int>("bridge", UW3DModelImport.ModelIndex.Bridge),
                new KeyValuePair<string, int>("bench", UW3DModelImport.ModelIndex.Bench),
                new KeyValuePair<string, int>("small boulder", UW3DModelImport.ModelIndex.SmallBoulder),
                new KeyValuePair<string, int>("medium boulder", UW3DModelImport.ModelIndex.MediumBoulder),
                new KeyValuePair<string, int>("large boulder", UW3DModelImport.ModelIndex.LargeBoulder),
                new KeyValuePair<string, int>("arrow", UW3DModelImport.ModelIndex.Arrow),
                new KeyValuePair<string, int>("pillar", UW3DModelImport.ModelIndex.Pillar),
                new KeyValuePair<string, int>("shrine", UW3DModelImport.ModelIndex.Shrine),
                new KeyValuePair<string, int>("gravestone", UW3DModelImport.ModelIndex.Gravestone),
                new KeyValuePair<string, int>("moongate", UW3DModelImport.ModelIndex.Moongate),
                new KeyValuePair<string, int>("chest", UW3DModelImport.ModelIndex.Chest),
                new KeyValuePair<string, int>("nightstand", UW3DModelImport.ModelIndex.Nightstand),
                new KeyValuePair<string, int>("barrel", UW3DModelImport.ModelIndex.Barrel),
                new KeyValuePair<string, int>("chair", UW3DModelImport.ModelIndex.Chair)
            };

            List<string> missing = new List<string>();

            foreach (KeyValuePair<string, int> entry in needed)
            {
                UW3DModel model = models.GetModel(entry.Value);

                if (model == null || model.Faces == null || model.Faces.Count == 0)
                    missing.Add(entry.Key);
            }

            return missing.Count == 0 ? null : string.Join(", ", missing);
        }

        /// <summary>Intro, dreams, end sequence: every animation file of the CUTS folder is
        /// decoded and asked for its frames.</summary>
        private static void CheckCutscenes(string dataPath)
        {
            try
            {
                string folder = DataPath.FindSiblingFolder(dataPath, "CUTS");

                if (folder == null)
                {
                    Fail("cutscenes", "no CUTS folder next to the data folder");

                    return;
                }

                int files = 0;
                int frames = 0;
                List<string> problems = new List<string>();

                foreach (string file in Directory.GetFiles(folder, "CS*.N*"))
                {
                    // The .N00 of a sequence is its control script, not an animation.
                    if (file.EndsWith("00", StringComparison.OrdinalIgnoreCase))
                        continue;

                    try
                    {
                        UWCutscene cutscene = new UWCutscene(file);

                        if (cutscene.FrameCount <= 0 || cutscene.Width <= 0 || cutscene.Height <= 0)
                        {
                            problems.Add(Path.GetFileName(file) + " has no frames");

                            continue;
                        }

                        // Decoding only happens when a frame is asked for.
                        byte[] frame = cutscene.GetFrame(cutscene.FrameCount - 1);

                        if (frame == null || frame.Length < cutscene.Width * cutscene.Height)
                        {
                            problems.Add(Path.GetFileName(file) + " has a short frame");

                            continue;
                        }

                        files++;
                        frames += cutscene.FrameCount;
                    }
                    catch (Exception exception)
                    {
                        problems.Add(Path.GetFileName(file) + ": " + exception.Message);
                    }
                }

                if (problems.Count == 0 && files > 0)
                    Pass("cutscenes", string.Format("{0} files, {1} frames", files, frames));
                else
                    Fail("cutscenes", problems.Count == 0
                        ? "no animation files found"
                        : string.Join("; ", problems));
            }
            catch (Exception exception)
            {
                Fail("cutscenes", exception.Message);
            }
        }

        /// <summary>The 24 sound effects from SOUNDS.DAT, the AdLib instrument bank and every
        /// music piece the game asks for by number.</summary>
        private static void CheckSound(DataImport data)
        {
            try
            {
                if (UWDataImport.Audio.UWSoundFolders.Of(data.GameData) == null || !UWDataImport.Audio.UWSoundFolders.Of(data.GameData).IsAvailable)
                {
                    Fail("sound", "no SOUND folder");

                    return;
                }

                List<string> problems = new List<string>();

                int effects = UWDataImport.Audio.UWSoundFolders.Of(data.GameData).Effects == null ? 0 : UWDataImport.Audio.UWSoundFolders.Of(data.GameData).Effects.Count;

                if (effects != 24)
                    problems.Add(effects + " effects instead of 24");

                if (UWDataImport.Audio.UWSoundFolders.Of(data.GameData).AdlibBank == null)
                    problems.Add("no AdLib instrument bank");

                int tracks = 0;
                int notes = 0;

                foreach (KeyValuePair<string, string> track in UWSound.MusicTrackNames)
                {
                    UWXmi music = UWDataImport.Audio.UWSoundFolders.Of(data.GameData).GetMusic(track.Key, true);

                    if (music == null || music.Sequences == null || music.Sequences.Count == 0)
                    {
                        problems.Add("AW" + track.Key + " (" + track.Value + ") has no sequence");

                        continue;
                    }

                    tracks++;

                    foreach (UWXmi.Sequence sequence in music.Sequences)
                        notes += sequence.Notes == null ? 0 : sequence.Notes.Count;
                }

                if (problems.Count == 0)
                    Pass("sound", string.Format("{0} effects, {1} music pieces with {2} notes",
                        effects, tracks, notes));
                else
                    Fail("sound", string.Join("; ", problems));
            }
            catch (Exception exception)
            {
                Fail("sound", exception.Message);
            }
        }
    }
}
