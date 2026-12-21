using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE MEAL, ONE ROUTINE FOR BOTH GAMES (twins Z3, 2026-12-16): both games' UseFood (uw1 and uw2 obj/USEITEMS.C, the
	/// first game's Eat_seg040_F0E) are the same routine with their own ids and lines - UWFoodRows holds those, the
	/// first game's UWFoodTable.Uw1, the second's UWFoodUw2.Rows. Until then each game had its copy (UWItemUse's
	/// fEatLikeOriginal and fDrink, UWFoodUw2.Eat and fDrink).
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
	/// a Strength check against it (UWPlayerVitals.Drink) - passing out sleeps and wakes unsteady, a critical success
	/// heals a little.
	///
	/// What follows the meal is the caller's, as the two games differ there: the spell in the meal and its traps, the
	/// piece used up, the second game's leftovers and its dream plant.
	/// </summary>
	public static class UWEating
	{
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
		/// The meal. pfSayLine takes a line of string block 1 (our numbering), pfSayText a composed one ("That fish tasted
		/// great."), pfPassOut the sleep when the drink wins; pfSound may be null.
		/// </summary>
		public static OutcomeEnum Eat(UWObject pOFood, DataImport pOData, UWPlayerVitals pOVitals, UWFoodRows pORows,
			Action<int> pfSayLine, Action<string> pfSayText, Action pfPassOut, Action<int> pfSound)
		{
			int liId = pOFood.ID;
			int liNutrition = (liId >> 4) == ComestiblesClass ? pOData.ObjectClassProperties.GetFoodNutrition(liId) : NoNutrition;
			int liLine = 0;
			UWFoodTable.Effect leEffect = UWFoodTable.Effect.None;

			if (pORows.TryGet(liId, out UWFoodTable.Row lORow))
			{
				leEffect = lORow.Effect;

				if (leEffect == UWFoodTable.Effect.SealedBottle)
				{
					pfSayLine(lORow.Message);

					return OutcomeEnum.Refused;
				}

				if (leEffect == UWFoodTable.Effect.Mushroom)
					MushroomEffects(pOVitals);

				liLine = lORow.Message;

				if (lORow.HasOwnNutrition)
					liNutrition = lORow.Nutrition;
			}

			if (liNutrition == NoNutrition && liLine == 0)
				return OutcomeEnum.NotFood;

			UWFoodRows.Sounds lOSounds = pORows.MealSounds;

			if (liNutrition > 0)
			{
				if (liNutrition != NoNutrition && !pOVitals.ChangeHunger(liNutrition))
				{
					pfSayLine(pORows.TooFullMessage);

					return OutcomeEnum.Refused;
				}

				fPlay(pfSound, leEffect == UWFoodTable.Effect.Potion ? lOSounds.Drink
					: pOVitals.Hunger >= FullHungerFrom ? lOSounds.Full
					: pOVitals.Hunger > FedHungerAbove ? lOSounds.Fed
					: lOSounds.Hungry);

				if (liLine != 0)
				{
					pfSayLine(liLine);
				}
				else
				{
					int liRoll = (int)((long)UWRandom.Next(UWOriginalRandom.Range) * TasteRoll / UWOriginalRandom.Range);
					int liTaste = Math.Min(LastTasteStep, (liRoll + (pOFood.Quality & 0x3F)) >> 4);

					pfSayText(UWItemMessages.Taste(pOData, liId, liTaste, pORows.FirstTasteMessage));
				}

				if (leEffect == UWFoodTable.Effect.Toadstool)
					pOVitals.PoisonFromToadstool();

				return OutcomeEnum.Eaten;
			}

			if (liNutrition < 0)
				fPlay(pfSound, lOSounds.Drink);

			pfSayLine(liLine);

			if (liNutrition < WeakestDrink && liNutrition > NoDrink)
				fDrink(pOVitals, -liNutrition, pORows, pfSayLine, pfPassOut);

			return OutcomeEnum.Eaten;
		}

		private static void fPlay(Action<int> pfSound, int piSound)
		{
			if (pfSound != null && piSound >= 0)
				pfSound(piSound);
		}

		/// <summary>
		/// The mushroom's effects before its line: MANA when a check of Intelligence against 0x14 does not come out plain
		/// zero - a critical failure counts too - of 0 to 2 points (RNG * 3 / 0x8000, handed to the change routine as a
		/// negative, which adds it as it is), and one step of HALLUCINATION up to three.
		///
		/// WHAT IS SEEN meanwhile is UWHallucinationState (one of three effects, rolled once; the palette one is built).
		/// The counter runs along in the save.
		/// </summary>
		public static void MushroomEffects(UWPlayerVitals pOVitals)
		{
			if ((int)UWSkillCheck.Check(pOVitals.Intelligence, MushroomDifficulty) != 0)
				pOVitals.AddMana(UWRandom.Next(3));

			pOVitals.AddHallucination();
		}

		/// <summary>
		/// A drink that makes drunk (port, ale, wine) - see UWPlayerVitals.Drink. Passing out: "As the alcohol hits you,
		/// you stumble and collapse into sleep.", the sleep, and whoever wakes "You wake feeling somewhat unstable but
		/// better." with the view shaking.
		/// </summary>
		private static void fDrink(UWPlayerVitals pOVitals, int piStrength, UWFoodRows pORows, Action<int> pfSayLine, Action pfPassOut)
		{
			UWPlayerVitals.DrinkResult leResult = pOVitals.Drink(piStrength);

			if (leResult == UWPlayerVitals.DrinkResult.Refreshing)
				pfSayLine(pORows.RefreshingDrinkMessage);

			if (leResult != UWPlayerVitals.DrinkResult.PassedOut)
				return;

			pfSayLine(pORows.PassOutMessage);

			if (pfPassOut != null)
				pfPassOut();

			if (pOVitals.CurrentHP > 0)
			{
				pfSayLine(pORows.WakeUnsteadyMessage);
				pOVitals.ShakeAfterPassingOut();
			}
		}
	}
}
