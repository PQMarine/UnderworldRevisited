using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// ONE MEASUREMENT OF THE WORLD ALONG A RAY, shared by looking, using, taking and the target
/// spells (the cleanup plan's 7.3 UWWorldPicker, pulled forward from phase 5 on 2026-10-12; it
/// fixes B18, the three crosshair definitions).
///
/// THE MEASURING IS THE CORE'S (UWPicker; cleanup plan 2, phase D2 step W10e, 2026-12-03): its own ray against the
/// bodies of everything drawn (UWPickTarget keeps one beside each), sifted and read there - a model by its drawn faces,
/// a sprite by the pixels of its picture across the view, a creature wherever its frame is drawn, a logic volume looked
/// through, what a bridge's deck covers left out, and the two readings Frontmost and Pickable. Until then the engine's
/// physics was asked for everything along the ray and the answer sifted here; since W10f the bodies' shapes are their
/// own too and no engine collider is left. This class is what is left on the engine side: the camera's ray and basis,
/// the bodies brought up to date once a frame (where each stands is its transform's word), and the answer in the
/// engine's terms (the entity, the object, the point).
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
        public UnderworldRevisited.Build.UWLevelChunk Chunk;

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
        /// the sight band (Interaction.IsWithinSight) and the chunk's description.</summary>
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
    /// game camera's view, which in Classic Wide is not the middle of the screen (B18).</summary>
    public static Ray CrosshairRay()
    {
        return CrosshairRay(Camera.main);
    }

    public static Ray CrosshairRay(Camera pOCamera)
    {
        return pOCamera != null
            ? pOCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
            : new Ray(Vector3.zero, Vector3.forward);
    }

    /// <summary>Measures the ray over the look's range.</summary>
    public static Measurement Measure(Ray pORay)
    {
        return Measure(pORay, Range);
    }

    public static Measurement Measure(Ray pORay, float pfRange)
    {
        fRefresh();

        UWPickResult lOFound = msPicker.Measure(msBodies, fToCore(pORay.origin), fToCore(pORay.direction), pfRange, fView(), msDecks);
        Measurement lOResult = new Measurement { Ray = pORay };

        foreach (UWPickHit lOHit in lOFound.Hits)
            lOResult.Hits.Add(fToHit(lOHit));

        if (lOFound.HasFrontmost)
        {
            Hit lOFront = fToHit(lOFound.FrontmostHit);

            lOResult.HasFrontmost = true;
            lOResult.FrontmostHit = lOFront.Raw;
            lOResult.Frontmost = lOFront.Entity;
        }

        if (lOFound.HasPickable)
            lOResult.Pickable = fToHit(lOFound.PickableHit).Entity;

        return lOResult;
    }

    private static readonly UWPicker msPicker = new UWPicker();

    private static readonly List<UWPickBody> msBodies = new List<UWPickBody>();

    private static readonly Decks msDecks = new Decks();

    private static int msFrame = -1;

    private static int msRevision = -1;

    /// <summary>
    /// THE BODIES BROUGHT UP TO DATE ONCE A FRAME (and again when a body came or went): where each stands, what its
    /// entity says; its shape is set by its maker. Every measurement of the frame runs against that state - the crosshair's label, the pointer,
    /// a press.
    /// </summary>
    private static void fRefresh()
    {
        if (msFrame == Time.frameCount && msRevision == UWPickTarget.Revision)
            return;

        msFrame = Time.frameCount;
        msRevision = UWPickTarget.Revision;
        msBodies.Clear();

        IReadOnlyList<UWPickTarget> lOLive = UWPickTarget.Live;

        for (int liAt = 0; liAt < lOLive.Count; liAt++)
        {
            UWPickTarget lOTarget = lOLive[liAt];

            if (lOTarget == null)
                continue;

            lOTarget.Refresh();
            msBodies.Add(lOTarget.Body);
        }
    }

    /// <summary>The next measurement reads the bodies anew, within the same frame too (something was moved by hand).</summary>
    public static void Invalidate()
    {
        msFrame = -1;
    }

    /// <summary>The bodies as the last measurement saw them.</summary>
    public static IReadOnlyList<UWPickBody> Bodies => msBodies;

    /// <summary>The core picker's two short cuts (UWPicker.Shortcuts); the smoke run switches them off to compare.</summary>
    internal static bool Shortcuts
    {
        get { return msPicker.Shortcuts; }
        set { msPicker.Shortcuts = value; }
    }

    private static Hit fToHit(UWPickHit pOHit)
    {
        UWPickTarget lOTarget = pOHit.Body != null ? pOHit.Body.Owner as UWPickTarget : null;

        return new Hit
        {
            Raw = new Surface
            {
                Point = fToEngine(pOHit.Point),
                Normal = fToEngine(pOHit.Normal),
                Distance = pOHit.SurfaceDistance,
                Chunk = lOTarget != null ? lOTarget.Chunk : null,
                Triangle = pOHit.Triangle
            },
            Body = lOTarget != null ? lOTarget.gameObject : null,
            Entity = lOTarget != null ? lOTarget.Entity : null,
            Kind = pOHit.Kind,
            Distance = pOHit.Distance
        };
    }

    /// <summary>The game camera's view as the core's picker takes it: sprites stand across it.</summary>
    private static UWPickView fView()
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return default(UWPickView);

        Vector3 lOToCamera = lOCamera.worldToCameraMatrix.GetRow(2);
        Transform lOTransform = lOCamera.transform;

        return new UWPickView
        {
            HasCamera = true,
            ToCamera = fToCore(lOToCamera),
            UpY = lOTransform.up.y,
            Ahead = fToCore(lOTransform.forward)
        };
    }

    /// <summary>The bridges' decks as the shaders know them (UWOwnTile).</summary>
    private sealed class Decks : IUWPickDecks
    {
        public bool TryGetDeck(UWVector3 pOWorld, out float pfPlaneY)
        {
            return UWOwnTile.TryGetDeck(fToEngine(pOWorld), out pfPlaneY);
        }
    }

    private static UWVector3 fToCore(Vector3 pOVector)
    {
        return new UWVector3(pOVector.x, pOVector.y, pOVector.z);
    }

    private static Vector3 fToEngine(UWVector3 pOVector)
    {
        return new Vector3(pOVector.X, pOVector.Y, pOVector.Z);
    }

    /// <summary>
    /// Where a point of a sprite's quad (in the quad's own units from its pivot) is drawn in the world - the other way
    /// round of the pixel test, for the smoke run's pick step, which aims at single pixels of a creature's frame.
    /// </summary>
    public static bool TryGetSpritePoint(Transform pOSprite, float pfX, float pfY, out Vector3 pOWorld)
    {
        pOWorld = pOSprite != null ? pOSprite.position : Vector3.zero;

        if (pOSprite == null || !UWPicker.TryGetSpritePoint(fView(), fToCore(pOSprite.position), pfX, pfY, out UWVector3 lOWorld))
            return false;

        pOWorld = fToEngine(lOWorld);

        return true;
    }
}
