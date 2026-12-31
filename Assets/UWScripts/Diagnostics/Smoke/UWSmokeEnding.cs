using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE GAME'S END by its own way, the main menu after it, and the switch to the other game and back.
    /// </summary>
    internal sealed class UWSmokeEnding : UWSmokeStep
    {
        public UWSmokeEnding(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE GAME'S END, each game's own way in, its sequences ended the regular way (EndSequence) until the main menu stands.
        ///   - The first game: the talisman counter to 0 (nothing for a second unflagged), the check flagged as the last
        ///     talisman flags it, and the next frame's victory check (check_victory, UWGameSession.StepVictory) launches - the moongate, the flight into it, the journey to the Ethereal Void with
        ///     the counter at 0xFF; there the victory as the Void's end trap flags it (UWGameSession.FlagEndGame): cutscene 1, the two
        ///     victory screens, the main menu.
        ///   - The second game: a conversation opened, the end left in quest 143 as a script leaves it, the conversation
        ///     closed - cs_check plays the end (UWGameSession.PlayEnd, UWEndFlow): cutscene 2, the end screens, the credits, the main menu. With
        ///     nobody to talk to the end is played as cs_check plays it, and the step says so.
        /// </summary>
        internal IEnumerator Ending()
        {
            if (!WorldReady())
            {
                Fail("ending", "no world to end");
                yield break;
            }

            Scene.Holds.ReleaseAll();
            yield return Settled();

            string way;

            if (IsUw2)
            {
                yield return EndingWayUw2();
                way = _endingWay;
            }
            else
            {
                yield return EndingWayUw1();
                way = _endingWay;
            }

            if (way == null)
                yield break;

            float until = Time.realtimeSinceStartup + 40f;
            int sequences = 0;

            while (Time.realtimeSinceStartup < until && !Scene.Screens.IsMainMenuOpen)
            {
                if (EndSequence())
                    sequences++;

                yield return UpTo(0.5f, () => Scene.Screens.IsMainMenuOpen);
            }

            if (Scene.Screens.IsMainMenuOpen && sequences > 0)
                Ok("ending", way + "; " + sequences + " sequence(s) ended, the main menu");
            else
                Fail("ending", way + "; after 40 seconds " + sequences + " sequence(s) ended, main menu open " + Scene.Screens.IsMainMenuOpen);
        }

        /// <summary>The way into the end the ending step took, null when it failed (the step's failure told).</summary>
        private string _endingWay;

        /// <summary>The first game's way: the counter to 0, the launch, the journey to the Void, the victory played.</summary>
        private IEnumerator EndingWayUw1()
        {
            _endingWay = null;

            UWGameSession session = Scene.Session;
            int voidLevel = session.Rules.Levels.Void;
            bool launched = false;
            bool arrived = false;
            float until = Time.realtimeSinceStartup + 30f;

            Scene.Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);

            // ONLY WHEN FLAGGED: the counter at 0 alone launches nothing; the last talisman flags the check (editchng(0x400)),
            // as FlagVictoryCheck does here.
            float unflaggedUntil = Time.realtimeSinceStartup + 1f;

            while (Time.realtimeSinceStartup < unflaggedUntil)
            {
                if (session.Endgame.IsLaunching)
                {
                    Fail("ending", "the talisman counter at 0 launched without the victory check flagged");
                    yield break;
                }

                yield return null;
            }

            session.FlagVictoryCheck();
            until = Time.realtimeSinceStartup + 30f;

            while (Time.realtimeSinceStartup < until)
            {
                launched |= Scene.Session.Endgame.IsLaunching;

                if (launched && !Scene.Session.Endgame.IsLaunching && WorldReady() && Scene.LevelIndex == voidLevel
                    && Scene.Session.Quests.Get(UWEndgameRules.TalismanQuestFlag) == UWEndgameRules.TalismansAfterVictory)
                {
                    arrived = true;
                    break;
                }

                yield return null;
            }

            if (!launched)
            {
                Fail("ending", "the talisman counter at 0 launched nothing in 30 seconds");
                yield break;
            }

            if (!arrived)
            {
                Fail("ending", "launched, but not in the Void (level " + (voidLevel + 1) + ") with the counter at 0xFF after 30 seconds: level "
                    + (Scene.Level != null ? Scene.LevelIndex + 1 : 0) + ", counter "
                    + Scene.Session.Quests.Get(UWEndgameRules.TalismanQuestFlag));
                yield break;
            }

            UWTilePos tile = PlayerTile();

            // Three seconds in the Void: its step runs its ticks (about 32 a second) and now and then an effect.
            int voidTicks = 0;
            int voidEffects = 0;
            Action<UWVoidRules.Effect> count = effect => voidEffects++;

            session.VoidEffectDue += count;

            float voidUntil = Time.realtimeSinceStartup + 3f;

            while (Time.realtimeSinceStartup < voidUntil)
            {
                yield return null;
                voidTicks += session.VoidTicks;
            }

            session.VoidEffectDue -= count;

            if (voidTicks == 0)
            {
                Fail("ending", "in the Void, but its step ran no tick in three seconds");
                yield break;
            }

            // The end trap's way (TRIGGER.C, trap 0x3F): EndGameMode and the flag; the next frame's check plays the victory.
            Scene.Session.FlagEndGame(1);

            float winUntil = Time.realtimeSinceStartup + 2f;

            while (!Scene.Session.Flow.IsEnding && Time.realtimeSinceStartup < winUntil)
                yield return null;

            if (!Scene.Session.Flow.IsEnding)
            {
                Fail("ending", "in the Void, but the end trap's flag played no victory in two seconds");
                yield break;
            }

            _endingWay = "unflagged nothing for a second, flagged the counter at 0 launched, through the moongate to level " + (voidLevel + 1) + " at " + tile.X + "/" + tile.Y
                + " with the counter at 0xFF, " + voidTicks + " Void tick(s) and " + voidEffects + " effect(s) in three seconds, the victory played by the end trap's flag";
        }

        /// <summary>The second game's way: a conversation closed with the end left in quest 143 (cs_check).</summary>
        private IEnumerator EndingWayUw2()
        {
            _endingWay = null;

            UWPlayerRecordUw2 file = Scene.Session.PlayerState.Record.FileUw2;
            UWGameScreenUw2 screen = Uw2.Screen;

            if (file == null || screen == null)
            {
                Fail("ending", "no record or no game screen");
                yield break;
            }

            UWCritter partner = NearestCreature(c => !c.IsDead && c.Npc != null
                && c.Npc.WhoAmI > 0 && c.Npc.WhoAmI < 255);
            UWEntityInfo entity = null;

            if (partner != null)
            {
                foreach (UWEntityInfo candidate in Scene.LevelPicture.GetWorldEntities())
                {
                    if (candidate != null && candidate.ObjectData == partner.Npc)
                    {
                        entity = candidate;
                        break;
                    }
                }
            }

            if (entity != null)
            {
                Scene.Session.Talk.TalkTo(entity.ObjectData);

                yield return UpTo(2f, () => Scene.Screens.IsConversationOpen);
            }

            UWConversationScreen conversation = Scene.Conversation;

            if (!Scene.Screens.IsConversationOpen)
            {
                // Nobody to talk to here: the end as cs_check plays it.
                Scene.Session.PlayEnd();
                _endingWay = "nobody to talk to on level " + (Scene.LevelIndex + 1) + ", the end played as cs_check plays it";

                yield break;
            }

            int whoami = partner.Npc.WhoAmI;

            file.SetQuest(UWStoryRulesUw2.PendingCutsceneQuest, UWStoryRulesUw2.EndingCutscene + 1);
            conversation.Close();

            float until = Time.realtimeSinceStartup + 5f;

            while (Time.realtimeSinceStartup < until && !Scene.Session.Flow.IsEnding)
                yield return null;

            if (!Scene.Session.Flow.IsEnding)
            {
                Fail("ending", "whoami " + whoami + "'s conversation closed with the end in quest " + UWStoryRulesUw2.PendingCutsceneQuest
                    + ", but the end did not start");
                yield break;
            }

            _endingWay = "whoami " + whoami + "'s conversation closed with the end in quest " + UWStoryRulesUw2.PendingCutsceneQuest
                + ", cs_check played it";
        }

        internal IEnumerator Leave()
        {
            // The death step may have ended the game already (the first game without a silver tree).
            if (!Scene.Screens.IsMainMenuOpen)
                Scene.GameStart.LeaveToMainMenu();

            yield return Until("the main menu with no world behind it", () => Scene.Screens.IsMainMenuOpen && !Scene.Game.IsWorldRunning && !Scene.World.Critters.Any(), 15f);

            bool worldGone = Scene.Data != null && !Scene.Game.IsWorldRunning;
            int creatures = System.Linq.Enumerable.Count(Scene.World.Critters);

            if (Scene.Screens.IsMainMenuOpen && worldGone && creatures == 0)
                Ok("leave", "the main menu with no world behind it");
            else
                Fail("leave", "menu open " + Scene.Screens.IsMainMenuOpen + ", world gone " + worldGone + ", creatures still active " + creatures);

            yield return Shot("menu");
            SwitchLine();
            yield return MenuAsks();
        }

        /// <summary>
        /// THE SWITCH BOTH WAYS: UWGameStart.SwitchGame as the corner's click does, to the other game and back, each timed until
        /// its menu stands. Fails when a menu does not come, when the system pointer shows over the loading cover, when the
        /// pointer is captured on the way, when it moves, or when the menu's own theme does not start.
        /// The opening is switched on for the step (and back after it): a switch must not play it, which the step fails on as
        /// well.
        /// </summary>
        internal IEnumerator SwitchBothWays()
        {
            IUWGameProfile here = Scene.Installation.Game;
            IUWGameProfile other = null;

            foreach (IUWGameProfile game in Scene.Installation.Offered())
            {
                if (game != here)
                    other = game;
            }

            if (other == null)
            {
                Skip("switch both ways", "the installation holds one game only");
                yield break;
            }

            StringBuilder text = new StringBuilder();
            string problem = null;
            bool openingWas = Scene.Settings.ShowOpeningSequence;

            Scene.Settings.ShowOpeningSequence = true;

            foreach (IUWGameProfile target in new[] { other, here })
            {
                Vector2 before = Scene.Input.Pointer.Position;
                float start = Time.realtimeSinceStartup;
                int arrowFrames = 0;
                int lockedFrames = 0;
                int openingFrames = 0;
                List<string> heard = new List<string>();

                Scene.Audio.Heard = heard.Add;
                Scene.GameStart.SwitchGame(target);
                yield return null;

                while ((Scene.Installation.Game != target || !Scene.Screens.IsMainMenuOpen || Scene.Cover.IsShown)
                    && Time.realtimeSinceStartup - start < 15f)
                {
                    if (Cursor.visible && Scene.Cover.IsShown)
                        arrowFrames++;

                    if (Cursor.lockState == CursorLockMode.Locked)
                        lockedFrames++;

                    if (Scene.IntroPlayer != null && Scene.IntroPlayer.IsPlaying)
                        openingFrames++;

                    yield return null;
                }

                int ms = Mathf.RoundToInt((Time.realtimeSinceStartup - start) * 1000f);
                float moved = (Scene.Input.Pointer.Position - before).magnitude;

                // The menu's theme is asked for as it shows and starts with the next frames.
                yield return Until("the menu's theme", () => !Scene.SoundOptions.MusicEnabled || (Scene.Audio.IsMusicPlaying && (heard.FindLast(sound => sound.StartsWith("music")) ?? "").EndsWith("music 1")), 3f);

                Scene.Audio.Heard = null;

                string music = string.Join(", ", heard.FindAll(sound => sound.StartsWith("music")));
                string name = target == UWGameProfiles.Uw1 ? "to UW1" : "to UW2";

                text.Append((text.Length > 0 ? "; " : string.Empty) + name + " " + ms + " ms, the arrow over the black in "
                    + arrowFrames + " frames, captured in " + lockedFrames + ", the pointer moved " + moved.ToString("0") + " px, the opening in "
                    + openingFrames + " frames, " + (music.Length > 0 ? music : "no music"));

                if (Scene.Installation.Game != target || Scene.Cover.IsShown)
                    problem = problem ?? name + ": no menu after 15 s";
                else if (openingFrames > 0)
                    problem = problem ?? name + ": the opening played";
                else if (arrowFrames > 0 || lockedFrames > 0 || moved > 1f)
                    problem = problem ?? name + ": the pointer";
                else if (Scene.SoundOptions.MusicEnabled && (!music.EndsWith("music 1") || !Scene.Audio.IsMusicPlaying))
                    problem = problem ?? name + ": the menu's theme did not start";
            }

            Scene.Settings.ShowOpeningSequence = openingWas;
            Scene.Settings.Save();

            if (problem == null)
                Ok("switch both ways", text.ToString());
            else
                Fail("switch both ways", problem + " - " + text);
        }

        /// <summary>
        /// THE MAIN MENU LOOKS FOR NO SAVE WHILE IT STANDS: sixty frames of the menu, no ask of the save folder (the second
        /// game's menu must not work out the save folder and check the slots several times a frame).
        /// </summary>
        private IEnumerator MenuAsks()
        {
            int before = Scene.Installation.SavegameRootAsks;
            int lookupsBefore = Scene.Installation.Lookups;
            int frames = 0;

            for (; frames < 60 && Scene.Screens.IsMainMenuOpen; frames++)
                yield return null;

            // The games offered are asked again as a menu shown or a scene started asks: from the settings, not the disk.
            Scene.Installation.Offered();

            int asks = Scene.Installation.SavegameRootAsks - before;
            int lookups = Scene.Installation.Lookups - lookupsBefore;
            string text = frames + " frames of the menu, the save folder worked out " + asks + " times, the games offered looked up "
                + lookups + " times (" + Scene.Installation.Lookups + " in the run)";

            if (frames < 60)
                Fail("menu asks", "the menu did not stay: " + text);
            else if (asks != 0 || lookups != 0)
                Fail("menu asks", text);
            else
                Ok("menu asks", text);
        }

        /// <summary>
        /// THE OTHER GAME ON THE MAIN MENU: the bottom left corner names the other game where the installation holds it, as the
        /// other game's title picture read from its image (the text "> Ultima Underworld II" stands in only where it cannot be
        /// read, a failure here); skipped where it holds one game only.
        /// </summary>
        private void SwitchLine()
        {
            IUWGameProfile other = null;

            foreach (IUWGameProfile game in Scene.Installation.Offered())
            {
                if (game != Scene.Installation.Game)
                    other = game;
            }

            string wanted = other == null ? null : IsUw2 ? "title picture of Ultima Underworld" : "title picture of Ultima Underworld II";

            if (other == null)
                Skip("switch line", "the installation holds one game only");
            else if (Scene.Screens.MainMenuSwitchLine == wanted)
                Ok("switch line", "the main menu offers \"" + Scene.Screens.MainMenuSwitchLine + "\"");
            else
                Fail("switch line", "wanted \"" + wanted + "\", shown \"" + (Scene.Screens.MainMenuSwitchLine ?? "nothing") + "\"");
        }
    }
}
