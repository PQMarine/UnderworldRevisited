using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHICH BAGS ARE OPEN in the modern scheme: the containers whose windows are open, in the order they opened (a bag
    /// inside another one is appended as well - the player chooses the order), their number badges
    /// (the lowest free number when one opens), their scrolled rows and the moment each opened, for
    /// its window growing out of the slot (UWModernBagPages). THE OPEN CONTAINERS, their order and
    /// numbers are kept with the save game (UWR.json through UWHelpNotes, as inventory paths) and are
    /// open again after loading (Capture, Resolve).
    /// </summary>
    internal sealed class UWModernOpenBags
    {
        public UWModernOpenBags(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        /// <summary>The containers whose windows are open, bottom first.</summary>
        private readonly List<UWObject> _openBags = new List<UWObject>();

        /// <summary>The scrolled rows of each open bag.</summary>
        private readonly Dictionary<UWObject, int> _scroll = new Dictionary<UWObject, int>();

        /// <summary>The number badge of each open bag.</summary>
        private readonly Dictionary<UWObject, int> _bagNumbers = new Dictionary<UWObject, int>();

        /// <summary>When each bag opened (unscaled time), for its window growing out of the slot.</summary>
        private readonly Dictionary<UWObject, float> _openedAt = new Dictionary<UWObject, float>();

        /// <summary>
        /// THE INNER BAGS A BAG CLOSED WITH: closing a bag closes the open bags inside it
        /// (Close), and opening it again opens them again, in their order and with their numbers where those are
        /// free - an inner bag closed by itself first is not among them. Kept for this session only.
        /// </summary>
        private readonly Dictionary<UWObject, List<KeyValuePair<UWObject, int>>> _closedWith
            = new Dictionary<UWObject, List<KeyValuePair<UWObject, int>>>();

        /// <summary>The load the open bags were last read from (UWHelpNotes.LoadCount), and the
        /// inventory load they were resolved against.</summary>
        private int _loadCount = -1;

        private int _modelLoadCount = -1;

        private UWInventoryModel _resolvedModel;

        /// <summary>The open containers, bottom first (the bags' windows are laid out in this order).</summary>
        internal List<UWObject> Bags => _openBags;

        /// <summary>The scrolled rows of each open bag (the layout keeps them within the bag).</summary>
        internal Dictionary<UWObject, int> Scroll => _scroll;

        /// <summary>The number badge of each open bag.</summary>
        internal Dictionary<UWObject, int> Numbers => _bagNumbers;

        /// <summary>When each bag opened, until its window has grown out of its slot.</summary>
        internal Dictionary<UWObject, float> OpenedAt => _openedAt;

        /// <summary>Every carried bag opens, in the backpack's order with a bag's inner bags after it -
        /// not the rune bag, whose shelf comes with the spells (as the click on the shut backpack
        /// leaves it). Passes, because an inner bag is found once its parent's contents are loaded
        /// (Toggle).</summary>
        internal void OpenAll()
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (inventory == null)
                return;

            if (!_bags.IsOpen)
                _bags.Open();

            List<UWObject> newBags = new List<UWObject>();

            for (int pass = 0; pass < 8; pass++)
            {
                newBags.Clear();

                foreach (UWObject item in inventory.EnumerateAll())
                {
                    if (item != null && item.GetCategory() == UWObject.ObjectCategoryEnum.Containers
                        && item.ID != UWObjectMechanics.RuneBagId && !_openBags.Contains(item) && !newBags.Contains(item))
                        newBags.Add(item);
                }

                if (newBags.Count == 0)
                    return;

                foreach (UWObject bag in newBags)
                {
                    if (!_openBags.Contains(bag))
                        Toggle(bag);
                }
            }
        }

        /// <summary>The open bags into UWHelpNotes for saving (UWHelpNotes.SaveTo): their paths in the
        /// order they opened, and their numbers. Not yet resolved since the last load: what was read
        /// stays.</summary>
        internal void Capture()
        {
            if (_bags.Inventory == null || _loadCount != _bags.Scene.Game.Notes.LoadCount)
                return;

            UWInventoryModel model = _bags.Inventory;
            List<string> paths = new List<string>();
            List<int> numbers = new List<int>();
            List<int> ids = new List<int>();

            foreach (UWObject bag in _openBags)
            {
                string path = UWInventoryPaths.PathOf(model, bag);

                if (string.IsNullOrEmpty(path))
                    continue;

                paths.Add(path);
                numbers.Add(_bagNumbers.TryGetValue(bag, out int number) ? number : 0);
                ids.Add(bag.ID);
            }

            _bags.Scene.Game.Notes.OpenBagPaths = paths.ToArray();
            _bags.Scene.Game.Notes.OpenBagNumbers = numbers.ToArray();
            _bags.Scene.Game.Notes.OpenBagIds = ids.ToArray();
        }

        /// <summary>After a load or a new character: the open bags read back once - for a save game
        /// only after its inventory has come in. They show when the bags open.</summary>
        internal void Resolve()
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (_loadCount == _bags.Scene.Game.Notes.LoadCount || inventory == null)
                return;

            UWInventoryModel model = inventory;
            string[] paths = _bags.Scene.Game.Notes.OpenBagPaths ?? new string[0];

            if (paths.Length > 0 && model == _resolvedModel && model.LoadCount == _modelLoadCount)
                return;

            _loadCount = _bags.Scene.Game.Notes.LoadCount;
            _resolvedModel = model;
            _modelLoadCount = model.LoadCount;

            _openBags.Clear();
            _scroll.Clear();
            _bagNumbers.Clear();
            _openedAt.Clear();
            _closedWith.Clear();

            int[] numbers = _bags.Scene.Game.Notes.OpenBagNumbers ?? new int[0];

            for (int at = 0; at < paths.Length; at++)
            {
                UWObject bag = UWInventoryPaths.ResolveChecked(model, paths[at],
                    UWHelpNotes.IdAt(_bags.Scene.Game.Notes.OpenBagIds, at), _bags.Scene.Game.Notes.IsStale);

                if (bag == null || bag.GetCategory() != UWObject.ObjectCategoryEnum.Containers || _openBags.Contains(bag))
                    continue;

                // A sensible number not taken yet, else the lowest free one.
                int number = at < numbers.Length && numbers[at] > 0 && numbers[at] <= 99
                    && !_bagNumbers.ContainsValue(numbers[at])
                    ? numbers[at] : FreeNumber();

                _openBags.Add(bag);
                _scroll[bag] = 0;
                _bagNumbers[bag] = number;
            }
        }

        // ------------------------------------------------- The open bags

        internal void Toggle(UWObject container)
        {
            // The original's page opens one container at a time in its slots, as the original
            // (UWInventoryModel.TryOpenContainer: again on the open one closes it).
            if (_bags.Pages.IsPageShown)
            {
                UWInventoryModel inventory = _bags.Inventory;

                if (inventory != null && inventory != null)
                    inventory.TryOpenContainer(container);

                return;
            }

            if (_openBags.Contains(container))
            {
                Close(container);
                return;
            }

            DataImport data = _bags.Data;

            if (data == null)
                return;

            // From the character panel with the bags shut: they open with it, or nothing would show.
            if (!_bags.IsOpen)
                _bags.Open();

            _openBags.Add(container);
            _scroll[container] = 0;
            _bagNumbers[container] = FreeNumber();
            _openedAt[container] = Time.unscaledTime;

            ReopenInner(container);

            // What opening sets off in the game (IUWModernInventory.ContainerOpened): only here, where the player opens
            // it - not for the bags a load opens again.
            if (Modern.Session != null)
                Modern.Session.Inventory.ContainerOpened(container);
        }

        /// <summary>The inner bags this bag closed with open again (_closedWith) - those still inside it, still
        /// containers and not open already; each keeps its old number where it is free.</summary>
        private void ReopenInner(UWObject container)
        {
            if (!_closedWith.TryGetValue(container, out List<KeyValuePair<UWObject, int>> inner))
                return;

            _closedWith.Remove(container);

            foreach (KeyValuePair<UWObject, int> entry in inner)
            {
                UWObject bag = entry.Key;

                if (_openBags.Contains(bag) || bag.GetCategory() != UWObject.ObjectCategoryEnum.Containers || !IsInside(bag, container))
                    continue;

                _openBags.Add(bag);
                _scroll[bag] = 0;
                _bagNumbers[bag] = entry.Value > 0 && !_bagNumbers.ContainsValue(entry.Value) ? entry.Value : FreeNumber();
                _openedAt[bag] = Time.unscaledTime;
            }
        }

        /// <summary>The lowest number no open bag carries.</summary>
        private int FreeNumber()
        {
            int number = 1;

            while (_bagNumbers.ContainsValue(number))
                number++;

            return number;
        }

        private void ForgetBag(int at)
        {
            UWObject bag = _openBags[at];

            _openBags.RemoveAt(at);
            _scroll.Remove(bag);
            _bagNumbers.Remove(bag);
            _openedAt.Remove(bag);
        }

        /// <summary>Closes a bag and every open bag inside it - those remembered to open with it again
        /// (_closedWith).</summary>
        internal void Close(UWObject container)
        {
            List<KeyValuePair<UWObject, int>> inner = new List<KeyValuePair<UWObject, int>>();

            foreach (UWObject bag in _openBags)
            {
                if (bag != container && IsInside(bag, container))
                    inner.Add(new KeyValuePair<UWObject, int>(bag, _bagNumbers.TryGetValue(bag, out int number) ? number : 0));
            }

            if (inner.Count > 0)
                _closedWith[container] = inner;
            else
                _closedWith.Remove(container);

            for (int at = _openBags.Count - 1; at >= 0; at--)
            {
                if (_openBags[at] == container || IsInside(_openBags[at], container))
                    ForgetBag(at);
            }
        }

        /// <summary>Closes the windows of bags that are no longer carried (taken onto the pointer,
        /// dropped, used up) or are no longer containers - the bowl the stew recipe turns into
        /// rotworm stew (UWStewRules.TryMix; its window would stay open, empty, in
        /// the modern scheme, where several bags can be open; the classic scheme's one open
        /// container is closed by TryMix itself).</summary>
        internal void Prune()
        {
            for (int at = _openBags.Count - 1; at >= 0; at--)
            {
                UWObject bag = _openBags[at];

                if (!IsCarried(bag) || bag.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                    ForgetBag(at);
            }
        }

        private bool IsCarried(UWObject item)
        {
            UWInventoryModel inventory = _bags.Inventory;

            return inventory != null && inventory.IsCarried(item);
        }

        private static bool IsInside(UWObject item, UWObject container)
        {
            return Contains(container, item, 0);
        }

        private static bool Contains(UWObject container, UWObject item, int depth)
        {
            if (container == null || depth > 16)
                return false;

            foreach (UWObject inside in container.Contents)
            {
                if (inside == item || Contains(inside, item, depth + 1))
                    return true;
            }

            return false;
        }
    }
}
