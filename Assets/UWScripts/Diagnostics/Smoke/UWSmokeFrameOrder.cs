using System;
using System.Linq;
using UnityEngine;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE ORDER THE RULE LOOPS RAN IN, against the one order that is written down here for each game.
    /// </summary>
    internal sealed class UWSmokeFrameOrder : UWSmokeStep
    {
        public UWSmokeFrameOrder(UWSmokeRun run) : base(run)
        {
        }

        private readonly UWFrameOrder _order = new UWFrameOrder();

        /// <summary>From here on every rule loop that runs is recorded.</summary>
        internal void Begin()
        {
            _order.Begin();
            Scene.Program.StageMarked = _order.Mark;
        }

        /// <summary>
        /// THE ORDER THE RULE LOOPS RAN IN OVER THE RUN (UWFrameOrder), against the recorded order: what the game tick must
        /// reproduce. The loops without an execution order of their own stand where the engine put them in the player - if a
        /// build ever orders them otherwise, this step says so. The session clock's feed stands first: the frame's time is
        /// there before any rule. The second game's list names UWGameScreenUw2.LateUpdate, the weapon's swing step, recorded
        /// after UWMotionHost.LateUpdate. The doors' stage (named UWLevelPicture.Doors) stands first after the clock's feed, as
        /// the original's update_animobj runs before the player's move. The attack is after the physics - the first game's
        /// weapon (UWCharacter.Weapon, out of UWCharacter.Update) and UWWorldViewUw2.Waiting after UWPlayerTerrain.Update.
        /// The death test after the attack and the Void after the player's step are the core's stages without a loop of their own,
        /// so they are not in the lists. The player's step is last - UWCharacter.Update, UWVitalsUw2.Update. The input is last -
        /// UWWorldInputLoop.Update (the keys and clicks into the world; its light stays as
        /// UWWorldViewUw2.Update after the movement) and UWGameScreenUw2.Update after the player's step.
        /// The pending teleport and the victory check, before the doors, are the core's stages without a loop as well.
        /// UWCharacter.WeaponSteps is after the Void, before the input - update_screen's adjust_weapon.
        /// </summary>
        private const string FrameOrderUw1 = "UWSessionClockFeed.Update, UWLevelPicture.Doors, UWPlayerMovement.Update, "
            + "UWCritterDriver.Update, UWProjectileFlight.Update, UWPlayerTerrain.Update, UWCharacter.Weapon, UWCharacter.Update, "
            + "UWCharacter.WeaponSteps, UWWorldInputLoop.Update, UWRoamingSight.Update, "
            + "UWPlayerMovement.LateUpdate, UWMotionHost.LateUpdate, UWPlayerTerrain.LateUpdate, UWScreenShake.LateUpdate";

        // UWRoamingSight.Update is in both orders: the step 'roaming sight' puts the view's component on the player, where it
        // stays as after a first Roaming Sight in play.

        /// <summary>The second game's order. The step 'dream' visits the Void (level 69), whose things 0x129 carry the rock
        /// gather (UWTouchGather, stage RockGather after the flights) - seen in those frames only. The view's black is stepped
        /// by the core's stage Black, for both games and without a loop of its own.</summary>
        private const string FrameOrderUw2 = "UWSessionClockFeed.Update, UWLevelPicture.Doors, UWPlayerMovement.Update, UWWorldViewUw2.Update, "
            + "UWCritterDriver.Update, "
            + "UWProjectileFlight.Update, UWTouchGather.Update, UWPlayerTerrain.Update, UWWorldViewUw2.Waiting, UWVitalsUw2.Update, "
            + "UWWorldInputLoop.Update, UWGameScreenUw2.Update, UWRoamingSight.Update, UWPlayerMovement.LateUpdate, "
            + "UWMotionHost.LateUpdate, UWGameScreenUw2.LateUpdate, UWPlayerTerrain.LateUpdate, UWScreenShake.LateUpdate";

        internal void FrameOrder()
        {
            Scene.Program.StageMarked = null;

            string order = _order.End(out bool oneOrder, out int frames);

            Debug.Log("[Smoke] frame order over " + frames + " frames: " + order);

            if (!oneOrder)
            {
                Fail("frame order", "not one order over " + frames + " frames: " + order);

                return;
            }

            string names = System.Text.RegularExpressions.Regex.Replace(order, @" \(\d+\)", "");
            string pinned = IsUw2 ? FrameOrderUw2 : FrameOrderUw1;

            // Single parts alone do not bring every loop up (no flight, no Roaming Sight): then those that ran must stand in order.
            if (!Plan.IsWhole)
            {
                string[] ran = names.Split(new[] { ", " }, StringSplitOptions.None);

                pinned = string.Join(", ", pinned.Split(new[] { ", " }, StringSplitOptions.None).Where(ran.Contains));
            }

            if (names == pinned)
                Ok("frame order", "one order over " + frames + " frames, as pinned (frames a loop ran in): " + order);
            else
                Fail("frame order", "one order over " + frames + " frames, but not the pinned one: " + order + " - pinned: " + pinned);
        }
    }
}
