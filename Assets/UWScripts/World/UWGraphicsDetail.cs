using System;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// HOW THE WORLD IS DRAWN, ON TWO AXES (the four levels mixed which mode with
    /// how many effects, and every step was set differently):
    ///
    ///   MODE       Palette, the palette renderer, as close to the original as we get; Palette colours,
    ///              the Remastered lighting through the original's light table (UWHallucination.hlsl); and
    ///              Remastered, the URP look
    ///   EFFECTS    Off, Subtle, Full, Own, in every mode alike. Palette keeps them as the sliders of its
    ///              own effects (UWPaletteEffects); the two others as effect values, Own the viewer's, set
    ///              in the effects window (UWEffectsScreen). Each of the two remembers its own.
    ///
    /// The detail levels of the options panel stay as names of four pairs, for the
    /// original's four buttons and the modern game menu (LevelEnum, CurrentLevel, SetLevel):
    ///
    ///   LOW        Palette
    ///   MEDIUM     Palette colours, with the effects it holds
    ///   HIGH       Remastered, Full
    ///   VERY HIGH  Remastered, Own
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.Graphics), as the choice outlives a scene.
    ///
    /// WHERE IT IS KEPT: UWSettings is a ScriptableObject in Resources, and a build never writes it
    /// back - so the choice lives in its own file under Application.persistentDataPath, read once
    /// per run and applied onto the settings. The values HIGH stands for are the settings as loaded,
    /// captured before anything is applied.
    ///
    /// IN THE EDITOR changes to the settings object at runtime end up in the asset. MEDIUM and VERY
    /// HIGH overwrite the effect values, so they are put back when play mode ends - the file keeps
    /// the choice, the asset keeps the shipped values.
    /// </summary>
    public sealed class UWGraphicsDetail
    {
        public enum LevelEnum
        {
            Low = 0,
            Medium = 1,
            High = 2,
            VeryHigh = 3
        }

        public enum ModeEnum
        {
            Palette = 0,
            PaletteColours = 1,
            Remastered = 2
        }

        /// <summary>In the order and the numbers of UWPaletteEffects.PresetEnum.</summary>
        public enum EffectsEnum
        {
            Off = 0,
            Subtle = 1,
            Full = 2,
            Own = 3
        }

        /// <summary>The effect values - everything the viewer can change in the options window,
        /// plus the tonemapping. Base lighting (ambient floor, wrap lighting, roughness, light
        /// offsets) is not an effect and stays as shipped.</summary>
        [Serializable]
        public class EffectValues
        {
            public bool TorchLights;
            public bool TorchShadows;
            public float ShadowBrightness;
            public int MaxShadowLights;
            public bool LavaLights;
            public float LightBrightness;

            public float NormalStrength;
            public float SpecularStrength;
            public float ParallaxDepth;
            public float SelfShadow;
            public float Cavity;
            public float EmissiveStrength;

            public float BloomIntensity;
            public bool AmbientOcclusion;
            public UWSettings.RemasterTonemappingEnum Tonemapping;
            public bool Demaster;

            public float SpriteGlow;
            public float FireFlicker;
            public float FireJitter;
            public float SpriteFlicker;
            public float FireSparks;
            public float FireSmoke;
            public float Dust;
            public float GroundShadow;

            public static EffectValues ReadFrom(UWSettings settings)
            {
                return new EffectValues
                {
                    TorchLights = settings.RemasterTorchLights,
                    TorchShadows = settings.RemasterTorchShadows,
                    ShadowBrightness = settings.RemasterShadowBrightness,
                    MaxShadowLights = settings.RemasterMaxShadowLights,
                    LavaLights = settings.RemasterLavaLights,
                    LightBrightness = settings.RemasterLightBrightness,
                    NormalStrength = settings.RemasterNormalStrength,
                    SpecularStrength = settings.RemasterSpecularStrength,
                    ParallaxDepth = settings.RemasterParallaxDepth,
                    SelfShadow = settings.RemasterSelfShadow,
                    Cavity = settings.RemasterCavity,
                    EmissiveStrength = settings.RemasterEmissiveStrength,
                    BloomIntensity = settings.RemasterBloomIntensity,
                    AmbientOcclusion = settings.RemasterAmbientOcclusion,
                    Tonemapping = settings.RemasterTonemapping,
                    Demaster = settings.RemasterDemaster,
                    SpriteGlow = settings.RemasterSpriteGlow,
                    FireFlicker = settings.RemasterFireFlicker,
                    FireJitter = settings.RemasterFireJitter,
                    SpriteFlicker = settings.RemasterSpriteFlicker,
                    FireSparks = settings.RemasterFireSparks,
                    FireSmoke = settings.RemasterFireSmoke,
                    Dust = settings.RemasterDust,
                    GroundShadow = settings.RemasterGroundShadow
                };
            }

            public void WriteTo(UWSettings settings)
            {
                settings.RemasterTorchLights = TorchLights;
                settings.RemasterTorchShadows = TorchShadows;
                settings.RemasterShadowBrightness = ShadowBrightness;
                settings.RemasterMaxShadowLights = MaxShadowLights;
                settings.RemasterLavaLights = LavaLights;
                settings.RemasterLightBrightness = LightBrightness;
                settings.RemasterNormalStrength = NormalStrength;
                settings.RemasterSpecularStrength = SpecularStrength;
                settings.RemasterParallaxDepth = ParallaxDepth;
                settings.RemasterSelfShadow = SelfShadow;
                settings.RemasterCavity = Cavity;
                settings.RemasterEmissiveStrength = EmissiveStrength;
                settings.RemasterBloomIntensity = BloomIntensity;
                settings.RemasterAmbientOcclusion = AmbientOcclusion;
                settings.RemasterTonemapping = Tonemapping;
                settings.RemasterDemaster = Demaster;
                settings.RemasterSpriteGlow = SpriteGlow;
                settings.RemasterFireFlicker = FireFlicker;
                settings.RemasterFireJitter = FireJitter;
                settings.RemasterSpriteFlicker = SpriteFlicker;
                settings.RemasterFireSparks = FireSparks;
                settings.RemasterFireSmoke = FireSmoke;
                settings.RemasterDust = Dust;
                settings.RemasterGroundShadow = GroundShadow;

                settings.MarkChanged();
            }

            public EffectValues Copy()
            {
                return (EffectValues)MemberwiseClone();
            }

            /// <summary>The same values with every effect switched off - MEDIUM. Light brightness
            /// stays: without the extra lights it has nothing left to scale.</summary>
            public EffectValues AllOff()
            {
                EffectValues off = Copy();

                off.TorchLights = false;
                off.TorchShadows = false;
                off.LavaLights = false;
                off.NormalStrength = 0f;
                off.SpecularStrength = 0f;
                off.ParallaxDepth = 0f;
                off.SelfShadow = 0f;
                off.Cavity = 0f;
                off.EmissiveStrength = 0f;
                off.BloomIntensity = 0f;
                off.AmbientOcclusion = false;
                off.Tonemapping = UWSettings.RemasterTonemappingEnum.Off;
                off.SpriteGlow = 0f;
                off.FireFlicker = 0f;
                off.FireJitter = 0f;
                off.SpriteFlicker = 0f;
                off.FireSparks = 0f;
                off.FireSmoke = 0f;
                off.Dust = 0f;
                off.GroundShadow = 0f;

                return off;
            }

            /// <summary>SUBTLE: the lights and their shadows as shipped, everything laid over them at half
            /// strength, no occlusion.</summary>
            public EffectValues Subtle()
            {
                EffectValues half = Copy();

                half.NormalStrength *= 0.5f;
                half.SpecularStrength *= 0.5f;
                half.ParallaxDepth *= 0.5f;
                half.SelfShadow *= 0.5f;
                half.Cavity *= 0.5f;
                half.EmissiveStrength *= 0.5f;
                half.BloomIntensity *= 0.5f;
                half.AmbientOcclusion = false;
                half.SpriteGlow *= 0.5f;
                half.FireFlicker *= 0.5f;
                half.FireJitter *= 0.5f;
                half.SpriteFlicker *= 0.5f;
                half.FireSparks *= 0.5f;
                half.FireSmoke *= 0.5f;
                half.Dust *= 0.5f;
                half.GroundShadow *= 0.5f;

                return half;
            }
        }

        /// <summary>What the file holds.</summary>
        [Serializable]
        private class Profile
        {
            public LevelEnum Level = LevelEnum.High;

            /// <summary>The last level that was not LOW - the one a switch back from the palette path returns to.</summary>
            public LevelEnum LastRemasteredLevel = LevelEnum.High;

            public bool HasCustom;

            public EffectValues Custom;

            /// <summary>Set once the two axes are in the file; a file from before them is read from Level
            /// (FromLevel).</summary>
            public bool HasAxes;

            public ModeEnum Mode = ModeEnum.Remastered;

            public EffectsEnum RemasteredEffects = EffectsEnum.Full;

            public EffectsEnum ColoursEffects = EffectsEnum.Full;

            /// <summary>Own in Palette colours; Custom is Remastered's.</summary>
            public bool HasCustomColours;

            public EffectValues CustomColours;
        }

        private const string FileName = "graphics.json";

        private readonly UWSceneObjects _scene;

        public UWGraphicsDetail(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private Profile _profile;

        private EffectValues _shipped;

        private bool _valuesOverridden;

        public ModeEnum Mode
        {
            get
            {
                EnsureApplied();

                return _profile != null ? _profile.Mode : ModeEnum.Remastered;
            }
        }

        /// <summary>The effects of the mode in force.</summary>
        public EffectsEnum Effects
        {
            get
            {
                EnsureApplied();

                if (_profile == null)
                    return EffectsEnum.Full;

                switch (_profile.Mode)
                {
                    case ModeEnum.Palette: return (EffectsEnum)(int)UWPaletteEffects.CurrentPreset(_scene.Settings);
                    case ModeEnum.PaletteColours: return _profile.ColoursEffects;
                    default: return _profile.RemasteredEffects;
                }
            }
        }

        /// <summary>The four buttons' name of the pair in force. Remastered's Off and Subtle have none:
        /// they show as High.</summary>
        public LevelEnum CurrentLevel
        {
            get
            {
                ModeEnum mode = Mode;

                if (mode == ModeEnum.Palette)
                    return LevelEnum.Low;

                if (mode == ModeEnum.PaletteColours)
                    return LevelEnum.Medium;

                return Effects == EffectsEnum.Own ? LevelEnum.VeryHigh : LevelEnum.High;
            }
        }

        /// <summary>The shipped effect values, as Full shows them.</summary>
        public EffectValues ShippedValues
        {
            get
            {
                EnsureApplied();

                return _shipped != null ? _shipped.Copy() : null;
            }
        }

        /// <summary>
        /// Reads the file once per run and applies the stored level onto the settings. Called by the
        /// scene's start - before the palette renderer looks at the render mode.
        /// </summary>
        public void EnsureApplied()
        {
            if (_profile != null || !Application.isPlaying)
                return;

            UWSettings settings = _scene.Tuning;

            if (settings == null)
                return;

            _shipped = EffectValues.ReadFrom(settings);
            _profile = Load();

            if (_profile == null)
            {
                // No file yet: the level follows the settings asset, which is what the old F6 switch wrote.
                _profile = new Profile
                {
                    Level = settings.RenderMode == UWSettings.RenderModeEnum.Palette ? LevelEnum.Low : LevelEnum.High
                };
            }

            if (!_profile.HasAxes)
                FromLevel(_profile);

#if UNITY_EDITOR
            Application.quitting -= RestoreShippedValues;
            Application.quitting += RestoreShippedValues;
#endif

            ApplyValues(settings);
        }

        /// <summary>A file from before the two axes. Very High with its Demaster switch on was Palette
        /// colours in all but name: those values become that mode's own, the switch itself is the mode now.</summary>
        private static void FromLevel(Profile profile)
        {
            profile.HasAxes = true;
            profile.Mode = profile.Level == LevelEnum.Low ? ModeEnum.Palette : ModeEnum.Remastered;
            profile.RemasteredEffects = profile.Level == LevelEnum.Medium ? EffectsEnum.Off
                : profile.Level == LevelEnum.VeryHigh ? EffectsEnum.Own : EffectsEnum.Full;

            if (profile.HasCustom && profile.Custom.Demaster)
            {
                profile.CustomColours = profile.Custom.Copy();
                profile.HasCustomColours = true;
                profile.Custom.Demaster = false;
                profile.ColoursEffects = EffectsEnum.Own;

                if (profile.Level == LevelEnum.VeryHigh)
                {
                    profile.Mode = ModeEnum.PaletteColours;
                    profile.RemasteredEffects = EffectsEnum.Full;
                }
            }
        }

        /// <summary>Switches the mode right away and remembers it.</summary>
        public void SetMode(ModeEnum mode)
        {
            EnsureApplied();

            if (_profile == null)
                return;

            _profile.Mode = mode;
            ApplyNow();
        }

        /// <summary>The effects of the mode in force, right away. Own in the palette mode is what its
        /// sliders hold, nothing to choose.</summary>
        public void SetEffects(EffectsEnum effects)
        {
            EnsureApplied();

            if (_profile == null)
                return;

            switch (_profile.Mode)
            {
                case ModeEnum.Palette:
                    UWPaletteEffects.ApplyPreset(_scene.Settings, (UWPaletteEffects.PresetEnum)(int)effects);
                    return;

                case ModeEnum.PaletteColours:
                    _profile.ColoursEffects = effects;
                    break;

                default:
                    _profile.RemasteredEffects = effects;
                    break;
            }

            ApplyNow();
        }

        /// <summary>Switches to the pair of one of the four buttons and remembers it.</summary>
        public void SetLevel(LevelEnum level)
        {
            EnsureApplied();

            if (_profile == null)
                return;

            switch (level)
            {
                case LevelEnum.Low:
                    _profile.Mode = ModeEnum.Palette;
                    break;

                case LevelEnum.Medium:
                    _profile.Mode = ModeEnum.PaletteColours;
                    break;

                case LevelEnum.High:
                    _profile.Mode = ModeEnum.Remastered;
                    _profile.RemasteredEffects = EffectsEnum.Full;
                    break;

                default:
                    _profile.Mode = ModeEnum.Remastered;
                    _profile.RemasteredEffects = EffectsEnum.Own;
                    break;
            }

            ApplyNow();
        }

        private void ApplyNow()
        {
            UWSettings settings = _scene.Tuning;

            if (settings == null)
                return;

            EnsureOwn();
            ApplyValues(settings);
            SetPaletteRenderer(_profile.Mode == ModeEnum.Palette);
            _profile.Level = CurrentLevel;

            Save();
        }

        /// <summary>The viewer's own values start as the shipped ones, the first time they are asked for.</summary>
        private void EnsureOwn()
        {
            if (_profile.Mode == ModeEnum.Remastered && _profile.RemasteredEffects == EffectsEnum.Own && !_profile.HasCustom)
            {
                _profile.Custom = _shipped.Copy();
                _profile.HasCustom = true;
            }

            if (_profile.Mode == ModeEnum.PaletteColours && _profile.ColoursEffects == EffectsEnum.Own && !_profile.HasCustomColours)
            {
                _profile.CustomColours = _shipped.Copy();
                _profile.HasCustomColours = true;
            }
        }

        /// <summary>
        /// THE ONE PATH A DETAIL LEVEL IS CHOSEN BY: the bar's Graphics
        /// menu (UWSetupMenu) and the classic options' detail screen (UWHudOptions). Sets the level,
        /// lets the caller show its own state anew (the options panel draws its detail screen again; the bar
        /// has nothing to draw), and for VERY HIGH opens the effects window as the caller hands it over -
        /// the setup bar's one window for both (UWOpenScreens.OpenEffectsWindow; the
        /// Graphics window's "Remastered effects...", the classic options' Very High); null opens none
        /// (the Graphics window's Low, Medium and High). The modern game menu's Detail page has no effects
        /// window and sets the level alone (SetLevel).
        /// </summary>
        public void Choose(LevelEnum level, Action showLevel, Action openEffects)
        {
            SetLevel(level);

            if (showLevel != null)
                showLevel();

            if (level == LevelEnum.VeryHigh && openEffects != null)
                openEffects();
        }

        /// <summary>The viewer's own values of the mode in force (Remastered's while the palette mode is
        /// in force), for the options window. Changing them does nothing until ApplyCustom.</summary>
        public EffectValues CustomValues
        {
            get
            {
                EnsureApplied();

                if (_profile == null)
                    return null;

                if (_profile.Mode == ModeEnum.PaletteColours)
                {
                    if (!_profile.HasCustomColours)
                    {
                        _profile.CustomColours = _shipped.Copy();
                        _profile.HasCustomColours = true;
                    }

                    return _profile.CustomColours;
                }

                if (!_profile.HasCustom)
                {
                    _profile.Custom = _shipped.Copy();
                    _profile.HasCustom = true;
                }

                return _profile.Custom;
            }
        }

        /// <summary>Takes the viewer's values over into the settings - they take effect at once
        /// (UWRemasterRenderPath and its lights read them every frame, the material values when the
        /// settings' revision moved).</summary>
        public void ApplyCustom()
        {
            UWSettings settings = _scene.Tuning;

            if (_profile == null || settings == null || Effects != EffectsEnum.Own || _profile.Mode == ModeEnum.Palette)
                return;

            ApplyValues(settings);
        }

        public void Save()
        {
            if (_profile == null || _scene.Program.Script.IgnoresGraphicsFile)
                return;

            try
            {
                File.WriteAllText(GetPath(), JsonUtility.ToJson(_profile, true));
            }
            catch (Exception error)
            {
                Debug.LogWarning("Graphics detail not saved: " + error.Message);
            }
        }

        /// <summary>The values of the mode and effects in force. The palette mode keeps the shipped ones
        /// too, so that a switch back into the URP path is not dark.</summary>
        private void ApplyValues(UWSettings settings)
        {
            ModeEnum mode = _profile.Mode;
            EffectsEnum effects = mode == ModeEnum.PaletteColours ? _profile.ColoursEffects : _profile.RemasteredEffects;
            EffectValues own = mode == ModeEnum.PaletteColours
                ? (_profile.HasCustomColours ? _profile.CustomColours : _shipped)
                : (_profile.HasCustom ? _profile.Custom : _shipped);
            EffectValues values = mode == ModeEnum.Palette || effects == EffectsEnum.Full ? _shipped.Copy()
                : effects == EffectsEnum.Off ? _shipped.AllOff()
                : effects == EffectsEnum.Subtle ? _shipped.Subtle()
                : own.Copy();

            // The mode decides this, whatever a set of values holds.
            values.Demaster = mode == ModeEnum.PaletteColours;
            values.WriteTo(settings);
            _valuesOverridden = true;

            settings.RenderMode = mode == ModeEnum.Palette
                ? UWSettings.RenderModeEnum.Palette : UWSettings.RenderModeEnum.Remastered;
        }

        /// <summary>Switches the palette renderer on or off while the game runs, through the one
        /// owner of the render mode (UWRenderPathHost). At the start the
        /// host follows the render mode by itself.</summary>
        private void SetPaletteRenderer(bool on)
        {
            SwitchPath(on ? UWSettings.RenderModeEnum.Palette : UWSettings.RenderModeEnum.Remastered);
        }

        /// <summary>The mode the values ask for. Anything that is not the palette path is the URP
        /// path: an old settings asset may still hold the value of the removed "Modern" mode, and it
        /// should land there rather than nowhere.</summary>
        public UWSettings.RenderModeEnum WantedPath
        {
            get
            {
                UWSettings settings = _scene.Tuning;

                return settings == null || settings.RenderMode == UWSettings.RenderModeEnum.Palette
                    ? UWSettings.RenderModeEnum.Palette : UWSettings.RenderModeEnum.Remastered;
            }
        }

        /// <summary>Which path draws now. Without a host (no level object yet) the one asked for.</summary>
        public UWSettings.RenderModeEnum DrawnPath => _scene.RenderPaths != null ? _scene.RenderPaths.Mode : WantedPath;

        /// <summary>The path in force changed: the new mode. Raised after the old path went and the
        /// new one was switched on.</summary>
        public event Action<UWSettings.RenderModeEnum> PathChanged;

        /// <summary>Told by the host.</summary>
        internal void TellPathChanged(UWSettings.RenderModeEnum mode)
        {
            PathChanged?.Invoke(mode);
        }

        /// <summary>
        /// Switches to a path right away (after the setting was written).
        /// Without a level object nothing happens: the next scene's host starts in the setting's mode.
        /// </summary>
        private void SwitchPath(UWSettings.RenderModeEnum mode)
        {
            UWRenderPathHost host = _scene.RenderPaths;

            if (host == null)
            {
                GameObject level = _scene.LevelObject;

                if (level == null)
                    return;

                host = _scene.Add<UWRenderPathHost>(level);
            }

            host.SwitchPath(mode);
        }

        private Profile Load()
        {
            try
            {
                string path = GetPath();

                if (_scene.Program.Script.IgnoresGraphicsFile || !File.Exists(path))
                    return null;

                Profile profile = JsonUtility.FromJson<Profile>(File.ReadAllText(path));

                if (profile != null && profile.HasCustom && profile.Custom == null)
                    profile.HasCustom = false;

                if (profile != null && profile.HasCustomColours && profile.CustomColours == null)
                    profile.HasCustomColours = false;

                return profile;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Graphics detail not read: " + error.Message);

                return null;
            }
        }

        private string GetPath()
        {
            return _scene.UserFolder.Combine(FileName);
        }

#if UNITY_EDITOR
        /// <summary>Puts the shipped values back into the settings asset when play mode ends, and
        /// forgets the profile so the next play reads the file again.</summary>
        private void RestoreShippedValues()
        {
            Application.quitting -= RestoreShippedValues;

            UWSettings settings = _scene.Tuning;

            if (settings != null && _shipped != null && _valuesOverridden)
                _shipped.WriteTo(settings);

            _profile = null;
            _shipped = null;
            _valuesOverridden = false;
        }
#endif
    }
}
