#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The things the eating routine knows by their id (the original's eating routine, see
    /// UWItemUse.EatLikeOriginal for where it is read): each with its own line of string block 1, the nutrition it carries
    /// instead of the OBJECTS.DAT value where it has one, and the extra it brings. The wine
    /// bottle's early answer is a row too. Plain food (meat, fish, bread ...) has no row: its
    /// nutrition is the table value and its line the taste roll.
    ///
    /// The rows are constant data; nothing here changes while the game runs.
    ///
    /// THE SECOND GAME'S ROWS ARE OF THE SAME SHAPE: UWFoodRows holds a game's rows with its
    /// lines for "too full", the taste and the drink, and the sounds the meal makes (the second game's only); the
    /// meal itself is one routine for both, UWEating.Eat, as both games' UseFood are one routine (uw1 and uw2
    /// obj/USEITEMS.C). This class is the first game's rows (Uw1); UWFoodUw2.Rows the second's.
    /// </summary>
    public static class UWFoodTable
    {
        /// <summary>What a row brings besides its line and nutrition.</summary>
        public enum Effect
        {
            None,

            /// <summary>The wine bottle cannot be opened: its line, and nothing is eaten.</summary>
            SealedBottle,

            /// <summary>Mana and hallucination before the line (UWEating.MushroomEffects).</summary>
            Mushroom,

            /// <summary>Poisons after it is eaten.</summary>
            Toadstool,

            /// <summary>A potion quaffed as a meal (the second game's UseFood): no hunger, the drink's sound.</summary>
            Potion
        }

        public readonly struct Row
        {
            public readonly int Id;

            /// <summary>String block 1, our numbering.</summary>
            public readonly int Message;

            /// <summary>The row's nutrition replaces the OBJECTS.DAT value (the original's
            /// constants for the plants, the rotworm and the stew).</summary>
            public readonly bool HasOwnNutrition;

            public readonly int Nutrition;

            public readonly Effect Effect;

            public Row(int id, int message, Effect effect = Effect.None)
            {
                Id = id;
                Message = message;
                HasOwnNutrition = false;
                Nutrition = 0;
                Effect = effect;
            }

            public Row(int id, int message, int nutrition)
            {
                Id = id;
                Message = message;
                HasOwnNutrition = true;
                Nutrition = nutrition;
                Effect = Effect.None;
            }
        }

        public const int MushroomObjectId = 0xB8;
        public const int ToadstoolObjectId = 0xB9;
        public const int AleObjectId = 0xBA;
        public const int WaterObjectId = 0xBD;
        public const int PortObjectId = 0xBE;
        public const int WineObjectId = 0xBF;
        public const int ThornyPlantObjectId = 0xCE;
        public const int PlainPlantObjectId = 0xCF;
        public const int DeadRotwormObjectId = 0xD9;
        public const int WormyStewObjectId = UWObjectIds.RotwormStew;

        // Block 1, our numbering.

        /// <summary>The wine bottle that cannot be opened.</summary>
        public const int WineBottleMessage = 128;

        /// <summary>"The mushroom causes your head to spin, and your vision to blur."</summary>
        public const int MushroomMessage = 233;

        /// <summary>"You manage to finish eating the leeches.  Barely." - what the leeches give
        /// when they are EATEN instead of applied, see UWItemUse.TryEat.</summary>
        public const int EatenLeechesMessage = 230;

        public const int EatenCandleMessage = 231;
        public const int ToadstoolMessage = 232;
        public const int PlainPlantMessage = 234;
        public const int RotwormMessage = 235;
        public const int WormyStewMessage = 236;
        public const int ThornyPlantMessage = 237;
        public const int WaterMessage = UWStringIds.WaterRefreshesMessage;
        public const int PortMessage = 239;
        public const int AleMessage = 240;

        /// <summary>"You are too full to eat that now."</summary>
        public const int TooFullMessage = 127;

        /// <summary>"As the alcohol hits you, you stumble and collapse into sleep."</summary>
        public const int PassOutMessage = 242;

        /// <summary>"The drink makes you feel a little better for now."</summary>
        public const int RefreshingDrinkMessage = 243;

        /// <summary>"You wake feeling somewhat unstable but better."</summary>
        public const int WakeUnsteadyMessage = 244;

        // The nutrition the original gives the four things outside the comestibles.
        public const int ThornyPlantNutrition = 4;
        public const int PlainPlantNutrition = 0x17;
        public const int RotwormNutrition = 4;
        public const int WormyStewNutrition = 0x40;

        /// <summary>The first game's rows and lines; it makes no sound at a meal.</summary>
        public static readonly UWFoodRows Uw1 = new UWFoodRows(TooFullMessage, UWItemMessages.FirstTasteMessage, PassOutMessage,
            RefreshingDrinkMessage, WakeUnsteadyMessage, UWFoodRows.Silent,
            new Row(WineObjectId, WineBottleMessage, Effect.SealedBottle),
            new Row(MushroomObjectId, MushroomMessage, Effect.Mushroom),
            new Row(ToadstoolObjectId, ToadstoolMessage, Effect.Toadstool),
            new Row(UWObjectIds.Candle, EatenCandleMessage),
            new Row(UWItemUse.LeechObjectId, EatenLeechesMessage),
            new Row(ThornyPlantObjectId, ThornyPlantMessage, ThornyPlantNutrition),
            new Row(PlainPlantObjectId, PlainPlantMessage, PlainPlantNutrition),
            new Row(DeadRotwormObjectId, RotwormMessage, RotwormNutrition),
            new Row(WormyStewObjectId, WormyStewMessage, WormyStewNutrition),
            new Row(WaterObjectId, WaterMessage),
            new Row(PortObjectId, PortMessage),
            new Row(AleObjectId, AleMessage));

        public static bool TryGet(int objectId, out Row row)
        {
            return Uw1.TryGet(objectId, out row);
        }

        /// <summary>Every row, for the dispatch-coverage check.</summary>
        public static IEnumerable<Row> Rows
        {
            get { return Uw1.Rows; }
        }

        /// <summary>The things outside the comestibles that are eaten when USED from the pack
        /// (see UWItemUse.IsEatenOnUse for the routines): exactly the rows with their own
        /// nutrition.</summary>
        public static bool IsEatenOnUse(int objectId)
        {
            Row row;

            return Uw1.TryGet(objectId, out row) && row.HasOwnNutrition;
        }
    }

    /// <summary>
    /// A game's food rows (UWFoodTable.Row by id) and what its meal says and plays: the lines in string block 1, our
    /// numbering, and UseFood's play_effect_here sounds (Silent for none, the first game's).
    /// </summary>
    public sealed class UWFoodRows
    {
        /// <summary>The sounds of a game whose meal makes none.</summary>
        public static readonly Sounds Silent = new Sounds(-1, -1, -1, -1);

        /// <summary>The meal's sounds: a drink or a potion, and food by the hunger after it (full from FullFrom, fed
        /// above FedAbove, else hungry).</summary>
        public readonly struct Sounds
        {
            public readonly int Drink;

            public readonly int Full;

            public readonly int Fed;

            public readonly int Hungry;

            public Sounds(int drink, int full, int fed, int hungry)
            {
                Drink = drink;
                Full = full;
                Fed = fed;
                Hungry = hungry;
            }
        }

        public UWFoodRows(int tooFull, int firstTaste, int passOut, int refreshingDrink, int wakeUnsteady, Sounds sounds,
            params UWFoodTable.Row[] rows)
        {
            TooFullMessage = tooFull;
            FirstTasteMessage = firstTaste;
            PassOutMessage = passOut;
            RefreshingDrinkMessage = refreshingDrink;
            WakeUnsteadyMessage = wakeUnsteady;
            MealSounds = sounds;

            foreach (UWFoodTable.Row row in rows)
                _rows.Add(row.Id, row);
        }

        private readonly Dictionary<int, UWFoodTable.Row> _rows = new Dictionary<int, UWFoodTable.Row>();

        public int TooFullMessage { get; }

        public int FirstTasteMessage { get; }

        public int PassOutMessage { get; }

        public int RefreshingDrinkMessage { get; }

        public int WakeUnsteadyMessage { get; }

        public Sounds MealSounds { get; }

        public bool TryGet(int objectId, out UWFoodTable.Row row)
        {
            return _rows.TryGetValue(objectId, out row);
        }

        public IEnumerable<UWFoodTable.Row> Rows
        {
            get { return _rows.Values; }
        }
    }
}
