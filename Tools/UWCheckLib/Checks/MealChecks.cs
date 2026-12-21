using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE MEAL (UWEating.Eat, twins Z3, 2026-12-16: both games' UseFood as one routine over each game's rows). Neither
        /// the smoke run nor the trace eats, so the steps are checked here, with the loaded game's rows and food table: a
        /// thing with a line only, plain food with its taste roll, too full, a drink, no food, and the parts only one game
        /// has (the first game's sealed wine bottle and toadstool, the second game's sounds and quaffed potions).
        /// </summary>
        private static void fCheckMeal(CheckContext pOContext)
        {
            Check.Group("Meal (UWEating.Eat: uw1 and uw2 obj/USEITEMS.C UseFood)");

            if (pOContext.Data != null && pOContext.Data.ObjectClassProperties != null)
                fMealOf(pOContext.Data, false);
            else
                fFail("meal: uw1", "no OBJECTS.DAT");

            if (pOContext.Uw2DataPath != null)
                fMealOf(new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), true);
            else
                Check.Pass("meal: uw2", "no second game here: skipped");
        }

        private static void fMealOf(DataImport pOData, bool pbUw2)
        {
            bool lbUw2 = pbUw2;
            UWFoodRows lORows = lbUw2 ? UWFoodUw2.Rows : UWFoodTable.Uw1;
            string lsGame = lbUw2 ? "uw2" : "uw1";

            // A thing with a line and no nutrition: said, eaten, hunger kept, and the second game's sound by the hunger.
            UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
            int liHunger = lOVitals.Hunger;
            Meal lOMeal = fEatOne(pOData, lOVitals, lORows, UWObjectIds.Candle, 0);

            fExpectInt(lsGame + " meal: the candle is eaten", (int)lOMeal.Outcome, (int)UWEating.OutcomeEnum.Eaten);
            Check.Str(lsGame + " meal: ... with its own line, hunger kept", lOMeal.Lines + " " + lOVitals.Hunger,
                (lbUw2 ? 0xF5 + 1 : UWFoodTable.EatenCandleMessage) + " " + liHunger);
            Check.Str(lsGame + " meal: ... and its sound", lOMeal.Sounds,
                lbUw2 ? (liHunger >= UWEating.FullHungerFrom ? UWFoodUw2.FullSound : liHunger > UWEating.FedHungerAbove ? UWFoodUw2.FedSound
                    : UWFoodUw2.HungrySound).ToString() : "");

            // Plain food: the table's nutrition, and the taste from (quality + rand() * 20 / 0x8000) / 16.
            int liFood = -1;
            int liDrink = -1;

            for (int liId = 0xB0; liId <= 0xBF; liId++)
            {
                if (lORows.TryGet(liId, out _))
                    continue;

                int liNutrition = pOData.ObjectClassProperties.GetFoodNutrition(liId);

                if (liFood < 0 && liNutrition > 0 && liNutrition != UWEating.NoNutrition)
                    liFood = liId;
            }

            for (int liId = 0xB0; liId <= 0xBF; liId++)
            {
                int liNutrition = pOData.ObjectClassProperties.GetFoodNutrition(liId);

                if (liDrink < 0 && liNutrition < UWEating.WeakestDrink && liNutrition > UWEating.NoDrink
                    && (!lORows.TryGet(liId, out UWFoodTable.Row lORow) || lORow.Effect == UWFoodTable.Effect.None))
                    liDrink = liId;
            }

            fExpectBool(lsGame + " meal: the table has plain food and a drink", liFood > 0 && liDrink > 0, true);

            if (liFood < 0 || liDrink < 0)
                return;

            const int Seed = 1234;
            const int Quality = 40;

            UWRandom.UseSeed(Seed);
            int liRoll = (int)((long)UWRandom.Next(UWOriginalRandom.Range) * UWEating.TasteRoll / UWOriginalRandom.Range);
            int liTaste = System.Math.Min(UWEating.LastTasteStep, (liRoll + Quality) >> 4);

            lOVitals = fWoundedVitals(new FakeVitalsHost());
            lOVitals.ChangeHunger(0x40 - lOVitals.Hunger);
            liHunger = lOVitals.Hunger;
            UWRandom.UseSeed(Seed);
            lOMeal = fEatOne(pOData, lOVitals, lORows, liFood, Quality);

            Check.Str(lsGame + " meal: plain food fills by the table and tastes by the roll",
                lOMeal.Outcome + " " + (lOVitals.Hunger - liHunger) + " " + lOMeal.Texts,
                UWEating.OutcomeEnum.Eaten + " " + pOData.ObjectClassProperties.GetFoodNutrition(liFood) + " "
                + UWItemMessages.Taste(pOData, liFood, liTaste, lORows.FirstTasteMessage));

            // Too full: the line, the piece stays, the hunger as it was.
            lOVitals.ChangeHunger(UWPlayerVitals.FullHunger - lOVitals.Hunger);
            liHunger = lOVitals.Hunger;
            lOMeal = fEatOne(pOData, lOVitals, lORows, liFood, Quality);

            Check.Str(lsGame + " meal: too full refuses", lOMeal.Outcome + " " + lOMeal.Lines + " " + lOVitals.Hunger,
                UWEating.OutcomeEnum.Refused + " " + lORows.TooFullMessage + " " + liHunger);

            // A drink: its line and the drunk level up by its strength; the second game's drink sound.
            lOVitals = fWoundedVitals(new FakeVitalsHost());
            lOMeal = fEatOne(pOData, lOVitals, lORows, liDrink, Quality);

            Check.Str(lsGame + " meal: a drink makes drunk", lOMeal.Outcome + " " + lOVitals.Intoxication,
                UWEating.OutcomeEnum.Eaten + " " + System.Math.Min(-pOData.ObjectClassProperties.GetFoodNutrition(liDrink), 0x3F));
            Check.Str(lsGame + " meal: ... with the drink's sound", lOMeal.Sounds.Split(' ')[0],
                lbUw2 ? UWFoodUw2.DrinkSound.ToString() : "");

            // No food: nothing said, nothing happened.
            lOMeal = fEatOne(pOData, lOVitals, lORows, 0x01, Quality);

            Check.Str(lsGame + " meal: a sword is no food", lOMeal.Outcome + "|" + lOMeal.Lines + "|" + lOMeal.Texts,
                UWEating.OutcomeEnum.NotFood + "||");

            if (!lbUw2)
            {
                lOMeal = fEatOne(pOData, lOVitals, lORows, UWFoodTable.WineObjectId, Quality);

                Check.Str("uw1 meal: the wine bottle cannot be opened", lOMeal.Outcome + " " + lOMeal.Lines,
                    UWEating.OutcomeEnum.Refused + " " + UWFoodTable.WineBottleMessage);
            }
            else
            {
                lOVitals = fWoundedVitals(new FakeVitalsHost());
                liHunger = lOVitals.Hunger;
                lOMeal = fEatOne(pOData, lOVitals, lORows, UWCarriedSpellRulesUw2.FirstPotion, Quality);

                Check.Str("uw2 meal: a potion is quaffed, no hunger, the drink's sound",
                    lOMeal.Outcome + " " + lOMeal.Lines + " " + (lOVitals.Hunger - liHunger) + " " + lOMeal.Sounds,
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

        private static Meal fEatOne(DataImport pOData, UWPlayerVitals pOVitals, UWFoodRows pORows, int piId, int piQuality)
        {
            Meal lOMeal = new Meal();
            List<string> lOLines = new List<string>();
            List<string> lOTexts = new List<string>();
            List<string> lOSounds = new List<string>();
            UWObject lOFood = new UWObject((ushort)piId) { Quality = (ushort)piQuality };

            lOMeal.Outcome = UWEating.Eat(lOFood, pOData, pOVitals, pORows, piLine => lOLines.Add(piLine.ToString()), lOTexts.Add,
                null, piSound => lOSounds.Add(piSound.ToString()));
            lOMeal.Lines = string.Join(" ", lOLines);
            lOMeal.Texts = string.Join(" ", lOTexts);
            lOMeal.Sounds = string.Join(" ", lOSounds);

            return lOMeal;
        }
    }
}
