using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Draws a creature as an animated image instead of a static sprite.
    ///
    /// The images live in the "crit" folder (see UWCritterAnimations): per creature an
    /// animation number and an auxiliary palette, and within them slots for the individual
    /// movements. This class has NO TIMER OF ITS OWN: the creature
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
    public class UWCritterAnimator : UWSceneBehaviour
    {
        /// <summary>Atlases and materials apply to all creatures of the same kind and
        /// are built only once. The key is animation number and auxiliary palette.</summary>
        private static readonly Dictionary<int, UWCritterAtlas> s_atlasCache = new Dictionary<int, UWCritterAtlas>();

        private static readonly Dictionary<int, Material> s_materialCache = new Dictionary<int, Material>();

        /// <summary>The cadence of a creature without a brain (the void creatures): the standing
        /// interval of 6 slots at 16 PIT ticks of 1/256 s.</summary>
        private const float VoidFrameSeconds = 6f * 16f / 256f;

        private UWCritter _critter;
        private UWDamageable _damageable;
        private MeshFilter _filter;
        private MeshRenderer _renderer;

        private UWCritterAtlas _atlas;
        private readonly Dictionary<int, Mesh> _meshCache = new Dictionary<int, Mesh>();

        private int[] _currentFrames;
        private int _currentSlot = -1;
        private int _frameInSegment;

        /// <summary>Which slot and which frame within it are showing - for the F1 overlay, so a
        /// misplaced image can be traced back to its frame.</summary>
        public int CurrentSlot => _currentSlot;

        public int CurrentFrameInSegment => _frameInSegment;

        /// <summary>The brain's animation slot (the original's numbering) and frame, as the last
        /// Motion set them; -1 before the first update.</summary>
        private int _animation = -1;

        private int _frame;

        private float _nextVoidFrameTime;

        /// <summary>A big object's radius in eighths of a tile - COMOBJ byte 1 bits 0-2 when bit 3 (in
        /// our table IsAnimated) marks it big - or 0; see UWShaderIds.BigRadius.</summary>
        private static int GetBigRadius(DataImport data, int objectId)
        {
            UWCommonObjectProperties.Entry entry;

            if (data.GameData.CommonObjectProperties == null || !data.GameData.CommonObjectProperties.TryGet(objectId, out entry)
                || !entry.IsAnimated)
                return 0;

            return entry.Radius;
        }

        // ------------------------------------------------- The second game (UW2 plan phase 2 step 3)

        /// <summary>The second game's creature record, whose stored sequence and frame it shows; null for
        /// the first game's.</summary>
        private UWNpc _npcUw2;

        /// <summary>The atlas key's mark for the second game's maps (their numbers would meet the first
        /// game's animations).</summary>
        private const int Uw2AtlasKey = 1 << 24;

        /// <summary>
        /// A CREATURE OF THE SECOND GAME, STANDING: the atlas of its
        /// critter map in its palette (UWCritterAtlasBuilder.BuildUw2; AS.AN's, palette 3 at the stone
        /// goal), and the picture its record holds - the stored sequence and frame in the view of the
        /// camera, as do_uwcrit draws it (UWCritterArtUw2.PictureFor). A sequence
        /// without a picture in a view is not drawn, as the original skips a 0xFF.
        /// </summary>
        public void InitialiseUw2(DataImport data, UWNpc npc, Material template, Material translucentTemplate)
        {
            UWCritterArtUw2 art = data != null && data.GameData != null ? data.GameData.CritterArtUw2 : null;

            if (art == null || !art.IsLoaded || npc == null)
                return;

            int type = npc.ID - UWCritterAnimations.NpcFirstObjectId;
            int map = art.MapOf(type);

            if (map == UWCritterArtUw2.NoMap)
                return;

            _npcUw2 = npc;
            _dataUw2 = data;
            _templateUw2 = template;
            _translucentTemplateUw2 = translucentTemplate;
            _mapUw2 = map;
            _paletteUw2 = -1;

            if (TakePaletteUw2() && _atlas != null && _filter != null)
                ApplyUw2();
        }

        private DataImport _dataUw2;

        private Material _templateUw2;

        private Material _translucentTemplateUw2;

        private int _mapUw2;

        /// <summary>The palette the atlas in use was built in; -1 before the first.</summary>
        private int _paletteUw2 = -1;

        /// <summary>
        /// THE PALETTE BY THE GOAL: Paralyze draws the creature grey in the
        /// original. do_uwcrit takes palette 3 while OBJ_GOAL is 15 (uw2 3d/DRAWOBJ.C, asked at every
        /// draw), so the goal is read from the record each frame and the atlas changes when the palette does - when a
        /// spell holds the creature and when it lets go. False when there is nothing to show.
        /// </summary>
        private bool TakePaletteUw2()
        {
            UWCritterArtUw2 art = _dataUw2 != null && _dataUw2.GameData != null ? _dataUw2.GameData.CritterArtUw2 : null;

            if (art == null || _npcUw2 == null)
                return false;

            int palette = art.DrawPaletteOf(_npcUw2.ID - UWCritterAnimations.NpcFirstObjectId, UWCritterArtUw2.GoalOf(_npcUw2));

            if (palette == _paletteUw2)
                return true;

            int map = _mapUw2;
            DataImport data = _dataUw2;
            bool change = _paletteUw2 >= 0;

            _paletteUw2 = palette;

            bool shown = InitialiseWith(data, _npcUw2.ID, (map << 8) | palette | Uw2AtlasKey,
                () => UWCritterAtlasBuilder.BuildUw2(data, map, palette, GetFilterMode(), Scene.LevelArt.SpriteScalePasses), _templateUw2, _translucentTemplateUw2);

            if (change)
            {
                Debug.Log("[Critter] " + name + " drawn in palette " + palette + " (goal " + UWCritterArtUw2.GoalOf(_npcUw2) + ").");

                // The new colour material onto the render path in force: the palette path swaps it for its own
                // (UWPaletteRenderPath.OnObjectSpawned), as for anything made after the level.
                UWRenderPathHost paths = Scene.RenderPaths;

                if (shown && paths != null)
                    paths.OnObjectSpawned(gameObject);
            }

            return shown;
        }

        /// <summary>The stored picture in the camera's view (see InitialiseUw2).</summary>
        private void ApplyUw2()
        {
            if (!TakePaletteUw2() || _atlas == null)
                return;

            int view = GetViewDirection();
            int slot = UWCritterAtlasBuilder.Uw2Slot(UWCritterArtUw2.SequenceOf(_npcUw2), view);
            int[] frames = _atlas.GetFramesForSlot(slot);
            int step = UWCritterArtUw2.FrameOf(_npcUw2);

            // A sequence is as long as its map says, the brain's frames count on: it comes round.
            if (frames != null && frames.Length > 0 && _critter != null)
                step %= frames.Length;

            if (frames == null || step >= frames.Length)
            {
                _renderer.enabled = false;

                return;
            }

            _renderer.enabled = true;
            _currentSlot = slot;
            _currentFrames = frames;
            _frameInSegment = step;
            ShowFrame(frames[step]);
        }

        public void Initialise(DataImport data, int objectId, Material template, Material translucentTemplate)
        {
            if (data == null || data.GameData.CritterAnimations == null || !data.GameData.CritterAnimations.IsLoaded)
                return;

            int animation = data.GameData.CritterAnimations.GetAnimationForObject(objectId);

            if (animation < 0)
                return;

            int auxPalette = data.GameData.CritterAnimations.GetAuxPaletteForObject(objectId);

            if (!InitialiseWith(data, objectId, (animation << 8) | auxPalette,
                    () => UWCritterAtlasBuilder.Build(data, animation, auxPalette, GetFilterMode(), Scene.LevelArt.SpriteScalePasses), template, translucentTemplate))
                return;

            // The first game's creature: its stored animation, else standing (below).
            ShowStoredOrStanding();
        }

        /// <summary>The atlas and material of a creature, both games: the atlas from the cache or built,
        /// the material from the cache or made from the template; false when there is nothing to show.</summary>
        private bool InitialiseWith(DataImport data, int objectId, int key, System.Func<UWCritterAtlas> build,
            Material template, Material translucentTemplate)
        {
            int bigRadius = GetBigRadius(data, objectId);
            int atlasKey = key;
            string atlasName = (key & Uw2AtlasKey) != 0 ? "UW2 map " + ((key >> 8) & 0xFF) + "/" + (key & 0xFF) : (key >> 8) + "/" + (key & 0xFF);

            // The material key carries the big radius above the atlas key (16 and up) - the second game's
            // mark sits above both.
            int materialKey = (atlasKey & ~Uw2AtlasKey) | (bigRadius << 16) | (atlasKey & Uw2AtlasKey);

            if (!s_atlasCache.TryGetValue(atlasKey, out _atlas))
            {
                _atlas = build();
                s_atlasCache[atlasKey] = _atlas;
            }

            if (_atlas == null || _atlas.Texture == null)
                return false;

            Material material;

            if (!s_materialCache.TryGetValue(materialKey, out material))
            {
                Material source = _atlas.IsTranslucent && translucentTemplate != null ? translucentTemplate : template;

                if (source == null)
                    return false;

                material = new Material(source);
                material.name = "UW Creature " + atlasName;
                material.mainTexture = _atlas.Texture;

                // Its own index atlas for Remastered's hallucination and ghosts (UWHallucination.hlsl) -
                // the template carries the object atlas's.
                material.SetTexture(UWShaderIds.IndexTex, _atlas.IndexTexture != null ? _atlas.IndexTexture : Texture2D.blackTexture);

                // The creature's own tile does not cover it, only what is nearer (see UWOwnTile). Built for the lurker, whose
                // image hangs twelve rows under the water; it serves every creature (Drog's feet would sink into the floor
                // otherwise), and the walls and the ceiling as well (a goblin attacking at a wall would have an arm in it).
                UWOwnTile.Enable(material);

                // A BIG OBJECT'S RADIUS, as the original's object sorting reads it (the draw order of the original) - see
                // UWShaderIds.BigRadius.
                if (material.HasProperty(UWShaderIds.BigRadius))
                    material.SetFloat(UWShaderIds.BigRadius, bigRadius);

                s_materialCache[materialKey] = material;
            }

            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();

            if (_filter == null || _renderer == null)
                return false;

            _renderer.sharedMaterial = material;

            // The body's box so far comes from the static object sprite (usually 16x16) and is
            // far too small for a creature - a goblin is 68x58. It follows the largest frame of
            // the animation so it does not jump on frame changes, and is square in plan so the
            // creature can be hit from any direction.
            UWPickTarget pick = GetComponent<UWPickTarget>();

            if (pick != null && pick.IsBox && _atlas.MaxSize.x > 0 && _atlas.MaxSize.y > 0)
            {
                // The second game's pictures are drawn smaller (BuildMesh).
                float scale = _npcUw2 != null ? UWCritterArtUw2.CreaturePixelScale : 1f;
                float width = _atlas.MaxSize.x * scale;
                float height = _atlas.MaxSize.y * scale;

                pick.SetBox(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, width));
            }

            return true;
        }

        /// <summary>The first game's creature after its atlas is in place: the animation its record
        /// holds, else its standing picture.</summary>
        private void ShowStoredOrStanding()
        {
            // THE CREATURE'S OWN ANIMATION WINS over a standing picture: the record carries the
            // animation and frame a save was written in, and the original shows exactly that from
            // the first frame. This component is added AFTER UWCritter (UWObjectSpawner), so the
            // creature could not hand it over earlier - it is fetched here.
            if (_animation < 0 && _critter != null)
            {
                int storedAnimation;
                int storedFrame;

                if (_critter.TryGetStoredPicture(out storedAnimation, out storedFrame))
                {
                    _animation = storedAnimation;
                    _frame = storedFrame;
                }
            }

            if (_animation >= 0)
                Apply();

            // Otherwise the creature stands until the brain's first Motion.
            if (_currentSlot < 0)
                SetSlot(UWCritterAnimations.SlotIdleFirstDirection + GetViewDirection(), 0);

            // THE VOID CREATURES (lightning, eye, skull) have no standing pages - page 0 is
            // empty for them, and without a slot they would stay invisible.
            // Their motion lies in the front idle image, which loops for them.
            if (_currentSlot < 0)
                SetSlot(UWCritterAnimations.SlotIdleFirstDirection + FrontViewDirection, 0);

            if (_currentSlot < 0)
                SetSlot(UWCritterAnimations.SlotCombatIdle, 0);
        }

        /// <summary>How many creature atlases have been built so far. The palette renderer
        /// uses it to detect that a KIND has been added and its colour atlas ->
        /// index atlas mapping is stale (see UWPaletteRenderPath).</summary>
        public static int AtlasCount
        {
            get { return s_atlasCache.Count; }
        }

        /// <summary>
        /// Enters, for every creature texture built so far, its index version - for the
        /// palette renderer, see UWPaletteRenderPath.
        /// </summary>
        public static void CollectIndexTextures(System.Collections.Generic.Dictionary<Texture, Texture> into)
        {
            if (into == null)
                return;

            foreach (UWCritterAtlas atlas in s_atlasCache.Values)
            {
                if (atlas != null && atlas.Texture != null && atlas.IndexTexture != null)
                    into[atlas.Texture] = atlas.IndexTexture;
            }
        }

        /// <summary>Clears the shared caches. Needed when the data set changes,
        /// otherwise creatures would show the images of the previous installation.</summary>
        public static void ClearCaches()
        {
            s_atlasCache.Clear();
            s_materialCache.Clear();
        }

        private void Awake()
        {
            _critter = GetComponent<UWCritter>();
            _damageable = GetComponent<UWDamageable>();
        }

        // ------------------------------------------------- The pictures the pointer picks by

        private static readonly List<UWCritterAnimator> s_live = new List<UWCritterAnimator>();

        /// <summary>
        /// The creatures' pictures in the world, for the pointer (UWWorldPicker): a creature is picked where its current frame
        /// is drawn, and its body's box is far narrower than its picture. Kept by OnEnable and OnDisable.
        /// </summary>
        public static IReadOnlyList<UWCritterAnimator> Live => s_live;

        private UWPickTarget _body;

        private UWEntityInfo _entity;

        /// <summary>The body on the same object (the sprite's box, UWObjectSpawner).</summary>
        public UWPickTarget Body => _body != null ? _body : (_body = GetComponent<UWPickTarget>());

        public UWEntityInfo Entity => _entity != null ? _entity : (_entity = GetComponent<UWEntityInfo>());

        /// <summary>A frame is on the quad and the renderer draws it (the second game hides a sequence without a
        /// picture in a view).</summary>
        public bool IsShown => _filter != null && _filter.sharedMesh != null && _renderer != null && _renderer.enabled;

        private void OnEnable()
        {
            if (!s_live.Contains(this))
                s_live.Add(this);
        }

        private void OnDisable()
        {
            s_live.Remove(this);
        }

        /// <summary>The brain's Motion: this slot at this frame until the next update
        /// (deviation 20). The direction pages are chosen in Update by the view.</summary>
        public void ShowMotion(int animation, int frame)
        {
            // The second game's picture follows the record (ApplyUw2).
            if (_npcUw2 != null)
                return;

            _animation = animation;
            _frame = frame;

            Apply();
        }

        private void Update()
        {
            if (_atlas == null || _filter == null)
                return;

            if (_npcUw2 != null)
            {
                ApplyUw2();

                return;
            }

            // A creature without a brain (the void creatures) loops the pictures of its slot on
            // the standing cadence; everything else shows exactly what the brain said.
            if (_critter == null)
            {
                LoopWithoutBrain();

                return;
            }

            Apply();
        }

        private void LoopWithoutBrain()
        {
            if (Scene.Session.PlayerState.IsTimeFrozen || _currentFrames == null || _currentFrames.Length == 0
                || Time.time < _nextVoidFrameTime)
                return;

            _nextVoidFrameTime = Time.time + VoidFrameSeconds;

            // Without a brain a dead creature still shows its death pictures once.
            if (_damageable != null && _damageable.IsDestroyed && _currentSlot != UWCritterAnimations.SlotDeath)
            {
                SetSlot(UWCritterAnimations.SlotDeath, 0);

                return;
            }

            // The last death picture stays. The actor's death machine ends a death (the brain's frame 3, through
            // UWCritter.CompleteDeath).
            if (_currentSlot == UWCritterAnimations.SlotDeath && _frameInSegment >= _currentFrames.Length - 1)
                return;

            _frameInSegment = (_frameInSegment + 1) % _currentFrames.Length;
            ShowFrame(_currentFrames[_frameInSegment]);
        }

        /// <summary>Direction 4, i.e. slot 0x24, is "facing the viewer" - see
        /// UWCritterAnimations.SlotIdleFirstDirection and GetViewDirection.</summary>
        private const int FrontViewDirection = 4;

        /// <summary>The atlas slot and frame for the brain's animation and the current view.</summary>
        private void Apply()
        {
            if (_atlas == null || _filter == null)
                return;

            if (_animation < 0)
            {
                // UNTIL THE BRAIN'S FIRST MOTION the creature shows its standing picture, and that
                // picture has to follow the facing. The atlas is built before UWCritter.Initialise
                // has made the record, so the first choice is made with facing 0 - north - and
                // nothing else corrects it while the brain has not spoken yet (a freshly loaded reaper has to
                // face the player, as in the original).
                int standing = UWCritterAnimations.SlotIdleFirstDirection + GetViewDirection();

                if (standing != _currentSlot)
                    SetSlot(standing, 0);

                return;
            }

            // THE SLOT AS THE ORIGINAL'S RENDERER PICKS IT (UWCritterAnimations.GetSlot): the combat, ranged, spell and
            // back-off pages relate to the viewer and are shown from the front and the two front diagonals; from the sides and
            // behind the standing picture of that view (a creature fighting another one shows its side or back). Dying from
            // every side.
            int wanted = UWCritterAnimations.GetSlot(_animation, GetViewDirection());

            if (wanted != _currentSlot)
            {
                // A SLOT THE CREATURE DOES NOT HAVE MUST NOT LEAVE THE OLD PICTURE STANDING when
                // that picture points somewhere else entirely. A reaper has no walking and no
                // back-off pages, and the original stores exactly that state next to the player
                // (goal 5, animation 0x07, facing 6, moving heading east, speed 2) while showing a
                // picture that looks at the player. The fallback "keep the current frames" would keep the standing picture of
                // the compass direction, so the reaper would look west past the player.
                if (!SetSlot(wanted, _frame) && IsTowardsTarget(_animation))
                    SetSlot(UWCritterAnimations.SlotCombatIdle, _frame);

                return;
            }

            ShowFrameOfSegment(_frame);
        }

        /// <summary>
        /// Which of the eight direction images the viewer sees (slot 0x20 from behind, 0x24 from
        /// the front): the original's rule, the creature's facing against the CAMERA'S YAW in 32nds
        /// with its uneven table (UWCritterAnimations.GetViewDirection), not the line from the creature to the camera with
        /// even 45-degree sectors.
        /// </summary>
        private int GetViewDirection()
        {
            // THE VIEWPOINT, not the player: during a detached camera the
            // creature must show the side that matches THAT view (see UWSceneObjects.ViewCamera).
            Camera camera = Scene.ViewCamera;

            if (camera != null && _npcUw2 != null)
                return UWCritterAnimations.GetViewDirection(_npcUw2.Heading, UWHeadings.DegreesToAngleUnits(camera.transform.eulerAngles.y));

            if (camera == null || _critter == null)
                return FrontViewDirection;

            // The yaw in the original's 65536 units ROUNDED, as the player's movement reads it
            // (UWPlayerMovement.TransformYawToAngle): the transform gives 44.99998 for 45 degrees,
            // and a floor would make that 8191 - one unit short of the eighth. The view table only needs
            // the 32nd (yaw >> 11), so the switch from the floor is harmless but not identical.
            int cameraYaw = UWHeadings.DegreesToAngleUnits(camera.transform.eulerAngles.y);
            int facing = UWHeadings.DegreesToEighth(_critter.FacingDegrees);

            return UWCritterAnimations.GetViewDirection(facing, cameraYaw);
        }

        /// <summary>
        /// Do this animation's pictures face the TARGET rather than a compass direction? The
        /// combat pages 0 to 3 and the back-off page 7 do (deviation 21); standing and walking do
        /// not. A creature without pictures for one of these falls back to the combat page, which
        /// every fighting creature has, instead of keeping a stale compass picture.
        /// </summary>
        private static bool IsTowardsTarget(int animation)
        {
            return animation == UWCritterBrain.AnimBackOff
                || (animation >= UWCritterAnimations.SlotCombatIdle
                    && animation <= UWCritterAnimations.SlotAttackThrust);
        }

        /// <summary>Puts the pictures of this slot on the creature; false when it has none.</summary>
        private bool SetSlot(int slot, int frame)
        {
            int[] frames = _atlas.GetFramesForSlot(slot);

            // Unused slots do occur - a creature without frames for one then keeps
            // its current ones instead of vanishing.
            if (frames == null || frames.Length == 0)
                return false;

            _currentSlot = slot;
            _currentFrames = frames;
            _frameInSegment = -1;

            ShowFrameOfSegment(frame);

            return true;
        }

        /// <summary>The brain's frame within the current segment. A segment shorter than the
        /// brain's count loops (the walk's 0..3 over fewer pictures), the death pictures stay on
        /// their last one.</summary>
        private void ShowFrameOfSegment(int frame)
        {
            if (_currentFrames == null || _currentFrames.Length == 0)
                return;

            int length = _currentFrames.Length;
            int segmentFrame = _currentSlot == UWCritterAnimations.SlotDeath
                ? Mathf.Min(Mathf.Max(0, frame), length - 1)
                : ((frame % length) + length) % length;

            if (segmentFrame == _frameInSegment)
                return;

            _frameInSegment = segmentFrame;
            ShowFrame(_currentFrames[segmentFrame]);
        }

        private void ShowFrame(int frame)
        {
            if (frame < 0 || _atlas.Sizes == null || frame >= _atlas.Sizes.Length)
                return;

            Mesh mesh;

            if (!_meshCache.TryGetValue(frame, out mesh))
            {
                mesh = BuildMesh(frame);
                _meshCache[frame] = mesh;
            }

            if (mesh != null)
                _filter.sharedMesh = mesh;
        }

        /// <summary>
        /// A quad at original size. Horizontally it hangs from the image's hotspot, which lies
        /// at the feet - so the figure stays at the same spot on frame changes instead of
        /// jumping, even though the frames differ in size. Vertically it hangs from the hotspot
        /// as well: the rows below it lie under the creature's ground point - for the lurker the
        /// part below the waterline, which is why only the head and the humps look out of the
        /// water (as in the original). Scaled taller than one
        /// unit per pixel around the ground point (UWSettings.CritterSpriteHeightScale; Drog
        /// looks squashed next to the original otherwise).
        /// </summary>
        private Mesh BuildMesh(int frame)
        {
            Vector2Int size = _atlas.Sizes[frame];

            if (size.x <= 0 || size.y <= 0)
                return null;

            Vector2Int hotspot = _atlas.Hotspots[frame];
            Rect uv = _atlas.UvRects[frame];

            UWSettings settings = Scene.Tuning;
            float heightScale = settings != null ? settings.CritterSpriteHeightScale : 1f;

            // The second game draws its creatures smaller and square: three quarters of an object's pixel
            // both ways (UWCritterArtUw2.CreaturePixelScale), not the first game's 4:5.
            float widthScale = 1f;

            if (_npcUw2 != null)
            {
                widthScale = UWCritterArtUw2.CreaturePixelScale;
                heightScale = UWCritterArtUw2.CreaturePixelScale;
            }

            float left = -hotspot.x * widthScale;
            float right = (size.x - hotspot.x) * widthScale;

            float bottom = -(size.y - hotspot.y) * heightScale;
            float top = hotspot.y * heightScale;

            Mesh mesh = new Mesh();
            mesh.name = "UWCreatureFrame " + frame;

            mesh.vertices = new Vector3[]
            {
                new Vector3(left, bottom, 0f),
                new Vector3(right, bottom, 0f),
                new Vector3(right, top, 0f),
                new Vector3(left, top, 0f)
            };

            mesh.uv = new Vector2[]
            {
                new Vector2(uv.xMin, uv.yMin),
                new Vector2(uv.xMax, uv.yMin),
                new Vector2(uv.xMax, uv.yMax),
                new Vector2(uv.xMin, uv.yMax)
            };

            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = new Vector3[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.RecalculateBounds();

            return mesh;
        }

        private FilterMode GetFilterMode()
        {
            return Scene.Tuning != null ? Scene.Tuning.TextureFilterMode : FilterMode.Point;
        }
    }
}
