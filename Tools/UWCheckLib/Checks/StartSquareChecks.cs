using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE NEW-GAME SQUARE FROM THE PROGRAM (for the editor's randomizer): the
    /// player's own UW.EXE holds player_setup(0x20, 2, 1) once (beside a call of the same shape to another
    /// routine, told apart by the target) and gives 32/2; a copy with the pushes
    /// changed gives the new square, one with the call twice none; a new character starts at the
    /// program's square, and a rule set that changed story.start wins.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckStartSquare(DataImport data)
        {
            Check.Group("New game: the start square from the program (UWStartSquare)");

            string root = Path.GetDirectoryName(data.GameData.DataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            byte[] program = File.ReadAllBytes(Path.Combine(root, "UW.EXE"));

            Check.Str("start: the player's UW.EXE says 32/2",
                UWStartSquare.TryRead(program, out int startX, out int startY) + " " + startX + "/" + startY, "True 32/2");

            // A moved start, as the editor writes it: the y and x pushes changed.
            byte[] moved = (byte[])program.Clone();
            int at = FindStartCall(moved);

            moved[at + 3] = 40;
            moved[at + 5] = 12;

            Check.Str("start: pushes changed to 12/40 read as 12/40",
                UWStartSquare.TryRead(moved, out startX, out startY) + " " + startX + "/" + startY, "True 12/40");

            // The call twice: no telling which, none.
            byte[] twice = new byte[program.Length + 14];

            System.Array.Copy(program, twice, program.Length);
            System.Array.Copy(program, at, twice, program.Length, 14);
            Check.Bool("start: the call twice gives none", UWStartSquare.TryRead(twice, out _, out _), false);

            // A new character: the program's square, the rule set's where it was changed.
            UWCharacterGeneration generation = new UWCharacterGeneration(data.GameData.Texts, data.GameData.MiscDataFiles, Session)
            {
                ProgramStartX = 12,
                ProgramStartY = 40
            };
            UWNewCharacter character = generation.Result();

            Check.Str("start: a new character starts at the program's square", character.StartTileX + "/" + character.StartTileY, "12/40");

            // The rule set's story.start changed (on the session's rules, put back afterwards).
            UWRulesStory.StartRules start = Session.Rules.Story.Start;
            int oldX = start.TileX;
            int oldY = start.TileY;

            try
            {
                start.TileX = 20;
                start.TileY = 21;

                UWNewCharacter ruled = generation.Result();

                Check.Str("start: a rule set that changed story.start wins", ruled.StartTileX + "/" + ruled.StartTileY, "20/21");
            }
            finally
            {
                start.TileX = oldX;
                start.TileY = oldY;
            }

            // THE HEIGHT (player_setup on the square's floor): the original's 32/2 gives the fixed 0x300 of before; a
            // slope half a step more; the heights 14 and 15 the original's 0.
            data.GameData.TryGetStartHeight(32, 2, out int z);
            Check.Str("height: the original start 32/2 stands at 0x300 (floor 12), as the fixed value of before", "0x" + z.ToString("X"), "0x300");
            Check.Str("height: steps of 0x40, a slope (6 to 9) half a step more, 14 and 15 the original's 0",
                UWStartSquare.HeightOnTile(3, 1).ToString("X") + " " + UWStartSquare.HeightOnTile(3, 7).ToString("X") + " "
                + UWStartSquare.HeightOnTile(14, 1) + " " + UWStartSquare.HeightOnTile(15, 6).ToString("X"), "C0 E0 0 20");

            // A moved start: the character on that square's floor, from the data's own level.
            generation.StartHeight = (x, y) => data.GameData.TryGetStartHeight(x, y, out int atZ) ? atZ : (int?)null;
            generation.ProgramStartX = 31;
            generation.ProgramStartY = 9;

            byte[] levels = File.ReadAllBytes(Path.Combine(data.GameData.DataPath, "LEV.ARK"));

            UWStartSquare.TryReadFirstLevelTile(levels, 31, 9, out int floor, out int type);
            Check.Str("height: a new character at 31/9 stands on that floor (height " + floor + ", type " + type + ")",
                generation.Result().StartZ.ToString(), UWStartSquare.HeightOnTile(floor, type).ToString());
            Check.Bool("height: ... which differs from the original start's (it fell from there)", UWStartSquare.HeightOnTile(floor, type) != 0x300, true);
        }

        private static int FindStartCall(byte[] program)
        {
            for (int i = 0; i + 14 <= program.Length; i++)
            {
                if (program[i] == 0x6A && program[i + 1] == 0x01 && program[i + 2] == 0x6A && program[i + 4] == 0x6A
                    && program[i + 6] == 0x9A && program[i + 7] == 0xD1 && program[i + 8] == 0x06
                    && program[i + 11] == 0x83 && program[i + 12] == 0xC4 && program[i + 13] == 0x06)
                    return i;
            }

            return -1;
        }
    }
}
