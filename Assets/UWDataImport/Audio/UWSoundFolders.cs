#nullable enable

using System.Runtime.CompilerServices;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
    /// <summary>
    /// THE SOUND FOLDER OF A GAME'S DATA: kept on the sound side, beside the data, so the rules' data is not tied to the
    /// sound chain. Made on the first question from the data's folder and game, and kept as long as the data lives.
    /// </summary>
    public static class UWSoundFolders
    {
        private static readonly ConditionalWeakTable<UWGameData, UWSound> s_folders = new ConditionalWeakTable<UWGameData, UWSound>();

        /// <summary>The sound folder of the data; null without data.</summary>
        public static UWSound? Of(UWGameData data)
        {
            if (data == null)
                return null;

            return s_folders.GetValue(data, key => new UWSound(key.DataPath, key.Profile.Game));
        }
    }
}
