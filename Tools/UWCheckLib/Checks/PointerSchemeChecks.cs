using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE POINTER SCHEME'S VALUES (seg034_2F89_4E): UWPlayerMotion.PointerCommand
    /// over the 172 by 113 area - the bottom fifth's three commands, the turn at the side edges,
    /// the walk at the top, the still middle - and which buttons drive or jump.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void ExpectPointer(string name, int x, int y, UWPlayerMotion.Command command, int walk, int turn)
        {
            UWPlayerMotion.Command actualCommand;
            int actualWalk;
            int actualTurn;

            UWPlayerMotion.PointerCommand(x, y, UWPlayerMotion.PointerAreaWidth, UWPlayerMotion.PointerAreaHeight,
                out actualCommand, out actualWalk, out actualTurn);

            ExpectInt(name + ": command", (int)actualCommand, (int)command);
            ExpectInt(name + ": walk", actualWalk, walk);
            ExpectInt(name + ": turn", actualTurn, turn);
        }

        private void CheckPointerScheme(DataImport data)
        {
            Check.Group("Pointer scheme (seg034_2F89_4E)");

            UWPlayerMotion.Command slide = UWPlayerMotion.Command.SlideLeft;
            UWPlayerMotion.Command back = UWPlayerMotion.Command.Back;
            UWPlayerMotion.Command right = UWPlayerMotion.Command.SlideRight;
            UWPlayerMotion.Command walk = UWPlayerMotion.Command.Walk;

            ExpectPointer("pointer: bottom fifth, left third slides left", 10, 5, slide, 0, 0);
            ExpectPointer("pointer: ... the middle goes back", 86, 21, back, 0, 0);
            ExpectPointer("pointer: ... the right third slides right", 171, 0, right, 0, 0);
            ExpectPointer("pointer: the middle of the turn band stands still", 86, 30, walk, 0, 0);
            ExpectPointer("pointer: the left edge of the turn band: -(57 * 384) / 172", 0, 22, walk, 0, -127);
            ExpectPointer("pointer: ... the right edge: (171 - 114) * 384 / 172", 171, 45, walk, 0, 127);
            ExpectPointer("pointer: ... the first pixel past the right third", 115, 40, walk, 0, 2);
            ExpectPointer("pointer: the top middle runs: (112 - 45) * 192 / 113", 86, 112, walk, 113, 0);
            ExpectPointer("pointer: ... the first pixel above two fifths", 86, 46, walk, 1, 0);
            ExpectPointer("pointer: top left walks and turns", 0, 112, walk, 113, -127);
            ExpectPointer("pointer: mid right", 140, 80, walk, 59, 58);

            ExpectBool("pointer: the left button alone drives", UWPlayerMotion.PointerDrives(1, false), true);
            ExpectBool("pointer: both buttons do not, outside the fight mode", UWPlayerMotion.PointerDrives(3, false), false);
            ExpectBool("pointer: ... but do in it", UWPlayerMotion.PointerDrives(3, true), true);
            ExpectBool("pointer: the right one alone never drives", UWPlayerMotion.PointerDrives(2, true), false);

            if (data == null || data.GameData.CommonObjectProperties == null)
                return;

            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWPlayerMotion player = MakePlayer(world, data, 8, 8);

            ExpectInt("pointer: both buttons on the ground jump", (int)player.PointerJumpCommand, (int)UWPlayerMotion.Command.Jump);
            player.MotionCommand = player.PointerJumpCommand;
            player.Frame(16);
            ExpectInt("pointer: ... in the air they walk", (int)player.PointerJumpCommand, (int)UWPlayerMotion.Command.Walk);
        }
    }
}
