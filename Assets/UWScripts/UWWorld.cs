using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE WORLD'S SEAT IN THE SCENE (cleanup step 3.1, 2026-10-17; the seat since cleanup plan 2, phase G step G-f3c-1,
/// 2026-12-19): on the level object beside UWLevelLoader. Two faces:
///
/// IUWWorld, FORWARDED: every member is the session's core world's (UWLevelWorld, UWSessionWorld.OwnWorld), which answers
/// from the session alone - its level, data, tile questions, world edit and placement, creatures, bodies, doors, motion
/// and player. Until G-f3c-1 this component was the one implementation and answered most members through the level
/// loader's wrappers in world units; the call sites that hold it stay as they are until phase G step G-f4 (decision D152
/// (a)).
///
/// IUWWorldScene: the pictures, sounds and scene hosts the core world asks for - the presentation (UWPresentation), the
/// djinn's scroll, the travel's pictures (the loader, IUWTravelScene), the traps' pictures (UWTriggerSystem, IUWTrapScene;
/// the trap, schedule and travel hosts are the session's since G-f4b), the drawn weapon, hidden and redrawn pictures, an
/// effect's picture, the splash, the blast's host, the satellite's shooter, the motion world the placement's fit tests
/// ask and the creatures' seat (UWCreatureWorld, G-f3c-2). The level build hands it to the session (UWSessionWorld.Scene).
///
/// Unity only besides: the creatures' side (Creatures), FindCritters, RefOf, TargetOf, PointOf and the smoke run's
/// guards (CheckSlotTables, CheckCreaturesByIndex).
///
/// LONG-LIVED: one per level object, for the whole game. What belongs to one firing, one cast or one conversation stays
/// on the per-call hosts (section 11 of the cleanup plan).
/// </summary>
public sealed class UWWorld : MonoBehaviour, IUWWorld, IUWWorldScene
{
    private UWLevelLoader mOLoader;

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

    /// <summary>The current session's core world, which every IUWWorld member forwards to.</summary>
    private static UWLevelWorld fCore => UWGameSession.Current.World.OwnWorld;

    // ------------------------------------------------- IUWWorld, forwarded to the core world (G-f3c-1)

    public DataImport Data => fCore.Data;

    public UWGameSession Session => fCore.Session;

    public UWLevel Level => fCore.Level;

    public int LevelIndex => fCore.LevelIndex;

    public int LevelCount => fCore.LevelCount;

    public UWTileQueries Tiles => fCore.Tiles;

    /// <summary>The world's presentation, its lines going to the scene's Interaction. A host
    /// that carries a message channel of its own takes UWPresentation.For(world, channel).</summary>
    public IUWPresentation Presentation => mOPresentation ?? (mOPresentation = new UWPresentation(this, null, true));

    /// <summary>The player as the rules see him: the session's avatar (UWSessionAvatar, phase E step E2), the core
    /// world's since G-f3c-1. NOCLIP: the rules see him where the body was left, not at the flying camera.</summary>
    public IUWPlayerAvatar Player => fCore.Player;

    public bool Travel(UWTravelTarget pOTarget) => fCore.Travel(pOTarget);

    public void SetObjectHidden(int piObject, bool pbHidden) => fCore.SetObjectHidden(piObject, pbHidden);

    public bool RedrawObject(int piObject) => fCore.RedrawObject(piObject);

    public bool RedrawCarriedObject(UWObject pOObject) => fCore.RedrawCarriedObject(pOObject);

    public int FindCreatures(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureRef> pOInto) => fCore.FindCreatures(pOArea, peFilter, pOInto);

    public void Damage(UWDamageTarget pOTarget, UWBlow pOBlow) => fCore.Damage(pOTarget, pOBlow);

    public IUWDoors Doors => fCore.Doors;

    public bool Remove(UWObject pOObject) => fCore.Remove(pOObject);

    public bool GiveToHand(UWObject pOItem, bool pbPreferBags) => fCore.GiveToHand(pOItem, pbPreferBags);

    public bool Spawn(UWObject pOObject, UWTilePos pOTile) => fCore.Spawn(pOObject, pOTile);

    public bool PutAt(UWObject pOObject, UWTilePos pOTile, int piRange) => fCore.PutAt(pOObject, pOTile, piRange);

    public bool SpawnNewObject(int piObjectId, UWTilePos pOTile, int piQuantity, UWWorldEdit.Arrival peArrival)
        => fCore.SpawnNewObject(piObjectId, pOTile, piQuantity, peArrival);

    public void DropAtPlayer(UWObject pOItem) => fCore.DropAtPlayer(pOItem);

    public void DropAroundPlayer(UWObject pOItem) => fCore.DropAroundPlayer(pOItem);

    public bool DropAtCreature(UWObject pOItem, UWNpc pONpc) => fCore.DropAtCreature(pOItem, pONpc);

    public bool DropObjectAt(UWObject pOObject, float pfWorldX, float pfWorldZ) => fCore.DropObjectAt(pOObject, pfWorldX, pfWorldZ);

    public bool SpawnWardRune(int piTileX, int piTileY) => fCore.SpawnWardRune(piTileX, piTileY);

    public bool DropBoulder(int piObjectId, int piTileX, int piTileY) => fCore.DropBoulder(piObjectId, piTileX, piTileY);

    public bool DropThing(UWObject pOObject, int piTileX, int piTileY) => fCore.DropThing(pOObject, piTileX, piTileY);

    public bool CanPlace(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
        => fCore.CanPlace(piItemId, piX8, piY8, piZ, pbFlier, piRange);

    public bool CanPlace(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
        => fCore.CanPlace(piItemId, piIndex, piX8, piY8, piZ, pbFlier, piRange);

    public bool LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner)
        => fCore.LaunchSatellite(piX8, piY8, piZ, piHeading, piSpeedByte, piOwner);

    public UWTargetSpellRules.Result ConfuseCreature(int piCreature) => fCore.ConfuseCreature(piCreature);

    public UWTargetSpellRules.Result CastTargetSpellOnCreature(int piCreature, int piMinorClass) => fCore.CastTargetSpellOnCreature(piCreature, piMinorClass);

    public UWTargetSpellRules.Result HitCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
        => fCore.HitCreatureGoal(piCreature, piGoal, piGTarg, piAttitude);

    public bool SetCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude) => fCore.SetCreatureGoal(piCreature, piGoal, piGTarg, piAttitude);

    public int CreatureHitPoints(int piCreature) => fCore.CreatureHitPoints(piCreature);

    public void ShowEffectAtObject(int piObject, int piEffectObjectId, float pfSeconds, int piEighths = UWAreaSpellRules.SpellEffectEighths)
        => fCore.ShowEffectAtObject(piObject, piEffectObjectId, pfSeconds, piEighths);

    public void StrikeTile(UWTilePos pOTile, int piDiceCount, int piDiceRange, int piDamageType, int piAttacker)
        => fCore.StrikeTile(pOTile, piDiceCount, piDiceRange, piDamageType, piAttacker);

    public void TalkTo(UWCreatureRef pOCreature) => fCore.TalkTo(pOCreature);

    public int CreatureTravelRange(UWCreatureRef pOCreature) => fCore.CreatureTravelRange(pOCreature);

    public bool TryGetCreaturePath(UWCreatureRef pOCreature, UWTilePos pOTo, int piToHeight, List<UWTilePos> pOPath, List<int> pOHeights)
        => fCore.TryGetCreaturePath(pOCreature, pOTo, piToHeight, pOPath, pOHeights);

    public bool PlaceCreature(UWCreatureRef pOCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos, int piRange)
        => fCore.PlaceCreature(pOCreature, pOTile, piSubX, piSubY, piZPos, piRange);

    public bool TeleportCreature(int piCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos)
        => fCore.TeleportCreature(piCreature, pOTile, piSubX, piSubY, piZPos);

    public bool KillCreature(int piCreature) => fCore.KillCreature(piCreature);

    /// <summary>The schedule host of the second game's session (the seat's, through the core world).</summary>
    public IUWScheduleHost Schedules => fCore.Schedules;

    public int RunRespawn(bool pbAnyDistance) => fCore.RunRespawn(pbAnyDistance);

    public void LetTimePassForCreatures() => fCore.LetTimePassForCreatures();

    public int CollectGarbage(int piRange, int piLimit) => fCore.CollectGarbage(piRange, piLimit);

    // ------------------------------------------------- IUWWorldScene: the scene's part (G-f3c-1)

    /// <summary>The djinn's scroll: the second game's sleep scroll while the player sleeps, else the world's
    /// presentation (UWDjinnUw2.ScrollOf).</summary>
    public IUWPresentation ScrollPresentation => UWDjinnUw2.ScrollOf(this);

    /// <summary>The loader's part of a level change (IUWTravelScene): the travel's seat is the session's since G-f4b.</summary>
    public IUWTravelScene TravelScene => Loader;

    private IUWTrapScene mITrapScene;

    /// <summary>The trigger system's part of a firing over this loader (IUWTrapScene): the hosts are the session's since
    /// G-f4b.</summary>
    public IUWTrapScene TrapScene => mITrapScene ?? (mITrapScene = UWTriggerSystem.SceneOf(Loader));

    /// <summary>The scene's part of a night (IUWNightScene): the seat is the session's since G-f4c-1.</summary>
    public IUWNightScene NightScene => UWSleepSeat.Instance;

    /// <summary>The scene's part of the avatar's LeaveCombatMode (the golem's stand-down): the drawn weapon put away on
    /// the game's screen - the second game's fight command, the first game's Interaction.</summary>
    public void LeaveFight()
    {
        UWFrontEnd.OfWorld.LeaveFight();
    }

    /// <summary>The picture only; the invisible bit is written by the rule (UWWorldObjects.SetHidden).</summary>
    public void ShowObjectHidden(int piObject, bool pbHidden)
    {
        if (Loader != null && Loader.TryGetEntityAt(piObject, out UWEntityInfo lOEntity) && lOEntity != null)
            lOEntity.gameObject.SetActive(!pbHidden);
    }

    public bool RedrawPicture(UWObject pOObject)
    {
        return Loader != null && Loader.RedrawPicture(pOObject);
    }

    /// <summary>An effect's picture at a spot (PointOf: the picture hangs on that point, UWSpriteScale.AnchorY).</summary>
    public void ShowEffectAt(int piEffectObjectId, UWSpot pOSpot, float pfSeconds)
    {
        if (Loader != null)
            Loader.SpawnEffectAt(piEffectObjectId, PointOf(pOSpot), pfSeconds);
    }

    /// <summary>An effect's picture at the middle of the object's picture's bounds (the answer before the COMOBJ height,
    /// 2026-11-11), else at the picture's place.</summary>
    public void ShowEffectAtPicture(UWObject pOObject, int piEffectObjectId, float pfSeconds)
    {
        UWEntityInfo lOEntity = fEntityOf(pOObject);

        if (lOEntity == null)
            return;

        UWPickTarget lOShape = UWPickTarget.ShapeOf(lOEntity);

        Loader.SpawnEffectAt(piEffectObjectId, lOShape != null ? lOShape.WorldBounds.center : lOEntity.transform.position, pfSeconds);
    }

    /// <summary>The second game's splash where a thing was put down: the class-7 object at the thing's eighth.</summary>
    public void ShowSplash(UWObject pOObject, int piTileX, int piTileY)
    {
        if (Loader != null && pOObject != null)
            Loader.SpawnEffectAt(UWObjectMechanics.SplashEffectObjectId, UWViewpoint.OriginalToWorld((piTileX << 8) + (pOObject.XPos << 5) + 0xF,
                (piTileY << 8) + (pOObject.YPos << 5) + 0xF, pOObject.ZPos << 3), UWLevelLoader.SplashEffectSeconds);
    }

    /// <summary>A creature the night removes: its picture inactive at once.</summary>
    public void HideCreature(UWNpc pONpc)
    {
        UWEntityInfo lOEntity = fEntityOf(pONpc);

        if (lOEntity != null)
            lOEntity.gameObject.SetActive(false);
    }

    public IUWBlastHost BlastHost => UWTileBlast.HostOf(Loader);

    /// <summary>The player as the shooter of his magic satellite: the second game's attack, as his own spell missiles.</summary>
    public object SatelliteShooter => UWAttackUw2.Current;

    /// <summary>The session's motion made with this scene's pictures (UWMotionHost.MakeFor).</summary>
    public IUWMotionWorld PlacementMotion()
    {
        return UWMotionHost.MakeFor(Loader);
    }

    /// <summary>The creatures' seat (UWCreatureWorld, G-f3c-2).</summary>
    public IUWCreatureScene CreatureScene => Creatures;

    /// <summary>The death's seat beside the loader (G-f3d-1): the first game's UWDeath or the second game's UWDeathUw2,
    /// while it runs (the session took a death only while its loop ran until then).</summary>
    public IUWDeathSeat DeathSeat
    {
        get
        {
            if (Loader == null)
                return null;

            UWDeath lODeath = Loader.GetComponent<UWDeath>();

            if (lODeath != null && lODeath.isActiveAndEnabled)
                return lODeath;

            UWDeathUw2 lODeathUw2 = Loader.GetComponent<UWDeathUw2>();

            return lODeathUw2 != null && lODeathUw2.isActiveAndEnabled ? lODeathUw2 : null;
        }
    }

    /// <summary>The won game's end (UWEndSeat, G-f3d-1).</summary>
    public void PlayEnd()
    {
        UWEndSeat.PlayEnd();
    }

    /// <summary>The remote camera's flight into the moongate (UWEndgame, G-f3d-1).</summary>
    public UWEndgameSequence.IHost EndgameCamera() => UWEndgame.NewLaunchCamera();

    public float MoongateStepSeconds => UWEndgame.MoongateStepSeconds;

    // ------------------------------------------------- Unity only

    private UWCreatureWorld mOCreatures;

    /// <summary>The creatures' seat of this world (cleanup step 4.11, 2026-10-18; the seat of the core UWLevelCreatures
    /// since G-f3c-2): the blows' pictures and sounds, the remote eye, the talk, the music. Owned here like the
    /// presentation; it keeps no state.</summary>
    public UWCreatureWorld Creatures => mOCreatures ?? (mOCreatures = new UWCreatureWorld(this));

    /// <summary>The picture of a level object: the entity the loader made for it, null without one.</summary>
    private UWEntityInfo fEntityOf(UWObject pOObject)
    {
        return Loader != null && pOObject != null && Loader.TryGetEntity(pOObject, out UWEntityInfo lOEntity)
            ? lOEntity
            : null;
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

    // ------------------------------------------------- Damage targets

    /// <summary>A creature as the target of a blow, with the body the site holds (the core's behind its UWDamageable);
    /// none held is UWLevelWorld.NoBody, on which the blow falls on nothing.</summary>
    public static UWDamageTarget TargetOf(UWCritter pOCritter, UWDamageable pOBody)
    {
        return UWDamageTarget.Creature(pOCritter != null ? pOCritter.Index : 0, pOBody != null ? (object)pOBody.Body : UWLevelWorld.NoBody);
    }

    /// <summary>A door, a chest or another object with hit points as the target of a blow, with the
    /// body the site holds (the core's behind its UWDamageable).</summary>
    public static UWDamageTarget TargetOf(UWDamageable pOBody)
    {
        return UWDamageTarget.ObjectOf(null, pOBody != null ? (object)pOBody.Body : UWLevelWorld.NoBody);
    }

    /// <summary>
    /// THE INDEX FINDS THE CREATURE ITS PICTURE FOUND (the smoke run's check, cleanup plan 2 phase D2 step W13d): for
    /// every creature object in the level's tile lists, the actor behind its index (UWLevelWorld.ActorAt - what the creature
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

                if (fCore.ActorAt(liIndex) != lOByPicture)
                    return "the creature 0x" + lOObject.ID.ToString("X") + " on " + lOObject.TileX + "/" + lOObject.TileY + " (index " + liIndex
                        + ") has " + (lOByPicture != null ? "an actor" : "no actor") + " by its picture and "
                        + (fCore.ActorAt(liIndex) != null ? "another" : "none") + " by its index";
            }
        }

        return null;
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
