using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Sparks and smoke at open fire and dust in the air, only in the Remastered render mode.
    ///
    /// WHY: the flames are flat images. With sparks and some smoke rising above them,
    /// they look like a fire in the room. Dust that only lights up in the light makes the air
    /// visible and gives the corridor depth.
    ///
    /// Everything simulated in WORLD SPACE: a spark stays where it rose, even when the
    /// light source flickers (UWLightFlicker) or moves (fire elemental), and the dust
    /// stays put in the air when the player walks.
    ///
    /// Dimensions in world units: a tile is 64 wide, the player 40 tall.
    /// </summary>
    public static class UWRemasterParticles
    {
        private const string ShaderName = "UW/Particle";

        private static Material s_sparkMaterial;

        private static Material s_smokeMaterial;

        private static Material s_dustMaterial;

        /// <summary>
        /// Sparks and smoke for a fire. size is the size of the fire: 1 for
        /// a torch, less for a candle, more for a campfire.
        /// </summary>
        public static void AddFire(Transform parent, Color colour, float size,
            float sparks, float smoke)
        {
            if (size <= 0f)
                return;

            if (sparks > 0f && EnsureMaterials())
                AddSparks(parent, colour, size, sparks);

            if (smoke > 0f && EnsureMaterials())
                AddSmoke(parent, size, smoke);
        }

        /// <summary>
        /// Dust in front of the camera. It is spawned everywhere but only visible in the light - the
        /// shader tints it with the point lights. Returns the created object so that it
        /// can be removed during cleanup.
        /// </summary>
        public static GameObject AddDust(Transform camera, float amount)
        {
            if (camera == null || amount <= 0f || !EnsureMaterials())
                return null;

            GameObject dustObject = new GameObject("Remastered Dust");

            dustObject.transform.SetParent(camera, false);
            // The box lies in front of the eye: where the light in the hand falls.
            dustObject.transform.localPosition = new Vector3(0f, 0f, 70f);

            ParticleSystem system = CreateSystem(dustObject, s_dustMaterial);

            ParticleSystem.MainModule main = system.main;

            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.6f);
            // Small and muted: close to the fire, larger, brighter grains turn into white
            // discs that look more like balls of light.
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startColor = new Color(0.7f, 0.65f, 0.58f, 0.7f);
            main.maxParticles = Mathf.RoundToInt(260 * amount);
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = system.emission;

            emission.rateOverTime = 30f * amount;

            ParticleSystem.ShapeModule shape = system.shape;

            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(150f, 90f, 130f);

            // Slow drifting instead of straight flight.
            ParticleSystem.NoiseModule noise = system.noise;

            noise.enabled = true;
            noise.strength = 1.5f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.1f;

            FadeInOut(system, 0.2f);

            system.Play();

            return dustObject;
        }

        private static void AddSparks(Transform parent, Color colour, float size, float amount)
        {
            GameObject sparksObject = new GameObject("Remastered Sparks");

            sparksObject.transform.SetParent(parent, false);

            ParticleSystem system = CreateSystem(sparksObject, s_sparkMaterial);

            ParticleSystem.MainModule main = system.main;

            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(10f * size, 28f * size);
            // Below a good one world unit in size, a spark at two tiles distance is barely
            // one pixel big.
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            // Brighter than the light colour, shifted towards yellow: a spark glows hotter than the
            // glow the fire casts on the wall. Bloom picks it up.
            Color hot = Color.Lerp(colour, new Color(1f, 0.85f, 0.4f), 0.5f);

            main.startColor = new ParticleSystem.MinMaxGradient(hot, colour);
            main.maxParticles = 60;
            // Pulled down slightly so that they die out in an arc.
            main.gravityModifier = 0.02f * size;

            ParticleSystem.EmissionModule emission = system.emission;

            emission.rateOverTime = 9f * size * amount;

            ParticleSystem.ShapeModule shape = system.shape;

            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 3f * size;
            // Otherwise the cone points along z - rotate it upwards.
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.NoiseModule noise = system.noise;

            noise.enabled = true;
            noise.strength = 6f * size;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 1.2f;

            // Sparks get smaller as they die out.
            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;

            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            FadeInOut(system, 0.05f);

            system.Play();
        }

        private static void AddSmoke(Transform parent, float size, float amount)
        {
            GameObject smokeObject = new GameObject("Remastered Smoke");

            smokeObject.transform.SetParent(parent, false);
            smokeObject.transform.localPosition = new Vector3(0f, 6f * size, 0f);

            ParticleSystem system = CreateSystem(smokeObject, s_smokeMaterial);

            ParticleSystem.MainModule main = system.main;

            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f * size, 10f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(5f * size, 9f * size);
            // Dark grey, tinted by the fire below (the material is lit). Light
            // smoke is just as bright as the lit wall behind it and vanishes. In front of a bright wall it has to
            // darken, in front of a dark one glow slightly.
            main.startColor = new Color(0.18f, 0.17f, 0.16f, 0.7f * Mathf.Clamp01(amount));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 40;

            ParticleSystem.EmissionModule emission = system.emission;

            emission.rateOverTime = 4f * size;

            ParticleSystem.ShapeModule shape = system.shape;

            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 2f * size;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.NoiseModule noise = system.noise;

            noise.enabled = true;
            noise.strength = 3f * size;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.3f;

            // Smoke spreads out as it rises.
            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;

            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

            FadeInOut(system, 0.25f);

            system.Play();
        }

        private static ParticleSystem CreateSystem(GameObject host, Material material)
        {
            ParticleSystem system = host.AddComponent<ParticleSystem>();

            // A freshly created system starts running immediately with Unity's defaults - stop it first,
            // otherwise duration and loop cannot be set.
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;

            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = true;

            ParticleSystemRenderer renderer = host.GetComponent<ParticleSystemRenderer>();

            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return system;
        }

        /// <summary>Fade in and out smoothly instead of popping.</summary>
        private static void FadeInOut(ParticleSystem system, float edge)
        {
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            Gradient gradient = new Gradient();

            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, edge),
                    new GradientAlphaKey(1f, 1f - edge),
                    new GradientAlphaKey(0f, 1f)
                });

            colour.enabled = true;
            colour.color = gradient;
        }

        private static bool EnsureMaterials()
        {
            if (s_sparkMaterial != null && s_smokeMaterial != null && s_dustMaterial != null)
                return true;

            Shader shader = Shader.Find(ShaderName);

            if (shader == null)
            {
                Debug.LogError("Shader " + ShaderName + " not found - no particles.");
                return false;
            }

            s_sparkMaterial = new Material(shader) { name = "Remastered Sparks" };
            // Not too bright, otherwise the spark turns white instead of orange after tonemapping.
            s_sparkMaterial.SetFloat(UWShaderIds.Intensity, 1.8f);
            s_sparkMaterial.SetFloat(UWShaderIds.Additive, 1f);
            s_sparkMaterial.SetFloat(UWShaderIds.Lit, 0f);
            s_sparkMaterial.SetFloat(UWShaderIds.Softness, 0.6f);

            s_smokeMaterial = new Material(shader) { name = "Remastered Smoke" };
            s_smokeMaterial.SetFloat(UWShaderIds.Intensity, 1f);
            s_smokeMaterial.SetFloat(UWShaderIds.Additive, 0f);
            s_smokeMaterial.SetFloat(UWShaderIds.Lit, 1f);
            s_smokeMaterial.SetFloat(UWShaderIds.Softness, 1f);

            s_dustMaterial = new Material(shader) { name = "Remastered Dust" };
            s_dustMaterial.SetFloat(UWShaderIds.Intensity, 0.8f);
            s_dustMaterial.SetFloat(UWShaderIds.Additive, 1f);
            s_dustMaterial.SetFloat(UWShaderIds.Lit, 1f);
            s_dustMaterial.SetFloat(UWShaderIds.Softness, 0.8f);

            return true;
        }
    }
}
