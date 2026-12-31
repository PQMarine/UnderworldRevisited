using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// EVERYTHING THE GAME READS OF A CHARACTER, AS TEXT: one "name value" per reading, in a fixed order, so that two
    /// ways of reading the same PLAYER.DAT can be compared line by line and pinned. What only the first game's record
    /// holds comes for that alone.
    /// </summary>
    public static class UWCharacterReadings
    {
        public static List<string> Of(UWPlayerFile player)
        {
            List<string> lines = new List<string>();

            void Add(string name, object value) => lines.Add(name + " " + value);

            Add("name", player.Name);
            Add("attributes", player.Strength + " " + player.Dexterity + " " + player.Intelligence);
            Add("fight", player.Attack + " " + player.Defense);

            StringBuilder skills = new StringBuilder();

            for (int skill = 0; skill < UWPlayerFile.SkillCount; skill++)
                skills.Append(player.Skill((UWSkill)skill)).Append(' ');

            Add("skills", skills);

            StringBuilder runes = new StringBuilder();

            for (int rune = 0; rune < UWPlayerFile.RuneCount; rune++)
                runes.Append(player.HasRune((UWRune)rune) ? '1' : '0');

            Add("runes", runes);
            Add("shelf", Shelf(player, 0) + " " + Shelf(player, 1) + " " + Shelf(player, 2));
            Add("vitality", player.Vitality + " " + player.MaxVitality);
            Add("mana", player.Mana + " " + player.MaxMana);
            Add("needs", player.Hunger + " " + player.Fatigue + " " + player.MealHeal + " " + player.Counter3C);
            Add("clock", player.GameClock);
            Add("level", player.CharacterLevel);
            Add("load", player.Weight + " " + player.MaxWeight);
            Add("experience", player.Experience + " " + player.SkillPoints + " " + player.SkillPointsEarned);
            Add("class", player.CharacterClass + " body " + player.Body + (player.IsFemale ? " female" : " male")
                + (player.IsLeftHanded ? " left" : " right") + (player.IsEasy ? " easy" : " standard"));
            Add("place", player.PositionX + " " + player.PositionY + " " + (player.ZPosition >> 3) + " " + player.Heading + " " + player.Level);
            Add("effects", player.Poison + " " + player.Drunk + " " + player.Shrooms);

            foreach (UWActiveSpellEffect spell in player.ActiveSpells)
                Add("spell", spell.MajorClass + " " + spell.MinorClass + " " + spell.Stability);

            if (!(player is UWPlayerRecordUw1 uw1))
                return lines;

            List<int> lore = new List<int>();

            for (int level = 0; level < UWPlayerRecordUw1.LoreLevelCount; level++)
                lore.Add(uw1.LoreAt(level));

            Add("lore", string.Join(" ", lore));
            Add("sound", uw1.SoundOn + " " + uw1.MusicOn);
            Add("swim", uw1.SwimCount);
            Add("alarm", uw1.AlarmIndex + " " + uw1.AlarmKind + " " + uw1.AlarmTime + " " + uw1.AlarmTileX + " " + uw1.AlarmTileY);
            Add("incense", uw1.IncenseCounter);
            Add("story", uw1.MoonstoneLevel + " " + uw1.SilverTreeLevel + " " + uw1.GetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.TalismansDestroyableBit) + " " + uw1.GetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.GaramonBuriedBit)
                + " " + uw1.GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.CupOfWonderBit) + " " + uw1.GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.KeyOfTruthBit) + " " + uw1.GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.OrbDestroyedBit) + " " + uw1.Record[UWPlayerRecordUw1.OrbManaOffset]);

            StringBuilder quests = new StringBuilder();

            for (int quest = 0; quest < UWPlayerRecordUw1.QuestCount; quest++)
                quests.Append(uw1.GetQuest(quest)).Append(' ');

            Add("quests", quests);

            StringBuilder variables = new StringBuilder();

            // Six bits of a variable's byte count (UWPlayerRecordUw1.VariableMask).
            for (int variable = 0; variable < UWPlayerRecordUw1.VariableCount; variable++)
                variables.Append(uw1.GetVariable(variable)).Append(' ');

            Add("variables", variables);

            return lines;
        }

        /// <summary>The rune on a place of the shelf, -1 for none.</summary>
        private static int Shelf(UWPlayerFile player, int place)
        {
            int rune = player.ShelfRune(place);

            return rune < UWPlayerFile.RuneCount ? rune : -1;
        }

        /// <summary>The carried things: every record with what it holds, the eleven places, the pack's eight and the chain
        /// they arrive in the level by.</summary>
        public static List<string> OfInventory(IReadOnlyList<UWObject> records, UWObject[] equipment, UWObject[] backpack,
            IReadOnlyList<UWObject> chain)
        {
            List<string> lines = new List<string>();
            Dictionary<UWObject, int> numbers = new Dictionary<UWObject, int>();

            for (int record = 1; record < records.Count; record++)
                numbers[records[record]] = record;

            string Numbers(IEnumerable<UWObject> things)
            {
                StringBuilder text = new StringBuilder();

                foreach (UWObject thing in things)
                    text.Append(thing == null ? "-" : numbers.TryGetValue(thing, out int number) ? number.ToString() : "?").Append(' ');

                return text.ToString();
            }

            byte[] bytes = new byte[UWObjectRecordCodec.RecordSize];

            for (int record = 1; record < records.Count; record++)
            {
                UWObject item = records[record];

                UWObjectRecordCodec.Write(bytes, 0, item, item.ID, 0, item.Quantity);
                lines.Add("record " + record + " " + System.BitConverter.ToString(bytes) + " holds " + Numbers(item.Contents));
            }

            lines.Add("equipment " + Numbers(equipment));
            lines.Add("backpack " + Numbers(backpack));
            lines.Add("chain " + Numbers(chain));

            return lines;
        }
    }
}
