using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SMALL RULES OUT OF THE UNITY SIDE:
    /// - the first game's class 7 spells on a creature (UWTargetSpellRules.Cast): every minor on a creature of the first
    ///   game's level 1 and on the first undead
    ///   creature found, with a fixed seed - the result, the creature's goal and attitude, the blows; pinned.
    /// - the waiting projectile's release (UWPendingSpellState.Release): from the session player's motion feet
    ///   (UWMissileWorld.LaunchFromSessionPlayer), the same record as LaunchFromPlayer from that spot;
    ///   the mana paid only when it flew, the projectile forgotten either way.
    /// - the first game's rune shelf is the session player's (UWSessionPlayer.RuneShelf).
    /// - the second game's bottle with its lines and damage (UWDjinnRulesUw2.Break) and the oil's line (OilInWater).
    /// Re-record with --only MovedRulesSmall --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int MovedRulesSeed = 0x5B1;

        private void CheckMovedRulesSmall(CheckContext context)
        {
            Check.Group("MovedRulesSmall (phase G step G-b1: target spell, release, rune shelf, djinn bottle in the core)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    MovedTargetSpells(context, now);
                    MovedRelease("uw1", context.Data, UWGame.Uw1, now);
                    MovedRuneShelf(context.Data);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    MovedRelease("uw2", uw2, UWGame.Uw2, now);
                    MovedDjinn(uw2);
                }
                else
                    Check.Pass("moved rules: uw2", "no second game here: skipped");

                ComparePins(context, "moved-rules-small.txt", "moved rules small", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The first creature actor of a fixture that passes wanted, or null.</summary>
        private static UWCreatureActor MovedActor(MobileFixture fixture, Func<UWCreatureActor, bool> wanted)
        {
            IReadOnlyList<UWCreatureActor> active = fixture.Session.World.Actors.Active;

            for (int at = 0; at < active.Count; at++)
            {
                if (active[at] != null && active[at].Body != null && wanted(active[at]))
                    return active[at];
            }

            return null;
        }

        private void MovedTargetSpells(CheckContext context, SortedDictionary<string, string> now)
        {
            DataImport data = context.Data;

            // The level with the first undead creature (the dread spirits, the ghosts), else level 1 alone.
            int undeadLevel = -1;

            for (int level = 0; level < data.Session.World.Levels.Count && undeadLevel < 0; level++)
            {
                if (data.Session.World.Levels[level] == null)
                    continue;

                MobileFixture probe = MakeMobileFixture(data, data.Session.World.Levels[level], UWGame.Uw1);

                if (MovedActor(probe, a => a.Body.Health != null && a.Body.Health.IsUndead) != null)
                    undeadLevel = level;
            }

            Check.Bool("moved rules: uw1 has an undead creature for Smite Undead", undeadLevel >= 0, true);

            string[] kinds = { "living", "undead" };

            for (int kind = 0; kind < kinds.Length; kind++)
            {
                int level = kind == 0 ? 0 : undeadLevel;

                if (level < 0)
                    continue;

                for (int minor = 0; minor <= UWTargetSpellRules.ParalyseSpell + 1; minor++)
                {
                    // Fresh data for every cast: each spell changes the creature's record in the level.
                    DataImport fresh = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);
                    MobileFixture fixture = MakeMobileFixture(fresh, fresh.Session.World.Levels[level], UWGame.Uw1);
                    UWCreatureActor actor = kind == 0
                        ? MovedActor(fixture, a => a.Body.Health != null && !a.Body.Health.IsUndead)
                        : MovedActor(fixture, a => a.Body.Health != null && a.Body.Health.IsUndead);

                    if (actor == null)
                    {
                        Check.Fail("moved rules: uw1 target spell " + kinds[kind], "no such creature on level " + (level + 1));

                        break;
                    }

                    FakeWorld world = new FakeWorld(_context) { Data = fresh, Level = fresh.Session.World.Levels[level] };

                    Session.Random.Reseed(MovedRulesSeed);

                    UWTargetSpellRules.Result result = Session.TargetSpellRules.Cast(minor, actor, world);

                    now["uw1 target " + kinds[kind] + " minor " + minor] = "0x" + actor.Npc.ID.ToString("X") + " level "
                        + (level + 1) + " " + result + " goal " + actor.Npc.Goal + " attitude " + actor.Npc.Attitude
                        + " blows [" + string.Join("; ", world.BlowLines) + "]";

                    if (minor == UWTargetSpellRules.SmiteUndeadSpell)
                        Check.Str("moved rules: uw1 Smite Undead on a " + kinds[kind] + " creature",
                            result + " " + world.BlowLines.Count, kind == 0 ? "Missed 0" : "Spent 1");

                    if (minor == UWTargetSpellRules.PoisonSpell)
                        Check.Str("moved rules: uw1 Poison on a " + kinds[kind] + " creature always shows, one blow",
                            result + " " + world.BlowLines.Count, "Shown 1");
                }
            }

            Check.Str("moved rules: uw1 a target spell on no creature is missed",
                Session.TargetSpellRules.Cast(UWTargetSpellRules.PoisonSpell, null, new FakeWorld(_context)).ToString(), "Missed");
        }

        /// <summary>The release from the session player's motion: the flight's record against LaunchFromPlayer from
        /// FeetOf(motion) on a fresh fixture, the mana paid once it flew; with no missile world nothing flies and nothing is
        /// paid.</summary>
        private void MovedRelease(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            UWLevel level = data.Session.World.Levels[game == UWGame.Uw2 ? UWGameProfileUw2.NewGameLevel - 1 : 0];
            int tileX = game == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileX : GoldenMiddleOpenTile(level) % UWWorldScale.TilesPerAxis;
            int tileY = game == UWGame.Uw2 ? UWGameProfileUw2.NewGameTileY : GoldenMiddleOpenTile(level) / UWWorldScale.TilesPerAxis;
            string name = "moved rules: " + gameName + " release ";
            const int Fireball = 0x14;
            const int Cost = 5;

            MissileFixture fixture = BuildMissileFixture(data, level, game);
            UWPlayerMotion motion = new UWPlayerMotion(fixture, data.GameData.CommonObjectProperties);
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

            motion.PlaceInTile(tileX, tileY);
            fixture.Session.PlayerState.TakeMotion(motion);
            vitals.SetMana(30, 30);

            UWPendingSpellState state = new UWPendingSpellState();

            state.BeginProjectile(Fireball, 28, 4, Cost);

            UWFlight flight = state.Release(fixture.Missiles, 0x40, 0, data.GameData.ObjectProperties,
                fixture.Session.Game.Combat, vitals);
            UWSpot feet = UWMissileWorld.FeetOf(motion);

            MissileFixture other = BuildMissileFixture(data, level, game);
            UWFlight expected = other.Missiles.LaunchFromPlayer(null, Fireball, feet, 0, 0x40, 0, 4, 28,
                UWRunicMagic.GetProjectileDamageType(Fireball, data.GameData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(Fireball),
                UWPendingSpellState.SpellMissileHp);

            bool same = flight != null && expected != null && flight.Record.TileX == expected.Record.TileX
                && flight.Record.TileY == expected.Record.TileY && flight.Record.FineX == expected.Record.FineX
                && flight.Record.FineY == expected.Record.FineY && flight.Record.FineZ == expected.Record.FineZ
                && flight.Record.HeadingByte == expected.Record.HeadingByte && flight.BaseDamage == expected.BaseDamage
                && flight.DamageType == expected.DamageType && flight.Record.Hp == UWPendingSpellState.SpellMissileHp;

            Check.Bool(name + "flies from the motion's feet as LaunchFromPlayer from that spot", same, true);
            Check.Str(name + "pays the held mana once it flew, the projectile no longer waits",
                vitals.CurrentMana + " " + state.ProjectileId + " " + state.TakeManaCost(), (30 - Cost) + " " + UWPendingSpellState.None + " 0");

            now[gameName + " release"] = "feet " + feet.Tile.X + "," + feet.Tile.Y + " " + feet.FineX + "/" + feet.FineY + " z" + feet.ZPos
                + (flight != null ? " flight " + flight.Record.TileX + "," + flight.Record.TileY + " " + flight.Record.FineX + "/"
                    + flight.Record.FineY + "/" + flight.Record.FineZ + " heading " + flight.Record.HeadingByte : " no flight");

            // No missile world: nothing flies, nothing is paid, the mana stays held for a later launch, the spell does not wait any more.
            UWPendingSpellState noRoom = new UWPendingSpellState();
            UWPlayerVitals full = new UWPlayerVitals(null, Session);

            full.SetMana(30, 30);
            noRoom.BeginProjectile(Fireball, 28, 4, Cost);

            UWFlight none = noRoom.Release(null, 0x40, 0, data.GameData.ObjectProperties, null, full);

            Check.Str(name + "without a launch pays nothing and forgets the projectile",
                (none == null) + " " + full.CurrentMana + " " + noRoom.ProjectileId, "True 30 " + UWPendingSpellState.None);
        }

        private void MovedRuneShelf(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData, 0x1234);

            Session = session;

            UWRuneShelfModel shelf = Session.PlayerState != null ? Session.PlayerState.RuneShelf : null;

            if (shelf == null)
            {
                Check.Fail("moved rules: uw1 rune shelf", "the session player has no shelf");

                return;
            }

            shelf.Put(new List<int> { 1, 2, 3 });

            string put = string.Join(",", shelf.Selected);

            shelf.Clear();

            Check.Str("moved rules: uw1 the rune shelf is the session player's, emptied without a HUD", put + " " + shelf.Selected.Count, "1,2,3 0");
        }

        private void MovedDjinn(DataImport import)
        {
            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWPlayerRecordUw2 file = import.Session.PlayerState.Record.FileUw2;

            if (file == null)
            {
                Check.Fail("moved rules: uw2 djinn", "no player file");

                return;
            }

            int clock = file.XClock(UWPlayerRecordUw2.DjinnClock);
            int castle = file.XClock(UWTrapRulesUw2.CastleXClock);
            int quest = file.GetQuest(UWDjinnRulesUw2.DaemonHeldQuest);

            try
            {
                // Rends: the line, then the player takes 255 untyped through the world.
                List<string> log = new List<string>();
                FakeWorld world = new FakeWorld(_context, log);

                file.SetXClock(UWPlayerRecordUw2.DjinnClock, 4);

                UWDjinnRulesUw2.BottleOutcome rends = Session.DjinnRulesUw2.Break(UWDjinnRulesUw2.BottleId, file, 69, 21, 52, world, world.Shown);

                Check.Str("moved rules: uw2 the early bottle rends: its line, then 255 to the player",
                    rends + " [" + string.Join("; ", log) + "] [" + string.Join("; ", world.BlowLines) + "]",
                    "Rends [general " + UWDjinnRulesUw2.DaemonRendsString + "] [player takes " + UWDjinnRulesUw2.RendDamage + " type " + UWDamageTypes.None + "]");

                // Wasted: the flash alone, no damage.
                List<string> wastedLog = new List<string>();
                FakeWorld wastedWorld = new FakeWorld(_context, wastedLog);

                file.SetXClock(UWPlayerRecordUw2.DjinnClock, 5);

                UWDjinnRulesUw2.BottleOutcome wasted = Session.DjinnRulesUw2.Break(UWDjinnRulesUw2.BottleId, file, 69, 23, 52, wastedWorld, wastedWorld.Shown);

                Check.Str("moved rules: uw2 a bound bottle broken elsewhere: the flash, nothing else",
                    wasted + " [" + string.Join("; ", wastedLog) + "] " + wastedWorld.BlowLines.Count,
                    "Wasted [flash " + UWDjinnRulesUw2.ReleaseFlashColour + "] 0");

                // Absorbed at the sigil: the flash, then the line.
                List<string> sigilLog = new List<string>();
                FakeWorld sigilWorld = new FakeWorld(_context, sigilLog);

                UWDjinnRulesUw2.BottleOutcome sigil = Session.DjinnRulesUw2.Break(UWDjinnRulesUw2.BottleId, file, 69, 22, 53, sigilWorld, sigilWorld.Shown);

                Check.Str("moved rules: uw2 the bottle at the sigil: the flash, then the absorption's line",
                    sigil + " [" + string.Join("; ", sigilLog) + "] " + sigilWorld.BlowLines.Count,
                    "Absorbed [flash " + UWDjinnRulesUw2.ReleaseFlashColour + "; general " + UWDjinnRulesUw2.DaemonAbsorbedString + "] 0");

                Check.Str("moved rules: uw2 not the bottle: nothing",
                    Session.DjinnRulesUw2.Break(0xE6, file, 69, 22, 53, sigilWorld, sigilWorld.Shown).ToString(), "NotTheBottle");

                // The oil in the mud water of level 26 (58/15): its line whenever OilInMud takes it.
                UWLevel mudLevel = import.Session.World.Levels[25];
                UWObject oil = import.Session.World.Levels[58].GetTile(53, 41).ObjectsInTile.Find(o => o != null && o.ID == 0xE6);
                List<string> oilLog = new List<string>();
                LoggingPresentation scroll = new LoggingPresentation(oilLog);

                file.SetXClock(UWPlayerRecordUw2.DjinnClock, 0);

                bool first = Session.DjinnRulesUw2.OilInWater(oil, mudLevel, 58, 15, file, scroll);
                bool again = Session.DjinnRulesUw2.OilInWater(oil, mudLevel, 58, 15, file, scroll);

                Check.Str("moved rules: uw2 the oil in the mud: its line each time it takes (do_filanium)",
                    first + " " + again + " [" + string.Join("; ", oilLog) + "]",
                    "True True [general " + UWDjinnRulesUw2.OilPermeatesString + "; general " + UWDjinnRulesUw2.OilPermeatesString + "]");
            }
            finally
            {
                file.SetXClock(UWPlayerRecordUw2.DjinnClock, clock);
                file.SetXClock(UWTrapRulesUw2.CastleXClock, castle);
                file.SetQuest(UWDjinnRulesUw2.DaemonHeldQuest, quest);
            }
        }
    }
}
