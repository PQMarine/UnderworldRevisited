using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE FALL INTO THE PIT ON UW2 LEVEL 3: from 51/27 west into the pit 50/27 onto its teleport trigger 0x1A0; the
        /// original teleports without fall damage. The run in Original and in Modern: in which frame the move trigger is met
        /// and in which the fall damage comes, walking in at half the run.
        /// </summary>
        private void CheckUw2PitTeleport(CheckContext context)
        {
            Check.Group("The fall into the pit on level 3 (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("pit teleport", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWGameSession before = Session;

            Session = import.Session;

            try
            {
                foreach (bool modern in new[] { false, true })
                {
                    LevelMotionWorld level = new LevelMotionWorld(_context, import.Session.World.Levels[2], import.GameData.Terrain, 1);
                    UWPlayerMotion motion = new UWPlayerMotion(level, import.GameData.CommonObjectProperties);

                    motion.PlaceInTile(51, 27);
                    motion.PlaceAt((51 << 8) + 96, (27 << 8) + 72, motion.Params.Z, 0xC000);
                    motion.Precise = modern;
                    motion.FineTicks = modern;
                    motion.Modern = modern;
                    motion.RampFrameTicks = modern ? 0 : 8;
                    motion.CameraYaw = 0xC000;

                    List<string> trace = new List<string>();
                    int triggerFrame = -1;
                    int damageFrame = -1;

                    for (int at = 0; at < 3000 && (triggerFrame < 0 || damageFrame < 0 || at < triggerFrame + 40); at++)
                    {
                        motion.MotionCommand = UWPlayerMotion.Command.Walk;
                        motion.Walk = triggerFrame < 0 ? UWPlayerMotion.WalkRun / 2 : 0;

                        bool result = modern ? motion.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB) : motion.Frame(8);

                        if (triggerFrame < 0 && level.Triggers.Count > 0)
                        {
                            triggerFrame = at;
                            trace.Add("trigger@" + at + " z" + motion.Params.Z);
                        }

                        if (result && motion.Last.FallDamage > 0)
                        {
                            if (damageFrame < 0)
                                damageFrame = at;

                            trace.Add("damage " + motion.Last.FallDamage + "@" + at + " z" + motion.Params.Z);
                        }
                    }

                    // No fall damage before the trigger (the host's frame drops a landing's damage in the trigger's step and
                    // holds the player still through the teleport's fade). Original meets it at its top in the air, as the
                    // original's set_targz aims; Modern on touching down (UWCharacterMotor's landing look).
                    bool ok = triggerFrame >= 0 && (damageFrame < 0 || damageFrame >= triggerFrame) && motion.TileX == 50;

                    Check.Bool("pit teleport: " + (modern ? "Modern" : "Original") + " meets the trigger before any fall damage ("
                        + string.Join(", ", trace) + ")", ok, true);
                }
            }
            finally
            {
                Session = before;
            }
        }
    }
}
