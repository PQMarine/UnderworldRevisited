using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE MOVING DOORS A LEVEL COMES WITH (a player's report from the second game's Academy): the shipped
        /// data of both games hold one moving door 0x1CF with an animation entry - the second game's level 41 (the Academy's
        /// first), object 1020 at 18/31, closing with 0 frames left. UWLevel.FinishMovingDoors ends it as the original's
        /// first animation step does (EFFECT.C toast_animobj): a closed portcullis 0x146 at its zpos 32, owner and state
        /// flags 0, the entry gone. Then the rule on made-up doors: a door closing (0x18 lower) and a portcullis opening
        /// with two frames left (6 higher a frame, the open portcullis's flags).
        /// </summary>
        private static void CheckMovingDoors(CheckContext context)
        {
            Check.Group("Moving doors in the level data end as the original's first animation step ends them");

            List<string> found = new List<string>();

            if (context.Data != null)
                FindMovingDoors(UWSaveCodec.Load(new UWGameData(context.Data.GameData.DataPath, null, UWGameProfiles.Uw1), null).World, "uw1", found);

            UWSessionWorld uw2 = context.Uw2DataPath != null
                ? UWSaveCodec.Load(new UWGameData(context.Uw2DataPath, null, UWGameProfiles.Uw2), null).World
                : null;

            if (uw2 != null)
                FindMovingDoors(uw2, "uw2", found);

            if (uw2 != null)
            {
                Check.Str("moving doors: the shipped levels' moving doors with an animation entry (game level index tile frames-left)",
                    string.Join("; ", found), "uw2 41 1020 18/31 0");

                UWLevel level = uw2.Levels[40];
                UWObject gate = level.Masterlist[1020];
                string before = DoorText(gate);
                int ended = level.FinishMovingDoors();

                Check.Str("moving doors: the Academy's gate at 18/31 before and after the level's entry (id z owner flags), ended, entry left",
                    before + " -> " + DoorText(gate) + ", " + ended + ", " + (level.Animations.Find(gate) != null),
                    "0x1CF 32 14 8 -> 0x146 32 0 0, 1, False");
                Check.Int("moving doors: a second entry of the level ends nothing", level.FinishMovingDoors(), 0);

                Check.Str("moving doors: the gate has a picture after the entry, as the other two (the spawner leaves out one without)",
                    (gate.Texture != null) + " " + (level.Masterlist[1022].Texture != null) + " " + (level.Masterlist[1021].Texture != null), "True True True");
            }
            else
                Check.Pass("moving doors: the second game's level 41", "no second game here: skipped");

            UWObject door = new UWObject((ushort)UWDoorRecord.MovingDoorId) { Owner = 0x0A, Flags = 8, ZPos = 56 };
            UWObject portcullis = new UWObject((ushort)UWDoorRecord.MovingDoorId) { Owner = 0x06, Flags = 2, ZPos = 44 };

            new UWDoorRecord(door).FinishMoving(0);
            new UWDoorRecord(portcullis).FinishMoving(2);

            Check.Str("moving doors: a door closing, a portcullis opening with two frames left (id z owner flags)",
                DoorText(door) + " | " + DoorText(portcullis), "0x142 32 0 0 | 0x14E 56 0 12");
        }

        private static void FindMovingDoors(UWSessionWorld world, string game, List<string> found)
        {
            for (int levelIndex = 0; levelIndex < world.Levels.Count; levelIndex++)
            {
                UWLevel level = world.Levels[levelIndex];

                if (level == null)
                    continue;

                foreach (UWAnimationOverlay.Entry entry in level.Animations.Entries)
                {
                    if (entry.Object != null && entry.Object.ID == UWDoorRecord.MovingDoorId)
                        found.Add(game + " " + (levelIndex + 1) + " " + entry.ObjectIndex + " " + entry.TileX + "/" + entry.TileY + " " + entry.Length);
                }
            }
        }

        private static string DoorText(UWObject door)
        {
            return "0x" + door.ID.ToString("X3") + " " + door.ZPos + " " + door.Owner + " " + door.Flags;
        }
    }
}
