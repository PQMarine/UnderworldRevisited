#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>The second game's save: the levels, and a save's PLAYER.DAT as the session's record of 0x37D bytes (DATA's
    /// fits neither game's layout, Underworld Exhumed docs/FORMATS.md "PLAYER.DAT"); a save needs its folder.</summary>
    public sealed class UWSaveVariantUw2 : IUWSaveVariant
    {
        public const string NoFolderMessage = "No savegame folder found.";

        public void Load(UWGameSession session, UWGameData data, string folder)
        {
            UWSessionWorld world = session.World;

            session.SaveCodec.LoadLevels(Path.Combine(folder, "LEV.ARK"), data.Textures, data.Profile.LevArk, true, null);

            string player = Path.Combine(folder, UWSaveCodec.PlayerFileName);

            if (world.IsSavegame && File.Exists(player))
                session.PlayerState.Record.Replace(UWPlayerRecordUw2.Read(File.ReadAllBytes(player)));
        }

        public string? Refusal(string target) => target == null ? NoFolderMessage : null;

        public string? Write(UWGameSession session, DataImport data, string target, UWSaveSpot spot, bool soundEnabled,
            bool musicEnabled, string description)
        {
            // The inventory as it is now into the session's PLAYER.DAT (UW2 plan phase 3 step 3 part D).
            string? inventoryError = session.InventoryUw2.WriteInto(session.PlayerState.Record.FileUw2);

            if (inventoryError != null)
                return inventoryError;

            return session.SaveCodec.Save(target, new UWSaveCodecUw2(spot.Level, spot.X, spot.Y, spot.Z, spot.Heading,
                soundEnabled, musicEnabled), description);
        }

        public bool Start(UWGameSession session, DataImport data)
        {
            return session.Start.StartSecondGame(data);
        }

        /// <summary>This game's UWSaveFacts (uw2 game/GAMEWRAP.C, ui/GAMESCR.C check_save).</summary>
        public static readonly UWSaveFacts Facts = new UWSaveFacts(
            betweenWorldsMessage: -1,
            partwayMessage: 0xAE + 1,
            noSaveMessage: 0xAE + 2,
            restoredMessage: 0xAE + 3,
            failedMessage: 0xAE + 5,
            succeededMessage: 0xAE + 6,
            abortedMessage: 0xAE + 7,
            restoringMessage: 0xB5 + 1,
            emptyDescription: " ",
            noSaveStandsAlone: true);
    }
}
