using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// A CREATURE'S BLOW, THE CORE'S (cleanup plan 2, phase D2 step W10c, a fix on main 2026-12-02 per user, D1):
        /// resolve_attack for critter_attack (UWMobileWorld.FindCreatureBlowTarget, UnderworldExhumed uw1 combat/COMBAT.C:
        /// 232-272, 787-810). A sweep on every level of both games - every creature of the level data, all nine ninths, no
        /// player - pinned in Pins/creature-blow.txt; and the rule on the first level of the first game: a creature with
        /// nothing ahead strikes the player put four eighths along its facing at its own height, not the player put two
        /// tiles away or behind it, and never itself. Re-record with --only CreatureBlow --record when a change is meant.
        /// </summary>
        private static void fCheckCreatureBlow(CheckContext pOContext)
        {
            Check.Group("Creature blow (resolve_attack for critter_attack on every level pinned; the player in reach)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fCreatureBlowOf("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fCreatureBlowRule(pOContext.Data);
                }

                if (pOContext.Uw2DataPath != null)
                    fCreatureBlowOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
                else
                    Check.Pass("creature blow: uw2", "no second game here: skipped");

                fComparePins(pOContext, "creature-blow.txt", "creature blow", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>One blow as text: P the player, C and the index a creature, O and the id an object, W and the spark a
        /// wall, - nothing in the probe, x objects in the probe but none in the blow's height.</summary>
        private static string fCreatureBlowText(UWMobileWorld pOMobile, UWCreatureActor pOActor, int piNinth, out char pcKind)
        {
            int liFound = pOMobile.FindCreatureBlowTarget(pOActor, piNinth, out UWObject lOObject, out UWCreatureActor lODefender,
                out bool lbPlayer, out bool lbWall, out int liSx, out int liSy, out int liSz);

            if (lbPlayer)
            {
                pcKind = 'P';
                return "P";
            }

            if (lODefender != null)
            {
                pcKind = lODefender == pOActor ? 'S' : 'C';
                return "C" + lODefender.Index;
            }

            if (lOObject != null)
            {
                pcKind = 'O';
                return "O" + lOObject.ID;
            }

            if (lbWall)
            {
                pcKind = 'W';
                return "W" + liSx + "," + liSy + "," + liSz;
            }

            pcKind = liFound == UWPlayerAttack.BlowStruckNothing ? 'x' : '-';
            return pcKind.ToString();
        }

        private static void fCreatureBlowOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liBlows = 0;
            int liSelf = 0;
            int liDoors = 0;
            Dictionary<char, int> lOKinds = new Dictionary<char, int>();

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);
                UWLevelActors lOActors = lOFixture.Session.World.Actors;
                StringBuilder lOText = new StringBuilder();
                int liLevelBlows = 0;

                for (int liAt = 0; liAt < lOActors.Active.Count; liAt++)
                {
                    UWCreatureActor lOActor = lOActors.Active[liAt];

                    for (int liNinth = 0; liNinth < UWCritterCombat.CritterBlowNinths; liNinth++)
                    {
                        string lsBlow = fCreatureBlowText(lOFixture.Mobile, lOActor, liNinth, out char lcKind);

                        lOText.Append(lsBlow).Append(';');
                        liLevelBlows++;
                        lOKinds[lcKind] = lOKinds.TryGetValue(lcKind, out int liCount) ? liCount + 1 : 1;

                        if (lcKind == 'S')
                            liSelf++;

                        if (lcKind == 'O' && lsBlow.Length > 1 && int.TryParse(lsBlow.Substring(1), out int liId) && liId >= 0x140
                            && liId <= 0x14F)
                            liDoors++;
                    }

                    lOText.Append('|');
                }

                liBlows += liLevelBlows;

                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format("{0} blows, {1}", liLevelBlows,
                    fGoldenHash(lOText.ToString()));
            }

            StringBuilder lOSummary = new StringBuilder();

            foreach (KeyValuePair<char, int> lOKind in lOKinds)
                lOSummary.Append(' ').Append(lOKind.Key).Append(' ').Append(lOKind.Value);

            Check.Pass("creature blow: " + psGame, liBlows + " blows swept, doors struck " + liDoors + ";" + lOSummary);
            fWallThat(liSelf == 0, "creature blow: " + psGame + ": no creature strikes itself", liSelf + " did");
        }

        /// <summary>The player put in front of, far ahead of and behind a creature of level 1 with nothing ahead of it.</summary>
        private static void fCreatureBlowRule(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels[0];
            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, UWGame.Uw1);
            UWLevelActors lOActors = lOFixture.Session.World.Actors;

            for (int liAt = 0; liAt < lOActors.Active.Count; liAt++)
            {
                UWCreatureActor lOActor = lOActors.Active[liAt];
                UWCritterRecord lORecord = lOActor.Record;

                lOFixture.HasPlayer = false;

                if (lORecord == null || fCreatureBlowText(lOFixture.Mobile, lOActor, 0, out char lcAlone) != "-")
                    continue;

                int liX8 = (lORecord.TileX << 3) + lORecord.FineX;
                int liY8 = (lORecord.TileY << 3) + lORecord.FineY;
                int liAheadX = liX8;
                int liAheadY = liY8;

                UWAreaSpellRules.MoveAlong(ref liAheadX, ref liAheadY, lORecord.FullFacing, 4);

                UWTile lOAhead = lOLevel.GetTile(liAheadX >> 3, liAheadY >> 3);

                if (lOAhead == null || lOAhead.TileType == UWTile.TileTypeEnum.solid)
                    continue;

                string lsWhere = string.Format("level 1, creature {0} (0x{1:X3}) at {2}/{3}", lOActor.Index, lORecord.ItemId,
                    lORecord.TileX, lORecord.TileY);

                lOFixture.HasPlayer = true;
                lOFixture.PlayerX8 = liAheadX;
                lOFixture.PlayerY8 = liAheadY;
                lOFixture.PlayerZ = lORecord.ZPos;

                string lsNear = fCreatureBlowText(lOFixture.Mobile, lOActor, 0, out char lcNear);

                fWallThat(lcNear == 'P', "creature blow: the player four eighths ahead at its height is struck (" + lsWhere + ")",
                    lsNear);

                int liFarX = liX8;
                int liFarY = liY8;

                UWAreaSpellRules.MoveAlong(ref liFarX, ref liFarY, lORecord.FullFacing, 16);
                lOFixture.PlayerX8 = liFarX;
                lOFixture.PlayerY8 = liFarY;

                string lsFar = fCreatureBlowText(lOFixture.Mobile, lOActor, 0, out char lcFar);

                fWallThat(lcFar != 'P', "creature blow: the player two tiles ahead is out of reach (" + lsWhere + ")", lsFar);

                int liBackX = liX8;
                int liBackY = liY8;

                UWAreaSpellRules.MoveAlong(ref liBackX, ref liBackY, (lORecord.FullFacing + 0x80) & 0xFF, 4);
                lOFixture.PlayerX8 = liBackX;
                lOFixture.PlayerY8 = liBackY;

                string lsBack = fCreatureBlowText(lOFixture.Mobile, lOActor, 0, out char lcBack);

                fWallThat(lcBack != 'P', "creature blow: the player behind it is not struck (" + lsWhere + ")", lsBack);

                lOFixture.HasPlayer = false;

                return;
            }

            fWallThat(false, "creature blow: a creature of level 1 with nothing ahead", "none found");
        }
    }
}
