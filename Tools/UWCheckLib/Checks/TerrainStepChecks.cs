using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The terrain's step of the game tick: the motion core's contact decides swimming and lava, the swim counter takes 0x60
    /// on entering the water (the second game's without its record too), the lava rolls on the world's running time and
    /// strikes through the world's damage in both games, the automap takes the core's tile and the band sweeps once for a
    /// place, heading and light (again after InvalidateBand), none of it on the first game's Void; the make_noise calls at
    /// twenty a second in both games, on the momentum the session movement measures from the core's place per step (a
    /// little under the core's speed in the Original steps: the place drops its fractions). The player walks east from dry
    /// floor through water onto lava.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckTerrainStep(DataImport data)
        {
            if (data == null)
                return;

            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    bool isUw2 = game == UWGameProfiles.Uw2;
                    UWGameSession session = new UWGameSession(game, 1);
                    FakeMotionWorld motionWorld = new FakeMotionWorld(_context);

                    motionWorld.Paint(12, 1, 12, 30, 1, 2, 1);
                    motionWorld.Paint(13, 1, 30, 30, 1, 2, 2);

                    UWPlayerMotion motion = MakePlayer(motionWorld, data, 10, 8);
                    FakeWorld world = new FakeWorld(_context) { Level = new UWLevel(0) { TileData = OpenMap() }, Data = data };
                    TickStub tick = new TickStub { World = world, Session = session };
                    UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost(), session);
                    List<string> seen = new List<string>();
                    int noises = 0;

                    Session = session;
                    world.Level.EnsureAutomap();
                    session.PlayerState.TakeMotion(motion);
                    session.PlayerState.TakeVitals(vitals, null);
                    vitals.ApplyConversationValues(vitals.Needs.Hunger, 200, vitals.CurrentMana, vitals.Poison);
                    session.Terrain.NoiseDue += (sound, volume) => noises++;
                    motion.CameraYaw = 0x4000;

                    void Frames(string what, int frames, bool walk)
                    {
                        int sweeps = session.Terrain.Sweeps;
                        int hp = vitals.CurrentHP;
                        int experience = vitals.Skills.Experience;

                        for (int frame = 0; frame < frames; frame++)
                        {
                            motion.MotionCommand = walk ? UWPlayerMotion.Command.Walk : UWPlayerMotion.Command.None;
                            motion.Walk = walk ? UWPlayerMotion.WalkRun : 0;

                            // The step as the session movement runs it: the momentum from the core's place.
                            int fromX = UWSessionMovement.SubFineX(motion);
                            int fromY = UWSessionMovement.SubFineY(motion);

                            motion.Frame(16);
                            session.Movement.MeasureStep(motion, fromX, fromY, 16);
                            session.BeginFrame(new UWFrameInput(0.0625, false, false));
                            session.StepScheduler();
                            session.StepTerrain();
                        }

                        seen.Add(what + " " + motion.TileX + "/" + motion.TileY
                            + (session.Terrain.IsSwimming ? " swims" : "") + (session.Terrain.IsOnLava ? " lava" : "")
                            + " counter " + session.Terrain.SwimCounter.ToString("X") + " hp -" + (hp - vitals.CurrentHP)
                            + " sweeps " + (session.Terrain.Sweeps - sweeps) + " exp +" + (vitals.Skills.Experience - experience)
                            + " mapped " + MappedTiles(world.Level) + " blows " + world.BlowLines.Count
                            + " momentum " + session.Movement.Momentum + " speed " + motion.Params.Speed);
                    }

                    Frames("dry", 4, true);
                    Frames("still", 4, false);
                    session.Terrain.InvalidateBand();
                    Frames("invalidated", 1, false);
                    Frames("water", 16, true);
                    Frames("lava", 60, true);
                    tick.LevelIndex = session.Rules.Levels.Void;
                    Frames("void", 8, true);

                    // In the dark: the session player's own light at level 0. The game always has a light; without one the sweep would
                    // run without a shade table and map the whole band.
                    Check.Str("terrain step (" + (isUw2 ? "UW2" : "UW1") + "): tile, swimming, lava, counter, hp lost, sweeps, exp, mapped tiles"
                        + "; noises",
                        string.Join(", ", seen) + "; noises " + noises,
                        isUw2
                            ? "dry 10/8 counter 0 hp -0 sweeps 4 exp +4 mapped 125 blows 0 momentum 368 speed 384, still 10/8 counter 0 hp -0 sweeps 3 exp +0 mapped 125 blows 0 momentum 0 speed 0, "
                                + "invalidated 10/8 counter 0 hp -0 sweeps 1 exp +0 mapped 125 blows 0 momentum 0 speed 0, water 12/8 swims counter 60 hp -0 sweeps 16 exp +2 mapped 175 blows 0 momentum 160 speed 164, "
                                + "lava 18/8 lava counter 0 hp -0 sweeps 60 exp +6 mapped 325 blows 18 momentum 560 speed 575, void 19/8 lava counter 0 hp -0 sweeps 8 exp +2 mapped 350 blows 21 momentum 560 speed 575; noises 12"
                            : "dry 10/8 counter 0 hp -0 sweeps 4 exp +8 mapped 125 blows 0 momentum 368 speed 384, still 10/8 counter 0 hp -0 sweeps 3 exp +0 mapped 125 blows 0 momentum 0 speed 0, "
                                + "invalidated 10/8 counter 0 hp -0 sweeps 1 exp +0 mapped 125 blows 0 momentum 0 speed 0, water 12/8 swims counter 60 hp -0 sweeps 16 exp +4 mapped 175 blows 0 momentum 240 speed 246, "
                                + "lava 17/8 lava counter 0 hp -0 sweeps 60 exp +10 mapped 300 blows 23 momentum 400 speed 411, void 18/8 lava counter 0 hp -0 sweeps 0 exp +0 mapped 300 blows 25 momentum 400 speed 411; noises 11");

                    // The game's rows (IUWTerrainVariant) on a session without a record.
                    IUWTerrainVariant rows = game.Terrain;
                    UWTerrainFacts rowsFacts = game.Facts.Terrain;

                    Check.Str("terrain rows (" + (isUw2 ? "UW2" : "UW1") + "): footstep speed, strokes, ice steps, maps the Void, count from a new record, "
                        + "load without a record, lava hit without a record",
                        rowsFacts.FootstepSpeed + " " + rowsFacts.SwimStrokes + " " + rowsFacts.IceFootsteps + " " + rows.MapsLevel(session.Rules, session.Rules.Levels.Void)
                        + " " + rows.SwimCountFromRecord(session.PlayerState.Record) + " " + rows.SwimLoad(session.PlayerState, world.Data)
                        + " " + rows.AfterLavaHit(session.PlayerState.Record),
                        isUw2 ? "47 True True True True -1 False" : "0 False False False False 0 False");
                }
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>
        /// water_set's punt_fightmode in both games: a player with the weapon drawn walks east into water; the weapon goes away
        /// once (UWSessionCommand.PuntFight), and drawing it again while swimming is refused, so nothing more is
        /// punted.
        /// </summary>
        private void CheckTerrainPunt(DataImport data)
        {
            if (data == null)
                return;

            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    bool isUw2 = game == UWGameProfiles.Uw2;
                    UWGameSession session = new UWGameSession(game, 1);
                    FakeMotionWorld motionWorld = new FakeMotionWorld(_context);

                    motionWorld.Paint(12, 1, 30, 30, 1, 2, 1);

                    UWPlayerMotion motion = MakePlayer(motionWorld, data, 10, 8);
                    FakeWorld world = new FakeWorld(_context) { Level = new UWLevel(0) { TileData = OpenMap() }, Data = data };
                    TickStub tick = new TickStub { World = world, Session = session };
                    UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost(), session);
                    UWNewCharacter newCharacter = new UWNewCharacter(Session.Rules)
                    {
                        Name = "Swimmer", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 20, Dexterity = 15, Intelligence = 14,
                        Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerFile.SkillCount]
                    };
                    FightMusicPort music = new FightMusicPort();

                    Session = session;
                    world.Level.EnsureAutomap();

                    if (isUw2)
                        session.PlayerState.Record.Replace(UWPlayerRecordUw2.NewCharacter(newCharacter));
                    else
                        session.PlayerState.Record.Replace(UWPlayerRecordUw1.NewCharacter(newCharacter));

                    session.PlayerState.TakeMotion(motion);
                    session.PlayerState.TakeVitals(vitals, null);
                    session.Ports.Presentation = music;
                    motion.CameraYaw = 0x4000;

                    void Walk(int frames)
                    {
                        for (int frame = 0; frame < frames; frame++)
                        {
                            motion.MotionCommand = UWPlayerMotion.Command.Walk;
                            motion.Walk = UWPlayerMotion.WalkRun;

                            int fromX = UWSessionMovement.SubFineX(motion);
                            int fromY = UWSessionMovement.SubFineY(motion);

                            motion.Frame(16);
                            session.Movement.MeasureStep(motion, fromX, fromY, 16);
                            session.BeginFrame(new UWFrameInput(0.0625, false, false));
                            session.StepTerrain();
                        }
                    }

                    Walk(2);
                    session.Command.PickFight();

                    string dry = (session.Terrain.IsSwimming ? "swims" : "dry") + " drawn " + session.Command.IsFight + " punted " + music.CountOf(UWFightChange.PutAway);

                    Walk(16);

                    string water = (session.Terrain.IsSwimming ? "swims" : "dry") + " drawn " + session.Command.IsFight + " punted " + music.CountOf(UWFightChange.PutAway);

                    session.Command.PickFight();
                    Walk(8);

                    Check.Str("terrain punt (" + (isUw2 ? "UW2" : "UW1") + "): drawn on dry floor, then in the water, then drawn again while swimming",
                        dry + "; " + water + "; drawn " + session.Command.IsFight + " punted " + music.CountOf(UWFightChange.PutAway),
                        "dry drawn True punted 0; swims drawn False punted 1; drawn False punted 1");
                }
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The level's automap bytes that are not empty.</summary>
        private static int MappedTiles(UWLevel level)
        {
            int count = 0;

            if (level.AutomapTiles == null)
                return 0;

            foreach (byte tileByte in level.AutomapTiles)
            {
                if (tileByte != 0)
                    count++;
            }

            return count;
        }
    }
}
