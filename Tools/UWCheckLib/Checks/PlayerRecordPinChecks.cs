using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER RECORD'S WRITERS, PINNED (cleanup plan 2 phase B step 11, its eighth cluster, 2026-11-29): both games'
    /// new characters (UWPlayerData.BuildNewCharacter, UWPlayerRecordUw2.NewCharacter) for a few characters and start
    /// places, and the second game's WritePosition for a few places and facings, each as its bytes' hash in
    /// Pins/player-record.txt. Recorded before the shared parts (the name, the player object's place) became one.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckPlayerRecordPin(CheckContext pOContext)
        {
            Check.Group("Player record writers (both games' new characters, the second game's place)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            string[] lsNames = { "Avatar", "Krawallus", "Abäö c-1", "ThisNameIsLongerThanAnyTheGameKeeps" };

            for (int liCase = 0; liCase < lsNames.Length; liCase++)
            {
                UWPlayerData.NewCharacter lOCharacter = new UWPlayerData.NewCharacter
                {
                    Name = lsNames[liCase],
                    CharacterClass = liCase,
                    Body = liCase + 1,
                    IsFemale = (liCase & 1) != 0,
                    IsLeftHanded = (liCase & 2) != 0,
                    Difficulty = liCase & 1,
                    Strength = 20 + liCase,
                    Dexterity = 15 + liCase,
                    Intelligence = 12 + liCase,
                    Attack = 3 + liCase,
                    Defense = 2 + liCase,
                    Skills = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 },
                    MaxVitality = 30 + liCase,
                    MaxMana = 5 + liCase,
                    StartTileX = 10 + (liCase * 7),
                    StartTileY = 20 + liCase,
                    StartZ = (40 + (liCase * 13)) * 8
                };

                lONow["uw1 new character " + liCase] = fBytesPin(UWPlayerData.BuildNewCharacter(lOCharacter));

                UWPlayerFile lOFile = UWPlayerRecordUw2.NewCharacter(lOCharacter);

                lONow["uw2 new character " + liCase] = fBytesPin(lOFile.Record) + " ws " + fBytesPin(lOFile.Workspace);
            }

            int[,] liPlaces = { { 0x1380, 0x3080, 768, 0, 1 }, { 0x2A23, 0x0FF1, 646, 32497, 7 }, { 0x3FFF, 0x0000, 0, 0xFFFF, 80 }, { 0x0001, 0x3F7F, 1023, 0x6000, 33 } };

            for (int liPlace = 0; liPlace < liPlaces.GetLength(0); liPlace++)
            {
                UWPlayerFile lOFile = UWPlayerRecordUw2.NewWithoutSave();

                UWPlayerRecordUw2.WritePosition(lOFile, liPlaces[liPlace, 0], liPlaces[liPlace, 1], liPlaces[liPlace, 2], liPlaces[liPlace, 3], liPlaces[liPlace, 4]);
                lONow["uw2 place " + liPlace] = fBytesPin(lOFile.Record) + " ws " + fBytesPin(lOFile.Workspace);
            }

            fComparePins(pOContext, "player-record.txt", "player record", lONow, psKey => psKey.Substring(0, psKey.IndexOf(' ', 4)));
        }

        /// <summary>A byte array's length and FNV-1a hash.</summary>
        private static string fBytesPin(byte[] pyBytes)
        {
            if (pyBytes == null)
                return "null";

            uint luHash = 2166136261u;

            foreach (byte lyByte in pyBytes)
                luHash = (luHash ^ lyByte) * 16777619u;

            return pyBytes.Length + ":" + luHash.ToString("X8");
        }
    }
}
