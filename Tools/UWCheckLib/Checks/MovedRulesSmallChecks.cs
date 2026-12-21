using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SMALL RULES OUT OF THE UNITY SIDE (cleanup plan 2, phase G step G-b1, 2026-12-17):
    /// - the first game's class 7 spells on a creature (UWTargetSpellRules.Cast; UWTargetSpell found the creature through
    ///   its picture's components until then): every minor on a creature of the first game's level 1 and on the first undead
    ///   creature found, with a fixed seed - the result, the creature's goal and attitude, the blows; pinned.
    /// - the waiting projectile's release (UWPendingSpellState.Release): from the session player's motion feet
    ///   (UWMissileWorld.LaunchFromSessionPlayer, decision D121 (b)), the same record as LaunchFromPlayer from that spot;
    ///   the mana paid only when it flew, the projectile forgotten either way.
    /// - the first game's rune shelf is the session player's (UWSessionPlayer.RuneShelf).
    /// - the second game's bottle with its lines and damage (UWDjinnRulesUw2.Break) and the oil's line (OilInWater).
    /// Re-record with --only MovedRulesSmall --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private const int MovedRulesSeed = 0x5B1;

        private static void fCheckMovedRulesSmall(CheckContext pOContext)
        {
            Check.Group("MovedRulesSmall (phase G step G-b1: target spell, release, rune shelf, djinn bottle in the core)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fMovedTargetSpells(pOContext, lONow);
                    fMovedRelease("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fMovedRuneShelf(pOContext.Data);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    fMovedRelease("uw2", lOUw2, UWGame.Uw2, lONow);
                    fMovedDjinn(lOUw2);
                }
                else
                    Check.Pass("moved rules: uw2", "no second game here: skipped");

                fComparePins(pOContext, "moved-rules-small.txt", "moved rules small", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The first creature actor of a fixture that passes pfWanted, or null.</summary>
        private static UWCreatureActor fMovedActor(MobileFixture pOFixture, Func<UWCreatureActor, bool> pfWanted)
        {
            IReadOnlyList<UWCreatureActor> lOActive = pOFixture.Session.World.Actors.Active;

            for (int liAt = 0; liAt < lOActive.Count; liAt++)
            {
                if (lOActive[liAt] != null && lOActive[liAt].Body != null && pfWanted(lOActive[liAt]))
                    return lOActive[liAt];
            }

            return null;
        }

        private static void fMovedTargetSpells(CheckContext pOContext, SortedDictionary<string, string> pONow)
        {
            DataImport pOData = pOContext.Data;

            // The level with the first undead creature (the dread spirits, the ghosts), else level 1 alone.
            int liUndeadLevel = -1;

            for (int liLevel = 0; liLevel < pOData.Levels.Count && liUndeadLevel < 0; liLevel++)
            {
                if (pOData.Levels[liLevel] == null)
                    continue;

                MobileFixture lOProbe = fMobileFixture(pOData, pOData.Levels[liLevel], UWGame.Uw1);

                if (fMovedActor(lOProbe, a => a.Body.Health != null && a.Body.Health.IsUndead) != null)
                    liUndeadLevel = liLevel;
            }

            Check.Bool("moved rules: uw1 has an undead creature for Smite Undead", liUndeadLevel >= 0, true);

            string[] lsKinds = { "living", "undead" };

            for (int liKind = 0; liKind < lsKinds.Length; liKind++)
            {
                int liLevel = liKind == 0 ? 0 : liUndeadLevel;

                if (liLevel < 0)
                    continue;

                for (int liMinor = 0; liMinor <= UWTargetSpellRules.ParalyseSpell + 1; liMinor++)
                {
                    // Fresh data for every cast: each spell changes the creature's record in the level.
                    DataImport lOFresh = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);
                    MobileFixture lOFixture = fMobileFixture(lOFresh, lOFresh.Levels[liLevel], UWGame.Uw1);
                    UWCreatureActor lOActor = liKind == 0
                        ? fMovedActor(lOFixture, a => a.Body.Health != null && !a.Body.Health.IsUndead)
                        : fMovedActor(lOFixture, a => a.Body.Health != null && a.Body.Health.IsUndead);

                    if (lOActor == null)
                    {
                        Check.Fail("moved rules: uw1 target spell " + lsKinds[liKind], "no such creature on level " + (liLevel + 1));

                        break;
                    }

                    FakeWorld lOWorld = new FakeWorld { Data = lOFresh, Level = lOFresh.Levels[liLevel] };

                    UWRandom.UseSeed(MovedRulesSeed);

                    UWTargetSpellRules.Result leResult = UWTargetSpellRules.Cast(liMinor, lOActor, lOWorld);

                    pONow["uw1 target " + lsKinds[liKind] + " minor " + liMinor] = "0x" + lOActor.Npc.ID.ToString("X") + " level "
                        + (liLevel + 1) + " " + leResult + " goal " + lOActor.Record.Goal + " attitude " + lOActor.Record.Attitude
                        + " blows [" + string.Join("; ", lOWorld.Blows) + "]";

                    if (liMinor == UWTargetSpellRules.SmiteUndeadSpell)
                        Check.Str("moved rules: uw1 Smite Undead on a " + lsKinds[liKind] + " creature",
                            leResult + " " + lOWorld.Blows.Count, liKind == 0 ? "Missed 0" : "Spent 1");

                    if (liMinor == UWTargetSpellRules.PoisonSpell)
                        Check.Str("moved rules: uw1 Poison on a " + lsKinds[liKind] + " creature always shows, one blow",
                            leResult + " " + lOWorld.Blows.Count, "Shown 1");
                }
            }

            Check.Str("moved rules: uw1 a target spell on no creature is missed",
                UWTargetSpellRules.Cast(UWTargetSpellRules.PoisonSpell, null, new FakeWorld()).ToString(), "Missed");
        }

        /// <summary>The release from the session player's motion: the flight's record against LaunchFromPlayer from
        /// FeetOf(motion) on a fresh fixture, the mana paid once it flew; with no missile world nothing flies and nothing is
        /// paid.</summary>
        private static void fMovedRelease(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            UWLevel lOLevel = pOData.Levels[peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameLevel - 1 : 0];
            int liTileX = peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileX : fGoldenMiddleOpenTile(lOLevel) % UWWorldScale.TilesPerAxis;
            int liTileY = peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileY : fGoldenMiddleOpenTile(lOLevel) / UWWorldScale.TilesPerAxis;
            string lsName = "moved rules: " + psGame + " release ";
            const int liFireball = 0x14;
            const int liCost = 5;

            MissileFixture lOFixture = fMissileFixture(pOData, lOLevel, peGame);
            UWPlayerMotion lOMotion = new UWPlayerMotion(lOFixture, pOData.CommonObjectProperties);
            UWPlayerVitals lOVitals = new UWPlayerVitals(null);
            object lOShooter = new object();

            lOMotion.PlaceInTile(liTileX, liTileY);
            lOFixture.Session.PlayerState.TakeMotion(lOMotion);
            lOVitals.SetMana(30, 30);

            UWPendingSpellState lOState = new UWPendingSpellState();

            lOState.BeginProjectile(liFireball, 28, 4, liCost);

            UWFlight lOFlight = lOState.Release(lOFixture.Missiles, 0x40, 0, lOShooter, pOData.ObjectProperties,
                lOFixture.Session.Game.Combat, lOVitals);
            UWSpot lOFeet = UWMissileWorld.FeetOf(lOMotion);

            MissileFixture lOOther = fMissileFixture(pOData, lOLevel, peGame);
            UWFlight lOExpected = lOOther.Missiles.LaunchFromPlayer(null, liFireball, lOFeet, 0, 0x40, 0, 4, 28,
                UWRunicMagic.GetProjectileDamageType(liFireball, pOData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(liFireball),
                lOShooter, UWPendingSpellState.SpellMissileHp);

            bool lbSame = lOFlight != null && lOExpected != null && lOFlight.Record.TileX == lOExpected.Record.TileX
                && lOFlight.Record.TileY == lOExpected.Record.TileY && lOFlight.Record.FineX == lOExpected.Record.FineX
                && lOFlight.Record.FineY == lOExpected.Record.FineY && lOFlight.Record.FineZ == lOExpected.Record.FineZ
                && lOFlight.Record.HeadingByte == lOExpected.Record.HeadingByte && lOFlight.BaseDamage == lOExpected.BaseDamage
                && lOFlight.DamageType == lOExpected.DamageType && lOFlight.Record.Hp == UWPendingSpellState.SpellMissileHp;

            Check.Bool(lsName + "flies from the motion's feet as LaunchFromPlayer from that spot", lbSame, true);
            Check.Str(lsName + "pays the held mana once it flew, the projectile no longer waits",
                lOVitals.CurrentMana + " " + lOState.ProjectileId + " " + lOState.TakeManaCost(), (30 - liCost) + " " + UWPendingSpellState.None + " 0");

            pONow[psGame + " release"] = "feet " + lOFeet.Tile.X + "," + lOFeet.Tile.Y + " " + lOFeet.FineX + "/" + lOFeet.FineY + " z" + lOFeet.ZPos
                + (lOFlight != null ? " flight " + lOFlight.Record.TileX + "," + lOFlight.Record.TileY + " " + lOFlight.Record.FineX + "/"
                    + lOFlight.Record.FineY + "/" + lOFlight.Record.FineZ + " heading " + lOFlight.Record.HeadingByte : " no flight");

            // No missile world: nothing flies, nothing is paid, the mana stays held for a later launch, the spell no longer waits.
            UWPendingSpellState lONoRoom = new UWPendingSpellState();
            UWPlayerVitals lOFull = new UWPlayerVitals(null);

            lOFull.SetMana(30, 30);
            lONoRoom.BeginProjectile(liFireball, 28, 4, liCost);

            UWFlight lONone = lONoRoom.Release(null, 0x40, 0, lOShooter, pOData.ObjectProperties, null, lOFull);

            Check.Str(lsName + "without a launch pays nothing and forgets the projectile",
                (lONone == null) + " " + lOFull.CurrentMana + " " + lONoRoom.ProjectileId, "True 30 " + UWPendingSpellState.None);
        }

        private static void fMovedRuneShelf(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x1234);

            UWGameSession.MakeCurrent(lOSession);

            UWRuneShelfModel lOShelf = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.RuneShelf : null;

            if (lOShelf == null)
            {
                Check.Fail("moved rules: uw1 rune shelf", "the session player has no shelf");

                return;
            }

            lOShelf.Put(new List<int> { 1, 2, 3 });

            string lsPut = string.Join(",", lOShelf.Selected);

            lOShelf.Clear();

            Check.Str("moved rules: uw1 the rune shelf is the session player's, emptied without a HUD", lsPut + " " + lOShelf.Selected.Count, "1,2,3 0");
        }

        private static void fMovedDjinn(DataImport pOImport)
        {
            UWSaveCodec.StartNewCharacterUw2(pOImport.Session, new UWPlayerData.NewCharacter { Name = "Selfcheck" });

            UWPlayerFile lOFile = pOImport.Session.PlayerState.Record.FileUw2;

            if (lOFile == null)
            {
                Check.Fail("moved rules: uw2 djinn", "no player file");

                return;
            }

            int liClock = UWPlayerRecordUw2.XClock(lOFile, UWPlayerRecordUw2.DjinnClock);
            int liCastle = UWPlayerRecordUw2.XClock(lOFile, UWTrapRulesUw2.CastleXClock);
            int liQuest = UWPlayerRecordUw2.GetQuest(lOFile, UWDjinnRulesUw2.DaemonHeldQuest);

            try
            {
                // Rends: the line, then the player takes 255 untyped through the world.
                List<string> lOLog = new List<string>();
                FakeWorld lOWorld = new FakeWorld(lOLog);

                UWPlayerRecordUw2.SetXClock(lOFile, UWPlayerRecordUw2.DjinnClock, 4);

                UWDjinnRulesUw2.BottleOutcome leRends = UWDjinnRulesUw2.Break(UWDjinnRulesUw2.BottleId, lOFile, 69, 21, 52, lOWorld, lOWorld.Shown);

                Check.Str("moved rules: uw2 the early bottle rends: its line, then 255 to the player",
                    leRends + " [" + string.Join("; ", lOLog) + "] [" + string.Join("; ", lOWorld.Blows) + "]",
                    "Rends [general " + UWDjinnRulesUw2.DaemonRendsString + "] [player takes " + UWDjinnRulesUw2.RendDamage + " type " + UWDamageTypes.None + "]");

                // Wasted: the flash alone, no damage.
                List<string> lOWastedLog = new List<string>();
                FakeWorld lOWasted = new FakeWorld(lOWastedLog);

                UWPlayerRecordUw2.SetXClock(lOFile, UWPlayerRecordUw2.DjinnClock, 5);

                UWDjinnRulesUw2.BottleOutcome leWasted = UWDjinnRulesUw2.Break(UWDjinnRulesUw2.BottleId, lOFile, 69, 23, 52, lOWasted, lOWasted.Shown);

                Check.Str("moved rules: uw2 a bound bottle broken elsewhere: the flash, nothing else",
                    leWasted + " [" + string.Join("; ", lOWastedLog) + "] " + lOWasted.Blows.Count,
                    "Wasted [flash " + UWDjinnRulesUw2.ReleaseFlashColour + "] 0");

                // Absorbed at the sigil: the flash, then the line.
                List<string> lOSigilLog = new List<string>();
                FakeWorld lOSigil = new FakeWorld(lOSigilLog);

                UWDjinnRulesUw2.BottleOutcome leSigil = UWDjinnRulesUw2.Break(UWDjinnRulesUw2.BottleId, lOFile, 69, 22, 53, lOSigil, lOSigil.Shown);

                Check.Str("moved rules: uw2 the bottle at the sigil: the flash, then the absorption's line",
                    leSigil + " [" + string.Join("; ", lOSigilLog) + "] " + lOSigil.Blows.Count,
                    "Absorbed [flash " + UWDjinnRulesUw2.ReleaseFlashColour + "; general " + UWDjinnRulesUw2.DaemonAbsorbedString + "] 0");

                Check.Str("moved rules: uw2 not the bottle: nothing",
                    UWDjinnRulesUw2.Break(0xE6, lOFile, 69, 22, 53, lOSigil, lOSigil.Shown).ToString(), "NotTheBottle");

                // The oil in the mud water of level 26 (58/15): its line whenever OilInMud takes it.
                UWLevel lOMudLevel = pOImport.Levels[25];
                UWObject lOOil = pOImport.Levels[58].GetTile(53, 41).ObjectsInTile.Find(o => o != null && o.ID == 0xE6);
                List<string> lOOilLog = new List<string>();
                LoggingPresentation lOScroll = new LoggingPresentation(lOOilLog);

                UWPlayerRecordUw2.SetXClock(lOFile, UWPlayerRecordUw2.DjinnClock, 0);

                bool lbFirst = UWDjinnRulesUw2.OilInWater(lOOil, lOMudLevel, 58, 15, lOFile, lOScroll);
                bool lbAgain = UWDjinnRulesUw2.OilInWater(lOOil, lOMudLevel, 58, 15, lOFile, lOScroll);

                Check.Str("moved rules: uw2 the oil in the mud: its line each time it takes (do_filanium)",
                    lbFirst + " " + lbAgain + " [" + string.Join("; ", lOOilLog) + "]",
                    "True True [general " + UWDjinnRulesUw2.OilPermeatesString + "; general " + UWDjinnRulesUw2.OilPermeatesString + "]");
            }
            finally
            {
                UWPlayerRecordUw2.SetXClock(lOFile, UWPlayerRecordUw2.DjinnClock, liClock);
                UWPlayerRecordUw2.SetXClock(lOFile, UWTrapRulesUw2.CastleXClock, liCastle);
                UWPlayerRecordUw2.SetQuest(lOFile, UWDjinnRulesUw2.DaemonHeldQuest, liQuest);
            }
        }
    }
}
