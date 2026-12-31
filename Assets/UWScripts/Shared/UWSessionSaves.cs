using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// SAVING, RESTORING AND LEAVING A GAME, one for both games and both menus (UWSceneObjects.Saves): the classic options panels
    /// (UWHudOptions, UWGameScreenUw2), the modern game menu (UWModernGameMenu) and the quick keys write a game into a slot,
    /// restore one and go back to the main menu here, and here the game says how it went. One for the program: the slot last
    /// used outlives the scene. Each menu keeps its own closing around these calls and its rule for the typed name (the classic
    /// panels save it as typed, the modern menu trimmed).
    ///
    /// THE LINES (UWSaveFacts, each game's numbers): the outcome alone in the scroll - "Save Game Succeeded." or "Save Game
    /// Failed." with the cause below it, "No save game there.", and after a restore the whole line "Restoring Game ............
    /// Restore Game Complete.".
    /// </summary>
    public sealed class UWSessionSaves
    {
        /// <summary>The quick save's name when the language's own has letters a save name cannot hold
        /// (UWSavegameStore.EncodeDescription: ASCII and the Latin-1 letters).</summary>
        private const string QuickFallbackName = "Quick save";

        private readonly UWSceneObjects _scene;

        public UWSessionSaves(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWSaveFacts Facts => _scene.Session.Game.Facts.Save;

        /// <summary>The player's save folder. Asking works out the installation each time.</summary>
        private string Root => _scene.Installation.SavegameRoot;

        /// <summary>The slot last saved or restored (last_sr_file_num), lit when the second game's file page opens - kept over the
        /// scene's start a restore makes, as the original keeps it over RestoreGame. One of the original's four, never the quick
        /// slot.</summary>
        public int LastSlot { get; private set; } = 1;

        /// <summary>A slot chosen on the file page or used.</summary>
        public void ChooseSlot(int slot)
        {
            if (slot <= UWSavegameSlots.SlotCount)
                LastSlot = slot;
        }

        /// <summary>The name shown for a slot, "&lt;not used yet&gt;" for an empty one.</summary>
        public string SlotName(int slot)
        {
            return UWSavegameSlots.GetName(Root, slot);
        }

        /// <summary>Whether a game lies in the slot.</summary>
        public bool Has(int slot)
        {
            return UWSavegameSlots.Exists(Root, slot);
        }

        // ------------------------------------------------- Saving

        /// <summary>SaveGame into the slot: an empty description becomes the game's (UWSaveFacts.EmptyDescription), one too long is
        /// cut. Null when it went well, else what failed; Report says it.</summary>
        public string Write(int slot, string name)
        {
            ChooseSlot(slot);

            string description = string.IsNullOrEmpty(name) ? Facts.EmptyDescription : name;

            if (description.Length > UWSaveFacts.DescriptionLength)
                description = description.Substring(0, UWSaveFacts.DescriptionLength);

            return UWSavegameWriter.Save(_scene, slot, description);
        }

        /// <summary>How the save went (Write's answer), alone in the scroll, the cause of a failure below it.</summary>
        public void Report(string error)
        {
            SayAlone(error == null ? Facts.SucceededMessage : Facts.FailedMessage);

            if (error == null)
                return;

            _scene.Scroll.AddMessage(error);
            Debug.LogWarning("[Session] Not saved: " + error);
        }

        /// <summary>Escape at the description.</summary>
        public void ReportAborted()
        {
            SayAlone(Facts.AbortedMessage);
        }

        private void SayAlone(int message)
        {
            _scene.Scroll.ResetMessages();
            _scene.Scroll.AddGeneralMessage(message);
        }

        // ------------------------------------------------- Restoring

        /// <summary>RestoreGame from the slot: the scene starts again from it (Journey Onward's path). An empty slot says so and
        /// gives false, the caller stays where it is.</summary>
        public bool Restore(int slot)
        {
            ChooseSlot(slot);

            if (Has(slot) && _scene.GameStart.LoadSlot(Root, slot))
                return true;

            ReportNoSave();

            return false;
        }

        /// <summary>"No save game there."</summary>
        public void ReportNoSave()
        {
            if (Facts.NoSaveStandsAlone)
                _scene.Scroll.ResetMessages();

            _scene.Scroll.AddGeneralMessage(Facts.NoSaveMessage);
        }

        /// <summary>The restored game's line, once its session stands; nothing for a new game.</summary>
        public void SayRestored()
        {
            if (!_scene.Session.World.IsSavegame)
                return;

            _scene.Scroll.ResetMessages();
            _scene.Scroll.AddMessage(Facts.RestoredLine(_scene.Session.Texts));
        }

        // ------------------------------------------------- Leaving

        /// <summary>
        /// "Quit Game" goes BACK TO THE MAIN MENU instead of ending the program - from there one can load, start a new character
        /// or really quit. A running game is left for a main menu of its own, so it does not stay loaded behind the menu. No menu
        /// in the scene (should not happen): then at least end the program.
        /// </summary>
        public void QuitToMainMenu()
        {
            if (_scene.Game.IsWorldRunning)
            {
                _scene.GameStart.LeaveToMainMenu();

                return;
            }

            UWMainMenu menu = _scene.MainMenu;

            if (menu != null)
            {
                menu.Show();

                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------- The quick save and load

        // Two actions without a key of their own (UWAct.QuickSave, QuickLoad, a key and a pad button the player gives them in the
        // Controls window), for both schemes and both games; an exception to "classic stays faithful". THE SLOT is SAVE5 beside
        // the original's four (UWSavegameSlots.QuickSlot), in no save list.

        /// <summary>The quick save: refused as the options' save is, the game says why. False when no game runs (the press is not
        /// taken).</summary>
        public bool QuickSave()
        {
            if (_scene.Modern.Session == null)
                return false;

            if (!_scene.Controller.RefusesToSave())
                Report(Write(UWSavegameSlots.QuickSlot, QuickName));

            return true;
        }

        /// <summary>The quick load in the game: it never asks and never refuses. False when no game runs.</summary>
        public bool QuickLoad()
        {
            if (_scene.Modern.Session == null)
                return false;

            Restore(UWSavegameSlots.QuickSlot);

            return true;
        }

        /// <summary>The quick load from the main menu's buttons or save list, as its save list loads (UWMainMenu,
        /// UWMainMenuUw2): time runs again, the menu lets go, the scene starts from the slot. False when the menu shows
        /// something else, the menu bar has the input, or the slot is empty.</summary>
        public bool QuickLoadFromMainMenu()
        {
            UWMainMenu menu = _scene.MainMenu;

            if (menu == null || !_scene.Screens.MainMenuTakesBar || _scene.Screens.IsMainMenuPictureOnly || _scene.Screens.MenuBarTakesInput
                || !Has(UWSavegameSlots.QuickSlot))
                return false;

            _scene.Holds.ReleaseAll();
            menu.CloseForSession();

            if (!_scene.GameStart.LoadSlot(Root, UWSavegameSlots.QuickSlot))
            {
                _scene.Holds.Hold(UWClockHolds.MainMenuHold);
                menu.Show();
            }

            return true;
        }

        /// <summary>The quick save's name: the language's, or the English where a save name cannot hold its letters.</summary>
        public string QuickName
        {
            get
            {
                string name = UWText.T("msg.save.quick_name");

                return !string.IsNullOrEmpty(name) && UWSavegameStore.EncodeDescription(name).Length == name.Length ? name : QuickFallbackName;
            }
        }
    }
}
