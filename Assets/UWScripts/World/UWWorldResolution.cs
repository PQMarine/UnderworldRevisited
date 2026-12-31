using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE WORLD AT THE ORIGINAL'S RESOLUTION: the 3D view is drawn
    /// with one pixel row per row of the original's 320x200 screen and scaled up with hard pixel
    /// edges, while the interface stays at the full resolution. A world pixel is as tall as a pixel
    /// of the classic frame on this screen (UWUiFit.Scale screen pixels), so:
    ///
    ///   classic scheme  the camera fills the hole of the frame (UWViewportCamera.Apply), 121 rows
    ///                   tall - exactly the original's grid, the world's pixels line up with the frame's;
    ///   modern scheme   the whole screen, 200 rows, the width following the screen's aspect ratio
    ///                   (as the Doom ports do it).
    ///
    /// A MULTIPLE OF IT: 1x to 4x the original's rows,
    /// 200 to 800 full screen, chosen with a slider. 4x is locked while it would give a world pixel
    /// less than two screen pixels (a window under 1600 rows): below that the pixels no longer read
    /// as blocks, only as uneven ones, a column of one screen pixel beside one of two. The chosen
    /// value is kept; the locked step gives 3x until the window is tall enough.
    ///
    /// The pixels are square at the row height. With the classic screen at 4:3 the original's
    /// columns are 5/6 as wide as that (UWClassicScreen.HorizontalPixelFactor), so the classic hole has 147
    /// columns instead of 176 - URP's render scale is one factor for both axes.
    ///
    /// HOW: URP's own render scale with the nearest-neighbour upscaling filter. Every camera that
    /// draws to the screen is scaled, the screen-space overlays of the interface are not, and the
    /// camera keeps its pixel rect, so picking (ScreenPointToRay) and every shader that reads
    /// _ScaledScreenParams work unchanged. URP clamps the render scale at 0.1: from a window about
    /// 2000 pixels tall on, the world gets slightly more rows than the original's.
    ///
    /// POST-PROCESSING IS SWITCHED ON with it: URP applies the nearest-neighbour filter only in its
    /// post-processing passes; without them the last copy samples the small picture bilinearly and
    /// it looks blurred. With no
    /// effect of a volume active the post-processing leaves the colours as they are. When the switch
    /// goes off the camera gets back what the render mode wants. The switch itself is
    /// UWRenderPathHost's, the one writer of the camera's flags:
    /// this class says it needs it (ForcesPostProcessing).
    ///
    /// THE PIPELINE ASSET ITSELF IS SET TO NEAREST-NEIGHBOUR (UWRenderPipeline.asset, Upscaling
    /// Filter): a build strips the shader variant of the point upscaling (_POINT_SAMPLING in
    /// FinalPost.shader) unless an asset in it asks for that filter, and the pass falls back to the
    /// bilinear one, which blurs. At the
    /// full resolution the filter does nothing, URP does not scale below a 5 percent difference.
    ///
    /// The pipeline asset is changed in place; its values from before are put back when this object
    /// goes, so a play session in the editor leaves the asset as it was.
    /// </summary>
    public class UWWorldResolution : UWSceneBehaviour
    {
        /// <summary>The highest multiple of the original's resolution.</summary>
        public const int MaxFactor = 4;

        /// <summary>The fewest screen pixels a world pixel may have at 4x.</summary>
        private const float MinScreenPixelsAtMax = 2f;

        private UniversalRenderPipelineAsset _asset;

        private float _originalRenderScale;

        private UpscalingFilterSelection _originalFilter;

        /// <summary>The switch, kept in the user's settings (UWUserSettings).</summary>
        public static bool IsOn(UWUserSettings settings) => settings.OriginalWorldResolution;

        /// <summary>The player switches it, saved at once.</summary>
        public static void Switch(UWUserSettings settings, bool on)
        {
            settings.OriginalWorldResolution = on;
            settings.Save();
        }

        /// <summary>The chosen multiple, 1 to MaxFactor, kept in the user's settings.</summary>
        public static int Factor(UWUserSettings settings) => Mathf.Clamp(settings.OriginalWorldResolutionFactor, 1, MaxFactor);

        /// <summary>The player chooses the factor, saved at once.</summary>
        public static void ChooseFactor(UWUserSettings settings, int factor)
        {
            settings.OriginalWorldResolutionFactor = Mathf.Clamp(factor, 1, MaxFactor);
            settings.Save();
        }

        /// <summary>Whether MaxFactor gives every world pixel at least two screen pixels on this
        /// window.</summary>
        public static bool IsMaxFactorAllowed => UWUiFit.Scale / MaxFactor >= MinScreenPixelsAtMax;

        /// <summary>The multiple in use: the chosen one, the locked step one lower.</summary>
        public static int EffectiveFactor(UWUserSettings settings) => Mathf.Min(Factor(settings), IsMaxFactorAllowed ? MaxFactor : MaxFactor - 1);

        private void Awake()
        {
            _asset = UniversalRenderPipeline.asset;

            if (_asset == null)
                return;

            _originalRenderScale = _asset.renderScale;
            _originalFilter = _asset.upscalingFilter;
        }

        /// <summary>Whether the cameras need their post-processing for the nearest-neighbour
        /// upscaling now: the switch is on and the pipeline asset is there (UWRenderPathHost sets
        /// it on the player camera and the remote view).</summary>
        public bool ForcesPostProcessing => _asset != null && IsOn(Settings);

        private void LateUpdate()
        {
            if (_asset == null)
                return;

            if (!IsOn(Settings))
            {
                Set(_originalRenderScale, _originalFilter);

                return;
            }

            Set(TargetScale(Settings), UpscalingFilterSelection.Point);
        }

        /// <summary>The render scale that gives the camera EffectiveFactor rows per original pixel row:
        /// its pixel height in rows of UWUiFit.Scale / EffectiveFactor, rounded, with a quarter row more so that URP's cut to
        /// whole pixels does not lose the last one.</summary>
        private static float TargetScale(UWUserSettings settings)
        {
            float rowHeight = UWUiFit.Scale / EffectiveFactor(settings);

            if (rowHeight <= 1f)
                return 1f;

            Camera camera = Camera.main;
            float pixelHeight = camera != null ? camera.pixelHeight : Screen.height;

            if (pixelHeight <= 0f)
                return 1f;

            float rows = Mathf.Max(1f, Mathf.Round(pixelHeight / rowHeight));

            return Mathf.Min(1f, (rows + 0.25f) / pixelHeight);
        }

        private void Set(float scale, UpscalingFilterSelection filter)
        {
            if (!Mathf.Approximately(_asset.renderScale, scale))
                _asset.renderScale = scale;

            if (_asset.upscalingFilter != filter)
                _asset.upscalingFilter = filter;
        }

        private void OnDestroy()
        {
            if (_asset != null)
                Set(_originalRenderScale, _originalFilter);
        }
    }
}
