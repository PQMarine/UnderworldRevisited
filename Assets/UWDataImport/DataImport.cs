#nullable enable

using UWDataImport.UWData;

namespace UWDataImport
{
    /// <summary>
    /// The data folder and the game loaded from it: the part that does not depend on a save game is UWGameData
    /// (GameData), the game itself a UWGameSession (Session) that UWSaveCodec loads and saves. Callers ask the two
    /// directly; this keeps the pair and loads a new session for every start (LoadGame).
    /// </summary>
    public class DataImport
    {
        /// <summary>The installation's data, read once (see UWGameData).</summary>
        public UWGameData GameData { get; private set; }

        /// <summary>The game loaded last (LoadGame): world, character, conversation memory. A new
        /// one with every LoadGame, so nothing of the previous game survives in it.</summary>
        public UWGameSession Session { get; private set; }

        /// <summary>
        /// Loads the static game data and then the game state - either from the save game
        /// folder or, without one, the untouched world of the data folder. From a save game
        /// only the changeable part comes (LEV.ARK, PLAYER.DAT, BGLOBALS.DAT, see LoadGame);
        /// everything else (textures, strings, tables) stays with the data folder. Diagnostic
        /// tools use this; the game itself keeps one instance per data folder and calls LoadGame
        /// for every start (see UWLevelArt). gameTextFile: a game-text pack laid over the English
        /// strings (see UWGameData), null for none. profile: the game the data belongs to (the
        /// scene's start names the running game). previous: the session the new one
        /// replaces (UWSaveCodec.Load), null for none. program: the program run its games are played in; a tool or a check
        /// leaves it out and has one of its own.
        /// </summary>
        public DataImport(string path, string? savegamePath, string? gameTextFile, IUWGameProfile profile, UWGameSession? previous = null,
            UWProgramRun? program = null)
        {
            GameData = new UWGameData(path, gameTextFile, profile);
            Session = Load(savegamePath, previous, program);
        }

        /// <summary>
        /// (Re)loads everything that belongs to one game: world (LEV.ARK with automaps and map
        /// notes), character (PLAYER.DAT) and conversation memory (BGLOBALS.DAT), into a new
        /// session (UWSaveCodec.Load). Null or an invalid folder means the data folder, i.e. a fresh
        /// world. Everything else - textures, strings, tables, fonts, sound - stays as loaded, which
        /// is what makes starting a game from the main menu cheap.
        /// </summary>
        public void LoadGame(string? savegamePath)
        {
            Session = Load(savegamePath, Session, Session.Program);
        }

        private UWGameSession Load(string? savegamePath, UWGameSession? previous, UWProgramRun? program)
        {
            UWGameSession session = UWSaveCodec.Load(GameData, savegamePath, previous, program);
            session.World.Data = this;

            return session;
        }
    }
}
