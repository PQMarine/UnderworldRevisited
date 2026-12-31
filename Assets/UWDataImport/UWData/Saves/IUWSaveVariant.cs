#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S OWN PART OF A SAVE: what a load reads beside the levels' common frame, what refuses a save, what a save
    /// writes after the world's state is in the level data, and how a game starts. The first game's PLAYER.DAT is
    /// its record with the moment of the vitals and the inventory written into it (UWSavegameStore); the second game's is a
    /// record of 0x37D bytes written by UWSaveCodec.
    /// </summary>
    public interface IUWSaveVariant
    {
        /// <summary>The levels and the character from the folder (a save's, or the data folder for a fresh world) into the
        /// new session.</summary>
        void Load(UWGameSession session, UWGameData data, string folder);

        /// <summary>Why a save into target cannot be written, null when it can.</summary>
        string? Refusal(string target);

        /// <summary>The save itself, the world's runtime state already captured into the level data. Null when it went
        /// well, else what failed.</summary>
        string? Write(UWGameSession session, DataImport data, string target, UWSaveSpot spot, bool soundEnabled,
            bool musicEnabled, string description);

        /// <summary>The session's game starts, from its save or its new character (UWSessionStart). False when the level is
        /// missing.</summary>
        bool Start(UWGameSession session, DataImport data);
    }

    /// <summary>
    /// WHAT A GAME SAYS ABOUT SAVING AND RESTORING: the sentences' places in its block 1 (our numbering, one above the
    /// program's), and the two things the originals do differently.
    /// </summary>
    public sealed class UWSaveFacts
    {
        public UWSaveFacts(int betweenWorldsMessage, int partwayMessage, int noSaveMessage, int restoredMessage, int failedMessage, int succeededMessage, int abortedMessage, int restoringMessage, string emptyDescription, bool noSaveStandsAlone)
        {
            BetweenWorldsMessage = betweenWorldsMessage;
            PartwayMessage = partwayMessage;
            NoSaveMessage = noSaveMessage;
            RestoredMessage = restoredMessage;
            FailedMessage = failedMessage;
            SucceededMessage = succeededMessage;
            AbortedMessage = abortedMessage;
            RestoringMessage = restoringMessage;
            EmptyDescription = emptyDescription;
            NoSaveStandsAlone = noSaveStandsAlone;
        }

        /// <summary>Both originals fill the line up while they read; ours has read by then, so the dots are there at
        /// once.</summary>
        private const string ProgressDots = "............";

        /// <summary>The longest description both originals take (wdialog's 0x1E).</summary>
        public const int DescriptionLength = 0x1E;

        /// <summary>"Impossible, you are between worlds." - check_save on level 9; -1 for the second game, which saves on every
        /// level.</summary>
        public int BetweenWorldsMessage { get; }

        /// <summary>"You cannot select options partway through an action."</summary>
        public int PartwayMessage { get; }

        /// <summary>"No save game there."</summary>
        public int NoSaveMessage { get; }

        /// <summary>"Restore Game Complete."</summary>
        public int RestoredMessage { get; }

        /// <summary>"Save Game Failed."</summary>
        public int FailedMessage { get; }

        /// <summary>"Save Game Succeeded."</summary>
        public int SucceededMessage { get; }

        /// <summary>Escape at the description: "Save Game Aborted."; the first game calls it failed.</summary>
        public int AbortedMessage { get; }

        /// <summary>"Restoring Game "</summary>
        public int RestoringMessage { get; }

        /// <summary>What an empty description becomes: a space in the second game (uw2 game/GAMEWRAP.C SaveGame).</summary>
        public string EmptyDescription { get; }

        /// <summary>"No save game there." stands alone in the scroll: DoSaveRest clears it first in the second game, in the
        /// first the line comes below the list.</summary>
        public bool NoSaveStandsAlone { get; }

        /// <summary>The line after a restore: "Restoring Game", the dots, "Restore Game Complete.".</summary>
        public string RestoredLine(UWGameTexts texts)
        {
            return texts.General(RestoringMessage) + ProgressDots + texts.General(RestoredMessage);
        }
    }

    /// <summary>Where the save puts the player: the level and the place in the original's units.</summary>
    public readonly struct UWSaveSpot
    {
        public UWSaveSpot(int level, int x, int y, int z, int heading)
        {
            Level = level;
            X = x;
            Y = y;
            Z = z;
            Heading = heading;
        }

        public int Level { get; }

        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public int Heading { get; }
    }
}
