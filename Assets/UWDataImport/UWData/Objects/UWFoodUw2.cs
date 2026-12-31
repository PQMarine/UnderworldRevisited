#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S EATING (UseFood, uw2 obj/USEITEMS.C:186): its own ids and lines, the nutrition from the same
    /// table, no toadstool's poison, and what is left of the meal: meat on a stick a stick, a piece of meat a bone, a
    /// honeycomb a lump of wax, a bottle an empty bottle. Eaten when used from the pack, or dropped on the head. The dream
    /// plant's way into the Void comes with the Void. The potions (0xE1-0xE7, UseReag) are drunk here too:
    /// "You quaff the potion in one gulp." and the drink's sound; their spell is the caller's (UWCarriedSpellRulesUw2.CheckSpell).
    /// The sounds: food by the hunger after the meal (0x25 from 0xC0, 0x1F above 0x5A, else 0x21), a potion or a drink
    /// 0x1E, nothing for a thing without nutrition.
    ///
    /// THE MEAL IS BOTH GAMES' ROUTINE: UWEating.Eat with this game's rows (Rows), of the first game's shape
    /// (UWFoodTable.Row). Same steps, lines, sounds and drink as uw2 obj/USEITEMS.C UseFood.
    /// </summary>
    public sealed class UWFoodUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.FoodUw2).</summary>
        public UWFoodUw2(UWGameSession session)
        {
            _session = session;
        }

        private const int FirstFoodClass = 0xB0;

        private const int LastFoodClass = 0xBF;

        private const int Candle = 0x92;

        private const int Mushroom = 0xB9;

        private const int Honeycomb = 0xBA;

        private const int Ale = 0xBB;

        private const int Water = 0xBC;

        private const int Wine = 0xBD;

        private const int MeatOnAStick = 0xBE;

        private const int PieceOfMeat = 0xB0;

        private const int BoneLeft = 0xC5;

        private const int PlantThorny = 0xCE;

        private const int PlantPlain = 0xCF;

        private const int WaxLeft = 0xD2;

        private const int Eyeball = 0x110;

        private const int DreamPlant = 0x114;

        private const int Leeches = 0x125;

        private const int BottleLeft = 0x13D;

        private const int StickLeft = 0x13E;

        private const int ThornyNutrition = 4;

        private const int PlainNutrition = 0x17;

        // The game's lines; our block counts one higher.
        private const int TooFullString = 0x8C;

        private const int LeechesString = 0xF4;

        private const int CandleString = 0xF5;

        private const int EyeballString = 0xF6;

        private const int MushroomString = 0xF7;

        private const int PlainString = 0xF8;

        private const int ThornyString = 0xFB;

        private const int WaterString = 0xFC;

        private const int WineString = 0xFD;

        private const int AleString = 0xFE;

        /// <summary>"You quaff the potion in one gulp." (0xFF).</summary>
        private const int QuaffString = 0xFF;

        // play_effect_here's sounds in UseFood.
        public const int DrinkSound = 0x1E;

        public const int FullSound = 0x25;

        public const int FedSound = 0x1F;

        public const int HungrySound = 0x21;

        private const int PassOutString = 0x100;

        private const int RefreshedString = 0x101;

        private const int WakeString = 0x102;

        /// <summary>The first of the tastes, " tasted putrid." (0xBB).</summary>
        private const int FirstTasteString = 0xBB;

        /// <summary>The same in our numbering (one higher), for UWItemMessages.Taste and the game-text pack's
        /// pieces of a frame (UWTextFragments).</summary>
        internal const int FirstTasteMessage = FirstTasteString + 1;

        /// <summary>What UseFood takes as eaten when used from the pack: the food's class, and the plants USEITEMS
        /// sends there.</summary>
        public static bool IsEatenOnUse(int id)
        {
            return (id >= FirstFoodClass && id <= LastFoodClass) || id == PlantThorny || id == PlantPlain || id == DreamPlant
                || UWCarriedSpellRulesUw2.IsPotion(id);
        }

        /// <summary>The things dropped on the head (ItemFitsSlot's slot 0): those, and the rest of UseFood's list.</summary>
        public static bool IsEatenFromHead(int id)
        {
            return IsEatenOnUse(id) || id == Candle || id == Eyeball || id == Leeches;
        }

        /// <summary>The thing the meal leaves, 0 for none.</summary>
        public static int LeftoverOf(int id)
        {
            switch (id)
            {
                case MeatOnAStick: return StickLeft;
                case PieceOfMeat: return BoneLeft;
                case Honeycomb: return WaxLeft;
                case Ale:
                case Water:
                case Wine: return BottleLeft;
                default: return 0;
            }
        }

        /// <summary>The second game's rows: the lines UseFood prints by id (counted up through its case fall-throughs),
        /// the plants' own nutrition, the mushroom's effects, and the potions quaffed. Our block counts one higher.</summary>
        public static readonly UWFoodRows Rows = new UWFoodRows(TooFullString + 1, FirstTasteMessage, PassOutString + 1,
            RefreshedString + 1, WakeString + 1, new UWFoodRows.Sounds(DrinkSound, FullSound, FedSound, HungrySound),
            new UWFoodTable.Row(Mushroom, MushroomString + 1, UWFoodTable.Effect.Mushroom),
            new UWFoodTable.Row(Eyeball, EyeballString + 1),
            new UWFoodTable.Row(Candle, CandleString + 1),
            new UWFoodTable.Row(Leeches, LeechesString + 1),
            new UWFoodTable.Row(PlantThorny, ThornyString + 1, ThornyNutrition),
            new UWFoodTable.Row(PlantPlain, PlainString + 1, PlainNutrition),
            new UWFoodTable.Row(DreamPlant, PlainString + 1, PlainNutrition),
            new UWFoodTable.Row(Ale, AleString + 1),
            new UWFoodTable.Row(Wine, WineString + 1),
            new UWFoodTable.Row(Water, WaterString + 1),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.FirstPotion, QuaffString + 1, UWFoodTable.Effect.Potion),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.FirstPotion + 1, QuaffString + 1, UWFoodTable.Effect.Potion),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.FirstPotion + 2, QuaffString + 1, UWFoodTable.Effect.Potion),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.FirstPotion + 3, QuaffString + 1, UWFoodTable.Effect.Potion),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.FirstPotion + 4, QuaffString + 1, UWFoodTable.Effect.Potion),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.FirstPotion + 5, QuaffString + 1, UWFoodTable.Effect.Potion),
            new UWFoodTable.Row(UWCarriedSpellRulesUw2.LastPotion, QuaffString + 1, UWFoodTable.Effect.Potion));

        /// <summary>The meal (UWEating.Eat with Rows). passOut: what follows when the drink wins (the sleep); the
        /// player's lines go to say.</summary>
        public UWEating.OutcomeEnum Eat(UWObject food, DataImport? data, UWPlayerVitals vitals, Action<string> say, Action passOut,
            Action<int>? sound = null)
        {
            return _session.Eating.Eat(food, data, vitals, Rows, line => say(_session.Texts.Block(1, line, string.Empty)), say,
                passOut, sound);
        }
    }
}
