using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MUSIC'S CHANGE MACHINE, PINNED (cleanup plan 2 phase B step 11, its sixth cluster, 2026-11-29): both games'
    /// selectors through the same scripted run - requests, blows, the weapon drawn and sheathed, pieces ending, the map,
    /// a damage - on five seeds, every frame's theme and request kept in Pins/music-machine.txt. Recorded before the two
    /// change/loop machines became one. Since G-f4c-2 (2026-12-20) the selectors draw from the presentation's generator,
    /// seeded with the rules' one; the run's last number "r" is the rules' generator, which the music no longer moves.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>A player whose piece ends when the script says so.</summary>
        private sealed class ScriptedMusicOutput : IUWMusicOutput
        {
            public bool IsReady => true;

            public bool IsPlaying { get; set; }

            public readonly List<string> Log = new List<string>();

            public void Play(int piTheme)
            {
                IsPlaying = true;
                Log.Add("play " + piTheme);
            }

            public void Stop()
            {
                IsPlaying = false;
                Log.Add("stop");
            }
        }

        private static void fCheckMusicMachinePin(CheckContext pOContext)
        {
            Check.Group("Music change machine (both games' selectors through one script)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            IUWRandom lIBefore = UWRandom.Source;

            try
            {
                for (int liSeed = 1; liSeed <= 5; liSeed++)
                {
                    lONow["uw1 seed " + liSeed] = fMusicScriptUw1(liSeed);
                    lONow["uw2 seed " + liSeed] = fMusicScriptUw2(liSeed);
                }
            }
            finally
            {
                UWRandom.Use(lIBefore);
            }

            fComparePins(pOContext, "music-machine.txt", "music machine", lONow, psKey => psKey.Substring(0, 3));
        }

        /// <summary>The script's frames: what happens before each refresh at that time.</summary>
        private static readonly (float Time, string What)[] msMusicScript =
        {
            (0f, "level"), (1f, "-"), (2f, "end"), (3f, "-"), (4f, "draw"), (5f, "-"), (6f, "blow"), (7f, "hurt"), (8f, "-"),
            (12f, "hurt-low"), (13f, "-"), (16f, "hurt"), (17f, "end"), (30f, "-"), (31f, "sheathe"), (32f, "end"), (33f, "map"),
            (34f, "end"), (35f, "game"), (36f, "end"), (37f, "victory"), (38f, "request"), (39f, "end"), (40f, "-"), (41f, "end"),
            (42f, "draw"), (43f, "end"), (44f, "-")
        };

        private static string fMusicScriptUw1(int piSeed)
        {
            ScriptedMusicOutput lOOut = new ScriptedMusicOutput();
            UWMusicSelector lOSelector = new UWMusicSelector(lOOut);
            StringBuilder lOText = new StringBuilder();
            bool lbDrawn = false;

            UWRandom.UseSeed(piSeed);
            UWGameSession.Current.PresentationRandom.Reseed(piSeed);

            foreach ((float lfTime, string lsWhat) in msMusicScript)
            {
                switch (lsWhat)
                {
                    case "level": lOSelector.PickLevelTheme(); break;
                    case "end": lOOut.IsPlaying = false; break;
                    case "draw": lbDrawn = true; lOSelector.OnWeaponDrawn(); break;
                    case "sheathe": lbDrawn = false; lOSelector.OnCombatModeLeft(); break;
                    case "blow": lOSelector.MarkCombat(lfTime); break;
                    case "hurt": lOSelector.OnPlayerDamaged(100, 100, lfTime, false); break;
                    case "hurt-low": lOSelector.OnPlayerDamaged(5, 100, lfTime, false); break;
                    case "map": lOSelector.OnGameView = false; lOSelector.ChangeTheme(UWMusicSelector.MapsAndLegendsTheme); break;
                    case "game": lOSelector.OnGameView = true; lOSelector.ResumeAfterInterruption(lbDrawn); break;
                    case "victory": lOSelector.ChangeTheme(UWMusicSelector.FanfareTheme); break;
                    case "request": lOSelector.ChangeTheme(UWMusicSelector.FirstLevelTheme); break;
                }

                lOSelector.Refresh(lbDrawn, lfTime);
                lOText.Append(lfTime).Append(':').Append(lOSelector.CurrentTheme).Append('/').Append(lOSelector.NewTheme).Append(' ');
            }

            return lOText + "| " + string.Join("; ", lOOut.Log) + " | r" + UWRandom.Next(1000);
        }

        private static string fMusicScriptUw2(int piSeed)
        {
            ScriptedMusicOutput lOOut = new ScriptedMusicOutput();
            UWMusicSelectorUw2 lOSelector = new UWMusicSelectorUw2(lOOut);
            StringBuilder lOText = new StringBuilder();
            bool lbDrawn = false;
            bool lbGame = true;
            int liLevel = 10;

            UWRandom.UseSeed(piSeed);
            UWGameSession.Current.PresentationRandom.Reseed(piSeed);

            foreach ((float lfTime, string lsWhat) in msMusicScript)
            {
                switch (lsWhat)
                {
                    case "level": lOSelector.TurnOn(liLevel); break;
                    case "end": lOOut.IsPlaying = false; break;
                    case "draw": lbDrawn = true; lOSelector.OnWeaponDrawn(); break;
                    case "sheathe": lbDrawn = false; lOSelector.OnWeaponSheathed(liLevel); break;
                    case "blow": lOSelector.MarkCombat(lfTime); break;
                    case "hurt": lOSelector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(100, 100)); lOSelector.MarkCombat(lfTime); break;
                    case "hurt-low": lOSelector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(5, 100)); lOSelector.MarkCombat(lfTime); break;
                    case "map": lbGame = false; lOSelector.SetNewMusic(UWMusicSelectorUw2.FollowTheme); break;
                    case "game": lbGame = true; liLevel = 20; lOSelector.SetRandomWalkingMusic(UWMusicSelectorUw2.PickKeep, liLevel); break;
                    case "victory": lOSelector.SetNewMusic(UWMusicSelectorUw2.VictoryTheme); break;
                    case "request": lOSelector.SetNewMusic(UWMusicSelectorUw2.FirstWalkingTheme); break;
                }

                lOSelector.ChangeMusicMaybe(lbDrawn, lbGame, liLevel, lfTime);
                lOText.Append(lfTime).Append(':').Append(lOSelector.CurrentTheme).Append('/').Append(lOSelector.NewTheme).Append(' ');
            }

            return lOText + "| " + string.Join("; ", lOOut.Log) + " | r" + UWRandom.Next(1000);
        }
    }
}
