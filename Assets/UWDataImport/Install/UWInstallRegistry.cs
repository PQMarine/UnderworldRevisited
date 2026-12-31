#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UWDataImport.UWData;

namespace UWDataImport.Install
{
    /// <summary>
    /// WHERE THE STORES SAY THEY PUT THE GAME. GOG (Galaxy and the offline installer) and the EA app write the folder
    /// into the registry, whatever folder the player chose:
    ///
    ///   GOG (Galaxy and the offline installer)   HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\1207662463 (the first game) and
    ///                                            ...\1207662473 (the second), value "path": the folder holding game.gog
    ///   EA app                                   HKLM\SOFTWARE\WOW6432Node\Electronic Arts\Ultima Underworld 1 (EA) and
    ///                                            ...\Ultima Underworld 2 (EA), value "Install Dir"; the image is
    ///                                            DATA\game.bin there, with the saves in DATA\UNDEROM1 (its DOSBox mounts
    ///                                            DATA as C:), so DATA is the folder to look in
    ///
    /// Read by RegGetValueW through P/Invoke: the engine-free library targets .NET Standard 2.1, which has no
    /// Microsoft.Win32.Registry. Windows only; anything that fails gives no folder. Steam is found by its library list
    /// (UWGogInstall.GetSteamLibraries), not here.
    /// </summary>
    public static class UWInstallRegistry
    {
        /// <summary>The folder under the EA installation that holds the image and the saves.</summary>
        public const string EaDataFolder = "DATA";

        private static readonly UIntPtr s_hkeyLocalMachine = new UIntPtr(0x80000002u);

        /// <summary>RRF_RT_REG_SZ.</summary>
        private const uint RegistryStringsOnly = 0x00000002;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegGetValueW")]
        private static extern int RegGetValue(UIntPtr key, string subKey, string value, uint flags, IntPtr type,
            StringBuilder? data, ref uint size);

        /// <summary>The folders the registry names for one game: GOG's, then the EA app's DATA folder. Empty off Windows
        /// or without entries. The product id and the key are the profile's (GogProductId, EaKey).</summary>
        public static List<string> FoldersOf(IUWGameProfile game)
        {
            if (game == null)
                throw new ArgumentNullException(nameof(game), "name the game");

            List<string> folders = new List<string>();

            if (!IsWindows())
                return folders;

            Add(folders, Read(@"SOFTWARE\WOW6432Node\GOG.com\Games\" + game.GogProductId, "path")
                ?? Read(@"SOFTWARE\GOG.com\Games\" + game.GogProductId, "path"), null);
            Add(folders, Read(@"SOFTWARE\WOW6432Node\Electronic Arts\" + game.EaKey, "Install Dir")
                ?? Read(@"SOFTWARE\Electronic Arts\" + game.EaKey, "Install Dir"), EaDataFolder);

            return folders;
        }

        private static void Add(List<string> folders, string? folder, string? below)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return;

            string trimmedFolder = folder.Trim().TrimEnd('\\', '/');

            if (below != null)
                trimmedFolder = Path.Combine(trimmedFolder, below);

            if (!folders.Contains(trimmedFolder))
                folders.Add(trimmedFolder);
        }

        private static bool IsWindows()
        {
            try
            {
                return RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>A string value under s_hkeyLocalMachine, null when it is not there or cannot be read.</summary>
        private static string? Read(string subKey, string value)
        {
            try
            {
                uint size = 0;

                if (RegGetValue(s_hkeyLocalMachine, subKey, value, RegistryStringsOnly, IntPtr.Zero, null, ref size) != 0 || size == 0)
                    return null;

                StringBuilder data = new StringBuilder((int)(size / 2) + 1);

                if (RegGetValue(s_hkeyLocalMachine, subKey, value, RegistryStringsOnly, IntPtr.Zero, data, ref size) != 0)
                    return null;

                return data.ToString();
            }
            catch (Exception)
            {
                // No advapi32 (not Windows), no entry point, anything else: no folder.
                return null;
            }
        }
    }
}
