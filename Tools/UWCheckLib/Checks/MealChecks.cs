using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE MEAL (UWEating.Eat: both games' UseFood as one routine over each game's rows). Neither
        /// the smoke run nor the trace eats, so the steps are checked here, with the loaded game's rows and food table: a
        /// thing with a line only, plain food with its taste roll, too full, a drink, no food, and the parts only one game
        /// has (the first game's sealed wine bottle and toadstool, the second game's sounds and quaffed potions).
        /// </summary>
        private void CheckMeal(CheckContext context)
        {
            Check.Group("Meal (UWEating.Eat: uw1 and uw2 obj/USEITEMS.C UseFood)");

            if (context.Data != null && context.Data.GameData.ObjectClassProperties != null)
                MealOf(context.Data, false);
            else
                Fail("meal: uw1", "no OBJECTS.DAT");

            if (context.Uw2DataPath != null)
                MealOf(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), true);
            else
                Check.Pass("meal: uw2", "no second game here: skipped");
        }

        private void MealOf(DataImport data, bool isUw2)
        {
            bool forUw2 = isUw2;
            UWFoodRows rows = forUw2 ? UWFoodUw2.Rows : UWFoodTable.Uw1;
            string game = forUw2 ? "uw2" : "uw1";

            // A thing with a line and no nutrition: said, eaten, hunger kept, and the second game's sound by the hunger.
            UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());
            int hunger = vitals.Needs.Hunger;
            Meal meal = EatOne(data, vitals, rows, UWObjectIds.Candle, 0);

            ExpectInt(game + " meal: the candle is eaten", (int)meal.Outcome, (int)UWEating.OutcomeEnum.Eaten);
            Check.Str(game + " meal: ... with its own line, hunger kept", meal.Lines + " " + vitals.Needs.Hunger,
                (forUw2 ? 0xF5 + 1 : UWFoodTable.EatenCandleMessage) + " " + hunger);
            Check.Str(game + " meal: ... and its sound", meal.Sounds,
                forUw2 ? (hunger >= UWEating.FullHungerFrom ? UWFoodUw2.FullSound : hunger > UWEating.FedHungerAbove ? UWFoodUw2.FedSound
                    : UWFoodUw2.HungrySound).ToString() : "");

            // Plain food: the table's nutrition, and the taste from (quality + rand() * 20 / 0x8000) / 16.
            int food = -1;
            int drink = -1;

            for (int id = 0xB0; id <= 0xBF; id++)
            {
                if (rows.TryGet(id, out _))
                    continue;

                int nutrition = data.GameData.ObjectClassProperties.GetFoodNutrition(id);

                if (food < 0 && nutrition > 0 && nutrition != UWEating.NoNutrition)
                    food = id;
            }

            for (int id = 0xB0; id <= 0xBF; id++)
            {
                int nutrition = data.GameData.ObjectClassProperties.GetFoodNutrition(id);

                if (drink < 0 && nutrition < UWEating.WeakestDrink && nutrition > UWEating.NoDrink
                    && (!rows.TryGet(id, out UWFoodTable.Row row) || row.Effect == UWFoodTable.Effect.None))
                    drink = id;
            }

            ExpectBool(game + " meal: the table has plain food and a drink", food > 0 && drink > 0, true);

            if (food < 0 || drink < 0)
                return;

            const int Seed = 1234;
            const int Quality = 40;

            data.Session.Random.Reseed(Seed);
            int roll = (int)((long)data.Session.Random.Next(UWOriginalRandom.Range) * UWEating.TasteRoll / UWOriginalRandom.Range);
            int taste = System.Math.Min(UWEating.LastTasteStep, (roll + Quality) >> 4);

            vitals = WoundedVitals(new FakeVitalsHost());
            vitals.Needs.ChangeHunger(0x40 - vitals.Needs.Hunger);
            hunger = vitals.Needs.Hunger;
            data.Session.Random.Reseed(Seed);
            meal = EatOne(data, vitals, rows, food, Quality);

            Check.Str(game + " meal: plain food fills by the table and tastes by the roll",
                meal.Outcome + " " + (vitals.Needs.Hunger - hunger) + " " + meal.Texts,
                UWEating.OutcomeEnum.Eaten + " " + data.GameData.ObjectClassProperties.GetFoodNutrition(food) + " "
                + data.GameData.Texts.Items.Taste(food, taste, rows.FirstTasteMessage));

            // Too full: the line, the piece stays, the hunger as it was.
            vitals.Needs.ChangeHunger(UWPlayerNeeds.FullHunger - vitals.Needs.Hunger);
            hunger = vitals.Needs.Hunger;
            meal = EatOne(data, vitals, rows, food, Quality);

            Check.Str(game + " meal: too full refuses", meal.Outcome + " " + meal.Lines + " " + vitals.Needs.Hunger,
                UWEating.OutcomeEnum.Refused + " " + rows.TooFullMessage + " " + hunger);

            // A drink: its line and the drunk level up by its strength; the second game's drink sound.
            vitals = WoundedVitals(new FakeVitalsHost());
            meal = EatOne(data, vitals, rows, drink, Quality);

            Check.Str(game + " meal: a drink makes drunk", meal.Outcome + " " + vitals.Needs.Intoxication,
                UWEating.OutcomeEnum.Eaten + " " + System.Math.Min(-data.GameData.ObjectClassProperties.GetFoodNutrition(drink), 0x3F));
            Check.Str(game + " meal: ... with the drink's sound", meal.Sounds.Split(' ')[0],
                forUw2 ? UWFoodUw2.DrinkSound.ToString() : "");

            // No food: nothing said, nothing happened.
            meal = EatOne(data, vitals, rows, 0x01, Quality);

            Check.Str(game + " meal: a sword is no food", meal.Outcome + "|" + meal.Lines + "|" + meal.Texts,
                UWEating.OutcomeEnum.NotFood + "||");

            if (!forUw2)
            {
                meal = EatOne(data, vitals, rows, UWFoodTable.WineObjectId, Quality);

                Check.Str("uw1 meal: the wine bottle cannot be opened", meal.Outcome + " " + meal.Lines,
                    UWEating.OutcomeEnum.Refused + " " + UWFoodTable.WineBottleMessage);
            }
            else
            {
                vitals = WoundedVitals(new FakeVitalsHost());
                hunger = vitals.Needs.Hunger;
                meal = EatOne(data, vitals, rows, UWCarriedSpellRulesUw2.FirstPotion, Quality);

                Check.Str("uw2 meal: a potion is quaffed, no hunger, the drink's sound",
                    meal.Outcome + " " + meal.Lines + " " + (vitals.Needs.Hunger - hunger) + " " + meal.Sounds,
                    UWEating.OutcomeEnum.Eaten + " " + (0xFF + 1) + " 0 " + UWFoodUw2.DrinkSound);
            }
        }

        private sealed class Meal
        {
            public UWEating.OutcomeEnum Outcome;

            public string Lines = string.Empty;

            public string Texts = string.Empty;

            public string Sounds = string.Empty;
        }

        private Meal EatOne(DataImport data, UWPlayerVitals vitals, UWFoodRows rows, int id, int quality)
        {
            Meal meal = new Meal();
            List<string> lines = new List<string>();
            List<string> texts = new List<string>();
            List<string> sounds = new List<string>();
            UWObject food = new UWObject((ushort)id) { Quality = (ushort)quality };

            meal.Outcome = data.Session.Eating.Eat(food, data, vitals, rows, line => lines.Add(line.ToString()), texts.Add,
                null, sound => sounds.Add(sound.ToString()));
            meal.Lines = string.Join(" ", lines);
            meal.Texts = string.Join(" ", texts);
            meal.Sounds = string.Join(" ", sounds);

            return meal;
        }
    }
}
