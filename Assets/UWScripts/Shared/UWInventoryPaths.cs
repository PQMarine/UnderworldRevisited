using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A carried piece's PLACE in the inventory as text, for what the modern scheme keeps with a save
    /// game in UWR.json (UWHelpNotes): the action bar's slots and the open bags. The inventory's
    /// structure survives saving and loading - the backpack's places, the equipment slots, the order
    /// of a container's contents -, the pieces themselves are new objects after a load.
    /// </summary>
    public static class UWInventoryPaths
    {
        /// <summary>
        /// A recorded piece found again, checked: the piece at the path counts only when it has the
        /// recorded object number. Otherwise - and when nothing was recorded but the file is older
        /// than the save (UWHelpNotes.IsStale) - the one carried piece of that number, if exactly one;
        /// else null. Never throws.
        /// </summary>
        public static UWObject ResolveChecked(UWInventoryModel model, string path, int id, bool stale)
        {
            try
            {
                UWObject item = Resolve(model, path);

                if (id < 0)
                    return stale ? null : item;

                if (item != null && item.ID == id)
                    return item;

                UWObject found = null;
                int count = 0;

                foreach (UWObject carried in model.EnumerateAll())
                {
                    if (carried.ID != id)
                        continue;

                    found = carried;
                    count++;
                }

                return count == 1 ? found : null;
            }
            catch (System.Exception error)
            {
                UnityEngine.Debug.LogWarning("[Help] inventory path \"" + path + "\" could not be resolved: " + error.Message);
                return null;
            }
        }

        /// <summary>"B3" backpack slot 3, "E7" equipment slot 7, then ".n" for the n-th thing inside.</summary>
        public static string PathOf(UWInventoryModel model, UWObject item)
        {
            if (item == null)
                return null;

            for (int slot = 0; slot < model.Backpack.Length; slot++)
            {
                string path = PathIn(model.Backpack[slot], item, "B" + slot, 0);

                if (path != null)
                    return path;
            }

            for (int slot = 0; slot < model.EquipSlots.Length; slot++)
            {
                string path = PathIn(model.EquipSlots[slot], item, "E" + slot, 0);

                if (path != null)
                    return path;
            }

            return null;
        }

        private static string PathIn(UWObject here, UWObject item, string path, int depth)
        {
            if (here == null || depth > 16)
                return null;

            if (here == item)
                return path;

            for (int at = 0; at < here.Contents.Count; at++)
            {
                string found = PathIn(here.Contents[at], item, path + "." + at, depth + 1);

                if (found != null)
                    return found;
            }

            return null;
        }

        public static UWObject Resolve(UWInventoryModel model, string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 2)
                return null;

            string[] parts = path.Substring(1).Split('.');

            if (!int.TryParse(parts[0], out int slot))
                return null;

            UWObject[] top = path[0] == 'B' ? model.Backpack : path[0] == 'E' ? model.EquipSlots : null;

            if (top == null || slot < 0 || slot >= top.Length)
                return null;

            UWObject here = top[slot];

            for (int part = 1; part < parts.Length && here != null; part++)
            {
                if (!int.TryParse(parts[part], out int at)
                    || at < 0 || at >= here.Contents.Count)
                    return null;

                here = here.Contents[at];
            }

            return here;
        }
    }
}
