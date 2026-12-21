using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// The Unity side of the trap chain. The rules - which trigger fires what, the chain along the special links, the one-shot
/// cleanup and every trap that works on the tile data, the variables or the player - live engine-free in UWTrapRules since
/// 2026-09-18 (P3 of the engine separation), and every host of a firing is the session's since cleanup plan 2 phase G step
/// G-f4b (2026-12-20; UWSessionTraps: the first game's lines through the interaction, the second game's to its scroll, the
/// late triggers', the schedules', the respawn's). This class keeps the scene's part of a firing (TrapScene, IUWTrapScene:
/// a lever's picture, the geometry, a trap's missile sound, the player's own spell, the crystal ball's camera, the trap's
/// sleep, the talk) and the entries the seats call, each a thin call into the session's traps.
/// </summary>
public static class UWTriggerSystem
{
    /// <summary>See UWTrapRules.RevealSearchSkill.</summary>
    public const int RevealSearchSkill = UWTrapRules.RevealSearchSkill;

    private static UWSessionTraps fTraps => UWGameSession.Current != null ? UWGameSession.Current.World.Traps : null;

    /// <summary>
    /// THE ONE ENTRY OF A TRIGGER SET OFF (cleanup plan 2, phase E2, D50 (a), E9b): the kind, the thing, the setter -
    /// the game decides its rules and its channel (IUWTrapVariant.SetOff: the first game through the scene's interaction,
    /// the second into its scroll as by the setter). The square is the thing's unless piTileX is given.
    /// </summary>
    public static bool SetOff(UWTriggerKind peKind, UWObject pOThing, UWTrapRules.Setter peSetter = UWTrapRules.Setter.Player,
        int piSearchSkill = 0, int piTileX = -1, int piTileY = -1)
    {
        IUWTrapHosts lIHosts = Hosts;

        return pOThing != null && lIHosts != null
            && UWGameSession.Current.Game.Traps.SetOff(peKind, pOThing, piTileX, piTileY, peSetter, piSearchSkill, lIHosts);
    }

    /// <summary>The session's hosts of a firing (UWSessionTraps.Hosts): null without a world seat.</summary>
    public static IUWTrapHosts Hosts => fTraps != null ? fTraps.Hosts : null;

    /// <summary>A thing in the world casts the charged spell it carries, with itself as the caster, as a spell trap does
    /// (inanimate_spell; UWItemSpellRules.TryCastFromWorldObject, 2026-10-15). Only for a class that acts with a thing as
    /// the caster (UWTrapRules.SpellTrapCastsFor); false otherwise.</summary>
    public static bool CastSpellFromThing(UWObject pOThing, int piMajorClass, int piMinorClass)
    {
        if (pOThing == null || piMajorClass < 0 || fTraps == null || !UWTrapRules.SpellTrapCastsFor(piMajorClass, false, false))
            return false;

        return UWTrapEffects.CastSpellTrap(pOThing, pOThing.TileX, pOThing.TileY, piMajorClass, piMinorClass, fTraps.ThroughChannel());
    }

    /// <summary>One action of the bullfrog puzzle without a trap object - the wand of the Frog resets it. See
    /// UWTrapRules.FireBullfrog.</summary>
    public static void FireBullfrog(int piMode)
    {
        if (fTraps != null)
            UWTrapRules.FireBullfrog(piMode, fTraps.ThroughChannel());
    }

    /// <summary>The second game's RemoveTrap with the player at work (UWTrapRulesUw2.RemoveTrap, G3 part H2): its lines in
    /// the scroll, a fumbled one sets the trigger off. Null when the thing holds no trap to disarm.</summary>
    public static UWSkillCheck.ResultEnum? RemoveTrapUw2(UWObject pOThing, int piSkill)
    {
        IUWTrapHost lIHost = fTraps != null ? fTraps.IntoScroll(null, 0) : null;

        return lIHost != null ? UWTrapRulesUw2.RemoveTrap(pOThing, piSkill, lIHost) : null;
    }

    /// <summary>The use triggers of a thing destroyed in the world, by the game's rules (IUWTrapVariant.FireTriggersOfDestroyed:
    /// the second game's damage_object's checkTrap kind 4, UseTrigger with the use mode as by the player, G3 part H4).</summary>
    public static bool FireTraps(UWObject pOTrigger, UWObject pOSwitchObject)
    {
        IUWTrapHosts lIHosts = Hosts;

        return lIHosts != null && UWGameSession.Current.Game.Traps.FireTriggersOfDestroyed(pOSwitchObject, pOTrigger, lIHosts);
    }

    /// <summary>A bumbled disarm sets the trap off - see UWTrapRules.SetOffDisarmableTrap. The first game's disarm alone
    /// comes here (Interaction); the second game's disarm is its trap rules'.</summary>
    public static bool SetOffDisarmableTrap(UWObject pOTrap, UWObject pOTrigger, UWObject pOItem, int piTileX, int piTileY)
    {
        return fTraps != null && UWTrapRules.SetOffDisarmableTrap(pOTrap, pOTrigger, pOItem, piTileX, piTileY, fTraps.ThroughChannel());
    }

    /// <summary>The scene's part of a firing over this loader (IUWTrapScene); null without a loader.</summary>
    public static IUWTrapScene SceneOf(UWLevelLoader pOLoader)
    {
        return pOLoader != null ? new TrapScene(pOLoader) : null;
    }

    // ------------------------------------------------- The scene's part of a firing (G-f4b)

    /// <summary>
    /// What a firing of the trap rules shows and plays (IUWTrapScene): the pictures of the level loader, the sounds, the
    /// remote camera, the player's own spell, the second game's sleep and the talk. The host of a firing is the session's
    /// (UWSessionTrapHost); until G-f4b this class's UWTrapHost was the whole host and carried the scene's Interaction.
    /// </summary>
    private sealed class TrapScene : IUWTrapScene
    {
        private readonly UWLevelLoader mOLoader;

        public TrapScene(UWLevelLoader pOLoader)
        {
            mOLoader = pOLoader;
        }

        /// <summary>The lines through the scene's Interaction; the world's silent scope without one.</summary>
        public IUWPresentation ChannelLines => UWPresentation.For(UWWorld.Of(mOLoader), UWScene.Interaction);

        public bool AlwaysFireCreateObjectTraps => mOLoader != null && mOLoader.AlwaysFireCreateObjectTraps;

        /// <summary>The core stepped a lever or flipped a button in its record (G-c1): its picture shows the record
        /// (UWHeightLever, UWSwitchVisual), nothing of the state is kept here.</summary>
        public void WallControlMoved(UWObject pOControl)
        {
            if (pOControl == null || mOLoader == null || !mOLoader.TryGetEntity(pOControl, out UWEntityInfo lOEntity))
                return;

            lOEntity.GetComponent<UWHeightLever>()?.ShowRecord();
            lOEntity.GetComponent<UWSwitchVisual>()?.ShowRecord();
        }

        public void RebuildGeometry()
        {
            if (mOLoader != null)
                mOLoader.RebuildGeometry();
        }

        public void ObjectHeightChanged(UWObject pOObject, int piOldZPos)
        {
            if (pOObject != null && mOLoader != null && mOLoader.TryGetEntity(pOObject, out UWEntityInfo lOEntity))
                lOEntity.transform.position += Vector3.up * (UWUnits.ZPosToWorld(pOObject.ZPos) - UWUnits.ZPosToWorld(piOldZPos));
        }

        public void SpawnPendingObjectsInTile(int piTileX, int piTileY)
        {
            if (mOLoader != null)
                mOLoader.SpawnPendingObjectsInTile(piTileX, piTileY);
        }

        /// <summary>The game's sound of a trap's missile at its spot.</summary>
        public void MissileSound(UWObject pOFrom, UWTrapLaunch pOLaunch)
        {
            UWAudioService.PlayEffectAt(pOLaunch.Sound, UWViewpoint.SubTileToWorld(pOLaunch.TileX, pOLaunch.TileY, pOFrom), pOLaunch.Volume);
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

        public void SleepByTrap(bool pbBedroll, bool pbBed)
        {
            UWSleepUw2.Current?.ByTrap(pbBedroll, pbBed);
        }

        public bool BeginConversation(int piSlot)
        {
            Interaction lOInteraction = UWScene.Interaction;

            return lOInteraction != null && lOInteraction.BeginConversation(piSlot);
        }

        /// <summary>The game's talk (UWFrontEnd.OfSession.TalkTo): the first game's through the Interaction when the firing
        /// goes through it, the second game's through its own screen.</summary>
        public bool TalkTo(UWObject pONpcData, bool pbThroughChannel)
        {
            return UWFrontEnd.OfSession.TalkTo(mOLoader, pONpcData, pbThroughChannel ? UWScene.Interaction : null);
        }

        /// <summary>The second game's runes (the first game has none).</summary>
        public IUWSpellHost RuneSpells => UWPlayerPolicyUw2.Current != null ? UWPlayerCasting.Host : null;

        public UWTilePos RoamingEyeTile
        {
            get
            {
                Camera lOEye = UWRoamingSight.IsAnyRunning ? UWViewpoint.Current : null;

                return lOEye != null ? UWTileQueries.WorldToTile(lOEye.transform.position.x, lOEye.transform.position.z) : UWSpot.Nowhere.Tile;
            }
        }
    }
}
