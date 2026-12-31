using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Feeds the palette path's sprites the tiles the original would draw from the current eye
    /// (UWSweepMask): a 64 by 64 mask as the global texture _UWSweepMask, read by UWPainterOrder.hlsl
    /// (UWPainterSweepHides) in UWBillboardPalette. Off - the texture marked not ready and taken away
    /// (Clear) - outside the palette path, where the true depth needs no help. A child of the palette
    /// path (UWPaletteRenderPath), ticked only while it is in force.
    ///
    /// BUILT ONLY WHEN SOMETHING IT READS CHANGED: the eye's tile position, its heading and the
    /// level, and the tiles themselves - the sweep reads nothing but their types, and those change
    /// only through a geometry rebuild (UWLevelPicture.GeometryRevision). A standing eye costs
    /// nothing.
    /// </summary>
    public sealed class UWSweepMaskDriver
    {
        private readonly UWRenderPathHost _host;

        public UWSweepMaskDriver(UWRenderPathHost host)
        {
            _host = host;
        }

        private readonly UWSweepMask _mask = new UWSweepMask();

        private Texture2D _texture;

        private bool _applied;

        private UWLevel _builtLevel;

        private int _builtX;

        private int _builtY;

        private int _builtHeading;

        private int _builtRevision;

        /// <summary>Every frame while the palette path is in force (UWPaletteRenderPath.LateTick).</summary>
        public void Tick()
        {
            UWLevelPicture level = _host.Scene.LevelPicture;
            Camera camera = _host.Scene.ViewCamera;

            if (_host.Scene.Level == null || camera == null)
            {
                UWShaderGlobals.SetFloat(UWShaderIds.SweepMaskReady, 0f);
                _applied = false;

                return;
            }

            Vector3 eye = camera.transform.position;
            int x = UWViewpoint.WorldToOriginalX(eye.x);
            int y = UWViewpoint.WorldToOriginalY(eye.z);
            int heading = UWViewpoint.DegreesToAngle(Mathf.Repeat(camera.transform.eulerAngles.y, 360f)) & 0xFFFF;

            // Only after the eye moved or the tiles changed, as the class comment says (a build is
            // three sweeps, 4225 arc tangents and a texture upload; the geometry revision says when a
            // trap changed the tiles around a standing eye).
            int revision = level.GeometryRevision;

            if (_applied && _host.Scene.Level == _builtLevel && x == _builtX && y == _builtY
                && heading == _builtHeading && revision == _builtRevision)
                return;

            _mask.Build(_host.Scene.Level, x, y, heading);
            _builtLevel = _host.Scene.Level;
            _builtX = x;
            _builtY = y;
            _builtHeading = heading;
            _builtRevision = revision;
            _applied = true;

            if (_texture == null)
            {
                _texture = new Texture2D(UWSweepMask.Size, UWSweepMask.Size, TextureFormat.R8, false, true);
                _texture.name = "UW Sweep Mask";
                _texture.filterMode = FilterMode.Point;
                _texture.wrapMode = TextureWrapMode.Clamp;
            }

            _texture.SetPixelData(_mask.Mask, 0);
            _texture.Apply(false, false);

            UWShaderGlobals.SetTexture(UWShaderIds.SweepMask, _texture);
            UWShaderGlobals.SetFloat(UWShaderIds.SweepMaskReady, 1f);
        }

        /// <summary>The palette path goes: not ready, and the mask taken away; built again from the
        /// first frame it is back.</summary>
        public void Clear()
        {
            UWShaderGlobals.SetFloat(UWShaderIds.SweepMaskReady, 0f);
            UWShaderGlobals.ClearTexture(UWShaderIds.SweepMask);
            _applied = false;
        }

        /// <summary>The palette path goes with its scene.</summary>
        public void Dispose()
        {
            if (_texture != null)
            {
                UWShaderGlobals.Invalidate(_texture);
                Object.Destroy(_texture);
            }

            _texture = null;
            _applied = false;
        }
    }
}
