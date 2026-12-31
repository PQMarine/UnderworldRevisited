using System;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE ONE OWNER OF THE RENDER MODE: holds both render paths (IUWRenderPath - UWPaletteRenderPath,
    /// UWRemasterRenderPath), switches between them and ticks the one in force. Everyone else asks
    /// UWGraphicsDetail.DrawnPath which path draws now, and hears from its PathChanged when that changes.
    ///
    /// The switch is the detail level (UWGraphicsDetail.SetLevel); the host follows the
    /// setting by itself as well, so a scene started in either mode, or a mode set while no level
    /// existed, comes up in the right path. The palette path starts on the first frame the level's
    /// atlas is there (UWPaletteRenderPath.TryStart).
    ///
    /// ALWAYS ON, in both paths: the palette's tables and the hallucination (UWPaletteCommon, ticked
    /// here every frame - the interface icons, the hallucination, the ghosts and Night Vision read
    /// them in Remastered too) and the grime (UWPaletteEffects.ApplyShared).
    ///
    /// THE ONE WRITER OF THE CAMERA'S FLAGS AND OF URP'S OCCLUSION FEATURE: the colour and depth
    /// textures, the post-processing switch and the occlusion feature. Each frame in LateUpdate the
    /// path in force says what it wants (IUWRenderPath.Wants*) and the host writes what differs.
    ///
    /// Lives on the level object, next to UWSceneStart, and goes with its scene.
    /// </summary>
    public sealed class UWRenderPathHost : UWSceneBehaviour
    {
        /// <summary>
        /// Use intermediate steps between two whole tile distances instead of taking the step of
        /// the whole tile.
        ///
        /// ON BY DEFAULT: the shading table jumps in steps of four, taken raw this
        /// produces rings with hard edges. In the original the transitions on the floor are
        /// visibly softer. Turn off only for comparison.
        /// </summary>
        [Tooltip("Use intermediate steps between two tile distances. Off gives hard rings - for comparison only.")]
        [SerializeField]
        private bool _interpolateLevels = true;

        /// <summary>
        /// Dither the intermediate step instead of rounding it.
        ///
        /// ON BY DEFAULT. An 8-bit renderer cannot paint intermediate brightness; the
        /// original therefore spreads the two neighbouring steps across the surface, which gives the
        /// textures a rougher tone. Off gives smooth but flatter surfaces - for comparison.
        /// </summary>
        [Tooltip("Dither intermediate steps instead of rounding. Gives the textures the rougher tone of the original.")]
        [SerializeField]
        private bool _dither = true;

        /// <summary>
        /// Use an ordered 4 by 4 matrix instead of the checkerboard.
        ///
        /// OFF BY DEFAULT. A close-up of the original shows a clean checkerboard pattern, i.e.
        /// exactly one intermediate step. The matrix gives sixteen gradations and looks grainy - for
        /// comparison only.
        /// </summary>
        [Tooltip("Ordered 4x4 matrix instead of checkerboard. Finer gradation, but grainy instead of checkered - for comparison only.")]
        [SerializeField]
        private bool _orderedMatrix;

        /// <summary>
        /// Size of one cell of the dither pattern in screen pixels. Zero means: calculate from the
        /// window height, so that one cell corresponds to exactly one original pixel.
        /// </summary>
        [Tooltip("Cell size of the dither pattern in screen pixels. 0 = calculate from the window height (one original pixel).")]
        [SerializeField]
        private float _ditherScale;

        /// <summary>
        /// Stretch the distance by the square root of two before shading, as the reference does.
        ///
        /// OFF BY DEFAULT. With the stretch the light reaches about one tile less far
        /// than in the original. See UWShades.GetShadeTable.
        /// </summary>
        [Tooltip("Stretch the distance by the square root of two before shading, as in the reference. Off matches the original better.")]
        [SerializeField]
        private bool _diagonalStretch;

        /// <summary>Which path draws now.</summary>
        public UWSettings.RenderModeEnum Mode => _mode;

        /// <summary>Whether the palette path is on with its materials swapped (for the dump).</summary>
        public bool IsPaletteApplied => _palette != null && _palette.IsApplied;

        private UWSettings.RenderModeEnum _mode;

        private UWPaletteRenderPath _palette;

        private UWRemasterRenderPath _remaster;

        /// <summary>The palette's tables were there this frame (EnsureTables in Update).</summary>
        public bool TablesReady { get; private set; }

        private ScreenSpaceAmbientOcclusion _occlusion;

        private bool _searchedOcclusion;

        /// <summary>The player camera's own post-processing switch, before anyone set it.</summary>
        private bool _cameraPostProcessing;

        private bool _cameraKnown;

        /// <summary>The world resolution or the gamma forced the post-processing last frame.</summary>
        private bool _postProcessingForced;

        /// <summary>The palette's tables and the hallucination feed, needed in both render paths.
        /// The XFER.DAT lookups are built with the colour table, as they follow the colour help too.</summary>
        private readonly UWPaletteCommon _common = new UWPaletteCommon();

        private UWLighting _lighting;

        /// <summary>The cameras' URP data, looked up once per camera.</summary>
        private readonly UWCameraDataSlot _mainCameraData = new UWCameraDataSlot();

        private readonly UWCameraDataSlot _remoteCameraData = new UWCameraDataSlot();

        public UWPaletteCommon Common => _common;

        public UWLighting Lighting
        {
            get
            {
                if (_lighting == null)
                    _lighting = GetComponent<UWLighting>();

                return _lighting;
            }
        }

        private void Awake()
        {
            _palette = new UWPaletteRenderPath(this);
            _remaster = new UWRemasterRenderPath(this);
        }

        private readonly UWViewGamma _viewGamma = new UWViewGamma();

        protected override void Entered()
        {
            _mode = Scene.Graphics.WantedPath;
        }

        private void OnDestroy()
        {
            _palette.Dispose();
            _remaster.Dispose();
            _viewGamma.Dispose();

            // The occlusion feature goes off with the host.
            SetOcclusion(false);
        }

        private IUWRenderPath Path(UWSettings.RenderModeEnum mode)
        {
            return mode == UWSettings.RenderModeEnum.Palette ? (IUWRenderPath)_palette : _remaster;
        }

        /// <summary>The old path goes (its Deactivate leaves the field clean), the new one comes, and
        /// then the others hear of it. The mode is the new one already while the old path goes, so
        /// what it sets up again on its way out (the player light) is set up for the new one.</summary>
        internal void SwitchPath(UWSettings.RenderModeEnum mode)
        {
            if (mode == _mode)
            {
                // The same mode again: the palette path starts if it has not yet (Low chosen once more
                // retries a start that failed, as the toggle did).
                if (mode == UWSettings.RenderModeEnum.Palette && !_palette.IsApplied)
                    _palette.Activate();

                return;
            }

            IUWRenderPath old = Path(_mode);

            _mode = mode;

            old.Deactivate();
            Path(mode).Activate();

            Scene.Graphics.TellPathChanged(mode);
        }

        private void Update()
        {
            UWSettings.RenderModeEnum wanted = Scene.Graphics.WantedPath;

            if (wanted != _mode)
                SwitchPath(wanted);
            else if (_mode == UWSettings.RenderModeEnum.Palette)
                _palette.TryStart();

            // The lookup textures are set IN THE OLD RENDER PATH AS WELL: the
            // UI icons always go through the palette (see UWIconPalette), even
            // when the world is currently lit with URP. Without this their rotation froze
            // as soon as the detail level left the palette path.
            TablesReady = EnsureTables();

            if (TablesReady)
            {
                if (_mode == UWSettings.RenderModeEnum.Palette)
                    _palette.Tick();

                TickCommon();
            }

            if (_mode == UWSettings.RenderModeEnum.Remastered)
                _remaster.Tick();
        }

        private void LateUpdate()
        {
            UWPaletteEffects.ApplyShared(Settings);

            IUWRenderPath path = Path(_mode);

            path.LateTick();

            _viewGamma.Tick(transform, Settings);
            ApplyCameraFlags(path);
            SetOcclusion(path.WantsOcclusion);
        }

        /// <summary>
        /// The palette's tables in both paths, and the palette path's index array and dungeon
        /// material. True when all are there.
        /// </summary>
        public bool EnsureTables()
        {
            if (Scene.Data == null)
                return false;

            // The colour help is baked into the tables, so a change means building them again
            // (see UWColourVision, UWPaletteCommon.EnsureTables).
            bool tables = _common.EnsureTables(Scene.Data, _diagonalStretch);
            bool indexArray = _palette.EnsureIndexArray(Scene.Data);

            if (!tables || !indexArray)
                return false;

            return _palette.EnsureMaterial();
        }

        /// <summary>
        /// Everything at brightness step zero - the original colours without any shading.
        ///
        /// BOUND TO THE SAME KEY as the full brightness of the old render path (B, see
        /// UWLighting.ToggleDebugBrightness). A separate switch would only be confusing: the
        /// old path brightens via the ambient light, the palette path cannot do that - it
        /// knows no light sources but calculates from light level and distance (see
        /// UWShades). The highest light level alone is not enough for this: it is bright
        /// up close but still darkens with distance. That is why full bright bypasses the calculation
        /// in the shader entirely and takes step zero.
        /// </summary>
        public bool FullBright
        {
            get
            {
                UWLighting lighting = Lighting;

                return lighting != null && lighting.IsBright;
            }
        }

        /// <summary>The hallucination effect on screen now (UWHallucinationState), for the help
        /// window's hidden values - NoEffect while none runs.</summary>
        public int HallucinationEffect => _common.HallucinationEffect;

        /// <summary>The palette of the palette effect.</summary>
        public int HallucinationPalette => _common.HallucinationPalette;

        /// <summary>The palette's globals of this frame, in both paths.</summary>
        private void TickCommon()
        {
            UWLighting lighting = Lighting;
            bool paletteOn = _palette.IsApplied;
            int lightLevel = lighting != null ? lighting.LightLevel : 0;

            float steps = Scene.Tuning != null
                ? Scene.Tuning.PaletteRotationStepsPerSecond
                : 4f;

            UWDataImport.DataImport data = Scene.Data;
            // The hallucination's globals are set only when its effect changes - once at the start as
            // well, or a scene loaded after one with an effect would keep showing it.
            // The second game's come from its own vitals: the idle UWCharacter's is always 0.
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;
            int hallucination = vitals != null ? vitals.Needs.Hallucination : 0;

            _common.FollowHallucination(Scene.Session.PresentationRandom, hallucination, data, Scene.Game.IsSecondGameWorld ? Scene.Program : null);

            UWShadePalette.ApplyGlobals(_common.ShownColours,
                _common.ShadeTable, _common.RotationTable, lightLevel,
                UWFlicker.RotationStep(Time.time, steps),
                _interpolateLevels, _dither, _orderedMatrix,
                _ditherScale > 0f ? _ditherScale : UWShadePalette.GetDitherCell(Settings), Scene.Game.IsSecondGame,
                (FullBright || IsUnlitLevel()) && paletteOn);

            // THE VISION GRID'S REACH on an unlit level: the original draws nothing beyond the light
            // level's radius there either (preset_grid); the debug brightness keeps showing all.
            UWShaderGlobals.SetFloat(UWShaderIds.SightCut, IsUnlitLevel() && paletteOn && !FullBright ? 1f : 0f);

            // The polygon corners' shade (UWCornerLevel, UWPaletteLookup.hlsl) of this light level.
            if (data != null && data.GameData.Shades != null && data.GameData.Shades.TryGet(lightLevel, out UWShades.Entry shade))
            {
                UWShaderGlobals.SetVector(UWShaderIds.ShadeFormula, new Vector4(shade.Shading, shade.DistanceBeforeShading,
                    shade.StartingLightLevel, shade.ViewingDistance));
                UWShaderGlobals.SetVector(UWShaderIds.ViewScale, new Vector4(UWClassicLayout.Frame.ViewXScale / 32768f,
                    UWClassicLayout.Frame.ViewZoom / 32768f, 0f, 0f));
            }

            // NIGHT VISION: at light level 5 the original loads MONO.DAT as its light table
            // (OpenAndApplyShadesDat_ovr142_0), so its view turns grey. For the world only - the
            // interface keeps its colours.
            Texture2D worldTable = _common.ShownColours;

            if (lightLevel == UWShadePalette.MonochromeLightLevel && !(FullBright && paletteOn))
                worldTable = _common.GetMonochromeTable(data) ?? worldTable;

            UWShaderGlobals.SetTexture(UWShaderIds.WorldColourTable, worldTable);

            // Only while the hallucination does not swap the palette: the lookups are built from
            // palette 0. (Remastered's own XFER mixing is UWRemasterRenderPath's.)
            UWShadePalette.ApplyXferGlobals(_common.Shown.InverseLookup, _common.Shown.XferColours,
                _palette.WantsSceneColour);

            // The hallucination's palette reaches the whole interface, as the VGA palette does - in
            // either render path, the interface goes through the palette in both.
            UWUiPaletteSwap.Follow(_common.HallucinationTable != null && _common.Shown.InverseLookup != null);
        }

        /// <summary>
        /// THE VOID IS DRAWN UNLIT (process_grid, UnderworldExhumed GRIDDB.C): on level 9 the original
        /// sets lighton to 0 for the frame, so every wall, floor, ceiling, model face and sprite takes
        /// row 0 of the light table - the full colours, no distance shading, no shade dither - and the
        /// special shading mode is off. The light table itself stays the one in force (night vision's
        /// grey still applies). Remastered and Palette colours draw it with a bright ambient light
        /// (UWLighting.UnlitAsAmbient).
        /// </summary>
        public bool IsUnlitLevel()
        {
            // THE SECOND GAME (UW2 plan phase 2 step 3): process_grid turns lighting off on levels 65 to
            // 72 other than 68, (PlayerLevel - 1) / 8 == 8 (Underworld Exhumed uw2 3d/GRIDDB.C:202-210). Its
            // session has no rule set yet, so the first game's Void from the rules cannot be asked.
            if (Scene.Installation.Game.Game == UWDataImport.UWData.UWGame.Uw2)
                return UWDataImport.UWData.UWDarknessUw2.IsUnlitLevel(Scene.LevelIndex + 1);

            return Scene.LevelIndex == Scene.Session.Rules.Levels.Void;
        }

        /// <summary>
        /// The camera's flags as the path in force wants them, on the player camera and on the remote
        /// view (Roaming Sight, the camera trap), which draws in its place.
        ///
        /// The translucent pixels read what lies behind them (URP's opaque texture, a copy of the
        /// picture after everything solid is drawn - UWBillboardPalette). The copy costs a pass, so
        /// the camera asks for it only while the palette path mixes that way. The remote view is a
        /// second camera, and its translucent pixels need the copy of ITS picture.
        ///
        /// The DEPTH texture the whole time the palette path is on: the renderer draws it in a
        /// prepass (UWUniversalRenderer, copy depth mode "force prepass"), and the sprites read the
        /// geometry behind them from it (UWPainterOrder.hlsl, UWPainterSpriteVisible).
        ///
        /// THE POST-PROCESSING while Remastered's Volume is on, and while the world is drawn at the
        /// original's resolution (UWWorldResolution.ForcesPostProcessing: URP applies the
        /// nearest-neighbour filter only in its post-processing passes); otherwise the camera keeps
        /// its own value, remembered before anyone set it (the world resolution's forcing is not the
        /// camera's own). The remote view gets it from the world resolution only, and when that goes
        /// off, what the render mode wants. The 3D view's gamma (UWViewGamma.ForcesPostProcessing,
        /// GitHub issue 9) forces it the same way, in both paths.
        /// </summary>
        private void ApplyCameraFlags(IUWRenderPath path)
        {
            bool colour = path.WantsSceneColour;
            bool depth = path.WantsSceneDepth;
            bool forced = (Scene.WorldResolution != null && Scene.WorldResolution.ForcesPostProcessing) || _viewGamma.ForcesPostProcessing(Settings);

            UniversalAdditionalCameraData main = _mainCameraData.Get(Camera.main);

            if (main != null)
            {
                RequireSceneColour(main, colour, depth);

                if (!_cameraKnown)
                {
                    _cameraPostProcessing = main.renderPostProcessing && !forced;
                    _cameraKnown = true;
                }

                SetPostProcessing(main, _cameraPostProcessing || path.WantsPostProcessing || forced);
            }

            if (Scene.RemoteCamera != null)
            {
                UniversalAdditionalCameraData remote = _remoteCameraData.Get(Scene.RemoteCamera.ViewCamera);

                RequireSceneColour(remote, colour, depth);

                if (forced)
                    SetPostProcessing(remote, true);
                else if (_postProcessingForced)
                    SetPostProcessing(remote, _mode == UWSettings.RenderModeEnum.Remastered);
            }

            _postProcessingForced = forced;
        }

        private static void SetPostProcessing(UniversalAdditionalCameraData data, bool on)
        {
            if (data != null && data.renderPostProcessing != on)
                data.renderPostProcessing = on;
        }

        /// <summary>
        /// URP's occlusion feature as the path in force wants it: the palette ambient occlusion reads
        /// it, Remastered draws with it. The feature is a sub-asset of the renderer asset. From outside
        /// it can only be reached through the loaded objects - there is no public list of renderer
        /// features at runtime.
        /// </summary>
        private void SetOcclusion(bool on)
        {
            if (!_searchedOcclusion)
            {
                _searchedOcclusion = true;

                ScreenSpaceAmbientOcclusion[] found = Resources.FindObjectsOfTypeAll<ScreenSpaceAmbientOcclusion>();

                if (found != null && found.Length > 0)
                    _occlusion = found[0];
                else
                    Debug.LogWarning("Remastered: no occlusion feature found - "
                        + "run \"Underworld Revisited/Remastered/Set up URP\" once.");
            }

            if (_occlusion != null && _occlusion.isActive != on)
                _occlusion.SetActive(on);
        }

        private static void RequireSceneColour(UniversalAdditionalCameraData data, bool required, bool depth)
        {
            if (data == null)
                return;

            CameraOverrideOption wanted = required ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;

            if (data.requiresColorOption != wanted)
                data.requiresColorOption = wanted;

            CameraOverrideOption depthOption = depth ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;

            if (data.requiresDepthOption != depthOption)
                data.requiresDepthOption = depthOption;
        }

        /// <summary>After every build of the level (UWLevelPicture): a jump within the same level
        /// rebuilds everything as well.</summary>
        public void OnLevelBuilt()
        {
            _palette.OnLevelBuilt();
            _remaster.OnLevelBuilt();
        }

        /// <summary>A node built after the level (UWLevelPicture, UWWorldView): onto the path
        /// in force.</summary>
        public void OnObjectSpawned(GameObject spawned)
        {
            Path(_mode).OnObjectSpawned(spawned);
        }
    }
}
