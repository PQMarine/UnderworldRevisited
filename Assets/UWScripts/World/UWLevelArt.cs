using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE GAME'S DATA AND WHAT IS BUILT FROM IT FOR EVERY LEVEL, kept across the scenes: the texture atlas of the objects, the
    /// walls' texture array, the 3D models. It reads and renews them itself: another game, another folder, another language or
    /// another look of the textures and what was built from the old goes. ONE FOR THE PROGRAM (UWSceneObjects.LevelArt): every
    /// load starts the scene anew, and reading the game's files again would cost seconds each time.
    /// </summary>
    public sealed class UWLevelArt
    {
        private readonly UWSceneObjects _scene;

        public UWLevelArt(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The data loaded so far (null before the first load) - also for the language switched
        /// while the game runs (UWLanguage.Switch), which lays the game's texts over it in place.</summary>
        public DataImport Data { get; private set; }

        /// <summary>The objects' atlas, null before a world was built from this data.</summary>
        public UWObjectAtlas Atlas { get; private set; }

        /// <summary>The colour array of walls, floors and ceilings, null before a world was built from this data.</summary>
        public Texture2DArray TextureArray { get; private set; }

        /// <summary>3D models interpreted from uw.exe (shrine/ankh, ...), see UW3DModelImport. Null if no .exe is found.</summary>
        public UW3DModelImport Models { get; private set; }

        /// <summary>The sprites' xBR passes the object atlas and the creature atlases are built with, taken when a game is
        /// loaded.</summary>
        public int SpriteScalePasses { get; private set; }

        /// <summary>Filter mode the kept atlas and texture array were built with.</summary>
        private FilterMode _filterMode;

        /// <summary>The xBR passes the kept colour array was built with.</summary>
        private int _scalePasses;

        /// <summary>Whether the kept colour array's small textures were enlarged bilinear.</summary>
        private bool _smoothEnlarge;

        // ------------------------------------------------- The data

        /// <summary>
        /// The chosen game's data for a new start, with a save's world and player or its untouched ones (null). Read anew when the
        /// game, its folder or the language of its texts is another than the kept data's; else only the game in it begins anew.
        /// </summary>
        public DataImport Load(string savegame)
        {
            string path = _scene.Installation.DataPath;
            IUWGameProfile game = _scene.Installation.Game;

            // The game's texts of the language in force (UWLanguage, chosen at startup) are laid over the
            // English strings as the data is read; the shared data is read anew if they differ.
            string gameText = UWLanguage.GameTextFile(game.Game);

            if (Data != null && Data.GameData.DataPath == path && Data.GameData.GameTextFile == gameText && Data.GameData.Profile == game)
            {
                Data.LoadGame(savegame);

                return Data;
            }

            // Another game's 3D models are another program's: they go with the data they came with.
            if (Data != null && Data.GameData.Profile != game)
                Models = null;

            // The pictures made from the data that goes.
            _scene.TextureCache.Clear();
            _scene.Uw2.MenuPointer.Clear();

            // The game left behind writes its last lines into its combat log (UWCombatLog.StartSession).
            Data = new DataImport(path, savegame, gameText, game, Data != null ? Data.Session : null, _scene.Program);
            UWLanguage.LogGameText(Data.GameData.GameText, gameText);
            Atlas = null;
            TextureArray = null;

            return Data;
        }

        // ------------------------------------------------- What is built from it

        /// <summary>What was built with other settings than today's goes.</summary>
        private void DropOutdated()
        {
            if (_filterMode != FilterModeNow)
            {
                Atlas = null;
                TextureArray = null;
                _filterMode = FilterModeNow;
            }

            if (HasOtherLook)
                TextureArray = null;

            // THE SPRITES' xBR: the object atlas and the creature atlases are made anew when it changed since
            // they were built; the objects carry their places in the atlas in their meshes, so it takes effect at a load.
            if (SpriteScalePasses != SpriteScalePassesNow)
            {
                SpriteScalePasses = SpriteScalePassesNow;
                Atlas = null;
                UWCritterAnimator.ClearCaches();
            }
        }

        /// <summary>For a world: the atlas, the texture array and the 3D models, those not kept or built with other
        /// settings.</summary>
        public void Build()
        {
            DropOutdated();

            if (Atlas == null)
                Atlas = UWObjectAtlasBuilder.Build(Data, FilterModeNow, SpriteScalePasses);

            if (TextureArray == null)
                BuildTextureArray();

            // A kept array takes the textures' look's filter of now (UWTextureLook).
            if (TextureArray != null)
                TextureArray.filterMode = WorldFilterMode;

            UWInstallation installation = _scene.Installation;

            if (Models != null || installation.ExePath == null)
                return;

            // The model import reads UW.EXE at offsets of the GOG build only - the program as extracted, before
            // an editor's package changed it (its new start square would fail the check).
            if (UWGogInstall.IsSupportedExe(installation.OriginalExePath, installation.Game))
                Models = new UW3DModelImport(installation.OriginalExePath, installation.Game.Models);
            else
                Debug.LogWarning("UWLevelArt: " + installation.ExePath + " is not the supported UW.EXE (GOG version) - 3D models fall back to sprites.");
        }

        /// <summary>The textures' look changed while a world shows: with another xBR the colour array is built anew at the chosen
        /// size - true, and the old one is the caller's to free -, with the same it only takes the filter.</summary>
        public bool RenewLook()
        {
            if (!HasOtherLook)
            {
                if (TextureArray != null)
                    TextureArray.filterMode = WorldFilterMode;

                return false;
            }

            BuildTextureArray();

            return true;
        }

        /// <summary>The pictures of the textures whose palette turns (water, lava), for the kept array's size.</summary>
        public List<UWTextureArrayBuilder.AnimatedSlice> AnimatedSlices()
        {
            return UWTextureArrayBuilder.BuildAnimatedSlices(Data, WorldFilterMode, _scalePasses, _smoothEnlarge);
        }

        private void BuildTextureArray()
        {
            _scalePasses = ScalePassesNow;
            _smoothEnlarge = SmoothEnlargeNow;
            TextureArray = UWTextureArrayBuilder.Build(Data, WorldFilterMode, _scalePasses, _smoothEnlarge);
        }

        // ------------------------------------------------- The settings of now

        private bool HasOtherLook => _scalePasses != ScalePassesNow || _smoothEnlarge != SmoothEnlargeNow;

        private FilterMode FilterModeNow => _scene.Tuning != null ? _scene.Tuning.TextureFilterMode : FilterMode.Point;

        /// <summary>The xBR texture scaling (the textures' look, UWTextureLook): xBR twice,
        /// 4x, on the colour array of walls, floors and ceilings; 0 without. The palette path's index array is not touched.</summary>
        private int ScalePassesNow => UWTextureLook.ScalesByXbr(_scene.Settings.TextureLook) ? 2 : 0;

        /// <summary>The sprites' xBR (the textures' look): creatures and things scaled 4x
        /// when the look scales by xBR and Remastered is the mode at the load; the palette path reads the index atlases, which
        /// only grow, so it draws as before.</summary>
        private int SpriteScalePassesNow =>
            UWTextureLook.ScalesByXbr(_scene.Settings.TextureLook) && _scene.Graphics.Mode == UWGraphicsDetail.ModeEnum.Remastered
                ? UWSpriteXbr.Passes : 0;

        /// <summary>The walls', floors' and ceilings' colour array's filter by the textures' look: bilinear
        /// for Smooth, as the 2012 version's textures, else the project's mode. The palette path's index array is not
        /// touched.</summary>
        private FilterMode WorldFilterMode => SmoothEnlargeNow ? FilterMode.Bilinear : FilterModeNow;

        /// <summary>The floors (32 square in a 64 slice) enlarged bilinear for Smooth: enlarged by the nearest pixel, the
        /// floor would stay pixelated while the wall is smooth, as the filter only blends the 2x2 blocks'
        /// seams. The 2012 version filtered each floor at its own size.</summary>
        private bool SmoothEnlargeNow => UWTextureLook.Filter(_scene.Settings.TextureLook) == UWTextureLook.FilterEnum.Smooth;
    }
}
