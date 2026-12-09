using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE WORLD (cleanup step 3.1, 2026-10-17): the one Unity implementation of IUWWorld, on the level
/// object beside UWLevelLoader. Phase A answers the data, the level and its tiles, the travel, and
/// hands out the presentation (UWPresentation) and the player as the rules see him (the session's
/// UWSessionAvatar since phase E step E2, 2026-12-04; the Unity side's UWPlayerAvatar until then). The hosts
/// that repeated these members - UWTrapHost, UWSpellHost, UWSleep's host, UWConversationHost,
/// UWShrine's host, UWItemDrag, UWCharacter and the special-death host - delegate here. Since
/// step 3.2 (2026-10-17) it also searches the creatures (FindCreatures, FindCritters) for every
/// host that used to search the scene: the theft and trespass witnesses, the creation trap's
/// crowding, the sleep, Detect Monsters, Tybal's orb, the special deaths and the debug tools. Since
/// step 3.3 (the same day) every blow lands here too (Damage, UWBlow). Since step 3.6 (the same
/// day) it answers what the sleep's, the shrine's and the special deaths' hosts answered - the
/// doors, the removal of an object and the gift to the hand, a found creature's talk, path and
/// place, the level's own time - and those hosts are gone.
///
/// LONG-LIVED: one per level object, for the whole game. What belongs to one firing, one cast or
/// one conversation (the triggering creature, the message channel of a firing, the area targets)
/// stays on the per-call hosts and never moves in here (section 11 of the cleanup plan).
///
/// The presentation is a plain object owned here rather than a component of its own: it keeps no
/// state of its own and only reads scene services (UWScene) on every call, so it needs no lifetime
/// and no place in the scene. The avatar is the session's and asks no scene at all.
/// </summary>
public sealed class UWWorld : MonoBehaviour, IUWWorld
{
    private UWLevelLoader mOLoader;

    private UWSessionAvatar mOPlayer;

    private UWPresentation mOPresentation;

    /// <summary>The world on the loader's object, made when it is missing (as
    /// UWMotionHost.Ensure does); null without a loader.</summary>
    public static UWWorld Of(UWLevelLoader pOLoader)
    {
        if (pOLoader == null)
            return null;

        UWWorld lOWorld = pOLoader.GetComponent<UWWorld>();

        if (lOWorld == null)
            lOWorld = pOLoader.gameObject.AddComponent<UWWorld>();

        return lOWorld;
    }

    /// <summary>The level loader beside this component.</summary>
    public UWLevelLoader Loader
    {
        get
        {
            if (mOLoader == null)
                mOLoader = GetComponent<UWLevelLoader>();

            return mOLoader;
        }
    }

    public DataImport Data => Loader != null ? Loader.UWDataImporter : null;

    /// <summary>The game's session - the one UWLevelLoader made current when it loaded the data;
    /// the one read of UWGameSession.Current for every rule that holds the world.</summary>
    public UWGameSession Session => UWGameSession.Current;

    public UWLevel Level => Loader != null ? Loader.CurrentLevel : null;

    public int LevelIndex => Loader != null ? Loader.CurrentLevelIndex : 0;

    public int LevelCount => Loader != null ? Loader.LevelCount : 0;

    public UWTileQueries Tiles => Loader != null ? Loader.TileQueries : null;

    /// <summary>The world's presentation, its lines going to the scene's Interaction. A host
    /// that carries a message channel of its own takes UWPresentation.For(world, channel).</summary>
    public IUWPresentation Presentation => mOPresentation ?? (mOPresentation = new UWPresentation(this, null, true));

    /// <summary>
    /// THE PLAYER AS THE RULES SEE HIM: the current session's avatar (UWSessionAvatar; THE SWITCH of phase E step E2,
    /// 2026-12-04). Every answer is the session's player's - the motion core's place, heading and state, the vitals,
    /// the worn status, the inventory - and none the scene's. Until this day a Unity object (UWPlayerAvatar) that
    /// asked the scene's movement on every call and, where there was no core, the camera; the two were compared in
    /// every frame of the smoke run for a commit (step E2b) and never differed. Made anew for another session: the
    /// world lives as long as the scene, the session changes under it at a load.
    ///
    /// NOCLIP: the player object is off and the spectator camera flies, but the session's player stands where the
    /// body was left - the rules see him there (the creatures, the plates, the drops) and no longer at the camera.
    /// Leaving noclip puts the body at the camera's place as before (UWPlayerMovement.OnEnable).
    /// </summary>
    public IUWPlayerAvatar Player
    {
        get
        {
            if (mOPlayer == null || mOPlayer.Session != UWGameSession.Current)
                mOPlayer = new UWSessionAvatar(UWGameSession.Current, fLeaveCombatMode);

            return mOPlayer;
        }
    }

    /// <summary>The scene's part of the avatar's LeaveCombatMode (the golem's stand-down), handed to it as its
    /// action: the drawn weapon is the interface's until the attack moves to the core (E5).</summary>
    private static void fLeaveCombatMode()
    {
        // The second game's fight command (G0 of the 2026-11-06 sweep).
        if (UWGameRun.IsSecondGameWorld)
        {
            UWGameScreenUw2.LeaveFight();

            return;
        }

        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction != null)
            lOInteraction.IsCombatModeActive = false;
    }

    /// <summary>The player's feet as a world point - for the drops around the player, which scatter from the exact
    /// point and not from a cell: the core's place at the height of the body's bottom
    /// (UWPlayerMovement.BottomAboveFeet above the motion's feet). False without a motion core. The Unity avatar's
    /// until the switch; a world point is the scene's business, so it stays here.</summary>
    private static bool fTryGetPlayerFeetPoint(out Vector3 pOFeet)
    {
        UWPlayerMotion lOMotion = UWGameSession.Current.PlayerState.Motion;

        pOFeet = lOMotion != null ? UWPlayerMovement.FeetPointOf(lOMotion) + (Vector3.up * UWPlayerMovement.BottomAboveFeet) : Vector3.zero;

        return lOMotion != null;
    }

    private UWCreatureWorld mOCreatures;

    /// <summary>The creatures' side of this world (cleanup step 4.11, 2026-10-18): what a creature's
    /// UWCreatureActor asks beyond IUWWorld - the motion engines, the melee search, the launch, the
    /// talk, the music. Owned here like the presentation and the avatar; it keeps no state.</summary>
    public UWCreatureWorld Creatures => mOCreatures ?? (mOCreatures = new UWCreatureWorld(this));

    public void TravelTo(int piLevelIndex, int piTileX, int piTileY)
    {
        if (Loader != null)
            Loader.TravelTo(piLevelIndex, piTileX, piTileY);
    }

    public void TeleportTo(int piLevelIndex, int piTileX, int piTileY)
    {
        if (Loader != null)
            Loader.TeleportTo(piLevelIndex, piTileX, piTileY);
    }

    public void TravelAtNextFrame(int piLevelIndex, int piTileX, int piTileY)
    {
        if (Loader != null)
            Loader.TravelAtNextFrame(piLevelIndex, piTileX, piTileY);
    }

    /// <summary>The session's teleport with the black between (UWLevelLoader.Uw2Teleport): the move is made after the
    /// blink, as the original makes it in its main loop after the chain.</summary>
    public void TeleportSecondGame(UWTeleportUw2.Target pOTarget)
    {
        // do_teleport: on the same level only with room at the target (UWLevelLoader.Uw2TeleportHasRoom).
        if (Loader != null && Loader.Uw2TeleportHasRoom(pOTarget))
            Loader.Uw2Teleport(pOTarget, true);
    }

    /// <summary>The object in a slot of the level's list - what the presentation members' index names (cleanup plan 2,
    /// phase D2 step W13e; they took the level object until then).</summary>
    private UWObject fObjectAt(int piObject)
    {
        UWLevel lOLevel = Level;

        return lOLevel != null ? lOLevel.ObjectAt(piObject) : null;
    }

    public bool RedrawObject(int piObject)
    {
        UWObject lOObject = fObjectAt(piObject);

        return lOObject != null && Loader != null && Loader.RedrawObject(lOObject);
    }

    /// <summary>A thing without a place in the level's list: its look from its new kind, the pack drawn again
    /// (UWLevelLoader.RedrawObject, which does that for a thing that has no picture).</summary>
    public bool RedrawCarriedObject(UWObject pOObject)
    {
        return Loader != null && Loader.RedrawObject(pOObject);
    }

    /// <summary>The picture only; the invisible bit is written by the rule (UWWorldObjects.SetHidden).</summary>
    public void SetObjectHidden(int piObject, bool pbHidden)
    {
        if (Loader != null && Loader.TryGetEntityAt(piObject, out UWEntityInfo lOEntity) && lOEntity != null)
            lOEntity.gameObject.SetActive(!pbHidden);
    }

    /// <summary>
    /// THE GUARD OF THE SMOKE RUN FOR W13e: the pictures' registry and the things' bodies are kept by the slot of
    /// their object in the level's list (by the object's reference until then; the two ways stood side by side for
    /// one commit and held the same for every object, b756bd25). For every object in the level's tile lists that has a
    /// picture: the picture is that object's own, it is kept under the slot the object holds (a lying object always
    /// has one, D15), and the slot's number finds the same picture - the way IUWWorld's presentation members go.
    /// A lying thing's body likewise. Null when so, else the first that differs; the counts say how many are kept and
    /// how many of them by reference for want of a slot (what flies, an effect).
    /// </summary>
    public string CheckSlotTables(out int piPictures, out int piPicturesWithoutSlot, out int piBodies, out int piBodiesWithoutSlot)
    {
        UWWorldView lOView = Loader != null ? Loader.WorldViewForChecks : null;
        UWBodies lOBodies = UWGameSession.Current != null ? UWGameSession.Current.World.Bodies : null;

        piPictures = lOView != null ? lOView.BySlotCount + lOView.WithoutSlotCount : 0;
        piPicturesWithoutSlot = lOView != null ? lOView.WithoutSlotCount : 0;
        piBodies = lOBodies != null ? lOBodies.Count : 0;
        piBodiesWithoutSlot = lOBodies != null ? lOBodies.WithoutSlot : 0;

        if (lOView == null || lOBodies == null)
            return "no view or no bodies";

        UWLevel lOLevel = Level;

        if (lOLevel == null || lOLevel.TileData == null)
            return "no level";

        foreach (UWTile lOTile in lOLevel.TileData)
        {
            if (lOTile == null || lOTile.ObjectsInTile == null)
                continue;

            foreach (UWObject lOObject in lOTile.ObjectsInTile)
            {
                if (lOObject == null)
                    continue;

                string lsWhich = "0x" + lOObject.ID.ToString("X") + " on " + lOObject.TileX + "/" + lOObject.TileY;
                int liIndex = lOLevel.ObjectIndexOf(lOObject);

                if (lOView.TryGetEntity(lOObject, out UWEntityInfo lOEntity) && lOEntity != null)
                {
                    if (!ReferenceEquals(lOEntity.ObjectData, lOObject))
                        return "the object " + lsWhich + " finds another object's picture";

                    if (!lOView.IsKeptBySlot(lOObject))
                        return "the picture of the object " + lsWhich + " is not kept under its slot (index " + liIndex + ")";

                    if (!lOView.TryGetEntityAt(liIndex, out UWEntityInfo lOByIndex) || !ReferenceEquals(lOByIndex, lOEntity))
                        return "the index " + liIndex + " of the object " + lsWhich + " does not find its picture";
                }

                if (!(lOObject is UWNpc) && lOBodies.Of(lOObject, null, lOLevel) != null && !lOBodies.IsKeptBySlot(lOObject, lOLevel))
                    return "the body of the thing " + lsWhich + " is not kept under its slot (index " + liIndex + ")";
            }
        }

        return null;
    }

    // ------------------------------------------------- Creatures

    /// <summary>The core's search over its creature list (UWLevelActors.FindCreatures, cleanup plan 2 phase D step W3; a
    /// walk of the views with RefOf until then - the same creatures, the same order, the same references).</summary>
    public int FindCreatures(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureRef> pOInto)
    {
        UWLevelActors lOActors = fActors;

        if (lOActors == null)
        {
            pOInto.Clear();

            return 0;
        }

        return lOActors.FindCreatures(pOArea, peFilter, pOInto);
    }

    /// <summary>The session's creature list (UWSessionWorld.Actors), null without a session.</summary>
    private static UWLevelActors fActors => UWGameSession.Current != null ? UWGameSession.Current.World.Actors : null;

    private readonly List<UWCreatureActor> mOFoundActors = new List<UWCreatureActor>();

    /// <summary>
    /// FindCreatures for the Unity hosts that act on the creature's component (its sight, its
    /// anger, its path, its place): the same walk and the same test, handing out the UWCritter.
    /// Clears pOInto and returns how many.
    ///
    /// THE WALK IS THE CORE'S CREATURE LIST (UWLevelActors.FindActors, cleanup plan 2 phase D step W3; UWCritter.Active
    /// since cleanup step 3.2, 2026-10-17, the scene search before) - the creatures in the world in the order they came
    /// into it, each handed out as its view. pOInto is a snapshot: a caller may remove a creature while it walks the
    /// result, as the special deaths do.
    /// </summary>
    public int FindCritters(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCritter> pOInto)
    {
        pOInto.Clear();

        UWLevelActors lOActors = fActors;

        if (lOActors == null)
            return 0;

        lOActors.FindActors(pOArea, peFilter, mOFoundActors);

        foreach (UWCreatureActor lOActor in mOFoundActors)
        {
            UWCritter lOCritter = lOActor.View as UWCritter;

            if (lOCritter != null)
                pOInto.Add(lOCritter);
        }

        mOFoundActors.Clear();

        return pOInto.Count;
    }

    /// <summary>A creature as the engine-free search sees it. The object is its entity's
    /// (UWEntityInfo on the creature's own object, UWObjectSpawner - the theft search's
    /// GetComponentInChildren found that same one first).
    ///
    /// THE TILE IS THE RECORD'S (2026-12-01, cleanup plan 2 phase D step W3, a fix on main per user): the tile the
    /// motion core moved it to, the tile whose list holds it in the original. Until then the transform's, which shows the
    /// picture gliding behind the record over the interval after each step (deviation 17) - so for that moment a search
    /// measured by the body (UWCreatureTile.Body: a creation trap's crowding test in both games, the theft's anger of the
    /// race) found the creature on the tile it had left; the searches by the record were right already. A creature without
    /// data keeps the transform's tile.</summary>
    public static UWCreatureRef RefOf(UWCritter pOCritter)
    {
        UWEntityInfo lOEntity = pOCritter.GetComponent<UWEntityInfo>();
        UWCritterRecord lORecord = pOCritter.Record;
        UWTilePos lOTile;

        // The record is the creature's own data (not the scratch record of a creature without any).
        if (lORecord != null && lOEntity != null && lOEntity.ObjectData != null && lOEntity.ObjectData == lORecord.Npc)
            lOTile = new UWTilePos(lORecord.TileX, lORecord.TileY);
        else
        {
            Vector3 lOBody = pOCritter.transform.position;

            lOTile = UWTileQueries.WorldToTile(lOBody.x, lOBody.z);
        }

        return new UWCreatureRef(lOEntity != null ? lOEntity.ObjectData : null, lORecord, lOTile, pOCritter.IsDead, pOCritter.Index);
    }

    // ------------------------------------------------- Damage (cleanup step 3.3)

    private Bodies mOBodies;

    /// <summary>
    /// A blow lands (IUWWorld.Damage): the one way every object and creature damage site, the
    /// missiles, the blasts, the target spells and the trap, sleep, spell and item-use hosts hurt
    /// what they strike since cleanup step 3.3 (2026-10-17). The landing itself is the engine-free
    /// UWBlowRouting; the bodies below only carry it out.
    /// </summary>
    public void Damage(UWDamageTarget pOTarget, UWBlow pOBlow)
    {
        UWBlowRouting.Land(mOBodies ?? (mOBodies = new Bodies(this)), pOTarget, pOBlow);
    }

    /// <summary>A site's body that is missing: the site found none, so nothing is looked up for it
    /// either - the blow falls on nothing, as the site's own call on a null body did.</summary>
    private static readonly object NoBody = new object();

    /// <summary>A creature as the target of a blow, with the body the site holds (the core's
    /// behind its UWDamageable).</summary>
    public static UWDamageTarget TargetOf(UWCritter pOCritter, UWDamageable pOBody)
    {
        return UWDamageTarget.Creature(pOCritter != null ? pOCritter.Index : 0, pOBody != null ? (object)pOBody.Body : NoBody);
    }

    /// <summary>A door, a chest or another object with hit points as the target of a blow, with the
    /// body the site holds (the core's behind its UWDamageable).</summary>
    public static UWDamageTarget TargetOf(UWDamageable pOBody)
    {
        return UWDamageTarget.ObjectOf(null, pOBody != null ? (object)pOBody.Body : NoBody);
    }

    /// <summary>
    /// The bodies behind UWBlowRouting: each member does exactly what the damage sites did
    /// themselves until 2026-10-17. A target without a body is looked up in the core (phase D step
    /// W8, 2026-12-02) - a creature's by its index (UWLevelActors.AtIndex, its actor's body), a
    /// thing's by its object's slot (UWBodies, W13e); through the views (UWCritter.AtIndex, the object's entity)
    /// until then.
    /// </summary>
    private sealed class Bodies : IUWBlowBodies
    {
        private readonly UWWorld mOWorld;

        public Bodies(UWWorld pOWorld)
        {
            mOWorld = pOWorld;
        }

        private UWBody fBodyOf(UWDamageTarget pOTarget)
        {
            if (pOTarget.Body is UWBody lOBody)
                return lOBody;

            if (pOTarget.Body == NoBody)
                return null;

            UWSessionWorld lOWorld = UWGameSession.Current != null ? UWGameSession.Current.World : null;

            if (lOWorld == null)
                return null;

            if (pOTarget.Kind == UWDamageTargetKind.Creature)
            {
                // The registry by index (cleanup step 4.8, 2026-10-18; a walk of Active until then).
                UWCreatureActor lOActor = lOWorld.Actors.AtIndex(pOTarget.Index);

                return lOActor != null ? lOActor.Body : null;
            }

            return lOWorld.Bodies.Of(pOTarget.Object, lOWorld.Actors, mOWorld.Level);
        }

        /// <summary>The body there takes blows: a creature until its death machine removes it, the
        /// dying one too (UWDamageable.TakesBlows, UWCreatureActor.TakesBlows - cleanup step 4.12c,
        /// 2026-10-19, "as the original": damage_critter runs on a dying creature, UnderworldExhumed
        /// critter/AI.C:1458-1513). Until then a committed (destroyed) body took no damage here, the
        /// player's blow neither.</summary>
        public bool CreatureTakesBlows(UWDamageTarget pOTarget)
        {
            UWBody lOBody = fBodyOf(pOTarget);

            return lOBody != null && lOBody.TakesBlows;
        }

        public void DamageBody(UWDamageTarget pOTarget, int piDamage, int piDamageType, int piAttacker)
        {
            UWBody lOBody = fBodyOf(pOTarget);

            if (lOBody != null)
                lOBody.ApplyDamage(piDamage, piDamageType, piAttacker);
        }

        /// <summary>The player's end: the request through the damage pipeline (cleanup step 4.2,
        /// 2026-10-17).</summary>
        /// <summary>The second game's player object keeps who struck him last (UWDeathRulesUw2.PlayerLastHit, the jail).</summary>
        public void PlayerStruckBy(int piAttacker)
        {
            if (UWGameRun.IsSecondGame && UWGameSession.Current != null)
                UWDeathRulesUw2.SetPlayerLastHit(UWPlayerStore.CurrentFileUw2, piAttacker);
        }

        public void DamagePlayer(UWDamageRequest pORequest)
        {
            // The session's player's vitals in both games (phase E step E3f; until 2026-11-02 the first game's component,
            // idle in the second game's scene, took the second game's blows too: the view shook, the flask stood still).
            UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

            if (lOVitals != null)
                UWDamagePipeline.Apply(lOVitals, pORequest);
        }

        public void StrikeThingInFlight(int piFlightIndex, int piDamage, int piDamageType)
        {
            UWMissiles lOMissiles = UWMissiles.Ensure(mOWorld.Loader);

            if (lOMissiles != null)
                lOMissiles.StrikeThing(piFlightIndex, piDamage, piDamageType);
        }
    }

    // ------------------------------------------------- Doors (cleanup step 3.6)

    private DoorList mODoors;

    /// <summary>The level's doors: UWDoor's registry (every UWDoor that woke, in that order; a
    /// destroyed one leaves it in OnDestroy).</summary>
    public IUWDoors Doors => mODoors ?? (mODoors = new DoorList(this));

    private sealed class DoorList : IUWDoors
    {
        private readonly UWWorld mOWorld;

        public DoorList(UWWorld pOWorld)
        {
            mOWorld = pOWorld;
        }

        /// <summary>The session world's doors (UWDoorActors, phase D step W9); the UWDoor components until then.</summary>
        private static UWDoorActors fDoors => UWGameSession.Current != null ? UWGameSession.Current.World.Doors : null;

        public IReadOnlyList<IUWDoor> All => fDoors != null ? fDoors.All : System.Array.Empty<IUWDoor>();

        /// <summary>The door of a door object - the lookup the trap host's FireDoorTrap and gronk_door
        /// (UWTriggerSystem.TrySetDoorState) made each until cleanup step 3.6 (2026-10-17); through the entity's UWDoor
        /// component until W9. Null without one.</summary>
        public IUWDoor Find(UWObject pODoorData)
        {
            return fDoors != null ? fDoors.Find(pODoorData) : null;
        }

        public void RunFrames(int piFrames)
        {
            if (fDoors != null)
                fDoors.RunFrames(piFrames);
        }

        public bool Quiet
        {
            get => fDoors != null && fDoors.Quiet;
            set
            {
                if (fDoors != null)
                    fDoors.Quiet = value;
            }
        }
    }

    // ------------------------------------------------- Objects (cleanup step 3.6)

    /// <summary>UWLevelLoader.RemoveObjectFromWorld - what the special deaths' host, the
    /// conversation's remove_talker and the trap host called on the loader each.</summary>
    public bool Remove(UWObject pOObject)
    {
        return Loader != null && pOObject != null && Loader.RemoveObjectFromWorld(pOObject);
    }

    /// <summary>UWInventory.GiveToPlayer with its floor case presented (the shrine's host until
    /// cleanup step 3.6, 2026-10-17); false without an inventory.</summary>
    public bool GiveToHand(UWObject pOItem, bool pbPreferBags)
    {
        UWInventory lOInventory = UWScene.Inventory;

        if (lOInventory == null || lOInventory.Model == null)
            return false;

        return lOInventory.GiveToPlayer(pOItem, pbPreferBags);
    }

    /// <summary>UWLevelLoader.SpawnObjectInTileAtTemplatePosition (the object's own fine spot and
    /// height) - the creation trap's copy and the conversation's place_object, each on its host
    /// until cleanup step 3.6 (2026-10-17).</summary>
    public bool Spawn(UWObject pOObject, UWTilePos pOTile)
    {
        return Loader != null && Loader.SpawnObjectInTileAtTemplatePosition(pOObject, pOTile.X, pOTile.Y);
    }

    public bool PutAt(UWObject pOObject, UWTilePos pOTile, int piRange)
    {
        return Loader != null && Loader.PutAtTemplatePosition(pOObject, pOTile.X, pOTile.Y, piRange);
    }

    /// <summary>UWLevelLoader.SpawnObjectById with CreateObj's own quality and the given count or
    /// link (the trap host's SpawnObjectById with 0, and the endgame host's SpawnObject with the
    /// moongate's link, until cleanup step 3.6, 2026-10-17).</summary>
    public bool SpawnNewObject(int piObjectId, UWTilePos pOTile, int piQuantity, UWWorldEdit.Arrival peArrival)
    {
        return Loader != null && Loader.SpawnObjectById(piObjectId, pOTile.X, pOTile.Y, peArrival, piQuantity);
    }

    /// <summary>
    /// place_object with a negative x (BABLHACK.C): put_at at the player's tile with its fine
    /// position 0/0, drop_around_place's stay_centered set (that point is tried first), range 6
    /// and nocull - the object is never culled. Until 2026-10-12 a random spot of the player's
    /// tile, a roll the original never makes. On the conversation host until cleanup step 3.6
    /// (2026-10-17).
    /// </summary>
    public void DropAtPlayer(UWObject pOItem)
    {
        UWLevelLoader lOLoader = Loader;

        // Nothing without a body to find the feet by.
        if (lOLoader == null || pOItem == null || !fTryGetPlayerFeetPoint(out Vector3 lOFeet))
            return;

        UWTilePos lOTile = lOLoader.WorldPositionToTile(lOFeet);
        Vector3 lOCorner = new Vector3(UWUnits.EighthsToWorldAxis(lOTile.X << 3), lOFeet.y,
            UWUnits.EighthsToWorldAxis(lOTile.Y << 3));

        lOLoader.SpawnScatteredAround(pOItem, lOCorner, PlaceObjectRange, lOTile, false, true, true);
    }

    /// <summary>place_object's range at the player's feet, in eighths.</summary>
    private const int PlaceObjectRange = 6;

    public void DropAroundPlayer(UWObject pOItem)
    {
        UWLevelLoader lOLoader = Loader;

        if (lOLoader == null || pOItem == null || !fTryGetPlayerFeetPoint(out Vector3 lOFeet))
            return;

        // No second try when it returns false: then the culling test took it, as in the original.
        lOLoader.SpawnScatteredAround(pOItem, lOFeet, BarterDropRadius, lOLoader.WorldPositionToTile(lOFeet));
    }

    /// <summary>Radius of end_barter's PlaceObjectAtNPC, in eighths of a tile.</summary>
    private const int BarterDropRadius = 5;

    /// <summary>
    /// near_mob_put_at(talking_to, item, 5, cull): around the partner's own spot, radius 5, the
    /// culling test deciding when no spot fits. False when the culling test took it (the 3 of
    /// npc_barter_give). Until 2026-10-12 a failure went on to the player's tile, which the
    /// original never does. The conversation host's DropAtNpc until cleanup step 3.6 (2026-10-17).
    /// </summary>
    public bool DropAtCreature(UWObject pOItem, UWNpc pONpc)
    {
        UWLevelLoader lOLoader = Loader;

        if (lOLoader == null || pOItem == null || pONpc == null)
            return false;

        UWEntityInfo lOEntity;
        Vector3 lOCentre = lOLoader.TryGetEntity(pONpc, out lOEntity) && lOEntity != null
            ? lOEntity.transform.position
            : UnderworldRevisited.Build.UWObjectSpawner.GetObjectWorldPosition(pONpc.TileX, pONpc.TileY, pONpc);

        return lOLoader.SpawnScatteredAround(pOItem, lOCentre, BarterDropRadius, lOLoader.WorldPositionToTile(lOCentre));
    }

    /// <summary>UWLevelLoader.SpawnDroppedObject at the point on the floor of its tile, not
    /// requiring a flat floor (the spell host's SpawnObjectAt until cleanup step 3.6, 2026-10-17).
    /// At the head of the tile's list: creat_spell Obj_Adds what it conjures (2026-10-18).</summary>
    public bool DropObjectAt(UWObject pOObject, float pfWorldX, float pfWorldZ)
    {
        return Loader != null && Loader.SpawnDroppedObject(pOObject, new Vector3(pfWorldX, 0f, pfWorldZ), false,
            UWWorldEdit.Arrival.Created);
    }

    public bool SpawnWardRune(int piTileX, int piTileY)
    {
        return Loader != null && Loader.SpawnWardRune(piTileX, piTileY);
    }

    /// <summary>
    /// Places a boulder below the ceiling and lets it fall - a piece of the quake's debris on the motion core
    /// (UWMissiles.DropBoulder, since 2026-10-05).
    ///
    /// PUT_AT WITH RANGE 0 FIRST (per user, 2026-11-05: at a diagonal wall a boulder hung in the air): tremor_area
    /// puts it with put_at(x * 8 + 3, y * 8 + 3, 0x6E, boulder, 0, 0) (uw1 combat/SPELLS.C:654, uw2 SPELLS2.C) -
    /// can_place at that very point (drop_around_place, range 0, as a flier); where it does not fit, the culling
    /// test (Obj_Elem_Fate(10), UWTileQueries.Culls) decides, and a boulder it takes is never made. In a diagonal
    /// tile the point 3/3 can lie in the solid half; ours started the flight there without a test, and the
    /// boulder stuck in the wall. One the culling spares still goes on the point, as in the original.
    /// </summary>
    public bool DropBoulder(int piObjectId, int piTileX, int piTileY)
    {
        if (Loader != null && Loader.TileQueries != null
            && !Loader.ObjectFitsAt(piObjectId, (piTileX << 3) + UWMissiles.BoulderSubTile, (piTileY << 3) + UWMissiles.BoulderSubTile,
                UWMissiles.BoulderSpawnZPos)
            && Loader.TileQueries.Culls(piObjectId, 1))
            return false;

        return Loader != null && UWMissiles.Ensure(Loader).DropBoulder(piObjectId, piTileX, piTileY) != null;
    }

    public bool DropThing(UWObject pOObject, int piTileX, int piTileY)
    {
        return Loader != null && pOObject != null && UWMissiles.Ensure(Loader).DropThing(pOObject, piTileX, piTileY) != null;
    }

    /// <summary>can_place over the current level (UWLevelLoader.ObjectFitsAt, the motion core's CheckIfItemFitsInTile);
    /// true without a level.</summary>
    public bool CanPlace(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
    {
        return Loader == null || Loader.ObjectFitsAt(piItemId, piX8, piY8, piZ, pbFlier, piRange);
    }

    /// <summary>can_place for an object of the level, by its index in the level's list (it is not in its own way).</summary>
    public bool CanPlace(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
    {
        return Loader == null || Loader.ObjectFitsAt(piItemId, piIndex, piX8, piY8, piZ, pbFlier, piRange);
    }

    /// <summary>The magic satellite through the missiles (UWMissiles.LaunchSatellite); the player's is shot as his own
    /// spell missiles are (UWAttackUw2 as the shooter).</summary>
    public bool LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner)
    {
        return Loader != null && UWMissiles.Ensure(Loader).LaunchSatellite(piX8, piY8, piZ, piHeading, piSpeedByte, piOwner,
            piOwner == 1 ? UWAttackUw2.Current : null) != null;
    }

    // ------------------------------------------------- Area spells (cleanup step 3.6)

    /// <summary>
    /// The picture of a level object: the entity the loader made for it. For the presentation members; the creature
    /// members went by it too until cleanup plan 2 phase D2 step W13d (fActorAt).
    /// </summary>
    private UWEntityInfo fEntityOf(UWObject pOCreature)
    {
        return Loader != null && pOCreature != null && Loader.TryGetEntity(pOCreature, out UWEntityInfo lOEntity)
            ? lOEntity
            : null;
    }

    /// <summary>
    /// THE CREATURE BEHIND AN INDEX (cleanup plan 2, phase D2 step W13d, 2026-12-03, decision D17): the actor the core's
    /// list has at that place of the level's mobile list (UWLevelActors.AtIndex), null for 0, the player's 1 and a slot
    /// no creature in the world holds. The rules hand the index of the level object their walk found
    /// (UWWorldCreatures.IndexOf; since cleanup step 4.0, 2026-10-18, they choose the creatures by the tile lists, as
    /// process_area does).
    ///
    /// UNTIL THEN the world was handed the level object and went object -> its picture (UWLevelLoader.TryGetEntity) ->
    /// the picture's UWCritter -> that one's actor: the presentation's dictionary answered who a creature is. The actor
    /// is the same one - its index is its object's place in the list (the smoke run's UWCritter.CheckCoreActors holds
    /// both ways against each other).
    ///
    /// ONLY WHILE ITS OBJECT HOLDS THE SLOT: an actor still leaving the world (its view goes at the frame's end) whose
    /// slot another object took in that frame does not answer for the newcomer - the way by the object's own picture
    /// could not confuse the two either.
    /// </summary>
    private UWCreatureActor fActorAt(int piCreature)
    {
        UWLevelActors lOActors = fActors;
        UWCreatureActor lOActor = lOActors != null ? lOActors.AtIndex(piCreature) : null;
        UWLevel lOLevel = lOActor != null ? Level : null;

        if (lOLevel != null && lOLevel.Masterlist != null && piCreature < lOLevel.Masterlist.Count
            && lOLevel.Masterlist[piCreature] != lOActor.Npc)
            return null;

        return lOActor;
    }

    /// <summary>
    /// THE INDEX FINDS THE CREATURE ITS PICTURE FOUND (the smoke run's check, cleanup plan 2 phase D2 step W13d): for
    /// every creature object in the level's tile lists, the actor behind its index (fActorAt - what the creature
    /// members act on) is the one behind its picture (object -> entity -> UWCritter -> actor, the way those members
    /// went until then), none where there was none. Null when so, else the first that differs; piCreatures counts
    /// the creature objects looked at.
    /// </summary>
    public string CheckCreaturesByIndex(out int piCreatures)
    {
        UWLevel lOLevel = Level;

        piCreatures = 0;

        if (lOLevel == null || lOLevel.TileData == null)
            return "no level";

        foreach (UWTile lOTile in lOLevel.TileData)
        {
            if (lOTile == null || lOTile.ObjectsInTile == null)
                continue;

            foreach (UWObject lOObject in lOTile.ObjectsInTile)
            {
                if (!(lOObject is UWNpc))
                    continue;

                UWEntityInfo lOEntity = fEntityOf(lOObject);
                UWCritter lOCritter = lOEntity != null ? lOEntity.GetComponentInParent<UWCritter>() : null;
                UWCreatureActor lOByPicture = lOCritter != null ? lOCritter.Actor : null;
                int liIndex = lOLevel.CreatureIndexOf(lOObject);

                piCreatures++;

                if (fActorAt(liIndex) != lOByPicture)
                    return "the creature 0x" + lOObject.ID.ToString("X") + " on " + lOObject.TileX + "/" + lOObject.TileY + " (index " + liIndex
                        + ") has " + (lOByPicture != null ? "an actor" : "no actor") + " by its picture and "
                        + (fActorAt(liIndex) != null ? "another" : "none") + " by its index";
            }
        }

        return null;
    }

    public UWTargetSpellRules.Result ConfuseCreature(int piCreature)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return lOActor != null ? lOActor.Confuse() : UWTargetSpellRules.Result.Missed;
    }

    public UWTargetSpellRules.Result CastTargetSpellOnCreature(int piCreature, int piMinorClass)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return UWTargetSpell.Cast(piMinorClass, lOActor != null ? lOActor.View as UWCritter : null);
    }

    public UWTargetSpellRules.Result HitCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return lOActor != null ? lOActor.HitCritterGoal(piGoal, piGTarg, piAttitude, "mind") : UWTargetSpellRules.Result.Missed;
    }

    public bool SetCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return lOActor != null && lOActor.SetGoalBySpell(piGoal, piGTarg, piAttitude);
    }

    public int CreatureHitPoints(int piCreature)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return lOActor != null ? lOActor.CurrentHitPoints : 0;
    }

    /// <summary>put_effect on a creature (EFFECT.C, both games): at the creature's spot, its feet plus piEighths
    /// eighths of its COMOBJ height (UWAreaSpellRules.CreatureEffectZPos), the picture hanging on that point as
    /// every object picture does (UWSpriteScale.AnchorY). Since 2026-11-11 (per user with screenshots of Mass
    /// Confusion beside the original: ours stood above the heads); before, the middle of the creature's collider,
    /// which stays the answer without the creature's numbers. An object without a body of its own (the second game's
    /// invisible line-of-power marker, 2026-11-22) takes the record's spot as well, as put_effect does.</summary>
    public void ShowEffectAtObject(int piObject, int piEffectObjectId, float pfSeconds, int piEighths = UWAreaSpellRules.SpellEffectEighths)
    {
        UWObject lOObject = fObjectAt(piObject);

        if (Loader == null || lOObject == null)
            return;

        UWCommonObjectProperties lOProperties = Loader.UWDataImporter != null ? Loader.UWDataImporter.CommonObjectProperties : null;

        if (lOObject != null && lOProperties != null && lOProperties.TryGet(lOObject.ID, out UWCommonObjectProperties.Entry lOEntry))
        {
            UWSpot lOSpot = new UWSpot(new UWTilePos(lOObject.TileX, lOObject.TileY), lOObject.XPos, lOObject.YPos,
                UWAreaSpellRules.CreatureEffectZPos(lOObject.ZPos, lOEntry.Height, piEighths));

            Loader.SpawnEffectAt(piEffectObjectId, PointOf(lOSpot), pfSeconds);

            return;
        }

        UWEntityInfo lOEntity = fEntityOf(lOObject);

        if (lOEntity == null)
            return;

        UWPickTarget lOShape = UWPickTarget.ShapeOf(lOEntity);

        Loader.SpawnEffectAt(piEffectObjectId,
            lOShape != null ? lOShape.WorldBounds.center : lOEntity.transform.position, pfSeconds);
    }

    /// <summary>UWTileBlast on the tile - the area spells' DamageObjectsInTile.</summary>
    public void StrikeTile(UWTilePos pOTile, int piDiceCount, int piDiceRange, int piDamageType, int piAttacker)
    {
        UWTileBlast.Strike(Loader, pOTile, piDiceCount, piDiceRange, piDamageType, piAttacker);
    }

    // ------------------------------------------------- A found creature (cleanup step 3.6)

    /// <summary>The creature's own talk (UWCreatureActor.Talk: nothing while a conversation is
    /// open, else Interaction.TryTalkToNpcData) - the special deaths' TalkToThisCreature until
    /// cleanup step 3.6 (2026-10-17).</summary>
    public void TalkTo(UWCreatureRef pOCreature)
    {
        UWCreatureActor lOActor = fActorOf(pOCreature);

        if (lOActor != null)
            lOActor.Talk();
    }

    /// <summary>The creature behind a reference: the actor in the world that carries its record (the
    /// record is the creature's own, made once per body). Null when none does any more. The core's list answers
    /// (cleanup plan 2 phase D2 step W13d); the views' list, UWCritter.Active and AtIndex, until then.</summary>
    private static UWCreatureActor fActorOf(UWCreatureRef pOCreature)
    {
        UWLevelActors lOActors = fActors;

        if (pOCreature.Record == null || lOActors == null)
            return null;

        // By index first (cleanup step 4.8, 2026-10-18); a creature without an index
        // (no data) is still walked for.
        UWCreatureActor lOByIndex = lOActors.AtIndex(pOCreature.Index);

        if (lOByIndex != null && lOByIndex.Record == pOCreature.Record)
            return lOByIndex;

        IReadOnlyList<UWCreatureActor> lOActive = lOActors.Active;

        for (int liAt = 0; liAt < lOActive.Count; liAt++)
        {
            if (lOActive[liAt] != null && lOActive[liAt].Record == pOCreature.Record)
                return lOActive[liAt];
        }

        return null;
    }

    public int CreatureTravelRange(UWCreatureRef pOCreature)
    {
        UWCreatureActor lOActor = fActorOf(pOCreature);

        return lOActor != null ? lOActor.TravelRange : 0;
    }

    public bool TryGetCreaturePath(UWCreatureRef pOCreature, UWTilePos pOTo, int piToHeight, List<UWTilePos> pOPath, List<int> pOHeights)
    {
        UWCreatureActor lOActor = fActorOf(pOCreature);

        return lOActor != null && lOActor.TryGetPathTo(pOTo, piToHeight, pOPath, pOHeights);
    }

    public bool PlaceCreature(UWCreatureRef pOCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos, int piRange)
    {
        UWCreatureActor lOActor = fActorOf(pOCreature);

        return lOActor != null && lOActor.PlaceAtSpot(pOTile, piSubX, piSubY, piZPos, piRange);
    }

    public bool KillCreature(int piCreature)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return lOActor != null && lOActor.KillOutright();
    }

    /// <summary>The schedule host of the second game's session (UWScheduleHostUw2.ForTraps), null otherwise.</summary>
    public IUWScheduleHost Schedules => UWScheduleHostUw2.ForTraps(mOLoader);

    public bool TeleportCreature(int piCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos)
    {
        UWCreatureActor lOActor = fActorAt(piCreature);

        return lOActor != null && lOActor.TeleportTo(pOTile, piSubX, piSubY, piZPos);
    }

    // ------------------------------------------------- The level's own time (cleanup step 3.6)

    /// <summary>The respawn pass on the level (UWTriggerSystem.RespawnCreatures; a component on
    /// the level loader's object until 2026-10-17).</summary>
    public int RunRespawn(bool pbAnyDistance)
    {
        // Both games (the second game's DoWanderingMonsters since G3 part H5).
        return UWTriggerSystem.RespawnCreatures(Loader, pbAnyDistance);
    }

    /// <summary>The level-exit pass on the living level (UWLevelExit.PassTime, 2026-10-15): the
    /// creatures stay in the scene, so their bodies follow what the pass wrote. Moved from the
    /// sleep's host (cleanup step 3.6, 2026-10-17).</summary>
    public void LetTimePassForCreatures()
    {
        UWLevelLoader lOLoader = Loader;

        if (lOLoader == null || lOLoader.CurrentLevel == null)
            return;

        int liSentHome = UWLevelExit.PassTime(lOLoader.WorldEdit, new NightCreatureHost(lOLoader, Player), out int liRemoved, UWGameSession.Current.Game);

        if (liSentHome > 0 || liRemoved > 0)
            Debug.Log(string.Format("The night passed: {0} creatures sent home, {1} removed.", liSentHome, liRemoved));
    }

    public int CollectGarbage(int piRange, int piLimit)
    {
        UWLevelLoader lOLoader = Loader;

        return lOLoader != null && lOLoader.CurrentLevel != null
            ? lOLoader.WorldEdit.CollectGarbage(piRange, piLimit)
            : 0;
    }

    /// <summary>What the night's time pass asks of the scene: a temporary creature vanishes at
    /// once - inactive before the respawner looks for crowding, as the original frees it before
    /// DoWanderingMonsters - and a changed creature's body and health follow its record.</summary>
    private sealed class NightCreatureHost : IUWCreatureTimeHost
    {
        private readonly UWLevelLoader mOLoader;

        private readonly IUWPlayerAvatar mOPlayer;

        public NightCreatureHost(UWLevelLoader pOLoader, IUWPlayerAvatar pOPlayer)
        {
            mOLoader = pOLoader;
            mOPlayer = pOPlayer;
        }

        /// <summary>The sleeper's feet: nobody is sent home onto him (UWLevelExit.IsPlayerInTheWay, 2026-11-29).</summary>
        public UWSpot PlayerSpot => mOPlayer != null ? mOPlayer.FeetSpot : UWSpot.Nowhere;

        public void RemoveCreature(UWNpc pONpc)
        {
            if (mOLoader.TryGetEntity(pONpc, out UWEntityInfo lOEntity) && lOEntity != null)
                lOEntity.gameObject.SetActive(false);

            UWLevelExit.RemoveFromLevel(mOLoader.WorldEdit, pONpc);
        }

        public void CreatureChanged(UWNpc pONpc)
        {
            if (!mOLoader.TryGetEntity(pONpc, out UWEntityInfo lOEntity) || lOEntity == null)
                return;

            UWCritter lOCritter = lOEntity.GetComponent<UWCritter>();

            if (lOCritter != null)
                lOCritter.FollowRecord();
        }
    }

    // ------------------------------------------------- Spots and world points (Unity only)

    /// <summary>A spot as a world point: its eighth on each axis (UWUnits.SubTileToWorldAxis) at
    /// its zpos.</summary>
    public static Vector3 PointOf(UWSpot pOSpot)
    {
        return new Vector3(UWUnits.SubTileToWorldAxis(pOSpot.Tile.X, pOSpot.FineX), UWUnits.ZPosToWorld(pOSpot.ZPos),
            UWUnits.SubTileToWorldAxis(pOSpot.Tile.Y, pOSpot.FineY));
    }
}
