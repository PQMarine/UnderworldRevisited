using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The "Remastered" render mode: hard pixels as in the original, but modern lighting.
    ///
    /// A RENDER PATH (IUWRenderPath): UWRenderPathHost switches and ticks it, and the lights
    /// and the ground shadows are its children (IUWRemasterFeature), ticked while it is in force and
    /// cleared when it goes. The camera's post-processing switch and the occlusion feature are the
    /// host's: this path says it wants them (WantsPostProcessing, WantsOcclusion).
    ///
    /// THE STAGES:
    ///
    ///   1. Height from brightness, normals from that, and with them normal mapping in the dungeon shader
    ///      including specular highlights from torch light.
    ///   2. Bloom, occlusion and tonemapping.
    ///   3. Gloss and glow via the palette ranges: whatever is painted in lava colours (16-23)
    ///      glows and barely reflects; whatever is painted in water colours (48-63) reflects.
    ///      Metal is left out - there is no established range for it in the palette.
    ///   4. Parallax with stepped height: the view ray marches over the height map, joints
    ///      and stones shift against each other. The height is rounded to a few steps,
    ///      which suits the hard pixels.
    ///
    /// HOW IT IS HOOKED IN: not as a separate build path and not as a material swap as
    /// in the palette path, but as a switch on the EXISTING URP material. Both
    /// share shader, meshes, UVs and slices; the difference is a keyword
    /// (_UW_REMASTER), a second texture array and a few sliders.
    ///
    /// THE POST-PROCESSING hangs on a separate Volume that is created here at runtime and
    /// is only active in this mode; likewise the post-processing switch on the
    /// camera. With the effects off and in the palette path both stay off, the image is unchanged.
    ///
    /// ONE-TIME SETUP: the URP assets need postProcessData and the
    /// occlusion feature - see UWRemasterSetup ("Underworld Revisited/Remastered/Set up URP"). The STRENGTH of the occlusion is set in the renderer asset
    /// (UWUniversalRenderer, feature "ScreenSpaceAmbientOcclusion"), not here: URP keeps its
    /// settings internal, from outside only the whole feature can be switched on and off.
    ///
    /// THE NORMAL ARRAY is only created when the mode is selected for the first time - it costs
    /// as much memory as the colour set and would be built for nothing in the palette path. It is
    /// UWTextureCache's, the same array the palette effects'
    /// hollows and depth read.
    /// </summary>
    public sealed class UWRemasterRenderPath : IUWRenderPath
    {
        /// <summary>High enough to lie above all Volumes added later.</summary>
        private const float VolumePriority = 1000f;

        private readonly UWRenderPathHost _host;

        /// <summary>The normals and heights for the relief strength - UWTextureCache owns the array,
        /// shared with the palette effects. If the strength changes, the cache builds it again.</summary>
        private Texture2DArray _normalArray;

        /// <summary>The palette indices per pixel - they tell what kind of material a
        /// spot is (lava, water, stone). UWTextureCache's, shared with the palette path.</summary>
        private Texture2DArray _indexArray;

        /// <summary>Gloss and glow for each palette index (UWTextureCache).</summary>
        private Texture2D _materialLut;

        private Material _appliedMaterial;

        private bool _applied;

        /// <summary>The material and the settings revision (UWSettings.Revision) the sliders were last
        /// pushed for, so the material floats are not set every frame.</summary>
        private Material _pushedMaterial;

        private int _pushedRevision;

        private Volume _volume;

        private Bloom _bloom;

        private Tonemapping _tonemapping;

        /// <summary>Remastered's ghosts mix through the raw XFER tables this frame.</summary>
        private bool _xfer;

        /// <summary>The placed lights and the ground shadows (IUWRemasterFeature).</summary>
        private readonly List<IUWRemasterFeature> _features = new List<IUWRemasterFeature>();

        public UWRemasterRenderPath(UWRenderPathHost host)
        {
            _host = host;

            _features.Add(new UWRemasterLights(host));
            _features.Add(new UWRemasterGroundShadows(host));
        }

        public UWSettings.RenderModeEnum Mode => UWSettings.RenderModeEnum.Remastered;

        /// <summary>Whether the keyword and the arrays are on the dungeon material.</summary>
        public bool IsApplied => _applied;

        /// <summary>The ghosts' XFER mixing reads the picture behind them (UWHallucination.hlsl).</summary>
        public bool WantsSceneColour => _xfer;

        public bool WantsSceneDepth => false;

        /// <summary>The Volume needs the camera's post-processing while this path is applied.</summary>
        public bool WantsPostProcessing => _applied;

        public bool WantsOcclusion
        {
            get
            {
                UWSettings settings = _host.Scene.Tuning;

                return _applied && settings != null && settings.RemasterAmbientOcclusion;
            }
        }

        /// <summary>Nothing to do at once: the material is set up in the next Tick, as soon as the
        /// scene's dungeon material is there.</summary>
        public void Activate()
        {
        }

        /// <summary>
        /// Off: the keyword goes, the Volume goes off, the lights and the ground shadows go, and the
        /// raw tables only this path's shaders read are taken away, so they do not stay set in the palette path.
        /// </summary>
        public void Deactivate()
        {
            if (_applied)
                Remove();

            foreach (IUWRemasterFeature feature in _features)
                feature.Clear();

            _xfer = false;
            UWShaderGlobals.SetFloat(UWShaderIds.RemasterXfer, 0f);
            UWShaderGlobals.SetFloat(UWShaderIds.SpriteFilter, 0f);
            UWShaderGlobals.ClearTexture(UWPaletteCommon.Raw.ColoursId);
            UWShaderGlobals.ClearTexture(UWPaletteCommon.Raw.LightEffectId);
            UWShaderGlobals.ClearTexture(UWPaletteCommon.Raw.InverseLookupId);
            UWShaderGlobals.ClearTexture(UWPaletteCommon.Raw.XferColoursId);
        }

        public void Tick()
        {
            UWSettings settings = _host.Scene.Tuning;

            if (settings == null)
                return;

            // Remastered's ghosts through the palette's XFER tables, in raw colours
            // (UWHallucination.hlsl) - on the whole URP path, every detail level above Low, whose
            // sprites read the same tables. Only while the hallucination does not swap the palette.
            _xfer = _host.TablesReady && UWPaletteCommon.EnsureRaw(_host.Scene.Data)
                && _host.Common.HallucinationTable == null;

            UWShaderGlobals.SetFloat(UWShaderIds.RemasterXfer, _xfer ? 1f : 0f);
            UWShaderGlobals.SetFloat(UWShaderIds.Demaster, settings.RemasterDemaster ? 1f : 0f);

            // The textures' look's filter for the sprites, the pictures on walls, the models' faces and the weapon
            // (UWSpriteFilter.hlsl, UWWeaponFilterUI): at once, the shaders blend the texels themselves.
            UWShaderGlobals.SetFloat(UWShaderIds.SpriteFilter, _host.Scene.Materials.SpriteFilter);

            Material material = _host.Scene.Materials.Dungeon;

            if (material != null)
            {
                // A new material (different level build) is noticed here and gets set up again.
                if (!_applied || material != _appliedMaterial
                    || !_host.Scene.TextureCache.IsCurrentNormalArray(_normalArray, _host.Scene.Data, settings.RemasterHeightStrength))
                    Apply(material, settings);

                PushMaterialValues(material, settings);

                // The viewer's ice relief (UWUserSettings.IceRelief) is no effect value and moves no settings revision:
                // pushed every frame, one float.
                material.SetFloat(UWShaderIds.IceRelief, _host.Scene.Settings.IceRelief);
                UpdatePostProcessing(settings);
            }

            foreach (IUWRemasterFeature feature in _features)
                feature.Tick(settings);
        }

        public void LateTick()
        {
        }

        /// <summary>A rebuilt level shows itself here as another material or another level index
        /// (the lights) - nothing to forget.</summary>
        public void OnLevelBuilt()
        {
        }

        /// <summary>Remastered draws the URP materials as they are; the ground shadows find a new
        /// object with their next scan.</summary>
        public void OnObjectSpawned(GameObject spawned)
        {
        }

        /// <summary>The source material itself: this path switches the material, it does not swap it.</summary>
        public Material GetMaterial(Material source)
        {
            return null;
        }

        private void Apply(Material material, UWSettings settings)
        {
            if (_host.Scene.Data == null)
                return;

            // Built when first asked for, the normals again when the strength changed (the cache
            // logs how long that took).
            _normalArray = _host.Scene.TextureCache.GetNormalArray(_host.Scene.Data, settings.RemasterHeightStrength);
            _indexArray = _host.Scene.TextureCache.GetIndexArray(_host.Scene.Data);
            _materialLut = _host.Scene.TextureCache.GetMaterialLookup(_host.Scene.Data.GameData.Profile.Game);

            material.SetTexture(UWShaderIds.NormalArray, _normalArray);
            material.SetTexture(UWShaderIds.IndexArray, _indexArray);
            material.SetTexture(UWShaderIds.MaterialLut, _materialLut);
            material.SetTexture(UWShaderIds.IceSliceTable, _host.Scene.TextureCache.GetIceSliceTable(_host.Scene.Data));
            material.EnableKeyword(UWShaderIds.RemasterKeyword);

            _appliedMaterial = material;
            _applied = true;
        }

        private void Remove()
        {
            if (_appliedMaterial != null)
                _appliedMaterial.DisableKeyword(UWShaderIds.RemasterKeyword);

            if (_volume != null)
                _volume.gameObject.SetActive(false);

            _appliedMaterial = null;
            _applied = false;
        }

        /// <summary>
        /// The sliders onto the dungeon material - when the material is another one or the settings
        /// changed (UWSettings.Revision: the detail level writes them, an Inspector edit marks them),
        /// not every frame.
        /// </summary>
        private void PushMaterialValues(Material material, UWSettings settings)
        {
            if (material == _pushedMaterial && settings.Revision == _pushedRevision)
                return;

            _pushedMaterial = material;
            _pushedRevision = settings.Revision;

            material.SetFloat(UWShaderIds.NormalStrength, settings.RemasterNormalStrength);
            material.SetFloat(UWShaderIds.SpecularStrength, settings.RemasterSpecularStrength);
            material.SetFloat(UWShaderIds.SpecularPower, settings.RemasterSpecularPower);
            material.SetFloat(UWShaderIds.EmissiveStrength, settings.RemasterEmissiveStrength);
            material.SetFloat(UWShaderIds.Roughness, settings.RemasterRoughness);
            material.SetFloat(UWShaderIds.SpecularBase, settings.RemasterSpecularBase);
            material.SetFloat(UWShaderIds.WrapLighting, settings.RemasterWrapLighting);
            material.SetFloat(UWShaderIds.ParallaxDepth, settings.RemasterParallaxDepth);
            material.SetFloat(UWShaderIds.ParallaxLevels, settings.RemasterParallaxLevels);
            material.SetFloat(UWShaderIds.ParallaxSteps, settings.RemasterParallaxSteps);
            material.SetFloat(UWShaderIds.SelfShadowStrength, settings.RemasterSelfShadow);
            material.SetFloat(UWShaderIds.SelfShadowDepth, settings.RemasterSelfShadowDepth);
            material.SetFloat(UWShaderIds.SelfShadowReach, settings.RemasterSelfShadowReach);
            material.SetFloat(UWShaderIds.SelfShadowSoftness, settings.RemasterSelfShadowSoftness);
            material.SetFloat(UWShaderIds.CavityStrength, settings.RemasterCavity);
            material.SetFloat(UWShaderIds.ParallaxSign, settings.RemasterParallaxInvert ? -1f : 1f);
        }

        // ------------------------------------------------- Post-processing

        /// <summary>
        /// Bloom, tonemapping and the colour help according to the settings. The Volume is created
        /// the first time and then stays; setting its values costs nothing compared to rebuilding.
        /// The occlusion is the host's (WantsOcclusion).
        /// </summary>
        private void UpdatePostProcessing(UWSettings settings)
        {
            EnsureVolume();

            if (_volume == null)
                return;

            _volume.gameObject.SetActive(true);

            if (_bloom != null)
            {
                // DEMASTERING leaves every pixel a colour of the palette (UWHallucination.hlsl), so nothing
                // that mixes colours afterwards stays on: no bloom, no tonemapping.
                _bloom.active = settings.RemasterBloomIntensity > 0f && !settings.RemasterDemaster;
                _bloom.intensity.value = settings.RemasterBloomIntensity;
                _bloom.threshold.value = settings.RemasterBloomThreshold;
                _bloom.scatter.value = settings.RemasterBloomScatter;
            }

            if (_tonemapping != null)
            {
                _tonemapping.active = settings.RemasterTonemapping
                    != UWSettings.RemasterTonemappingEnum.Off && !settings.RemasterDemaster;

                _tonemapping.mode.value = settings.RemasterTonemapping
                    == UWSettings.RemasterTonemappingEnum.Aces
                        ? TonemappingMode.ACES : TonemappingMode.Neutral;
            }

            UpdateColourVision(settings.RemasterDemaster);
        }

        private ChannelMixer _channelMixer;

        private ColorAdjustments _colourAdjustments;

        /// <summary>The colour matrix, brightness and contrast of the colour help, in the units of
        /// the pipeline: the mixer counts in percent, the exposure in stops. DEMASTERED the world comes
        /// out of the colour table, which holds the colour help (and Night Vision's grey) already:
        /// here it would apply twice.</summary>
        private void UpdateColourVision(bool demaster)
        {
            float[] matrix = UWColourVision.Filter.Matrix;

            if (_channelMixer != null)
            {
                _channelMixer.active = UWColourVision.Filter.HasMatrix && !demaster;

                _channelMixer.redOutRedIn.value = matrix[0] * 100f;
                _channelMixer.redOutGreenIn.value = matrix[1] * 100f;
                _channelMixer.redOutBlueIn.value = matrix[2] * 100f;
                _channelMixer.greenOutRedIn.value = matrix[3] * 100f;
                _channelMixer.greenOutGreenIn.value = matrix[4] * 100f;
                _channelMixer.greenOutBlueIn.value = matrix[5] * 100f;
                _channelMixer.blueOutRedIn.value = matrix[6] * 100f;
                _channelMixer.blueOutGreenIn.value = matrix[7] * 100f;
                _channelMixer.blueOutBlueIn.value = matrix[8] * 100f;
            }

            if (_colourAdjustments != null)
            {
                float brightness = Mathf.Max(0.05f, UWColourVision.Brightness);
                bool nightVision = IsNightVision();

                _colourAdjustments.active = (UWColourVision.IsActive || nightVision) && !demaster;
                _colourAdjustments.postExposure.value = Mathf.Log(brightness, 2f);
                _colourAdjustments.contrast.value = Mathf.Clamp((UWColourVision.Contrast - 1f) * 100f, -100f, 100f);
                _colourAdjustments.saturation.value = nightVision ? -100f : 0f;
            }
        }

        /// <summary>
        /// NIGHT VISION IN THIS PATH TOO (grey in Palette, in colour here): at
        /// light level 5 the original loads MONO.DAT as its light table and the view turns grey
        /// (UWRenderPathHost, OpenAndApplyShadesDat_ovr142_0). This path draws the world in its
        /// raw colours, so the camera's own grading takes the colour out instead - the world only,
        /// the interface lies on its own canvases above the camera and keeps its colours, as in the
        /// palette path. The full-brightness key gives the highest level, so it ends the grey here as
        /// it does there.
        /// </summary>
        private bool IsNightVision()
        {
            UWLighting lighting = _host.Scene.Lighting;

            return lighting != null && lighting.LightLevel == UWShadePalette.MonochromeLightLevel;
        }

        private void EnsureVolume()
        {
            if (_volume != null)
                return;

            GameObject holder = new GameObject("UW Remastered Volume");

            holder.transform.SetParent(_host.transform, false);

            _volume = holder.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = VolumePriority;
            _volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.profile.name = "UW Remastered";

            // With true all parameters of the component are marked as "overridden" - otherwise
            // the default value stays and setting it has no effect.
            _bloom = _volume.profile.Add<Bloom>(true);
            _tonemapping = _volume.profile.Add<Tonemapping>(true);

            // The colour help for colour vision deficiencies: in this path the world is not drawn
            // through the palette, so the pipeline's own channel mixer carries the same matrix
            // (see UWColourVision). The interface above it goes through the palette and is already
            // corrected there.
            _channelMixer = _volume.profile.Add<ChannelMixer>(true);
            _colourAdjustments = _volume.profile.Add<ColorAdjustments>(true);
        }

        /// <summary>
        /// The scene goes: the lights with it, and the Volume's profile. NOT the three arrays: they
        /// are UWTextureCache's and kept across scenes, so a save loaded in Remastered does not build them again.
        /// </summary>
        public void Dispose()
        {
            foreach (IUWRemasterFeature feature in _features)
                feature.Dispose();

            if (_volume != null && _volume.profile != null)
                Object.Destroy(_volume.profile);
        }
    }
}
