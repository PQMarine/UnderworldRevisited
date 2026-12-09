using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE MOVING DOORS A LEVEL COMES WITH (2026-12-08, a player's report from the second game's Academy): the shipped
        /// data of both games hold one moving door 0x1CF with an animation entry - the second game's level 41 (the Academy's
        /// first), object 1020 at 18/31, closing with 0 frames left. UWDoorRules.FinishMovingDoors ends it as the original's
        /// first animation step does (EFFECT.C toast_animobj): a closed portcullis 0x146 at its zpos 32, owner and state
        /// flags 0, the entry gone. Then the rule on made-up doors: a door closing (0x18 lower) and a portcullis opening
        /// with two frames left (6 higher a frame, the open portcullis's flags).
        /// </summary>
        private static void fCheckMovingDoors(CheckContext pOContext)
        {
            Check.Group("Moving doors in the level data end as the original's first animation step ends them");

            List<string> lsFound = new List<string>();

            if (pOContext.Data != null)
                fFindMovingDoors(UWSaveCodec.Load(new UWGameData(pOContext.Data.GameData.DataPath, null, UWGameProfiles.Uw1), null).World, "uw1", lsFound);

            UWSessionWorld lOUw2 = pOContext.Uw2DataPath != null
                ? UWSaveCodec.Load(new UWGameData(pOContext.Uw2DataPath, null, UWGameProfiles.Uw2), null).World
                : null;

            if (lOUw2 != null)
                fFindMovingDoors(lOUw2, "uw2", lsFound);

            if (lOUw2 != null)
            {
                Check.Str("moving doors: the shipped levels' moving doors with an animation entry (game level index tile frames-left)",
                    string.Join("; ", lsFound), "uw2 41 1020 18/31 0");

                UWLevel lOLevel = lOUw2.Levels[40];
                UWObject lOGate = lOLevel.Masterlist[1020];
                string lsBefore = fDoorText(lOGate);
                int liEnded = UWDoorRules.FinishMovingDoors(lOLevel);

                Check.Str("moving doors: the Academy's gate at 18/31 before and after the level's entry (id z owner flags), ended, entry left",
                    lsBefore + " -> " + fDoorText(lOGate) + ", " + liEnded + ", " + (lOLevel.Animations.Find(lOGate) != null),
                    "0x1CF 32 14 8 -> 0x146 32 0 0, 1, False");
                Check.Int("moving doors: a second entry of the level ends nothing", UWDoorRules.FinishMovingDoors(lOLevel), 0);

                Check.Str("moving doors: the gate has a picture after the entry, as the other two (the spawner leaves out one without)",
                    (lOGate.Texture != null) + " " + (lOLevel.Masterlist[1022].Texture != null) + " " + (lOLevel.Masterlist[1021].Texture != null), "True True True");
            }
            else
                Check.Pass("moving doors: the second game's level 41", "no second game here: skipped");

            UWObject lODoor = new UWObject((ushort)UWDoorRules.MovingDoorId) { Owner = 0x0A, Flags = 8, ZPos = 56 };
            UWObject lOPortcullis = new UWObject((ushort)UWDoorRules.MovingDoorId) { Owner = 0x06, Flags = 2, ZPos = 44 };

            UWDoorRules.FinishMovingDoor(lODoor, 0);
            UWDoorRules.FinishMovingDoor(lOPortcullis, 2);

            Check.Str("moving doors: a door closing, a portcullis opening with two frames left (id z owner flags)",
                fDoorText(lODoor) + " | " + fDoorText(lOPortcullis), "0x142 32 0 0 | 0x14E 56 0 12");
        }

        private static void fFindMovingDoors(UWSessionWorld pOWorld, string psGame, List<string> plsFound)
        {
            for (int liLevel = 0; liLevel < pOWorld.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOWorld.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                foreach (UWAnimationOverlay.Entry lOEntry in lOLevel.Animations.Entries)
                {
                    if (lOEntry.Object != null && lOEntry.Object.ID == UWDoorRules.MovingDoorId)
                        plsFound.Add(psGame + " " + (liLevel + 1) + " " + lOEntry.ObjectIndex + " " + lOEntry.TileX + "/" + lOEntry.TileY + " " + lOEntry.Length);
                }
            }
        }

        private static string fDoorText(UWObject pODoor)
        {
            return "0x" + pODoor.ID.ToString("X3") + " " + pODoor.ZPos + " " + pODoor.Owner + " " + pODoor.Flags;
        }
    }
}
