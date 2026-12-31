using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// ONE MEASUREMENT OF THE WORLD ALONG A RAY, shared by looking, using, taking and the target
    /// spells.
    ///
    /// THE MEASURING IS THE CORE'S (UWPicker): its own ray against the bodies of everything drawn (UWPickTarget keeps one
    /// beside each), sifted and read there - a model by its drawn faces, a sprite by the pixels of its picture across the
    /// view, a creature wherever its frame is drawn, a logic volume looked through, what a bridge's deck covers left out, and
    /// the two readings Frontmost and Pickable. The bodies' shapes are their own and no engine collider is involved. This
    /// class is what is on the engine side: the camera's ray and basis, the bodies brought up to date once a frame (where
    /// each stands is its transform's word), and the answer in the engine's terms (the entity, the object, the point).
    ///
    ///   Frontmost  looking, using, the pointer's press: the first thing, but a spell effect or
    ///              another animation (0x1C0-0x1CF, not the fountain's water and the silver tree,
    ///              which are themselves what is meant) is looked past when an object or creature
    ///              lies behind it - the sparks above the Slasher of Veils are almost transparent -
    ///              and counts itself when only wall or floor follows.
    ///   Pickable   taking: the first PICKABLE thing; a blood pool or a bone pile does not stop
    ///              the search (a creature's loot often lies under them), nor does an effect; a
    ///              wall, a door, a creature, a bridge, a solid thing (barrel, chest, boulder) and
    ///              the two animated solids do - one does not take through them.
    ///   SpellTarget a target spell: the pickable thing if there is one, else the frontmost.
    /// </summary>
    public static class UWWorldPicker
    {
        /// <summary>How far a look reaches, in world units; using and taking are limited afterwards
        /// on the tile grid (UWReachRules).</summary>
        public const float Range = 4000f;

        /// <summary>Where the ray met a body's surface.</summary>
        public struct Surface
        {
            /// <summary>FOR A CREATURE MET BY ITS PICTURE BESIDE ITS BODY the creature's own spot at the crossing's height (a
            /// creature is drawn with the tile it stands on, which is what the sight band asks), its normal towards the
            /// eye.</summary>
            public Vector3 Point;

            public Vector3 Normal;

            public float Distance;

            /// <summary>The level chunk that was met and the triangle of it, for the tile's description; null and -1 for
            /// anything else.</summary>
            public UWLevelChunk Chunk;

            public int Triangle;
        }

        public struct Hit
        {
            public Surface Raw;

            /// <summary>The object the met body sits on.</summary>
            public GameObject Body;

            /// <summary>The entity, null for geometry.</summary>
            public UWEntityInfo Entity;

            public UWPickKind Kind;

            /// <summary>How far along the ray the hit lies: the body's surface for most, a model's first crossed face -
            /// the order the hits are read in.</summary>
            public float Distance;
        }

        /// <summary>What one ray found, read by policy.</summary>
        public sealed class Measurement
        {
            public Ray Ray;

            /// <summary>The sifted hits, nearest first.</summary>
            public readonly List<Hit> Hits = new List<Hit>();

            /// <summary>The frontmost rule found something - FrontmostHit is where the ray met it, for
            /// the sight band (UWWorldSight.Sees) and the chunk's description.</summary>
            public bool HasFrontmost;

            public Surface FrontmostHit;

            /// <summary>The frontmost thing with an entity; null for wall, floor or nothing.</summary>
            public UWEntityInfo Frontmost;

            /// <summary>The first pickable thing along the ray, or null.</summary>
            public UWEntityInfo Pickable;

            /// <summary>A target spell's target: the pickable thing, else the frontmost.</summary>
            public UWEntityInfo SpellTarget => Pickable != null ? Pickable : Frontmost;
        }

        /// <summary>The crosshair of the modern scheme and of the action bar: the middle of the
        /// game camera's view, which in Classic Wide is not the middle of the screen.</summary>
        public static Ray CrosshairRay()
        {
            return CrosshairRay(Camera.main);
        }

        public static Ray CrosshairRay(Camera camera)
        {
            return camera != null
                ? camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : new Ray(Vector3.zero, Vector3.forward);
        }

        /// <summary>Measures the ray over the look's range.</summary>
        public static Measurement Measure(Ray ray)
        {
            return Measure(ray, Range);
        }

        public static Measurement Measure(Ray ray, float range)
        {
            Refresh();

            UWPickResult found = s_picker.Measure(s_bodies, ToCore(ray.origin), ToCore(ray.direction), range, View(), s_decks);
            Measurement result = new Measurement { Ray = ray };

            foreach (UWPickHit hit in found.Hits)
                result.Hits.Add(ToHit(hit));

            if (found.HasFrontmost)
            {
                Hit front = ToHit(found.FrontmostHit);

                result.HasFrontmost = true;
                result.FrontmostHit = front.Raw;
                result.Frontmost = front.Entity;
            }

            if (found.HasPickable)
                result.Pickable = ToHit(found.PickableHit).Entity;

            return result;
        }

        private static readonly UWPicker s_picker = new UWPicker();

        private static readonly List<UWPickBody> s_bodies = new List<UWPickBody>();

        private static readonly Decks s_decks = new Decks();

        private static int s_frame = -1;

        private static int s_revision = -1;

        /// <summary>
        /// THE BODIES BROUGHT UP TO DATE ONCE A FRAME (and again when a body came or went): where each stands, what its
        /// entity says; its shape is set by its maker. Every measurement of the frame runs against that state - the crosshair's label, the pointer,
        /// a press.
        /// </summary>
        private static void Refresh()
        {
            if (s_frame == Time.frameCount && s_revision == UWPickTarget.Revision)
                return;

            s_frame = Time.frameCount;
            s_revision = UWPickTarget.Revision;
            s_bodies.Clear();

            IReadOnlyList<UWPickTarget> live = UWPickTarget.Live;

            for (int at = 0; at < live.Count; at++)
            {
                UWPickTarget target = live[at];

                if (target == null)
                    continue;

                target.Refresh();
                s_bodies.Add(target.Body);
            }
        }

        /// <summary>The next measurement reads the bodies anew, within the same frame too (something was moved by hand).</summary>
        public static void Invalidate()
        {
            s_frame = -1;
        }

        /// <summary>The bodies as the last measurement saw them.</summary>
        public static IReadOnlyList<UWPickBody> Bodies => s_bodies;

        /// <summary>The core picker's two short cuts (UWPicker.Shortcuts); the smoke run switches them off to compare.</summary>
        internal static bool Shortcuts
        {
            get { return s_picker.Shortcuts; }
            set { s_picker.Shortcuts = value; }
        }

        private static Hit ToHit(UWPickHit hit)
        {
            UWPickTarget target = hit.Body != null ? hit.Body.Owner as UWPickTarget : null;

            return new Hit
            {
                Raw = new Surface
                {
                    Point = ToEngine(hit.Point),
                    Normal = ToEngine(hit.Normal),
                    Distance = hit.SurfaceDistance,
                    Chunk = target != null ? target.Chunk : null,
                    Triangle = hit.Triangle
                },
                Body = target != null ? target.gameObject : null,
                Entity = target != null ? target.Entity : null,
                Kind = hit.Kind,
                Distance = hit.Distance
            };
        }

        /// <summary>The game camera's view as the core's picker takes it: sprites stand across it.</summary>
        internal static UWPickView View()
        {
            Camera camera = Camera.main;

            if (camera == null)
                return default(UWPickView);

            Vector3 toCamera = camera.worldToCameraMatrix.GetRow(2);
            Transform transform = camera.transform;

            return new UWPickView
            {
                HasCamera = true,
                ToCamera = ToCore(toCamera),
                UpY = transform.up.y,
                Ahead = ToCore(transform.forward)
            };
        }

        /// <summary>The bridges' decks as the shaders know them (UWOwnTile).</summary>
        private sealed class Decks : IUWPickDecks
        {
            public bool TryGetDeck(UWVector3 world, out float planeY)
            {
                return UWOwnTile.TryGetDeck(ToEngine(world), out planeY);
            }
        }

        internal static UWVector3 ToCore(Vector3 vector)
        {
            return new UWVector3(vector.x, vector.y, vector.z);
        }

        internal static Vector3 ToEngine(UWVector3 vector)
        {
            return new Vector3(vector.X, vector.Y, vector.Z);
        }
    }
}
