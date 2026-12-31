using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE MODERN SCREEN'S WINDOWS: the menu of a thing in the world, the combat log, the save page, the game window, and the keys
    /// while a spell waits for its target.
    /// </summary>
    internal sealed class UWSmokeModernScreen : UWSmokeStep
    {
        public UWSmokeModernScreen(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE BAG MENU OF A THING IN THE WORLD (the contract carries the thing's record, and the game finds its picture).
        /// With the free pointer, at the nearest thing to take (the player put onto its square first, in reach): the menu's
        /// entries for a thing to take; LOOK from the menu says something; PICK UP from the menu puts it onto the pointer (and
        /// it goes into the pack); and a menu opened at the next thing CLOSES ON ITS OWN when that thing leaves the world while
        /// it is open (taken past the menu through the game's own take). The menu's USE is the doors' step (UseDoor). The pointer and the bags as they were afterwards.
        /// </summary>
        internal IEnumerator WorldMenu()
        {
            UWModernBags bags = Modern.Bags;
            IUWModernSession game = Modern.Session;

            if (bags == null || game == null || game.World == null)
            {
                Skip("world menu", "no modern bags in this game");
                yield break;
            }

            UWEntityInfo thing = null;

            yield return ToNearestPickable(found => thing = found);

            if (thing == null)
            {
                Skip("world menu", "nothing to pick up on this level");
                yield break;
            }

            bool wasFree = Modern.Pointer.IsFree;
            bool bagsWereOpen = bags.IsOpen;
            Vector2 at = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            string name = "id 0x" + thing.ObjectData.ID.ToString("X");
            List<string> problems = new List<string>();

            if (!wasFree)
            {
                Modern.Pointer.Free();
                yield return null;
                yield return null;
            }

            // The entries, and Look.
            bags.OpenWorldMenu(thing.ObjectData, null, false, true, at);
            yield return null;

            string entries = bags.Menu.IsOpen ? string.Join(", ", bags.Menu.Entries) : "";

            if (!bags.Menu.IsWorldMenu)
                problems.Add("the menu did not open (pointer " + (Modern.Pointer.IsFree ? "free" : "locked") + ")");
            else if (entries != "WorldUse, WorldPickUp, WorldLook, Cancel")
                problems.Add("entries " + entries);

            long saidBefore = SaidCount();
            bool lookChosen = Choose(bags.Menu, UWModernBagMenu.MenuActionEnum.WorldLook);

            yield return Until("something said or asked", () => SaidCount() > saidBefore || Scene.Prompts.IsAskingYesNo, 2f);

            if (Scene.Prompts.IsAskingYesNo)
            {
                Scene.Prompts.AnswerYesNo(false, false);

                yield return Until("something said", () => SaidCount() > saidBefore, 2f);
            }

            if (!lookChosen)
                problems.Add("Look could not be chosen");
            else if (SaidCount() <= saidBefore)
                problems.Add("Look said nothing");

            if (bags.Menu.IsOpen)
                problems.Add("the menu stayed open after Look");

            // Pick up.
            bags.OpenWorldMenu(thing.ObjectData, null, false, true, at);
            yield return null;

            bool takeChosen = Choose(bags.Menu, UWModernBagMenu.MenuActionEnum.WorldPickUp);

            yield return Until("the thing on the pointer", () => WorldMenuPointerItem() != null, 2f);

            UWObject onPointer = WorldMenuPointerItem();

            if (!takeChosen)
                problems.Add("Pick up could not be chosen");
            else if (onPointer == null)
                problems.Add(name + " was not taken: '" + LastSaid() + "'");

            string stored = WorldMenuStore();

            if (stored != null)
                problems.Add(stored);

            // The next thing, gone while its menu is open. The taken one's picture goes at the frame's end: until then it
            // would still be the nearest.
            UWEntityInfo next = null;

            yield return Frames();
            yield return ToNearestPickable(found => next = found);

            string gone = "no second thing on this level";

            if (next != null)
            {
                if (!Modern.Pointer.IsFree)
                {
                    Modern.Pointer.Free();
                    yield return null;
                    yield return null;
                }

                bags.OpenWorldMenu(next.ObjectData, null, false, true, at);
                yield return null;

                bool opened = bags.Menu.IsWorldMenu;
                string nextId = "id 0x" + next.ObjectData.ID.ToString("X");
                UWObject nextData = next.ObjectData;
                bool takenPast = game.World.TakeToPointer(nextData);

                yield return null;
                yield return null;

                // Its picture is gone with it now (Unity's null): the name was taken before.
                gone = nextId + " taken past its menu closed the menu";

                if (!opened)
                    problems.Add("the second menu did not open");
                else if (!takenPast)
                    problems.Add("the second thing, " + nextId + " on " + nextData.TileX + "/" + nextData.TileY + ", was not taken from "
                        + PlayerTile().X + "/" + PlayerTile().Y + ": '" + LastSaid() + "'");
                else if (bags.Menu.IsOpen)
                    problems.Add("the menu stayed open with its thing gone");

                stored = WorldMenuStore();

                if (stored != null)
                    problems.Add(stored);
            }

            bags.Menu.Close();

            if (!bagsWereOpen && bags.IsOpen)
                bags.Close();

            if (!wasFree && Modern.Pointer.IsFree)
                Modern.Pointer.Lock();

            yield return Frames();

            if (problems.Count > 0)
                Fail("world menu", name + ": " + string.Join("; ", problems));
            else if (ClockFree("world menu"))
                Ok("world menu", name + ": entries " + entries + ", Look said something, Pick up took it into the pack; " + gone);
        }

        /// <summary>The open menu's entry chosen as its click does; false when no menu is open or it has no such entry.</summary>
        private static bool Choose(UWModernBagMenu menu, UWModernBagMenu.MenuActionEnum entry)
        {
            if (!menu.IsOpen || !menu.Entries.Contains(entry))
                return false;

            menu.RunMenu(entry);

            return true;
        }

        /// <summary>The player onto the square of the nearest thing to take, then that thing (the first game builds the
        /// level anew there: found again), null when none.</summary>
        private IEnumerator ToNearestPickable(Action<UWEntityInfo> found)
        {
            UWEntityInfo thing = NearestPickable();

            if (thing == null)
            {
                found(null);
                yield break;
            }

            UWTilePos at = TileOf(thing.transform.position);

            Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, at.X, at.Y));
            yield return Settled();

            found(NearestPickable());
        }

        /// <summary>What hangs on the pointer of either game.</summary>
        private UWObject WorldMenuPointerItem()
        {
            UWInventoryModel inventory = Modern.Inventory;

            return inventory != null ? inventory.CursorItem : null;
        }

        /// <summary>The thing on the pointer into the pack or a bag in it, as the take step stores it; null when done (or
        /// nothing hung there), else what went wrong.</summary>
        internal string WorldMenuStore()
        {
            if (WorldMenuPointerItem() == null)
                return null;

            if (IsUw2)
            {
                UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;
                UWObject carried = inventory.TakeCursorItem();

                return carried != null && inventory.TryStoreAnywhere(carried) ? null : "the taken thing could not go into the pack";
            }

            UWInventory pack = Scene.Inventory;
            UWObject held = pack.Model.TakeCursorItem();

            if (Scene.ItemDrag != null)
                Scene.ItemDrag.EndEmptyDrag();

            return held != null && pack.Model.TryStoreAnywhere(held) ? null : "the taken thing could not go into the pack";
        }

        /// <summary>THE COMBAT LOG'S WINDOW: opened as the game menu opens it, on the screen with the run's lines
        /// (the log is on for the run), closed again; the help's Combat tab is on offer.</summary>
        internal IEnumerator CombatLogWindow()
        {
            UWModernCombatLog window = Modern.CombatLog;

            if (window == null)
            {
                Fail("combat log window", "none in the scene");
                yield break;
            }

            if (!window.IsOpen)
                window.Toggle();

            yield return Until("the combat log shown", () => window.IsShown, 2f);

            bool shown = window.IsShown;
            int lines = Scene.Session.CombatLog.Count;

            yield return Shot("combatlog");

            // Its settings unfolded at half the ground, only for the shot (not saved).
            bool settings = Scene.Settings.CombatLogSettingsOpen;
            int opacity = Scene.Settings.CombatLogOpacity;

            Scene.Settings.CombatLogSettingsOpen = true;
            Scene.Settings.CombatLogOpacity = 50;

            // The title bar as the pointer on the window shows it (the smoke's pointer may be anywhere).
            Scene.Program.Script.ShowsCombatLogTitle = true;

            yield return Until("its title shown", () => window.IsTitleShown, 2f);
            yield return Shot("combatlog-settings");

            bool titleShown = window.IsTitleShown;

            Scene.Settings.CombatLogSettingsOpen = settings;
            Scene.Settings.CombatLogOpacity = opacity;
            Scene.Program.Script.ShowsCombatLogTitle = false;

            window.Close();

            yield return null;
            yield return null;

            if (!shown)
                Fail("combat log window", "not shown");
            else if (!titleShown)
                Fail("combat log window", "no title bar for the shot");
            else if (window.IsShown)
                Fail("combat log window", "did not close");
            else if (!new UWHelpCombatTab { Window = Scene.Help }.IsOffered)
                Fail("combat log window", "the help's Combat tab is not offered");
            else
                Ok("combat log window", "shown with " + lines + " line(s) in the log, closed; the help's tab offered");
        }

        /// <summary>
        /// A WAITING SPELL HAS THE MODERN KEYS (UWModernWorldInput.Update): the key that draws the weapon does nothing while a
        /// target spell waits, and draws it once the spell is let go; then it puts it away again.
        /// </summary>
        internal IEnumerator KeysWhileSpellWaits()
        {
            UWPendingSpell spell = UWPendingSpell.Of(Scene.Session);
            UWSessionCommand command = Scene.Session.Command;
            UnityEngine.InputSystem.Controls.KeyControl ready = Scene.PlayerControls.Player.ModernReady.controls
                .OfType<UnityEngine.InputSystem.Controls.KeyControl>().FirstOrDefault();

            UWPlayerCaster caster = Scene.Session.Casting.Caster;

            if (ready == null || caster == null)
            {
                Skip("keys while a spell waits", ready == null ? "no key draws the weapon" : "no caster");
                yield break;
            }

            bool before = command.IsFight;

            if (IsUw2)
                caster.BeginTargetSpell(UWSpellCasting.TargetMajorClass, 0, 1);
            else
                caster.BeginTargetSpell(UWMiscSpellRules.MajorClass, 0);

            bool waited = spell.IsTargetSpellPending;

            yield return Keyboard.Press(ready.keyCode);

            bool held = waited && spell.IsTargetSpellPending && command.IsFight == before;

            spell.Cancel();
            yield return null;
            yield return Keyboard.Press(ready.keyCode);

            bool drew = command.IsFight != before;

            if (drew)
            {
                yield return Until("the weapon up", () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsReady : Scene.Character.Weapon.CanAttack);
                yield return Keyboard.Press(ready.keyCode);
            }

            yield return Until("the weapon away", () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsHidden : !Scene.Character.Weapon.CanAttack);

            if (!held || !drew || command.IsFight != before)
                Fail("keys while a spell waits", "the spell waited " + waited + ", the key did nothing meanwhile " + held + ", it drew afterwards "
                    + drew + ", put away again " + (command.IsFight == before));
            else if (ClockFree("keys while a spell waits"))
                Ok("keys while a spell waits", ready.displayName + " did nothing while the target spell waited, then drew and put away");
        }

        /// <summary>
        /// THE SAVE PAGE ASKS ONCE (GitHub issue 49): the page stays open for sixty frames; the save folder is worked out once
        /// per slot as it opens, not every frame, and the drives are not searched for Steam's libraries again.
        /// </summary>
        internal IEnumerator SavePage()
        {
            UWModernHud hud = Modern.Hud;

            if (hud == null || hud.Menu == null)
            {
                Skip("save page", "no modern menu in this game");
                yield break;
            }

            int asksBefore = Scene.Installation.SavegameRootAsks;
            int searchesBefore = UWDataImport.Install.UWGogInstall.SteamLibrarySearches;

            hud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Save);

            int frames = 0;

            for (; frames < 60 && hud.Menu.Page == UWModernGameMenu.PageEnum.Save; frames++)
                yield return null;

            UWModernGameMenu.PageEnum page = hud.Menu.Page;

            hud.Menu.CloseMenu();
            yield return null;

            int asks = Scene.Installation.SavegameRootAsks - asksBefore;
            int searches = UWDataImport.Install.UWGogInstall.SteamLibrarySearches - searchesBefore;
            string text = frames + " frames open, the save folder worked out " + asks + " times, the drives searched " + searches + " times";

            if (frames < 60)
                Fail("save page", "the page did not stay open (" + page + "): " + text);
            else if (asks > UWSavegameSlots.SlotCount || searches != 0)
                Fail("save page", text);
            else
                Ok("save page", text);
        }

        /// <summary>
        /// THE GAME WINDOW SEARCHES NO DRIVE (GitHub issue 49): the window stays open for three seconds over the modern menu;
        /// its installation list is made without a search, the save line's folder without the walk over the common folders
        /// beyond the one a run may make, and Steam's libraries are not looked for again.
        /// </summary>
        internal IEnumerator GameWindow()
        {
            UWModernHud hud = Modern.Hud;

            if (hud == null || hud.Menu == null)
            {
                Skip("game window", "no modern menu in this game");
                yield break;
            }

            int installationsBefore = Scene.FoundInstallations.Searches;
            int steamBefore = UWDataImport.Install.UWGogInstall.SteamLibrarySearches;
            int walksBefore = Scene.Installation.OtherSaveSearches;
            int asksBefore = Scene.Installation.SavegameRootAsks;

            hud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Main);
            yield return null;
            Scene.Screens.MenuBar?.OpenGameWindow();

            int frames = 0;
            bool shown = false;
            // Three seconds, so an ask once a second would show.
            float until = Time.realtimeSinceStartup + 3f;

            for (; Time.realtimeSinceStartup < until; frames++)
            {
                yield return null;
                shown |= Scene.Screens.MenuBar != null && Scene.Screens.MenuBar.IsGameWindowShown;
            }

            Scene.Screens.MenuBar?.CloseWindow();
            hud.Menu.CloseMenu();
            yield return null;

            int installations = Scene.FoundInstallations.Searches - installationsBefore;
            int steam = UWDataImport.Install.UWGogInstall.SteamLibrarySearches - steamBefore;
            int walks = Scene.Installation.OtherSaveSearches - walksBefore;
            int asks = Scene.Installation.SavegameRootAsks - asksBefore;
            string text = frames + " frames (three seconds) open, installations searched " + installations + " times, the common folders walked for the saves "
                + walks + " times (" + Scene.Installation.OtherSaveSearches + " in the run), the drives searched for Steam " + steam + " times, "
                + "the save folder worked out " + asks + " times";

            if (!shown)
                Fail("game window", "the window did not show: " + text);
            // The save folder at most twice: the list's installation of the saves, the save line - once per opening, not once a
            // second.
            else if (installations != 0 || Scene.Installation.OtherSaveSearches > 1 || (steam != 0 && walks == 0) || asks > 2)
                Fail("game window", text);
            else
                Ok("game window", text);
        }
    }
}
