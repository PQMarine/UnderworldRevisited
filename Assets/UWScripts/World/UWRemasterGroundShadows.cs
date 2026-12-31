using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Soft ground shadows under creatures and items, only in the Remastered render mode.
    ///
    /// WHY: the sprites stand there without ground contact and seem to float slightly. Real
    /// shadows of billboards look odd because the image turns with the view - a
    /// soft blob underneath, on the other hand, anchors them immediately.
    ///
    /// WHICH OBJECTS: everything standing in the world as a sprite (shader UW/Billboard), except the
    /// light sources (UWLightSourceTable) - a campfire casting a dark blob would be
    /// wrong - and what flies (UWProjectileFlight). Wall decorations (UW/Decal), doors and 3D models get none.
    ///
    /// HOW BIG: as wide as the collider in plan view. For items that is the
    /// image width, for creatures the radius from COMOBJ.DAT (UWObjectSpawner.
    /// ApplyCritterFootprint) - the image width of a goblin would be more than a tile.
    ///
    /// Both are the one ground-shadow rule, UWGroundShadowRule,
    /// asked through UWGroundShadowCasters, shared with the palette path's ground shadows.
    ///
    /// The world changes during play: creatures appear, items are
    /// dropped. So there is a regular check for who does not have a blob yet. The blob is attached
    /// as a child of the object, so it moves along and disappears with it.
    ///
    /// TOGETHER WITH THE AO: the sprites write depth, so the screen-space AO already darkens the ground
    /// around their feet a little. The blob complements that and is
    /// therefore set up to be subtle.
    ///
    /// A child of the Remastered path (IUWRemasterFeature): ticked
    /// while it is in force, cleared when it goes.
    /// </summary>
    public sealed class UWRemasterGroundShadows : IUWRemasterFeature
    {
        private const string ShadowShaderName = "UW/GroundShadow";

        private const string ShadowName = "Remastered Ground Shadow";

        /// <summary>How often to look for new objects, in seconds.</summary>
        private const float ScanInterval = 1f;

        /// <summary>Above the ground, so the blob does not disappear into it.</summary>
        private const float Lift = 0.3f;

        private readonly UWRenderPathHost _host;

        private UWLevelPicture _level;

        /// <summary>The shader is missing: no ground shadows for this scene.</summary>
        private bool _missingShader;

        private readonly List<UWGroundShadowMarker> _shadows = new List<UWGroundShadowMarker>();

        private Material _material;

        private Mesh _quad;

        private float _nextScan;

        private float _appliedSize = -1f;

        public UWRemasterGroundShadows(UWRenderPathHost host)
        {
            _host = host;
        }

        public void Tick(UWSettings settings)
        {
            _level = _host.Scene.LevelPicture;

            UWSettings activeSettings = settings;

            if (_missingShader || _level == null || activeSettings == null)
                return;

            bool wanted = activeSettings.RemasterGroundShadow > 0f;

            if (!wanted)
            {
                if (_shadows.Count > 0)
                    DestroyShadows();

                return;
            }

            if (!EnsureResources())
                return;

            _material.SetFloat(UWShaderIds.Strength, activeSettings.RemasterGroundShadow);

            if (!Mathf.Approximately(_appliedSize, activeSettings.RemasterGroundShadowSize))
            {
                _appliedSize = activeSettings.RemasterGroundShadowSize;
                ResizeAll();
            }

            if (Time.unscaledTime < _nextScan)
                return;

            _nextScan = Time.unscaledTime + ScanInterval;

            Scan();
        }

        private void Scan()
        {
            // Destroyed objects took their blob with them.
            _shadows.RemoveAll(marker => marker == null);

            UWEntityInfo[] entities = _level.GetWorldEntities();

            for (int at = 0; at < entities.Length; at++)
            {
                UWEntityInfo entity = entities[at];

                UWGroundShadowMarker marker = TryAddShadow(_host.Scene.Session, entities[at], _material, _quad);

                if (marker != null)
                    _shadows.Add(marker);
            }
        }

        /// <summary>
        /// Places a ground shadow under a world object, if it qualifies for one and does not have
        /// one yet.
        /// </summary>
        private UWGroundShadowMarker TryAddShadow(UWGameSession session, UWEntityInfo entity, Material material, Mesh quad)
        {
            if (entity == null || entity.ObjectData == null)
                return null;

            if (entity.GetComponentInChildren<UWGroundShadowMarker>(true) != null)
                return null;

            // Not the light sources, nothing in flight - spell missiles, thrown things, arrows (the blob would
            // fly along under them; UWGroundShadowRule), only sprites.
            float width;

            if (!UWGroundShadowCasters.TryGetWidth(session, entity, false, out width))
                return null;

            return AddShadow(entity.transform, width, material, quad);
        }

        private UWGroundShadowMarker AddShadow(Transform parent, float width, Material material, Mesh quad)
        {
            GameObject shadowObject = new GameObject(ShadowName);

            shadowObject.layer = parent.gameObject.layer;
            shadowObject.transform.SetParent(parent, false);
            shadowObject.transform.localRotation = Quaternion.identity;

            shadowObject.AddComponent<MeshFilter>().sharedMesh = quad;

            MeshRenderer renderer = shadowObject.AddComponent<MeshRenderer>();

            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            UWGroundShadowMarker marker = shadowObject.AddComponent<UWGroundShadowMarker>();

            marker.Width = width;

            Place(marker);

            return marker;
        }

        /// <summary>Sets size and height - divided by the object's world scale, so that
        /// the blob is correct in world units.</summary>
        private void Place(UWGroundShadowMarker marker)
        {
            Transform transform = marker.transform;
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            float size = _host.Scene.Tuning != null ? _host.Scene.Tuning.RemasterGroundShadowSize : 1f;
            float diameter = UWGroundShadowRule.RemasterDiameter(marker.Width, size);

            transform.localScale = new Vector3(
                diameter / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                1f,
                diameter / Mathf.Max(0.0001f, Mathf.Abs(parentScale.z)));

            transform.localPosition = new Vector3(0f, Lift / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 0f);
        }

        private void ResizeAll()
        {
            _shadows.RemoveAll(marker => marker == null);

            foreach (UWGroundShadowMarker marker in _shadows)
                Place(marker);
        }

        private void DestroyShadows()
        {
            foreach (UWGroundShadowMarker marker in _shadows)
            {
                if (marker != null)
                    Object.Destroy(marker.gameObject);
            }

            _shadows.Clear();
            _nextScan = 0f;
        }

        private bool EnsureResources()
        {
            if (_material == null)
            {
                Shader shader = Shader.Find(ShadowShaderName);

                if (shader == null)
                {
                    Debug.LogError("Shader " + ShadowShaderName + " not found - no ground shadows.");
                    _missingShader = true;
                    return false;
                }

                _material = CreateMaterial(shader);
            }

            if (_quad == null)
                _quad = CreateQuad();

            return true;
        }

        /// <summary>Remastered goes: every blob goes.</summary>
        public void Clear()
        {
            if (_shadows.Count > 0)
                DestroyShadows();
        }

        /// <summary>The scene goes: the blobs go with their objects.</summary>
        public void Dispose()
        {
        }

        public static Material CreateMaterial(Shader shader)
        {
            return new Material(shader) { name = ShadowName };
        }

        /// <summary>A flat quad with an edge length of one unit in the ground plane.</summary>
        public static Mesh CreateQuad()
        {
            Mesh quad = new Mesh { name = ShadowName };

            quad.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f)
            };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals();
            quad.RecalculateBounds();

            return quad;
        }
    }
}
