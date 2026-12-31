using System.Collections.Generic;
using UWDataImport.Install;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// WHAT THE GAME WINDOW'S SEARCH FOUND (GitHub issue 49): the installations of a game among its common folders, searched on
    /// request (UWSetupMenu). ONE FOR THE PROGRAM (UWSceneObjects.FoundInstallations): the find is kept for the run, so that no
    /// drive is searched twice for the same folders.
    /// </summary>
    public sealed class UWFoundInstallations
    {
        /// <summary>The game and the folders chosen that were searched for (UWSetupMenu.InstallationKey), null before a search.
        /// </summary>
        public string SearchedFor { get; set; }

        /// <summary>What the last search found, null before one.</summary>
        public List<UWInstallations.Installation> Found { get; set; }

        /// <summary>How often a search ran in this run - the smoke run checks that opening the window does not start one.</summary>
        public int Searches { get; set; }
    }
}
