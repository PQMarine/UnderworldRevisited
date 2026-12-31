using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Real light sources for the "Remastered" render mode: torches, candles, campfires,
    /// glowing mushrooms, orbs and the lava itself light up their surroundings here.
    ///
    /// WHY THIS IS A DEVIATION, and a deliberate one: in the nine levels of uw1 there is
    /// NOT A SINGLE light source that lights anything up - all light comes from the player's
    /// torch, and that sits at his eye (see UWObjectSpawner.AddLightIfSource, which
    /// does the same for dropped burning items, and the note in the palette path:
    /// "no effect at all of wall torches on the walls"). But that is exactly where any
    /// modern lighting fails: without light from the side no relief casts a shadow, and a
    /// specular highlight is physically almost invisible with a lamp right at the eye. That is why ONLY this mode gets
    /// additional lights; with the effects off or in the palette path nothing changes.
    ///
    /// WHICH OBJECTS is not stated in the object data - their brightness field is zero for all
    /// placed objects. The list, with each object's range, brightness, flicker, shadows, glow and
    /// fire, is UWLightSourceTable's, shared with the palette
    /// light sources.
    ///
    /// THE LIGHT COLOUR IS NOT GUESSED but taken from the object's own image:
    /// the mean of its brightest pixels. A campfire thus glows orange, a
    /// glowing mushroom greenish, an orb bluish - without a colour table anywhere.
    ///
    /// A child of the Remastered path (IUWRemasterFeature): ticked
    /// while it is in force, cleared when it goes.
    /// </summary>
    public sealed class UWRemasterLights : IUWRemasterFeature
    {
        /// <summary>Renderers whose sprite is currently glowing - reset to zero on cleanup.
        /// </summary>
        private readonly List<Renderer> _glowingRenderers = new List<Renderer>();

        private MaterialPropertyBlock _block;

        /// <summary>Lava lights its surroundings. One light per this many tiles - one per
        /// lava tile would be hundreds on a lava level. Its reach, brightness, flicker and colour are
        /// UWLightSourceTable.Lava*.</summary>
        private const int LavaLightSpacing = 3;

        private const int MaxLavaLights = 48;

        /// <summary>From this share of lava colours on, a floor texture counts as lava.</summary>
        private const float LavaFloorShare = 0.5f;

        private readonly UWRenderPathHost _host;

        private UWLevelPicture _level;

        private readonly List<GameObject> _lights = new List<GameObject>();

        /// <summary>Lights that are allowed to cast shadows - which ones currently do is decided by
        /// UpdateShadowLights based on distance.</summary>
        private readonly List<Light> _shadowLights = new List<Light>();

        /// <summary>How often the shadow casters are redistributed, in seconds.</summary>
        private const float ShadowLightInterval = 0.25f;

        private float _nextShadowUpdate;

        private int _builtLevel = -1;

        /// <summary>State of the particle settings at build time - if they change, it is
        /// rebuilt.</summary>
        private int _builtParticleState;

        /// <summary>The light colour preset the lights were built with (UWLightColour.Toned).</summary>
        private int _builtTone;

        private bool _built;

        public UWRemasterLights(UWRenderPathHost host)
        {
            _host = host;
        }

        public void Tick(UWSettings settings)
        {
            _level = _host.Scene.LevelPicture;

            UWSettings activeSettings = settings;

            if (_level == null || activeSettings == null)
                return;

            bool wanted = activeSettings.RemasterTorchLights;

            if (!wanted)
            {
                if (_built)
                    ClearLights();

                return;
            }

            if (!_built || _builtLevel != _host.Scene.LevelIndex
                || _builtParticleState != GetParticleState(activeSettings) || _builtTone != _host.Scene.Settings.LightTone)
            {
                ClearLights();
                Build(activeSettings);
                _nextShadowUpdate = 0f;
            }

            UpdateShadowLights(activeSettings);
        }

        /// <summary>
        /// Only the nearest shadow casters cast shadows (RemasterMaxShadowLights). Every torch with recipe shadows
        /// would cast soft point light shadows - six shadow maps per light; URP would have to lower the
        /// resolution and Remastered would run choppy. A light whose reach ends further than
        /// ShadowViewTiles from the eye does not count: nothing it lights can be seen. The test is not whether the
        /// EYE stands in the light's reach: a campfire's shadows would go out as soon as
        /// the viewer stepped out of it, with the lit wall in full view.
        /// </summary>
        private const float ShadowViewTiles = 8f;

        private void UpdateShadowLights(UWSettings settings)
        {
            if (_shadowLights.Count == 0 || Time.unscaledTime < _nextShadowUpdate)
                return;

            _nextShadowUpdate = Time.unscaledTime + ShadowLightInterval;

            Camera camera = Camera.main;
            int max = settings.RemasterTorchShadows ? Mathf.Max(0, settings.RemasterMaxShadowLights) : 0;

            _shadowLights.RemoveAll(light => light == null);

            if (camera == null || max == 0)
            {
                foreach (Light light in _shadowLights)
                    light.shadows = LightShadows.None;

                return;
            }

            Vector3 eye = camera.transform.position;

            _shadowLights.Sort((a, b) =>
                (a.transform.position - eye).sqrMagnitude.CompareTo((b.transform.position - eye).sqrMagnitude));

            int given = 0;

            foreach (Light light in _shadowLights)
            {
                float reach = light.range + (ShadowViewTiles * UWWorldScale.TileSize);
                bool inRange = light.isActiveAndEnabled
                    && (light.transform.position - eye).sqrMagnitude <= reach * reach;

                bool shadow = inRange && given < max;

                if (shadow)
                    given++;

                LightShadows wanted = shadow ? LightShadows.Soft : LightShadows.None;

                if (light.shadows != wanted)
                    light.shadows = wanted;
            }
        }

        private void Build(UWSettings settings)
        {
            if (_host.Scene.Level == null)
                return;

            int objects = AddObjectLights(settings);
            int lava = settings.RemasterLavaLights ? AddLavaLights(settings) : 0;

            // Dust in front of the player's eye, visible only in the light.
            Camera camera = Camera.main;

            if (camera != null)
            {
                GameObject dust = UWRemasterParticles.AddDust(camera.transform, settings.RemasterDust);

                if (dust != null)
                    _lights.Add(dust);
            }

            _builtLevel = _host.Scene.LevelIndex;
            _builtParticleState = GetParticleState(settings);
            _builtTone = _host.Scene.Settings.LightTone;
            _built = true;

            RefreshPlayerLight();

            if (objects > 0 || lava > 0)
                Debug.Log(string.Format("Remastered: {0} object lights and {1} lava lights on level {2}.",
                    objects, lava, _builtLevel + 1));
        }

        private int AddObjectLights(UWSettings settings)
        {
            UWEntityInfo[] entities = _level.GetWorldEntities();

            if (entities == null)
                return 0;

            int count = 0;

            for (int at = 0; at < entities.Length; at++)
            {
                UWEntityInfo entity = entities[at];

                if (entity == null || entity.ObjectData == null)
                    continue;

                UWLightSourceTable.Row recipe;

                if (!_host.Scene.Session.LightSourceTable.TryGet(entity.ObjectData.ID, out recipe))
                    continue;

                // The LIGHT of open fire flickers strongly and jitters, the GLOW of the sprite
                // only weakly - a pulsing flame image looks odd, the dancing light
                // does not.
                float flicker = recipe.OpenFire
                    ? recipe.Flicker * settings.RemasterFireFlicker
                    : recipe.Flicker;

                float jitter = recipe.OpenFire ? settings.RemasterFireJitter : 0f;
                float glow = recipe.Glow * settings.RemasterSpriteGlow;

                Renderer[] renderers = entity.GetComponentsInChildren<Renderer>(true);

                _glowingRenderers.AddRange(renderers);
                UWLightFlicker.SetGlowThreshold(renderers, recipe.GlowThreshold, ref _block);

                // Steady light sources glow evenly - setting it once is enough. Flickering ones
                // are set by UWLightFlicker every frame in step with their light.
                if (flicker <= 0f)
                    UWLightFlicker.SetGlow(renderers, glow, ref _block);

                Color colour = GetLightColour(entity.ObjectData.ID);

                GameObject light = CreateLight(entity.transform, Vector3.up * 8f, recipe.Tiles,
                    recipe.Brightness * settings.RemasterLightBrightness,
                    colour, flicker,
                    recipe.Shadows, jitter, renderers, glow);

                // Sparks and smoke hang on the light and disappear with it.
                if (recipe.Fire > 0f)
                    UWRemasterParticles.AddFire(light.transform, colour, recipe.Fire,
                        settings.RemasterFireSparks, settings.RemasterFireSmoke);

                count++;
            }

            return count;
        }

        /// <summary>
        /// A light above every so-many-th lava tile. The lava has glowed by itself since stage 3,
        /// but a glowing pixel lights up nothing around it in a forward renderer
        /// - that takes real lamps.
        /// </summary>
        private int AddLavaLights(UWSettings settings)
        {
            UWLevel level = _host.Scene.Level;
            List<UWTexture> floors = _host.Scene.Data.GameData.Textures
                .GetTexturesByType(UWTexture.TextureTypes.FLOOR);

            Dictionary<int, bool> isLava = new Dictionary<int, bool>();
            int count = 0;
            int size = UWWorldScale.TilesPerAxis;
            UWTerrainUw2 terrainUw2 = _host.Scene.Session.Game.Game == UWGame.Uw2 && _host.Scene.Data.GameData.Terrain != null
                ? _host.Scene.Data.GameData.Terrain.Uw2 : null;

            // THE SECOND GAME'S LAVA WALLS: an open tile draws its walls in its own wall texture
            // (UWLevelMeshBuilder), so one whose wall texture TERRAIN.DAT calls lava and that has a solid side shows lava walls.
            // Lava textures in Remastered are bright without a light too, and give light like the floor lava:
            // a lamp in every other such tile, before the floors' share of the lights.
            for (int y = 0; terrainUw2 != null && y < size; y += 2)
            {
                for (int x = 0; x < size; x += 2)
                {
                    if (count >= MaxLavaLights)
                        return count;

                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid
                        || terrainUw2.Class(tile.TextureWall) != UWTerrainUw2.ClassLava || !HasSolidSide(level, x, y))
                        continue;

                    CreateLight(_host.transform, new Vector3(UWUnits.TileCentreToWorldAxis(x), tile.FloorHeight + 16f,
                        UWUnits.TileCentreToWorldAxis(y)), UWLightSourceTable.LavaTiles,
                        UWLightSourceTable.LavaBrightness * settings.RemasterLightBrightness,
                        new Color(UWLightSourceTable.LavaRed, UWLightSourceTable.LavaGreen, UWLightSourceTable.LavaBlue),
                        UWLightSourceTable.LavaFlicker, false, 0f, null, 0f);

                    count++;
                }
            }

            for (int y = 0; y < size; y += LavaLightSpacing)
            {
                for (int x = 0; x < size; x += LavaLightSpacing)
                {
                    if (count >= MaxLavaLights)
                        return count;

                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                        continue;

                    bool lava;

                    // THE SECOND GAME'S LAVA is a terrain class, not a palette range (UWPaletteRotation.IsLavaIndex):
                    // its tiles are the rules' lava tiles (TERRAIN.DAT).
                    if (terrainUw2 != null)
                        lava = _host.Scene.Session.World.Queries.IsLavaTile(tile);
                    else if (!isLava.TryGetValue(tile.TextureFloor, out lava))
                    {
                        lava = tile.TextureFloor < floors.Count
                            && GetLavaShare(floors[tile.TextureFloor], _host.Scene.Data.GameData.Profile.Game) >= LavaFloorShare;

                        isLava[tile.TextureFloor] = lava;
                    }

                    if (!lava)
                        continue;

                    Vector3 at = new Vector3(UWUnits.TileCentreToWorldAxis(x),
                        tile.FloorHeight + 16f, UWUnits.TileCentreToWorldAxis(y));

                    CreateLight(_host.transform, at, UWLightSourceTable.LavaTiles,
                        UWLightSourceTable.LavaBrightness * settings.RemasterLightBrightness,
                        new Color(UWLightSourceTable.LavaRed, UWLightSourceTable.LavaGreen, UWLightSourceTable.LavaBlue),
                        UWLightSourceTable.LavaFlicker, false, 0f, null, 0f);

                    count++;
                }
            }

            return count;
        }

        private GameObject CreateLight(Transform parent, Vector3 localPosition, float tiles,
            float brightness, Color colour, float flicker, bool shadows,
            float jitter, Renderer[] renderers, float glow)
        {
            GameObject lightObject = new GameObject("Remastered Light");

            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = localPosition;

            Light light = lightObject.AddComponent<Light>();

            light.type = LightType.Point;
            light.color = colour;
            light.range = tiles * UWWorldScale.TileSize;

            // Same calculation as for the player light (UWLighting): URP uses one over
            // distance squared, a tile is 64 units wide.
            light.intensity = brightness * UWWorldScale.TileSize
                * UWWorldScale.TileSize * tiles * tiles;

            // Shadows are distributed by UpdateShadowLights - only register here.
            light.shadows = LightShadows.None;
            light.shadowStrength = 0.8f;

            if (shadows)
                _shadowLights.Add(light);

            if (flicker > 0f)
                lightObject.AddComponent<UWLightFlicker>().Initialise(light.intensity, flicker,
                    jitter, renderers, glow,
                    _host.Scene.Tuning != null ? _host.Scene.Tuning.RemasterSpriteFlicker : 0.06f);

            _lights.Add(lightObject);

            return lightObject;
        }

        private static int GetParticleState(UWSettings settings)
        {
            return settings.RemasterFireSparks.GetHashCode()
                ^ (settings.RemasterFireSmoke.GetHashCode() * 3)
                ^ (settings.RemasterDust.GetHashCode() * 7);
        }

        private void ClearLights()
        {
            for (int at = 0; at < _lights.Count; at++)
            {
                if (_lights[at] != null)
                    Object.Destroy(_lights[at]);
            }

            _lights.Clear();
            _shadowLights.Clear();

            // The sprites glow only in this mode.
            UWLightFlicker.SetGlow(_glowingRenderers.ToArray(), 0f, ref _block);
            _glowingRenderers.Clear();

            _built = false;
            _builtLevel = -1;

            RefreshPlayerLight();
        }

        /// <summary>The player light casts shadows only in this mode - it has to notice the
        /// switch (UWLighting otherwise only sets it on a new light source).</summary>
        private void RefreshPlayerLight()
        {
            UWLighting lighting = _host.Lighting;

            if (lighting != null)
                lighting.RefreshPlayerLight();
        }

        /// <summary>The light colour from the object's image - see UWLightColour, which the
        /// player's carried light also uses.</summary>
        private Color GetLightColour(int id)
        {
            return UWLightColour.FromObject(_host.Scene.Session, id, UWLightColour.Fallback, _host.Scene.Settings.LightTone);
        }

        /// <summary>Whether a tile has a solid neighbour on one of its four sides (or is a diagonal tile): it shows walls.</summary>
        private static bool HasSolidSide(UWLevel level, int x, int y)
        {
            UWTile tile = level.GetTile(x, y);

            if (tile != null && tile.TileType >= UWTile.TileTypeEnum.diagonal_se && tile.TileType <= UWTile.TileTypeEnum.diagonal_nw)
                return true;

            int[] steps = { 1, 0, -1, 0, 0, 1, 0, -1 };

            for (int at = 0; at < steps.Length; at += 2)
            {
                UWTile next = level.GetTile(x + steps[at], y + steps[at + 1]);

                if (next == null || next.TileType == UWTile.TileTypeEnum.solid)
                    return true;
            }

            return false;
        }

        private static float GetLavaShare(UWTexture texture, UWGame game)
        {
            byte[] indices = texture == null ? null : texture.GetMainPaletteIndices();

            if (indices == null || indices.Length == 0)
                return 0f;

            int lava = 0;

            for (int at = 0; at < indices.Length; at++)
            {
                if (UWPaletteRotation.IsLavaIndex(game, indices[at]))
                    lava++;
            }

            return (float)lava / indices.Length;
        }

        /// <summary>Remastered goes: the lights, the dust and the sprites' glow go.</summary>
        public void Clear()
        {
            if (_built)
                ClearLights();
        }

        /// <summary>The scene goes (as the component's OnDestroy did).</summary>
        public void Dispose()
        {
            ClearLights();
        }
    }
}
