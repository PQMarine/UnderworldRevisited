using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The four savegame slots (and the quick slot beside them) and loading from within the game (the reference:
/// uimanager_options, branch RestoreMenu, and savegame/SaveDescription).
///
/// HOW A SAVEGAME IS NAMED: its folder holds, next to LEV.ARK and PLAYER.DAT, a
/// file DESC. It is plain ASCII text without a terminator and exactly as long as what
/// was typed in - at most thirty characters. If the folder or the file is missing, the
/// slot is unused; the original shows "&lt;not used yet&gt;" for it.
///
/// LOADING HAPPENS VIA A SCENE RESTART, not by adjusting the running game.
/// This is deliberate: practically every piece of state in the project hangs on a
/// savegame - level, character, inventory, quest flags, game variables, clock, active
/// spells, the tile lists of all nine levels. Each of these places reads its data on
/// start; resetting them all individually once more would mean a dozen new paths, each
/// of which can be forgotten on its own. The restart takes exactly the path that is
/// used every day anyway.
///
/// What survives the restart is UWGameStart's request (its SavePath; this class's PendingPath and IsRestoring until
/// phase B step 1c, 2026-11-28) - a static, not the settings: those are an asset, and a write to them would persist
/// permanently in the editor.
/// </summary>
public static class UWSavegameSlots
{
    /// <summary>This many slots the original has.</summary>
    public const int SlotCount = 4;

    /// <summary>
    /// THE QUICK SLOT (D85 (a), per user 2026-12-15): SAVE5 beside the original's four, written and read by the quick save
    /// and load keys alone (UWQuickSlot) and shown in no save list (D86 (a)) - the lists still go from 1 to SlotCount. The
    /// original never looks at it; Steam's Auto-Cloud syncs SAVE0 to SAVE4 only, so the quick slot stays on this computer.
    /// </summary>
    public const int QuickSlot = SlotCount + 1;

    /// <summary>A slot the port reads and writes: 1 to SlotCount, or the quick slot.</summary>
    public static bool IsSlot(int piSlot)
    {
        return (piSlot >= 1 && piSlot <= SlotCount) || piSlot == QuickSlot;
    }

    /// <summary>The file holding the savegame's name.</summary>
    private const string DescriptionFile = "DESC";

    /// <summary>How a used slot is recognised.</summary>
    private const string LevelFile = UWDataImport.Install.UWGogInstall.SlotMarkerFile;

    /// <summary>What the original shows for an empty slot (msg.save.unused_slot).</summary>
    public static string UnusedSlotName => UWDataImport.UWData.UWText.T("msg.save.unused_slot");

    /// <summary>The original cuts off anything longer.</summary>
    private const int MaxNameLength = 30;

    /// <summary>The folder a slot is READ from, whether it is used or not: under cloud_saves the installation's
    /// slot below shows through while cloud_saves has none, as in DOSBox's overlay (2026-11-12,
    /// UWGogInstall.SlotFolderToRead). Saves go to GetWriteSlotPath.</summary>
    public static string GetSlotPath(string psRoot, int piSlot)
    {
        if (string.IsNullOrEmpty(psRoot) || !IsSlot(piSlot))
            return null;

        return UWDataImport.Install.UWGogInstall.SlotFolderToRead(psRoot, piSlot);
    }

    /// <summary>The folder a save into a slot is WRITTEN to: always the save folder's own, where the original
    /// writes through DOSBox's overlay too.</summary>
    public static string GetWriteSlotPath(string psRoot, int piSlot)
    {
        if (string.IsNullOrEmpty(psRoot) || !IsSlot(piSlot))
            return null;

        return Path.Combine(psRoot, "SAVE" + piSlot);
    }

    /// <summary>Is there anything in this slot at all?</summary>
    public static bool Exists(string psRoot, int piSlot)
    {
        string lsPath = GetSlotPath(psRoot, piSlot);

        return !string.IsNullOrEmpty(lsPath) && File.Exists(Path.Combine(lsPath, LevelFile));
    }

    /// <summary>
    /// The name of a slot, or the placeholder for an empty one.
    ///
    /// The DESC file has no terminator and no header - it IS the text. An
    /// empty slot has none at all, which is not the same as an empty file: that
    /// happens when someone just presses Enter while saving.
    /// </summary>
    public static string GetName(string psRoot, int piSlot)
    {
        if (!Exists(psRoot, piSlot))
            return UnusedSlotName;

        string lsFile = Path.Combine(GetSlotPath(psRoot, piSlot), DescriptionFile);

        if (!File.Exists(lsFile))
            return UnusedSlotName;

        try
        {
            byte[] lyRaw = File.ReadAllBytes(lsFile);

            System.Text.StringBuilder lOText = new System.Text.StringBuilder();

            for (int liAt = 0; liAt < lyRaw.Length && liAt < MaxNameLength; liAt++)
            {
                // Printable ASCII only - that is how the original writes it, and anything
                // else could not be displayed in our font anyway. Since translation wave 2 also the
                // Latin-1 letters ours writes for a name typed with umlauts (UWSavegameStore.EncodeDescription).
                if ((lyRaw[liAt] >= 0x20 && lyRaw[liAt] <= 0x7E) || UWDataImport.UWData.UWLevel.IsLatin1Letter(lyRaw[liAt]))
                    lOText.Append((char)lyRaw[liAt]);
            }

            return lOText.Length == 0 ? UnusedSlotName : lOText.ToString();
        }
        catch
        {
            return UnusedSlotName;
        }
    }

}
