using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// The Unity side of the trap chain. The rules - which trigger fires what, the chain along
/// the special links, the one-shot cleanup and every trap that works on the tile data, the
/// variables or the player - live engine-free in UWTrapRules since 2026-09-18 (P3 of the
/// engine separation). This facade keeps the old public API for Interaction, the motion host,
/// UWInventory and the rest, builds a UWTrapHost per firing and does what needs the
/// engine: the sound of a switch, the flight of a trap arrow, a spell, the remote camera,
/// the search over the creature bodies, doors and levers.
/// </summary>
public static class UWTriggerSystem
{
    /// <summary>See UWTrapRules.RevealSearchSkill.</summary>
    public const int RevealSearchSkill = UWTrapRules.RevealSearchSkill;

    /// <summary>
    /// THE ONE ENTRY OF A TRIGGER SET OFF (cleanup plan 2, phase E2, D50 (a), E9b): the kind, the thing, the setter -
    /// the game decides its rules and its channel (IUWTrapVariant.SetOff: the first game through the scene's interaction,
    /// the second into its scroll as by the setter). The square is the thing's unless piTileX is given. Until E9b each
    /// game had its own set here (TryFireLookTrigger, TryFirePickUpTrigger, TryFireOpenTrigger, TryFireMoveTrigger and the
    /// rest beside CheckTrapUw2, UseTriggerUw2, TryFireMoveTriggerUw2).
    /// </summary>
    public static bool SetOff(UWTriggerKind peKind, UWObject pOThing, UWLevelLoader pOLevelLoader,
        UWTrapRules.Setter peSetter = UWTrapRules.Setter.Player, int piSearchSkill = 0, int piTileX = -1, int piTileY = -1)
    {
        UWGameSession lOSession = UWGameSession.Current;

        return pOThing != null && pOLevelLoader != null && lOSession != null
            && lOSession.Game.Traps.SetOff(peKind, pOThing, piTileX, piTileY, peSetter, piSearchSkill,
                new TrapHosts(pOLevelLoader, UWScene.Interaction));
    }

    /// <summary>The first game's switch used (Interaction, the use seat): its use trigger through SetOff, and a button
    /// clicks.</summary>
    public static bool TryFireSwitch(UWObject pOObject, UWLevelLoader pOLevelLoader)
    {
        // The game's use trigger through the one entry (SetOff, D50); the click is the first game's switch's own.
        bool lbFired = SetOff(UWTriggerKind.Use, pOObject, pOLevelLoader);

        // A BUTTON CLICKS, nothing else does (UWTrapRules.ClicksWhenUsed). Until 2026-10-12 every
        // object whose trigger fired clicked - levers, the talking door, the bridge - and a
        // button without a trigger stayed silent.
        if (pOObject != null && UWTrapRules.ClicksWhenUsed(pOObject.ID))
        {
            UWEntityInfo lOEntity;

            if (pOLevelLoader != null && pOLevelLoader.TryGetEntity(pOObject, out lOEntity) && lOEntity != null)
                UWAudioService.PlayEffectAt(UWSoundEffectId.Lockpick, lOEntity.transform.position);
            else
                UWAudioService.PlayEffect(UWSoundEffectId.Lockpick);
        }

        return lbFired;
    }

    /// <summary>A thing in the world casts the charged spell it carries, with itself as the
    /// caster, as a spell trap does (inanimate_spell; UWItemSpellRules.TryCastFromWorldObject,
    /// 2026-10-15). Only for a class that acts with a thing as the caster
    /// (UWTrapRules.SpellTrapCastsFor); false otherwise.</summary>
    public static bool CastSpellFromThing(UWObject pOThing, int piMajorClass, int piMinorClass,
        UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        if (pOThing == null || piMajorClass < 0 || !UWTrapRules.SpellTrapCastsFor(piMajorClass, false, false))
            return false;

        return UWTrapEffects.CastSpellTrap(pOThing, pOThing.TileX, pOThing.TileY, piMajorClass, piMinorClass,
            new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>One action of the bullfrog puzzle without a trap object - the wand of the Frog
    /// resets it. See UWTrapRules.FireBullfrog.</summary>
    public static void FireBullfrog(int piMode, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        UWTrapRules.FireBullfrog(piMode, new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>The second game's RemoveTrap with the player at work (UWTrapRulesUw2.RemoveTrap, G3 part H2): its lines in
    /// the scroll, a fumbled one sets the trigger off. Null when the thing holds no trap to disarm.</summary>
    public static UWSkillCheck.ResultEnum? RemoveTrapUw2(UWObject pOThing, int piSkill, UWLevelLoader pOLevelLoader)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        return lOWorld != null ? UWTrapRulesUw2.RemoveTrap(pOThing, piSkill, new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), null, 0)) : null;
    }

    /// <summary>The second game's UseRect on a switch, the lever or the switch picture, and its use triggers, as by the
    /// player (UWUseRulesUw2.UseWallControl, G4 part A). False when the thing is none of them.</summary>
    public static bool UseWallControlUw2(UWObject pOThing, UWLevelLoader pOLevelLoader)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        return lOWorld != null && UWUseRulesUw2.UseWallControl(pOThing, new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), UWTrapRules.Setter.Player));
    }

    /// <summary>The second game's plates on one square (UWTrapRulesUw2.CheckPlates): a thing put down or taken up, as by
    /// peSetter.</summary>
    public static bool CheckPlatesUw2(int piTileX, int piTileY, int piZ, int piMode, UWLevelLoader pOLevelLoader, UWTrapRules.Setter peSetter)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);
        UWTile lOTile = pOLevelLoader != null && pOLevelLoader.CurrentLevel != null ? pOLevelLoader.CurrentLevel.GetTile(piTileX, piTileY) : null;

        return lOWorld != null && lOTile != null
            && UWTrapRulesUw2.CheckPlates(lOTile, piZ, piMode, new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), peSetter));
    }

    /// <summary>The second game's scroll as a firing's presentation (UWSleepUw2.ScrollPresentation), else the world's.</summary>
    /// <summary>The trap host the second game's schedules fire their triggers through: nobody as the setter
    /// (UseTrigger(0L, 0L, ...), G6 part 1); null without a world.</summary>
    public static IUWTrapHost ScheduleTrapHostUw2(UWLevelLoader pOLevelLoader)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        return lOWorld != null ? new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), UWTrapRules.Setter.Thing) : null;
    }

    /// <summary>Fires the trap of a trigger, chain included. See UWTrapRules.FireTraps.</summary>
    public static bool FireTraps(UWObject pOTrigger, UWObject pOSwitchObject, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        // The use triggers of a thing destroyed in the world, by the game's rules (IUWTrapVariant.FireTriggersOfDestroyed:
        // the second game's damage_object's checkTrap kind 4, UseTrigger with the use mode as by the player, G3 part H4).
        return UWGameSession.Current.Game.Traps.FireTriggersOfDestroyed(pOSwitchObject, pOTrigger, new TrapHosts(pOLevelLoader, pOInteraction));
    }

    /// <summary>A bumbled disarm sets the trap off - see UWTrapRules.SetOffDisarmableTrap. The first game's disarm alone
    /// comes here (Interaction); until cleanup plan 2 phase B step 10 a guard for the second game, whose traps were not
    /// built before G3, stood in front of it (fSecondGameWaits) - its own disarm is its trap rules'.</summary>
    public static bool SetOffDisarmableTrap(UWObject pOTrap, UWObject pOTrigger, UWObject pOItem,
        int piTileX, int piTileY, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        return UWTrapRules.SetOffDisarmableTrap(pOTrap, pOTrigger, pOItem, piTileX, piTileY,
            new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>Fires a create-object trap WITHOUT a trigger in front of it - for the
    /// periodic respawn (see RespawnCreatures).</summary>
    public static bool FireTrapInTile(UWObject pOTrap, int piTileX, int piTileY, UWLevelLoader pOLevelLoader)
    {
        // By the game's rules (IUWTrapVariant.FireTrapInTile; the second game's DoWanderingMonsters: a mobile template, its
        // own create rules, silent, G3 part H5).
        return UWGameSession.Current.Game.Traps.FireTrapInTile(pOTrap, piTileX, piTileY, new UWTrapHost(pOLevelLoader, (Interaction)null));
    }

    /// <summary>
    /// The periodic respawning of monsters on the Unity side. The rule - which creation traps
    /// respawn, only those out of the player's way, the one-in-four roll - is engine-free in
    /// UWRespawnRules (P3 of the engine separation, 2026-09-18; after the original since
    /// 2026-09-23). The crowding check belongs to the trap itself (UWTrapRules, the host's
    /// IsSpawnedCreatureNear).
    ///
    /// NO TIMER OF ITS OWN SINCE 2026-10-15: the roll sits in the player's five-minute block
    /// (UWCharacter.OnFiveMinuteBlock, duration_check in the original), which runs on across
    /// levels; until then UWCreatureRespawner counted 504 real seconds from the level's start (audit
    /// round 2, A26 / KR N4). The night calls it as well (UWSleep).
    ///
    /// One pass: from the five-minute block when its roll came up, with the distance test, and
    /// from the night (UWSleep), where the original calls the same routine with 0, which switches
    /// the distance test off - every respawn trap on the level fires (Sleep_ovr143_D1F).
    ///
    /// NO COMPONENT SINCE 2026-10-17 (cleanup step 3.4): this was UWCreatureRespawner.Run, a
    /// MonoBehaviour the level loader added only to hold it. The respawn stays INSIDE the
    /// five-minute block rather than on UWWorldScheduler.EveryPlayerTicks(24): the block's order
    /// (the hunger roll before the respawn roll, the checkup and the natural healing after it) and
    /// its tick counter are the original's, and a separate 24-tick count would draw in another
    /// order and run out of phase with it.
    /// </summary>
    /// <returns>How many traps were fired.</returns>
    public static int RespawnCreatures(UWLevelLoader pOLevelLoader, bool pbAnyDistance)
    {
        if (pOLevelLoader == null || pOLevelLoader.CurrentLevel == null || pOLevelLoader.CurrentLevel.TileData == null)
            return 0;

        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        // The player's tile from the world's player, the motion core's place, in both games (phase E step E3f; the first
        // game took the tile under its character's eye until then, 8 fine units beside the core - the D21 measure).
        return lOWorld == null ? 0 : UWRespawnRules.Run(pOLevelLoader.CurrentLevel, lOWorld.Player.FloorSpot.Tile, pbAnyDistance,
            (pOTrap, piTileX, piTileY) => FireTrapInTile(pOTrap, piTileX, piTileY, pOLevelLoader));
    }

    // ------------------------------------------------- The late triggers' hosts (phase E step E4-8)

    /// <summary>The late triggers' hosts on this loader (IUWLateTriggerHost, phase E step E4-8): what UWMotionHost's
    /// LateUpdate built for the runes, the second game's plates and timers and the move triggers; null without a loader.</summary>
    public static IUWLateTriggerHost LateTriggersOf(UWLevelLoader pOLoader)
    {
        return pOLoader != null ? new LateTriggerHost(pOLoader) : null;
    }

    private sealed class LateTriggerHost : IUWLateTriggerHost
    {
        private readonly UWLevelLoader mOLoader;

        public LateTriggerHost(UWLevelLoader pOLoader)
        {
            mOLoader = pOLoader;
        }

        public IUWSpellHost RuneSpells
        {
            get
            {
                // The second game's alone (its runes; the first game has none).
                return UWVitalsUw2.Current != null ? UWPlayerCasting.Host : null;
            }
        }

        public UWObject CreatureOf(UWCreatureActor pOActor)
        {
            UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;
            UWEntityInfo lOEntity = lOCritter != null ? lOCritter.GetComponentInParent<UWEntityInfo>() : null;

            return lOEntity != null ? lOEntity.ObjectData : null;
        }

        /// <summary>The player's own move triggers, as UWMotionHost fired them until E4-10: the first game's lines to the
        /// interaction's scroll, the second game's to its scroll, no creature and no thing as the setter.</summary>
        public IUWTrapHost PlayerMoves()
        {
            if (!UWGameRun.IsSecondGameWorld)
                return new UWTrapHost(mOLoader, UWScene.Interaction);

            UWWorld lOWorld = UWWorld.Of(mOLoader);

            return lOWorld != null ? new UWTrapHost(mOLoader, UWSleepUw2.ScrollOf(lOWorld), null, 0) : null;
        }

        public IUWTrapHost ByPlayer()
        {
            UWWorld lOWorld = UWWorld.Of(mOLoader);

            return lOWorld != null ? new UWTrapHost(mOLoader, UWSleepUw2.ScrollOf(lOWorld), UWTrapRules.Setter.Player) : null;
        }

        public IUWTrapHost ByCreature(UWCreatureActor pOActor)
        {
            UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;
            UWWorld lOWorld = UWWorld.Of(mOLoader);

            return lOCritter != null && lOWorld != null ? new UWTrapHost(mOLoader, UWSleepUw2.ScrollOf(lOWorld), lOCritter, 0) : null;
        }

        public IUWTrapHost ByMover(UWCreatureActor pOActor, int piThing)
        {
            UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;

            if (!UWGameRun.IsSecondGameWorld)
                return new UWTrapHost(mOLoader, UWScene.Interaction, lOCritter, piThing);

            UWWorld lOWorld = UWWorld.Of(mOLoader);

            return lOWorld != null ? new UWTrapHost(mOLoader, UWSleepUw2.ScrollOf(lOWorld), lOCritter, piThing) : null;
        }

        public UWTilePos RoamingEyeTile
        {
            get
            {
                Camera lOEye = UWRoamingSight.IsAnyRunning ? UWViewpoint.Current : null;

                return lOEye != null ? UWTileQueries.WorldToTile(lOEye.transform.position.x, lOEye.transform.position.z) : UWSpot.Nowhere.Tile;
            }
        }
    }

    // ------------------------------------------------- The host of one firing

    /// <summary>
    /// What one firing of the trap rules sees of the game: the world with this firing's message
    /// channel (null for a silent one, such as the respawn), who set it off and, for the rune of
    /// warding and the damage trap, the creature or thing that did.
    ///
    /// The level, the travel, the player's tile, the messages, the cutscenes and the shake went to
    /// the world (UWWorld) and its presentation in cleanup step 3.1 (2026-10-17); since step 3.6
    /// (the same day) the rules ask the world for them themselves, together with the player's
    /// numbers, the objects, the crowding check and the door of a door trap, and this host keeps
    /// what belongs to the firing (37 -> 19 members). World is the world with the firing's
    /// presentation: the silent scope when there is no channel.
    ///
    /// PER FIRING: it carries the channel and the one who set it off; the long-lived world keeps
    /// none of it.
    /// </summary>
    /// <summary>The hosts a game's entries ask for (IUWTrapHosts): through the interaction (the first game's) or into the
    /// second game's scroll as by a setter.</summary>
    private sealed class TrapHosts : IUWTrapHosts
    {
        private readonly UWLevelLoader mOLoader;

        private readonly Interaction mOInteraction;

        public TrapHosts(UWLevelLoader pOLoader, Interaction pOInteraction)
        {
            mOLoader = pOLoader;
            mOInteraction = pOInteraction;
        }

        public IUWTrapHost ThroughInteraction()
        {
            return new UWTrapHost(mOLoader, mOInteraction);
        }

        public IUWTrapHost IntoScroll(UWTrapRules.Setter peSetter)
        {
            UWWorld lOWorld = UWWorld.Of(mOLoader);

            return lOWorld != null ? new UWTrapHost(mOLoader, UWSleepUw2.ScrollOf(lOWorld), peSetter) : null;
        }
    }

    private sealed class UWTrapHost : IUWTrapHost
    {
        private readonly UWLevelLoader mOLoader;

        private readonly Interaction mOInteraction;

        /// <summary>The world with this firing's presentation (its lines go to mOInteraction, or
        /// nowhere for a silent firing - UWSilentPresentation); null without a loader.</summary>
        private readonly IUWWorld mOWorld;

        private readonly UWCritter mOTriggeringCritter;

        private readonly int miTriggeringThing;

        /// <summary>Who set it off when the host was made for a setter rather than a creature or a thing (null: from those).</summary>
        private readonly UWTrapFiring? mOFiring;

        /// <summary>A firing of the second game by a setter the caller names (a door opened by a creature, a door turned
        /// round by nobody), its lines to pOPresentation.</summary>
        public UWTrapHost(UWLevelLoader pOLoader, IUWPresentation pOPresentation, UWTrapRules.Setter peSetter)
            : this(pOLoader, pOPresentation, null, 0)
        {
            mOFiring = new UWTrapFiring(peSetter == UWTrapRules.Setter.Creature, peSetter == UWTrapRules.Setter.Thing);
        }

        /// <summary>A firing whose lines go to pOPresentation (the second game's scroll), with no Interaction.</summary>
        public UWTrapHost(UWLevelLoader pOLoader, IUWPresentation pOPresentation, UWCritter pOTriggeringCritter, int piTriggeringThing)
        {
            mOLoader = pOLoader;
            mOTriggeringCritter = pOTriggeringCritter;
            miTriggeringThing = piTriggeringThing;
            mOWorld = UWScopedWorld.With(UWWorld.Of(pOLoader), pOPresentation);
        }

        public UWTrapHost(UWLevelLoader pOLoader, Interaction pOInteraction, UWCritter pOTriggeringCritter = null,
            int piTriggeringThing = 0)
        {
            mOLoader = pOLoader;
            mOInteraction = pOInteraction;
            mOTriggeringCritter = pOTriggeringCritter;
            miTriggeringThing = piTriggeringThing;

            UWWorld lOWorld = UWWorld.Of(pOLoader);

            mOWorld = UWScopedWorld.With(lOWorld, UWPresentation.For(lOWorld, pOInteraction));
        }

        public IUWWorld World => mOWorld;

        public UWTrapFiring Firing => mOFiring ?? new UWTrapFiring(mOTriggeringCritter != null, miTriggeringThing != 0, fSetterSpot(),
            mOTriggeringCritter != null ? mOTriggeringCritter.Index : 0);

        /// <summary>The triggering creature's record spot (tile, fine x and y, zpos); Nowhere for a thing or the player.</summary>
        private UWSpot fSetterSpot()
        {
            UWCritterRecord lORecord = mOTriggeringCritter != null ? mOTriggeringCritter.Record : null;

            return lORecord != null ? new UWSpot(new UWTilePos(lORecord.TileX, lORecord.TileY), lORecord.FineX, lORecord.FineY, lORecord.ZPos)
                : UWSpot.Nowhere;
        }

        public bool AlwaysFireCreateObjectTraps => mOLoader != null && mOLoader.AlwaysFireCreateObjectTraps;

        // ------------------------------------------------- Switches and levers

        /// <summary>Advances an eight-position lever by one position, if the used
        /// object is one - see UWHeightLever.</summary>
        public void AdvanceLever(UWObject pOSwitchObject)
        {
            if (mOLoader == null || !mOLoader.TryGetEntity(pOSwitchObject, out UWEntityInfo lOEntity))
                return;

            UWHeightLever lOLever = lOEntity.GetComponent<UWHeightLever>();

            if (lOLever != null)
                lOLever.Advance();
        }

        /// <summary>Original (confirmed by user): the switch itself changes its appearance on every
        /// successful use, in sync with the door opening/closing (see
        /// UWSwitchVisual).</summary>
        public void ToggleSwitchVisual(UWObject pOSwitchObject)
        {
            // Move triggers have no clicked object and therefore no visual either.
            if (pOSwitchObject == null || mOLoader == null)
                return;

            if (mOLoader.TryGetEntity(pOSwitchObject, out UWEntityInfo lOEntity))
                lOEntity.GetComponent<UWSwitchVisual>()?.Toggle();
        }

        // ------------------------------------------------- The terrain change

        public void RebuildGeometry()
        {
            if (mOLoader != null)
                mOLoader.RebuildGeometry();
        }

        public void OnObjectHeightChanged(UWObject pOObject, int piOldZPos)
        {
            if (pOObject != null && mOLoader != null && mOLoader.TryGetEntity(pOObject, out UWEntityInfo lOEntity))
                lOEntity.transform.position += Vector3.up * (UWUnits.ZPosToWorld(pOObject.ZPos) - UWUnits.ZPosToWorld(piOldZPos));
        }

        public void SpawnPendingObjectsInTile(int piTileX, int piTileY)
        {
            if (mOLoader != null)
                mOLoader.SpawnPendingObjectsInTile(piTileX, piTileY);
        }

        // ------------------------------------------------- The one who set it off

        /// <summary>A damage trap set off by a thing in flight: destroyed if the hit wears it out,
        /// untouched otherwise (UWMissiles.StrikeThing, through IUWWorld.Damage since cleanup step
        /// 3.3, 2026-10-17).</summary>
        public void StrikeTriggeringThing(int piDamage)
        {
            if (miTriggeringThing == 0 || mOWorld == null)
                return;

            mOWorld.Damage(UWDamageTarget.InFlight(miTriggeringThing), UWBlow.Trap(piDamage, UWDamageTypes.Physical));
        }

        // ------------------------------------------------- Traps that are engine work

        /// <summary>A trap's missile on the core's values (UWTrapEffects, E9b): the flight from the spot
        /// (UWMissileWorld.LaunchFromSpot, nobody's), the game's sound at the spot when there is one.</summary>
        public bool LaunchMissile(UWObject pOFrom, UWTrapLaunch pOLaunch)
        {
            if (mOLoader == null || pOFrom == null)
                return false;

            UWProjectileFlight lOFlight = UWMissiles.Ensure(mOLoader).LaunchFromSpot(pOLaunch.ItemId, pOLaunch.TileX, pOLaunch.TileY,
                pOLaunch.XPos, pOLaunch.YPos, pOLaunch.ZPos, pOLaunch.Heading, pOLaunch.Pitch, pOLaunch.SpeedByte,
                pOLaunch.BaseDamage, pOLaunch.DamageType, pOLaunch.ImpactId);

            if (lOFlight == null)
                return false;

            if (pOLaunch.Sound >= 0)
                UWAudioService.PlayEffectAt(pOLaunch.Sound, UWViewpoint.SubTileToWorld(pOLaunch.TileX, pOLaunch.TileY, pOFrom),
                    pOLaunch.Volume);

            return true;
        }

        /// <summary>The player's own spell by class (UWPlayerCasting.ByClass, the icons after it).</summary>
        public bool CastOnPlayer(int piMajorClass, int piMinorClass)
        {
            return UWPlayerCasting.ByClass(piMajorClass, piMinorClass);
        }

        /// <summary>crystal_ball's view (UWTrapEffects.CrystalBall decided the square and the end): lit at level 6
        /// (set_light(6) before it; UWLighting.BeginCrystalBallLight, 2026-10-15), the light back before pOEnded - the
        /// core's status pass, both games' since E9b.</summary>
        public bool ShowVision(UWObject pOTrap, int piTileX, int piTileY, System.Action pOEnded)
        {
            Vector3 lOPosition = UWViewpoint.SubTileToWorld(piTileX, piTileY, pOTrap);
            UWLighting lOLighting = UWScene.Lighting;

            if (lOLighting != null)
                lOLighting.BeginCrystalBallLight();

            return UWRemoteCamera.Ensure().Begin(UWRemoteCamera.TrapPriority,
                lOPosition, UWHeadings.EighthToDegrees(pOTrap.Heading), 0f, true,
                () =>
                {
                    if (lOLighting != null)
                        lOLighting.EndCrystalBallLight();

                    pOEnded?.Invoke();
                }) > 0;
        }

        public IUWScheduleHost Schedules => UWScheduleHostUw2.ForTraps(mOLoader);

        public void SleepByTrap(int piHow)
        {
            UWSleepUw2 lOSleep = UWSleepUw2.Current;

            if (lOSleep == null)
                return;

            if (piHow == 1)
                lOSleep.InBedroll();
            else if (piHow == 2)
                lOSleep.InBed();
            else
                lOSleep.OnTheGround();
        }

        // ------------------------------------------------- Through this firing's channel

        public bool BeginConversation(int piSlot)
        {
            return mOInteraction != null && mOInteraction.BeginConversation(piSlot);
        }

        public bool TalkTo(UWObject pONpcData)
        {
            // The second game's session talks through its own screen (as UWCreatureWorld.Talk): the first game's
            // Interaction is not there, and a trap's talk never opened (per user, 2026-11-17, test 68.2: the pit fighter
            // did not speak when the player ran from the fight).
            if (UWGameRun.IsSecondGame)
            {
                if (pONpcData == null || UWGameScreenUw2.Current == null || UWConversationScreenUw2.IsOpen || mOLoader == null
                    || !mOLoader.TryGetEntity(pONpcData, out UWEntityInfo lOEntity))
                    return false;

                UWSessionControllerUw2.Current.TalkTo(lOEntity);

                return true;
            }

            return mOInteraction != null && mOInteraction.TryTalkToNpcData(pONpcData);
        }

        public void FlagEndGame(int piMode)
        {
            UWGameSession.Current.FlagEndGame(piMode);
        }
    }
}
