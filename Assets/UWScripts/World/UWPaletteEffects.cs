using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PALETTE RENDERER'S OWN EFFECTS. Each
    /// one only moves the shade level before the palette lookup, so the picture keeps the palette's
    /// colours (UWPaletteEffects.hlsl). Each has its own strength in the user's settings, 0 = off, and
    /// all of them are off by default: the palette path stays the original's until the player asks.
    ///
    ///   ambient occlusion  URP's screen-space occlusion, which the Remastered mode uses as well, in
    ///                      shade levels (_UWPaletteAO).
    ///   grime              darker levels where a wall or a step up meets the floor, wandering in
    ///                      width like piled dirt, from the tile map (_UWPaletteGrime,
    ///                      UWPaletteEffects.hlsl).
    ///   depth              the Remastered parallax on whole texels, with a self shadow in levels
    ///                      (_UWPaletteDepth).
    ///   hollows            the Remastered height array as levels: the joints darker (_UWPaletteCavity);
    ///                      its relief (_UWPaletteRelief) is built but not offered - see UpdateRelief.
    ///   ground shadows     darker levels under what stands in the world as a sprite, the nearest 64
    ///                      (_UWPaletteShadows).
    ///   glow               lava and the light sources' bright pixels keep their full colour
    ///                      (_UWPaletteGlow, _UWGlowSprite on the light sources' renderers).
    ///   light sources      the list of glowing things both modes share (UWLightSourceTable) and every
    ///                      lava tile, each lit like a carried light of its own level by the
    ///                      original's SHADES.DAT table, walls casting shadows (UWPaletteLightMap,
    ///                      _UWPaletteLightMap); fire flickers. Within the player's own view distance
    ///                      only, so a source never lets one see further than the original.
    ///
    /// Ticked by the palette path (UWPaletteRenderPath.LateTick) while it is in force and cleared
    /// when it goes (Clear): every effect off, and the globals only the palette shaders read taken
    /// away, so a Remastered dump shows none of them.
    /// The grime is the one
    /// effect both modes draw (ApplyShared, from UWRenderPathHost every frame). URP's occlusion
    /// feature is the host's: the palette path wants it while the ambient occlusion is above 0
    /// (UWPaletteRenderPath.WantsOcclusion).
    /// The values go through UWShaderGlobals, which writes only what changed: the copies
    /// of the user's settings once, the shadow array and the light map while something moves.
    /// </summary>
    public sealed class UWPaletteEffects
    {
        private readonly UWRenderPathHost _host;

        private UWUserSettings Settings => _host.Scene.Settings;

        public UWPaletteEffects(UWRenderPathHost host)
        {
            _host = host;
        }

        /// <summary>The most levels ambient occlusion may darken by.</summary>
        public const float MaxAmbientOcclusion = 6f;

        /// <summary>The renderers marked as glowing light sources, to unmark them again.</summary>
        private readonly List<Renderer> _glowing = new List<Renderer>();

        private MaterialPropertyBlock _glowBlock;

        private float _nextGlowScan;

        private bool _glowMarked;

        /// <summary>The most levels relief and hollows may move by.</summary>
        public const float MaxRelief = 6f;

        /// <summary>The most the depth may be. 3 is the Remastered depth itself, and beyond it the
        /// parallax breaks up - so the presets stay at or below 3, but Own reaches 6 like every other slider.</summary>
        public const float MaxDepth = 6f;

        /// <summary>The largest cell of the dither pattern, in pixels of the picture.</summary>
        public const float MaxDitherCell = 12f;

        /// <summary>
        /// THE PRESETS: Off as the original, Subtle near it without new light, Full with
        /// everything. Own is whatever the sliders hold otherwise.
        /// </summary>
        public enum PresetEnum
        {
            Off,
            Subtle,
            Full,
            Own
        }

        private struct Preset
        {
            public float Occlusion;
            public float Grime;
            public int GrimeTone;
            public float Depth;
            public float Hollows;
            public float Shadows;
            public bool Glow;
            public bool Lights;
        }

        private static readonly Preset[] s_presets =
        {
            new Preset { Occlusion = 0f, Grime = 0f, GrimeTone = 1, Depth = 0f, Hollows = 0f, Shadows = 0f, Glow = false, Lights = false },
            new Preset { Occlusion = 1.5f, Grime = 2f, GrimeTone = 1, Depth = 1.5f, Hollows = 1.5f, Shadows = 2f, Glow = true, Lights = false },
            new Preset { Occlusion = 3f, Grime = 3f, GrimeTone = 1, Depth = 3f, Hollows = 3f, Shadows = 3f, Glow = true, Lights = true },
        };

        /// <summary>Sets every palette effect to a preset and saves (Own: nothing changes).</summary>
        public static void ApplyPreset(UWUserSettings settings, PresetEnum preset)
        {
            if (preset == PresetEnum.Own)
                return;

            Preset presetValues = s_presets[(int)preset];

            settings.PaletteAmbientOcclusion = presetValues.Occlusion;
            settings.PaletteGrime = presetValues.Grime;
            settings.PaletteGrimeTone = presetValues.GrimeTone;
            settings.PaletteDepth = presetValues.Depth;
            settings.PaletteCavity = presetValues.Hollows;
            settings.PaletteGroundShadows = presetValues.Shadows;
            settings.PaletteGlow = presetValues.Glow;
            settings.PaletteLightSources = presetValues.Lights;
            settings.Save();
        }

        /// <summary>Which preset the sliders hold now (Own if none).</summary>
        public static PresetEnum CurrentPreset(UWUserSettings settings)
        {
            for (int at = 0; at < s_presets.Length; at++)
            {
                Preset preset = s_presets[at];

                if (Mathf.Approximately(settings.PaletteAmbientOcclusion, preset.Occlusion)
                    && Mathf.Approximately(settings.PaletteGrime, preset.Grime)
                    && (preset.Grime <= 0f || settings.PaletteGrimeTone == preset.GrimeTone)
                    && Mathf.Approximately(settings.PaletteDepth, preset.Depth)
                    && Mathf.Approximately(settings.PaletteCavity, preset.Hollows)
                    && Mathf.Approximately(settings.PaletteGroundShadows, preset.Shadows)
                    && settings.PaletteGlow == preset.Glow
                    && settings.PaletteLightSources == preset.Lights)
                    return (PresetEnum)at;
            }

            return PresetEnum.Own;
        }

        /// <summary>The normal and height array, asked for the first time relief or hollows are on;
        /// UWTextureCache owns it (a destroyed one reads as null here).</summary>
        private Texture2DArray _normalArray;

        /// <summary>The grime's colour tables, one row per tone (UWGrimeTint), built once.</summary>
        private Texture2D _grimeTintTable;

        /// <summary>The most levels a ground shadow may darken by (UWGroundShadowRule).</summary>
        public const float MaxGroundShadows = UWGroundShadowRule.MaxPaletteLevels;

        /// <summary>As many casters as the shader takes (UW_GROUND_SHADOWS).</summary>
        private const int MaxShadowCasters = 64;

        private readonly List<Transform> _casters = new List<Transform>();

        private readonly List<float> _casterRadius = new List<float>();

        private readonly Vector4[] _shadowData = new Vector4[MaxShadowCasters];

        private readonly List<int> _casterOrder = new List<int>();

        /// <summary>Each caster's squared distance from the eye this frame, by caster - read by
        /// CompareCasters, which is made once, so the sort takes no closure over the eye and allocates nothing every frame.</summary>
        private readonly List<float> _casterDistance = new List<float>();

        private System.Comparison<int> _compareCasters;

        private float _nextCasterScan;

        /// <summary>The most levels the grime along the walls may darken by.</summary>
        public const float MaxGrime = 6f;

        // The light level each source shines with (UWLightSourceTable.Row.PaletteLightLevel), the lava
        // tile's level and dimming (UWLightSourceTable.LavaPalette*) and the swing of open fire
        // (UWFlicker.PaletteFireLevel) are shared tables and rules.

        /// <summary>How often the sources are looked for again, in seconds (a torch taken or put
        /// down, a creature on fire walking).</summary>
        private const float SourceInterval = 0.5f;

        private readonly UWPaletteLightMap _lightMap = new UWPaletteLightMap();

        private readonly List<UWPaletteLightMap.Source> _sources = new List<UWPaletteLightMap.Source>();

        /// <summary>For every changing source: the entity it follows (null for none) and its phase
        /// of the flicker.</summary>
        private readonly List<Transform> _sourceFollow = new List<Transform>();

        private readonly List<float> _sourceBase = new List<float>();

        private readonly List<float> _sourcePhase = new List<float>();

        private Texture2D _lightTexture;

        private UWLevel _lightLevel;

        private int _sourceSignature;

        private float _nextSourceCheck;

        /// <summary>The ambient occlusion chosen in the settings, in levels.</summary>
        public static float AmbientOcclusionLevels(UWUserSettings settings) => Mathf.Clamp(settings.PaletteAmbientOcclusion, 0f, MaxAmbientOcclusion);

        /// <summary>
        /// What both render modes draw of these effects: the grime (UWGrime.hlsl), set by UWRenderPathHost every
        /// frame in either mode.
        /// </summary>
        public static void ApplyShared(UWUserSettings settings)
        {
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteGrime, Mathf.Clamp(settings.PaletteGrime, 0f, MaxGrime));
            UWShaderGlobals.SetVector(UWShaderIds.GrimeToneColour, GrimeToneColour(settings));
        }

        /// <summary>Every frame while the palette path is in force (UWPaletteRenderPath.LateTick).</summary>
        public void Tick()
        {
            float occlusion = AmbientOcclusionLevels(Settings);

            UWShaderGlobals.SetFloat(UWShaderIds.PaletteAO, occlusion);
            UpdateGrimeTint();
            UpdateRelief();

            UpdateLights(Settings.PaletteLightSources);
            UpdateShadows(Mathf.Clamp(Settings.PaletteGroundShadows, 0f, MaxGroundShadows));
            UpdateGlow(Settings.PaletteGlow);
        }

        /// <summary>
        /// The palette path goes (UWPaletteRenderPath.Deactivate): every effect off, the glow marks
        /// taken away, and the textures and the shadow list only the palette shaders read cleared.
        /// </summary>
        public void Clear()
        {
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteAO, 0f);

            UWShaderGlobals.SetFloat(UWShaderIds.GrimeTint, 0f);
            UWShaderGlobals.ClearTexture(UWShaderIds.GrimeTintTable);

            UWShaderGlobals.SetFloat(UWShaderIds.PaletteRelief, 0f);
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteCavity, 0f);
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteDepth, 0f);
            UWShaderGlobals.ClearTexture(UWShaderIds.PaletteNormalArray);
            UWShaderGlobals.SetVector(UWShaderIds.PaletteParallax, Vector4.zero);
            UWShaderGlobals.SetVector(UWShaderIds.PaletteSelfShadow, Vector4.zero);

            UpdateLights(false);
            UWShaderGlobals.ClearTexture(UWShaderIds.PaletteLightMap);

            UWShaderGlobals.SetFloat(UWShaderIds.PaletteShadowStrength, 0f);
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteShadowCount, 0f);
            UWShaderGlobals.ClearVectorArray(UWShaderIds.PaletteShadows);

            UpdateGlow(false);
        }

        // ------------------------------------------------- Relief and hollows

        private void UpdateRelief()
        {
            // RELIEF IS NOT OFFERED: lit by whole levels from the eye it reads as painted noise, and on the
            // shifted texels of the depth its normals flip between stone and joint. Form comes from
            // the depth and its self shadow, the joints from the hollows. The shader keeps it at 0.
            float relief = 0f;
            float cavity = Mathf.Clamp(Settings.PaletteCavity, 0f, MaxRelief);
            float depth = Mathf.Clamp(Settings.PaletteDepth, 0f, MaxDepth);

            if (cavity > 0f || depth > 0f)
            {
                UWSettings settings = _host.Scene.Tuning;

                // Built once, and again when the height strength changes - by UWTextureCache, the same array
                // Remastered uses.
                if (_host.Scene.Data != null && settings != null)
                    _normalArray = _host.Scene.TextureCache.GetNormalArray(_host.Scene.Data, settings.RemasterHeightStrength);
            }

            if (_normalArray == null)
            {
                relief = 0f;
                cavity = 0f;
                depth = 0f;
            }
            else
            {
                UWShaderGlobals.SetTexture(UWShaderIds.PaletteNormalArray, _normalArray);
            }

            UWShaderGlobals.SetFloat(UWShaderIds.PaletteRelief, relief);
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteCavity, cavity);
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteDepth, depth);

            // The Remastered parallax and self shadow values (UWRemasterRenderPath sets the same on its
            // material), so both modes share one tuning.
            UWSettings values = _host.Scene.Tuning;

            if (values != null)
            {
                UWShaderGlobals.SetVector(UWShaderIds.PaletteParallax, new Vector4(values.RemasterParallaxDepth, values.RemasterParallaxLevels,
                    values.RemasterParallaxSteps, values.RemasterParallaxInvert ? -1f : 1f));
                UWShaderGlobals.SetVector(UWShaderIds.PaletteSelfShadow, new Vector4(values.RemasterSelfShadowDepth, values.RemasterSelfShadowReach,
                    values.RemasterSelfShadowSoftness, 0f));
            }
        }

        // ------------------------------------------------- Grime colour

        /// <summary>The Remastered grime's multiplier on the albedo at full grime: the tone
        /// (UWGrimeTint.GetTone) brightened so the darkest channel keeps some of the colour, or a plain
        /// darkening for "no colour".</summary>
        private static Vector4 GrimeToneColour(UWUserSettings settings)
        {
            UWGrimeTint.ToneEnum tone = (UWGrimeTint.ToneEnum)Mathf.Clamp(settings.PaletteGrimeTone, 0, UWGrimeTint.ToneCount - 1);

            if (tone == UWGrimeTint.ToneEnum.None)
                return new Vector4(0.45f, 0.45f, 0.45f, 1f);

            UWGrimeTint.GetTone(tone, out int r, out int g, out int b);

            // The tones are dark colours (92/64/34 and the like); as a multiplier they are scaled so
            // the brightest channel is 0.6.
            float scale = 0.6f / Mathf.Max(1, Mathf.Max(r, Mathf.Max(g, b)));

            return new Vector4(r * scale, g * scale, b * scale, 1f);
        }

        private void UpdateGrimeTint()
        {
            int tone = Mathf.Clamp(Settings.PaletteGrimeTone, 0, UWGrimeTint.ToneCount - 1);

            if (_grimeTintTable == null && _host.Scene.Data != null && _host.Scene.Data.GameData.Palettes != null)
                _grimeTintTable = UWTextureFactory.GrimeTintTable(_host.Scene.Data.GameData.Palettes.GetPalette(0),
                    _host.Scene.Data.GameData.Profile.Game);

            if (_grimeTintTable != null)
                UWShaderGlobals.SetTexture(UWShaderIds.GrimeTintTable, _grimeTintTable);

            UWShaderGlobals.SetFloat(UWShaderIds.GrimeTint, _grimeTintTable != null ? tone : 0f);
        }

        // ------------------------------------------------- Glow

        /// <summary>The light sources' renderers carry _UWGlowSprite while the glow is on (looked for
        /// every SourceInterval, as things come and go); off, the marks are taken away again.</summary>
        private void UpdateGlow(bool on)
        {
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteGlow, on ? 1f : 0f);

            if (!on)
            {
                if (_glowMarked)
                {
                    MarkGlowing(0f);
                    _glowing.Clear();
                    _glowMarked = false;
                }

                return;
            }

            UWLevelPicture picture = _host.Scene.LevelPicture;

            if (picture == null || Time.unscaledTime < _nextGlowScan)
                return;

            _nextGlowScan = Time.unscaledTime + SourceInterval;
            _glowing.Clear();

            foreach (UWEntityInfo entity in picture.GetWorldEntities())
            {
                if (entity == null || entity.ObjectData == null || !_host.Scene.Session.LightSourceTable.IsLightSource(entity.ObjectData.ID))
                    continue;

                _glowing.AddRange(entity.GetComponentsInChildren<Renderer>(true));
            }

            MarkGlowing(1f);
            _glowMarked = true;
        }

        private void MarkGlowing(float value)
        {
            if (_glowBlock == null)
                _glowBlock = new MaterialPropertyBlock();

            foreach (Renderer renderer in _glowing)
            {
                if (renderer == null)
                    continue;

                renderer.GetPropertyBlock(_glowBlock);

                if (Mathf.Approximately(_glowBlock.GetFloat(UWShaderIds.GlowSprite), value))
                    continue;

                _glowBlock.SetFloat(UWShaderIds.GlowSprite, value);
                renderer.SetPropertyBlock(_glowBlock);
            }
        }

        // ------------------------------------------------- Ground shadows

        /// <summary>The casters nearest the eye into the shader's array every frame; who casts is
        /// looked for again every SourceInterval.</summary>
        private void UpdateShadows(float strength)
        {
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteShadowStrength, strength);

            UWLevelPicture picture = _host.Scene.LevelPicture;
            Camera camera = Camera.main;

            if (strength <= 0f || picture == null || camera == null)
            {
                UWShaderGlobals.SetFloat(UWShaderIds.PaletteShadowCount, 0f);
                return;
            }

            if (Time.unscaledTime >= _nextCasterScan)
            {
                _nextCasterScan = Time.unscaledTime + SourceInterval;
                CollectCasters(picture);
            }

            Vector3 eye = camera.transform.position;

            _casterOrder.Clear();
            _casterDistance.Clear();

            for (int at = 0; at < _casters.Count; at++)
            {
                bool active = _casters[at] != null && _casters[at].gameObject.activeInHierarchy;

                _casterDistance.Add(active ? (_casters[at].position - eye).sqrMagnitude : 0f);

                if (active)
                    _casterOrder.Add(at);
            }

            if (_compareCasters == null)
                _compareCasters = CompareCasters;

            _casterOrder.Sort(_compareCasters);

            int count = Mathf.Min(MaxShadowCasters, _casterOrder.Count);

            for (int at = 0; at < count; at++)
            {
                int caster = _casterOrder[at];
                Vector3 position = _casters[caster].position;

                _shadowData[at] = new Vector4(position.x, position.y, position.z, _casterRadius[caster]);
            }

            UWShaderGlobals.SetVectorArray(UWShaderIds.PaletteShadows, _shadowData);
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteShadowCount, count);
        }

        /// <summary>Nearer the eye first (this frame's distances, _casterDistance).</summary>
        private int CompareCasters(int a, int b)
        {
            return _casterDistance[a].CompareTo(_casterDistance[b]);
        }

        /// <summary>Who casts a ground shadow: what stands in the world as a sprite, as in the
        /// Remastered mode (UWRemasterGroundShadows) - not the light sources, nothing in flight; as
        /// wide as its collider in plan view. The one rule of both modes: UWGroundShadowRule.</summary>
        private void CollectCasters(UWLevelPicture picture)
        {
            _casters.Clear();
            _casterRadius.Clear();

            foreach (UWEntityInfo entity in picture.GetWorldEntities())
            {
                if (entity == null || !entity.gameObject.activeInHierarchy
                    || !UWGroundShadowCasters.TryGetWidth(_host.Scene.Session, entity, true, out float width))
                    continue;

                _casters.Add(entity.transform);
                _casterRadius.Add(UWGroundShadowRule.PaletteRadius(width));
            }
        }

        // ------------------------------------------------- Light sources

        private void UpdateLights(bool on)
        {
            UWLevelPicture picture = _host.Scene.LevelPicture;

            if (!on || _host.Scene.Level == null || _host.Scene.Data == null)
            {
                UWShaderGlobals.SetFloat(UWShaderIds.PaletteLights, 0f);
                _lightLevel = null;
                return;
            }

            bool newLevel = _lightLevel != _host.Scene.Level;

            if (newLevel)
            {
                _lightLevel = _host.Scene.Level;
                _lightMap.SetLevel(_lightLevel, _host.Scene.Data.GameData.Shades);
                _sourceSignature = 0;
                _nextSourceCheck = 0f;
            }

            if (Time.unscaledTime >= _nextSourceCheck)
            {
                _nextSourceCheck = Time.unscaledTime + SourceInterval;
                CollectSources(picture);
            }

            // The changing sources: their place and the flicker of open fire.
            for (int at = 0; at < _sources.Count; at++)
            {
                UWPaletteLightMap.Source source = _sources[at];

                if (!source.Changing)
                    continue;

                Transform follow = _sourceFollow[at];

                if (follow != null)
                {
                    source.X = follow.position.x / UWWorldScale.TileSize;
                    source.Y = follow.position.z / UWWorldScale.TileSize;
                }

                source.LightLevel = UWFlicker.PaletteFireLevel(UWLightFlicker.Perlin, _sourcePhase[at],
                    Time.time, _sourceBase[at]);
                _sources[at] = source;
            }

            _lightMap.Compose(_sources);
            UploadLightMap();
            UWShaderGlobals.SetFloat(UWShaderIds.PaletteLights, 1f);
        }

        /// <summary>The sources of the level: every entity on the list of glowing things (open fire
        /// and creatures changing), and every lava tile (steady). The static part of the map is
        /// drawn anew only when the steady ones changed.</summary>
        private void CollectSources(UWLevelPicture picture)
        {
            _sources.Clear();
            _sourceFollow.Clear();
            _sourceBase.Clear();
            _sourcePhase.Clear();

            int signature = 17;
            UWEntityInfo[] entities = picture.GetWorldEntities();

            foreach (UWEntityInfo entity in entities)
            {
                if (entity == null || entity.ObjectData == null || !entity.gameObject.activeInHierarchy
                    || !_host.Scene.Session.LightSourceTable.TryGet(entity.ObjectData.ID, out UWLightSourceTable.Row row))
                    continue;

                float level = row.PaletteLightLevel;
                Vector3 at = entity.transform.position;
                bool creature = entity.GetComponent<UWCritter>() != null;
                bool changing = row.OpenFire || creature;

                _sources.Add(new UWPaletteLightMap.Source
                {
                    X = at.x / UWWorldScale.TileSize,
                    Y = at.z / UWWorldScale.TileSize,
                    LightLevel = level,
                    Changing = changing
                });
                _sourceFollow.Add(creature ? entity.transform : null);
                _sourceBase.Add(level);
                _sourcePhase.Add(UWFlicker.PalettePhase(at.x, at.z));

                if (!changing)
                    signature = (signature * 31) + Mathf.RoundToInt(at.x) + (Mathf.RoundToInt(at.z) * 7919) + entity.ObjectData.ID;
            }

            UWTileQueries queries = _host.Scene.Session.World.Queries;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = _lightLevel.GetTile(x, y);

                    if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid || !queries.IsLavaTile(tile))
                        continue;

                    _sources.Add(new UWPaletteLightMap.Source { X = x, Y = y,
                        LightLevel = UWLightSourceTable.LavaPaletteLightLevel, Dim = UWLightSourceTable.LavaPaletteDim });
                    _sourceFollow.Add(null);
                    _sourceBase.Add(UWLightSourceTable.LavaPaletteLightLevel);
                    _sourcePhase.Add(0f);
                    signature = (signature * 31) + x + (y * 64);
                }
            }

            if (signature != _sourceSignature)
            {
                _sourceSignature = signature;
                _lightMap.BuildStatic(_sources);
            }
        }

        private void UploadLightMap()
        {
            if (_lightTexture == null)
            {
                _lightTexture = new Texture2D(UWPaletteLightMap.Size, UWPaletteLightMap.Size, TextureFormat.R8, false, true);
                _lightTexture.name = "UW Palette Light Map";
                _lightTexture.filterMode = FilterMode.Bilinear;
                _lightTexture.wrapMode = TextureWrapMode.Clamp;
            }

            _lightTexture.SetPixelData(_lightMap.Map, 0);
            _lightTexture.Apply(false, false);
            UWShaderGlobals.SetTexture(UWShaderIds.PaletteLightMap, _lightTexture);
        }

        /// <summary>The palette path goes with its scene (UWPaletteRenderPath.Dispose).</summary>
        public void Dispose()
        {
            // Not the normal array: UWTextureCache owns it.
            foreach (Texture texture in new Texture[] { _lightTexture, _grimeTintTable })
            {
                if (texture != null)
                {
                    UWShaderGlobals.Invalidate(texture);
                    Object.Destroy(texture);
                }
            }

            _lightTexture = null;
            _grimeTintTable = null;
        }
    }
}
