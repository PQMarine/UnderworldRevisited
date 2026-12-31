using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WALKING THROUGH PEACEFUL PEOPLE (UWCreaturePass, the aid for the second game's castle): who counts
    /// as peaceful (the conversation's own test), where the aid works (only the second game's level of the rule set),
    /// the overlap that keeps a pair passing, and the player's movement in Smooth (the core) and Modern (the motor): a
    /// creature in the way blocks without the pass test, and with it the player walks through and pushes nobody.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCreaturePass(DataImport data)
        {
            Check.Group("Walking through peaceful people (UW2 castle aid)");

            // Who is peaceful: UWClickRules.IsAgainstThePlayer, the test the conversation asks too.
            Check.Bool("pass: mellow and wandering is peaceful", UWCreaturePass.IsPeaceful(8, 0, 2, false), true);
            Check.Bool("pass: upset but not after the player is peaceful", UWCreaturePass.IsPeaceful(8, 0, 1, false), true);
            Check.Bool("pass: attacking the player is not", UWCreaturePass.IsPeaceful(5, 1, 1, false), false);
            Check.Bool("pass: withdrawing from the player is not", UWCreaturePass.IsPeaceful(6, 1, 2, false), false);
            Check.Bool("pass: attacking someone else is", UWCreaturePass.IsPeaceful(5, 7, 2, false), true);
            Check.Bool("pass: hostile is not", UWCreaturePass.IsPeaceful(8, 0, UWNpc.AttitudeHostile, false), false);
            Check.Bool("pass: an ally is", UWCreaturePass.IsPeaceful(5, 1, UWNpc.AttitudeHostile, true), true);
            Check.Bool("pass: the conversation's test agrees (a hostile one answers no)",
                UWClickRules.CreatureAnswers(136, 8, 0, UWNpc.AttitudeHostile, false, Session.Game.Conversation), false);

            // The overlap that keeps a pair passing: the player radius 2, a creature radius 2 (one eighth smaller).
            Check.Bool("pass: overlap at the same spot", UWCreaturePass.Overlap(100, 100, 2, 100, 100, 2), true);
            Check.Bool("pass: overlap three eighths apart", UWCreaturePass.Overlap(100, 100, 2, 103, 100, 2), true);
            Check.Bool("pass: apart at four eighths", UWCreaturePass.Overlap(100, 100, 2, 104, 100, 2), false);

            foreach (bool modern in new[] { false, true })
            {
                string mode = modern ? "Modern" : "Smooth";
                int pushes;
                bool asked;

                double blocked = PassRun(data, modern, false, out pushes, out asked);

                Check.Bool("pass: " + mode + " - a creature in the way blocks without the test (x " + blocked.ToString("F2") + ")",
                    blocked < 10.6, true);

                double passed = PassRun(data, modern, true, out pushes, out asked);

                Check.Bool("pass: " + mode + " - with the test the player walks through (x " + passed.ToString("F2") + ")",
                    passed > 11.5, true);
                Check.Int("pass: " + mode + " - ... and pushes nobody", pushes, 0);
                Check.Bool("pass: " + mode + " - ... the test is asked as the player, mover 1", asked, true);
            }
        }

        /// <summary>The player walks east from tile 6/15 toward a creature in the middle of tile 10/15 for 300 frames; the
        /// x reached in tiles, with or without a pass test that lets that creature through.</summary>
        private double PassRun(DataImport data, bool modern, bool pass, out int pushes, out bool askedAsPlayer)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);

            world.AddBody(10, 15, new UWMotionBody { Index = 52, ItemId = MotorRat, XPos = 4, YPos = 4, ZPos = 16, IsMobile = true, IsCreature = true });

            UWPlayerMotion player = new UWPlayerMotion(world, data.GameData.CommonObjectProperties);
            bool asked = false;

            player.PlaceInTile(6, 15);
            player.Precise = true;
            player.FineTicks = true;
            player.Modern = modern;
            player.RampFrameTicks = 0;
            player.CameraYaw = 0x4000;
            player.MotionYaw = 0x4000;

            if (pass)
            {
                player.PassesThrough = (mover, body) =>
                {
                    if (mover == 1)
                        asked = true;

                    return mover == 1 && body.Index == 52;
                };
            }

            for (int frame = 0; frame < 300; frame++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame((frame & 1) == 0 ? ModernFrameA : ModernFrameB);
            }

            pushes = world.Pushes;
            askedAsPlayer = asked;

            return player.FineX / 256.0;
        }
    }
}
