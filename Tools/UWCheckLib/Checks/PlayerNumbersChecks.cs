using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S NUMBERS, PINNED: what the vitals say and the record's bytes after every step of a fixed row
    /// (UWPlayerNumbersRun), for a strong and a weak character of both games, in Pins/player-numbers.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckPlayerNumbers(CheckContext context)
        {
            Check.Group("The player's numbers through every rule that moves them (UWPlayerVitals over the record)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            foreach (bool strong in new[] { true, false })
            {
                UWNewCharacter character = new UWNewCharacter(Session.Rules)
                {
                    Name = strong ? "Strong" : "Weak", Difficulty = strong ? 0 : 1, Strength = strong ? 28 : 12, Dexterity = strong ? 20 : 11,
                    Intelligence = strong ? 24 : 14, Attack = strong ? 14 : 2, Defense = strong ? 12 : 1,
                    Skills = strong ? new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 } : new int[UWPlayerFile.SkillCount],
                    MaxVitality = strong ? 60 : 31, MaxMana = strong ? 40 : 4
                };

                foreach (UWPlayerFile file in new UWPlayerFile[] { UWPlayerRecordUw1.NewCharacter(character), UWPlayerRecordUw2.NewCharacter(character) })
                {
                    List<string> lines = UWPlayerNumbersRun.Of(context.Data, file);

                    for (int at = 0; at < lines.Count; at++)
                        now[(file.Game == UWGame.Uw1 ? "uw1 " : "uw2 ") + character.Name + " " + at.ToString("00") + " "
                            + lines[at].Substring(0, lines[at].IndexOf(" | ", System.StringComparison.Ordinal))]
                            = lines[at].Substring(lines[at].IndexOf(" | ", System.StringComparison.Ordinal) + 3);
                }
            }

            ComparePins(context, "player-numbers.txt", "player numbers", now, key => key.Substring(0, key.IndexOf(' ', 4)));
        }
    }
}
