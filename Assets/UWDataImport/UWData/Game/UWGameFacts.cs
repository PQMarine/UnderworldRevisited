#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CONSTANT FACTS OF ONE GAME, by area: what its rules read as a number, a string id or a yes or no. One
    /// immutable set per game, made by its profile (IUWGameProfile.Facts); the profile's variants keep the behaviour.
    /// </summary>
    public sealed class UWGameFacts
    {
        public UWGameFacts(UWMagicFacts magic, UWCombatFacts combat, UWPlayerFacts player, UWCritterFacts critter, UWObjectFacts objects, UWTrapFacts traps, UWMotionFacts motion, UWTravelFacts travel, UWTerrainFacts terrain, UWDeathFacts death, UWInventoryFacts inventory, UWConversationFacts conversation, UWTextFacts texts, UWSoundFacts sound, UWHandFacts hand, UWUseFacts use, UWSaveFacts save, UWHelpFacts help)
        {
            Magic = magic;
            Combat = combat;
            Player = player;
            Critter = critter;
            Objects = objects;
            Traps = traps;
            Motion = motion;
            Travel = travel;
            Terrain = terrain;
            Death = death;
            Inventory = inventory;
            Conversation = conversation;
            Texts = texts;
            Sound = sound;
            Hand = hand;
            Use = use;
            Save = save;
            Help = help;
        }

        public UWMagicFacts Magic { get; }

        public UWCombatFacts Combat { get; }

        public UWPlayerFacts Player { get; }

        public UWCritterFacts Critter { get; }

        public UWObjectFacts Objects { get; }

        public UWTrapFacts Traps { get; }

        public UWMotionFacts Motion { get; }

        public UWTravelFacts Travel { get; }

        public UWTerrainFacts Terrain { get; }

        public UWDeathFacts Death { get; }

        public UWInventoryFacts Inventory { get; }

        public UWConversationFacts Conversation { get; }

        public UWTextFacts Texts { get; }

        public UWSoundFacts Sound { get; }

        public UWHandFacts Hand { get; }

        public UWUseFacts Use { get; }

        public UWSaveFacts Save { get; }

        public UWHelpFacts Help { get; }
    }
}
