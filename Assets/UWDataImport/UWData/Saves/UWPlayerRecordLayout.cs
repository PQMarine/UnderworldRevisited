#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER RECORD'S SHARED LAYOUT: both games' PLAYER.DAT lay
    /// out bytes 0x00 to 0x5D alike - the name, the attributes, the skills, the vitals, the level, the active spells, the
    /// rune bag and shelf, the weight, the experience, the place - and keep the player object's place the same way.
    /// UWPlayerFile reads them for both games. What lies beyond 0x5D is each game's own.
    /// </summary>
    public static class UWPlayerRecordLayout
    {
        public const int Name = 0x00;

        public const int Strength = 0x1E;

        public const int Dexterity = 0x1F;

        public const int Intelligence = 0x20;

        /// <summary>The skills: attack, defence, then the named ones (UWSkill) from Skills + 2.</summary>
        public const int Skills = 0x21;

        public const int Vitality = 0x35;

        public const int MaxVitality = 0x36;

        public const int Mana = 0x37;

        public const int MaxMana = 0x38;

        public const int CharacterLevel = 0x3D;

        public const int ActiveSpells = 0x3E;

        public const int RuneBag = 0x44;

        public const int Shelf = 0x47;

        /// <summary>The carried load in tenths of a stone, a running total.</summary>
        public const int Weight = 0x4A;

        public const int MaxWeight = 0x4C;

        public const int Experience = 0x4E;

        public const int SkillPoints = 0x52;

        public const int SkillPointsEarned = 0x53;

        /// <summary>The place: fine x and y (tile in the high byte), z in eighths of a zpos step, the 16-bit facing, the
        /// level (1-based).</summary>
        public const int PositionX = 0x54;

        public const int PositionY = 0x56;

        public const int ZPosition = 0x58;

        public const int Heading = 0x5A;

        public const int Level = 0x5C;

        /// <summary>The name's letters, each the language's Latin-1 letter as its byte (UWTextLine.IsStorable), anything
        /// else '_'; at most maxLength (the record's zero bytes after it stay).</summary>
        public static void WriteName(byte[] record, string name, int maxLength)
        {
            string nameText = name ?? string.Empty;

            for (int at = 0; at < maxLength && at < nameText.Length; at++)
            {
                char letter = nameText[at];

                record[Name + at] = (byte)(UWTextLine.IsStorable(letter) ? letter : '_');
            }
        }

        /// <summary>The player object's word 2 (objectOffset + 2): zpos, the heading's eighth and the fine spot's eighths.</summary>
        public const int PlayerObjectPlace = 2;

        /// <summary>The player object's tile word (objectOffset + 0x16): x bits 10-15, y 4-9, the low four bits kept.</summary>
        public const int PlayerObjectTile = 0x16;

        /// <summary>
        /// THE PLAYER OBJECT'S PLACE, both games' (UWPlayerFile.WritePlayerObjectPosition): word 2 the zpos (the fine z / 8, 0 to 127), the heading's eighth and the fine spot's
        /// eighths; the tile word the tile, its low four bits kept. objectOffset is where the object starts in buffer.
        /// </summary>
        public static void WritePlayerObjectPlace(byte[] buffer, int objectOffset, int positionX, int positionY, int zPosition, int heading)
        {
            int z = System.Math.Max(0, System.Math.Min(0x7F, (zPosition & 0xFFFF) >> 3));
            int headingEighth = ((heading & 0xFFFF) >> 13) & 7;
            int fineX = (positionX & 0xFF) >> 5;
            int fineY = (positionY & 0xFF) >> 5;

            UWBinary.Write16(buffer, objectOffset + PlayerObjectPlace, z | (headingEighth << 7) | (fineY << 10) | (fineX << 13));

            int tile = UWBinary.Read16OrZero(buffer, objectOffset + PlayerObjectTile);

            UWBinary.Write16(buffer, objectOffset + PlayerObjectTile, (tile & 0xF)
                | (((positionY >> 8) & 0x3F) << 4) | (((positionX >> 8) & 0x3F) << 10));
        }
    }
}
