#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A WORLD WITH A PRESENTATION OF ITS OWN: everything goes to the
    /// world inside, only the presentation is the one handed in - the night's lines to the
    /// scroll the sleep was given, a trap firing's or a cast's lines to its own channel or the
    /// silent scope. This is how the call state of one firing, one cast or one night travels with
    /// the world without the long-lived world keeping it.
    /// </summary>
    public sealed class UWScopedWorld : IUWWorld
    {
        private readonly IUWWorld _inner;

        private readonly IUWPresentation _presentation;

        /// <summary>inner with presentation; inner itself when the presentation is its
        /// own.</summary>
        [return: NotNullIfNotNull("inner")]
        public static IUWWorld? With(IUWWorld? inner, IUWPresentation presentation)
        {
            if (inner == null || ReferenceEquals(inner.Presentation, presentation))
                return inner;

            return new UWScopedWorld(inner, presentation);
        }

        private UWScopedWorld(IUWWorld inner, IUWPresentation presentation)
        {
            _inner = inner is UWScopedWorld scoped ? scoped._inner : inner;
            _presentation = presentation;
        }

        public DataImport? Data => _inner.Data;

        public UWGameSession Session => _inner.Session;

        public UWLevel? Level => _inner.Level;

        public int LevelIndex => _inner.LevelIndex;

        public int LevelCount => _inner.LevelCount;

        public UWTileQueries Tiles => _inner.Tiles;

        public IUWPresentation Presentation => _presentation;

        public IUWPlayerAvatar Player => _inner.Player;

        public IUWDoors Doors => _inner.Doors;

        public IUWWorldObjects Objects => _inner.Objects;

        public IUWWorldCreatures Creatures => _inner.Creatures;

        public IUWWorldBlows Blows => _inner.Blows;

        public bool Travel(UWTravelTarget target)
        {
            return _inner.Travel(target);
        }
    }
}
