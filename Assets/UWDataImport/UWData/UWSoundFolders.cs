using System.Runtime.CompilerServices;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
	/// <summary>
	/// THE SOUND FOLDER OF A GAME'S DATA (cleanup plan 2, phase C step 7): UWGameData held it as its Sound until then,
	/// which tied the rules' data to the sound chain. Now the sound side keeps it beside the data: made on the first
	/// question from the data's folder and game, and kept as long as the data lives.
	/// </summary>
	public static class UWSoundFolders
	{
		private static readonly ConditionalWeakTable<UWGameData, UWSound> msFolders = new ConditionalWeakTable<UWGameData, UWSound>();

		/// <summary>The sound folder of the data; null without data.</summary>
		public static UWSound Of(UWGameData pOData)
		{
			if (pOData == null)
				return null;

			return msFolders.GetValue(pOData, pOKey => new UWSound(pOKey.DataPath, pOKey.Profile.Game));
		}

		/// <summary>The sound folder of the facade's data; null without.</summary>
		public static UWSound Of(DataImport pOData)
		{
			return pOData != null ? Of(pOData.GameData) : null;
		}
	}
}
