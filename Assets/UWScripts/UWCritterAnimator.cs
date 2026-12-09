using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited;
using UnderworldRevisited.Build;

/// <summary>
/// Draws a creature as an animated image instead of a static sprite.
///
/// The images live in the "crit" folder (see UWCritterAnimations): per creature an
/// animation number and an auxiliary palette, and within them slots for the individual
/// movements. Since 2026-09-20 this class has NO TIMER OF ITS OWN: the creature
/// brain advances the frame with every update of the creature (spec 1.5 - walking four
/// frames per second, a swing frame by frame to the blow at frame 4, dying four updates),
/// and UWCritter hands the Motion's animation slot and frame over through ShowMotion. The
/// animator maps the original's slot numbers to the atlas pages (deviation 21):
///   0x00       the combat idle
///   0x01-0x03  melee attack (bash, slash, thrust), 0x05 ranged, 0x0D spell
///   0x07       backing off (the walking pictures, the body facing the target)
///   0x0C       dying
///   0x20       standing - one of the eight direction pages 0x20-0x27 by the view
///   0x2C       walking - one of the eight direction pages 0x80-0x87 by the view
///
/// The void creatures (UWVoidCreature, no UWCritter and no brain) keep looping their idle
/// pictures on a fixed 0.375 s cadence, the original's standing interval.
/// </summary>
public class UWCritterAnimator : MonoBehaviour
{
    /// <summary>Atlases and materials apply to all creatures of the same kind and
    /// are built only once. The key is animation number and auxiliary palette.</summary>
    private static readonly Dictionary<int, UWCritterAtlas> mOAtlasCache = new Dictionary<int, UWCritterAtlas>();

    private static readonly Dictionary<int, Material> mOMaterialCache = new Dictionary<int, Material>();

    /// <summary>The cadence of a creature without a brain (the void creatures): the standing
    /// interval of 6 slots at 16 PIT ticks of 1/256 s.</summary>
    private const float VoidFrameSeconds = 6f * 16f / 256f;

    private UWCritter mOCritter;
    private UWDamageable mODamageable;
    private MeshFilter mOFilter;
    private MeshRenderer mORenderer;

    private UWCritterAtlas mOAtlas;
    private readonly Dictionary<int, Mesh> mOMeshCache = new Dictionary<int, Mesh>();

    private int[] mOCurrentFrames;
    private int miCurrentSlot = -1;
    private int miFrameInSegment;

    /// <summary>Which slot and which frame within it are showing - for the F1 overlay, so a
    /// misplaced image can be traced back to its frame (2026-09-16).</summary>
    public int CurrentSlot => miCurrentSlot;

    public int CurrentFrameInSegment => miFrameInSegment;

    /// <summary>The brain's animation slot (the original's numbering) and frame, as the last
    /// Motion set them; -1 before the first update.</summary>
    private int miAnimation = -1;

    private int miFrame;

    private float mfNextVoidFrameTime;

    /// <summary>A big object's radius in eighths of a tile - COMOBJ byte 1 bits 0-2 when bit 3 (in
    /// our table IsAnimated) marks it big - or 0; see UWShaderIds.BigRadius.</summary>
    private static int fGetBigRadius(DataImport pOData, int piObjectId)
    {
        UWCommonObjectProperties.Entry lOEntry;

        if (pOData.CommonObjectProperties == null || !pOData.CommonObjectProperties.TryGet(piObjectId, out lOEntry)
            || !lOEntry.IsAnimated)
            return 0;

        return lOEntry.Radius;
    }

    // ------------------------------------------------- The second game (UW2 plan phase 2 step 3)

    /// <summary>The second game's creature record, whose stored sequence and frame it shows; null for
    /// the first game's.</summary>
    private UWNpc mONpcUw2;

    /// <summary>The atlas key's mark for the second game's maps (their numbers would meet the first
    /// game's animations).</summary>
    private const int Uw2AtlasKey = 1 << 24;

    /// <summary>
    /// A CREATURE OF THE SECOND GAME, STANDING (UW2 plan phase 2 step 3, 2026-10-29): the atlas of its
    /// critter map in its palette (UWCritterAtlasBuilder.BuildUw2; AS.AN's, palette 3 at the stone
    /// goal), and the picture its record holds - the stored sequence and frame in the view of the
    /// camera, as do_uwcrit draws it (UWCritterArtUw2.PictureFor). No brain moves it yet; a sequence
    /// without a picture in a view is not drawn, as the original skips a 0xFF.
    /// </summary>
    public void InitialiseUw2(DataImport pOData, UWNpc pONpc, Material pOTemplate, Material pOTranslucentTemplate)
    {
        UWCritterArtUw2 lOArt = pOData != null && pOData.GameData != null ? pOData.GameData.CritterArtUw2 : null;

        if (lOArt == null || !lOArt.IsLoaded || pONpc == null)
            return;

        int liType = pONpc.ID - UWCritterAnimations.NpcFirstObjectId;
        int liMap = lOArt.MapOf(liType);

        if (liMap == UWCritterArtUw2.NoMap)
            return;

        mONpcUw2 = pONpc;
        mODataUw2 = pOData;
        mOTemplateUw2 = pOTemplate;
        mOTranslucentTemplateUw2 = pOTranslucentTemplate;
        miMapUw2 = liMap;
        miPaletteUw2 = -1;

        if (fTakePaletteUw2() && mOAtlas != null && mOFilter != null)
            fApplyUw2();
    }

    private DataImport mODataUw2;

    private Material mOTemplateUw2;

    private Material mOTranslucentTemplateUw2;

    private int miMapUw2;

    /// <summary>The palette the atlas in use was built in; -1 before the first.</summary>
    private int miPaletteUw2 = -1;

    /// <summary>
    /// THE PALETTE BY THE GOAL NOW (2026-11-12, per user on test list 29.3: Paralyze draws the creature grey in the
    /// original, ours kept its colours): do_uwcrit takes palette 3 while OBJ_GOAL is 15 (uw2 3d/DRAWOBJ.C, asked at every
    /// draw), so the goal is read from the record each frame and the atlas changes when the palette does - when a
    /// spell holds the creature and when it lets go. False when there is nothing to show.
    /// </summary>
    private bool fTakePaletteUw2()
    {
        UWCritterArtUw2 lOArt = mODataUw2 != null && mODataUw2.GameData != null ? mODataUw2.GameData.CritterArtUw2 : null;

        if (lOArt == null || mONpcUw2 == null)
            return false;

        int liPalette = lOArt.DrawPaletteOf(mONpcUw2.ID - UWCritterAnimations.NpcFirstObjectId, UWCritterArtUw2.GoalOf(mONpcUw2));

        if (liPalette == miPaletteUw2)
            return true;

        int liMap = miMapUw2;
        DataImport lOData = mODataUw2;
        bool lbChange = miPaletteUw2 >= 0;

        miPaletteUw2 = liPalette;

        bool lbShown = fInitialiseWith(lOData, mONpcUw2.ID, (liMap << 8) | liPalette | Uw2AtlasKey,
            () => UWCritterAtlasBuilder.BuildUw2(lOData, liMap, liPalette, fGetFilterMode(), UWLevelLoader.SpriteScalePasses), mOTemplateUw2, mOTranslucentTemplateUw2);

        if (lbChange)
        {
            Debug.Log("[Critter] " + name + " drawn in palette " + liPalette + " (goal " + UWCritterArtUw2.GoalOf(mONpcUw2) + ").");

            // The new colour material onto the render path in force: the palette path swaps it for its own
            // (UWPaletteRenderPath.OnObjectSpawned), as for anything made after the level.
            UWRenderPathHost lOPaths = UWScene.LevelLoader != null ? UWScene.LevelLoader.GetComponent<UWRenderPathHost>() : null;

            if (lbShown && lOPaths != null)
                lOPaths.OnObjectSpawned(gameObject);
        }

        return lbShown;
    }

    /// <summary>The stored picture in the camera's view (see InitialiseUw2).</summary>
    private void fApplyUw2()
    {
        if (!fTakePaletteUw2() || mOAtlas == null)
            return;

        int liView = fGetViewDirection();
        int liSlot = UWCritterAtlasBuilder.Uw2Slot(UWCritterArtUw2.SequenceOf(mONpcUw2), liView);
        int[] lOFrames = mOAtlas.GetFramesForSlot(liSlot);
        int liStep = UWCritterArtUw2.FrameOf(mONpcUw2);

        // A sequence is as long as its map says, the brain's frames count on: it comes round.
        if (lOFrames != null && lOFrames.Length > 0 && mOCritter != null)
            liStep %= lOFrames.Length;

        if (lOFrames == null || liStep >= lOFrames.Length)
        {
            mORenderer.enabled = false;

            return;
        }

        mORenderer.enabled = true;
        miCurrentSlot = liSlot;
        mOCurrentFrames = lOFrames;
        miFrameInSegment = liStep;
        fShowFrame(lOFrames[liStep]);
    }

    public void Initialise(DataImport pOData, int piObjectId, Material pOTemplate, Material pOTranslucentTemplate)
    {
        if (pOData == null || pOData.CritterAnimations == null || !pOData.CritterAnimations.IsLoaded)
            return;

        int liAnimation = pOData.CritterAnimations.GetAnimationForObject(piObjectId);

        if (liAnimation < 0)
            return;

        int liAuxPalette = pOData.CritterAnimations.GetAuxPaletteForObject(piObjectId);

        if (!fInitialiseWith(pOData, piObjectId, (liAnimation << 8) | liAuxPalette,
                () => UWCritterAtlasBuilder.Build(pOData, liAnimation, liAuxPalette, fGetFilterMode(), UWLevelLoader.SpriteScalePasses), pOTemplate, pOTranslucentTemplate))
            return;

        // The first game's creature: its stored animation, else standing (below).
        fShowStoredOrStanding();
    }

    /// <summary>The atlas and material of a creature, both games: the atlas from the cache or built,
    /// the material from the cache or made from the template; false when there is nothing to show.</summary>
    private bool fInitialiseWith(DataImport pOData, int piObjectId, int piKey, System.Func<UWCritterAtlas> pFBuild,
        Material pOTemplate, Material pOTranslucentTemplate)
    {
        int liBigRadius = fGetBigRadius(pOData, piObjectId);
        int liKey = piKey;
        string lsName = (piKey & Uw2AtlasKey) != 0 ? "UW2 map " + ((piKey >> 8) & 0xFF) + "/" + (piKey & 0xFF) : (piKey >> 8) + "/" + (piKey & 0xFF);

        // The material key carries the big radius above the atlas key (16 and up) - the second game's
        // mark sits above both.
        int liMaterialKey = (liKey & ~Uw2AtlasKey) | (liBigRadius << 16) | (liKey & Uw2AtlasKey);

        if (!mOAtlasCache.TryGetValue(liKey, out mOAtlas))
        {
            mOAtlas = pFBuild();
            mOAtlasCache[liKey] = mOAtlas;
        }

        if (mOAtlas == null || mOAtlas.Texture == null)
            return false;

        Material lOMaterial;

        if (!mOMaterialCache.TryGetValue(liMaterialKey, out lOMaterial))
        {
            Material lOSource = mOAtlas.IsTranslucent && pOTranslucentTemplate != null ? pOTranslucentTemplate : pOTemplate;

            if (lOSource == null)
                return false;

            lOMaterial = new Material(lOSource);
            lOMaterial.name = "UW Creature " + lsName;
            lOMaterial.mainTexture = mOAtlas.Texture;

            // Its own index atlas for Remastered's hallucination and ghosts (UWHallucination.hlsl) -
            // the template carries the object atlas's.
            lOMaterial.SetTexture(UWShaderIds.IndexTex, mOAtlas.IndexTexture != null ? mOAtlas.IndexTexture : Texture2D.blackTexture);

            // The creature's own tile does not cover it, only what is nearer (see UWOwnTile). First
            // built for the lurker, whose image hangs twelve rows under the water; since
            // 2026-09-17 for every creature (per user: Drog's feet sank into the floor), and since
            // 2026-09-22 with the walls and the ceiling as well (per user: a goblin attacking at a
            // wall had an arm in it).
            UWOwnTile.Enable(lOMaterial);

            // A BIG OBJECT'S RADIUS, as the original's object sorting reads it (per user,
            // 2026-09-28: the draw order of the original) - see UWShaderIds.BigRadius.
            if (lOMaterial.HasProperty(UWShaderIds.BigRadius))
                lOMaterial.SetFloat(UWShaderIds.BigRadius, liBigRadius);

            mOMaterialCache[liMaterialKey] = lOMaterial;
        }

        mOFilter = GetComponent<MeshFilter>();
        mORenderer = GetComponent<MeshRenderer>();

        if (mOFilter == null || mORenderer == null)
            return false;

        mORenderer.sharedMaterial = lOMaterial;

        // The body's box so far comes from the static object sprite (usually 16x16) and is
        // far too small for a creature - a goblin is 68x58. It follows the largest frame of
        // the animation so it does not jump on frame changes, and is square in plan so the
        // creature can be hit from any direction.
        UWPickTarget lOPick = GetComponent<UWPickTarget>();

        if (lOPick != null && lOPick.IsBox && mOAtlas.MaxSize.x > 0 && mOAtlas.MaxSize.y > 0)
        {
            // The second game's pictures are drawn smaller (fBuildMesh).
            float lfScale = mONpcUw2 != null ? UWCritterArtUw2.CreaturePixelScale : 1f;
            float lfWidth = mOAtlas.MaxSize.x * lfScale;
            float lfHeight = mOAtlas.MaxSize.y * lfScale;

            lOPick.SetBox(new Vector3(0f, lfHeight * 0.5f, 0f), new Vector3(lfWidth, lfHeight, lfWidth));
        }

        return true;
    }

    /// <summary>The first game's creature after its atlas is in place: the animation its record
    /// holds, else its standing picture.</summary>
    private void fShowStoredOrStanding()
    {
        // THE CREATURE'S OWN ANIMATION WINS over a standing picture: the record carries the
        // animation and frame a save was written in, and the original shows exactly that from
        // the first frame. This component is added AFTER UWCritter (UWObjectSpawner), so the
        // creature could not hand it over earlier - it is fetched here.
        if (miAnimation < 0 && mOCritter != null)
        {
            int liStoredAnimation;
            int liStoredFrame;

            if (mOCritter.TryGetStoredPicture(out liStoredAnimation, out liStoredFrame))
            {
                miAnimation = liStoredAnimation;
                miFrame = liStoredFrame;
            }
        }

        if (miAnimation >= 0)
            fApply();

        // Otherwise the creature stands until the brain's first Motion.
        if (miCurrentSlot < 0)
            fSetSlot(UWCritterAnimations.SlotIdleFirstDirection + fGetViewDirection(), 0);

        // THE VOID CREATURES (lightning, eye, skull) have no standing pages - page 0 is
        // empty for them, and without a slot they would stay invisible (per user, 2026-09-14).
        // Their motion lies in the front idle image, which loops for them.
        if (miCurrentSlot < 0)
            fSetSlot(UWCritterAnimations.SlotIdleFirstDirection + FrontViewDirection, 0);

        if (miCurrentSlot < 0)
            fSetSlot(UWCritterAnimations.SlotCombatIdle, 0);
    }

    /// <summary>How many creature atlases have been built so far. The palette renderer
    /// uses it to detect that a KIND has been added and its colour atlas ->
    /// index atlas mapping is stale (see UWPaletteRenderPath).</summary>
    public static int AtlasCount
    {
        get { return mOAtlasCache.Count; }
    }

    /// <summary>
    /// Enters, for every creature texture built so far, its index version - for the
    /// palette renderer, see UWPaletteRenderPath.
    /// </summary>
    public static void CollectIndexTextures(System.Collections.Generic.Dictionary<Texture, Texture> pOInto)
    {
        if (pOInto == null)
            return;

        foreach (UWCritterAtlas lOAtlas in mOAtlasCache.Values)
        {
            if (lOAtlas != null && lOAtlas.Texture != null && lOAtlas.IndexTexture != null)
                pOInto[lOAtlas.Texture] = lOAtlas.IndexTexture;
        }
    }

    /// <summary>Clears the shared caches. Needed when the data set changes,
    /// otherwise creatures would show the images of the previous installation.</summary>
    public static void ClearCaches()
    {
        mOAtlasCache.Clear();
        mOMaterialCache.Clear();
    }

    private void Awake()
    {
        mOCritter = GetComponent<UWCritter>();
        mODamageable = GetComponent<UWDamageable>();
    }

    // ------------------------------------------------- The pictures the pointer picks by

    private static readonly List<UWCritterAnimator> msLive = new List<UWCritterAnimator>();

    /// <summary>
    /// The creatures' pictures in the world, for the pointer (UWWorldPicker, decision D14 of cleanup plan 2,
    /// 2026-12-02): a creature is picked where its current frame is drawn, and its body's box is far narrower
    /// than its picture. Kept by OnEnable and OnDisable.
    /// </summary>
    public static IReadOnlyList<UWCritterAnimator> Live => msLive;

    private UWPickTarget mOBody;

    private UWEntityInfo mOEntity;

    /// <summary>The body on the same object (the sprite's box, UWObjectSpawner).</summary>
    public UWPickTarget Body => mOBody != null ? mOBody : (mOBody = GetComponent<UWPickTarget>());

    public UWEntityInfo Entity => mOEntity != null ? mOEntity : (mOEntity = GetComponent<UWEntityInfo>());

    /// <summary>A frame is on the quad and the renderer draws it (the second game hides a sequence without a
    /// picture in a view).</summary>
    public bool IsShown => mOFilter != null && mOFilter.sharedMesh != null && mORenderer != null && mORenderer.enabled;

    private void OnEnable()
    {
        if (!msLive.Contains(this))
            msLive.Add(this);
    }

    private void OnDisable()
    {
        msLive.Remove(this);
    }

    /// <summary>The brain's Motion: this slot at this frame until the next update
    /// (deviation 20). The direction pages are chosen in Update by the view.</summary>
    public void ShowMotion(int piAnimation, int piFrame)
    {
        // The second game's picture follows the record (fApplyUw2).
        if (mONpcUw2 != null)
            return;

        miAnimation = piAnimation;
        miFrame = piFrame;

        fApply();
    }

    private void Update()
    {
        if (mOAtlas == null || mOFilter == null)
            return;

        if (mONpcUw2 != null)
        {
            fApplyUw2();

            return;
        }

        // A creature without a brain (the void creatures) loops the pictures of its slot on
        // the standing cadence; everything else shows exactly what the brain said.
        if (mOCritter == null)
        {
            fLoopWithoutBrain();

            return;
        }

        fApply();
    }

    private void fLoopWithoutBrain()
    {
        if (UWSessionPlayer.IsTimeFrozen || mOCurrentFrames == null || mOCurrentFrames.Length == 0
            || Time.time < mfNextVoidFrameTime)
            return;

        mfNextVoidFrameTime = Time.time + VoidFrameSeconds;

        // Without a brain a dead creature still shows its death pictures once.
        if (mODamageable != null && mODamageable.IsDestroyed && miCurrentSlot != UWCritterAnimations.SlotDeath)
        {
            fSetSlot(UWCritterAnimations.SlotDeath, 0);

            return;
        }

        // The last death picture stays. Until cleanup step 4.12 (2026-10-19) this also raised a
        // DeathFinished flag, like the brain's frame 3 through UWCritter.CompleteDeath, which
        // UWCritterRemains polled every frame; the actor's death machine ends a death now.
        if (miCurrentSlot == UWCritterAnimations.SlotDeath && miFrameInSegment >= mOCurrentFrames.Length - 1)
            return;

        miFrameInSegment = (miFrameInSegment + 1) % mOCurrentFrames.Length;
        fShowFrame(mOCurrentFrames[miFrameInSegment]);
    }

    /// <summary>Direction 4, i.e. slot 0x24, is "facing the viewer" - see
    /// UWCritterAnimations.SlotIdleFirstDirection and fGetViewDirection.</summary>
    private const int FrontViewDirection = 4;

    /// <summary>The atlas slot and frame for the brain's animation and the current view.</summary>
    private void fApply()
    {
        if (mOAtlas == null || mOFilter == null)
            return;

        if (miAnimation < 0)
        {
            // UNTIL THE BRAIN'S FIRST MOTION the creature shows its standing picture, and that
            // picture has to follow the facing. The atlas is built before UWCritter.Initialise
            // has made the record, so the first choice was made with facing 0 - north - and
            // nothing corrected it while the brain had not spoken yet (per user, 2026-09-20: a
            // freshly loaded reaper looked north where the original has it face the player).
            int liStanding = UWCritterAnimations.SlotIdleFirstDirection + fGetViewDirection();

            if (liStanding != miCurrentSlot)
                fSetSlot(liStanding, 0);

            return;
        }

        // THE SLOT AS THE ORIGINAL'S RENDERER PICKS IT (UWCritterAnimations.GetSlot, read
        // 2026-10-06): the combat, ranged, spell and back-off pages relate to the viewer and are
        // shown from the front and the two front diagonals; from the sides and behind the
        // standing picture of that view (per user on the original, 2026-09-08 and 2026-09-27: a
        // creature fighting another one shows its side or back). Until 2026-10-06 the port showed
        // them from straight in front only, so a creature backing off or side-stepping seen half
        // from the side glided along with its standing picture. Dying from every side.
        int liWanted = UWCritterAnimations.GetSlot(miAnimation, fGetViewDirection());

        if (liWanted != miCurrentSlot)
        {
            // A SLOT THE CREATURE DOES NOT HAVE MUST NOT LEAVE THE OLD PICTURE STANDING when
            // that picture points somewhere else entirely. A reaper has no walking and no
            // back-off pages, and the original stores exactly that state next to the player
            // (save written by the original, 2026-09-20: goal 5, animation 0x07, facing 6,
            // moving heading east, speed 2) while showing a picture that looks at the player.
            // Our fallback "keep the current frames" then kept the standing picture of the
            // compass direction, so the reaper looked west past the player (per user).
            if (!fSetSlot(liWanted, miFrame) && fIsTowardsTarget(miAnimation))
                fSetSlot(UWCritterAnimations.SlotCombatIdle, miFrame);

            return;
        }

        fShowFrameOfSegment(miFrame);
    }

    /// <summary>
    /// Which of the eight direction images the viewer sees (slot 0x20 from behind, 0x24 from
    /// the front): the original's rule, the creature's facing against the CAMERA'S YAW in 32nds
    /// with its uneven table (UWCritterAnimations.GetViewDirection, read 2026-10-06). Until then
    /// the port took the line from the creature to the camera and even 45-degree sectors.
    /// </summary>
    private int fGetViewDirection()
    {
        // THE VIEWPOINT, not the player: during a detached camera the
        // creature must show the side that matches THAT view (see UWViewpoint.Current).
        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera != null && mONpcUw2 != null)
            return UWCritterAnimations.GetViewDirection(mONpcUw2.Heading, UWHeadings.DegreesToAngleUnits(lOCamera.transform.eulerAngles.y));

        if (lOCamera == null || mOCritter == null)
            return FrontViewDirection;

        // The yaw in the original's 65536 units ROUNDED, as the player's movement reads it
        // (UWPlayerMovement.fTransformYawToAngle): the transform gives 44.99998 for 45 degrees,
        // and a floor made that 8191 - one unit short of the eighth. The view table only needs
        // the 32nd (yaw >> 11), so the switch from the floor is harmless but not identical.
        // Decision 24 of the cleanup plan (2026-10-12).
        int liCameraYaw = UWHeadings.DegreesToAngleUnits(lOCamera.transform.eulerAngles.y);
        int liFacing = UWHeadings.DegreesToEighth(mOCritter.FacingDegrees);

        return UWCritterAnimations.GetViewDirection(liFacing, liCameraYaw);
    }

    /// <summary>
    /// Do this animation's pictures face the TARGET rather than a compass direction? The
    /// combat pages 0 to 3 and the back-off page 7 do (deviation 21); standing and walking do
    /// not. A creature without pictures for one of these falls back to the combat page, which
    /// every fighting creature has, instead of keeping a stale compass picture.
    /// </summary>
    private static bool fIsTowardsTarget(int piAnimation)
    {
        return piAnimation == UWCritterBrain.AnimBackOff
            || (piAnimation >= UWCritterAnimations.SlotCombatIdle
                && piAnimation <= UWCritterAnimations.SlotAttackThrust);
    }

    /// <summary>Puts the pictures of this slot on the creature; false when it has none.</summary>
    private bool fSetSlot(int piSlot, int piFrame)
    {
        int[] lOFrames = mOAtlas.GetFramesForSlot(piSlot);

        // Unused slots do occur - a creature without frames for one then keeps
        // its current ones instead of vanishing.
        if (lOFrames == null || lOFrames.Length == 0)
            return false;

        miCurrentSlot = piSlot;
        mOCurrentFrames = lOFrames;
        miFrameInSegment = -1;

        fShowFrameOfSegment(piFrame);

        return true;
    }

    /// <summary>The brain's frame within the current segment. A segment shorter than the
    /// brain's count loops (the walk's 0..3 over fewer pictures), the death pictures stay on
    /// their last one.</summary>
    private void fShowFrameOfSegment(int piFrame)
    {
        if (mOCurrentFrames == null || mOCurrentFrames.Length == 0)
            return;

        int liLength = mOCurrentFrames.Length;
        int liFrame = miCurrentSlot == UWCritterAnimations.SlotDeath
            ? Mathf.Min(Mathf.Max(0, piFrame), liLength - 1)
            : ((piFrame % liLength) + liLength) % liLength;

        if (liFrame == miFrameInSegment)
            return;

        miFrameInSegment = liFrame;
        fShowFrame(mOCurrentFrames[liFrame]);
    }

    private void fShowFrame(int piFrame)
    {
        if (piFrame < 0 || mOAtlas.Sizes == null || piFrame >= mOAtlas.Sizes.Length)
            return;

        Mesh lOMesh;

        if (!mOMeshCache.TryGetValue(piFrame, out lOMesh))
        {
            lOMesh = fBuildMesh(piFrame);
            mOMeshCache[piFrame] = lOMesh;
        }

        if (lOMesh != null)
            mOFilter.sharedMesh = lOMesh;
    }

    /// <summary>
    /// A quad at original size. Horizontally it hangs from the image's hotspot, which lies
    /// at the feet - so the figure stays at the same spot on frame changes instead of
    /// jumping, even though the frames differ in size. Vertically it hangs from the hotspot
    /// as well: the rows below it lie under the creature's ground point - for the lurker the
    /// part below the waterline, which is why only the head and the humps look out of the
    /// water (comparison shot from the original, per user, 2026-09-16). Scaled taller than one
    /// unit per pixel around the ground point (UWSettings.CritterSpriteHeightScale; Drog
    /// looked squashed next to the original, per user with screenshots, 2026-09-17).
    /// </summary>
    private Mesh fBuildMesh(int piFrame)
    {
        Vector2Int lOSize = mOAtlas.Sizes[piFrame];

        if (lOSize.x <= 0 || lOSize.y <= 0)
            return null;

        Vector2Int lOHotspot = mOAtlas.Hotspots[piFrame];
        Rect lOUv = mOAtlas.UvRects[piFrame];

        UWSettings lOSettings = UWSettings.Instance;
        float lfHeightScale = lOSettings != null ? lOSettings.CritterSpriteHeightScale : 1f;

        // The second game draws its creatures smaller and square: three quarters of an object's pixel
        // both ways (UWCritterArtUw2.CreaturePixelScale), not the first game's 4:5.
        float lfWidthScale = 1f;

        if (mONpcUw2 != null)
        {
            lfWidthScale = UWCritterArtUw2.CreaturePixelScale;
            lfHeightScale = UWCritterArtUw2.CreaturePixelScale;
        }

        float lfLeft = -lOHotspot.x * lfWidthScale;
        float lfRight = (lOSize.x - lOHotspot.x) * lfWidthScale;

        float lfBottom = -(lOSize.y - lOHotspot.y) * lfHeightScale;
        float lfTop = lOHotspot.y * lfHeightScale;

        Mesh lOMesh = new Mesh();
        lOMesh.name = "UWCreatureFrame " + piFrame;

        lOMesh.vertices = new Vector3[]
        {
            new Vector3(lfLeft, lfBottom, 0f),
            new Vector3(lfRight, lfBottom, 0f),
            new Vector3(lfRight, lfTop, 0f),
            new Vector3(lfLeft, lfTop, 0f)
        };

        lOMesh.uv = new Vector2[]
        {
            new Vector2(lOUv.xMin, lOUv.yMin),
            new Vector2(lOUv.xMax, lOUv.yMin),
            new Vector2(lOUv.xMax, lOUv.yMax),
            new Vector2(lOUv.xMin, lOUv.yMax)
        };

        lOMesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
        lOMesh.normals = new Vector3[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        lOMesh.RecalculateBounds();

        return lOMesh;
    }

    private static FilterMode fGetFilterMode()
    {
        return UWSettings.Instance != null ? UWSettings.Instance.TextureFilterMode : FilterMode.Point;
    }
}
