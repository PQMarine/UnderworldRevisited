using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE'S BODIES (cleanup plan 2, phase D step W8, 2026-12-02): what a blow lands on, moved out of the Unity
    /// component UWDamageable into UWBody, the things' bodies kept by the session world (UWBodies) and a creature's by its
    /// actor. Pinned per level of both games (Pins/bodies.txt): every thing's body as UWBodies.Make makes it from the data
    /// (hit points, quality type and class, the protected bit, whether it shrugs off every blow, its condition word). The
    /// rules on level 1: a blow and its events in order, the broken thing out of play and the broken door still in it, the
    /// spike before the hit points with the shifted damage, class 3 and bit 13, the creature's body handing the blow to its
    /// mind (DamageNPC) and asking its death machine, the registry, and the remains' tile. Re-record with
    /// --only Bodies --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckBodies(CheckContext pOContext)
        {
            Check.Group("Bodies (phase D step W8: the core's bodies, the things' per level pinned, the blow's rules)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            if (pOContext.Data != null && pOContext.Data.Levels != null)
            {
                fBodiesOf("uw1", pOContext.Data, lONow);
                fCheckBodyRules(pOContext.Data);
            }

            if (pOContext.Uw2DataPath != null)
                fBodiesOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lONow);
            else
                Check.Pass("bodies: uw2", "no second game here: skipped");

            fComparePins(pOContext, "bodies.txt", "bodies", lONow, psKey => psKey.Substring(0, 3));
        }

        /// <summary>Every thing of every level (no creature), in the level build's order, with the body the data gives it;
        /// the registry keeps each under its object.</summary>
        private static void fBodiesOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liMade = 0;
            int liRegistryWrong = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                StringBuilder lOText = new StringBuilder();
                UWBodies lOBodies = new UWBodies();
                int liLevelMade = 0;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid || lOTile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (lOObject == null || UWObjectIds.IsCreature(lOObject.ID))
                                continue;

                            UWBody lOBody = lOBodies.MakeFor(lOObject, pOData.CommonObjectProperties);
                            UWHealth lOHealth = lOBody.Health;

                            if (lOBodies.Of(lOObject, null) != lOBody)
                                liRegistryWrong++;

                            liMade++;
                            liLevelMade++;
                            lOText.Append(liX).Append('/').Append(liY).Append(" 0x").Append(lOObject.ID.ToString("X")).Append(' ')
                                .Append(lOHealth.MaxHealth).Append(',').Append(lOHealth.QualityType).Append(',').Append(lOHealth.QualityClass)
                                .Append(lOHealth.IsProtected ? ",P" : ",-").Append(lOHealth.IsIndestructible ? "I," : "-,")
                                .Append(lOHealth.GetConditionStringIndex()).Append(';');
                        }
                    }
                }

                if (lOBodies.Count > liLevelMade)
                    liRegistryWrong++;

                if (lOText.Length > 0)
                    pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = liLevelMade + " bodies, " + fGoldenHash(lOText.ToString());
            }

            Check.Int("bodies: " + psGame + " things the registry does not hand back", liRegistryWrong, 0);
            Check.Pass("bodies: " + psGame, liMade + " things get a body by the data");
        }

        private static UWBody fThingBody(int piHealth, int piQualityClass, List<string> pOLog)
        {
            UWHealth lOHealth = new UWHealth();

            lOHealth.Initialise(piHealth, 0, 0, 0, 0, -1, piQualityClass);

            UWBody lOBody = new UWBody(lOHealth);

            lOBody.Damaged += pOBody => pOLog.Add("damaged " + pOBody.Health.CurrentHealth);
            lOBody.Destroyed += pOBody => pOLog.Add("destroyed");

            return lOBody;
        }

        private static void fCheckBodyRules(DataImport pOData)
        {
            // A blow and its events.
            List<string> lOLog = new List<string>();
            UWBody lOBarrel = fThingBody(10, 0, lOLog);

            fExpectBool("body: a blow takes its damage off, Damaged on it, not destroyed",
                !lOBarrel.ApplyDamage(4, UWDamageTypes.Physical, 7) && lOBarrel.Health.CurrentHealth == 6
                && string.Join("|", lOLog) == "damaged 6" && lOBarrel.LastDamageType == UWDamageTypes.Physical, true);
            lOLog.Clear();
            fExpectBool("body: the last blow destroys it, Damaged before Destroyed, its type kept",
                lOBarrel.ApplyDamage(9, UWDamageTypes.Fire, 7) && lOBarrel.Health.CurrentHealth == 0
                && string.Join("|", lOLog) == "damaged 0|destroyed" && lOBarrel.LastDamageType == UWDamageTypes.Fire, true);
            lOLog.Clear();
            fExpectBool("body: a broken thing takes no blow",
                !lOBarrel.TakesBlows && !lOBarrel.ApplyDamage(5, UWDamageTypes.Physical, 7) && lOLog.Count == 0, true);

            lOBarrel.TakesBlowsWhenBroken = true;
            fExpectBool("body: a broken door takes the next blow and is destroyed again",
                lOBarrel.TakesBlows && lOBarrel.ApplyDamage(5, UWDamageTypes.Physical, 7) && string.Join("|", lOLog) == "damaged 0|destroyed",
                true);

            // The spike, after the class shift.
            lOLog.Clear();
            UWBody lODoor = fThingBody(20, 1, lOLog);
            int liSeen = -1;

            lODoor.TakesBlowFirst = (piDamage, piType) => { liSeen = piDamage; return true; };
            fExpectBool("body: the spike takes the blow after the class shift, the hit points stay",
                !lODoor.ApplyDamage(8, UWDamageTypes.Physical, 7) && liSeen == 4 && lODoor.Health.CurrentHealth == 20 && lOLog.Count == 0,
                true);
            liSeen = -1;
            lODoor.ApplyDamage(1, UWDamageTypes.Physical, 7);
            fExpectBool("body: nothing left after the shift does not reach the spike", liSeen == -1 && lODoor.Health.CurrentHealth == 20,
                true);

            // Class 3 and bit 13.
            lOLog.Clear();
            UWBody lOPillar = fThingBody(20, 3, lOLog);
            UWBody lOProtected = fThingBody(20, 0, lOLog);

            lOProtected.Health.IsProtected = true;
            fExpectBool("body: class 3 and word 0 bit 13 shrug every blow off",
                !lOPillar.ApplyDamage(100, UWDamageTypes.Physical, 7) && !lOProtected.ApplyDamage(100, UWDamageTypes.Physical, 7)
                && lOPillar.Health.CurrentHealth == 20 && lOProtected.Health.CurrentHealth == 20 && lOLog.Count == 0, true);

            // The rule by the data and the registry.
            UWLevel lOLevel = pOData.Levels[0];
            UWObject lOThing = null;
            UWObject lOCreature = null;

            for (int liIndex = 2; liIndex < lOLevel.Masterlist.Count; liIndex++)
            {
                UWObject lOObject = lOLevel.Masterlist[liIndex];

                if (lOThing == null && lOObject != null && lOObject.ID >= 0x140 && lOObject.ID <= 0x145 && lOObject.Quality > 1
                    && lOObject.TileX > 0)
                    lOThing = lOObject;

                if (lOCreature == null && lOObject is UWNpc lONpc && UWObjectIds.IsCreature(lONpc.ID) && lONpc.HitPoints > 0
                    && lONpc.TileX > 0 && pOData.ObjectClassProperties.TryGetCritter(lONpc.ID, out UWObjectClassProperties.Critter lORow)
                    && lORow.Attacks != null)
                    lOCreature = lONpc;
            }

            if (lOThing == null || lOCreature == null)
            {
                fFail("bodies", "level 1 has no door with a quality above 1 or no creature");

                return;
            }

            pOData.CommonObjectProperties.TryGet(lOThing.ID, out UWCommonObjectProperties.Entry lOCommon);

            UWBody lOMade = UWBodies.Make(lOThing, pOData.CommonObjectProperties);

            fExpectBool("bodies: a door's hit points its quality, COMOBJ's type and class, its bit 13",
                lOMade.Health.MaxHealth == lOThing.Quality && lOMade.Health.CurrentHealth == lOThing.Quality
                && lOMade.Health.QualityType == lOCommon.QualityType && lOMade.Health.QualityClass == lOCommon.QualityClass
                && lOMade.Health.IsProtected == UWObjectDamageRules.IsProtected(lOThing), true);
            fExpectInt("bodies: quality 0 gives 1 hit point", UWBodies.Make(new UWObject(lOThing.ID), pOData.CommonObjectProperties)
                .Health.MaxHealth, 1);

            UWBodies lOBodies = new UWBodies();
            UWBody lOFirst = lOBodies.MakeFor(lOThing, pOData.CommonObjectProperties);
            UWBody lOAgain = lOBodies.MakeFor(lOThing, pOData.CommonObjectProperties);

            fExpectBool("bodies: a thing placed again gets a new body in place of the old",
                lOFirst != lOAgain && lOBodies.Of(lOThing, null) == lOAgain && lOBodies.Count == 1, true);

            // The wear into the quality at once (damage_object; fixed on main 2026-12-02).
            UWObject lOWornThing = new UWObject(0x15D) { Quality = 40 };
            UWBody lOBarrelBody = UWBodies.Make(lOWornThing, null);

            lOBarrelBody.ApplyDamage(7, UWDamageTypes.Physical, 7);
            fExpectInt("bodies: a blow's wear goes into the quality at once", lOWornThing.Quality, 33);

            UWObject lOUnworn = new UWObject(0x15D);

            UWBodies.Make(lOUnworn, null).ApplyDamage(0, UWDamageTypes.Physical, 7);
            fExpectInt("bodies: quality 0 unworn stays 0", lOUnworn.Quality, 0);

            // The creature's body is its actor's.
            UWObjectClassProperties.Critter lOCreatureRow;

            pOData.ObjectClassProperties.TryGetCritter(lOCreature.ID, out lOCreatureRow);

            UWNpc lOCreatureNpc = (UWNpc)lOCreature;
            FakeCreatureWorld lOWorld = fActorWorld(pOData, lOLevel);
            ActorUnderTest lOActor = fMakeActor(lOWorld, lOCreatureNpc, lOCreatureRow);
            UWCritterRecord lORecord = lOActor.Actor.Record;
            UWLevelActors lOActors = new UWLevelActors();

            lOActors.Join(lOActor.Actor);
            fExpectBool("bodies: a creature's body is its actor's, found by its object, none for a thing unknown",
                lOActor.Actor.Body != null && lOActor.Actor.Body.Health == lOActor.Health
                && lOBodies.Of(lOCreature, lOActors) == lOActor.Actor.Body && lOBodies.Of(new UWObject(0x20), lOActors) == null
                && lOBodies.Of(null, lOActors) == null, true);

            lORecord.HitPoints = 20;
            lORecord.Attitude = 2;
            lORecord.Animation = 0;
            fExpectBool("bodies: the blow on a creature's body reaches its mind (DamageNPC: off the record, the attacker kept)",
                !lOActor.Actor.Body.ApplyDamage(5, UWDamageTypes.Physical, UWCritterBrain.PlayerIndex) && lORecord.HitPoints == 15
                && lORecord.Attacker == UWCritterBrain.PlayerIndex, true);
            fExpectBool("bodies: a creature's body takes blows while its death machine lets them",
                lOActor.Actor.Body.TakesBlows == lOActor.Actor.TakesBlows, true);
            fExpectBool("bodies: a creature made without hit points has no body",
                new UWCreatureActor(null, lOCreatureRow, true, lOWorld, new FakeCreatureView(), null, UWGameSession.Current).Body == null,
                true);

            lOBodies.Clear();
            fExpectInt("bodies: the level build empties the registry", lOBodies.Count, 0);

            // The remains' tile.
            UWTilePos lOOpen = new UWTilePos(-1, -1);
            UWTilePos lOSolid = new UWTilePos(-1, -1);

            for (int liY = 3; liY < UWWorldScale.TilesPerAxis - 3 && lOSolid.X < 0; liY++)
            {
                for (int liX = 3; liX < UWWorldScale.TilesPerAxis - 3 && lOSolid.X < 0; liX++)
                {
                    UWTile lOTile = lOLevel.GetTile(liX, liY);
                    UWTile lOCorner = lOLevel.GetTile(liX - 1, liY - 1);

                    if (lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.solid && lOCorner != null
                        && lOCorner.TileType != UWTile.TileTypeEnum.solid)
                        lOSolid = new UWTilePos(liX, liY);

                    if (lOOpen.X < 0 && lOTile != null && lOTile.TileType != UWTile.TileTypeEnum.solid)
                        lOOpen = new UWTilePos(liX, liY);
                }
            }

            fExpectBool("remains: an open tile is its own", UWCreatureActor.RemainsTile(lOLevel, lOOpen).Equals(lOOpen), true);
            fExpectBool("remains: a solid one gives way to the first open one of the ring, row by row",
                UWCreatureActor.RemainsTile(lOLevel, lOSolid).Equals(new UWTilePos(lOSolid.X - 1, lOSolid.Y - 1)), true);
            fExpectBool("remains: no level keeps the tile", UWCreatureActor.RemainsTile(null, lOSolid).Equals(lOSolid), true);
        }
    }
}
