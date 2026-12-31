#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MEAL, ONE ROUTINE FOR BOTH GAMES: both games' UseFood (uw1 and uw2 obj/USEITEMS.C, the first game's
    /// Eat_seg040_F0E) are the same routine with their own ids and lines - UWFoodRows holds those, the first game's
    /// UWFoodTable.Uw1, the second's UWFoodUw2.Rows.
    ///
    /// THE NUTRITION is the comestibles' byte in the OBJECTS.DAT table (class 0xB0-0xBF), or a row's own; 0xFF is none.
    /// A thing with neither a nutrition nor a row's line is no food. The mushroom works before anything else.
    ///
    /// POSITIVE: player_eat - if it will not fit, "You are too full to eat that now." and the piece stays. Then the
    /// meal's sound (the second game's: a potion the drink's, food by the hunger after it), the row's line, or for plain
    /// food "That ..." with a taste from (quality + rand() * 20 / 0x8000) / 16, at most the fifth. The toadstool poisons
    /// after that (the first game's only).
    ///
    /// ZERO OR NEGATIVE: below zero the drink's sound, the line, and between -2 and -126 the drink: the drunk level up,
    /// a Strength check against it (UWPlayerNeeds.Drink) - passing out sleeps and wakes unsteady, a critical success
    /// heals a little.
    ///
    /// What follows the meal is the caller's, as the two games differ there: the spell in the meal and its traps, the
    /// piece used up, the second game's leftovers and its dream plant.
    /// </summary>
    public sealed class UWEating
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.Eating).</summary>
        public UWEating(UWGameSession session)
        {
            _session = session;
        }

        public enum OutcomeEnum
        {
            /// <summary>Not a thing the meal knows: nothing said, nothing happened.</summary>
            NotFood,

            /// <summary>Too full, or the first game's wine bottle that cannot be opened: its line, the piece stays.</summary>
            Refused,

            Eaten
        }

        /// <summary>No table value - the original's 0xFF.</summary>
        public const int NoNutrition = 0xFF;

        /// <summary>0xB0-0xBF: (id &gt;&gt; 4) is 0xB.</summary>
        public const int ComestiblesClass = 0xB;

        /// <summary>The last of the five taste steps (UWItemMessages.Taste).</summary>
        public const int LastTasteStep = 4;

        /// <summary>The taste roll is rand() * 20 / 0x8000, so 0 to 19.</summary>
        public const int TasteRoll = 20;

        /// <summary>The drink's limits: only a stronger drink than -1 makes drunk, -0x7F (the potions) is no drink.</summary>
        public const int WeakestDrink = -1;

        public const int NoDrink = -0x7F;

        /// <summary>The second game's sound for food by the hunger after the meal: full from 0xC0, fed above 0x5A.</summary>
        public const int FullHungerFrom = 0xC0;

        public const int FedHungerAbove = 0x5A;

        /// <summary>The mushroom's intelligence check is made against this value.</summary>
        public const int MushroomDifficulty = 0x14;

        /// <summary>
        /// The meal. sayLine takes a line of string block 1 (our numbering), sayText a composed one ("That fish tasted
        /// great."), passOut the sleep when the drink wins; sound may be null.
        /// </summary>
        public OutcomeEnum Eat(UWObject food, DataImport? data, UWPlayerVitals vitals, UWFoodRows rows,
            Action<int> sayLine, Action<string> sayText, Action passOut, Action<int>? sound)
        {
            int id = food.ID;
            int nutrition = data != null && (id >> 4) == ComestiblesClass ? data.GameData.ObjectClassProperties.GetFoodNutrition(id) : NoNutrition;
            int line = 0;
            UWFoodTable.Effect effect = UWFoodTable.Effect.None;

            if (rows.TryGet(id, out UWFoodTable.Row row))
            {
                effect = row.Effect;

                if (effect == UWFoodTable.Effect.SealedBottle)
                {
                    sayLine(row.Message);

                    return OutcomeEnum.Refused;
                }

                if (effect == UWFoodTable.Effect.Mushroom)
                    MushroomEffects(vitals);

                line = row.Message;

                if (row.HasOwnNutrition)
                    nutrition = row.Nutrition;
            }

            if (nutrition == NoNutrition && line == 0)
                return OutcomeEnum.NotFood;

            UWFoodRows.Sounds sounds = rows.MealSounds;

            if (nutrition > 0)
            {
                if (nutrition != NoNutrition && !vitals.Needs.ChangeHunger(nutrition))
                {
                    sayLine(rows.TooFullMessage);

                    return OutcomeEnum.Refused;
                }

                Play(sound, effect == UWFoodTable.Effect.Potion ? sounds.Drink
                    : vitals.Needs.Hunger >= FullHungerFrom ? sounds.Full
                    : vitals.Needs.Hunger > FedHungerAbove ? sounds.Fed
                    : sounds.Hungry);

                if (line != 0)
                {
                    sayLine(line);
                }
                else
                {
                    int roll = (int)((long)_session.Random.Next(UWOriginalRandom.Range) * TasteRoll / UWOriginalRandom.Range);
                    int taste = Math.Min(LastTasteStep, (roll + (food.Quality & 0x3F)) >> 4);

                    sayText(_session.Texts.Items.Taste(id, taste, rows.FirstTasteMessage));
                }

                if (effect == UWFoodTable.Effect.Toadstool)
                    vitals.PoisonFromToadstool();

                return OutcomeEnum.Eaten;
            }

            if (nutrition < 0)
                Play(sound, sounds.Drink);

            sayLine(line);

            if (nutrition < WeakestDrink && nutrition > NoDrink)
                Drink(vitals, -nutrition, rows, sayLine, passOut);

            return OutcomeEnum.Eaten;
        }

        private static void Play(Action<int>? playSound, int sound)
        {
            if (playSound != null && sound >= 0)
                playSound(sound);
        }

        /// <summary>
        /// The mushroom's effects before its line: MANA when a check of Intelligence against 0x14 does not come out plain
        /// zero - a critical failure counts too - of 0 to 2 points (RNG * 3 / 0x8000, handed to the change routine as a
        /// negative, which adds it as it is), and one step of HALLUCINATION up to three.
        ///
        /// WHAT IS SEEN meanwhile is UWHallucinationState (one of three effects, rolled once; the palette one is built).
        /// The counter runs along in the save.
        /// </summary>
        public void MushroomEffects(UWPlayerVitals vitals)
        {
            if ((int)_session.SkillCheck.Check(vitals.Skills.Intelligence, MushroomDifficulty) != 0)
                vitals.AddMana(_session.Random.Next(3));

            vitals.Needs.AddHallucination();
        }

        /// <summary>
        /// A drink that makes drunk (port, ale, wine) - see UWPlayerNeeds.Drink. Passing out: "As the alcohol hits you,
        /// you stumble and collapse into sleep.", the sleep, and whoever wakes "You wake feeling somewhat unstable but
        /// better." with the view shaking.
        /// </summary>
        private void Drink(UWPlayerVitals vitals, int strength, UWFoodRows rows, Action<int> sayLine, Action passOut)
        {
            UWPlayerNeeds.DrinkResult result = vitals.Needs.Drink(strength);

            if (result == UWPlayerNeeds.DrinkResult.Refreshing)
                sayLine(rows.RefreshingDrinkMessage);

            if (result != UWPlayerNeeds.DrinkResult.PassedOut)
                return;

            sayLine(rows.PassOutMessage);

            if (passOut != null)
                passOut();

            if (vitals.CurrentHP > 0)
            {
                sayLine(rows.WakeUnsteadyMessage);
                vitals.Needs.ShakeAfterPassingOut();
            }
        }
    }
}
