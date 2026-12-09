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

    /// <summary>For Interaction.cs: the player has USED pOObject (switch, double door,
    /// ...). Looks up the chain object -> a_use trigger -> trap and fires it.</summary>
    public static bool TryFireSwitch(UWObject pOObject, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        bool lbFired = UWTrapRules.TryFireSwitch(pOObject, new UWTrapHost(pOLevelLoader, pOInteraction));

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

    /// <summary>For Interaction.cs: the player has LOOKED AT pOObject. Looks up the chain
    /// object -> a_look trigger -> trap.</summary>
    /// <param name="piSearchSkill">The player's Search skill. Only hidden
    /// triggers ask for it, see UWTrapRules.</param>
    public static bool TryFireLookTrigger(UWObject pOObject, UWLevelLoader pOLevelLoader, Interaction pOInteraction, int piSearchSkill)
    {
        return UWTrapRules.TryFireLookTrigger(pOObject, new UWTrapHost(pOLevelLoader, pOInteraction), piSearchSkill);
    }

    /// <summary>A carried thing was used: its use trigger, as UseObj's checkTrap with mode 4 (UWTrapRules.TryFireCarriedUseTrigger).</summary>
    public static bool TryFireCarriedUseTrigger(UWObject pOObject, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        return UWTrapRules.TryFireCarriedUseTrigger(pOObject, new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>True Sight's look: the first look trigger anywhere in the chain (UWTrapRules.TryFireLookTriggerInChain).</summary>
    public static bool TryFireLookTriggerInChain(UWObject pOObject, UWLevelLoader pOLevelLoader, Interaction pOInteraction, int piSearchSkill)
    {
        return UWTrapRules.TryFireLookTriggerInChain(pOObject, new UWTrapHost(pOLevelLoader, pOInteraction), piSearchSkill);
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

        return new UWTrapHost(pOLevelLoader, pOInteraction).FireSpellTrap(pOThing, pOThing.TileX, pOThing.TileY,
            piMajorClass, piMinorClass);
    }

    /// <summary>One action of the bullfrog puzzle without a trap object - the wand of the Frog
    /// resets it. See UWTrapRules.FireBullfrog.</summary>
    public static void FireBullfrog(int piMode, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        UWTrapRules.FireBullfrog(piMode, new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>an_open trigger: fires when a door is opened. See UWTrapRules.TryFireOpenTrigger.</summary>
    public static bool TryFireOpenTrigger(UWObject pODoorData, UWLevelLoader pOLevelLoader, Interaction pOInteraction,
        UWTrapRules.Setter peOpener)
    {
        return UWTrapRules.TryFireOpenTrigger(pODoorData, new UWTrapHost(pOLevelLoader, pOInteraction), peOpener);
    }

    /// <summary>For UWInventory: the player has PICKED UP pOObject. See
    /// UWTrapRules.TryFirePickUpTrigger.</summary>
    public static bool TryFirePickUpTrigger(UWObject pOObject, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        return UWTrapRules.TryFirePickUpTrigger(pOObject, new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>Fires a move trigger (a_move trigger) - it lies in the tile itself and fires when
    /// the player's motion touches it (UWMotionHost.TriggerMove).</summary>
    public static bool TryFireMoveTrigger(UWObject pOTrigger, UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        return UWTrapRules.TryFireMoveTrigger(pOTrigger, new UWTrapHost(pOLevelLoader, pOInteraction));
    }

    /// <summary>
    /// THE SECOND GAME'S MOVE TRIGGER (G3 part H1, 2026-11-13): UseTrigger with mode 0 on its own rules
    /// (UWTrapRulesUw2), the player as the setter unless a creature (pOCritter) or a thing in flight (piThingIndex) moved
    /// into it. Its lines go to the second game's scroll.
    /// </summary>
    public static bool TryFireMoveTriggerUw2(UWObject pOTrigger, UWLevelLoader pOLevelLoader, UWCritter pOCritter, int piThingIndex)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        if (lOWorld == null)
            return false;

        return UWTrapRulesUw2.UseTrigger(null, pOTrigger, UWTrapRulesUw2.MoveMode,
            new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), pOCritter, piThingIndex));
    }

    /// <summary>The second game's RemoveTrap with the player at work (UWTrapRulesUw2.RemoveTrap, G3 part H2): its lines in
    /// the scroll, a fumbled one sets the trigger off. Null when the thing holds no trap to disarm.</summary>
    public static UWSkillCheck.ResultEnum? RemoveTrapUw2(UWObject pOThing, int piSkill, UWLevelLoader pOLevelLoader)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        return lOWorld != null ? UWTrapRulesUw2.RemoveTrap(pOThing, piSkill, new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), null, 0)) : null;
    }

    /// <summary>The second game's checkTrap (UWTrapRulesUw2.CheckTrap, G3 parts H2 and H4): the triggers in a thing's chain
    /// for a pick-up, a use, a look, an open, a close or an unlock, as by peSetter (the player, a creature, or a thing or
    /// nobody). piSearchSkill: the Search a look trigger with a z asks for.</summary>
    public static void CheckTrapUw2(UWObject pOObject, int piMode, int piTileX, int piTileY, UWLevelLoader pOLevelLoader,
        UWTrapRules.Setter peSetter = UWTrapRules.Setter.Player, int piSearchSkill = 0)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        if (lOWorld != null)
            UWTrapRulesUw2.CheckTrap(pOObject, piMode, piTileX, piTileY, new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), peSetter),
                piSearchSkill);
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

    /// <summary>The second game's UseTrigger for one trigger, as by the player (Reveal's look trigger, a destroyed thing's
    /// use triggers).</summary>
    public static bool UseTriggerUw2(UWObject pOStart, UWObject pOTrigger, int piMode, UWLevelLoader pOLevelLoader, int piSearchSkill = 0)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);

        return lOWorld != null && UWTrapRulesUw2.UseTrigger(pOStart, pOTrigger, piMode,
            new UWTrapHost(pOLevelLoader, UWSleepUw2.ScrollOf(lOWorld), UWTrapRules.Setter.Player), piSearchSkill);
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

    /// <summary>
    /// Angers every member of a race around a tile and reports how many there were.
    ///
    /// Used by THEFT (see UWWorldPickup.ReportTheft): whoever picks up someone else's
    /// property upsets those present of the same race - within seven tiles back and eight
    /// forward of the item, the original's area (UWCritterRules.TheftAreaBack/Forward; until
    /// 2026-09-23 seven in each direction after the reference).
    ///
    /// SIGHT RANGE AND LINE OF SIGHT are checked as well since 2026-09-16
    /// (UWCritter.CanSeeTheftAt): the area alone let every goblin of a camp complain at
    /// once, three messages where the original prints one (per user). The line of sight is the
    /// original's tile line (UWTilePath.TestBetweenPoints) since 2026-09-23, for trespassing too.
    ///
    /// WHO MINDS IT AND WHAT HE SAYS follow the original since 2026-09-23
    /// (UWCritterRules.MindsTheft, AngerNPCByIllegalAction_ovr104_C37): the owner's bit 5 and the
    /// creatures with a locked attitude, the knights once the player is one of them, one step
    /// of goodwill less for everyone who sees it - also for one already hostile - and the
    /// message by the NEW attitude, "angered", "annoyed" or "notes". piOwner is the full
    /// six-bit owner value.
    /// </summary>
    /// <remarks>WHERE THEY LOOK: at the item itself - its sub-tile spot on the centre tile and
    /// its zpos plus COMOBJ height plus 12 (UWCritterRules.GetTheftSightZ), since
    /// 2026-09-23.</remarks>
    public static int AngerRaceAround(int piOwner, UWObject pOItem, UWTilePos pOCentreTile,
        UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        if (pOItem == null)
            return 0;

        int liZ = UWCritterRules.GetTheftSightZ(pOItem.ZPos, fGetHeight(pOItem.ID, pOLevelLoader));

        return fAngerRace(piOwner, pOCentreTile, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward,
            (pOCentreTile.X << 3) + pOItem.XPos, (pOCentreTile.Y << 3) + pOItem.YPos, liZ,
            pOLevelLoader, fSayTo(pOInteraction), false);
    }

    /// <summary>The first game's lines go to its Interaction (null: none).</summary>
    private static System.Action<string> fSayTo(Interaction pOInteraction)
    {
        return pOInteraction != null ? new System.Action<string>(pOInteraction.AddMessage) : null;
    }

    /// <summary>
    /// player_grabbed for the second game (uw2 critter/CRITTIME.C; G4 rest part 3, 2026-11-16): the same search as the
    /// first game's (MindsTheft without the knights, who are the first game's; the sight and the line to the seen
    /// point), the area of the first game's theft (process_area from x - 7, 0xF wide), lines from block 1 0xF0 + the new
    /// attitude to pfSay. Afterwards the thing belongs to nobody when its owner &amp; 0x1F is at most 0x1D, and a
    /// container's contents too (clear_owner). pOThing null: player_did_bad - the player is the stolen thing, seen at
    /// his spot, and nothing is cleared. Returns how many were angered.
    /// </summary>
    public static int AngerRaceAroundUw2(int piOwner, UWObject pOThing, UWTilePos pOCentreTile, int piSeenX8, int piSeenY8,
        int piSeenZ, UWLevelLoader pOLevelLoader, System.Action<string> pfSay)
    {
        int liAngered = fAngerRace(piOwner, pOCentreTile, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward, piSeenX8, piSeenY8, piSeenZ,
            pOLevelLoader, pfSay, true);

        if (pOThing != null && piOwner != 0)
        {
            if ((pOThing.Owner & UWCritterRules.TheftOwnerRaceMask) <= Uw2ClearOwnerLimit && fCanOwn(pOThing.ID, pOLevelLoader))
                pOThing.Owner = 0;

            if (pOThing.GetCategory() == UWObject.ObjectCategoryEnum.Containers && pOThing.Contents != null)
                foreach (UWObject lOIn in pOThing.Contents)
                    if (fCanOwn(lOIn.ID, pOLevelLoader))
                        lOIn.Owner = 0;
        }

        return liAngered;
    }

    /// <summary>player_grabbed clears the owner while owner &amp; 0x1F is at most 0x1D (the first game: 0x1B).</summary>
    private const int Uw2ClearOwnerLimit = 0x1D;

    /// <summary>player_grabbed(obj, 0) for the second game: a thing that can have an owner and has one, seen at its own
    /// spot (its eighth, zpos plus COMOBJ height plus 12). Returns how many were angered.</summary>
    public static int PlayerGrabbedUw2(UWObject pOItem, UWLevelLoader pOLevelLoader, System.Action<string> pfSay)
    {
        if (pOItem == null || pOItem.Owner == 0 || !fCanOwn(pOItem.ID, pOLevelLoader))
            return 0;

        return AngerRaceAroundUw2(pOItem.Owner, pOItem, new UWTilePos(pOItem.TileX, pOItem.TileY),
            (pOItem.TileX << 3) + pOItem.XPos, (pOItem.TileY << 3) + pOItem.YPos,
            UWCritterRules.GetTheftSightZ(pOItem.ZPos, fGetHeight(pOItem.ID, pOLevelLoader)), pOLevelLoader, pfSay);
    }

    /// <summary>player_did_bad(owner) for the second game (DumpTheBag, the book, hack 5's trap host): the player is
    /// the stolen thing, seen at his spot as the first game's trespass sees him. Returns how many were angered.</summary>
    public static int PlayerDidBadUw2(int piOwner, UWLevelLoader pOLevelLoader, System.Action<string> pfSay)
    {
        UWWorld lOWorld = UWWorld.Of(pOLevelLoader);
        UWSpot lOPlayer = lOWorld != null ? lOWorld.Player.FloorSpot : UWSpot.Nowhere;

        if (piOwner == 0 || !lOPlayer.IsOnMap)
            return 0;

        return AngerRaceAroundUw2(piOwner, null, lOPlayer.Tile, lOPlayer.EighthsX, lOPlayer.EighthsY,
            UWCritterRules.GetTheftSightZ(lOPlayer.ZPos, fGetHeight(UWObjectMechanics.AdventurerObjectId, pOLevelLoader)), pOLevelLoader, pfSay);
    }

    /// <summary>COMOBJ's can_own.</summary>
    private static bool fCanOwn(int piObjectId, UWLevelLoader pOLevelLoader)
    {
        UWCommonObjectProperties.Entry lOEntry;

        return pOLevelLoader != null && pOLevelLoader.UWDataImporter != null && pOLevelLoader.UWDataImporter.CommonObjectProperties != null
            && pOLevelLoader.UWDataImporter.CommonObjectProperties.TryGet(piObjectId, out lOEntry) && lOEntry.CanHaveOwner;
    }

    /// <summary>An object's height from COMOBJ.DAT, 0 if unknown.</summary>
    private static int fGetHeight(int piObjectId, UWLevelLoader pOLevelLoader)
    {
        UWCommonObjectProperties.Entry lOEntry;

        return pOLevelLoader != null && pOLevelLoader.UWDataImporter != null
            && pOLevelLoader.UWDataImporter.CommonObjectProperties != null
            && pOLevelLoader.UWDataImporter.CommonObjectProperties.TryGet(piObjectId, out lOEntry)
            ? lOEntry.Height : 0;
    }

    /// <summary>The shared search of theft and trespassing: every creature that minds the
    /// owner (UWCritterRules.MindsTheft), whose tile lies within piTilesBack below and
    /// piTilesForward above the centre on both axes, and who sees the centre tile, loses
    /// goodwill and says so by its new attitude. Returns how many were angered.</summary>
    private static int fAngerRace(int piOwner, UWTilePos pOCentreTile, int piTilesBack, int piTilesForward,
        int piSeenX8, int piSeenY8, int piSeenZ, UWLevelLoader pOLevelLoader, System.Action<string> pfSay, bool pbSecondGame)
    {
        if (piOwner == 0 || pOLevelLoader == null || pfSay == null)
            return 0;

        // The knights' exception is the first game's (quest 32); the second game has none.
        int liKnightQuest = pbSecondGame ? 0 : UWQuestFlags.Get(UWCritterRules.TheftKnightQuest);

        // The creatures of the area through the world (cleanup step 3.2, 2026-10-17; before, a scene
        // search here): every one with its object whose BODY's tile lies within piTilesBack below
        // and piTilesForward above the centre on both axes - the body's tile, the record's since 2026-12-01
        // (UWWorld.RefOf; the transform's, the gliding picture's, until then).
        List<UWCritter> lOCritters = new List<UWCritter>();

        UWWorld.Of(pOLevelLoader).FindCritters(
            UWTileArea.Around(pOCentreTile, piTilesBack, piTilesForward, UWCreatureTile.Body),
            UWCreatureFilter.HasObject, lOCritters);

        int liAngered = 0;

        for (int liAt = 0; liAt < lOCritters.Count; liAt++)
        {
            UWCritter lOCritter = lOCritters[liAt];

            // Its object, as the search found it (UWWorld.RefOf: the entity on its own object).
            UWEntityInfo lOInfo = lOCritter.GetComponent<UWEntityInfo>();

            if (!UWCritterRules.MindsTheft(piOwner, fGetRace(lOInfo.ObjectData.ID, pOLevelLoader),
                    lOCritter.IsAttitudeLocked, liKnightQuest))
                continue;

            // Only whoever actually SEES it gets angry - see UWCritter.CanSeeTheftAt. The
            // area of the search is just the coarse pre-selection, as in the reference.
            if (!lOCritter.CanSeeTheftAt(piSeenX8, piSeenY8, piSeenZ))
                continue;

            int liAttitude = lOCritter.Anger();

            if (liAttitude < 0)
                continue;

            liAngered++;

            // The creature's name as the message scroll prints it: "a goblin", not the raw
            // "a_goblin" of the string block. The reference prints the same a_name, but its
            // strings already come resolved (thief.AngerNPCByIllegalAction). Noticed on the
            // theft message, which in the original reads "a goblin is angered by your action."
            // (per user, 2026-09-16). The sentence is UWItemMessages.Angered's.
            pfSay(UWItemMessages.Angered(pOLevelLoader.UWDataImporter, lOInfo.ObjectData.ID, liAttitude,
                pOLevelLoader.UWDataImporter.GameData.Profile.Texts.TheftMessageBase));
        }

        return liAngered;
    }

    /// <summary>Does the creature belong to this race? The race is the shared name from
    /// CRIT.DAT - all goblins share it, whatever object number they carry.</summary>
    /// <summary>A creature's race, the critter table's general type (byte 9); -1 unknown.</summary>
    private static int fGetRace(int piObjectId, UWLevelLoader pOLevelLoader)
    {
        if (pOLevelLoader.UWDataImporter == null || pOLevelLoader.UWDataImporter.ObjectClassProperties == null)
            return -1;

        UWObjectClassProperties.Critter lOCritter;

        return pOLevelLoader.UWDataImporter.ObjectClassProperties.TryGetCritter(piObjectId, out lOCritter)
            ? lOCritter.GenericNameIndex
            : -1;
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
                UWWorld lOWorld = UWWorld.Of(mOLoader);

                return lOWorld != null && UWVitalsUw2.Current != null
                    ? new UWSpellHostUw2(UWVitalsUw2.Current, mOLoader, UWSleepUw2.ScrollOf(lOWorld)) : null;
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

        public void MoveCreaturesWithFloor(int piTileX, int piTileY, int piOldZPos, int piNewZPos)
        {
            foreach (UWCritter lOCritter in UWCritter.Active)
            {
                UWCritterRecord lORecord = lOCritter != null ? lOCritter.Record : null;

                if (lORecord == null || lORecord.TileX != piTileX || lORecord.TileY != piTileY)
                    continue;

                bool lbMoves = piNewZPos > piOldZPos ? lORecord.ZPos < piNewZPos : lORecord.ZPos == piOldZPos;

                if (!lbMoves)
                    continue;

                int liWas = lORecord.ZPos;

                lORecord.ZPos = piNewZPos;
                lOCritter.transform.position += Vector3.up * (UWUnits.ZPosToWorld(piNewZPos) - UWUnits.ZPosToWorld(liWas));
            }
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

        /// <summary>A damage trap set off by a creature: the quality on its hit points
        /// (DamageTrap_ovr107_CB2 -> DamageObject, type 4).</summary>
        public void DamageTriggeringCreature(int piDamage)
        {
            // whack_thing: damage_item with no attacker (UWBlow.Trap).
            if (mOTriggeringCritter != null)
                fDamage(UWWorld.TargetOf(mOTriggeringCritter, mOTriggeringCritter.Damageable),
                    UWBlow.Trap(piDamage, UWDamageTypes.Physical));
        }

        /// <summary>A blow of this firing through the world (cleanup step 3.3, 2026-10-17).</summary>
        private void fDamage(UWDamageTarget pOTarget, UWBlow pOBlow)
        {
            if (mOWorld != null)
                mOWorld.Damage(pOTarget, pOBlow);
        }

        /// <summary>The rune of warding hits the creature; the message names the direction
        /// in which it happened, seen from the player.</summary>
        public void ApplyWardDamage(int piDamage, int piWardMessage, int piFirstDirectionMessage)
        {
            if (mOTriggeringCritter == null)
                return;

            // The ward hands its damage to whack_thing, which has no attacker: the creature does
            // not learn who laid the rune (UWBlow.Ward).
            fDamage(UWWorld.TargetOf(mOTriggeringCritter, mOTriggeringCritter.Damageable), UWBlow.Ward(piDamage));

            // FROM WHERE THE PLAYER STANDS, the motion core's place (the world's player; decision D21 of cleanup plan 2, a
            // candidate of phase E step E2d, 2026-12-04) - from the eye's object until then, up to 8 fine units beside it.
            // Without a body there is no direction to name.
            IUWPlayerAvatar lIPlayer = mOWorld != null ? mOWorld.Player : null;
            IUWPresentation lOShown = mOWorld != null ? mOWorld.Presentation : null;

            if (lOShown == null || !lOShown.ShowsMessages || lIPlayer == null || !lIPlayer.HasBody)
                return;

            lIPlayer.GetEyePosition(out float lfPlayerX, out float lfPlayerZ);

            Vector3 lOCreature = mOTriggeringCritter.transform.position;
            Vector3 lOAway = new Vector3(lOCreature.x - lfPlayerX, 0f, lOCreature.z - lfPlayerZ);

            lOShown.AddMessage(lOShown.GetGeneralMessage(piWardMessage)
                + lOShown.GetGeneralMessage(piFirstDirectionMessage + UWLevelLoader.HeadingFromDirection(lOAway)));
        }

        // ------------------------------------------------- Traps that are engine work

        public bool FireArrowTrap(UWObject pOTrap, int piTileX, int piTileY)
        {
            return UWTriggerSystem.fFireArrowTrap(pOTrap, piTileX, piTileY, mOLoader, mOInteraction);
        }

        /// <summary>do_spell's SPELLC_HEAL and SPELLC_SPECIAL (uw1 include/combat.h).</summary>
        private const int HealSpellClass = 4;

        private const int SpecialSpellClass = 13;

        /// <summary>See UWTrapRules.fFireSpellTrap for the two special classes.</summary>
        public bool FireSpellTrap(UWObject pOTrap, int piTileX, int piTileY, int piMajorClass, int piMinorClass)
        {
            // The second game casts on its own magic with the trap as the caster (UWTrapRulesUw2.fFireSpell decided
            // that the class does something).
            if (UWGameRun.IsSecondGame)
                return fFireSpellTrapUw2(pOTrap, piTileX, piTileY, piMajorClass, piMinorClass);

            // The move trigger only knows the Interaction if it finds it on the touching collider.
            // When it was missing, the projectile stayed pending and the player got the
            // targeting cursor and could throw the fireball himself (per user, level 5, 14/45,
            // 2026-09-13).
            Interaction lOInteraction = mOInteraction != null
                ? mOInteraction : UWScene.Interaction;

            // False when no cutscene player is there to show it.
            if (piMajorClass == UWTrapRules.CutsceneMajorClass)
                return mOWorld != null && mOWorld.Presentation.PlayCutscene(piMinorClass);

            // THE TRAP IS THE CASTER (uw1 event/TRIGGER.C:291-295 inanimate_spell, event/WORLDEV.C:299-308 do_spell with the
            // trap as who; cleanup plan 2, G21, 2026-11-27): an area, a summoning or another spell works from the trap's spot
            // and facing, through the creature-like host the second game uses; the spells only the player himself can hold
            // (light, motion, armour, protection, mana) do nothing then, as do_spell's who == ThePlayer tests have it. The
            // missile keeps its launch from the trap below, the healing goes to the one who set it off, the special spells
            // (the hallucination, the bullfrog) act on the player as do_spell does them whoever casts. Until then every class
            // went through the player's runes. Latent: the only spell trap of the shipped game is the fireball on level 5.
            if (piMajorClass != UWTrapRules.ProjectileMajorClass && piMajorClass != HealSpellClass && piMajorClass != SpecialSpellClass
                && mOWorld != null && pOTrap != null)
            {
                UWSpot lOSpot = new UWSpot(new UWTilePos(piTileX, piTileY), pOTrap.XPos, pOTrap.YPos, pOTrap.ZPos);
                IUWSpellHost lIHost = new UWCreatureSpellHost(mOWorld, UWCastContext.Creature(0, lOSpot, (pOTrap.Heading & 7) << 5),
                    piProjectile => { });

                return UWSpellCasting.ApplyEffect(new UWRunicMagic.Spell(-1, piMajorClass, piMinorClass, 0), true, lIHost);
            }

            UWGameUI lOUi = UWScene.GameUi;

            if (lOUi == null || !lOUi.Runes.CastSpellByClass(piMajorClass, piMinorClass))
                return false;

            if (piMajorClass != UWTrapRules.ProjectileMajorClass || lOInteraction == null)
                return true;

            if (fLaunchTrapProjectile(pOTrap, piTileX, piTileY, lOInteraction))
                return true;

            lOInteraction.CancelPendingProjectile();

            return false;
        }

        /// <summary>
        /// THE SECOND GAME'S SPELL TRAP (G3 part H1b, 2026-11-13): do_spell with the trap as the caster. A cutscene
        /// plays; a missile (class 5, release_missile) leaves the trap's spot along its heading; a special spell (class
        /// 13: the hallucination, Map Area) acts on the player as special_spells does whoever casts it, so it goes
        /// through the player's spell host; the rest (Tremor and the latent area, target and summoning classes) through
        /// a creature-like host standing at the trap's spot, facing its heading, whose missiles leave from the trap.
        /// </summary>
        private bool fFireSpellTrapUw2(UWObject pOTrap, int piTileX, int piTileY, int piMajorClass, int piMinorClass)
        {
            if (mOWorld == null || mOLoader == null)
                return false;

            if (piMajorClass == UWTrapRules.CutsceneMajorClass)
                return mOWorld.Presentation.PlayCutscene(piMinorClass);

            if (piMajorClass == UWTrapRules.ProjectileMajorClass)
                return fLaunchTrapMissileUw2(pOTrap, piTileX, piTileY, mOWorld.Session.Game.Magic.GetProjectileId(piMinorClass & 0x3F));

            UWRunicMagic.Spell lOSpell = new UWRunicMagic.Spell(-1, piMajorClass, piMinorClass, 0);
            IUWSpellHost lIHost;

            if (piMajorClass == UWSpecialSpellRulesUw2.MajorClass)
            {
                if (UWVitalsUw2.Current == null)
                    return false;

                lIHost = new UWSpellHostUw2(UWVitalsUw2.Current, mOLoader,
                    mOWorld is UWWorld lOUnityWorld ? UWSleepUw2.ScrollOf(lOUnityWorld) : mOWorld.Presentation);
            }
            else
            {
                UWSpot lOSpot = new UWSpot(new UWTilePos(piTileX, piTileY), pOTrap.XPos, pOTrap.YPos, pOTrap.ZPos);

                lIHost = new UWCreatureSpellHost(mOWorld, UWCastContext.Creature(0, lOSpot, (pOTrap.Heading & 7) << 5),
                    piProjectile => fLaunchTrapMissileUw2(pOTrap, piTileX, piTileY, piProjectile));
            }

            return UWSpellCasting.ApplyEffect(lOSpell, true, lIHost);
        }

        /// <summary>release_missile from a trap (spell_fire for an object): the trap's spot on the target square, flat,
        /// along the trap's heading (UWTrapRules.SpellTrapMissileHeading), the projectile's own damage and speed, with
        /// the game's launch sound; nobody's missile.</summary>
        private bool fLaunchTrapMissileUw2(UWObject pOTrap, int piTileX, int piTileY, int piProjectile)
        {
            UWDataImport.DataImport lOData = mOLoader.UWDataImporter;

            if (piProjectile < 0 || lOData == null || lOData.ObjectProperties == null)
                return false;

            UWProjectileFlight lOFlight = UWMissiles.Ensure(mOLoader).LaunchFromSpot(piProjectile, piTileX, piTileY,
                pOTrap.XPos & 7, pOTrap.YPos & 7, pOTrap.ZPos, UWTrapRules.SpellTrapMissileHeading(pOTrap), 0,
                lOData.ObjectProperties.GetRangedSpeed(piProjectile), lOData.ObjectProperties.GetRangedDamage(piProjectile),
                UWRunicMagic.GetProjectileDamageType(piProjectile, lOData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(piProjectile));

            if (lOFlight == null)
                return false;

            int liLaunchSound = mOWorld.Session.Game.Combat.SpellMissileLaunchSound(piProjectile);

            UWAudioService.PlayEffectAt(liLaunchSound, UWViewpoint.SubTileToWorld(piTileX, piTileY, pOTrap),
                mOWorld.Session.Game.Combat.MissileLaunchVolume(liLaunchSound, piProjectile));

            return true;
        }

        /// <summary>Sends the pending projectile from the trap along the trap's heading - see
        /// UWTrapRules.SpellTrapMissileHeading. As with the arrow trap, the start point is the
        /// trigger's target tile with the trap's sub-tile position and height. The trap itself
        /// need not lie in a tile list, its TileX/TileY is not reliable.</summary>
        private static bool fLaunchTrapProjectile(UWObject pOTrap, int piTileX, int piTileY, Interaction pOInteraction)
        {
            return pOInteraction.LaunchPendingSpellFromSpot(piTileX, piTileY, pOTrap.XPos & 7, pOTrap.YPos & 7, pOTrap.ZPos,
                UWTrapRules.SpellTrapMissileHeading(pOTrap));
        }

        /// <summary>See UWTrapRules.fFireCameraTrap: the tile has been decided there.</summary>
        public bool FireCameraTrap(UWObject pOTrap, int piTileX, int piTileY)
        {
            Vector3 lOPosition = UWViewpoint.SubTileToWorld(piTileX, piTileY, pOTrap);

            // The vision is lit at level 6 (crystal_ball, PLAYER.C: set_light(6) before it;
            // UWLighting.BeginCrystalBallLight, 2026-10-15). When the vision ends the original
            // runs its status pass (FixPlayerEquips after cameras_fade), which gives the player
            // his own light back and where a worn curse strikes (2026-10-13).
            UWLighting lOLighting = UWScene.Lighting;

            if (lOLighting != null)
                lOLighting.BeginCrystalBallLight();

            return UWRemoteCamera.Ensure().Begin(UWRemoteCamera.TrapPriority,
                lOPosition, UWHeadings.EighthToDegrees(pOTrap.Heading), 0f, true,
                () =>
                {
                    if (lOLighting != null)
                        lOLighting.EndCrystalBallLight();

                    // The first game's pass alone, as until phase E step E3f (the second game's vision ends
                    // without one here; whether its original passes after the fade is not read).
                    if (!UWGameRun.IsSecondGameWorld)
                        UWSessionPlayer.Current?.Host?.RequestStatusPass();
                }) > 0;
        }

        /// <summary>Trespassing: the search area is centred on the PLAYER (see
        /// UWTrapRules.fFireTrespassTrap for why it is lopsided).</summary>
        public int AngerRaceNearPlayer(int piOwner, int piTilesBack, int piTilesForward)
        {
            // TrespassTrap_ovr107_11B9 hands the routine the PLAYER object, so they look at the
            // player's spot in eighths and at his zpos plus the player object's height plus 12,
            // as for a stolen item (UWCritterRules.GetTheftSightZ).
            // The cell the point lies in, the original's (pos >> 5) & 7 - not the nearest stored
            // spot (UWTileQueries.WorldToEighthFloor, decision 21 of the cleanup plan); the zpos
            // is the floor's under the eye, clamped. That is the avatar's FloorSpot since cleanup
            // step 3.1 (2026-10-17), Nowhere without a view, as this answered 0 without a camera.
            UWSpot lOPlayer = mOWorld != null ? mOWorld.Player.FloorSpot : UWSpot.Nowhere;

            if (!lOPlayer.IsOnMap)
                return 0;

            // The player object WHILE PLAYING is 127, "an adventurer", height 23 - on disk slot 1
            // holds 63 with height 0 (UWObjectMechanics.AdventurerObjectId).
            return fAngerRace(piOwner, lOPlayer.Tile, piTilesBack, piTilesForward, lOPlayer.EighthsX, lOPlayer.EighthsY,
                UWCritterRules.GetTheftSightZ(lOPlayer.ZPos, fGetHeight(UWObjectMechanics.AdventurerObjectId, mOLoader)),
                mOLoader, mOInteraction != null ? fSayTo(mOInteraction) : (mOWorld != null ? new System.Action<string>(mOWorld.Presentation.AddMessage) : null),
                UWGameRun.IsSecondGame);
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

                UWGameScreenUw2.Current.TalkTo(lOEntity);

                return true;
            }

            return mOInteraction != null && mOInteraction.TryTalkToNpcData(pONpcData);
        }

        public void FlagEndGame(int piMode)
        {
            UWGameSession.Current.FlagEndGame(piMode);
        }
    }

    // ------------------------------------------------- The arrow trap

    /// <summary>
    /// an_arrow trap: fires a projectile over the trigger's target tile.
    ///
    /// The ammunition is stored in two fields of the trap (see
    /// UWObjectMechanics.GetArrowTrapAmmunitionId), the DIRECTION in its heading - eight steps
    /// of 45 degrees each, plus two 256ths (seg025_73C: HeadingBase 0, MissileHeading 2), the
    /// pitch two steps up, the speed the trap's fixed 0x14 for every ammunition. A launcher of
    /// height 0: the missile starts at the trap's own spot, no offset, no placement test - the
    /// user sees the level 8 bolt come out of the southern wall (2026-09-07). On the motion
    /// core since 2026-10-05 (UWMissiles.LaunchFromSpot): it falls, bounces and lies.
    ///
    /// THE DAMAGE is the original's, boulder, skull and bone included (checked 2026-09-24,
    /// Todo.md section 0b row 9): the missile's hit (seg029_29EE_AD) reads the base damage from
    /// the ranged table at the LOW FOUR BITS of the object id, whatever the object is - exactly
    /// what GetRangedDamage does; the Missile skill counts only when the launcher is the
    /// player, never for a trap.
    /// </summary>
    private static bool fFireArrowTrap(UWObject pOTrap, int piTileX, int piTileY,
        UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        if (pOLevelLoader == null || pOLevelLoader.UWDataImporter == null
            || pOLevelLoader.UWDataImporter.ObjectProperties == null)
            return false;

        int liAmmunition = UWObjectMechanics.GetArrowTrapAmmunitionId(pOTrap);

        if (liAmmunition <= 0)
            return false;

        // The base: its dice are rolled at the hit (UWAttackResolution.Missile, missile_thwack ->
        // do_damage; since cleanup step 4.9b, 2026-10-18, rolled here until then).
        int liDamage = pOLevelLoader.UWDataImporter.ObjectProperties.GetRangedDamage(liAmmunition);

        int liHeading = (((pOTrap.Heading & 7) << 5) + TrapHeadingOffset) & 0xFF;

        UWProjectileFlight lOFlight = UWMissiles.Ensure(pOLevelLoader).LaunchFromSpot(liAmmunition, piTileX, piTileY,
            pOTrap.XPos, pOTrap.YPos, pOTrap.ZPos, liHeading, TrapPitch, TrapSpeedByte, liDamage, UWDamageTypes.Missile, -1);

        if (lOFlight == null)
            return false;

        // THE SECOND GAME'S TRAP ARROW SOUNDS (trap_fire, uw2 MISSILE.C:262: play_effect_on_mobile_src(0xA, missile)); the
        // first game's is silent.
        if (UWGameRun.IsSecondGame)
            UWAudioService.PlayEffectAt(TrapArrowSoundUw2, UWViewpoint.SubTileToWorld(piTileX, piTileY, pOTrap));

        // The start point belongs in the log too: on short flight paths you otherwise see too
        // little of the bolt to judge whether it is placed correctly (per user,
        // 2026-09-07: "I could not tell where our bolt spawns.").
        UWTrapLog.Detail = string.Format("-> {0} ({1} base damage) direction {2}, start {3}/{4} xpos {5} ypos {6}, height {7} above floor {8}",
            UWTrapLog.GetName(pOLevelLoader.UWDataImporter, liAmmunition), liDamage, pOTrap.Heading & 7,
            piTileX, piTileY, pOTrap.XPos, pOTrap.YPos,
            Mathf.RoundToInt((pOTrap.ZPos * UWWorldScale.ZPosStep) - fGetFloorHeight(pOLevelLoader, piTileX, piTileY)),
            Mathf.RoundToInt(fGetFloorHeight(pOLevelLoader, piTileX, piTileY)));

        return true;
    }

    /// <summary>Floor height of a tile in world units, or zero if the tile
    /// does not exist - only for the trap log.</summary>
    private static float fGetFloorHeight(UWLevelLoader pOLevelLoader, int piTileX, int piTileY)
    {
        UWTile lOTile = pOLevelLoader.CurrentLevel != null
            ? pOLevelLoader.CurrentLevel.GetTile(piTileX, piTileY) : null;

        return lOTile != null ? lOTile.FloorHeight : 0f;
    }

    /// <summary>What an_arrow_trap hands the launch (seg025_73C): the heading offset of two
    /// 256ths, the pitch of two steps up and the ammunition type 0x14, which is the speed byte.</summary>
    private const int TrapHeadingOffset = 2;

    /// <summary>The second game's trap arrow sound (trap_fire).</summary>
    private const int TrapArrowSoundUw2 = 0xA;

    private const int TrapPitch = 2;

    private const int TrapSpeedByte = 0x14;
}
