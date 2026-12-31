using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE 3D VIEW'S GAMMA (GitHub issue 9: a slider in the Graphics window
    /// that works in both render modes; the curve and its limits are UWViewGammaCurve's). Above Low the
    /// Remastered mode lights the level with the player's light falling off with distance, which
    /// leaves more of it dark than the palette mode's light table does - the slider is a way to
    /// see the small objects in it.
    ///
    /// ONE WAY FOR BOTH MODES: a global Volume of its own that holds only URP's lift, gamma and gain,
    /// switched on while the value is not 1. Everything the world's cameras draw goes through it - the
    /// palette renderer's colours, its effects and ghosts, the Remastered lighting - and nothing the
    /// interface draws: that lies on screen-space canvases above the camera, as for the colour help's
    /// Night Vision grey. While it is on the cameras need their post-processing (ForcesPostProcessing,
    /// written by UWRenderPathHost, the one writer of the camera's flags), as for the world at the
    /// original's resolution. At 1 the Volume is off and the palette mode's picture is unchanged, pixel for pixel.
    ///
    /// URP's gamma is a power on the linear value, 1 / (1 + w) for a neutral colour and the offset w
    /// (ColorUtils.PrepareLiftGammaGain), so w = g - 1 gives the power 1 / g of the curve.
    ///
    /// The object is the render host's (UWRenderPathHost), one per scene with its Volume; the static part only reads and writes the setting.
    /// </summary>
    public sealed class UWViewGamma
    {
        /// <summary>Above Remastered's Volume (UWRemasterRenderPath, 1000); the two hold different
        /// effects, so the order only matters for the blend of equal ones, of which there are none.</summary>
        private const float VolumePriority = 1001f;

        private Volume _volume;

        private LiftGammaGain _liftGammaGain;

        /// <summary>The value in force, within the curve's limits.</summary>
        public static float Value(UWUserSettings settings)
        {
            return UWViewGammaCurve.Clamp(settings.ViewGamma);
        }

        /// <summary>The player chooses a gamma, saved at once.</summary>
        public static void Choose(UWUserSettings settings, float gamma)
        {
            settings.ViewGamma = UWViewGammaCurve.Clamp(gamma);
            settings.Save();
        }

        public static bool IsNeutral(UWUserSettings settings) => UWViewGammaCurve.IsNeutral(Value(settings));

        /// <summary>Whether the cameras need their post-processing for the gamma now.</summary>
        public bool ForcesPostProcessing(UWUserSettings settings) => !IsNeutral(settings) && _liftGammaGain != null;

        /// <summary>Each frame from UWRenderPathHost: the Volume under the host (it goes with the
        /// scene), on with the value in force or off at 1.</summary>
        public void Tick(Transform host, UWUserSettings settings)
        {
            if (_volume == null && host != null)
                Create(host);

            if (_volume == null)
                return;

            bool on = !IsNeutral(settings);

            if (_volume.gameObject.activeSelf != on)
                _volume.gameObject.SetActive(on);

            if (on)
                _liftGammaGain.gamma.value = new Vector4(1f, 1f, 1f, Value(settings) - 1f);
        }

        private void Create(Transform host)
        {
            GameObject holder = new GameObject("UW View Gamma");

            holder.transform.SetParent(host, false);

            _volume = holder.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = VolumePriority;
            _volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.profile.name = "UW View Gamma";

            // With true every parameter is marked overridden; lift and gain keep their neutral values.
            _liftGammaGain = _volume.profile.Add<LiftGammaGain>(true);
        }

        /// <summary>The scene goes: the holder goes with the host, the profile is destroyed here.</summary>
        public void Dispose()
        {
            if (_volume != null && _volume.profile != null)
                Object.Destroy(_volume.profile);

            _volume = null;
            _liftGammaGain = null;
        }
    }
}
