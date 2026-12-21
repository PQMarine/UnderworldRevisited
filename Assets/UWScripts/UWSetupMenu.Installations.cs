using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.Install;
using UWDataImport.UWData;
using Kind = UWDataImport.UWData.UWSetupRow.KindEnum;

/// <summary>
/// THE INSTALLATIONS IN THE GAME WINDOW (2026-11-12, per user: "GOG Galaxy, Steam, EA App, Manual" and the save path the
/// port takes): for the running game the installations known (UWInstallations over the folders chosen and found), one row
/// each with its store and folder, the one in use lit; a press takes it, as the folder dialog did, and the scene starts
/// again. "Other folder..." opens that dialog; a folder of one's own in use stands in the list as Other. "Search for other
/// installations" looks in the running game's common folders (issue 49, second follow-up, 2026-12-05: until then the
/// window searched them itself when it first opened). Under it the save folder in use, with the installation's own
/// folder beneath where cloud_saves is read as DOSBox's overlay.
///
/// Nothing found at the start means the first-run screen, which has only the folder dialog. The list is made when the
/// page is built; what is in use and the save line are worked out once per opening of the window and after the save
/// folder row changed (mbInstallationAsked).
/// </summary>
public partial class UWSetupMenu
{

    private List<UWInstallations.Installation> mOInstallations = new List<UWInstallations.Installation>();

    /// <summary>
    /// Whether the save folder in use was worked out for this opening of the window. ONCE PER OPENING and after the save
    /// folder row changed (2026-12-05, file accesses reviewed per user): until then it was worked out again every second
    /// while the window showed - a few files of the installation each time, the slots' and SAVE0's times, the DOSBox
    /// configuration. Nothing else in the window changes it; the original saving beside the open window shows when the
    /// program gets the focus back (UWSetupMenu.OnApplicationFocus).
    /// </summary>
    private bool mbInstallationAsked;

    private string msSavesInUse;

    private string msInstallationInUse;

    /// <summary>
    /// HOW LONG THE GAME WINDOW TOOK TO SHOW (2026-12-06, per user: without the second game's installation the window
    /// took a while to open, and the log said nothing of it): from the click to its first drawing, with the parts that
    /// touch files - the page built (the installations among it), the save folder worked out. One line per opening;
    /// a part not done in this opening (the page kept from an earlier one) shows as "kept".
    /// </summary>
    private System.Diagnostics.Stopwatch mOGameWindowWatch;

    private double mdGamePageMs = -1d;

    private double mdInstallationsMs = -1d;

    private double mdSavesAskMs = -1d;

    private void fStartGameWindowWatch()
    {
        mOGameWindowWatch = System.Diagnostics.Stopwatch.StartNew();
        mdGamePageMs = -1d;
        mdInstallationsMs = -1d;
        mdSavesAskMs = -1d;
    }

    /// <summary>The line, at the window's first repaint after it opened.</summary>
    private void fReportGameWindowWatch()
    {
        if (mOGameWindowWatch == null || Event.current == null || Event.current.type != EventType.Repaint)
            return;

        double ldTotal = mOGameWindowWatch.Elapsed.TotalMilliseconds;

        mOGameWindowWatch = null;
        Debug.Log("[Setup] Game window shown in " + fMs(ldTotal) + " (page " + fMs(mdGamePageMs) + ", installations "
            + fMs(mdInstallationsMs) + ", save folder " + fMs(mdSavesAskMs) + ")");
    }

    private static string fMs(double pdMs)
    {
        return pdMs < 0d ? "kept" : pdMs.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms";
    }

    /// <summary>
    /// The installation the saves in use belong to (UWInstallations.InstallationOfSaves) - NONE FOR THE PORT'S OWN SAVE
    /// FOLDER (2026-12-06, test 344: a game without an installation of its own saves in UNDEROM1 or UNDEROM2 beside
    /// settings.json, UWSettings.OwnSaveFolder, and its parent, the user folder, stood in the list as an Other
    /// installation in use).
    /// </summary>
    private static string fInstallationOfSaves(string psSaves)
    {
        if (string.IsNullOrEmpty(psSaves)
            || UWInstallations.SameFolder(psSaves, UnderworldRevisited.UWSettings.OwnSaveFolder(UnderworldRevisited.UWSettings.Game)))
            return null;

        return UWInstallations.InstallationOfSaves(psSaves);
    }

    /// <summary>The rows: a heading, an item per installation, the folder in use when it is none of them, the button
    /// for another folder, the save line.</summary>
    private void fAddInstallationRows(UWSetupPage pOPage)
    {
        IUWGameProfile lOGame = UnderworldRevisited.UWSettings.Game;
        bool lbSecondGame = lOGame.Game == UWGame.Uw2;

        System.Diagnostics.Stopwatch lOWatch = System.Diagnostics.Stopwatch.StartNew();

        mOInstallations = fFoundInstallations(lOGame, lbSecondGame);
        mdInstallationsMs = lOWatch.Elapsed.TotalMilliseconds;
        mbInstallationAsked = false;

        List<string> lsFound = mOInstallations.ConvertAll(pOAt => pOAt.Store + " " + pOAt.Folder);

        Debug.Log("[Setup] Installations of " + lOGame.Game + ": " + (lsFound.Count == 0 ? "none" : string.Join(" | ", lsFound)));

        pOPage.Add(new UWSetupRow
        {
            Kind = Kind.Info, Id = "game.installation", Text = UWText.T("setup.game.installation"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f
        });

        foreach (UWInstallations.Installation lOInstallation in mOInstallations)
        {
            string lsFolder = lOInstallation.Folder;

            pOPage.Add(new UWSetupRow
            {
                Kind = Kind.Item, Id = "game.installation.item", Text = fStoreName(lOInstallation.Store) + " - " + lsFolder, Height = 26f, Advance = 28f,
                EnabledWhen = fFolderReachable, IsCurrent = () => UWInstallations.SameFolder(fInstallationInUse(), lsFolder),
                Press = () => fChooseInstallation(lsFolder, lbSecondGame)
            });
        }

        // A folder of one's own in use (the folder dialog's, an extracted DATA folder's): lit, not pressed.
        pOPage.Add(new UWSetupRow
        {
            Kind = Kind.Item, Id = "game.installation.own", Height = 26f, Advance = 28f,
            TextOf = () => fStoreName(UWInstallations.StoreEnum.Other) + " - " + fInstallationInUse(),
            VisibleWhen = () => fInstallationInUse() != null && UWInstallations.IndexOf(mOInstallations, fInstallationInUse()) < 0,
            IsCurrent = () => true, Press = () => { }
        });

        pOPage.Add(new UWSetupRow
        {
            Kind = Kind.Action, Id = "game.other_folder", Text = UWText.T("setup.game.other_folder"), Width = 200f, Height = 30f, Advance = 38f,
            EnabledWhen = fFolderReachable, Press = () => fOpenFolderDialog(lbSecondGame)
        });

        // THE SEARCH ON REQUEST (issue 49, second follow-up, 2026-12-05): gone once it ran in this run for these folders.
        string lsSearchKey = fInstallationKey(lOGame);

        // In the background since 2026-12-06 (UWBusy, per user): the button says it searches, the window stays usable.
        pOPage.Add(new UWSetupRow
        {
            Kind = Kind.Action, Id = "game.search_installations", Width = 300f, Height = 30f, Advance = 38f,
            TextOf = () => UWText.T(mOInstallationSearch != null ? "setup.game.searching" : "setup.game.search_installations"),
            EnabledWhen = () => mOInstallationSearch == null,
            VisibleWhen = () => msInstallationsSearchedFor != lsSearchKey, Press = () => fSearchInstallations(lOGame, lbSecondGame)
        });

        pOPage.Add(new UWSetupRow { Kind = Kind.Hint, Id = "game.saves", TextOf = fSavesLine, Advance = 10f });
    }

    /// <summary>
    /// The installations of the game WITHOUT A SEARCH (issue 49, second follow-up, 2026-12-05: after the first fix the
    /// window still searched the common folders on every drive the first time it opened in a run, those of the other game
    /// with them, and a sleeping hard disk froze the game for it). It shows what is known: the folders chosen, the one the
    /// start found the game in, the installation of the image in use and of the saves in use. The button under the list
    /// searches the running game's folders on request (fSearchInstallations); its find is kept for the run.
    /// </summary>
    private List<UWInstallations.Installation> fFoundInstallations(IUWGameProfile pOGame, bool pbSecondGame)
    {
        if (msInstallationsSearchedFor == fInstallationKey(pOGame) && mOInstallationsSearched != null)
            return new List<UWInstallations.Installation>(mOInstallationsSearched);

        return UWInstallations.Find(pOGame, fKnownInstallationFolders(pbSecondGame));
    }

    /// <summary>The game and the folders chosen: another choice means another search.</summary>
    private static string fInstallationKey(IUWGameProfile pOGame)
    {
        return pOGame.Game + "|" + UWUserSettings.GogInstallPath + "|" + UWUserSettings.GogInstallPathUw2;
    }

    /// <summary>The Game window's button: the running game's installations among its common folders, once per run.</summary>
    private void fSearchInstallations(IUWGameProfile pOGame, bool pbSecondGame)
    {
        if (mOInstallationSearch != null)
            return;

        InstallationSearches++;
        // ON A WORKER THREAD (2026-12-06, UWBusy, per user: the folder search needs an indicator): the common folders on
        // every drive, a sleeping one with them. The main thread's values first; the find is taken in the window's draw
        // (fTakeInstallationSearch).
        UWBusy.WarmUp();
        msInstallationSearchKey = fInstallationKey(pOGame);
        meInstallationSearchGame = pOGame.Game;
        mOInstallationSearch = System.Threading.Tasks.Task.Run(() => UWInstallations.Find(pOGame, fInstallationFolders(pOGame, pbSecondGame)));
    }

    /// <summary>The search under way on its worker, null where none runs.</summary>
    private System.Threading.Tasks.Task<List<UWInstallations.Installation>> mOInstallationSearch;

    private string msInstallationSearchKey;

    private UWGame meInstallationSearchGame;

    /// <summary>The worker's find once it is there (the Game window's draw, main thread): kept for the run, the page built
    /// anew with it.</summary>
    private void fTakeInstallationSearch()
    {
        if (mOInstallationSearch == null || !mOInstallationSearch.IsCompleted)
            return;

        System.Threading.Tasks.Task<List<UWInstallations.Installation>> lOSearch = mOInstallationSearch;

        mOInstallationSearch = null;

        if (lOSearch.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && lOSearch.Result != null)
        {
            mOInstallationsSearched = lOSearch.Result;
        }
        else
        {
            if (lOSearch.Exception != null)
                Debug.LogException(lOSearch.Exception);

            mOInstallationsSearched = new List<UWInstallations.Installation>();
        }

        msInstallationsSearchedFor = msInstallationSearchKey;

        Debug.Log("[Setup] Searched for installations of " + meInstallationSearchGame + ": " + mOInstallationsSearched.Count + " found");

        // Built anew when next drawn, with the find; the pass under way draws the page it began with.
        mOGamePage = null;
    }

    /// <summary>How often the Game window searched for installations in this run - the smoke run checks that opening
    /// it does not (issue 49).</summary>
    public static int InstallationSearches { get; private set; }

    private static string msInstallationsSearchedFor;

    private static List<UWInstallations.Installation> mOInstallationsSearched;

    /// <summary>What is known without a search, the running game's own folder first.</summary>
    private List<string> fKnownInstallationFolders(bool pbSecondGame)
    {
        List<string> lOFolders = fChosenFolders(pbSecondGame);

        if (!string.IsNullOrEmpty(UWUserSettings.FoundInstallPath))
            lOFolders.Add(UWUserSettings.FoundInstallPath);

        string lsImage = UnderworldRevisited.UWSettings.GogImagePath;

        if (!string.IsNullOrEmpty(lsImage))
            lOFolders.Add(System.IO.Path.GetDirectoryName(lsImage));

        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;
        string lsSaves = lOSettings != null && !mbFirstRun ? lOSettings.SavegameRoot : null;
        string lsInstallation = fInstallationOfSaves(lsSaves);

        if (!string.IsNullOrEmpty(lsInstallation))
            lOFolders.Add(lsInstallation);

        return lOFolders;
    }

    /// <summary>Where the button looks: the folders the player chose, then the running game's common folders.</summary>
    private static List<string> fInstallationFolders(IUWGameProfile pOGame, bool pbSecondGame)
    {
        List<string> lOFolders = fChosenFolders(pbSecondGame);

        lOFolders.AddRange(UnderworldRevisited.UWSettings.GetCandidateGogPaths(pOGame));

        return lOFolders;
    }

    /// <summary>The folders the player chose, the running game's first.</summary>
    private static List<string> fChosenFolders(bool pbSecondGame)
    {
        List<string> lOFolders = new List<string>();

        if (pbSecondGame && !string.IsNullOrEmpty(UWUserSettings.GogInstallPathUw2))
            lOFolders.Add(UWUserSettings.GogInstallPathUw2);

        if (!string.IsNullOrEmpty(UWUserSettings.GogInstallPath))
            lOFolders.Add(UWUserSettings.GogInstallPath);

        return lOFolders;
    }

    private static string fStoreName(UWInstallations.StoreEnum peStore)
    {
        switch (peStore)
        {
            case UWInstallations.StoreEnum.Gog:
                return UWText.T("setup.game.store.gog");
            case UWInstallations.StoreEnum.Steam:
                return UWText.T("setup.game.store.steam");
            case UWInstallations.StoreEnum.EaApp:
                return UWText.T("setup.game.store.ea");
            default:
                return UWText.T("setup.game.store.other");
        }
    }

    /// <summary>The installation the running game's saves belong to, or null.</summary>
    private string fInstallationInUse()
    {
        fAskInstallationInUse();

        return msInstallationInUse;
    }

    /// <summary>"Saves: ..." for the save folder in use, with the installation's own beneath under cloud_saves.</summary>
    private string fSavesLine()
    {
        fAskInstallationInUse();

        if (string.IsNullOrEmpty(msSavesInUse))
            return UWText.T("setup.game.saves_none");

        string lsBeneath = UWGogInstall.OverlayBaseOf(msSavesInUse);

        return lsBeneath == null ? UWText.F("setup.game.saves", msSavesInUse) : UWText.F("setup.game.saves_overlay", msSavesInUse, lsBeneath);
    }

    private void fAskInstallationInUse()
    {
        if (mbInstallationAsked)
            return;

        mbInstallationAsked = true;

        System.Diagnostics.Stopwatch lOWatch = System.Diagnostics.Stopwatch.StartNew();
        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;

        // On the first-run screen nothing was loaded; asking would start the search and the extraction here.
        string lsSaves = lOSettings != null && !mbFirstRun ? lOSettings.SavegameRoot : null;

        if (lsSaves != msSavesInUse)
            Debug.Log("[Setup] Save folder in use: " + (lsSaves ?? "none"));

        msSavesInUse = lsSaves;
        msInstallationInUse = fInstallationOfSaves(msSavesInUse);
        mdSavesAskMs = lOWatch.Elapsed.TotalMilliseconds;
    }

    /// <summary>Takes an installation for the running game, as the folder dialog does: the first game's is the game
    /// folder, the second's its own folder; the scene starts again with it.</summary>
    private void fChooseInstallation(string psFolder, bool pbSecondGame)
    {
        if (UWInstallations.SameFolder(fInstallationInUse(), psFolder))
            return;

        if (pbSecondGame)
            UWUserSettings.GogInstallPathUw2 = psFolder;
        else
            UWUserSettings.GogInstallPath = psFolder;

        Debug.Log("[Setup] Installation chosen: " + psFolder);
        fRestartWithNewFolder();
    }

    /// <summary>
    /// A NEW FOLDER MEANS A NEW START (2026-11-12, found in the user's log: after choosing the EA installation the
    /// restart loaded the save the run had come from, D:\Ultima Underworld\UNDEROM1\SAVE3): what this run was started
    /// from stays behind, as at a switch of game (UWGameSwitch.Switch), then the scene starts again.
    /// </summary>
    private static void fRestartWithNewFolder()
    {
        UWGameStart.ForgetStart();
        UWGameStart.EndSession();
        // The busy line: a new installation may mean a new extraction (UWBusy, 2026-12-06).
        UWScreenUi.ShowLoadingCover(true);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
