using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.Install;
using UWDataImport.UWData;
using Kind = UWDataImport.UWData.UWSetupRow.KindEnum;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE INSTALLATIONS IN THE GAME WINDOW (GOG Galaxy, Steam, EA App, Manual, and the save path the port takes): for the
    /// running game the installations known (UWInstallations over the folders chosen and found), one row
    /// each with its store and folder, the one in use lit; a press takes it, as the folder dialog does, and the scene starts
    /// again. "Other folder..." opens that dialog; a folder of one's own in use stands in the list as Other. "Search for other
    /// installations" looks in the running game's common folders (GitHub issue 49). Under it the save folder in use, with the
    /// installation's own folder beneath where cloud_saves is read as DOSBox's overlay.
    ///
    /// Nothing found at the start means the first-run screen, which has only the folder dialog. The list is made when the
    /// page is built; what is in use and the save line are worked out once per opening of the window and after the save
    /// folder row changed (_installationAsked).
    /// </summary>
    public partial class UWSetupMenu
    {

        private List<UWInstallations.Installation> _installations = new List<UWInstallations.Installation>();

        /// <summary>
        /// Whether the save folder in use was worked out for this opening of the window. ONCE PER OPENING and after the save
        /// folder row changed: working it out touches a few files of the installation, the slots' and SAVE0's times and the
        /// DOSBox configuration, which is too much to repeat every second while the window shows. Nothing else in the window
        /// changes it; the original saving beside the open window shows when the program gets the focus back
        /// (UWSetupMenu.OnApplicationFocus).
        /// </summary>
        private bool _installationAsked;

        private string _savesInUse;

        private string _installationInUse;

        /// <summary>
        /// HOW LONG THE GAME WINDOW TOOK TO SHOW: from the click to its first drawing, with the parts that
        /// touch files - the page built (the installations among it), the save folder worked out. One line per opening;
        /// a part not done in this opening (the page kept from an earlier one) shows as "kept".
        /// </summary>
        private System.Diagnostics.Stopwatch _gameWindowWatch;

        private double _gamePageMs = -1d;

        private double _installationsMs = -1d;

        private double _savesAskMs = -1d;

        private void StartGameWindowWatch()
        {
            _gameWindowWatch = System.Diagnostics.Stopwatch.StartNew();
            _gamePageMs = -1d;
            _installationsMs = -1d;
            _savesAskMs = -1d;
        }

        /// <summary>The line, at the window's first repaint after it opened.</summary>
        private void ReportGameWindowWatch()
        {
            if (_gameWindowWatch == null || Event.current == null || Event.current.type != EventType.Repaint)
                return;

            double total = _gameWindowWatch.Elapsed.TotalMilliseconds;

            _gameWindowWatch = null;
            Debug.Log("[Setup] Game window shown in " + Ms(total) + " (page " + Ms(_gamePageMs) + ", installations "
                + Ms(_installationsMs) + ", save folder " + Ms(_savesAskMs) + ")");
        }

        private static string Ms(double ms)
        {
            return ms < 0d ? "kept" : ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms";
        }

        /// <summary>
        /// The installation the saves in use belong to (UWInstallations.InstallationOfSaves) - NONE FOR THE PORT'S OWN SAVE
        /// FOLDER: a game without an installation of its own saves in UNDEROM1 or UNDEROM2 beside
        /// settings.json (UWInstallation.OwnSaveFolder), and its parent, the user folder, is not an installation.
        /// </summary>
        private string InstallationOfSaves(string saves)
        {
            if (string.IsNullOrEmpty(saves)
                || UWInstallations.SameFolder(saves, Scene.Installation.OwnSaveFolder(Scene.Installation.Game)))
                return null;

            return UWInstallations.InstallationOfSaves(saves);
        }

        /// <summary>The rows: a heading, an item per installation, the folder in use when it is none of them, the button
        /// for another folder, the save line.</summary>
        private void AddInstallationRows(UWSetupPage page)
        {
            IUWGameProfile game = Scene.Installation.Game;
            bool isUw2 = game.Game == UWGame.Uw2;

            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

            _installations = FoundInstallations(game, isUw2);
            _installationsMs = watch.Elapsed.TotalMilliseconds;
            _installationAsked = false;

            List<string> found = _installations.ConvertAll(at => at.Store + " " + at.Folder);

            Debug.Log("[Setup] Installations of " + game.Game + ": " + (found.Count == 0 ? "none" : string.Join(" | ", found)));

            page.Add(new UWSetupRow
            {
                Kind = Kind.Info, Id = "game.installation", Text = UWText.T("setup.game.installation"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f
            });

            foreach (UWInstallations.Installation installation in _installations)
            {
                string folder = installation.Folder;

                page.Add(new UWSetupRow
                {
                    Kind = Kind.Item, Id = "game.installation.item", Text = StoreName(installation.Store) + " - " + folder, Height = 26f, Advance = 28f,
                    EnabledWhen = FolderReachable, IsCurrent = () => UWInstallations.SameFolder(InstallationInUse(), folder),
                    Press = () => ChooseInstallation(folder, isUw2)
                });
            }

            // A folder of one's own in use (the folder dialog's, an extracted DATA folder's): lit, not pressed.
            page.Add(new UWSetupRow
            {
                Kind = Kind.Item, Id = "game.installation.own", Height = 26f, Advance = 28f,
                TextOf = () => StoreName(UWInstallations.StoreEnum.Other) + " - " + InstallationInUse(),
                VisibleWhen = () => InstallationInUse() != null && UWInstallations.IndexOf(_installations, InstallationInUse()) < 0,
                IsCurrent = () => true, Press = () => { }
            });

            page.Add(new UWSetupRow
            {
                Kind = Kind.Action, Id = "game.other_folder", Text = UWText.T("setup.game.other_folder"), Width = 200f, Height = 30f, Advance = 38f,
                EnabledWhen = FolderReachable, Press = () => OpenFolderDialog(isUw2)
            });

            // THE SEARCH ON REQUEST (GitHub issue 49): the button is gone once the search ran in this run for these folders.
            string searchKey = InstallationKey(game);

            // The search runs in the background (UWBusy): the button says it searches, the window stays usable.
            page.Add(new UWSetupRow
            {
                Kind = Kind.Action, Id = "game.search_installations", Width = 300f, Height = 30f, Advance = 38f,
                TextOf = () => UWText.T(_installationSearch != null ? "setup.game.searching" : "setup.game.search_installations"),
                EnabledWhen = () => _installationSearch == null,
                VisibleWhen = () => Scene.FoundInstallations.SearchedFor != searchKey, Press = () => SearchInstallations(game, isUw2)
            });

            page.Add(new UWSetupRow { Kind = Kind.Hint, Id = "game.saves", TextOf = SavesLine, Advance = 10f });
        }

        /// <summary>
        /// The installations of the game WITHOUT A SEARCH (GitHub issue 49): searching the common folders on every drive, those
        /// of the other game with them, would freeze the game when a hard disk sleeps. It shows what is known: the folders chosen, the one the
        /// start found the game in, the installation of the image in use and of the saves in use. The button under the list
        /// searches the running game's folders on request (SearchInstallations); its find is kept for the run.
        /// </summary>
        private List<UWInstallations.Installation> FoundInstallations(IUWGameProfile game, bool isUw2)
        {
            if (Scene.FoundInstallations.SearchedFor == InstallationKey(game) && Scene.FoundInstallations.Found != null)
                return new List<UWInstallations.Installation>(Scene.FoundInstallations.Found);

            return UWInstallations.Find(game, KnownInstallationFolders(isUw2));
        }

        /// <summary>The game and the folders chosen: another choice means another search.</summary>
        private string InstallationKey(IUWGameProfile game)
        {
            return game.Game + "|" + Settings.GogInstallPath + "|" + Settings.GogInstallPathUw2;
        }

        /// <summary>The Game window's button: the running game's installations among its common folders, once per run.</summary>
        private void SearchInstallations(IUWGameProfile game, bool isUw2)
        {
            if (_installationSearch != null)
                return;

            Scene.FoundInstallations.Searches++;
            // ON A WORKER THREAD (UWBusy shows an indicator): the common folders on
            // every drive, a sleeping one with them. The main thread's values first; the find is taken in the window's draw
            // (TakeInstallationSearch).
            Scene.Busy.WarmUp(Scene.Installation);
            _installationSearchKey = InstallationKey(game);
            _installationSearchGame = game.Game;
            _installationSearch = System.Threading.Tasks.Task.Run(() => UWInstallations.Find(game, InstallationFolders(game, isUw2)));
        }

        /// <summary>The search under way on its worker, null where none runs.</summary>
        private System.Threading.Tasks.Task<List<UWInstallations.Installation>> _installationSearch;

        private string _installationSearchKey;

        private UWGame _installationSearchGame;

        /// <summary>The worker's find once it is there (the Game window's draw, main thread): kept for the run, the page built
        /// anew with it.</summary>
        private void TakeInstallationSearch()
        {
            if (_installationSearch == null || !_installationSearch.IsCompleted)
                return;

            System.Threading.Tasks.Task<List<UWInstallations.Installation>> search = _installationSearch;

            _installationSearch = null;

            if (search.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && search.Result != null)
            {
                Scene.FoundInstallations.Found = search.Result;
            }
            else
            {
                if (search.Exception != null)
                    Debug.LogException(search.Exception);

                Scene.FoundInstallations.Found = new List<UWInstallations.Installation>();
            }

            Scene.FoundInstallations.SearchedFor = _installationSearchKey;

            Debug.Log("[Setup] Searched for installations of " + _installationSearchGame + ": " + Scene.FoundInstallations.Found.Count + " found");

            // Built anew when next drawn, with the find; the pass under way draws the page it began with.
            _gamePage = null;
        }

        /// <summary>What is known without a search, the running game's own folder first.</summary>
        private List<string> KnownInstallationFolders(bool isUw2)
        {
            List<string> folders = ChosenFolders(isUw2);

            if (!string.IsNullOrEmpty(Settings.FoundInstallPath))
                folders.Add(Settings.FoundInstallPath);

            string image = Scene.Installation.ImagePath;

            if (!string.IsNullOrEmpty(image))
                folders.Add(System.IO.Path.GetDirectoryName(image));

            string saves = _firstRun ? null : Scene.Installation.SavegameRoot;
            string installation = InstallationOfSaves(saves);

            if (!string.IsNullOrEmpty(installation))
                folders.Add(installation);

            return folders;
        }

        /// <summary>Where the button looks: the folders the player chose, then the running game's common folders.</summary>
        private List<string> InstallationFolders(IUWGameProfile game, bool isUw2)
        {
            List<string> folders = ChosenFolders(isUw2);

            folders.AddRange(Scene.Installation.CommonFolders(game));

            return folders;
        }

        /// <summary>The folders the player chose, the running game's first.</summary>
        private List<string> ChosenFolders(bool isUw2)
        {
            List<string> folders = new List<string>();

            if (isUw2 && !string.IsNullOrEmpty(Settings.GogInstallPathUw2))
                folders.Add(Settings.GogInstallPathUw2);

            if (!string.IsNullOrEmpty(Settings.GogInstallPath))
                folders.Add(Settings.GogInstallPath);

            return folders;
        }

        private static string StoreName(UWInstallations.StoreEnum store)
        {
            switch (store)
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
        private string InstallationInUse()
        {
            AskInstallationInUse();

            return _installationInUse;
        }

        /// <summary>"Saves: ..." for the save folder in use, with the installation's own beneath under cloud_saves.</summary>
        private string SavesLine()
        {
            AskInstallationInUse();

            if (string.IsNullOrEmpty(_savesInUse))
                return UWText.T("setup.game.saves_none");

            string beneath = UWGogInstall.OverlayBaseOf(_savesInUse);

            return beneath == null ? UWText.F("setup.game.saves", _savesInUse) : UWText.F("setup.game.saves_overlay", _savesInUse, beneath);
        }

        private void AskInstallationInUse()
        {
            if (_installationAsked)
                return;

            _installationAsked = true;

            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

            // On the first-run screen nothing was loaded; asking would start the search and the extraction here.
            string saves = _firstRun ? null : Scene.Installation.SavegameRoot;

            if (saves != _savesInUse)
                Debug.Log("[Setup] Save folder in use: " + (saves ?? "none"));

            _savesInUse = saves;
            _installationInUse = InstallationOfSaves(_savesInUse);
            _savesAskMs = watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>Takes an installation for the running game, as the folder dialog does: the first game's is the game
        /// folder, the second's its own folder; the scene starts again with it.</summary>
        private void ChooseInstallation(string folder, bool isUw2)
        {
            if (UWInstallations.SameFolder(InstallationInUse(), folder))
                return;

            if (isUw2)
                Settings.GogInstallPathUw2 = folder;
            else
                Settings.GogInstallPath = folder;

            Debug.Log("[Setup] Installation chosen: " + folder);
            RestartWithNewFolder();
        }

        /// <summary>
        /// A NEW FOLDER MEANS A NEW START: what this run was started
        /// from stays behind, as at a switch of game (UWGameStart.SwitchGame), so the restart does not load the save the run
        /// had come from. Then the scene starts again.
        /// </summary>
        private void RestartWithNewFolder()
        {
            Scene.GameStart.StartOver();
        }
    }
}
