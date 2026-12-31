using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// A PLACE THE TOUR TAKES A PICTURE OF, a line of its list (Tools/Smoke/tour-places.txt):
    ///
    ///   uw1 | level | square stood on | what is looked at | name
    ///
    /// Squares are x/y. What is looked at is a square, or npc:n for the creature with that whoami where it stands then; with a
    /// dash for the square stood on the tour finds one before it. Lines with # are left out.
    /// </summary>
    internal sealed class UWSmokeTourPlace
    {
        private const string CreaturePrefix = "npc:";

        private const int PartCount = 5;

        /// <summary>From 1, as the lists of the game's levels count.</summary>
        public int Level { get; private set; }

        public string Name { get; private set; }

        /// <summary>Null: the tour finds a square.</summary>
        public UWTilePos? Stand { get; private set; }

        public UWTilePos LookAt { get; private set; }

        /// <summary>The whoami of the creature looked at, null for a square.</summary>
        public int? Creature { get; private set; }

        /// <summary>The places of a game, in the file's order.</summary>
        public static List<UWSmokeTourPlace> Read(string file, string game)
        {
            List<UWSmokeTourPlace> places = new List<UWSmokeTourPlace>();

            foreach (string line in File.ReadAllLines(file))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal))
                    continue;

                string[] parts = Array.ConvertAll(line.Split('|'), part => part.Trim());

                if (parts.Length != PartCount)
                    throw new FormatException("the tour's list has a line that is no place: " + line);

                if (string.Equals(parts[0], game, StringComparison.OrdinalIgnoreCase))
                    places.Add(Of(parts));
            }

            return places;
        }

        private static UWSmokeTourPlace Of(string[] parts)
        {
            UWSmokeTourPlace place = new UWSmokeTourPlace
            {
                Level = int.Parse(parts[1]),
                Name = parts[4],
                Stand = parts[2] == "-" ? (UWTilePos?)null : Square(parts[2])
            };

            if (parts[3].StartsWith(CreaturePrefix, StringComparison.Ordinal))
                place.Creature = int.Parse(parts[3].Substring(CreaturePrefix.Length));
            else
                place.LookAt = Square(parts[3]);

            return place;
        }

        private static UWTilePos Square(string text)
        {
            string[] numbers = text.Split('/');

            return new UWTilePos(int.Parse(numbers[0]), int.Parse(numbers[1]));
        }
    }
}
