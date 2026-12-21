using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GAME WITHOUT UNITY (cleanup plan 2, phase G step G-f4c-2, 2026-12-20; D177 (a)): the game facade
    /// (UWGameFacade) starts a saved game of each game from a save folder alone and runs three seconds of frames over the
    /// core's tick, standing still. It starts on the save's level, the first game says its restore line, the clock and the
    /// generator move, and two runs with the same seed end in the same state (the run that RunTrace.ps1 -Headless compares
    /// with the player's trace is the same facade, Tools/UWTraceRun). The saves are new characters saved into a scratch
    /// slot first, so the group needs only the games' data.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>Three seconds at the trace's sixtieth.</summary>
        private const int FacadeFrames = 3 * UWTraceScript.FramesPerSecond;

        private const int FacadeSeed = 0x5EED;

        private static void fCheckGameFacade(CheckContext pOContext)
        {
            Check.Group("Game facade (G-f4c-2: a saved game started and run three seconds without Unity, both games)");

            UWGameSession lOBefore = UWGameSession.Current;
            IUWTickHost lIHostBefore = UWProgramRun.Current.TickHost;
            int? liSeedBefore = UWSessionRandom.FixedSeed;
            string lsScratch = Path.Combine(Path.GetTempPath(), "UWSelfCheck-GameFacade");

            try
            {
                if (Directory.Exists(lsScratch))
                    Directory.Delete(lsScratch, true);

                Directory.CreateDirectory(lsScratch);

                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fCheckFacadeGame(pOContext.DataPath, UWGameProfiles.Uw1, lsScratch);
                else
                    Check.Pass("game facade: the first game", "no data here: skipped");

                if (pOContext.Uw2DataPath != null)
                    fCheckFacadeGame(pOContext.Uw2DataPath, UWGameProfiles.Uw2, lsScratch);
                else
                    Check.Pass("game facade: the second game", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.End();
                UWGameSession.MakeCurrent(lOBefore);
                UWProgramRun.Current.TickHost = lIHostBefore;
                UWSessionRandom.FixedSeed = liSeedBefore;

                try
                {
                    if (Directory.Exists(lsScratch))
                        Directory.Delete(lsScratch, true);
                }
                catch
                {
                }
            }
        }

        /// <summary>One game: a new character saved, then started twice through the facade and run.</summary>
        private static void fCheckFacadeGame(string psData, IUWGameProfile pOProfile, string psScratch)
        {
            bool lbUw2 = pOProfile.Game == UWGame.Uw2;
            string lsGame = lbUw2 ? "uw2" : "uw1";
            string lsSlot = Path.Combine(psScratch, lsGame.ToUpperInvariant() + "-SAVE");
            string lsError = fFacadeSave(psData, pOProfile, lsSlot);

            Check.Bool("game facade: " + lsGame + " a new character saved for the run" + (lsError != null ? " (" + lsError + ")" : ""),
                lsError == null, true);

            if (lsError != null)
                return;

            string lsFirst = fFacadeRun(psData, pOProfile, lsSlot, Path.Combine(psScratch, lsGame + "-run1"), lsGame, true);
            string lsSecond = fFacadeRun(psData, pOProfile, lsSlot, Path.Combine(psScratch, lsGame + "-run2"), lsGame, false);

            Check.Str("game facade: " + lsGame + " two runs with the same seed end the same", lsSecond, lsFirst);

            if (lbUw2)
                fCheckFacadeJail(psData, pOProfile, lsSlot, Path.Combine(psScratch, lsGame + "-jail"));
        }

        /// <summary>
        /// G-f5 (D184): put_player_in_jail without Unity - the saved character started through the facade, the weapon drawn
        /// and some experience given, then the jail (UWDeathRulesUw2.PutInJail, as the session's death seat calls it) and a
        /// second of frames for the faded move: the cell on the castle's level, the weapon put away (punt_fightmode), a
        /// ninth of the experience gone, quest 112 set and the clock on by 40 minutes less the clock's minute modulo 20,
        /// less 60 to 149 seconds.
        /// </summary>
        private static void fCheckFacadeJail(string psData, IUWGameProfile pOProfile, string psSlot, string psCopy)
        {
            fCopyFolder(psSlot, psCopy);

            UWGameFacade lOFacade = UWGameFacade.Start(psData, psCopy, pOProfile, FacadeSeed, null, out string lsError);

            Check.Bool("game facade: uw2 jail, the save starts" + (lsError != null ? " (" + lsError + ")" : ""), lOFacade != null, true);

            if (lOFacade == null)
                return;

            try
            {
                UWGameSession lOSession = lOFacade.Session;

                lOFacade.Frame(UWTraceScript.FrameSeconds, null);

                UWPlayerVitals lOVitals = lOSession.PlayerState.Vitals;
                UWPlayerFile lOFile = lOSession.PlayerState.Record.FileUw2;
                int liPunted = 0;

                lOVitals.ChangeExperience(900, lOSession.World.LevelIndex);
                lOSession.Command.PickFight();
                lOSession.FightPunted += () => liPunted++;

                bool lbDrawn = lOSession.Command.IsFight;
                int liXp = lOVitals.Experience;
                int liClock = UWPlayerRecordUw2.GameClock(lOFile);
                int liMinute = (int)((uint)liClock / 0x3C00 % 0x14);

                UWDeathRulesUw2.PutInJail(lOSession, lOVitals, lOSession.World.LevelIndex);

                // The loss at once: the new squares of the cell bring their own experience in the frames after.
                int liLost = liXp - lOVitals.Experience;

                for (int liFrame = 0; liFrame < UWTraceScript.FramesPerSecond; liFrame++)
                    lOFacade.Frame(UWTraceScript.FrameSeconds, null);

                UWPlayerMotion lOMotion = lOSession.PlayerState.Motion;
                int liSeconds = (UWPlayerRecordUw2.GameClock(lOFile) - liClock) >> 8;
                int liMost = (0x28 - liMinute) * 0x3C - 0x3C;
                int liLeast = liMost - 0x59;

                Check.Str("game facade: uw2 jail - level, tile, drawn before and after, punted, experience lost, quest 112",
                    "level " + lOSession.World.LevelIndex + " tile " + (lOMotion != null ? lOMotion.TileX + "/" + lOMotion.TileY : "-")
                        + " drawn " + lbDrawn + " " + lOSession.Command.IsFight + " punted " + liPunted
                        + " xp -" + liLost + " quest " + UWPlayerRecordUw2.GetQuest(lOFile, UWDeathRulesUw2.JailedQuest),
                    "level " + (UWDeathRulesUw2.JailLevel - 1) + " tile " + UWDeathRulesUw2.JailTileX + "/" + UWDeathRulesUw2.JailTileY
                        + " drawn True False punted 1 xp -" + (liXp / 9) + " quest 1");
                Check.Bool("game facade: uw2 jail, the clock passed " + liSeconds + " s (" + liLeast + " to " + liMost + ")",
                    liSeconds >= liLeast && liSeconds <= liMost + 2, true);
            }
            finally
            {
                lOFacade.End();
            }
        }

        /// <summary>A new character of the game started on the session and saved into psSlot; null, or what failed.</summary>
        private static string fFacadeSave(string psData, IUWGameProfile pOProfile, string psSlot)
        {
            DataImport lOData = new DataImport(psData, null, null, pOProfile);
            UWGameSession lOSession = lOData.Session;
            bool lbStarted;
            // Real attributes (G-f5): the jail sets the hit points to the strength, and with 0 the player died again.
            UWPlayerData.NewCharacter lONew = new UWPlayerData.NewCharacter
            {
                Name = "Facade", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 20, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerData.SkillCount]
            };

            UWGameSession.MakeCurrent(lOSession);

            if (pOProfile.Game == UWGame.Uw2)
            {
                UWSaveCodec.StartNewCharacterUw2(lOSession, lONew);
                lbStarted = UWSessionStart.StartSecondGame(lOSession, lOData, null, out _);
            }
            else
            {
                lOSession.ReplacePlayer(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(lONew)));
                lbStarted = UWSessionStart.StartFirstGame(lOSession, lOData, true, 0, null);
            }

            if (!lbStarted)
                return "the new character did not start";

            return UWSessionSave.Write(lOSession, psSlot, "facade", true, false);
        }

        /// <summary>The save copied to psCopy, started through the facade with the fixed seed and run FacadeFrames standing
        /// still; the state at the end as a line (level, spot, rolls, the vitals' clock, experience). pbCheck: the start,
        /// the restore line and the movement of the clock and the generator are checked as well.</summary>
        private static string fFacadeRun(string psData, IUWGameProfile pOProfile, string psSlot, string psCopy, string psGame, bool pbCheck)
        {
            fCopyFolder(psSlot, psCopy);

            List<string> lsSaid = new List<string>();
            UWGameFacade lOFacade = UWGameFacade.Start(psData, psCopy, pOProfile, FacadeSeed, lsSaid.Add, out string lsError);

            if (pbCheck)
                Check.Bool("game facade: " + psGame + " the save starts without Unity" + (lsError != null ? " (" + lsError + ")" : ""),
                    lOFacade != null, true);

            if (lOFacade == null)
                return "(not started: " + lsError + ")";

            try
            {
                UWGameSession lOSession = lOFacade.Session;
                int liLevel = lOSession.World.LevelIndex;
                long llDrawsBefore = lOSession.Random.Draws;

                // The first frame makes the second game's vitals from its record; the clock is measured from there.
                lOFacade.Frame(UWTraceScript.FrameSeconds, null);

                int liClockBefore = lOSession.PlayerState.Vitals != null ? lOSession.PlayerState.Vitals.ClockValue : 0;

                for (int liFrame = 1; liFrame < FacadeFrames; liFrame++)
                    lOFacade.Frame(UWTraceScript.FrameSeconds, null);

                UWPlayerVitals lOVitals = lOSession.PlayerState.Vitals;
                UWPlayerMotion lOMotion = lOSession.PlayerState.Motion;
                int liClock = lOVitals != null ? lOVitals.ClockValue : 0;

                if (pbCheck)
                {
                    Check.Bool("game facade: " + psGame + " the session's world is built and running",
                        lOSession.World.IsLevelBuilt && lOSession.World.IsRunning, true);
                    Check.Str("game facade: " + psGame + " the first game says its restore line (the second game none)",
                        lsSaid.Count > 0 ? lsSaid[0] : "(none)",
                        pOProfile.Game == UWGame.Uw2 ? "(none)" : UWGameFacade.RestoreLine(lOFacade.Data));

                    // The frames after the first at 256 PIT ticks a second (the clock's own rounding allows a frame or two).
                    int liExpected = (FacadeFrames - 1) * UWPlayerTick.PitTicksPerSecond / UWTraceScript.FramesPerSecond;

                    Check.Bool("game facade: " + psGame + " the vitals' clock ran about three seconds (" + (liClock - liClockBefore) + " ticks)",
                        Math.Abs(liClock - liClockBefore - liExpected) <= 8, true);
                    Check.Bool("game facade: " + psGame + " the rules drew from the generator (" + (lOSession.Random.Draws - llDrawsBefore) + ")",
                        lOSession.Random.Draws > llDrawsBefore, true);
                }

                return "level " + liLevel + " spot " + (lOMotion != null ? lOMotion.Params.X + "," + lOMotion.Params.Y + "," + lOMotion.CameraYaw : "-")
                    + " rolls " + lOSession.Random.Draws + " clock " + liClock + " xp " + (lOVitals != null ? lOVitals.Experience : -1)
                    + " said " + lsSaid.Count;
            }
            finally
            {
                lOFacade.End();
            }
        }
    }
}
