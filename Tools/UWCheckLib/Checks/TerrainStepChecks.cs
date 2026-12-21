using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Phase E step E4-9 (2026-12-07): the terrain's step of the game tick - the motion core's contact decides swimming
    /// and lava, the swim counter takes 0x60 on entering the water (the second game's without its record too since E9c),
    /// the lava rolls on the world's running time and strikes through the world's damage in both games (D49, phase E2 step
    /// E9c; the first game's went to the player's vitals until then), the automap takes the core's tile and the band sweeps once for a place, heading and light (again
    /// after InvalidateBand), none of it on the first game's Void; the make_noise calls at twenty a second - since E9d in both games, on the momentum the session movement measures from the
    /// core's place per step (a little under the core's speed in the Original steps: the place drops its fractions). The player walks east from dry floor through water onto lava.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckTerrainStep(DataImport pOData)
        {
            if (pOData == null)
                return;

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    bool lbUw2 = lOGame == UWGameProfiles.Uw2;
                    UWGameSession lOSession = new UWGameSession(lOGame, 1);
                    FakeMotionWorld lOMotionWorld = new FakeMotionWorld();

                    lOMotionWorld.Paint(12, 1, 12, 30, 1, 2, 1);
                    lOMotionWorld.Paint(13, 1, 30, 30, 1, 2, 2);

                    UWPlayerMotion lOMotion = fMakePlayer(lOMotionWorld, pOData, 10, 8);
                    FakeWorld lOWorld = new FakeWorld { Level = new UWLevel(0) { TileData = fOpenMap() }, Data = pOData };
                    TickHostStub lOHost = new TickHostStub { World = lOWorld, Session = lOSession };
                    UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
                    List<string> lOSeen = new List<string>();
                    int liNoises = 0;

                    UWGameSession.MakeCurrent(lOSession);
                    lOWorld.Level.EnsureAutomap();
                    lOSession.PlayerState.TakeMotion(lOMotion);
                    lOSession.PlayerState.TakeVitals(lOVitals, null);
                    lOVitals.ApplyConversationValues(lOVitals.Hunger, 200, lOVitals.CurrentMana, lOVitals.Poison);
                    lOSession.Terrain.NoiseDue += (piSound, piVolume) => liNoises++;
                    lOMotion.CameraYaw = 0x4000;

                    void Frames(string psWhat, int piFrames, bool pbWalk)
                    {
                        int liSweeps = lOSession.Terrain.Sweeps;
                        int liHp = lOVitals.CurrentHP;
                        int liExperience = lOVitals.Experience;

                        for (int liFrame = 0; liFrame < piFrames; liFrame++)
                        {
                            lOMotion.MotionCommand = pbWalk ? UWPlayerMotion.Command.Walk : UWPlayerMotion.Command.None;
                            lOMotion.Walk = pbWalk ? UWPlayerMotion.WalkRun : 0;

                            // The step as the session movement runs it: the momentum from the core's place (E9d, D48).
                            int liFromX = UWSessionMovement.SubFineX(lOMotion);
                            int liFromY = UWSessionMovement.SubFineY(lOMotion);

                            lOMotion.Frame(16);
                            lOSession.Movement.MeasureStep(lOMotion, liFromX, liFromY, 16);
                            lOSession.BeginFrame(new UWFrameInput(0.0625, false, false));
                            lOSession.StepScheduler(lOHost);
                            lOSession.StepTerrain(lOHost);
                        }

                        lOSeen.Add(psWhat + " " + lOMotion.TileX + "/" + lOMotion.TileY
                            + (lOSession.Terrain.IsSwimming ? " swims" : "") + (lOSession.Terrain.IsOnLava ? " lava" : "")
                            + " counter " + lOSession.Terrain.SwimCounter.ToString("X") + " hp -" + (liHp - lOVitals.CurrentHP)
                            + " sweeps " + (lOSession.Terrain.Sweeps - liSweeps) + " exp +" + (lOVitals.Experience - liExperience)
                            + " mapped " + fMappedTiles(lOWorld.Level) + " blows " + lOWorld.Blows.Count
                            + " momentum " + lOSession.Movement.Momentum + " speed " + lOMotion.Params.Speed);
                    }

                    Frames("dry", 4, true);
                    Frames("still", 4, false);
                    lOSession.Terrain.InvalidateBand();
                    Frames("invalidated", 1, false);
                    Frames("water", 16, true);
                    Frames("lava", 60, true);
                    lOHost.LevelIndex = lOSession.Rules.Levels.Void;
                    Frames("void", 8, true);

                    // In the dark: the session player's own light at level 0 (G-f2; until then the check had none and swept
                    // without a shade table, which mapped the whole band - the game always has a light).
                    Check.Str("terrain step (" + (lbUw2 ? "UW2" : "UW1") + "): tile, swimming, lava, counter, hp lost, sweeps, exp, mapped tiles"
                        + "; noises",
                        string.Join(", ", lOSeen) + "; noises " + liNoises,
                        lbUw2
                            ? "dry 10/8 counter 0 hp -0 sweeps 4 exp +4 mapped 125 blows 0 momentum 368 speed 384, still 10/8 counter 0 hp -0 sweeps 3 exp +0 mapped 125 blows 0 momentum 0 speed 0, "
                                + "invalidated 10/8 counter 0 hp -0 sweeps 1 exp +0 mapped 125 blows 0 momentum 0 speed 0, water 12/8 swims counter 60 hp -0 sweeps 16 exp +2 mapped 175 blows 0 momentum 160 speed 164, "
                                + "lava 18/8 lava counter 0 hp -0 sweeps 60 exp +6 mapped 325 blows 18 momentum 560 speed 575, void 19/8 lava counter 0 hp -0 sweeps 8 exp +2 mapped 350 blows 21 momentum 560 speed 575; noises 12"
                            : "dry 10/8 counter 0 hp -0 sweeps 4 exp +8 mapped 125 blows 0 momentum 368 speed 384, still 10/8 counter 0 hp -0 sweeps 3 exp +0 mapped 125 blows 0 momentum 0 speed 0, "
                                + "invalidated 10/8 counter 0 hp -0 sweeps 1 exp +0 mapped 125 blows 0 momentum 0 speed 0, water 12/8 swims counter 60 hp -0 sweeps 16 exp +4 mapped 175 blows 0 momentum 240 speed 246, "
                                + "lava 17/8 lava counter 0 hp -0 sweeps 60 exp +10 mapped 300 blows 23 momentum 400 speed 411, void 18/8 lava counter 0 hp -0 sweeps 0 exp +0 mapped 300 blows 25 momentum 400 speed 411; noises 11");

                    // The game's rows (IUWTerrainVariant, E9c) on a session without a record.
                    IUWTerrainVariant lIRows = lOGame.Terrain;

                    Check.Str("terrain rows (" + (lbUw2 ? "UW2" : "UW1") + "): footstep speed, strokes, ice steps, maps the Void, count from a new record, "
                        + "load without a record, lava hit without a record",
                        lIRows.FootstepSpeed + " " + lIRows.SwimStrokes + " " + lIRows.IceFootsteps + " " + lIRows.MapsLevel(lOSession.Rules, lOSession.Rules.Levels.Void)
                        + " " + lIRows.SwimCountFromRecord(lOSession.PlayerState.Record) + " " + lIRows.SwimLoad(lOSession.PlayerState, lOWorld)
                        + " " + lIRows.AfterLavaHit(lOSession.PlayerState.Record),
                        lbUw2 ? "47 True True True True -1 False" : "0 False False False False 0 False");
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>
        /// Cleanup plan 2 G-f5 (D183): water_set's punt_fightmode in both games - a player with the weapon drawn walks east
        /// into water; the weapon goes away once (UWGameSession.PuntFight, FightPunted), and drawing it again while swimming
        /// is refused, so nothing more is punted.
        /// </summary>
        private static void fCheckTerrainPunt(DataImport pOData)
        {
            if (pOData == null)
                return;

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    bool lbUw2 = lOGame == UWGameProfiles.Uw2;
                    UWGameSession lOSession = new UWGameSession(lOGame, 1);
                    FakeMotionWorld lOMotionWorld = new FakeMotionWorld();

                    lOMotionWorld.Paint(12, 1, 30, 30, 1, 2, 1);

                    UWPlayerMotion lOMotion = fMakePlayer(lOMotionWorld, pOData, 10, 8);
                    FakeWorld lOWorld = new FakeWorld { Level = new UWLevel(0) { TileData = fOpenMap() }, Data = pOData };
                    TickHostStub lOHost = new TickHostStub { World = lOWorld, Session = lOSession };
                    UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
                    UWPlayerData.NewCharacter lONew = new UWPlayerData.NewCharacter
                    {
                        Name = "Swimmer", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 20, Dexterity = 15, Intelligence = 14,
                        Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerData.SkillCount]
                    };
                    int liPunted = 0;

                    UWGameSession.MakeCurrent(lOSession);
                    lOWorld.Level.EnsureAutomap();

                    if (lbUw2)
                        lOSession.PlayerState.Record.Replace(UWPlayerRecordUw2.NewCharacter(lONew));
                    else
                        lOSession.PlayerState.Record.TakeFirstGame(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(lONew)));

                    lOSession.PlayerState.TakeMotion(lOMotion);
                    lOSession.PlayerState.TakeVitals(lOVitals, null);
                    lOSession.FightPunted += () => liPunted++;
                    lOMotion.CameraYaw = 0x4000;

                    void Walk(int piFrames)
                    {
                        for (int liFrame = 0; liFrame < piFrames; liFrame++)
                        {
                            lOMotion.MotionCommand = UWPlayerMotion.Command.Walk;
                            lOMotion.Walk = UWPlayerMotion.WalkRun;

                            int liFromX = UWSessionMovement.SubFineX(lOMotion);
                            int liFromY = UWSessionMovement.SubFineY(lOMotion);

                            lOMotion.Frame(16);
                            lOSession.Movement.MeasureStep(lOMotion, liFromX, liFromY, 16);
                            lOSession.BeginFrame(new UWFrameInput(0.0625, false, false));
                            lOSession.StepTerrain(lOHost);
                        }
                    }

                    Walk(2);
                    lOSession.Command.PickFight();

                    string lsDry = (lOSession.Terrain.IsSwimming ? "swims" : "dry") + " drawn " + lOSession.Command.IsFight + " punted " + liPunted;

                    Walk(16);

                    string lsWater = (lOSession.Terrain.IsSwimming ? "swims" : "dry") + " drawn " + lOSession.Command.IsFight + " punted " + liPunted;

                    lOSession.Command.PickFight();
                    Walk(8);

                    Check.Str("terrain punt (" + (lbUw2 ? "UW2" : "UW1") + "): drawn on dry floor, then in the water, then drawn again while swimming",
                        lsDry + "; " + lsWater + "; drawn " + lOSession.Command.IsFight + " punted " + liPunted,
                        "dry drawn True punted 0; swims drawn False punted 1; drawn False punted 1");
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The level's automap bytes that are not empty.</summary>
        private static int fMappedTiles(UWLevel pOLevel)
        {
            int liCount = 0;

            if (pOLevel.AutomapTiles == null)
                return 0;

            foreach (byte lyByte in pOLevel.AutomapTiles)
            {
                if (lyByte != 0)
                    liCount++;
            }

            return liCount;
        }
    }
}
