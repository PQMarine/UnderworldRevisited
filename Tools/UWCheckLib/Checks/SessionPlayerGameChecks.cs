using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER IS THE CORE'S: the session's player of each game made
    /// from a new character's record (the game's own new-character bytes, as a save holds them) without Unity - the vitals and
    /// the host with the game's core policy, the inventory model, the light, the view's pitch with the original's steps and the second
    /// game's swing, and the motion the level build makes, with a placement that waited for it. The frame hooks run with
    /// no presenter (no picture), and the vitals reach the record after ticks that ran, in both games.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionPlayerGames(CheckContext context)
        {
            Check.Group("Session player per game (G-f2: vitals, host, policy, inventory, light, pitch, motion without Unity)");

            UWGameSession before = Session;

            try
            {
                CheckSessionPlayerUw1(context.Data);

                if (context.Uw2DataPath != null)
                    CheckSessionPlayerUw2(context.Data);

                CheckViewPitch();
                CheckMotionByBuild(context.Data);
            }
            finally
            {
                Session = before;
            }
        }

        private void CheckSessionPlayerUw1(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData);
            UWSessionPlayer player = session.PlayerState;

            Session = session;
            player.Record.Replace(UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", Strength = 20, Dexterity = 18, Intelligence = 16, MaxVitality = 35, MaxMana = 4,
                Skills = new int[UWPlayerFile.SkillCount]
            }));

            UWPlayerVitals vitals = player.BeginFirstGame(data);

            vitals.Initialise(UWPlayerVitals.StartValues.Default, player.Record.FileUw1);

            Check.Bool("session player UW1: the game's begin makes the vitals, the host and the first game's policy",
                ReferenceEquals(player.Vitals, vitals) && player.Host != null && player.Policy is UWPlayerPolicyUw1
                && ReferenceEquals(player.Status, player.Host.Status), true);
            Check.Int("session player UW1: the vitals start from the record's character", vitals.CurrentHP,
                player.Record.FileUw1 != null ? player.Record.FileUw1.Vitality : -1);

            UWInventoryModel inventory = player.MakeInventory(() => data, () => null);

            Check.Bool("session player UW1: the session makes the inventory model and holds it, its light the player's",
                ReferenceEquals(player.Inventory, inventory) && player.Light.CarriedLightObjectId == 0
                && ReferenceEquals(player.Light.ObjectProperties, data.GameData.ObjectProperties), true);

            // The vitals run on the session's record, and the frame hooks run without a picture.
            UWPlayerPolicy policy = player.Policy;
            int hp = System.Math.Max(1, vitals.CurrentHP - 3);

            vitals.ApplyConversationValues(vitals.Needs.Hunger, hp, vitals.CurrentMana, vitals.Poison);

            bool atOnce = player.Record.FileUw1.Vitality == hp && vitals.CurrentHP == hp;

            policy.OnFrameStart();
            policy.OnClockAdvanced(16);
            policy.OnTicksCounted(1);
            policy.OnTicksRun(1);
            Check.Str("session player UW1: a change is the record's, through the frame hooks too",
                atOnce + " " + ReferenceEquals(vitals.Record, player.Record.FileUw1), "True True");

            policy.OnCombatShake(2);
            Check.Bool("session player UW1: a combat shake starts the core's rounds without a picture", player.Shake.IsShaking, true);

            player.Clear();
            Check.Bool("session player UW1: cleared, the policy and the vitals are gone",
                player.Policy == null && player.Vitals == null && player.Host == null, true);
        }

        /// <summary>The policy reads the data only for the first game's start values (Initialise); the second game's vitals
        /// begin from its record, so the first game's data serves.</summary>
        private void CheckSessionPlayerUw2(DataImport data)
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw2, 1);
            UWSessionPlayer player = session.PlayerState;

            Session = session;
            player.Record.Replace(UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerFile.SkillCount], MaxVitality = 35, MaxMana = 3
            }));

            Check.Bool("session player UW2: a start is due before the vitals begin", player.IsSecondGameStartDue, true);
            Check.Bool("session player UW2: the record's begin makes the vitals and the second game's policy",
                player.BeginSecondGame(data) && player.Policy is UWPlayerPolicyUw2 && ReferenceEquals(Session.PlayerState.PolicyUw2, player.Policy)
                && !player.IsSecondGameStartDue, true);
            Check.Int("session player UW2: the vitals start from the record", player.Vitals.CurrentHP,
                player.Record.FileUw2.Vitality);

            UWPlayerVitals vitals = player.Vitals;
            UWPlayerPolicy policy = player.Policy;

            int hp = System.Math.Max(1, vitals.CurrentHP - 3);

            vitals.ApplyConversationValues(vitals.Needs.Hunger, hp, vitals.CurrentMana, vitals.Poison);

            bool atOnce = player.Record.FileUw2.Vitality == hp;

            for (int frame = 0; frame < 4; frame++)
            {
                policy.OnFrameStart();
                policy.OnClockAdvanced(16);
                policy.OnTicksCounted(1);
                policy.OnTicksRun(1);
            }

            Check.Str("session player UW2: a change is the record's, through four frames with no picture too",
                atOnce + " " + ReferenceEquals(vitals.Record, player.Record.FileUw2), "True True");

            // Another record (a load): the next begin is due, with a new host.
            UWPlayerHost host = player.Host;

            player.Record.Replace(UWPlayerFile.Read(player.Record.FileUw2.ToBytes(), UWGame.Uw2));
            Check.Bool("session player UW2: a replaced record makes the begin due again", player.IsSecondGameStartDue, true);
            Check.Bool("session player UW2: the begin after it brings a new host",
                player.BeginSecondGame(data) && !ReferenceEquals(player.Host, host), true);

            player.Clear();
            Check.Bool("session player UW2: cleared, a begin is due", player.IsSecondGameStartDue && player.Policy == null, true);
        }

        /// <summary>The original's look (chg_plyp): steps of 0x400 up to four either way; the second game's swing with mvcheck
        /// (one more step up must stay within the four, the swing may carry past them, the next key brings it back).</summary>
        private static void CheckViewPitch()
        {
            UWViewPitch pitch = new UWViewPitch();

            pitch.StepTo(-1);
            int down = pitch.Units;

            pitch.StepTo(9);
            int top = pitch.Units;

            bool refused = !pitch.Swing(3);

            pitch.StepTo(3);
            pitch.Swing(3);
            int past = pitch.Steps;

            pitch.StepTo(pitch.Steps - 1);
            int back = pitch.Steps;

            pitch.StepTo(-4);
            pitch.Swing(-3);
            int low = pitch.Steps;

            pitch.Reset();

            Check.Str("view pitch: a step down, the top, a swing refused at the top, a swing past the four, a key back, a swing down past",
                down + " " + top + " " + refused + " " + past + " " + back + " " + low + " " + pitch.Units,
                "-1024 4096 True 6 4 -7 0");
        }

        /// <summary>The motion by the build: a placement and a heading handed before the motion wait in the session and
        /// are taken when the build makes it; the same world keeps the motion, another makes a new one.</summary>
        private void CheckMotionByBuild(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData);
            UWSessionPlayer player = session.PlayerState;

            Session = session;

            FakeMotionWorld world = new FakeMotionWorld(_context);

            player.SetHeading(0x4000);
            player.PlaceAt(0x2080, 0x1480, 0x40);
            Check.Bool("motion by the build: no motion before the build", player.Motion == null, true);

            bool madeMotion = player.MakeMotion(world, data.GameData.CommonObjectProperties);
            UWPlayerMotion motion = player.Motion;

            Check.Str("motion by the build: the build's motion takes the waiting spot and heading",
                madeMotion + " " + motion.Params.X.ToString("X") + " " + motion.Params.Y.ToString("X") + " " + motion.CameraYaw.ToString("X"),
                "True 2080 1480 4000");

            Check.Bool("motion by the build: a build on the same world keeps the motion",
                !player.MakeMotion(world, data.GameData.CommonObjectProperties) && ReferenceEquals(player.Motion, motion), true);

            player.PlaceAt(0x0880, 0x0980, 0x40);
            Check.Str("motion by the build: a later placement goes onto the motion with its heading",
                motion.Params.X.ToString("X") + " " + motion.Params.Y.ToString("X") + " " + motion.CameraYaw.ToString("X"), "880 980 4000");

            Check.Bool("motion by the build: another world makes a new motion",
                player.MakeMotion(new FakeMotionWorld(_context), data.GameData.CommonObjectProperties) && !ReferenceEquals(player.Motion, motion), true);

            player.Clear();
            Check.Bool("motion by the build: cleared, no motion and no waiting spot",
                player.Motion == null && player.MakeMotion(world, data.GameData.CommonObjectProperties) && player.Motion.CameraYaw == 0, true);
            player.Clear();
        }
    }
}
