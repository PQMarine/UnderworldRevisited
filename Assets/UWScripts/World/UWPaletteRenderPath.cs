using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PALETTE PATH (IUWRenderPath). UWRenderPathHost switches and ticks it; its children are the palette effects
    /// (UWPaletteEffects) and the sweep mask (UWSweepMaskDriver), ticked only while it is in force
    /// and cleared when it goes (Deactivate). What both paths read of the palette - the tables, the
    /// hallucination, the dither - is UWPaletteCommon's and the host's.
    ///
    /// The switch is the detail level of the Graphics menu and the options panel
    /// (UWGraphicsDetail.SetLevel: Low is the palette path, every other level Remastered).
    ///
    /// THE PALETTE PATH IS THE DEFAULT - UWSettings.RenderMode is set to Palette,
    /// and the host starts it by itself as soon as the level's atlas is there (TryStart).
    ///
    /// Implemented as a material swap after the fact and not as a separate build path: the swap
    /// is needed for the switch while the game runs anyway, and both paths share meshes, UVs and
    /// slice numbers. A second build path would be double work with no gain.
    ///
    /// WHAT GETS SWITCHED: everything that runs on the dungeon shader. That is the
    /// geometry chunks and everything sharing their material - door frame narrow sides,
    /// secret doors and the wall-textured faces of real 3D models (see UWObjectSpawner).
    ///
    /// SPRITES AND CREATURES are switched as well: they run on UW/Billboard and
    /// get the index version of their atlas (see UWObjectAtlasBuilder and
    /// UWCritterAtlasBuilder, both from the same packing run as the colour atlas, so the UVs
    /// remain valid unchanged). Inscriptions on walls (UW/Decal) get UW/DecalPalette the same way.
    ///
    /// THE SOLID-COLOUR FACES of the 3D models (UWLevelMaterials.ModelSolid) and the
    /// portcullis (UWLevelMaterials.Portcullis) get UW/ModelPalette: in the colour path
    /// they carry their colour as vertex colour and multiply it with a white tile - an index
    /// cannot be multiplied, so the palette version reads the index from the vertex instead.
    ///
    /// The UI is not switched here: the icons always go through the palette anyway
    /// (see UWIconPalette).
    ///
    /// THE PLAYER LIGHT IS OFF in the palette path (see SetSideEffects). The palette shader
    /// calculates only from light level and distance, an additional URP light would take effect twice.
    ///
    /// What TO EXPECT, so that bugs can be told apart from intent:
    ///
    ///   - hard brightness steps instead of a smooth falloff, in rings around the player. That is
    ///     correct; the original switches in sixteen steps via a table.
    ///   - a fixed view distance beyond which it turns black - three tiles without light, seven
    ///     with the brightest light source.
    ///   - no effect at all of wall torches on the walls. In the original they light up nothing.
    ///   - flickering on distant floors, because index textures cannot have mipmaps.
    ///   - water and lava keep moving, but via the rotation table instead of
    ///     pre-baked images.
    /// </summary>
    public sealed class UWPaletteRenderPath : IUWRenderPath
    {
        /// <summary>Names of the shaders whose material is swapped, and their
        /// palette version.</summary>
        private const string DungeonShaderName = "UW/Dungeon";

        private const string BillboardShaderName = "UW/Billboard";

        private const string PaletteBillboardShaderName = "UW/BillboardPalette";

        private const string PaletteModelShaderName = "UW/ModelPalette";

        private const string DecalShaderName = "UW/Decal";

        private const string PaletteDecalShaderName = "UW/DecalPalette";

        private readonly UWRenderPathHost _host;

        /// <summary>The world's palette indices; UWTextureCache owns the array.</summary>
        private Texture2DArray _indexArray;

        private Material _paletteMaterial;

        private Material _modelMaterial;

        private Material _modelFrontMaterial;

        private Material _portcullisMaterial;

        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();

        /// <summary>The original material list per renderer. A LIST, because the
        /// 3D models carry three materials - wall texture, atlas graphic and solid-colour
        /// faces - and swapping only the first would mean forgetting two thirds.</summary>
        private readonly List<Material[]> _originals = new List<Material[]>();

        /// <summary>For each colour texture its index version. Fetched anew on every apply,
        /// because creature atlases only come into being when the first creature of their kind appears.
        /// </summary>
        private readonly Dictionary<Texture, Texture> _indexTextures = new Dictionary<Texture, Texture>();

        /// <summary>For each sprite material its palette version, so that not every
        /// apply creates new materials.</summary>
        private readonly Dictionary<Material, Material> _paletteMaterials = new Dictionary<Material, Material>();

        /// <summary>The palette renderer's own effects, ticked while this path is in force.</summary>
        private readonly UWPaletteEffects _effects;

        /// <summary>The original's view sweep for the sprites, ticked while this path is in force.</summary>
        private readonly UWSweepMaskDriver _sweepMask;

        private bool _active;

        private int _appliedLevel = -1;

        /// <summary>Number of creature atlases at the last swap - see Tick.</summary>
        private int _appliedAtlasCount = -1;

        private bool _started;

        public UWPaletteRenderPath(UWRenderPathHost host)
        {
            _host = host;
            _effects = new UWPaletteEffects(host);
            _sweepMask = new UWSweepMaskDriver(host);
        }

        public UWSettings.RenderModeEnum Mode => UWSettings.RenderModeEnum.Palette;

        /// <summary>Whether the materials are swapped - the palette path is on.</summary>
        public bool IsApplied => _active;

        /// <summary>The palette XFER mixing reads the picture behind the translucent pixels, while the
        /// hallucination does not swap the palette (the lookups are built from palette 0).</summary>
        public bool WantsSceneColour => _active && _host.Common.HallucinationTable == null;

        /// <summary>The DEPTH texture the whole time the palette path is on: the sprites read the
        /// geometry behind them from it (UWPainterOrder.hlsl, UWPainterSpriteVisible).</summary>
        public bool WantsSceneDepth => _active;

        public bool WantsPostProcessing => false;

        /// <summary>The palette ambient occlusion reads URP's occlusion texture.</summary>
        public bool WantsOcclusion => UWPaletteEffects.AmbientOcclusionLevels(_host.Scene.Settings) > 0f;

        private UWLevelMaterials Materials => _host.Scene.Materials;

        /// <summary>Switch on by itself at start (the render mode asks for the palette path). Only
        /// from the host's Update, because the scene's start builds the materials and atlases in its
        /// own Start - before that there would be nothing to swap.</summary>
        public void TryStart()
        {
            if (_started || _active)
                return;

            if (Materials.Atlas == null)
                return;

            _started = true;

            Start();
        }

        /// <summary>On the first switch-on the tables are built, afterwards they stay around - a
        /// switch then costs nothing more.</summary>
        public void Activate()
        {
            _started = true;

            if (!_active)
                Start();
        }

        private void Start()
        {
            if (!_host.EnsureTables())
            {
                Debug.LogError("Render path: palette tables could not be built");
                return;
            }

            _active = true;
            _appliedLevel = -1;

            SetSideEffects(true);

            Debug.Log("Render path: Palette (SHADES.DAT and LIGHT.DAT)");
        }

        /// <summary>
        /// Off: the materials go back, the side effects too, and the effects and the sweep mask clear
        /// the globals only this path reads (UWPaletteEffects.Clear, UWSweepMaskDriver.Clear), so a Remastered dump
        /// shows no light map, normal array or shadow list.
        /// </summary>
        public void Deactivate()
        {
            if (_active)
            {
                Restore();

                _active = false;

                SetSideEffects(false);

                Debug.Log("Render path: URP lighting");
            }

            _started = true;

            _effects.Clear();
            _sweepMask.Clear();
        }

        /// <summary>
        /// What else besides the materials depends on the render path.
        ///
        /// POINT LIGHT: in the palette path there are no local light sources, the brightness
        /// comes only from light level and distance. An additional URP light would take effect
        /// twice. The light is set up anew at once, so it is off from the first
        /// frame of the palette path and not only when the next light change comes.
        ///
        /// TEXTURE ANIMATION: UWAnimatedTextures copies pre-baked water and lava images
        /// into the slices of the COLOUR array every frame. The palette path does not use this array
        /// at all - it rotates the whole palette via a single number in the shader. The copying
        /// would be pure waste. The NORMAL array's water slices (the Palette effects' relief) still
        /// move with it, so the animator stays on and only skips the colours.
        /// </summary>
        private void SetSideEffects(bool palette)
        {
            UWLighting lighting = _host.Lighting;

            if (lighting != null)
            {
                lighting.SuppressPlayerLight = palette;
                lighting.RefreshPlayerLight();
            }

            UWAnimatedTextures animator = _host.GetComponent<UWAnimatedTextures>();

            // The colours stay still on this path, the water's relief moves on for the Palette effects.
            if (animator != null)
                animator.CopiesColours = !palette;
        }

        /// <summary>
        /// After a level change there are new chunks that carry the old material again.
        /// Only while the palette path is on - otherwise nothing is to be swapped.
        ///
        /// ADDITIONALLY for a new CREATURE KIND: its atlas only comes into being when the first
        /// creature of this kind appears (see UWCritterAnimator). If one joins after the swap
        /// - behind a secret wall just opened, for example -, the
        /// colour atlas -> index atlas mapping does not know its atlas yet, the swap fails
        /// silently, and exactly this creature stays on the old path. It stands out immediately,
        /// because the player light is off in the palette path: the creature then appears dark.
        /// </summary>
        public void Tick()
        {
            int atlasCount = UWCritterAnimator.AtlasCount;

            if (_active
                && (_host.Scene.LevelIndex != _appliedLevel || atlasCount != _appliedAtlasCount))
            {
                Apply();

                _appliedLevel = _host.Scene.LevelIndex;
                _appliedAtlasCount = atlasCount;
            }
        }

        /// <summary>The effects and the sweep mask, after the frame moved the camera.</summary>
        public void LateTick()
        {
            _effects.Tick();
            _sweepMask.Tick();
        }

        /// <summary>
        /// Forgets what was swapped last - the swap then runs over everything again on the next
        /// frame.
        ///
        /// Called after every rebuild of a level. The swap must not depend only on the LEVEL NUMBER: a jump
        /// to a tile on the SAME level rebuilds everything with the same number, and the fresh geometry
        /// would stay on the URP materials, as if the jump had switched the render path.
        /// </summary>
        public void OnLevelBuilt()
        {
            _appliedLevel = -1;
            _appliedAtlasCount = -1;
        }

        /// <summary>
        /// The world's palette indices from UWTextureCache, asked for until it hands them out (the
        /// cache builds the array again for another data set and destroys the old one).
        /// </summary>
        public bool EnsureIndexArray(UWDataImport.DataImport data)
        {
            if (_indexArray == null)
            {
                _indexArray = _host.Scene.TextureCache.GetIndexArray(data);

                if (_paletteMaterial != null && _indexArray != null)
                    _paletteMaterial.SetTexture(UWShaderIds.IndexArray, _indexArray);
            }

            return _indexArray != null;
        }

        /// <summary>The palette version of the dungeon material, made once.</summary>
        public bool EnsureMaterial()
        {
            if (_paletteMaterial == null)
                _paletteMaterial = UWLevelAssembler.CreateMaterial(_indexArray, "UW Dungeon (Palette)",
                    UWSettings.RenderModeEnum.Palette);

            return _paletteMaterial != null;
        }

        /// <summary>Swaps the material on everything that has a palette version (see
        /// GetMaterial), and remembers what was on it before.</summary>
        private void Apply()
        {
            Restore();
            CollectIndexTextures();

            foreach (MeshRenderer renderer in _host.GetComponentsInChildren<MeshRenderer>(true))
                SwapRenderer(renderer);
        }

        /// <summary>
        /// Puts an object created AFTER THE FACT onto the palette path.
        ///
        /// Apply runs once per level over everything present at that time. Whatever appears later -
        /// a dropped item, a hit effect, the remains of a creature,
        /// the secret door behind an opened wall - would otherwise keep the URP materials
        /// and be the only thing lit by the player light, as if exactly this
        /// object still ran on the old renderer.
        ///
        /// While the palette path is off a no-op - nothing is to be swapped then.
        /// </summary>
        public void OnObjectSpawned(GameObject spawned)
        {
            if (spawned == null || !_active || _paletteMaterial == null)
                return;

            // Anew EVERY TIME: a freshly created creature can be the first of its kind, and
            // then its atlas has only just come into being. The mapping is then outdated,
            // even if it is not empty. The cost is two small caches.
            CollectIndexTextures();

            foreach (MeshRenderer renderer in spawned.GetComponentsInChildren<MeshRenderer>(true))
                SwapRenderer(renderer);
        }

        /// <summary>Swaps the materials of ONE renderer and remembers what was on it
        /// before - so that a switch back to Remastered restores the old state.</summary>
        private void SwapRenderer(MeshRenderer renderer)
        {
            if (renderer == null)
                return;

            Material[] materials = renderer.sharedMaterials;

            if (materials == null || materials.Length == 0)
                return;

            Material[] replacements = new Material[materials.Length];
            bool any = false;

            for (int at = 0; at < materials.Length; at++)
            {
                replacements[at] = materials[at];

                Material swapped = GetMaterial(materials[at]);

                if (swapped == null)
                    continue;

                replacements[at] = swapped;
                any = true;
            }

            if (!any)
                return;

            _renderers.Add(renderer);
            _originals.Add(materials);

            renderer.sharedMaterials = replacements;
        }

        /// <summary>
        /// The palette version of a material, or null if there is none.
        ///
        /// The solid-colour model faces and the portcullis are checked FIRST: in the colour path
        /// they run on the same shader as the wall inscriptions (UW/Decal), so they differ only by
        /// the material itself (see UWLevelMaterials.ModelSolid and Portcullis).
        /// </summary>
        public Material GetMaterial(Material material)
        {
            if (material == null || material.shader == null)
                return null;

            UWLevelMaterials materials = Materials;

            if (material == materials.ModelSolid)
                return GetPaletteModel(ref _modelMaterial, "UW Model Faces (Palette)",
                    UnityEngine.Rendering.CullMode.Off, true);

            if (material == materials.ModelSolidFront)
                return GetPaletteModel(ref _modelFrontMaterial, "UW Model Faces, front only (Palette)",
                    UnityEngine.Rendering.CullMode.Back, true);

            if (material == materials.Portcullis)
                return GetPaletteModel(ref _portcullisMaterial, "UW Portcullis (Palette)",
                    UnityEngine.Rendering.CullMode.Back, false);

            if (material.shader.name == DungeonShaderName)
                return _paletteMaterial;

            if (material.shader.name == BillboardShaderName)
                return GetPaletteBillboard(material, PaletteBillboardShaderName);

            if (material.shader.name == DecalShaderName)
                return GetPaletteBillboard(material, PaletteDecalShaderName);

            return null;
        }

        /// <summary>The material of the solid-colour model faces or of the portcullis, cached in
        /// cache. It needs no texture - the index is stored on the vertex.
        ///
        /// modelDepth: the model faces are not hidden by the floor and the ceiling of their own
        /// tile (UWOwnTile). The palette path builds its OWN material here, so the keyword
        /// of the colour path's material (UWLevelMaterials) does not reach it and it must be set here.
        /// Not for the portcullis.</summary>
        private Material GetPaletteModel(ref Material cache, string name,
            UnityEngine.Rendering.CullMode cull, bool modelDepth)
        {
            if (cache != null)
                return cache;

            Shader shader = Shader.Find(PaletteModelShaderName);

            if (shader == null)
            {
                Debug.LogError("Render path: shader " + PaletteModelShaderName + " not found");
                return null;
            }

            cache = new Material(shader);
            cache.name = name;
            cache.SetFloat(UWShaderIds.Cull, (float)cull);

            if (modelDepth)
                UWOwnTile.Enable(cache);

            return cache;
        }

        /// <summary>Fetches the colour texture to index texture mapping for objects and
        /// creatures. Must be done anew on every apply: creature atlases only come into being
        /// when the first creature of their kind appears.</summary>
        private void CollectIndexTextures()
        {
            _indexTextures.Clear();

            UWObjectAtlas atlas = Materials.Atlas;

            if (atlas != null && atlas.Atlas != null && atlas.IndexAtlas != null)
                _indexTextures[atlas.Atlas] = atlas.IndexAtlas;

            UWCritterAnimator.CollectIndexTextures(_indexTextures);
        }

        /// <summary>
        /// The palette version of a sprite or decal material. Alpha cutoff, depth bias and the
        /// blend state are carried over - only the texture is swapped for the index version
        /// and the shader changed.
        ///
        /// Returns null if there is no index version of this texture. Then the
        /// material stays as it is - better a sprite on the old path than a wrongly
        /// coloured one.
        /// </summary>
        private Material GetPaletteBillboard(Material source, string shaderName)
        {
            Material result;

            if (_paletteMaterials.TryGetValue(source, out result))
                return result;

            Texture indexTexture;

            if (source.mainTexture == null
                || !_indexTextures.TryGetValue(source.mainTexture, out indexTexture))
                return null;

            Shader shader = Shader.Find(shaderName);

            if (shader == null)
            {
                Debug.LogError("Render path: shader " + shaderName + " not found");
                return null;
            }

            result = new Material(shader);
            result.name = source.name + " (Palette)";

            result.SetTexture(UWShaderIds.IndexTex, indexTexture);

            // Only carry over what both sides know. The decal shader has neither
            // depth bias nor an adjustable blend state.
            CopyFloat(source, result, UWShaderIds.Cutoff);
            CopyFloat(source, result, UWShaderIds.DepthBias);
            CopyFloat(source, result, UWShaderIds.SrcBlend);
            CopyFloat(source, result, UWShaderIds.DstBlend);
            CopyFloat(source, result, UWShaderIds.ZWrite);
            CopyFloat(source, result, UWShaderIds.Cull);
            CopyFloat(source, result, UWShaderIds.BigRadius);
            // Creatures and items: their own tile does not cover them (UWOwnTile).
            UWOwnTile.CopyTo(source, result);

            result.renderQueue = source.renderQueue;

            _paletteMaterials[source] = result;

            return result;
        }

        /// <summary>Copies a float value if both materials know it.</summary>
        private static void CopyFloat(Material from, Material to, int id)
        {
            if (from.HasFloat(id) && to.HasFloat(id))
                to.SetFloat(id, from.GetFloat(id));
        }

        private void Restore()
        {
            for (int at = 0; at < _renderers.Count; at++)
            {
                if (_renderers[at] != null)
                    _renderers[at].sharedMaterials = _originals[at];
            }

            _renderers.Clear();
            _originals.Clear();

            _appliedLevel = -1;
        }

        /// <summary>The scene goes: the effects' and the sweep mask's textures with it. The materials
        /// are left as the toggle left them before this step.</summary>
        public void Dispose()
        {
            _effects.Dispose();
            _sweepMask.Dispose();
        }
    }
}
