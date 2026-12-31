using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER RECORD'S WRITERS, PINNED: both games'
    /// new characters (UWPlayerRecordUw1.NewCharacter, UWPlayerRecordUw2.NewCharacter) for a few characters and start
    /// places, and the second game's WritePosition for a few places and facings, each as its bytes' hash in
    /// Pins/player-record.txt. And what is read of a character (UWCharacterReadings): of the new ones and of records
    /// filled with arbitrary bytes.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckPlayerRecordPin(CheckContext context)
        {
            Check.Group("Player record writers (both games' new characters, the second game's place)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            string[] names = { "Avatar", "Krawallus", "Abäö c-1", "ThisNameIsLongerThanAnyTheGameKeeps" };

            for (int caseNumber = 0; caseNumber < names.Length; caseNumber++)
            {
                UWNewCharacter character = new UWNewCharacter(Session.Rules)
                {
                    Name = names[caseNumber],
                    CharacterClass = caseNumber,
                    Body = caseNumber + 1,
                    IsFemale = (caseNumber & 1) != 0,
                    IsLeftHanded = (caseNumber & 2) != 0,
                    Difficulty = caseNumber & 1,
                    Strength = 20 + caseNumber,
                    Dexterity = 15 + caseNumber,
                    Intelligence = 12 + caseNumber,
                    Attack = 3 + caseNumber,
                    Defense = 2 + caseNumber,
                    Skills = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 },
                    MaxVitality = 30 + caseNumber,
                    MaxMana = 5 + caseNumber,
                    StartTileX = 10 + (caseNumber * 7),
                    StartTileY = 20 + caseNumber,
                    StartZ = (40 + (caseNumber * 13)) * 8
                };

                UWPlayerRecordUw1 first = UWPlayerRecordUw1.NewCharacter(character);

                now["uw1 new character " + caseNumber] = BytesPin(first.ToPlain());

                UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewCharacter(character);

                now["uw2 new character " + caseNumber] = BytesPin(file.Record) + " ws " + BytesPin(file.Workspace);

                now["uw1 reads new " + caseNumber] = ReadingsPin(first);
                now["uw2 reads new " + caseNumber] = ReadingsPin(file);

                // Any bytes in the record: every bit of it is some reading's. The hit points stand twice in a file and the
                // level is a word whose upper byte no save sets.
                uint seed = 12345u + (uint)caseNumber;

                for (int at = 0; at < UWPlayerFile.Uw1RecordSize; at++)
                    first.Record[at] = ArbitraryByte(ref seed);

                first.Record[UWPlayerRecordLayout.Level + 1] = 0;
                first.Workspace[UWPlayerFile.WorkspaceHitPointsOffset] = first.Record[UWPlayerRecordLayout.Vitality];
                now["uw1 reads any " + caseNumber] = ReadingsPin(first);

                for (int at = 0; at < UWPlayerFile.Uw2RecordSize; at++)
                    file.Record[at] = ArbitraryByte(ref seed);

                file.Workspace[UWPlayerFile.WorkspaceHitPointsOffset] = file.Record[UWPlayerRecordLayout.Vitality];
                now["uw2 reads any " + caseNumber] = ReadingsPin(file);
            }

            int[,] places = { { 0x1380, 0x3080, 768, 0, 1 }, { 0x2A23, 0x0FF1, 646, 32497, 7 }, { 0x3FFF, 0x0000, 0, 0xFFFF, 80 }, { 0x0001, 0x3F7F, 1023, 0x6000, 33 } };

            for (int place = 0; place < places.GetLength(0); place++)
            {
                UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();

                file.WritePosition(places[place, 0], places[place, 1], places[place, 2], places[place, 3], places[place, 4]);
                now["uw2 place " + place] = BytesPin(file.Record) + " ws " + BytesPin(file.Workspace);
            }

            ComparePins(context, "player-record.txt", "player record", now, key => key.Substring(0, key.IndexOf(' ', 4)));
        }

        private static byte ArbitraryByte(ref uint seed)
        {
            seed = (seed * 1103515245u) + 12345u;

            return (byte)(seed >> 16);
        }

        private static string ReadingsPin(UWPlayerFile file)
        {
            List<string> readings = UWCharacterReadings.Of(file);

            return readings.Count + " " + BytesPin(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", readings)));
        }

        /// <summary>A byte array's length and FNV-1a hash.</summary>
        private static string BytesPin(byte[] bytes)
        {
            if (bytes == null)
                return "null";

            uint hash = 2166136261u;

            foreach (byte dataByte in bytes)
                hash = (hash ^ dataByte) * 16777619u;

            return bytes.Length + ":" + hash.ToString("X8");
        }
    }
}
