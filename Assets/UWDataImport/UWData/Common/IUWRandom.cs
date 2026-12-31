#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>A source of random numbers for the rules: the session's (UWSessionRandom) or a test's.</summary>
    public interface IUWRandom
    {
        /// <summary>0 up to (excluding) maxExclusive.</summary>
        int Next(int maxExclusive);

        /// <summary>min up to (excluding) maxExclusive.</summary>
        int Next(int min, int maxExclusive);
    }
}
