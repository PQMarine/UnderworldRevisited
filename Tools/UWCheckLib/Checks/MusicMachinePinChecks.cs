using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MUSIC'S CHANGE MACHINE, PINNED: both games'
    /// selectors through the same scripted run - requests, blows, the weapon drawn and sheathed, pieces ending, the map,
    /// a damage - on five seeds, every frame's theme and request kept in Pins/music-machine.txt. The selectors draw from the
    /// presentation's generator, seeded with the rules' one; the run's last number "r" is the rules' generator, which the
    /// music does not move.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A player whose piece ends when the script says so.</summary>
        private sealed class ScriptedMusicOutput : IUWMusicOutputPort
        {
            public bool IsReady => true;

            public bool IsPlaying { get; set; }

            public readonly List<string> Log = new List<string>();

            public void Play(int theme)
            {
                IsPlaying = true;
                Log.Add("play " + theme);
            }

            public void Stop()
            {
                IsPlaying = false;
                Log.Add("stop");
            }
        }

        private void CheckMusicMachinePin(CheckContext context)
        {
            Check.Group("Music change machine (both games' selectors through one script)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            IUWRandom before = Session.Random.Active;

            try
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    now["uw1 seed " + seed] = MusicScriptUw1(seed);
                    now["uw2 seed " + seed] = MusicScriptUw2(seed);
                }
            }
            finally
            {
                Session.Random.Use(before);
            }

            ComparePins(context, "music-machine.txt", "music machine", now, key => key.Substring(0, 3));
        }

        /// <summary>The script's frames: what happens before each refresh at that time.</summary>
        private static readonly (float Time, string What)[] s_musicScript =
        {
            (0f, "level"), (1f, "-"), (2f, "end"), (3f, "-"), (4f, "draw"), (5f, "-"), (6f, "blow"), (7f, "hurt"), (8f, "-"),
            (12f, "hurt-low"), (13f, "-"), (16f, "hurt"), (17f, "end"), (30f, "-"), (31f, "sheathe"), (32f, "end"), (33f, "map"),
            (34f, "end"), (35f, "game"), (36f, "end"), (37f, "victory"), (38f, "request"), (39f, "end"), (40f, "-"), (41f, "end"),
            (42f, "draw"), (43f, "end"), (44f, "-")
        };

        private string MusicScriptUw1(int seed)
        {
            ScriptedMusicOutput output = new ScriptedMusicOutput();
            UWMusicSelector selector = new UWMusicSelector(output, () => Session.PresentationRandom);
            StringBuilder text = new StringBuilder();
            bool drawn = false;

            Session.Random.Reseed(seed);
            Session.PresentationRandom.Reseed(seed);

            foreach ((float time, string what) in s_musicScript)
            {
                switch (what)
                {
                    case "level": selector.PickLevelTheme(); break;
                    case "end": output.IsPlaying = false; break;
                    case "draw": drawn = true; selector.OnWeaponDrawn(); break;
                    case "sheathe": drawn = false; selector.OnWeaponSheathed(); break;
                    case "blow": selector.MarkCombat(time); break;
                    case "hurt": selector.OnPlayerDamaged(100, 100, time, false); break;
                    case "hurt-low": selector.OnPlayerDamaged(5, 100, time, false); break;
                    case "map": selector.OnGameView = false; selector.ChangeTheme(UWMusicSelector.MapsAndLegendsTheme); break;
                    case "game": selector.OnGameView = true; selector.ResumeAfterInterruption(drawn); break;
                    case "victory": selector.ChangeTheme(UWMusicSelector.FanfareTheme); break;
                    case "request": selector.ChangeTheme(UWMusicSelector.FirstLevelTheme); break;
                }

                selector.Refresh(drawn, time);
                text.Append(time).Append(':').Append(selector.CurrentTheme).Append('/').Append(selector.NewTheme).Append(' ');
            }

            return text + "| " + string.Join("; ", output.Log) + " | r" + Session.Random.Next(1000);
        }

        private string MusicScriptUw2(int seed)
        {
            ScriptedMusicOutput output = new ScriptedMusicOutput();
            UWMusicSelectorUw2 selector = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);
            StringBuilder text = new StringBuilder();
            bool drawn = false;
            bool game = true;
            int level = 10;

            Session.Random.Reseed(seed);
            Session.PresentationRandom.Reseed(seed);

            foreach ((float time, string what) in s_musicScript)
            {
                switch (what)
                {
                    case "level": selector.TurnOn(level); break;
                    case "end": output.IsPlaying = false; break;
                    case "draw": drawn = true; selector.OnWeaponDrawn(); break;
                    case "sheathe": drawn = false; selector.OnWeaponPutAway(level); break;
                    case "blow": selector.MarkCombat(time); break;
                    case "hurt": selector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(100, 100)); selector.MarkCombat(time); break;
                    case "hurt-low": selector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(5, 100)); selector.MarkCombat(time); break;
                    case "map": game = false; selector.SetNewMusic(UWMusicSelectorUw2.FollowTheme); break;
                    case "game": game = true; level = 20; selector.SetRandomWalkingMusic(UWMusicSelectorUw2.PickKeep, level); break;
                    case "victory": selector.SetNewMusic(UWMusicSelectorUw2.VictoryTheme); break;
                    case "request": selector.SetNewMusic(UWMusicSelectorUw2.FirstWalkingTheme); break;
                }

                selector.ChangeMusicMaybe(drawn, game, level, time);
                text.Append(time).Append(':').Append(selector.CurrentTheme).Append('/').Append(selector.NewTheme).Append(' ');
            }

            return text + "| " + string.Join("; ", output.Log) + " | r" + Session.Random.Next(1000);
        }
    }
}
