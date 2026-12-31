using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GAME WITHOUT UNITY: the game facade
    /// (UWGameFacade) starts a saved game of each game from a save folder alone and runs three seconds of frames over the
    /// core's tick, standing still. It starts on the save's level, the first game says its restore line, the clock and the
    /// generator move, and two runs with the same seed end in the same state (the run that RunTrace.ps1 -Headless compares
    /// with the player's trace is the same facade, Tools/UWTraceRun). The saves are new characters saved into a scratch
    /// slot first, so the group needs only the games' data.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Three seconds at the trace's sixtieth.</summary>
        private const int FacadeFrames = 3 * UWTraceScript.FramesPerSecond;

        private const int FacadeSeed = 0x5EED;

        private void CheckGameFacade(CheckContext context)
        {
            Check.Group("Game facade (G-f4c-2: a saved game started and run three seconds without Unity, both games)");

            UWGameSession before = Session;
            string scratch = Path.Combine(Path.GetTempPath(), "UWSelfCheck-GameFacade");

            try
            {
                if (Directory.Exists(scratch))
                    Directory.Delete(scratch, true);

                Directory.CreateDirectory(scratch);

                if (context.Data != null && context.Data.Session.World.Levels != null)
                    CheckFacadeGame(context.DataPath, UWGameProfiles.Uw1, scratch);
                else
                    Check.Pass("game facade: the first game", "no data here: skipped");

                if (context.Uw2DataPath != null)
                    CheckFacadeGame(context.Uw2DataPath, UWGameProfiles.Uw2, scratch);
                else
                    Check.Pass("game facade: the second game", "no second game here: skipped");
            }
            finally
            {
                Session = before;

                try
                {
                    if (Directory.Exists(scratch))
                        Directory.Delete(scratch, true);
                }
                catch
                {
                }
            }
        }

        /// <summary>One game: a new character saved, then started twice through the facade and run.</summary>
        private void CheckFacadeGame(string data, IUWGameProfile profile, string scratch)
        {
            bool isUw2 = profile.Game == UWGame.Uw2;
            string game = isUw2 ? "uw2" : "uw1";
            string slot = Path.Combine(scratch, game.ToUpperInvariant() + "-SAVE");
            string error = FacadeSave(data, profile, slot);

            Check.Bool("game facade: " + game + " a new character saved for the run" + (error != null ? " (" + error + ")" : ""),
                error == null, true);

            if (error != null)
                return;

            string first = FacadeRun(data, profile, slot, Path.Combine(scratch, game + "-run1"), game, true);
            string second = FacadeRun(data, profile, slot, Path.Combine(scratch, game + "-run2"), game, false);

            Check.Str("game facade: " + game + " two runs with the same seed end the same", second, first);

            if (isUw2)
                CheckFacadeJail(data, profile, slot, Path.Combine(scratch, game + "-jail"));
        }

        /// <summary>
        /// put_player_in_jail without Unity - the saved character started through the facade, the weapon drawn
        /// and some experience given, then the jail (UWDeathRulesUw2.PutInJail, as the session's death seat calls it) and a
        /// second of frames for the faded move: the cell on the castle's level, the weapon put away (punt_fightmode), a
        /// ninth of the experience gone, quest 112 set and the clock on by 40 minutes less the clock's minute modulo 20,
        /// less 60 to 149 seconds.
        /// </summary>
        private void CheckFacadeJail(string data, IUWGameProfile profile, string slot, string copy)
        {
            CopyFolder(slot, copy);

            UWGameFacade facade = UWGameFacade.Start(data, copy, profile, FacadeSeed, null, out string error);

            Check.Bool("game facade: uw2 jail, the save starts" + (error != null ? " (" + error + ")" : ""), facade != null, true);

            if (facade == null)
                return;

            try
            {
                UWGameSession session = facade.Session;

                facade.Frame(UWTraceScript.FrameSeconds, null);

                UWPlayerVitals vitals = session.PlayerState.Vitals;
                UWPlayerRecordUw2 file = session.PlayerState.Record.FileUw2;
                FightMusicPort music = new FightMusicPort();

                vitals.Skills.ChangeExperience(900, session.World.LevelIndex);
                session.Command.PickFight();
                session.Ports.Presentation = music;

                bool drawn = session.Command.IsFight;
                int xp = vitals.Skills.Experience;
                int clock = file.GameClock;
                int minute = (int)((uint)clock / 0x3C00 % 0x14);

                session.DeathRulesUw2.PutInJail(vitals, session.World.LevelIndex);

                // The loss at once: the new squares of the cell bring their own experience in the frames after.
                int lost = xp - vitals.Skills.Experience;

                for (int frame = 0; frame < UWTraceScript.FramesPerSecond; frame++)
                    facade.Frame(UWTraceScript.FrameSeconds, null);

                UWPlayerMotion motion = session.PlayerState.Motion;
                int seconds = (file.GameClock - clock) >> 8;
                int most = (0x28 - minute) * 0x3C - 0x3C;
                int least = most - 0x59;

                Check.Str("game facade: uw2 jail - level, tile, drawn before and after, punted, experience lost, quest 112",
                    "level " + session.World.LevelIndex + " tile " + (motion != null ? motion.TileX + "/" + motion.TileY : "-")
                        + " drawn " + drawn + " " + session.Command.IsFight + " punted " + music.CountOf(UWFightChange.PutAway)
                        + " xp -" + lost + " quest " + file.GetQuest(UWDeathRulesUw2.JailedQuest),
                    "level " + (UWDeathRulesUw2.JailLevel - 1) + " tile " + UWDeathRulesUw2.JailTileX + "/" + UWDeathRulesUw2.JailTileY
                        + " drawn True False punted 1 xp -" + (xp / 9) + " quest 1");
                Check.Bool("game facade: uw2 jail, the clock passed " + seconds + " s (" + least + " to " + most + ")",
                    seconds >= least && seconds <= most + 2, true);
            }
            finally
            {
                facade.End();
            }
        }

        /// <summary>A new character of the game started on the session and saved into slot; null, or what failed.</summary>
        private string FacadeSave(string data, IUWGameProfile profile, string slot)
        {
            DataImport dataImport = new DataImport(data, null, null, profile);
            UWGameSession session = dataImport.Session;
            bool started;
            // Real attributes: the jail sets the hit points to the strength, and with 0 the player would die again.
            UWNewCharacter newCharacter = new UWNewCharacter(Session.Rules)
            {
                Name = "Facade", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 20, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerFile.SkillCount]
            };

            Session = session;

            if (profile.Game == UWGame.Uw2)
            {
                session.Start.NewCharacter(newCharacter);
                started = session.Start.StartSecondGame(dataImport);
            }
            else
            {
                session.Start.NewCharacter(newCharacter);
                started = session.Start.StartFirstGame(dataImport);
            }

            if (!started)
                return "the new character did not start";

            return session.Save.Write(slot, "facade", true, false);
        }

        /// <summary>The save copied to copy, started through the facade with the fixed seed and run FacadeFrames standing
        /// still; the state at the end as a line (level, spot, rolls, the vitals' clock, experience). check: the start,
        /// the restore line and the movement of the clock and the generator are checked as well.</summary>
        private static string FacadeRun(string data, IUWGameProfile profile, string slot, string copy, string game, bool check)
        {
            CopyFolder(slot, copy);

            List<string> said = new List<string>();
            UWGameFacade facade = UWGameFacade.Start(data, copy, profile, FacadeSeed, said.Add, out string error);

            if (check)
                Check.Bool("game facade: " + game + " the save starts without Unity" + (error != null ? " (" + error + ")" : ""),
                    facade != null, true);

            if (facade == null)
                return "(not started: " + error + ")";

            try
            {
                UWGameSession session = facade.Session;
                int level = session.World.LevelIndex;
                long drawsBefore = session.Random.Draws;

                // The first frame makes the second game's vitals from its record; the clock is measured from there.
                facade.Frame(UWTraceScript.FrameSeconds, null);

                int clockBefore = session.PlayerState.Vitals != null ? session.PlayerState.Vitals.ClockValue : 0;

                for (int frame = 1; frame < FacadeFrames; frame++)
                    facade.Frame(UWTraceScript.FrameSeconds, null);

                UWPlayerVitals vitals = session.PlayerState.Vitals;
                UWPlayerMotion motion = session.PlayerState.Motion;
                int clock = vitals != null ? vitals.ClockValue : 0;

                if (check)
                {
                    Check.Bool("game facade: " + game + " the session's world is built and running",
                        session.World.IsLevelBuilt && session.World.IsRunning, true);
                    Check.Str("game facade: " + game + " the restore line is said first",
                        said.Count > 0 ? said[0] : "(none)",
                        facade.Session.Game.Facts.Save.RestoredLine(facade.Session.Texts));

                    // The frames after the first at 256 PIT ticks a second (the clock's own rounding allows a frame or two).
                    int expected = (FacadeFrames - 1) * UWPlayerTick.PitTicksPerSecond / UWTraceScript.FramesPerSecond;

                    Check.Bool("game facade: " + game + " the vitals' clock ran about three seconds (" + (clock - clockBefore) + " ticks)",
                        Math.Abs(clock - clockBefore - expected) <= 8, true);
                    Check.Bool("game facade: " + game + " the rules drew from the generator (" + (session.Random.Draws - drawsBefore) + ")",
                        session.Random.Draws > drawsBefore, true);
                }

                return "level " + level + " spot " + (motion != null ? motion.Params.X + "," + motion.Params.Y + "," + motion.CameraYaw : "-")
                    + " rolls " + session.Random.Draws + " clock " + clock + " xp " + (vitals != null ? vitals.Skills.Experience : -1)
                    + " said " + said.Count;
            }
            finally
            {
                facade.End();
            }
        }
    }
}
