using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER IS THE CORE'S (cleanup plan 2, phase G step G-f2, 2026-12-18): the session's player of each game made
    /// from a new character's record (the game's own new-character bytes, as a save holds them) without Unity - the vitals and the host with the game's core policy (the components
    /// made them until then), the inventory model, the light, the view's pitch with the original's steps and the second
    /// game's swing, and the motion the level build makes, with a placement that waited for it. The frame hooks run with
    /// no presenter (no picture), and the vitals reach the record after ticks that ran, in both games.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSessionPlayerGames(CheckContext pOContext)
        {
            Check.Group("Session player per game (G-f2: vitals, host, policy, inventory, light, pitch, motion without Unity)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                fCheckSessionPlayerUw1(pOContext.Data);

                if (pOContext.Uw2DataPath != null)
                    fCheckSessionPlayerUw2(pOContext.Data);

                fCheckViewPitch();
                fCheckMotionByBuild(pOContext.Data);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static void fCheckSessionPlayerUw1(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;

            UWGameSession.MakeCurrent(lOSession);
            lOPlayer.Record.TakeFirstGame(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter
            {
                Name = "Selfcheck", Strength = 20, Dexterity = 18, Intelligence = 16, MaxVitality = 35, MaxMana = 4,
                Skills = new int[UWPlayerData.SkillCount]
            })));

            UWPlayerVitals lOVitals = lOPlayer.BeginFirstGame(pOData);

            lOVitals.Initialise(pOData, UWPlayerVitals.StartValues.Default, lOPlayer.Record.CharacterUw1);

            Check.Bool("session player UW1: the game's begin makes the vitals, the host and the first game's policy",
                ReferenceEquals(lOPlayer.Vitals, lOVitals) && lOPlayer.Host != null && lOPlayer.Policy is UWPlayerPolicyUw1
                && ReferenceEquals(lOPlayer.Status, lOPlayer.Host.Status) && lOPlayer.Presenter == null, true);
            Check.Int("session player UW1: the vitals start from the record's character", lOVitals.CurrentHP,
                lOPlayer.Record.CharacterUw1 != null ? lOPlayer.Record.CharacterUw1.CurrentVitality : -1);

            UWInventoryModel lOInventory = lOPlayer.MakeInventory(() => pOData, () => null);

            Check.Bool("session player UW1: the session makes the inventory model and holds it, its light the player's",
                ReferenceEquals(lOPlayer.Inventory, lOInventory) && lOPlayer.Light.CarriedLightObjectId == 0
                && ReferenceEquals(lOPlayer.Light.ObjectProperties, pOData.GameData.ObjectProperties), true);

            // A change of the vitals reaches the record at once (the host's write-through), and the frame hooks run without a
            // picture and keep it so (UWPlayerRecordVitals after ticks that ran).
            UWPlayerPolicy lOPolicy = lOPlayer.Policy;
            int liHp = System.Math.Max(1, lOVitals.CurrentHP - 3);

            lOVitals.ApplyConversationValues(lOVitals.Hunger, liHp, lOVitals.CurrentMana, lOVitals.Poison);

            bool lbAtOnce = UWPlayerRecordVitals.Difference(lOPlayer.Record.FileUw1, lOVitals) == null && lOVitals.CurrentHP == liHp;

            lOPolicy.OnFrameStart();
            lOPolicy.OnClockAdvanced(16);
            lOPolicy.OnTicksCounted(1);
            lOPolicy.OnTicksRun(1);
            Check.Str("session player UW1: a change reaches the record at once, the frame hooks keep it so",
                lbAtOnce + " " + (UWPlayerRecordVitals.Difference(lOPlayer.Record.FileUw1, lOVitals) == null), "True True");

            lOPolicy.OnCombatShake(2);
            Check.Bool("session player UW1: a combat shake starts the core's rounds without a picture", lOPlayer.Shake.IsShaking, true);

            lOPlayer.Clear();
            Check.Bool("session player UW1: cleared, the policy and the vitals are gone",
                lOPlayer.Policy == null && lOPlayer.Vitals == null && lOPlayer.Host == null, true);
        }

        /// <summary>The policy reads the data only for the first game's start values (Initialise); the second game's vitals
        /// begin from its record, so the first game's data serves.</summary>
        private static void fCheckSessionPlayerUw2(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw2, 1);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;

            UWGameSession.MakeCurrent(lOSession);
            lOPlayer.Record.Replace(UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerData.SkillCount], MaxVitality = 35, MaxMana = 3
            }));

            Check.Bool("session player UW2: a start is due before the vitals begin", lOPlayer.IsSecondGameStartDue, true);
            Check.Bool("session player UW2: the record's begin makes the vitals and the second game's policy",
                lOPlayer.BeginSecondGame(pOData) && lOPlayer.Policy is UWPlayerPolicyUw2 && ReferenceEquals(UWPlayerPolicyUw2.Current, lOPlayer.Policy)
                && !lOPlayer.IsSecondGameStartDue, true);
            Check.Int("session player UW2: the vitals start from the record", lOPlayer.Vitals.CurrentHP,
                UWPlayerRecordUw2.Vitality(lOPlayer.Record.FileUw2));

            UWPlayerVitals lOVitals = lOPlayer.Vitals;
            UWPlayerPolicy lOPolicy = lOPlayer.Policy;

            int liHp = System.Math.Max(1, lOVitals.CurrentHP - 3);

            lOVitals.ApplyConversationValues(lOVitals.Hunger, liHp, lOVitals.CurrentMana, lOVitals.Poison);

            bool lbAtOnce = UWPlayerRecordUw2.Vitality(lOPlayer.Record.FileUw2) == liHp;

            for (int liFrame = 0; liFrame < 4; liFrame++)
            {
                lOPolicy.OnFrameStart();
                lOPolicy.OnClockAdvanced(16);
                lOPolicy.OnTicksCounted(1);
                lOPolicy.OnTicksRun(1);
            }

            Check.Str("session player UW2: a change reaches the record at once, four frames with no picture keep it so",
                lbAtOnce + " " + (UWPlayerRecordVitals.Difference(lOPlayer.Record.FileUw2, lOVitals) == null), "True True");

            // Another record (a load): the next begin is due, with a new host.
            UWPlayerHost lOHost = lOPlayer.Host;

            lOPlayer.Record.Replace(UWPlayerFile.Read(lOPlayer.Record.FileUw2.ToBytes(), UWGame.Uw2));
            Check.Bool("session player UW2: a replaced record makes the begin due again", lOPlayer.IsSecondGameStartDue, true);
            Check.Bool("session player UW2: the begin after it brings a new host",
                lOPlayer.BeginSecondGame(pOData) && !ReferenceEquals(lOPlayer.Host, lOHost), true);

            lOPlayer.Clear();
            Check.Bool("session player UW2: cleared, a begin is due", lOPlayer.IsSecondGameStartDue && lOPlayer.Policy == null, true);
        }

        /// <summary>The original's look (chg_plyp): steps of 0x400 up to four either way; the second game's swing with mvcheck
        /// (one more step up must stay within the four, the swing may carry past them, the next key brings it back).</summary>
        private static void fCheckViewPitch()
        {
            UWViewPitch lOPitch = new UWViewPitch();

            lOPitch.StepTo(-1);
            int liDown = lOPitch.Units;

            lOPitch.StepTo(9);
            int liTop = lOPitch.Units;

            bool lbRefused = !lOPitch.Swing(3);

            lOPitch.StepTo(3);
            lOPitch.Swing(3);
            int liPast = lOPitch.Steps;

            lOPitch.StepTo(lOPitch.Steps - 1);
            int liBack = lOPitch.Steps;

            lOPitch.StepTo(-4);
            lOPitch.Swing(-3);
            int liLow = lOPitch.Steps;

            lOPitch.Reset();

            Check.Str("view pitch: a step down, the top, a swing refused at the top, a swing past the four, a key back, a swing down past",
                liDown + " " + liTop + " " + lbRefused + " " + liPast + " " + liBack + " " + liLow + " " + lOPitch.Units,
                "-1024 4096 True 6 4 -7 0");
        }

        /// <summary>The motion by the build (G-f2): a placement and a heading handed before the motion wait in the session and
        /// are taken when the build makes it; the same world keeps the motion, another makes a new one.</summary>
        private static void fCheckMotionByBuild(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;

            UWGameSession.MakeCurrent(lOSession);

            FakeMotionWorld lOWorld = new FakeMotionWorld();

            lOPlayer.SetHeading(0x4000);
            lOPlayer.PlaceAt(0x2080, 0x1480, 0x40);
            Check.Bool("motion by the build: no motion before the build", lOPlayer.Motion == null, true);

            bool lbNew = lOPlayer.MakeMotion(lOWorld, pOData.CommonObjectProperties);
            UWPlayerMotion lOMotion = lOPlayer.Motion;

            Check.Str("motion by the build: the build's motion takes the waiting spot and heading",
                lbNew + " " + lOMotion.Params.X.ToString("X") + " " + lOMotion.Params.Y.ToString("X") + " " + lOMotion.CameraYaw.ToString("X"),
                "True 2080 1480 4000");

            Check.Bool("motion by the build: a build on the same world keeps the motion",
                !lOPlayer.MakeMotion(lOWorld, pOData.CommonObjectProperties) && ReferenceEquals(lOPlayer.Motion, lOMotion), true);

            lOPlayer.PlaceAt(0x0880, 0x0980, 0x40);
            Check.Str("motion by the build: a later placement goes onto the motion with its heading",
                lOMotion.Params.X.ToString("X") + " " + lOMotion.Params.Y.ToString("X") + " " + lOMotion.CameraYaw.ToString("X"), "880 980 4000");

            Check.Bool("motion by the build: another world makes a new motion",
                lOPlayer.MakeMotion(new FakeMotionWorld(), pOData.CommonObjectProperties) && !ReferenceEquals(lOPlayer.Motion, lOMotion), true);

            lOPlayer.Clear();
            Check.Bool("motion by the build: cleared, no motion and no waiting spot",
                lOPlayer.Motion == null && lOPlayer.MakeMotion(lOWorld, pOData.CommonObjectProperties) && lOPlayer.Motion.CameraYaw == 0, true);
            lOPlayer.Clear();
        }
    }
}
