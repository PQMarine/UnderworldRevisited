namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF THE SOUND WHERE THE GAMES PART (cleanup plan 2 phase B step 5, 2026-11-28). Until then a game test in
	/// UWAudioService (fRemapUw2). Step 6's music director is its own interface.
	/// </summary>
	public interface IUWSoundVariant
	{
		/// <summary>The effect a play_effect number plays: itself on the first game; on the second its aliases, 0x5A as
		/// effect 1 and 0x5B as effect 2 (uw2 SOUND.C:1095; UWSoundsDat.AliasOfFirst, AliasOfSecond).</summary>
		int PlayedEffect(int piEffect);

		/// <summary>The sound of a portcullis come to rest down: the first game's door sound (UWSoundEffectId.DoorShut), the
		/// second game's own (UWSoundEffectId.PortcullisShutUw2); PortcullisMover; per-game ifs I2, 2026-12-17.</summary>
		int PortcullisShutSound { get; }
	}

	/// <summary>The first game's sound steps: no aliases.</summary>
	public sealed class UWSoundVariantUw1 : IUWSoundVariant
	{
		public int PlayedEffect(int piEffect)
		{
			return piEffect;
		}

		public int PortcullisShutSound => UWSoundEffectId.DoorShut;
	}

	/// <summary>The second game's sound steps (UW2 plan phase 5 part B).</summary>
	public sealed class UWSoundVariantUw2 : IUWSoundVariant
	{
		/// <summary>On the speech card the aliases play as notes, which ours does not tell apart.</summary>
		public int PlayedEffect(int piEffect)
		{
			return piEffect == UWSoundsDat.AliasOfFirst ? 1 : piEffect == UWSoundsDat.AliasOfSecond ? 2 : piEffect;
		}

		public int PortcullisShutSound => UWSoundEffectId.PortcullisShutUw2;
	}
}
