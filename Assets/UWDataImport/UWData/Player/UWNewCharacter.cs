#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What the character creation of either game delivers (UWCharacterGeneration.Result): the choices and the
    /// numbers a new character's PLAYER.DAT is made from (IUWPlayerVariant.NewCharacter).</summary>
    public sealed class UWNewCharacter
    {
        /// <summary>A new character by a rule set: his starting tile is its story.start, his record its first
        /// numbers.</summary>
        public UWNewCharacter(UWRules rules)
        {
            Rules = rules;
            StartTileX = rules.Story.Start.TileX;
            StartTileY = rules.Story.Start.TileY;
        }

        /// <summary>The rule set he starts by.</summary>
        public UWRules Rules { get; }

        public string Name = string.Empty;

        public int CharacterClass;

        public int Body;

        public bool IsFemale;

        public bool IsLeftHanded;

        /// <summary>0 Standard, 1 Easy.</summary>
        public int Difficulty;

        public int Strength;

        public int Dexterity;

        public int Intelligence;

        public int Attack;

        public int Defense;

        /// <summary>The eighteen named skills.</summary>
        public int[]? Skills;

        public int MaxVitality;

        public int MaxMana;

        /// <summary>Where the first game's character starts - the middle of the starting room on level 1 (the
        /// rule set's story.start, UWQuestPlaces.StartTileX/Y by default).</summary>
        public int StartTileX;

        public int StartTileY;

        /// <summary>Height in eighths of a zpos step: the tile floor there is 12, so
        /// zpos 96 - that is what the original's fresh save contains.</summary>
        public int StartZ = 96 * 8;
    }
}
