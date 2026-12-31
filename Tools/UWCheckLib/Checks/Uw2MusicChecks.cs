using System.Collections.Generic;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S MUSIC (UWMusicSelectorUw2, UW2 plan phase 5 part A): the walking themes by world, the menu's
    /// theme followed by 10, the session's first theme, a level change within a world and into another, the armed theme,
    /// the victory theme holding off requests, the combat timeout and the eight seconds between combat themes; with
    /// the data, every theme's two pieces.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A music output that writes down what it plays; a piece plays until the check ends it.</summary>
        private sealed class LoggingMusicOutput : IUWMusicOutputPort
        {
            public readonly List<string> Log = new List<string>();

            public bool IsReady => true;

            public bool IsPlaying { get; set; }

            public void Play(int theme)
            {
                Log.Add(theme.ToString());
                IsPlaying = true;
            }

            public void Stop()
            {
                Log.Add("stop");
                IsPlaying = false;
            }

            public string Take()
            {
                string log = string.Join(" ", Log);

                Log.Clear();

                return log;
            }
        }

        private void CheckUw2Music(CheckContext context)
        {
            Check.Group("UW2 music: walking themes by world, the menu, the session, the armed and victory themes, combat");

            // The worlds: (level - 1) / 8, nine; each its three walking themes.
            Check.Str("the worlds of levels 1, 8, 9, 17, 69, 80 (kept in the table) | world 0's and 8's walking themes",
                UWMusicSelectorUw2.WorldOf(1) + " " + UWMusicSelectorUw2.WorldOf(8) + " " + UWMusicSelectorUw2.WorldOf(9) + " "
                + UWMusicSelectorUw2.WorldOf(17) + " " + UWMusicSelectorUw2.WorldOf(69) + " " + UWMusicSelectorUw2.WorldOf(80) + " | "
                + UWMusicSelectorUw2.WalkingTheme(0, 0) + " " + UWMusicSelectorUw2.WalkingTheme(0, 1) + " " + UWMusicSelectorUw2.WalkingTheme(0, 2) + " "
                + UWMusicSelectorUw2.WalkingTheme(8, 0) + " " + UWMusicSelectorUw2.WalkingTheme(8, 1) + " " + UWMusicSelectorUw2.WalkingTheme(8, 2),
                "0 0 1 2 8 8 | 10 12 14 8 12 9");

            // The menu: theme 1, then 10 when it ends, and 10 again.
            LoggingMusicOutput output = new LoggingMusicOutput();
            UWMusicSelectorUw2 music = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);

            music.SetNewMusic(UWMusicSelectorUw2.MenuTheme);
            music.ChangeMusicMaybe(false, false, 1, 0f);
            music.LoopMusicMaybe();
            string menu = output.Take();
            output.IsPlaying = false;
            music.LoopMusicMaybe();
            output.IsPlaying = false;
            music.LoopMusicMaybe();
            menu += " | " + output.Take();

            Check.Str("the menu: theme 1 (a piece playing stays) | over: 10, and 10 again", menu, "1 | 10 10");

            // The session on level 1: the world's first theme at once, over the menu's; a level within the world keeps it,
            // the next world (level 9) its first; the weapon drawn: 5; sheathed: one of the world's three.
            music = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);
            music.LoadNewMusic(UWMusicSelectorUw2.MenuTheme);
            output.Take();
            music.SetRandomWalkingMusic(UWMusicSelectorUw2.PickFirst, 1);
            music.ChangeMusicMaybe(false, true, 1, 0f);
            music.SetRandomWalkingMusic(UWMusicSelectorUw2.PickKeep, 3);
            music.ChangeMusicMaybe(false, true, 3, 1f);
            music.SetRandomWalkingMusic(UWMusicSelectorUw2.PickKeep, 9);
            music.ChangeMusicMaybe(false, true, 9, 2f);
            music.OnWeaponDrawn();
            music.ChangeMusicMaybe(true, true, 9, 3f);
            string walk = output.Take();
            music.OnWeaponPutAway(9);
            music.ChangeMusicMaybe(false, true, 9, 4f);
            int sheathed = music.CurrentTheme;

            Check.Str("the session: the world's first (10), kept on level 3, level 9's first (9), drawn 5 | sheathed: one of 9 10 15",
                walk + " | " + (sheathed == 9 || sheathed == 10 || sheathed == 15), "10 9 5 | True");

            // A piece over in the session: a walking theme repeats or another of the world; the weapon drawn after a walking
            // theme: 5; the armed theme over, weapon still drawn: 5 again.
            output.IsPlaying = false;
            music.ChangeMusicMaybe(true, true, 9, 5f);
            output.IsPlaying = false;
            music.ChangeMusicMaybe(true, true, 9, 6f);
            string over = output.Take();

            Check.Str("a piece over with the weapon drawn: the armed theme, and again", over.Substring(over.IndexOf(' ') + 1), "5 5");

            // The victory theme: a request is dropped while it plays (set_new_music), the walking choice is not; over: on
            // the game screen a walking theme follows.
            music = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);
            music.LoadNewMusic(UWMusicSelectorUw2.VictoryTheme);
            output.Take();
            music.SetNewMusic(UWMusicSelectorUw2.CombatTheme);
            int asked = music.NewTheme;
            music.ChangeMusicMaybe(false, true, 1, 0f);
            string victory = asked + " " + output.Take();
            output.IsPlaying = false;
            music.ChangeMusicMaybe(false, true, 1, 1f);
            int after = music.CurrentTheme;

            Check.Str("victory playing: a request dropped (0), nothing loads | over: a walking theme of world 0",
                victory + " | " + (after == 10 || after == 12 || after == 14), "0  | True");

            // Combat: ten seconds after the last blow the theme gives way (drawn: 5); one combat theme replaces another
            // at most every eight seconds, and a refused one counts as a change (theme_changed set again).
            music = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);
            output.IsPlaying = true;
            music.LoadNewMusic(UWMusicSelectorUw2.ArmedTheme);
            output.Take();
            music.SetNewMusic(UWMusicSelectorUw2.CombatTheme);
            music.MarkCombat(100f);
            music.ChangeMusicMaybe(true, true, 1, 100f);
            music.SetNewMusic(UWMusicSelectorUw2.DangerTheme);
            music.MarkCombat(101f);
            music.ChangeMusicMaybe(true, true, 1, 101f);
            music.SetNewMusic(UWMusicSelectorUw2.FoeHurtTheme);
            music.MarkCombat(105f);
            music.ChangeMusicMaybe(true, true, 1, 105f);
            music.SetNewMusic(UWMusicSelectorUw2.FoeHurtTheme);
            music.MarkCombat(112f);
            music.ChangeMusicMaybe(true, true, 1, 112f);
            string combat = output.Take();
            music.SetNewMusic(UWMusicSelectorUw2.FoeHurtTheme);
            music.MarkCombat(114f);
            music.ChangeMusicMaybe(true, true, 1, 114f);
            combat += " | " + output.Take();
            music.SetNewMusic(UWMusicSelectorUw2.FoeHurtTheme);
            music.MarkCombat(123f);
            music.ChangeMusicMaybe(true, true, 1, 123f);
            combat += " | " + output.Take();
            music.ChangeMusicMaybe(true, true, 1, 130f);
            music.ChangeMusicMaybe(true, true, 1, 133.5f);
            combat += " | " + output.Take();

            Check.Str("combat: 3 over armed, 4 (8 s after none) | 2 refused at 105, 112, 114 (each refusal a change) | 2 at 123 | 10 s after: drawn 5",
                combat, "3 4 |  | 2 | 5");

            // Switched on with nothing loaded: a walking theme of the world.
            music = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);
            music.TurnOn(17);
            int on = music.CurrentTheme;

            Check.Str("turned on with nothing loaded on level 17: world 2's first", on.ToString(), "11");

            // Part B: the creatures' numbers by game, the swing that leaves a combat theme alone, the player's damage.
            IUWCritterVariant one = UWGameProfiles.Uw1.Critter;
            UWCritterFacts oneFacts = UWGameProfiles.Uw1.Facts.Critter;
            IUWCritterVariant two = UWGameProfiles.Uw2.Critter;
            UWCritterFacts twoFacts = UWGameProfiles.Uw2.Facts.Critter;

            Check.Str("combat and foe-hurt themes UW1 | UW2; keeps: UW1 6 over 5, UW2 a swing over 2, UW2 a blow's 3 over 2, UW2 a swing over 5",
                oneFacts.CombatTheme + " " + oneFacts.FoeHurtTheme + " | " + twoFacts.CombatTheme + " " + twoFacts.FoeHurtTheme + "; "
                + one.KeepsPlayingTheme(6, 5, false) + " " + two.KeepsPlayingTheme(3, 2, true) + " " + two.KeepsPlayingTheme(3, 2, false)
                + " " + two.KeepsPlayingTheme(3, 5, true),
                "6 5 | 3 2; True True False False");

            Check.Str("the player damaged: 31 of 120 -> combat, 30 -> danger (30 * 64 / 121 is 15), 0 of 1 -> danger",
                UWMusicSelectorUw2.PlayerDamagedTheme(31, 120) + " " + UWMusicSelectorUw2.PlayerDamagedTheme(30, 120) + " "
                + UWMusicSelectorUw2.PlayerDamagedTheme(0, 1), "3 4 4");

            // The death cries by kind (crit_die): 0 none, 2/3/4 their effects, the rest 6.
            UWObjectClassProperties.Critter row = new UWObjectClassProperties.Critter();
            string cries = string.Empty;

            for (byte kind = 0; kind < 8; kind++)
            {
                row.DeathSound = kind;
                cries += (cries.Length > 0 ? " " : string.Empty) + two.DeathCry(row);
            }

            Check.Str("UW2 death cries for kinds 0-7", cries, "-1 6 34 35 36 6 6 6");

            // The footsteps by category on frames 1 and 3 (AI.C:1179): the first game's table, the second game's.
            string steps = string.Empty;

            for (int category = 1; category <= 7; category++)
                steps += (category > 1 ? " " : string.Empty) + one.FootstepSound(category, 1) + "/" + one.FootstepSound(category, 3)
                    + ":" + two.FootstepSound(category, 1) + "/" + two.FootstepSound(category, 3);

            Check.Str("footsteps by category, UW1:UW2 on frames 1/3 (the lurker's 3: 5 a splash sample in UW1's table, 0x27 in UW2's)",
                steps, "1/2:90/91 23/23:23/23 5/5:39/39 14/14:14/14 13/13:13/13 -1/-1:47/48 -1/-1:29/29");

            // The save's switches (word 0x302): written as 1 or 0 beside the detail bits, read back.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            int detail = file.Record[UWPlayerRecordUw2.DetailByteOffset] >> UWPlayerRecordUw2.DetailShift;
            file.WriteSoundAndMusic(false, true);
            string switches = file.SoundOn + " " + file.MusicOn + " "
                + file.Record[UWPlayerRecordUw2.DetailByteOffset].ToString("X2");
            file.WriteSoundAndMusic(true, false);
            switches += " | " + file.SoundOn + " " + file.MusicOn + " "
                + (file.Record[UWPlayerRecordUw2.DetailByteOffset] >> UWPlayerRecordUw2.DetailShift == detail);

            Check.Str("the save's sound and music switches: sound off, music on (byte) | sound on, music off, detail kept",
                switches, "False True " + ((detail << 4) | 4).ToString("X2") + " | True False True");

            CheckUw2MusicPieces(context);
        }

        /// <summary>Every theme the second game asks for has its AdLib and MT-32 piece (UWAnn, UWRnn).</summary>
        private static void CheckUw2MusicPieces(CheckContext context)
        {
            string data = context.Uw2DataPath;

            if (data == null)
                return;

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWSound sound = UWSoundFolders.Of(import.GameData);
            List<string> missing = new List<string>();
            int found = 0;

            for (int theme = 1; theme <= 0x19; theme++)
            {
                if (theme > UWMusicSelectorUw2.LastWalkingTheme && theme < UWMusicSelectorUw2.IntroTheme)
                    continue;

                foreach (bool adlib in new[] { true, false })
                {
                    UWXmi xmi = sound != null ? sound.GetMusic(UWMusicSelector.GetFileNumber(theme), adlib) : null;

                    if (xmi != null && xmi.IsLoaded && xmi.Sequences.Count > 0)
                        found++;
                    else
                        missing.Add(UWSoundsDat.MusicName(UWGame.Uw2, theme, !adlib));
                }
            }

            Check.Str("the pieces of themes 1-15, 0x18, 0x19, UWA and UWR: found | missing", found + " | " + string.Join(" ", missing), "34 | ");

            // The death kinds the shipped creatures carry, and that every cry is in SOUNDS.DAT.
            SortedDictionary<int, int> kindCounts = new SortedDictionary<int, int>();
            bool criesKnown = true;

            for (int id = 0x40; id < 0x80; id++)
            {
                if (!import.GameData.ObjectClassProperties.TryGetCritter(id, out UWObjectClassProperties.Critter row))
                    continue;

                kindCounts.TryGetValue(row.DeathSound, out int count);
                kindCounts[row.DeathSound] = count + 1;

                int cry = UWGameProfiles.Uw2.Critter.DeathCry(row);

                if (cry >= 0 && (sound == null || cry >= sound.Effects.Count))
                    criesKnown = false;
            }

            string kinds = string.Empty;

            foreach (KeyValuePair<int, int> kind in kindCounts)
                kinds += (kinds.Length > 0 ? " " : string.Empty) + kind.Key + ":" + kind.Value;

            Check.Str("UW2 creatures by death kind (kind:count)", kinds, "0:13 1:24 2:16 3:7 4:4");
            Check.Str("every UW2 death cry has a SOUNDS.DAT entry", criesKnown.ToString(), "True");
        }
    }
}
